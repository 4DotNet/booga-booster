# Spec Delta

## ADDED Requirements

### Requirement: Telemetry frames carry a rider-experience summary

Every streamed telemetry frame SHALL include a rider-experience summary: the number of
seated riders and their average happiness, average preferred intensity and average nausea,
each in `[0, 100]`. When no seat is occupied, the rider count SHALL be 0 and the three
averages SHALL be `null`. The summary SHALL be computed from the same consistent snapshot as
the rest of the frame.

#### Scenario: Frame carries the rider-experience summary

- **WHEN** a telemetry frame is emitted while riders are seated
- **THEN** the frame carries the rider count and the average happiness, average preferred intensity and average nausea over all seated riders

#### Scenario: Summary matches the seats

- **WHEN** a telemetry frame is emitted
- **THEN** the summary's rider count equals the frame's boarded-passenger count

#### Scenario: Nobody seated

- **WHEN** a telemetry frame is emitted while no seat is occupied
- **THEN** the rider-experience summary reports a rider count of 0 and its three averages as `null`
