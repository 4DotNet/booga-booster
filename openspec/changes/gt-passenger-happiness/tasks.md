## 1. Specification docs

- [ ] 1.1 Write `docs/06-passenger-experience.md`. It covers the three ratings and their scale; the queue-wait decay `loss(w) = r₀·τ_q·(e^((w−g)/τ_q) − 1)`; gondola intensity `100·|G|/G_max` with its exponential moving average; the match-band happiness gain; the ≥ 30-point overshoot nausea with its exact integral; and the over-G episode rule. Derive each constant and give worked examples (as in design.md decisions 3–7).
- [ ] 1.2 Add the baseline values to `docs/appendix-parameters.md`: rating bounds 0/100, initial happiness 65–85, preferred intensity 50–100, queue patience 5 min, `r₀ = 0.02 /s`, `τ_q = 600 s`, `τ_I = 2 s`, match band 15, `h_max = 1.0 /s`, overshoot threshold 30, `n₀ = 0.5 /s`, `τ_n = 20 s`, over-G episode 1 s, over-G penalty 25, and default happiness and preferred intensity of 75. Link the new doc from `docs/README.md`.

## 2. Queue domain: ratings and wait decay

- [ ] 2.1 Add the named Queue experience constants (initial ranges, rating bounds, patience, `r₀`, `τ_q`) beside the existing `Person` weight constants. Do not use inline literals.
- [ ] 2.2 Extend `Domain/Person.cs` with `Happiness`, `PreferredIntensity` and `Nausea` (`double`, validated to `[0, 100]` with `DomainValidationException`) and the pure method `HappinessAfterWaiting(TimeSpan waited)`. It implements the grace period, the exponential loss and the clamp at 0.
- [ ] 2.3 Give `QueuedGroup` a `QueuedAt` (`DateTimeOffset`), supplied by `RideQueue` when the group is enqueued, and pass `RideQueueService`'s `TimeProvider.GetUtcNow()` through. Use the same instant as the `group-queued` event's `QueuedAt`.
- [ ] 2.4 Update `Filling/PersonGenerator.cs` to draw happiness uniformly from `[65, 85]` and preferred intensity from `[50, 100]` with the seeded `Randomizer`, **after** the existing name and weight draws. Nausea is always 0. Update the `IPersonGenerator` XML docs.

## 3. Queue contract and service

- [ ] 3.1 Through `api-contract-guardian`: add `double Happiness`, `double PreferredIntensity`, `double Nausea` to `PersonDto`, and `double? AverageHappiness` to `GetQueueStatusResponse`, with XML docs. All additive.
- [ ] 3.2 In `RideQueueService`, map current happiness (`HappinessAfterWaiting(now − QueuedAt)`) into `PersonDto` in `GetStatus`, `TakeGroupAsync` and `EnqueueGroupAsync`. Compute `AverageHappiness` over all waiting people, or `null` when the line is empty.
- [ ] 3.3 Fix the resulting compile errors in consumers (`QueueEndpoints`, `RideLoadingCoordinator`, existing tests) so that the solution builds.

## 4. Queue tests

- [ ] 4.1 `Person` tests: rating validation at -1, 0, 100 and 101; no loss at 4:59; loss after the grace period; the 10–15 min loss is greater than the 5–10 min loss; the clamp at 0.
- [ ] 4.2 `PersonGenerator` tests: ratings stay within their ranges over many draws; nausea is 0; identical sequences under the same seed; existing seeded name and weight expectations are unchanged.
- [ ] 4.3 `RideQueueService` tests with `FakeTimeProvider`: current happiness in `GetStatus` follows the advanced clock; repeated reads at one instant agree; `AverageHappiness` is correct and is `null` for an empty line; `TakeGroupAsync` returns happiness as of the take.
- [ ] 4.4 Run the Queue tests and confirm the module stays at or above 80 % line coverage.

## 5. DigitalTwin domain: experience and intensity

- [ ] 5.1 Add every rider-experience constant to `Domain/RideParameters.cs` with XML docs that point to `docs/06-passenger-experience.md`. Check that the `physics-guard` hook accepts every edit under `Domain/`.
- [ ] 5.2 Add a `PassengerExperience` value (`Happiness`, `PreferredIntensity`, `Nausea`, validated to the rating bounds) and a default factory that uses the default constants.
- [ ] 5.3 Extend `Domain/Passenger.cs` to carry its experience and an overshoot-exposure timer, with intent-revealing `GainHappiness(double)` and `GainNausea(double)` that saturate at the upper bound. Expose the experience read-only through `Seat`.
- [ ] 5.4 In `Domain/Gondola.cs`, add the instantaneous felt load `√(ForwardG² + LateralG² + 1)`, the smoothed intensity `I` (exponential moving average with `τ_I`, clamped to `[0, 100]`) and the over-G episode timer and penalised flag.
- [ ] 5.5 Add `Gondola.UpdateExperience(TimeSpan dt)`. For each occupant it applies the match-band happiness gain (`h_max·(1 − d/B)·dt` when `d < B`) and the overshoot nausea (exact integral over the exposure timer, which resets when the overshoot clears). It applies the +25 over-G penalty once per episode longer than 1 s.
- [ ] 5.6 Call `UpdateExperience` from `Ride.Advance(dt)` (through `GreatMill`) once per physics step, after the G-forces are updated, in every ride state. Allocate nothing in the step.
- [ ] 5.7 Add the ride-wide aggregate on `Ride` / `GreatMill`: rider count, and average happiness, preferred intensity and nausea, each `null` when nobody is aboard.

