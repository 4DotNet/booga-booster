## MODIFIED Requirements

### Requirement: An odd group member boards alone

When a boarded group has an odd number of members, the unpaired member SHALL be seated alone in a gondola rather than paired with a member of a different group, resulting in a single-occupant gondola at boarding. No member of another group SHALL ever be placed in that gondola. The free seat beside the lone member MAY later be taken by a single rider from the single-riders queue, who consented to riding next to a stranger (see the `single-rider-loading` capability).

#### Scenario: Odd group produces a single-occupant gondola

- **WHEN** a group of 3 is boarded and at least two gondolas are empty
- **THEN** one gondola is seated with 2 members and a second gondola is seated with the remaining 1 member, alone

#### Scenario: Members of different groups are not paired

- **WHEN** a group of 1 is boarded and the next group in the queue also has members waiting
- **THEN** the lone member is seated alone and no member of the following group is placed in that gondola

#### Scenario: A single rider may join the lone member

- **WHEN** a group's lone member is seated alone and group loading can place no further group, and a single rider is waiting
- **THEN** the single rider may be seated in the free seat beside the lone member
