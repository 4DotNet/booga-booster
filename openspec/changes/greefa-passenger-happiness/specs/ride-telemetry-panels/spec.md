# Spec Delta

## ADDED Requirements

### Requirement: Rider experience panel

The telemetry rail SHALL include a Rider Experience panel placed directly below the
gondola panel. It SHALL show four labelled progress bars on a 0–100 scale: *Queue
happiness* (average happiness of everyone waiting in the queue), *Rider happiness*,
*Rider intensity* (average preferred intensity) and *Rider nausea*, the last three
averaged over everyone seated on the ride.

#### Scenario: Panel placement

- **WHEN** the dashboard is rendered
- **THEN** the Rider Experience panel is the panel immediately following the gondola panel in the telemetry rail

#### Scenario: Bars reflect the averages

- **WHEN** the queue reports an average happiness of 72 and the telemetry reports rider averages of happiness 81, preferred intensity 64 and nausea 12
- **THEN** the four bars show 72, 81, 64 and 12 respectively, each with its numeric value visible

#### Scenario: Nobody waiting or nobody seated

- **WHEN** an average is absent because nobody is in the queue or nobody is seated
- **THEN** the corresponding bar shows an empty bar with a "no data" text instead of a misleading 0

#### Scenario: Live updates

- **WHEN** a new telemetry frame or queue status arrives with different averages
- **THEN** the bars update without a page reload

### Requirement: Rider experience bars are accessible

Each Rider Experience bar SHALL expose an accessible name, its current value, and its
0–100 range to assistive technology. Its value SHALL also appear as text, so the bar does
not rely on colour or bar length alone. The panel SHALL pass AXE checks at WCAG AA.

#### Scenario: Screen reader reads a bar

- **WHEN** a screen reader focuses or reads the Rider nausea bar showing 12
- **THEN** it announces the name "Rider nausea", the value 12 and the range 0 to 100

#### Scenario: AXE check

- **WHEN** the axe-core spec runs against the rendered panel with data and without data
- **THEN** it reports no WCAG AA violations