## 6. DigitalTwin boarding and telemetry

- [ ] 6.1 Change `IRideStore.BoardGroup` / `Ride.BoardGroup` to take a boarding value per member (weight plus `PassengerExperience`). Update `RideStore`.
- [ ] 6.2 Update `RideLoadingCoordinator` to build each member's boarding value from the taken `PersonDto` (weight, happiness, preferred intensity, nausea).
- [ ] 6.3 Make `BoardPassenger` (operator boarding) seat passengers with the default experience.
- [ ] 6.4 Through `api-contract-guardian`: add `RiderExperienceTelemetry(int RiderCount, double? AverageHappiness, double? AveragePreferredIntensity, double? AverageNausea)` and a `RiderExperience` member on `RideTelemetry`. Place the telemetry records according to the `dto-organization` skill, fixing the known root-level discrepancy for the records touched, and update every consumer.
- [ ] 6.5 Project the aggregate into each telemetry frame in the existing telemetry projection.

## 7. DigitalTwin tests

- [ ] 7.1 `PassengerExperience` and `Passenger` tests: validation and saturation of `GainHappiness` / `GainNausea`.
- [ ] 7.2 Gondola intensity tests: settles to `100·1 g/G_max` at rest; a one-step spike to `G_max` moves the smoothed value only slightly and then decays.
- [ ] 7.3 Happiness tests: a 50 % rider at intensity 50 gains significantly in 10 s; a 100 % rider at 50 gains nothing; a 100 % rider at 100 gains; a closer match gains more.
- [ ] 7.4 Nausea tests: no gain at +29; gain at +30; the second 10 s gains more than the first; the curve restarts after an interruption; one 10 s step equals 1 200 steps of 1/120 s within tolerance.
- [ ] 7.5 Over-G tests: 0.9 s gives no penalty; 3 s sustained gives exactly +25; two episodes give +50; another gondola is unaffected; the penalty saturates at 100.
- [ ] 7.6 Boarding tests: queue ratings carry over through `RideLoadingCoordinator`; operator boarding uses defaults. Telemetry tests: averages are correct and are `null` on an empty ride.
- [ ] 7.7 Run the DigitalTwin tests, confirm the module stays at or above 80 % line coverage, and confirm that the determinism tests (same inputs give the same telemetry) still pass.

## 8. Frontend: data and state

- [ ] 8.1 Extend the queue DTO and model mapping (`queue/models`, `http-queue-source`) with `averageHappiness: number | null` and the per-person ratings. Expose an `averageHappiness` signal from `QueueStateService`.
- [ ] 8.2 Extend the ride telemetry DTO and model mapping (`ride-dashboard/models`, `sse-ride-telemetry-source`, and `simulated-ride-telemetry-source` with plausible values) with `riderExperience`. Expose a `riderExperience` signal from `RideStateService`.
- [ ] 8.3 Have `api-contract-guardian` audit both sides of the contract for drift once 3.1, 6.4, 8.1 and 8.2 are done.

## 9. Frontend: Rider Experience panel

- [ ] 9.1 Consult the mandated component library's MCP or docs first: PrimeNG `p-progressbar` today, or `mat-progress-bar` if `replace-primeng-with-angular-material` has landed.
- [ ] 9.2 Create `ride-dashboard/panels/rider-experience-panel` (`bb-rider-experience-panel`, `OnPush`, `input<number | null>()` for `queueHappiness`, `riderHappiness`, `riderIntensity` and `riderNausea`). Values are rounded to integers in `computed()`s. It renders four labelled bars with `NN / 100`, the "No one waiting" / "No riders" empty states, a distinct non-colour-only treatment for nausea, and accessible names and values.
- [ ] 9.3 Mount the panel in `ride-dashboard.html` in the right rail directly after `bb-gondola-panel`, wired to the queue and ride state signals.
- [ ] 9.4 Vitest specs: rounding and fill proportion; empty states expose no current value; accessible names match the visible labels; the dashboard places the panel after the gondola panel. Add an axe spec for the panel with and without values.
- [ ] 9.5 Run `angular-critic` on the frontend changes and resolve its findings.

## 10. Wrap-up

- [ ] 10.1 Run `csharp-critic` on the backend changes and resolve its findings.
- [ ] 10.2 Have `test-runner` run the full backend and frontend suites with coverage, and confirm everything is green and above 80 %.
- [ ] 10.3 Run the whole system through Aspire. Watch queue happiness fall during long waits, rider happiness rise on a matched ride, and nausea climb when the ride is overdriven.
