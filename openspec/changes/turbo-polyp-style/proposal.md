# Proposal

## Why

The ride is designed as a low-slung rig: the central mill sits on the ground and four
straight arms run out level to the hub motors. The ride the twin is meant to represent
is a *Turbo Polyp*-style ride, whose shape is its signature: big arms arching up from the
central mill and down to the hubs, hubs hanging under the arm tips, and gondolas riding
on top of the hub arms with a lap bar each. The dashboard visualization still draws
placeholder boxes, so neither the current design nor the intended one is visible to the
operator. This change makes the design and the dashboard show the ride as it is meant to
look. It comes before `ride-light-show`, which decorates that model with lights.

## What Changes

- **Redesign the ride model** in `designs/3d/ride-design.blend` (through the Blender MCP
  server) into a Turbo-Polyp-style rig:
  - Each of the four mill arms runs from the central mill in a large arch, up and back
    down to its hub.
  - Each hub motor hangs under the end of its arm, and its four hub arms spread out
    beneath it.
  - Each of the 16 gondolas sits on top of its hub arm and looks like a real ride
    gondola: a shell with a two-seat bench, plus one safety lap bar across the front
    that swings down onto the riders' laps.
  - The pivot hierarchy, the counts (4 arms, 4 hubs, 16 gondolas of 2 seats) and the
    horizontal reach (6 m mill arm, 2 m hub arm) stay as they are. The existing
    decorative bulb strings are re-laid along the new arm shapes. The backdrop, floor
    and light poles stay.
- **Export the design to a web model** with a reproducible export script, and **render it
  in the dashboard** in place of the hand-built boxes. The mill, hubs and gondolas keep
  turning from live telemetry exactly as today.
- **Animate the lap bars from restraint telemetry:** a gondola's bar is down while every
  occupied seat in it is secured, and up otherwise. This needs no backend change: the
  seat state is already on the telemetry stream.
- **Amend `ride-light-show`** so that it builds on this change: it extends the export
  script and model loader added here instead of introducing them, and its bulbs follow
  the arched arms. The `ride-3d-scenery` capability moves from that change into this one.
- **Physics unchanged:** no constant in `RideParameters`, no derivation in `docs/` and no
  backend code changes. The arch raises the hubs but adds no physical effect the
  simulation models.
- **BREAKING (visual only):** the 3D geometry and camera framing of the visualization
  change; there are no API, telemetry or data-contract changes.

## Capabilities

### New Capabilities

- `ride-3d-scenery`: what the central 3D visualization shows. This covers the designed
  Turbo-Polyp ride model with its backdrop and light poles, the rig animated from
  telemetry, the gondola lap bars following restraint state, and safe degradation when
  WebGL or the model is unavailable. (This capability was drafted in `ride-light-show`
  and moves here.)

### Modified Capabilities

<!-- none: ride-dashboard-layout's "Central ride visualization" (a mill with 16 gondolas
reflecting live rotation) and motor-direction-control's rotation requirements still
hold unchanged for the new model. -->

## Impact

- `designs/3d/ride-design.blend`: the rig is reshaped (arched arms, hanging hubs, new
  gondolas with lap bars). New `designs/3d/export_web_model.py` is run inside Blender.
- Angular app, `ride-dashboard/visualization/`:
  - The visualization component is reworked.
  - New scenery modules (model loading, pivot lookup, lap-bar driver) come with Vitest
    specs.
  - The visualization gets a new per-gondola input derived from the existing seat
    states.
  - `ride-dashboard.html` passes that input in.
- New static asset `public/3dmodels/booga-booster.glb`; the unused
  `public/3dmodels/boogabooster.fbx` is removed.
- `openspec/changes/ride-light-show/`: the proposal, design and tasks are amended, and
  its `ride-3d-scenery` spec is removed (now owned here).
- No backend, API, telemetry-contract or physics changes. No new npm dependencies
  (three.js already ships the GLTF loader).
