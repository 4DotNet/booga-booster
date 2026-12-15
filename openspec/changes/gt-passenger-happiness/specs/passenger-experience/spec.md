## ADDED Requirements

### Requirement: Every person carries three bounded experience ratings

Every person, whether waiting in a queue or seated on the ride, SHALL carry a
**happiness**, a **preferred ride intensity** and a **nausea** rating. Each rating SHALL be a
number in the closed range `[0, 100]`, where 0 is the lowest (very sad / prefers a gentle
ride / not nauseous) and 100 is the highest (extremely happy / prefers the most intense ride /
extremely nauseous). Creating a person or passenger with a rating outside that range SHALL be
rejected with a domain validation error. A rule that would push a rating past a bound SHALL
saturate at that bound instead of failing.

#### Scenario: A rating outside the range is rejected

- **WHEN** a person is created with a happiness of 101 or a preferred intensity of -1
- **THEN** creation fails with a domain validation error

#### Scenario: Gains saturate at the top of the scale

- **WHEN** a passenger with a nausea of 90 gains 25 nausea points
- **THEN** their nausea is 100, and no error is raised

### Requirement: Arriving people get randomized initial ratings

When a person is generated on arrival, their happiness SHALL be drawn uniformly at random
from `[65, 85]`, their preferred intensity SHALL be drawn uniformly at random from
`[50, 100]`, and their nausea SHALL be 0. The draws SHALL use the person generator's seedable
randomness, so that the same seed always produces the same people with the same ratings.

#### Scenario: Initial ratings are within their ranges

- **WHEN** many people are generated
- **THEN** every happiness is in `[65, 85]`, every preferred intensity is in `[50, 100]`, and every nausea is 0

#### Scenario: Ratings are reproducible under a seed

- **WHEN** two generators with the same random seed each generate the same number of people
- **THEN** both produce identical happiness and preferred-intensity values, in the same order

### Requirement: Waiting longer than five minutes erodes happiness exponentially

A waiting person's current happiness SHALL equal their initial happiness for the first
5 minutes after their group joined the queue. Beyond 5 minutes it SHALL decrease by an amount
whose rate grows exponentially with the time waited beyond 5 minutes, and it SHALL never drop
below 0. The current happiness SHALL depend only on the time waited, as measured by the
injected time provider, and not on how often the queue is read.

#### Scenario: No loss within the grace period

- **WHEN** a person has waited 4 minutes 59 seconds
- **THEN** their current happiness equals their initial happiness

#### Scenario: Loss accelerates after the grace period

- **WHEN** the happiness lost between 5 and 10 minutes of waiting is compared with the happiness lost between 10 and 15 minutes
- **THEN** the later interval loses strictly more happiness than the earlier one

#### Scenario: Happiness bottoms out at zero

- **WHEN** a person has waited long enough that the computed loss exceeds their initial happiness
- **THEN** their current happiness is 0

#### Scenario: Reading the queue does not change happiness

- **WHEN** the queue status is read once, or many times, at the same instant
- **THEN** every read reports the same happiness for each person

### Requirement: Each gondola has a ride intensity derived from the felt G-force

Each gondola SHALL expose a ride **intensity** in `[0, 100]`: the felt load (the magnitude of
the horizontal specific force combined with 1 g of gravity) as a percentage of the maximum
allowed G-force `G_max`, smoothed over a short time window. The happiness and nausea rules
below SHALL use this smoothed intensity, and every passenger in a gondola SHALL experience
that gondola's intensity.

#### Scenario: A gondola at rest

- **WHEN** a gondola has been at rest long enough for its smoothed intensity to settle
- **THEN** its intensity equals `100 · 1 g / G_max` (about 22 at the baseline `G_max` of 4.5 g) within floating-point tolerance

#### Scenario: Smoothing absorbs a brief spike

- **WHEN** a gondola's felt load jumps to `G_max` for a single physics step and then returns to its previous value
- **THEN** its smoothed intensity rises by far less than the jump and decays back towards its previous value

### Requirement: Riders become happier when the intensity matches their preference

While a passenger is seated, their happiness SHALL increase at a rate that is greatest when
their gondola's intensity equals their preferred intensity. The rate SHALL fall off as the
difference grows, and it SHALL be zero once the difference reaches the configured match
band. A rider who prefers 50 % SHALL therefore gain happiness when the ride runs around 50 %
of `G_max`, and a rider who prefers 100 % only when the ride reaches about `G_max`.

#### Scenario: A 50 % rider on a 50 % ride

- **WHEN** a passenger who prefers intensity 50 rides for 10 seconds at a steady intensity of 50
- **THEN** their happiness increases significantly

#### Scenario: A 100 % rider on a 50 % ride

