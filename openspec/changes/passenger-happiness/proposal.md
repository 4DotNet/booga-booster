# Proposal: passenger-happiness

## Why

The twin simulates the ride's mechanics in detail but its guests are just a name and a
weight: nothing tells the operator whether the people waiting and riding are having a good
time. Giving every guest a mood — happiness, a preferred ride intensity and nausea — that
reacts to waiting time and to the G-forces actually felt turns operating the ride into a
balancing act (fast enough to thrill, not so fast it sickens) and gives the dashboard a
guest-centred view next to the mechanical telemetry.

## What Changes

- Every person generated for the queue gets three ratings on a 0–100 scale:
  - **Happiness** — starts uniformly random in [65, 85].
  - **Preferred ride intensity** — uniformly random in [50, 100], fixed for the guest's visit.
  - **Nausea** — always starts at 0.
- **Waiting erodes happiness.** Once a guest has waited longer than 5 minutes, their
  happiness decays exponentially with the extra waiting time.
- **The mood boards with the guest.** When a group boards, each passenger carries their
  current happiness, preferred intensity and nausea onto the ride.
- **Riding changes the mood.** Every simulation tick, each passenger's experienced intensity
  is the felt G-force of their gondola as a percentage of the ride's maximum allowed G-force
  (`RideParameters.MaxGForce`):
  - happiness rises significantly while the experienced intensity is close to the guest's
    preferred intensity (a guest preferring 50 % peaks near 50 % of max G; one preferring
    100 % peaks when the ride touches max G);
  - when the experienced intensity exceeds the preferred intensity by at least 30 points,
    nausea grows exponentially for as long as that lasts;
  - every time a gondola holds the maximum allowed G-force for longer than 1 second, each of
    its passengers gains 25 nausea points (once per such episode).
  - All ratings are clamped to [0, 100].
- **Telemetry and queue status expose the averages.** The queue status reports the average
  happiness of everyone waiting; the ride telemetry stream reports the average happiness,
  preferred intensity and nausea of everyone on board.
- **New Rider Experience panel** in the dashboard's right (telemetry) rail, directly under
  the Gondolas panel, with four labelled progress bars: Queue happiness, Rider happiness,
  Rider intensity and Rider nausea.
- Wire contract additions only (new fields); no existing field changes meaning. Not breaking.

## Capabilities

### New Capabilities

- `guest-mood`: the three mood ratings of a guest, their value range, how they are
  initialised when a guest joins the queue, how happiness decays while waiting, and the
  queue's average-happiness reading.
- `rider-experience`: how a boarded passenger's mood evolves with the felt intensity of the
  ride (happiness reward, mismatch nausea, max-G nausea penalty) and the per-ride averages
  published in telemetry.
- `rider-experience-panel`: the dashboard's Rider Experience panel — placement, its four
  progress bars, empty states and accessibility.

### Modified Capabilities

<!-- None: boarding, queueing and telemetry streaming keep their existing requirements; the
     new behaviour is owned by the new capabilities above. -->

## Impact

- **Queue module** — `Person` gains the three ratings (value object) and an enqueue time;
  `PersonGenerator` draws the initial values from its seeded randomizer; happiness decay is
  evaluated against the injected `TimeProvider`. `PersonDto` and `GetQueueStatusResponse`
  gain fields (`Queue.Abstractions`).
- **DigitalTwin module** — `Passenger` carries the mood; a new domain service evolves it in
  the deterministic tick; `RideLoadingCoordinator` maps the mood from `PersonDto`; new
  constants in `RideParameters` with their rationale in a new `docs/` page; `RideTelemetry`
  gains a rider-experience summary record (`DigitalTwin.Abstractions`).
- **Angular app** — queue and telemetry models/mappers gain the new fields; a new
  `rider-experience-panel` component (PrimeNG `ProgressBar`) is added to the right rail.
- **Contract** — HTTP queue status and the SSE telemetry payload change together; goes
  through the `api-contract-guardian`.
- No new dependencies, no new integration events, no infrastructure changes.
