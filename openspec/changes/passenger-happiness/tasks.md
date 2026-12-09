# Tasks

## 1. Queue — guest mood domain

- [x] 1.1 Add a `Rating` value object (double, validated to [0, 100]) and a `GuestMood` value object (happiness, preferred intensity, nausea) under `Queue/Domain`; verify with xUnit tests for the bounds (0 and 100 accepted, −1 and 101 throw `DomainValidationException`).
- [x] 1.2 Give `Person` a `GuestMood` (constructor argument, private-set property, validated); verify existing `Person` tests plus new ones for the mood still pass.
- [x] 1.3 Make `PersonGenerator` draw happiness `U[65, 85]`, preferred intensity `U[50, 100]` and nausea `0` from its seeded randomizer, weight drawn first; verify with tests over 1,000 generated people (ranges) and two same-seed generators (identical moods).
- [x] 1.4 Add a pure `QueueHappiness.Current(initial, waited, grace, τ)` domain function implementing the 5-minute grace period and `e^(−extra/τ)` decay; verify with tests at 4:59 (unchanged), 15 min (≈ initial/e within 0.1) and strictly decreasing readings at 6/8/12 min.
- [x] 1.5 Add `HappinessGracePeriod` (5 min) and `HappinessDecayTimeConstant` (10 min) to `QueueModuleOptions` with positive-value validation; verify with an options-validation test.

## 2. Queue — enqueue time, DTOs and status

- [x] 2.1 Stamp `QueuedGroup.EnqueuedAt` from the injected `TimeProvider` when `RideQueueService` enqueues; verify with a `FakeTimeProvider` test.
- [x] 2.2 Extend `PersonDto` with `Happiness`, `PreferredRideIntensity`, `Nausea` and `GetQueueStatusResponse` with `double? AverageHappiness` (via the `api-contract-guardian`, `dto-organization` placement); verify the solution builds.
- [x] 2.3 Map current (decayed) happiness at `TimeProvider.GetUtcNow()` in `GetStatus` and `TakeGroupAsync`, and compute `AverageHappiness` (null when empty); verify with tests: averages 60/70/80 → 70, empty → null, a group taken after 15 min hands over ≈ 29.4.
- [x] 2.4 Verify Queue module line coverage stays ≥ 80 % (`test-runner` with coverage).

## 3. DigitalTwin — rider experience model and parameters

- [x] 3.1 Write `docs/06-rider-experience.md` (experienced intensity, Gaussian happiness gain, exact-solution nausea ODE, max-G episode rule) and add the constants to `docs/appendix-parameters.md` with a sanity check; verify the doc's worked numbers (≥ 5 pts in 10 s at match, ≈ 0.011 pt/s at Δ = 30, ≈ 12 / 63 nausea after 10 / 20 s) by hand.
- [x] 3.2 Add the `Rider experience` constants to `RideParameters` (`HappinessGainPeakRate`, `HappinessGainWidth`, `NauseaIntensityExcessThreshold`, `NauseaBaseRate`, `NauseaGrowthRate`, `MaxGSustainDuration`, `MaxGNauseaPenalty`) with XML docs pointing to the new doc; verify the build.
- [x] 3.3 Implement the stateless `RiderExperienceModel` (experienced intensity from G, happiness gain, nausea step) plus a DigitalTwin `Rating` value object; verify with unit tests covering every `rider-experience` scenario that does not need a gondola (50 % and 100 % preference peaks, 29-point excess → no nausea, accelerating nausea, clamping at 100).
- [x] 3.4 Give `Passenger` its mood (`Happiness`, `PreferredIntensity`, `Nausea`) with `ExperienceIntensity(intensity, dt)` and `SufferMaxGEpisode()`; keep `Passenger.OfWeight` with a neutral default mood; verify with `Passenger` unit tests and that all existing physics tests still pass.

## 4. DigitalTwin — tick integration, boarding and telemetry

- [x] 4.1 In the gondola step, after `UpdateGForces`, evolve each occupant's mood and track max-G episodes (`_timeAtMaxG`, once-per-episode +25); verify with gondola tests: 3 s at max → +25 once, 0.5 s → none, two 1.5 s episodes → +50, nausea 90 → 100, and a stationary ride → intensity 0.
- [x] 4.2 Change `IRideStore.BoardGroup` and `RideLoadingCoordinator` to carry the mood from `PersonDto` onto the `Passenger`; verify with a coordinator test that a boarded passenger has the queue-reported happiness, preference and nausea.
- [ ] 4.3 Add `RiderExperienceTelemetry` to `DigitalTwin.Abstractions` and a `RiderExperience` member on `RideTelemetry`, built in the telemetry snapshot (null averages when empty); verify with tests (2 riders 60/80, 50/90, 0/40 → 70/70/20; empty → 0 riders, null averages).
- [ ] 4.4 Add a determinism test: the same seeded ride with identical inputs run twice yields identical moods at every tick.
- [ ] 4.5 Verify DigitalTwin module line coverage stays ≥ 80 % and run `csharp-critic` over the backend diff; address blocking/major findings.

## 5. Angular — contract and state

- [x] 5.1 Extend the queue DTO/model + mapper with the person mood fields and `averageHappiness` (missing → `null`); verify with updated `queue.models.spec.ts`.
- [x] 5.2 Extend the ride telemetry model + mapper with `riderExperience` (missing → zero riders, null averages) and add it to `simulated-ride-telemetry-source.ts`; verify with updated `ride.models.spec.ts` and `sse-ride-telemetry-source.spec.ts`.
- [x] 5.3 Expose `riderExperience` as a computed on the ride state and `averageHappiness` as a signal on `QueueStateService`; verify with their specs.
- [ ] 5.4 Run the `api-contract-guardian` in audit mode; verify it reports no drift between the C# DTOs and the TypeScript models.

## 6. Angular — Rider Experience panel

- [x] 6.1 Consult the `primeng` MCP server for `ProgressBar` (API and accessibility), then build `ride-dashboard/panels/rider-experience-panel` (OnPush, signal inputs, four labelled bars with rounded percentages, "no riders" / "no guests waiting" empty states, polite throttled live region); verify with a Vitest spec covering values (72.4 → 72 %, etc.) and both empty states.
- [x] 6.2 Add an `axe-core` spec (`rider-experience-panel.a11y.spec.ts`) for populated and empty states; verify it reports no violations and that each bar's accessible name/value carries "percent".
- [x] 6.3 Place the panel in `ride-dashboard.html` directly after the Gondolas panel; verify with `ride-dashboard.spec.ts` (order in the right rail) and `ride-dashboard.a11y.spec.ts`.
- [ ] 6.4 Run `angular-critic` over the frontend diff; address blocking/major findings.

## 7. Integration check

- [ ] 7.1 Run `dotnet test BoogaBooster.slnx` and `npm test` (via `test-runner`); verify both are green.
- [ ] 7.2 Run the system through the Aspire AppHost, let guests queue and board, run the ride; verify the Rider Experience panel shows live queue happiness and rider happiness/intensity/nausea, and the rider bars show "no riders" when the ride is empty.

## Workflow follow-up

- Open the PR into `development` per the `git-workflow` skill once every task is done.
- Archive the change with `/opsx:archive` after the PR is merged.
