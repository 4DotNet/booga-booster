## MODIFIED Requirements

### Requirement: An odd group member boards alone

When a boarded group has an odd number of members, the unpaired member SHALL be seated alone in a gondola rather than paired with a member of a different group, resulting in a single-occupant gondola. Group boarding never fills that gondola's free seat; only a single rider — a guest who agreed to ride beside a stranger — MAY later take it, as the `single-rider-loading` capability describes.

#### Scenario: Odd group produces a single-occupant gondola

- **WHEN** a group of 3 is boarded and at least two gondolas are empty
- **THEN** one gondola is seated with 2 members and a second gondola is seated with the remaining 1 member, who rides alone

#### Scenario: Members of different groups are not paired

- **WHEN** a group of 1 is boarded and the next group in the queue also has members waiting
- **THEN** the lone member is seated alone and no member of the following group is placed in that gondola

#### Scenario: A single rider may join the lone member

- **WHEN** a group's odd member rides alone and the single-rider top-up runs with a single rider waiting
- **THEN** the single rider is seated beside the lone member
