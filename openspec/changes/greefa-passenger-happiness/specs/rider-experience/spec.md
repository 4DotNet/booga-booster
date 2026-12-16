# Spec Delta

## Purpose

Models how guests feel about the ride. Each guest has a happiness, a preferred ride
intensity and a nausea rating. Waiting in the queue and the intensity of the ride change
them, so an operator can see how well the ride is run for its guests.

## ADDED Requirements

### Requirement: Guests carry three experience ratings

Every guest SHALL carry a happiness, a preferred ride intensity and a nausea rating. Each
rating SHALL be a number in the closed range `[0, 100]`, where 0 is the lowest value
(very sad, prefers the gentlest ride, not nauseous) and 100 the highest (extremely happy,
prefers the maximum intensity, extremely nauseous). No change SHALL ever move a rating
outside that range.

#### Scenario: Rating outside the range is rejected

- **WHEN** a guest is created with a happiness, preferred intensity or nausea below 0 or above 100
- **THEN** creation fails with a domain validation error and no guest is created

#### Scenario: Ratings saturate at the bounds

- **WHEN** a change would raise a rating above 100 or lower it below 0
- **THEN** the rating is clamped to 100 or 0 respectively

### Requirement: Starting ratings when a guest arrives

When a guest is generated to join a queue, their happiness SHALL be drawn uniformly from
`[65, 85]`, their preferred intensity uniformly from `[50, 100]`, and their nausea SHALL be
`0`. The draws SHALL go through the seedable person generator, so a fixed seed yields the
same ratings.

#### Scenario: Fresh guest ratings are within the arrival ranges

- **WHEN** a guest is generated
- **THEN** their happiness is between 65 and 85 inclusive, their preferred intensity is between 50 and 100 inclusive, and their nausea is 0

#### Scenario: Seeded generation is reproducible

- **WHEN** two person generators with the same seed each generate the same number of guests
- **THEN** the two sequences of happiness and preferred intensity values are identical

### Requirement: Long waits lower happiness exponentially

A waiting guest's happiness SHALL be unaffected during their first 5 minutes in the queue.
After that, it SHALL decrease continuously, and the amount lost SHALL grow exponentially
with the time waited beyond 5 minutes. Waiting time SHALL be measured from when the
guest's group joined the queue, using the injected time source.

#### Scenario: No loss within the grace period

- **WHEN** a guest has waited exactly 5 minutes or less
- **THEN** their happiness equals their arrival happiness

#### Scenario: Loss accelerates after the grace period

- **WHEN** a guest's happiness is observed after 6, 7 and 8 minutes of waiting
- **THEN** each value is lower than the previous one, and the drop from 7 to 8 minutes is larger than the drop from 6 to 7 minutes

#### Scenario: Very long wait bottoms out

- **WHEN** a guest waits long enough for the computed happiness to fall below 0
- **THEN** their happiness reads 0

### Requirement: Ratings travel with the guest onto the ride

When a guest's group is taken from the queue to board, the guest's ratings SHALL board
with them. Happiness SHALL be the value reached at the moment of boarding, after any
waiting penalty. Preferred intensity and nausea SHALL be unchanged. A seated rider SHALL
keep their ratings until they leave the ride.

#### Scenario: Unhappy wait carries over

- **WHEN** a guest whose happiness has fallen from 80 to 60 in the queue boards the ride
- **THEN** the seated rider starts the ride with happiness 60, their own preferred intensity and their own nausea

### Requirement: Gondola ride intensity

A gondola's ride intensity SHALL be its riders' felt load (the resultant of the horizontal
G-forces and the 1 g of gravity) as a percentage of the maximum allowed G-force (`G_max`,
4.5 g), clamped to `[0, 100]`. All riders in a gondola SHALL experience that gondola's
intensity.

#### Scenario: Load at half of G_max

- **WHEN** a gondola's felt load is 2.25 g
- **THEN** its ride intensity is 50

#### Scenario: Load at or above G_max

- **WHEN** a gondola's felt load is 4.5 g or more
- **THEN** its ride intensity is 100

### Requirement: Matching intensity makes riders happier

While the ride is running, a rider's happiness SHALL increase at a rate that is highest
when their gondola's intensity equals their preferred intensity. The rate SHALL fall off
as the two move apart and SHALL be negligible once they differ by more than about 20
points. Experience evolution SHALL advance on the fixed physics step and be deterministic.

#### Scenario: Moderate rider at moderate intensity

- **WHEN** a rider who prefers intensity 50 rides for several seconds in a gondola whose intensity stays around 50
- **THEN** their happiness rises noticeably

#### Scenario: Thrill seeker at G_max

- **WHEN** a rider who prefers intensity 100 rides in a gondola whose intensity touches 100
- **THEN** their happiness rises noticeably

#### Scenario: Thrill seeker on a tame ride

- **WHEN** a rider who prefers intensity 100 rides in a gondola whose intensity stays around 50
- **THEN** their happiness does not rise noticeably

#### Scenario: Ride not running

- **WHEN** the ride is loading, offloading or idle
- **THEN** no rider's happiness or nausea changes from intensity matching or overshoot

### Requirement: Overshooting intensity makes riders nauseous exponentially

While the ride is running, a rider SHALL gain nausea whenever their gondola's intensity
exceeds their preferred intensity by 30 points or more. The rate SHALL grow exponentially
with how long the overshoot has lasted without a break. When the overshoot drops below
30 points, the timer SHALL reset and nausea SHALL stop rising from this cause.

#### Scenario: Below the overshoot threshold

- **WHEN** a rider who prefers intensity 50 rides at an intensity of 75
- **THEN** their nausea does not rise from overshoot

#### Scenario: Sustained overshoot accelerates

- **WHEN** a rider who prefers intensity 50 rides continuously at intensity 90
- **THEN** their nausea rises, and the nausea gained in the second second of overshoot is larger than the nausea gained in the first

#### Scenario: Overshoot interrupted

- **WHEN** a rider's overshoot ends and later starts again
- **THEN** the nausea rate starts again from its initial value instead of continuing from the earlier, higher rate

### Requirement: Over-G episodes add a fixed nausea penalty

Each time a gondola's felt load stays at or above `G_max` for longer than 1 second without
interruption, every rider in that gondola SHALL gain 25 nausea points (capped at 100). An
episode SHALL count only once, however long it lasts. The next episode SHALL count only
after the felt load has dropped below `G_max`.

#### Scenario: One sustained episode

- **WHEN** a gondola stays at or above `G_max` for 3 seconds
- **THEN** each of its riders gains exactly 25 nausea points from over-G episodes

#### Scenario: Brief touch of G_max

- **WHEN** a gondola reaches `G_max` for 0.8 seconds and then drops below it
- **THEN** its riders gain no over-G episode penalty

#### Scenario: Two separate episodes

- **WHEN** a gondola stays above `G_max` for 1.5 seconds, drops below it, and then stays above it for another 1.5 seconds
- **THEN** each of its riders gains 50 nausea points from over-G episodes

#### Scenario: Penalty is capped

- **WHEN** a rider with nausea 90 experiences an over-G episode
- **THEN** their nausea becomes 100
