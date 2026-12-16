# Design

## Context

See `proposal.md` for the motivation and `specs/` for the observable behaviour. The current
state that shapes the approach:

- **A guest exists twice.** In the Queue module a guest is a `Person` (number, name, weight)
  inside a `QueuedGroup` inside the `RideQueue` aggregate. When the DigitalTwin's
  `RideLoadingCoordinator` takes a group via `IRideQueueService.TakeGroupAsync`, it maps
  every `PersonDto` to a bare `PassengerWeight`, and `Ride.BoardGroup` wraps each weight in a
  `Passenger`. Everything except the weight is lost at that boundary today.
- **The queue has no clock per group.** `QueuedGroup` does not record when it joined.
  `RideQueueService` already has an injected `TimeProvider`.
- **Felt G already exists per gondola.** `Gondola.UpdateGForces` computes `LateralG` and
  `ForwardG` (horizontal, in g) on every physics tick. Gravity (1 g, vertical) is not yet
  folded in. `RideParameters.MaxGForce` = 4.5 g is the documented `G_max` (docs/05 §5.7).
  The over-G interlock in docs/05 is **not** implemented, so the ride can run past `G_max`.
- **Physics runs at a fixed 1/120 s step**, but only while `Ride.IsRunning` (`Started`,
  `Stopping`, `EmergencyStop`). Every numeric constant in `DigitalTwin/**/Domain/*.cs` must
  live in `RideParameters.cs` (`physics-guard` hook).
- **Contract surfaces.** The queue status reaches the Angular app by HTTP polling
  (`/api/rides/{id}/queue`, `QueueStateService`). Ride telemetry reaches it over SSE
  (`RideTelemetry` → `mapRideTelemetry` → `RideStateService`). There is also a client-side
  simulated telemetry source and test fakes that produce the same model.
- **Two boarding paths.** Queue-driven `BoardGroup`, and the manual `BoardPassenger` endpoint,
  which takes only an optional weight and samples one through `IRideEventSampler` otherwise.

## Goals / Non-Goals

**Goals:**

- Keep the experience model deterministic: the queue penalty is a pure function of the time
  source, and the ride effects are a pure function of state at the fixed step.
- Hand the ratings across the module boundary over the existing Abstractions contract,
  without new integration events.
- Keep all tuning values named, documented and in one place per module.

**Non-Goals:**

- Guests leaving the queue because they are unhappy (balking), or happiness affecting
  arrival rates.
- Nausea lowering happiness, or any other coupling between the two ratings beyond what the
  specs state.
- Keeping ratings after offloading (history, leaderboards, metrics per guest).
- Per-seat or per-gondola ratings in the telemetry or the UI (only aggregates).
- Implementing the docs/05 over-G interlock (auto power reduction).

## Decisions

### D1. Queue happiness is computed lazily from the join instant, not ticked

`QueuedGroup` gets a `JoinedAt` (`DateTimeOffset`) set from `TimeProvider.GetUtcNow()` in
`RideQueueService` when it enqueues. `Person` stores its **arrival** happiness. Its
*current* happiness is a pure function of the waited time `w`:

```
loss(w) = 0                               for w ≤ T_grace
loss(w) = A · (e^((w − T_grace) / τ) − 1) for w > T_grace
happiness(w) = clamp(arrival − loss(w), 0, 100)
```

Starting values: `T_grace` = 5 min (from the request), `A` = 2 points, `τ` = 3 min. That
gives a loss of about 0.8 points at 6 min, 8.6 at 10 min and 54 at 15 min, so a guest who
arrived happy is near 0 after roughly 16 minutes. The constants live in the Queue
module's Domain (e.g. a static `GuestExperience` parameters class next to `Person`), not in
`RideParameters`. They are queue behaviour, not ride physics.

*Alternative:* a background tick that lowers every waiting person's happiness. Rejected:
it adds a timer loop, lock contention on the `RideQueue`, and state that drifts with the
tick rate. The closed form is exact, cheap and trivially testable with `FakeTimeProvider`.

### D2. Ratings are validated values on `Person` and `Passenger`; each module owns its own

Both `Person` (Queue) and `Passenger` (DigitalTwin) get `Happiness`, `PreferredIntensity` and
`Nausea` as `double` in `[0, 100]`. Construction validates the range and throws
`DomainValidationException`. Mutation on `Passenger` goes through intent-revealing methods
(`AdvanceExperience(...)`, `SufferOverGEpisode()`) that clamp. `Person` stays immutable apart
from the derived current happiness.

