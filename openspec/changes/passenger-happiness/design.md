# Design: passenger-happiness

## Context

See `proposal.md` for the motivation and `specs/` for the behaviour contract.

What exists today and shapes the approach:

- **Queue** owns guests. `Person` (Domain) is an immutable number/name/weight;
  `PersonGenerator` draws values from a Bogus `Randomizer` seeded by
  `QueueModuleOptions.RandomSeed`. Groups are held by `RideQueue` as `QueuedGroup`s, which
  carry **no enqueue time** today. `RideQueueService` already has an injected `TimeProvider`.
- **DigitalTwin** owns riders. `RideLoadingCoordinator` takes a `QueuedGroupDto` from
  `IRideQueueService` and maps each `PersonDto` to a bare `PassengerWeight` before calling
  `IRideStore.BoardGroup(...)`. `Passenger` is a weight and nothing else.
- Each `Gondola` computes its rider-felt `LateralG`/`ForwardG` in `UpdateGForces` every fixed
  1/120 s tick. `RideParameters.MaxGForce = 4.5` is the safety limit.
- The modules may only see each other's `.Abstractions`; mood therefore crosses the boundary
  on `PersonDto`, exactly as weight does now.
- Telemetry streams over SSE at 30 Hz as `RideTelemetry`; the queue is polled over HTTP as
  `GetQueueStatusResponse`.

## Goals / Non-Goals

**Goals:**

- Keep the simulation deterministic: every mood value is a pure function of seeded draws,
  `TimeProvider` time and the fixed tick.
- No magic numbers: every rate, threshold and time constant is a named constant with its
  rationale documented.