- **WHEN** a passenger who prefers intensity 100 rides for 10 seconds at a steady intensity of 50
- **THEN** their happiness does not increase

#### Scenario: A 100 % rider at the limit

- **WHEN** a passenger who prefers intensity 100 rides at a steady intensity of 100
- **THEN** their happiness increases

#### Scenario: A closer match is rewarded more

- **WHEN** two passengers who both prefer intensity 60 ride for the same time, one at intensity 60 and one at intensity 68
- **THEN** the first gains more happiness than the second

### Requirement: An intensity 30 or more points above preference causes exponentially growing nausea

While a seated passenger's gondola intensity exceeds their preferred intensity by **30
points or more**, the passenger SHALL gain nausea at a rate that grows exponentially with how
long that overshoot has lasted without interruption. When the overshoot ends, the
accumulated overshoot time SHALL reset, so the next overshoot starts again at the base rate.
The nausea gained SHALL not depend on the simulation step size. Nausea SHALL not decrease
while the passenger is seated.

#### Scenario: Below the threshold

- **WHEN** a passenger who prefers intensity 50 rides at a steady intensity of 79
- **THEN** their nausea does not increase

#### Scenario: At the threshold

- **WHEN** a passenger who prefers intensity 50 rides at a steady intensity of 80
- **THEN** their nausea increases

#### Scenario: Nausea accelerates with sustained overshoot

- **WHEN** a passenger stays 30 or more points above their preference without interruption
- **THEN** the nausea gained in the second 10 seconds is strictly greater than the nausea gained in the first 10 seconds

#### Scenario: An interruption restarts the curve

- **WHEN** a sustained overshoot ends, the intensity falls back below the threshold, and a new overshoot begins
- **THEN** the new overshoot's nausea rate starts again at the base rate

#### Scenario: Independent of step size

- **WHEN** the same 10-second overshoot is simulated once in 1/120 s steps and once in a single 10 s step
- **THEN** both produce the same nausea gain within floating-point tolerance

### Requirement: A sustained over-G episode adds 25 nausea to every passenger in the gondola

When a gondola's instantaneous felt load stays at or above `G_max` for **longer than 1
second** without interruption, every passenger in that gondola SHALL gain **25 nausea
points** (on the 0–100 scale, saturating at 100). This SHALL happen once per episode. The
episode ends when the felt load drops below `G_max`, and every later episode that again
lasts longer than 1 second SHALL add another 25 points.

#### Scenario: A short peak is tolerated

- **WHEN** a gondola is at or above `G_max` for 0.9 seconds and then drops below it
- **THEN** its passengers gain no over-G nausea

#### Scenario: A sustained peak adds 25 once

- **WHEN** a gondola stays at or above `G_max` for 3 seconds without interruption
- **THEN** each of its passengers gains exactly 25 nausea points from the over-G rule

#### Scenario: Each new episode counts

- **WHEN** a gondola has two separate episodes at or above `G_max`, each longer than 1 second, separated by a drop below `G_max`
- **THEN** each of its passengers gains 50 nausea points from the over-G rule

#### Scenario: Only that gondola's passengers are affected

- **WHEN** one gondola has a sustained over-G episode and another does not
- **THEN** only the passengers of the first gondola gain the over-G nausea

### Requirement: Ratings carry over from the queue to the ride at boarding

When a group is boarded from the queue, each member SHALL become a passenger carrying the
happiness they had at the moment they were taken from the queue, their preferred intensity
and their nausea. A passenger boarded directly by the operator, with no queue history, SHALL
board with the default ratings (happiness and preferred intensity at the midpoints of their
arrival ranges, and nausea 0).

#### Scenario: A long wait follows the person onto the ride

- **WHEN** a person whose current happiness has fallen to 40 after a long wait is boarded
- **THEN** the passenger seated for them starts with a happiness of 40 and keeps their preferred intensity and nausea

#### Scenario: Operator boarding uses defaults

- **WHEN** the operator boards a passenger directly
- **THEN** that passenger starts with the default happiness, the default preferred intensity and 0 nausea

### Requirement: Queue and rider averages are exposed

The queue status SHALL report each waiting person's current ratings and the **average
happiness** of everyone waiting. The ride SHALL report its riders' **average happiness**,
**average preferred intensity** and **average nausea**, together with the rider count. An
average over nobody SHALL be reported as absent (no value), never as 0.

#### Scenario: Averages over people present

- **WHEN** two people with happiness 60 and 80 are waiting
- **THEN** the queue status reports an average happiness of 70

#### Scenario: Empty queue

- **WHEN** nobody is waiting
- **THEN** the queue status reports no average happiness

#### Scenario: Empty ride

- **WHEN** nobody is seated on the ride
- **THEN** the ride reports a rider count of 0 and no average happiness, preferred intensity or nausea
