## Why

Today a guest is only a number, a name and a weight. Once seated, the twin even drops the
name and keeps just the weight. The twin can tell an operator how hard the ride pulls, but
not how the people in the line or on the ride feel about it. Giving every guest a
**happiness**, a **preferred ride intensity** and a **nausea** rating turns the ride into
something the operator runs *for people*. A long wait, a ride that is too tame for thrill
seekers or too wild for cautious guests, and over-G moments all show up in how the guests
feel. A new Rider Experience panel makes that visible live.

## What Changes

- **Three ratings per guest.** Every person carries `Happiness`, `PreferredIntensity` and
  `Nausea`, each a value in `[0, 100]` (0 = very sad / likes it gentle / not nauseous,
  100 = extremely happy / likes it maximal / extremely nauseous).
- **Values on arrival.** When a person is generated for the queue, happiness is drawn
  uniformly from `[65, 85]`, preferred intensity from `[50, 100]` (through the seedable
  `IPersonGenerator`), and nausea starts at `0`.
- **Long waits make guests unhappy.** Each queued group records when it joined the line
  (through `TimeProvider`). Once a person has waited longer than **5 minutes**, their
  happiness falls, and it falls faster the longer they wait (exponential decay).
- **Ratings travel with the guest onto the ride.** The ratings, with the happiness the
  guest has left after the wait, are handed from the Queue module to the DigitalTwin when a
  group boards. Each seated `Passenger` keeps them.
- **Ride intensity.** A gondola's *intensity* is the felt load its riders experience, as a
  percentage of the maximum allowed G-force (`G_max` = 4.5 g, `RideParameters.MaxGForce`).
- **A matching ride makes riders happy.** While the ride runs, a rider whose gondola
  intensity is close to their preferred intensity becomes significantly happier: a 50 %
  rider around 50 % of `G_max`, a 100 % rider when the ride touches `G_max`.
- **An overly intense ride makes riders nauseous.** A rider whose gondola intensity exceeds
  their preference by **30 percentage points or more** gains nausea. The rate grows
  exponentially the longer the overshoot lasts.
- **Over-G episodes.** Each time a gondola stays at or above `G_max` for longer than
  **1 second**, every rider in it gains **25 nausea points** (capped at 100). The gondola
  must drop below `G_max` again before the next episode can count.
- **Aggregates on the wire.** The queue status gains the average happiness of everyone
  waiting. The ride telemetry gains a rider-experience summary: average happiness, average
  preferred intensity and average nausea of everyone seated.
- **Rider Experience panel.** A new panel in the right telemetry rail, directly under the
  Gondolas panel, shows four progress bars: *Queue happiness*, *Rider happiness*,
  *Rider intensity* and *Rider nausea*.
- **Additive contract change.** The new DTO fields are additive. Existing clients keep
  working. No breaking changes.

## Capabilities

### New Capabilities

- `rider-experience`: The guest experience model. It defines the three ratings and their
  range, the starting values, how waiting in the queue lowers happiness, how ratings carry
  over at boarding, how ride intensity is derived from felt G, and how intensity matching,
  overshoot and over-G episodes change happiness and nausea while riding.

### Modified Capabilities

- `ride-queue`: The queue records when each group joined it, and the queue status reports
  each person's ratings plus the average happiness of everyone waiting.
- `ride-telemetry-streaming`: The full telemetry payload also carries a rider-experience
  summary (rider count, average happiness, average preferred intensity and average nausea
  of the seated riders).
- `ride-telemetry-panels`: The telemetry rail gains a Rider Experience panel under the
  Gondolas panel, with four accessible progress bars.

## Impact

- **Queue module:** `Person` (new ratings), `QueuedGroup` (enqueued-at timestamp),
  `PersonGenerator` (seeded draws), a wait-time happiness function, `PersonDto` and
  `GetQueueStatusResponse` (new fields), `RideQueueService` (passes `TimeProvider` time).
- **DigitalTwin module:** `Passenger` (ratings and their per-tick evolution), `Gondola`
  (felt-G intensity and over-G episode tracking), `Ride.BoardGroup` and
  `RideLoadingCoordinator` (carry ratings instead of weight only), `RideParameters` (all
  new constants), `RideTelemetry` plus a new rider-experience telemetry record.
- **Docs:** a new `docs/06-rider-experience.md` that derives the new constants, plus
  entries in `docs/appendix-parameters.md`.
- **Angular app:** queue and telemetry DTOs, their mappers, the simulated and fake
  telemetry sources, and a new `rider-experience-panel` component wired into the
  dashboard's right rail.
- **Tests:** xUnit v3 tests for Queue and DigitalTwin (≥ 80 % line coverage held), and
  Vitest plus axe specs for the new panel.
- **No new dependencies, no new integration events, no persistence changes.** Ratings live
  only as long as the guest is in the queue or on the ride. After offloading they are gone.