- One wire change, made on both sides together (C# DTOs ⇄ TypeScript models).

**Non-Goals:**

- Mood does **not** influence anything else yet: guests do not leave the queue when unhappy,
  nausea does not lower happiness, and the operator is not alerted. These are natural
  follow-ups, deliberately excluded to keep this change's contract small.
- Nausea does not recover during a ride, and mood is not tracked after a guest unboards.
- Happiness does not decay while seated waiting for dispatch (the queue decay stops at boarding).
- No per-seat mood in the 30 Hz telemetry stream — only the aggregate (payload size).
- No integration event for mood; boarding already hands the group over synchronously.

## Decisions

### D1 — A `Rating` value object per module, and a `GuestMood` value object in Queue

A `Rating` (double, validated to [0, 100]) is the building block; `GuestMood` groups
happiness, preferred intensity and nausea in the Queue domain. Both modules declare their own
small types (`Queue/Domain`, `DigitalTwin/Domain`) rather than putting a `Rating` in
`Shared/Core`, because Core must not hold module-specific concepts (ADR-0004) and the two
modules use the ratings differently (Queue reads, DigitalTwin evolves).
*Alternative:* plain `int`s on `Person` — rejected; continuous evolution needs fractional
values and the range invariant belongs in a value object (ADR-0003). The wire shows doubles;
the UI rounds.

### D2 — Queue happiness is computed on read, not ticked

`QueuedGroup` gains an `EnqueuedAt` (`DateTimeOffset`, stamped from `TimeProvider` in
`RideQueueService` when the group is enqueued). A pure domain function
`QueueHappiness.Current(initial, waited, grace, τ)` returns
`initial` for `waited ≤ grace` and `initial · e^(−(waited − grace)/τ)` beyond it.
`GetStatus` and `TakeGroupAsync` evaluate it at `TimeProvider.GetUtcNow()` when mapping to
`PersonDto`. The stored `Person` never changes.
*Alternative:* decrement happiness from the filler background service on an interval —
rejected: it mutates state off-tick, depends on scheduling jitter, and would need locking
against boarding. Read-time evaluation is exact and trivially testable with
`FakeTimeProvider`.

Grace period (5 min) and τ (10 min) are `QueueModuleOptions` (`HappinessGracePeriod`,
`HappinessDecayTimeConstant`), validated by a `QueueModuleOptionsValidator` registered with
`ValidateOnStart`: the grace period must be ≥ 0 (zero means no grace) and τ must be > 0.
They are simulation tuning, not physics.

### D3 — Initial mood drawn by `PersonGenerator` from its existing seeded randomizer

Happiness `U[65, 85]`, preferred intensity `U[50, 100]`, nausea `0`. The ranges are
constants on the generator (or on `GuestMood`) with a comment. Draw order is fixed
(weight, happiness, intensity) so seeds are reproducible; existing weight-only tests that pin
seeded weights stay valid because the weight is still drawn first per person.

### D4 — DigitalTwin `Passenger` owns its mood and evolves it through intent-revealing methods

`Passenger` gains `Happiness`, `PreferredIntensity`, `Nausea` (private-set `Rating`s) and two
methods: `ExperienceIntensity(double intensityPercent, double dtSeconds)` and
`SufferMaxGEpisode()`. The maths lives in a stateless domain service `RiderExperienceModel`
(pure static functions) so it can be unit-tested in isolation against the doc. The step is a
`double` in seconds, like the rest of the physics layer, which avoids a per-tick `TimeSpan`
conversion and its 100 ns rounding of 1/120 s.

- **Experienced intensity** `I = clamp(100 · |G| / MaxGForce, 0, 100)`, with
  `|G| = √(LateralG² + ForwardG²)` — the same two components the gondola already emits.
- **Happiness gain** per tick `ΔH = R_h · exp(−½ (Δ/σ)²) · dt`, `Δ = |I − P|`, with
  `R_h = 1.0 pt/s` and `σ = 10 pts`. At a perfect match that is +10 points in 10 s
  ("significantly happier"); at `Δ = 30` it is ≈ 0.011 pt/s (negligible). A Gaussian gives a
  smooth peak exactly at the preference for every preference value, so the "50 % guest at
  50 % of max G" and "100 % guest at max G" rules are one formula.
- **Mismatch nausea** while `I − P ≥ 30`: `dN/dt = r₀ + k·N`, with `r₀ = 0.5 pt/s`,
  `k = 0.15 /s`. It is integrated with its **exact** discrete solution
  `N' = N·e^{k·dt} + (r₀/k)(e^{k·dt} − 1)`, which is exponential in exposure time, starts from
  0 (a pure `k·N` term never would), and is step-size independent. ≈ 12 points after 10 s,
  ≈ 63 after 20 s.
  *Alternative:* forward Euler — fine at 1/120 s but the exact form costs nothing and has no
  step-size error to explain.
- All results are clamped to [0, 100] by `Rating`.

### D5 — Max-G episodes are tracked per gondola

`Gondola` keeps `_timeAtMaxG` and `_maxGEpisodePenalised`. Each tick after `UpdateGForces`:
if `|G| ≥ MaxGForce`, add `dt`; once it exceeds `MaxGSustainDuration` (1 s) and the episode
has not been penalised, call `SufferMaxGEpisode()` (+25) on every occupant and mark it. When
`|G| < MaxGForce`, reset both. This lives on the gondola because the rule is about a
gondola's G-force; the seats' passengers are reached through the gondola's own seats, so no
new aggregate boundary is crossed.

The per-tick mood update runs in the same gondola step, after the G-forces are known, so the
order is fixed and deterministic.

### D6 — Constants in `RideParameters`, rationale in `docs/06-rider-experience.md`

New `// --- Rider experience ---` section: `HappinessGainPeakRate`, `HappinessGainWidth`,
`NauseaIntensityExcessThreshold`, `NauseaBaseRate`, `NauseaGrowthRate`,
`MaxGSustainDuration`, `MaxGNauseaPenalty`. The new doc derives each and
`docs/appendix-parameters.md` lists them with a sanity check. The doc is the specification
the tests are written against.

### D7 — Boarding carries the mood

`IRideStore.BoardGroup` changes from `PassengerWeight[]` to `IReadOnlyList<Passenger>`, built
by the coordinator. Because the aggregate now receives entities it did not create, `Ride`
rejects a null member, the same passenger twice in one group, and a passenger already seated. `RideLoadingCoordinator`
maps them from the extended `PersonDto`. `Passenger.OfWeight(kg)` stays for tests and
defaults the mood to a neutral value (happiness 75, preference 75, nausea 0) so existing
physics tests are unaffected.

### D8 — Wire contract (additive only)

| Side | Change |
| --- | --- |
| `Queue.Abstractions` `PersonDto` | `+ double Happiness, double PreferredRideIntensity, double Nausea` |
| `Queue.Abstractions` `GetQueueStatusResponse` | `+ double? AverageHappiness` (null when empty) |
| `DigitalTwin.Abstractions` new `RiderExperienceTelemetry` | `(int RiderCount, double? AverageHappiness, double? AveragePreferredIntensity, double? AverageNausea)` |
| `DigitalTwin.Abstractions` `RideTelemetry` | `+ RiderExperienceTelemetry RiderExperience` |
| Angular queue + telemetry models/mappers | the same fields, `null` preserved |

`null` (not 0) for empty averages lets the UI render an explicit empty state. The change goes
through the `api-contract-guardian` so both sides land together with tests.

### D9 — Frontend: one presentational panel fed by existing state services

New `ride-dashboard/panels/rider-experience-panel` — a presentational, `OnPush`, signal-input
component with inputs `queueHappiness: number | null` and
`riderExperience: RiderExperience`. It renders four PrimeNG `p-progressbar`s (the mandated
library; consult the `primeng` MCP server for the a11y API) each with a visible label and a
rounded value, or an empty-state text. The dashboard template places it in a new `.panel`
after `bb-gondola-panel`, passing `ride.riderExperience()` (a new computed on the ride state)
and the queue state service's average-happiness signal. Updates are announced through a
polite live region at a throttled cadence (not every 30 Hz frame), matching the existing
telemetry panels.

## Risks / Trade-offs

- [Contract change breaks a client mid-deploy] → Fields are additive; the frontend mapper
  tolerates their absence (treat as `null`) so either side can deploy first.
- [Max G may be rarely or never reached under current motor limits, making the +25 rule hard
  to observe] → It is covered by domain tests that drive a gondola's G directly; the
  in-flight `passenger-safety` over-speed protection may cap G further — the rule still holds
  when G touches the limit.
- [Tuning constants feel wrong in demo] → They are named and documented; changing a value
  changes no spec scenario as long as the documented minima (≥ 5 points in 10 s at match,
  negligible at Δ ≥ 30, accelerating nausea) hold.
- [Per-tick cost for 32 passengers at 120 Hz] → A handful of `exp` calls per passenger per
  tick; negligible next to the existing physics. No allocation in the tick path.
- [Seeded weight sequences shift because more values are drawn] → Draw weight first per
  person; tests that pin a full seeded sequence across several persons are updated
  deliberately.

## Migration Plan

In-memory state only; nothing to migrate. Deploy backend and frontend together (or backend
first — the frontend ignores unknown fields). Rollback is a plain revert.
