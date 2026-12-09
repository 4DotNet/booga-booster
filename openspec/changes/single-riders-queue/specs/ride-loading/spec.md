## MODIFIED Requirements

### Requirement: Only boarding removes groups, and boarded members become ride passengers

Taking a group for boarding SHALL remove exactly that group from the queue and seat its members onto the ride as passengers who count toward the ride's passenger load; groups that are only inspected or skipped SHALL remain in the queue with their membership intact. Boarding against an empty group queue SHALL seat no group and leave the ride's group seating unchanged; any free seats MAY still be topped up from the single-riders line as the `single-rider-loading` capability describes.

#### Scenario: A boarded group leaves the queue and occupies seats

- **WHEN** a group of 2 is boarded
- **THEN** both members occupy seats and count toward the ride's passenger load, and the group is no longer in the queue

#### Scenario: A skipped group is untouched

- **WHEN** a too-large group is skipped so a following group can backfill
- **THEN** the skipped group remains in the queue with all its members, in its original position relative to the groups ahead of it

#### Scenario: Loading an empty queue boards no one

- **WHEN** the ride is `Loading`, its group queue is empty and its single-riders line is empty
- **THEN** no passenger is seated and the ride is left unchanged

#### Scenario: An empty group queue still lets single riders top up

- **WHEN** the ride is `Loading`, its group queue is empty and single riders are waiting
- **THEN** no group is boarded, and the free seats are filled from the single-riders line
