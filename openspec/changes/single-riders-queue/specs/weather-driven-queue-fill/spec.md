## MODIFIED Requirements

### Requirement: Default arrival rate when weather is not yet integrated

Until the Weather module is integrated, the fill service SHALL use a configurable fixed arrival rate for the group queue — by default between 4 and 8 people per fill cycle (one cycle per minute) — partitioned into a variety of group sizes. The bounds and interval SHALL be configurable. Single riders arrive on top of this budget, from their own configurable bounds (by default 1 to 3 per cycle), as the `single-riders-queue` capability describes; they never count against the group budget.

#### Scenario: Default rate enqueues 4 to 8 people per cycle

- **WHEN** a fill cycle runs with the default configuration and the group queue is below capacity
- **THEN** between 4 and 8 people are enqueued into the group queue that cycle, split across one or more groups whose sizes vary

#### Scenario: Single riders arrive on top of the group budget

- **WHEN** a fill cycle runs with the default configuration and both lines are below capacity
- **THEN** between 4 and 8 people join the group queue and, separately, between 1 and 3 single riders join the single-riders line

### Requirement: Filling respects a maximum queue length

The fill service SHALL NOT grow a ride's group queue beyond its configured maximum length, nor its single-riders line beyond that line's own configured maximum. Each line's capacity governs only its own arrivals: when the group queue is at capacity that ride SHALL receive no further groups until space is freed by boarding, and when the single-riders line is at capacity it SHALL receive no further single riders until space is freed, while the other line keeps filling.

#### Scenario: No arrivals added at capacity

- **WHEN** a fill cycle runs against a ride whose group queue is already at its maximum length
- **THEN** no groups are enqueued for that ride and its group queue length is unchanged

#### Scenario: A full group queue does not stop single riders

- **WHEN** a fill cycle runs against a ride whose group queue is full but whose single-riders line has room
- **THEN** no groups are enqueued, and single riders still join the single-riders line

#### Scenario: A full single-riders line does not stop groups

- **WHEN** a fill cycle runs against a ride whose single-riders line is full but whose group queue has room
- **THEN** no single riders are enqueued, and groups still join the group queue
