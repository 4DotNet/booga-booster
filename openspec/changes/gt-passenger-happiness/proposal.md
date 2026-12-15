## Why

Right now a guest is only a name and a weight. The twin can tell an operator how fast the ride
spins and how hard it pulls, but not whether the people on it, or the people waiting for it,
are having a good time. Each person gets three experience ratings: **happiness**,
**preferred ride intensity** and **nausea**. These turn the twin from a pure physics model
into a ride the operator *runs for people*. Driving gently, driving hard and letting the line
grow too long all show up in how the guests feel, and the operator sees it live.

## What Changes

- **Three ratings per person.** Every person carries `Happiness`, `PreferredIntensity` and
  `Nausea`. Each is a rating in `[0, 100]`, where 0 is the lowest (very sad / wants a gentle
  ride / not nauseous) and 100 the highest (extremely happy / wants the maximum / extremely
  nauseous).
- **Initial values on arrival.** A new person starts with a random happiness in `[65, 85]`
  and a random preferred intensity in `[50, 100]`, both drawn through the seedable
  `IPersonGenerator`. Nausea always starts at 0.
- **Waiting makes people unhappy.** A person who has waited in the queue longer than
  **5 minutes** loses happiness at a rate that grows exponentially with the time waited
  beyond those 5 minutes.
- **Ride intensity.** Each gondola gets an *intensity*: its felt load as a percentage of
  the maximum allowed G-force (`G_max`, 4.5 g), smoothed over a short window so the ride's
  natural G "beat" does not jerk the ratings around.
- **A good match makes riders happy.** A rider whose gondola intensity sits around their
  preferred intensity becomes significantly happier: 50 % riders around 50 % of `G_max`,
  100 % riders when the ride touches `G_max`.
- **Overdriving makes riders sick.** A rider whose gondola intensity exceeds their preference
  by **30 points or more** gains nausea at a rate that grows exponentially with how long the
  overshoot lasts.
- **Over-G episodes.** When a gondola's felt load stays at or above `G_max` for **longer
  than 1 second**, every passenger in it gains **25 nausea points**, once per episode.
- **The ratings travel with the person.** At boarding, the person's ratings as they stand
  when leaving the queue move from the Queue module into the DigitalTwin passenger.
- **Aggregates on the wire.** The queue status reports the people waiting's average
  happiness. The ride telemetry frame reports the riders' average happiness, average
  preferred intensity and average nausea.
- **Rider Experience panel.** A new panel in the right telemetry rail, under the Gondolas
  panel, with four labelled progress bars: *Queue happiness*, *Rider happiness*,
  *Rider intensity*, *Rider nausea*.

## Capabilities

### New Capabilities

- `passenger-experience`: the three per-person ratings, their initial values, the queue-wait
  decay, gondola intensity, the intensity-match happiness gain, the overshoot nausea, the
  over-G nausea episodes, the hand-over at boarding, and the queue/ride averages exposed to
  consumers.

### Modified Capabilities

- `ride-telemetry-streaming`: the full telemetry payload gains the riders' experience
  averages.
- `ride-telemetry-panels`: the telemetry rail gains the Rider Experience panel.

## Impact

- **Queue module.** `Domain/Person.cs` (the three ratings), `Domain/QueuedGroup.cs`
  (when the group joined the queue, and current happiness derived from it),
  `Filling/PersonGenerator.cs` (initial values), new queue-experience constants, and
  `RideQueueService` (mapping, averages).
- **Queue.Abstractions.** `PersonDto` gains `Happiness`, `PreferredIntensity`, `Nausea`.
  `GetQueueStatusResponse` gains `AverageHappiness`. Both changes are additive.
- **DigitalTwin module.** `Domain/RideParameters.cs` (all rider-experience constants),
  `Domain/Passenger.cs` (an experience value), `Domain/Gondola.cs` (smoothed intensity,
  over-G episode timer, applying the experience per tick), `Domain/Ride.cs` /
  `Domain/GreatMill.cs` (averages), `Application/RideLoadingCoordinator.cs` (passes the
  ratings on at boarding).
- **DigitalTwin.Abstractions.** A new `RiderExperienceTelemetry` record on `RideTelemetry`
  (additive).
- **Docs.** New `docs/06-passenger-experience.md` with the model and how its constants are
  derived. `docs/appendix-parameters.md` gains the baseline values.
- **Frontend.** Queue DTO/model mapping, ride telemetry DTO/model mapping, and a new
  `ride-dashboard/panels/rider-experience-panel` mounted in `ride-dashboard.html`.
- **Tests.** `Queue.Tests`, `DigitalTwin.Tests` and Angular specs, including an axe spec for
  the new panel.
- **Contract.** Every wire change is additive. The DTOs on both sides go through
  `api-contract-guardian`.
- **Related in-flight changes.** `single-riders-queue` also extends `PersonDto` and
  `GetQueueStatusResponse`, and `replace-primeng-with-angular-material` changes the mandated
  component library. Whichever lands later rebases onto the other. See design.md.
