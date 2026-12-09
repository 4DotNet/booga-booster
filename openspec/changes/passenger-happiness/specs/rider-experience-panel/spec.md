# Spec Delta

## Purpose

Defines the dashboard's Rider Experience panel, which shows the operator at a glance how
happy the waiting guests and the riders are, how much intensity the riders want, and how
nauseous they are.

## ADDED Requirements

### Requirement: Rider Experience panel sits under the Gondolas panel

The dashboard's right (telemetry) rail SHALL include a panel titled "Rider Experience", placed directly below the Gondolas panel.

#### Scenario: Panel placement

- **WHEN** the dashboard is rendered
- **THEN** the right rail contains a "Rider Experience" panel immediately after the Gondolas panel

#### Scenario: Narrow viewport

- **WHEN** the dashboard is shown on a viewport narrower than 1024px
- **THEN** the Rider Experience panel stays directly after the Gondolas panel in the stacked telemetry column

### Requirement: Panel shows four progress bars

The panel SHALL show four labelled progress bars on a 0–100 scale, in this order: "Queue happiness" (average happiness of everyone in the queue), "Rider happiness" (average happiness of everyone on the ride), "Rider intensity" (average preferred intensity of everyone on the ride) and "Rider nausea" (average nausea of everyone on the ride). Each bar SHALL also show its value as a whole-number percentage.

#### Scenario: Values are shown

- **WHEN** the queue's average happiness is 72.4 and the riders' averages are happiness 81.6, preferred intensity 64.0 and nausea 12.5
- **THEN** the bars read Queue happiness 72 %, Rider happiness 82 %, Rider intensity 64 % and Rider nausea 13 %

### Requirement: Bars follow live data

The queue-happiness bar SHALL update whenever the queue status is refreshed, and the three rider bars SHALL update with every telemetry snapshot received.

#### Scenario: Rider bars update from telemetry

- **WHEN** a telemetry snapshot arrives whose average rider nausea differs from the previous one
- **THEN** the Rider nausea bar shows the new value without a page reload

### Requirement: Empty states are explicit

When nobody is waiting, the queue-happiness bar SHALL indicate that there are no guests waiting instead of showing 0 %. When nobody is on the ride, the three rider bars SHALL indicate that there are no riders instead of showing 0 %.

#### Scenario: Empty ride

- **WHEN** the telemetry reports no passengers on board
- **THEN** Rider happiness, Rider intensity and Rider nausea each show a "no riders" state and no percentage

#### Scenario: Empty queue

- **WHEN** the queue status reports no average happiness
- **THEN** Queue happiness shows a "no guests waiting" state and no percentage

#### Scenario: Queue data not available

- **WHEN** the queue status has not been loaded yet or the last attempt to load it failed
- **THEN** Queue happiness shows a "queue data unavailable" state and no percentage, never "no guests waiting"

### Requirement: Panel is accessible

Each bar SHALL expose an accessible name matching its label and its current value as a percentage (or its empty state), SHALL not rely on colour alone to convey its value, and the panel SHALL announce updates politely without overwhelming assistive technology. The panel SHALL pass an AXE audit with no WCAG AA violations.

#### Scenario: Accessible names carry the unit

- **WHEN** the Rider nausea bar shows 13 %
- **THEN** assistive technology reads it as "Rider nausea" with a value of 13 percent

#### Scenario: Automated accessibility audit

- **WHEN** an AXE audit runs against the panel in populated and empty states
- **THEN** no violations are reported
