# Spec Delta

## Purpose

Defines how a boarded passenger's mood evolves with the intensity the ride actually delivers
— happiness rewarded for a matching intensity, nausea for a ride much more intense than
preferred or held at maximum G — and the rider-experience averages the ride publishes.

## ADDED Requirements

### Requirement: Passengers board with their mood

A passenger SHALL board carrying the happiness, preferred intensity and nausea they had when taken from the queue, and SHALL keep them, evolving as specified below, until they leave the ride.

#### Scenario: Mood carried onto the ride

- **WHEN** a guest with happiness 74, preferred intensity 60 and nausea 0 boards a gondola
- **THEN** the seated passenger has happiness 74, preferred intensity 60 and nausea 0

### Requirement: Experienced intensity is the gondola's felt G-force relative to the maximum

Each tick, a passenger's experienced intensity SHALL be their gondola's felt horizontal G-force magnitude, √(lateral² + forward²), as a percentage of the ride's maximum allowed G-force, clamped to [0, 100].

#### Scenario: Half the maximum G is 50 % intensity

- **GIVEN** a maximum allowed G-force of 4.5 g
- **WHEN** a gondola's felt G-force magnitude is 2.25 g
- **THEN** its passengers' experienced intensity is 50

#### Scenario: Intensity is capped at 100

- **WHEN** a gondola's felt G-force magnitude exceeds the maximum allowed G-force
- **THEN** its passengers' experienced intensity is 100

#### Scenario: A stationary ride has zero intensity

- **WHEN** the ride is at rest
- **THEN** every passenger's experienced intensity is 0

### Requirement: Matching intensity makes passengers happier

Each tick, a passenger's happiness SHALL increase by an amount that is largest when the experienced intensity equals their preferred intensity and falls off smoothly as the two move apart, becoming negligible once they differ by 30 points or more. Happiness SHALL never exceed 100.

#### Scenario: A guest preferring 50 % is happiest near 50 % of max G

- **GIVEN** a passenger with preferred intensity 50
- **WHEN** they ride for 10 seconds at an experienced intensity of 50, and an identical passenger rides 10 seconds at 80
- **THEN** the first passenger's happiness has risen by at least 5 points and by more than the second's

#### Scenario: A guest preferring 100 % is happiest at max G

- **GIVEN** a passenger with preferred intensity 100
- **WHEN** they ride for 10 seconds at an experienced intensity of 100, and an identical passenger rides 10 seconds at 60
- **THEN** the first passenger's happiness has risen by at least 5 points and by more than the second's

#### Scenario: Happiness saturates at 100

- **WHEN** a passenger with happiness 99 rides for a minute at exactly their preferred intensity
- **THEN** their happiness is 100 and never above it

### Requirement: Far too intense a ride makes passengers nauseous exponentially

While a passenger's experienced intensity exceeds their preferred intensity by 30 points or more, their nausea SHALL grow exponentially with the time spent in that condition: it rises from 0 at a base rate and the rise accelerates in proportion to the nausea already accumulated. Below that 30-point excess nausea SHALL NOT grow from this rule. Nausea SHALL never exceed 100.

#### Scenario: Excess intensity starts nausea

- **GIVEN** a passenger with preferred intensity 50 and nausea 0
- **WHEN** they ride for 5 seconds at an experienced intensity of 85
- **THEN** their nausea is greater than 0

#### Scenario: Nausea growth accelerates

- **GIVEN** a passenger with preferred intensity 50 kept at an experienced intensity of 90
- **WHEN** their nausea gained during seconds 0–5 is compared with that gained during seconds 5–10
- **THEN** the gain in seconds 5–10 is larger

#### Scenario: A 29-point excess does not cause nausea

- **GIVEN** a passenger with preferred intensity 50 and nausea 0
- **WHEN** they ride for a minute at an experienced intensity of 79
- **THEN** their nausea is still 0

### Requirement: Holding maximum G for over a second adds 25 nausea

Whenever a gondola's felt G-force magnitude stays at or above the maximum allowed G-force continuously for longer than 1 second, each of its passengers SHALL gain 25 nausea points (capped at 100). This SHALL happen once per such episode; a new episode starts only after the G-force has dropped below the maximum.

#### Scenario: One sustained episode adds 25 once

- **WHEN** a gondola holds the maximum allowed G-force for 3 continuous seconds
- **THEN** each of its passengers' nausea rises by exactly 25 from this rule

#### Scenario: A brief touch does not count

- **WHEN** a gondola reaches the maximum allowed G-force for 0.5 seconds and then drops below it
- **THEN** its passengers gain no nausea from this rule

#### Scenario: Two separate episodes add 25 each

- **WHEN** a gondola holds the maximum for 1.5 seconds, drops below it, and later holds it again for 1.5 seconds
- **THEN** each of its passengers has gained 50 nausea points from this rule

#### Scenario: Nausea is capped

- **WHEN** a passenger with nausea 90 is in a gondola that completes an episode
- **THEN** their nausea is 100

### Requirement: Mood evolution is deterministic

Mood evolution SHALL be a pure function of the passenger's mood and their gondola's felt G-force on each fixed simulation tick, so the same ride inputs always yield the same moods.

#### Scenario: Replaying a run reproduces moods

- **WHEN** the same seeded ride is run twice with identical operator inputs
- **THEN** every passenger's happiness and nausea are identical in both runs at every tick

### Requirement: Telemetry reports rider-experience averages

Every ride telemetry snapshot SHALL include the number of passengers on board and their average happiness, average preferred intensity and average nausea. When nobody is on board, the three averages SHALL be reported as absent rather than as 0.

#### Scenario: Averages across boarded passengers

- **WHEN** two passengers are on board with happiness 60 and 80, preferred intensity 50 and 90, and nausea 0 and 40
- **THEN** the snapshot reports 2 riders, average happiness 70, average preferred intensity 70 and average nausea 20

#### Scenario: Empty ride has no averages

- **WHEN** no passenger is on board
- **THEN** the snapshot reports 0 riders and no average happiness, preferred intensity or nausea