*Alternative:* a shared `Rating` value object in `Shared/Core`. Rejected: `Shared/` must not
hold module logic. The two modules' rules differ (decay in the queue, evolution on the
ride), and the shared part is a one-line clamp.

### D3. Ratings cross the boundary through `PersonDto`

`PersonDto` gains `Happiness` (current, after the wait penalty), `PreferredIntensity` and
`Nausea`. `TakeGroupAsync` snapshots happiness at the moment of taking, using the same
`TimeProvider` reading for the whole group. `RideLoadingCoordinator` maps each `PersonDto` to
a new DigitalTwin domain value `PassengerProfile(PassengerWeight Weight, double Happiness,
double PreferredIntensity, double Nausea)`. `IRideStore.BoardGroup` and `Ride.BoardGroup`
take `IReadOnlyList<PassengerProfile>` instead of `IReadOnlyList<PassengerWeight>`.

For the manual `BoardPassenger` path, `IRideEventSampler` gains `NextPassengerProfile(weight)`.
It draws happiness from `[65, 85]` and intensity from `[50, 100]` with nausea 0, the same
rules as the queue, through the seedable sampler. The bounds are `RideParameters`
constants. `Passenger.OfWeight` (used by tests) uses fixed midpoint defaults (happiness 75,
intensity 75, nausea 0) from `RideParameters`.

*Alternative:* an integration event carrying the ratings. Rejected: boarding is already a
synchronous `TakeGroupAsync` call over `Queue.Abstractions`. A second channel would race
with it.

### D4. Ride intensity = total felt load as a percentage of `G_max`

```
feltG     = √(LateralG² + ForwardG² + 1²)
intensity = clamp(100 · feltG / G_max, 0, 100)
```

`Gondola` computes `FeltG` and `Intensity` in `UpdateGForces`. Using the total felt load,
gravity included, matches docs/05 ("felt load pulses between ~1.0 g and ~2.8 g") and the
request's wording ("50 % of the max allowed G-forces" = 2.25 g). A consequence: a gondola at
rest reads intensity ≈ 22. That is harmless, because experience only evolves while the
ride is running.

*Alternative:* horizontal G only, or `(feltG − 1) / (G_max − 1)`. Rejected. Neither
matches "percentage of the maximum allowed G-force" as literally as this definition does,
and the docs already talk about total felt load.

### D5. Experience evolves on the physics tick, inside the gondola

While `Ride.IsRunning`, `Gondola.AdvancePhysics` calls, after `UpdateGForces`, an
`AdvanceRiderExperience(dt)` that does three things.

1. **Match → happiness.** For each seated passenger, with `Δ = intensity − preferred`:
   `dH/dt = R_match · e^(−(Δ/σ)²)`. `R_match` = 1 point/s, `σ` = 10 points. At `Δ = 20` the
   factor is e⁻⁴ ≈ 0.018, so "negligible beyond ~20 points" holds. A matched 30 s ride gives
   about +30 happiness ("significantly happier").
2. **Overshoot → nausea.** Each `Passenger` keeps its own uninterrupted overshoot timer `t_o`.
   While `Δ ≥ 30`: `dN/dt = R_nausea · e^(t_o / τ_nausea)`, with `R_nausea` = 0.5 points/s and
   `τ_nausea` = 4 s. That gives about 3.4 points after 4 s, 22 after 10 s and 83 after 15 s.
   When `Δ < 30`, `t_o` resets to 0.
3. **Over-G episodes.** `Gondola` keeps `_overGSeconds` and an `_overGEpisodePenalised`
   flag. While `feltG ≥ G_max` it accumulates. The first tick on which it exceeds 1 s adds
   25 nausea to every seated passenger and sets the flag. Dropping below `G_max` resets
   both, so the next episode can count.

Integration is explicit Euler at the fixed step, which is deterministic. The step error is
irrelevant for ratings. All seven constants (`R_match`, `σ`, overshoot threshold,
`R_nausea`, `τ_nausea`, over-G duration, over-G penalty) go in `RideParameters` and are
derived in a new `docs/06-rider-experience.md`. The rating bounds and the arrival ranges
for the sampler go there too.

