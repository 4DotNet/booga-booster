## MODIFIED Requirements

### Requirement: Free capacity is measured in whole empty gondolas

Because a gondola seats two and members of different groups are never paired in the same gondola, the ride's free boarding capacity **for a group** SHALL be measured as its empty gondolas: an empty gondola offers two free seats to a boarding group, and a gondola already holding any passenger offers no free seats to another group. A group of `N` members needs `ceil(N / 2)` empty gondolas. Single riders are measured differently: every unoccupied seat, including the seat beside a lone rider, is available to them (see the `single-rider-loading` capability).

#### Scenario: Free seats come only from empty gondolas

- **WHEN** every gondola either is empty or already holds a passenger from an earlier group
- **THEN** the ride's free capacity for a new group is two seats per empty gondola, and the single free seat beside an earlier group's lone rider is not offered to another group

#### Scenario: A group needs whole gondolas

- **WHEN** a group of 3 is considered for boarding
- **THEN** it fits only when at least 2 empty gondolas are available, seating a pair in one and the remaining member alone in the other

#### Scenario: The seat beside a lone rider is offered to single riders

- **WHEN** a gondola holds an earlier group's lone rider and single riders are waiting
- **THEN** that free seat counts toward the capacity offered to single riders, though not toward a group's

### Requirement: The ride is full when no group in the look-ahead window fits

When neither the front group nor either of the next two groups in line fits the remaining free capacity — including when the ride has no empty gondola (fewer than two free seats) — the coordinator SHALL stop taking groups, take no further group, and treat the ride as full **for groups** for the current load. Groups beyond the third position in line SHALL NOT be considered. The same loading pass SHALL then top up any remaining free seats with single riders (see the `single-rider-loading` capability).

#### Scenario: No fitting group in the first three positions

- **WHEN** the front group and the next two groups all need more empty gondolas than remain
- **THEN** no group is taken, the ride is considered full for groups, and the group queue is left unchanged

#### Scenario: No empty gondola means immediately full

- **WHEN** the ride has no empty gondola remaining
- **THEN** the ride is considered full for groups and no group is taken, regardless of the waiting groups

#### Scenario: A fitting fourth group is not reached

- **WHEN** the first three groups in line do not fit but a fourth group further back would fit
- **THEN** the fourth group is not boarded and the ride is considered full for groups

#### Scenario: Free seats left after group loading go to single riders

- **WHEN** group loading has stopped because no group fits, free seats remain, and single riders are waiting
- **THEN** single riders are seated into those free seats in the same pass
