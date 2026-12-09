# Spec Delta

## Purpose

Defines a guest's mood — happiness, preferred ride intensity and nausea — its value range,
how it is initialised when the guest joins a ride's queue, how waiting erodes happiness,
and the queue's average-happiness reading.

## ADDED Requirements

### Requirement: Every guest carries three mood ratings

Every guest SHALL carry a happiness rating, a preferred-ride-intensity rating and a nausea rating. Each rating SHALL be a number in the closed range [0, 100], where 0 is the lowest (very sad, no appetite for intensity, not nauseous) and 100 the highest (extremely happy, wants maximum intensity, extremely nauseous). A rating outside that range SHALL be rejected.

#### Scenario: Ratings at the bounds are accepted

- **WHEN** a guest is created with happiness 0, preferred intensity 100 and nausea 100
- **THEN** the guest is created with exactly those ratings

#### Scenario: A rating outside the range is rejected

- **WHEN** a guest is created with a happiness of 101 or a nausea of −1
- **THEN** creation fails with a validation error and no guest is created

### Requirement: Mood is initialised when a guest is generated

When a guest is generated for a ride's queue, their happiness SHALL be drawn uniformly from [65, 85], their preferred ride intensity SHALL be drawn uniformly from [50, 100], and their nausea SHALL be 0. The draws SHALL come from the module's seedable random source, so a fixed seed yields the same moods.

#### Scenario: Initial values fall in their ranges

- **WHEN** 1,000 guests are generated
- **THEN** every happiness is within [65, 85], every preferred intensity is within [50, 100], and every nausea is exactly 0

#### Scenario: A fixed seed reproduces the moods

- **WHEN** two generators configured with the same random seed each generate 10 guests
- **THEN** both produce the same happiness and preferred intensity for each corresponding guest

### Requirement: Preferred ride intensity is fixed for the visit

A guest's preferred ride intensity SHALL NOT change while they wait or ride; it is a personal preference set once when the guest is generated.

#### Scenario: Preference survives waiting and riding

- **WHEN** a guest with preferred intensity 72 waits 20 minutes, boards and rides
- **THEN** their preferred intensity is still 72 throughout

### Requirement: Happiness holds during a 5-minute grace period in the queue

A waiting guest's happiness SHALL stay at its initial value for the first 5 minutes after they joined the queue.

#### Scenario: Short wait leaves happiness unchanged

- **WHEN** a guest who joined the queue with happiness 80 has waited 4 minutes 59 seconds
- **THEN** their happiness is 80

### Requirement: Happiness decays exponentially after 5 minutes of waiting

Once a guest has waited longer than 5 minutes, their happiness SHALL decay exponentially with the waiting time beyond 5 minutes: happiness = initial × e^(−extra / τ), where τ is a configurable time constant defaulting to 10 minutes. Waiting time SHALL be measured with the system's time source so tests can control it.

#### Scenario: Happiness falls to 1/e of its start one time constant past the grace period

- **GIVEN** the default time constant of 10 minutes
- **WHEN** a guest who joined with happiness 80 has waited 15 minutes
- **THEN** their happiness is 80 × e^(−1) ≈ 29.4 (within 0.1)

#### Scenario: Decay is strictly decreasing past the grace period

- **WHEN** the same guest's happiness is read after 6, 8 and 12 minutes of waiting
- **THEN** each reading is lower than the one before it and none is below 0

### Requirement: Guests leave the queue with their current mood

When a group is taken from the queue to board, each member SHALL be handed over with their happiness as it stands at that moment (including any waiting decay), their preferred intensity and their nausea.

#### Scenario: Decayed happiness is handed over

- **GIVEN** the default time constant of 10 minutes
- **WHEN** a group whose member joined with happiness 80 is taken from the queue after 15 minutes
- **THEN** that member is handed over with happiness ≈ 29.4, their original preferred intensity, and nausea 0

### Requirement: Queue status reports the average happiness of waiting guests

The queue status SHALL include each waiting guest's current mood and the average current happiness of all guests waiting in that ride's queue. When nobody is waiting, the average SHALL be reported as absent rather than as 0.

#### Scenario: Average over all waiting guests

- **WHEN** three guests are waiting with current happiness 60, 70 and 80
- **THEN** the queue status reports an average happiness of 70

#### Scenario: Empty queue has no average

- **WHEN** the ride's queue is empty
- **THEN** the queue status reports no average happiness (absent / null)
