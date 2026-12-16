# Tasks

## 1. Queue module: guest ratings and wait penalty

- [ ] 1.1 Add the guest-experience parameters (rating bounds, arrival ranges `[65, 85]` / `[50, 100]`, `T_grace` 5 min, `A`, `τ`) as named constants in the Queue Domain (design D1). Verify the build is green.
- [ ] 1.2 Extend `Person` with validated `ArrivalHappiness`, `PreferredIntensity` and `Nausea` (each in `[0, 100]`, `DomainValidationException` otherwise) and a pure `HappinessAfter(TimeSpan waited)` implementing the D1 closed form with clamping. Verify with xUnit tests: out-of-range rejection, no loss at ≤ 5 min, strictly decreasing and accelerating loss at 6/7/8 min, clamp to 0 on very long waits.
- [ ] 1.3 Update `PersonGenerator` to draw happiness from `[65, 85]` and preferred intensity from `[50, 100]` through its seeded `Randomizer`, with nausea 0. Verify with tests: values are within range over many draws, and two generators with the same seed produce identical sequences.
- [ ] 1.4 Add `JoinedAt` to `QueuedGroup`, set by `RideQueueService` from `TimeProvider.GetUtcNow()` on enqueue. Verify with a `FakeTimeProvider` test that the instant is recorded and does not change when time advances.
- [ ] 1.5 Extend `PersonDto` with `Happiness`, `PreferredIntensity`, `Nausea`, and `GetQueueStatusResponse` with `double? AverageHappiness`. Map them in the status query and in `TakeGroupAsync`, using one `TimeProvider` reading per call so happiness includes the wait penalty. Tag the average on the GetQueueStatus activity (D8). Verify with tests: average of 60/70/80 is 70, empty queue gives `null`, after > 5 min both per-person and average values are below arrival, and a taken group's DTO carries the penalised happiness.
- [ ] 1.6 Run the Queue tests with coverage via the `test-runner` agent and verify the Queue library holds ≥ 80 % line coverage.

## 2. DigitalTwin: rider ratings, intensity and evolution

- [ ] 2.1 Write `docs/06-rider-experience.md` deriving the intensity definition (D4) and every experience constant (D5), add the constants to `docs/appendix-parameters.md`, and link the new doc from `docs/README.md`. Verify the docs render and every constant in 2.2 has a documented value and rationale.
- [ ] 2.2 Add all experience constants to `RideParameters.cs` (rating bounds, default ratings, arrival ranges, `R_match`, `σ`, overshoot threshold 30, `R_nausea`, `τ_nausea`, over-G duration 1 s, over-G penalty 25). Verify the build is green and the `physics-guard` hook accepts later Domain edits.
- [ ] 2.3 Extend `Passenger` with validated `Happiness`, `PreferredIntensity`, `Nausea` and an overshoot timer, plus intent-revealing `AdvanceExperience(double intensity, double dt)` (match gain + overshoot nausea, clamped) and `SufferOverGEpisode()`. Add `PassengerProfile` (with a `FromWeight` default factory). Verify with xUnit tests: matched 50/50 and 100/100 riders gain noticeably, a 100 rider at 50 does not, overshoot < 30 adds no nausea, sustained overshoot accelerates (2nd second > 1st), an interrupted overshoot restarts the rate, and values clamp at 0/100.
- [ ] 2.4 Add `FeltG` and `Intensity` to `Gondola` (computed in `UpdateGForces`, D4), and over-G episode tracking that calls `SufferOverGEpisode()` on seated passengers (D5). Call `AdvanceRiderExperience` from `AdvancePhysics`. Verify with tests: 2.25 g → 50, ≥ 4.5 g → 100, a 3 s episode adds exactly 25, a 0.8 s touch adds 0, two 1.5 s episodes add 50, and nausea 90 + episode → 100.
- [ ] 2.5 Change `Ride.BoardGroup` / `IRideStore.BoardGroup` to take `PassengerProfile`s. Map `PersonDto` → `PassengerProfile` in `RideLoadingCoordinator`, and add `IRideEventSampler.NextPassengerProfile` for the manual `BoardPassenger` path (seeded draws). Verify with tests: a boarded rider carries the queue's penalised happiness, preferred intensity and nausea unchanged, and seeded manual boarding is reproducible.
- [ ] 2.6 Verify with a `Ride`-level test that experience does not change while the ride is `Loading`, `Safe`, `Offloading` or `Idle`, and that a running ride with a fixed seed evolves ratings identically across two runs (determinism).
- [ ] 2.7 Run the DigitalTwin tests with coverage via `test-runner` and verify the DigitalTwin library holds ≥ 80 % line coverage.