*Alternative:* evolve experience in `Ride.Advance` by iterating seats. Rejected: the gondola
already owns the felt-G sensors and both seats, so keeping it there avoids exposing
intensity just to read it back.

### D6. Aggregates on the wire are nullable averages

- **Queue:** `GetQueueStatusResponse` gains `double? AverageHappiness`, the mean of the
  per-person current happiness, `null` when empty. Mapping is done in the query handler
  from one `TimeProvider` reading.
- **Telemetry:** a new record `RiderExperienceTelemetry(int RiderCount, double?
  AverageHappiness, double? AveragePreferredIntensity, double? AverageNausea)` is added to
  `RideTelemetry` as `RiderExperience`, built in `Ride.ToTelemetry()` from the same
  snapshot.
- **DTO placement:** follow the `dto-organization` skill for the new record. CLAUDE.md lists
  the DigitalTwin telemetry records at the Abstractions root as a known discrepancy to fix
  when touched. Moving them is a C#-namespace-only refactor (the JSON is unchanged), done as
  its own `refactor:` commit before the feature commits so the feature diff stays readable.
- Every change goes through the `api-contract-guardian` agent, so the C# records and the
  TypeScript DTOs, mappers and fakes change together.

### D7. Frontend: one presentational panel fed by the two existing stores

A new `bb-rider-experience-panel` lives in `ride-dashboard/panels/rider-experience-panel/`.
It has four `input<number | null>()`s and no service access, and the dashboard passes
`queueState.averageHappiness()` and the three rider averages from `RideStateService`. It is
placed in the right rail directly after `bb-gondola-panel`.

- Uses PrimeNG 22 `p-progressbar` (`primeng` MCP checked first, `validate_usage` run). Each
  bar gets an explicit accessible name, `aria-valuenow`/`min`/`max`, and the numeric value as
  visible text. `null` renders as an empty bar plus visible "no data" text.
- `QueueStatusDto`/`QueueStatus` gain `averageHappiness: number | null`. The ride telemetry
  stream DTO, `RideTelemetry` model and `mapRideTelemetry` gain `riderExperience`. The
  simulated source and the test fakes emit a well-defined idle value (count 0, averages
  `null`).
- Updates follow the existing pattern: signals, `OnPush`, polite live region at panel level
  (spec "Telemetry updates are announced accessibly").

### D8. Observability stays within the existing plumbing

No new handlers are introduced. `GetQueueStatusQueryHandler.EnrichActivityWithResponse`
adds the average happiness as a span tag. No per-tick metrics are added: they would emit
at 120 Hz for little value.

## Risks / Trade-offs

- **[Tuning feels wrong in a live demo]** → Every rate and time constant is a named,
  documented constant. Changing a value is a one-line edit plus a doc update. Tests assert
  the spec's shape (monotonic, accelerating, threshold, cap), not specific tuned numbers,
  except where the spec fixes a value (5 min, 30 points, 1 s, 25 points).
- **[Riders on a ride that cannot reach `G_max` never meet 100 % preferences]** → Accepted,
  and intended. A thrill seeker on a tame ride stays merely content. The aligned-peak felt
  load (~2.8 g in docs/05) means most guests with preference around 60 are the easiest
  to please.
- **[Felt-G beat makes happiness gain jittery]** → The happiness rate is integrated over
  time, so the beat averages out. No smoothing filter is introduced (one fewer constant and
  state variable).
- **[Changing `BoardGroup`'s signature ripples through tests]** → The change is mechanical.
  `PassengerProfile` gets a `FromWeight` convenience factory with the default ratings so
  existing tests change minimally.
- **[In-flight `replace-primeng-with-angular-material` change]** → If that change lands
  first, the panel swaps `p-progressbar` for `mat-progress-bar`. The panel is small and
  presentational, so the swap is local. Whoever applies the second change resolves it.
- **[Queue status payload grows]** → Three numbers per waiting person. Negligible at the
  queue's bounded size.

## Migration Plan

Purely additive. New DTO fields are new JSON properties that older clients ignore. No
persisted data, no migrations. Rollback is reverting the PR.

## Open Questions

- The tuning values in D1 and D5 (`A`, `τ`, `R_match`, `σ`, `R_nausea`, `τ_nausea`) are
  first estimates. They may be adjusted after the first demo run without changing the specs
  or tasks.
