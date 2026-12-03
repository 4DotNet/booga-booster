# Spec Delta

## Purpose

Defines what the central 3D visualization shows: the designed Turbo-Polyp-style ride
model with its backdrop and light poles, animated from live telemetry, and how it
degrades when the model or WebGL is unavailable.

## ADDED Requirements

### Requirement: Designed ride model

The visualization SHALL show the ride as designed in `designs/3d/ride-design.blend`: a
central mill carrying four arms, a hub motor at the end of each arm, and on each hub four
arms carrying two-seat gondolas, 16 gondolas in total.

#### Scenario: Model shown

- **WHEN** the visualization has loaded
- **THEN** the mill, four arms, four hubs and 16 two-seat gondolas of the designed model are visible

### Requirement: Arched mill arms

Each mill arm SHALL run from the central mill in one continuous arch that rises above the
height of the mill's arm mounts and comes back down to its hub, so the arm's highest
point lies between the mill and the hub.

#### Scenario: Arm silhouette

- **WHEN** the ride is viewed from the side at rest
- **THEN** each mill arm rises from the mill, peaks between the mill and its hub, and descends to the hub

### Requirement: Hubs hang under the arms

Each hub motor SHALL hang below the outer end of its mill arm, with its four hub arms
spreading out underneath the hub motor.

#### Scenario: Hub placement

- **WHEN** the ride is viewed from the side at rest
- **THEN** each hub motor sits below the end of its arm and its hub arms are below the hub motor

### Requirement: Gondolas ride on top of the hub arms

Each gondola SHALL sit on top of the outer end of its hub arm. It SHALL have a two-seat
bench in an enclosing shell and a single safety lap bar across the front of both seats.

#### Scenario: Gondola shape

- **WHEN** a gondola is viewed at rest
- **THEN** it stands on top of its hub arm, shows two seats side by side, and has one lap bar in front of them

### Requirement: Ride proportions preserved

The model SHALL keep the twin's ride proportions: the hub centres lie 6 m horizontally
from the mill axis, and the gondola pivots lie 2 m horizontally from their hub axis.

#### Scenario: Horizontal reach

- **WHEN** the model's pivots are measured at rest
- **THEN** every hub axis is 6 m from the mill axis and every gondola pivot is 2 m from its hub axis, measured horizontally

### Requirement: Backdrop and light poles

The visualization SHALL show a half-round backdrop behind the ride carrying the Booga
Booster artwork, and eight light poles around the ride.

#### Scenario: Scenery shown

- **WHEN** the visualization has loaded and the default camera view is shown
- **THEN** the whole ride, including the tops of the arches, is in view, with the backdrop artwork behind it and the light poles standing around it

### Requirement: Rig follows telemetry

The designed model's mill, hubs and gondolas SHALL turn exactly as the current
visualization's rig does: the mill and hubs at their signed sensed speeds, and the
gondolas free-running while the brake is released and held while it is engaged.

#### Scenario: Ride rotating

- **WHEN** the mill and hub speeds are non-zero
- **THEN** the mill and hubs of the model turn in the direction given by the sign of their speeds, at a rate reflecting those speeds

#### Scenario: Ride stopped

- **WHEN** the mill and hub speeds are zero
- **THEN** the mill and hubs of the model do not turn

#### Scenario: Brake engaged

- **WHEN** the gondola brake is engaged
- **THEN** each gondola holds its current angle relative to its hub arm

### Requirement: Lap bars follow restraint state

Each gondola's lap bar SHALL be lowered onto the seats while the gondola has at least one
occupied seat and every occupied seat in it is secured. Otherwise it SHALL be raised. The
bar SHALL move smoothly between the two positions instead of jumping.

#### Scenario: All riders secured

- **WHEN** a gondola has occupied seats and every occupied seat is secured
- **THEN** its lap bar moves down onto the seats and stays there

#### Scenario: A rider not secured

- **WHEN** a gondola has an occupied seat that is not secured
- **THEN** its lap bar is raised

#### Scenario: Empty gondola

- **WHEN** a gondola has no occupied seats
- **THEN** its lap bar is raised

#### Scenario: Restraints released for offloading

- **WHEN** a gondola's lap bar is down and its seats stop being secured
- **THEN** the bar swings up over a visible transition rather than jumping

#### Scenario: Reduced motion

- **WHEN** the user prefers reduced motion and a lap bar's target position changes
- **THEN** the bar moves to its new position without an animated transition

### Requirement: Safe degradation

The visualization SHALL remain a harmless, decorative element when it cannot render.
Without WebGL it stays empty. If the model fails to load, it shows the empty lit scene and
raises no error to the operator.

#### Scenario: No WebGL

- **WHEN** the visualization mounts where WebGL is unavailable
- **THEN** it renders an empty element hidden from assistive technology and does not attempt to load the model

#### Scenario: Model fails to load

- **WHEN** the model file cannot be fetched or parsed
- **THEN** the rest of the dashboard keeps working and no error dialog is shown