## 3. DigitalTwin telemetry contract

- [ ] 3.1 As a separate `refactor:` commit, move the DigitalTwin telemetry records out of the Abstractions root into the layout the `dto-organization` skill prescribes (C# namespaces only; JSON shape unchanged). Verify the solution builds and all existing tests pass unchanged.
- [ ] 3.2 Add `RiderExperienceTelemetry(RiderCount, AverageHappiness?, AveragePreferredIntensity?, AverageNausea?)` and the `RiderExperience` property on `RideTelemetry`, built in `Ride.ToTelemetry()` from the same snapshot. Verify with tests: averages over the seated riders are correct, the rider count equals `BoardedPassengerCount`, and an empty ride gives count 0 with `null` averages. Verify with a streaming test that the serialized SSE frame contains the `riderExperience` object.

## 4. Frontend contract and data

- [ ] 4.1 Run the `api-contract-guardian` agent in fix mode for the Queue and telemetry changes: add `averageHappiness` to `QueueStatusDto`/`QueueStatus`/`toQueueStatus`, add `riderExperience` to the stream DTO, `RideTelemetry` model and `mapRideTelemetry`, and give the simulated source and the fakes an idle value (count 0, `null` averages). Verify with Vitest specs for both mappers (values and `null` paths), and the guardian's audit reports no drift.
- [ ] 4.2 Expose `averageHappiness` from `QueueStateService` and the three rider averages from `RideStateService` as signals. Verify with Vitest specs that the signals follow incoming queue polls and telemetry frames.

## 5. Rider Experience panel

- [ ] 5.1 Consult the `primeng` MCP server for `p-progressbar` (and `validate_usage`), then build the presentational `bb-rider-experience-panel` (four `input<number | null>()`s, `OnPush`, signal-first, accessible name + `aria-valuenow`/`min`/`max` + visible value per bar, "no data" for `null`, polite live region) via the `angular-architect` agent. Verify with Vitest specs: four labelled bars with correct values, "no data" for `null`, and updates when inputs change.
- [ ] 5.2 Add an axe-core spec for the panel with data and without data. Verify it reports no WCAG AA violations.
- [ ] 5.3 Place the panel in `ride-dashboard.html` directly after `bb-gondola-panel` in the right rail, wired to the queue and ride state signals. Verify with a dashboard spec that the Rider Experience panel follows the gondola panel and shows the values from the fake sources.

## 6. Review and integration

- [ ] 6.1 Run `csharp-critic` on the backend diff and `angular-critic` on the frontend diff. Resolve every blocking and major finding, and verify a re-run reports none.
- [ ] 6.2 Run the full backend and frontend suites via `test-runner`. Verify all tests pass and every module/Shared library is at ≥ 80 % line coverage.
- [ ] 6.3 Run the system with Aspire, load the ride, run it at low and at full power, and verify the four bars move as specified (queue happiness drops for long waits, rider happiness rises at matching intensity, nausea rises when overdriven).

## Workflow follow-up

- Push the `feat/greefa-passenger-happiness` branch and open a PR into `development` (the agent never merges it).
- After the PR is merged, run `/opsx:archive` to publish the specs into `openspec/specs/`.
