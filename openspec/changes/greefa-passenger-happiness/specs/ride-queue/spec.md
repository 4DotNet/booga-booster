# Spec Delta

## ADDED Requirements

### Requirement: Queue records when each group joined

The queue SHALL record, for every group it accepts, the instant the group joined the line,
taken from the injected time source. The instant SHALL be fixed when the group is
enqueued and SHALL NOT change while the group waits.

#### Scenario: Join instant comes from the time source

- **WHEN** a group is enqueued while the time source reads 12:00:00
- **THEN** that group's join instant is 12:00:00, and it remains so after the time source advances

### Requirement: Queue status reports guest ratings and average happiness

The queue status SHALL report, for every waiting person, their current happiness
(including any waiting penalty), their preferred intensity and their nausea. It SHALL
also report the average happiness of everyone waiting. When the queue is empty, the
average happiness SHALL be reported as absent (`null`), not as 0.

#### Scenario: Average over all waiting people

- **WHEN** three people with current happiness 60, 70 and 80 are waiting
- **THEN** the queue status reports an average happiness of 70

#### Scenario: Empty queue

- **WHEN** nobody is waiting
- **THEN** the queue status reports the average happiness as `null`

#### Scenario: Average reflects the waiting penalty

- **WHEN** the waiting people have been in the line for longer than 5 minutes
- **THEN** the reported per-person happiness and the average are both lower than the arrival values
