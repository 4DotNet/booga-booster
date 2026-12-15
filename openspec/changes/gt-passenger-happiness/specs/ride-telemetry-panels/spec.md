## ADDED Requirements

### Requirement: Rider experience panel

The telemetry rail SHALL include a Rider Experience panel, placed directly below the gondola panel. It SHALL show four labelled progress bars on a 0–100 scale:

- **Queue happiness**: the average happiness of everyone waiting in the queue.
- **Rider happiness**: the average happiness of everyone on the ride.
- **Rider intensity**: the average preferred intensity of everyone on the ride.
- **Rider nausea**: the average nausea of everyone on the ride.

Each bar SHALL show its value as a whole number next to its label. When there is no one to average over, a bar SHALL show that state in text (for example "No one waiting" or "No riders") instead of a value of 0. Each bar SHALL expose its label, its 0–100 range and its current value (when present) to assistive technology. Nausea, the one metric where a high value is bad, SHALL be visually distinguished from the other bars by more than color alone.

#### Scenario: Panel placement

- **WHEN** the dashboard is rendered
- **THEN** the Rider Experience panel appears in the right telemetry rail directly after the gondola panel

#### Scenario: Values shown

- **WHEN** the queue's average happiness is 71.6 and the riders' average happiness, preferred intensity and nausea are 80.2, 74.5 and 12.4
- **THEN** the panel shows Queue happiness 72, Rider happiness 80, Rider intensity 75 and Rider nausea 12, each with a bar filled to that proportion of 100

#### Scenario: Nobody on the ride

- **WHEN** nobody is on the ride
- **THEN** the three rider bars show "No riders" instead of a number and expose no current value
- **AND** the Queue happiness bar still shows the queue average when people are waiting

#### Scenario: Nobody waiting

- **WHEN** nobody is waiting in the queue
- **THEN** the Queue happiness bar shows "No one waiting" instead of a number

#### Scenario: Accessible progress bars

- **WHEN** an AXE audit is run against the rendered panel, with and without values
- **THEN** no violations are reported, and each bar has an accessible name that matches its visible label
