## Context

A guest's life is split across two modules:

- **Queue.** `IPersonGenerator` (seedable through `QueueModuleOptions.RandomSeed`) creates
  `Person(number, name, weightInKilograms)`. People wait in `QueuedGroup`s inside a per-ride
  `RideQueue`. `RideQueueService` already holds a `TimeProvider` and stamps `QueuedAt` on
  the `group-queued` event. The status contract is `GetQueueStatusResponse(RideId,
  GroupCount, PeopleWaiting, Groups)` with `QueuedGroupDto(GroupId, People: PersonDto[])`.
  The Angular queue panel polls it every 5 s.
- **DigitalTwin.** While the ride is `Loading`, `RideLoadingCoordinator` takes a group by id
  and maps each `PersonDto` to a bare `PassengerWeight` for `IRideStore.BoardGroup`. A
  `Passenger` is only a weight. `Seat` holds the occupant. `Gondola` computes the
  horizontal `ForwardG` / `LateralG` every physics step. `Ride.Advance(dt)` runs at a fixed
  1/120 s step. `RideTelemetry` streams at 30 Hz over SSE.
- **Felt load** (`docs/05-forces-and-g-forces.md`): the horizontal specific force combined
  with 1 g of gravity, so `|G| = √(ForwardG² + LateralG² + 1)`. At rest it is 1 g, and
  baseline driving makes it pulse between about 1.0 g and 2.8 g (the "beat").
  `RideParameters.MaxGForce` (`G_max`) is 4.5 g.

Constraints: no magic numbers in `DigitalTwin/**/Domain` (the `physics-guard` hook; every
constant goes in `RideParameters` with its derivation in `docs/`). The tick must stay
deterministic. Randomness goes through injected samplers and time through `TimeProvider`.
Modules couple through `.Abstractions` only. CQRS handlers own observability. Wire DTO
changes go through `api-contract-guardian`.

## Goals / Non-Goals

**Goals:**

- Three bounded ratings per person, from arrival to unboarding, deterministic under a seed
  and a fake clock.
- Queue-wait unhappiness that depends only on how long the person has waited.
- Rider happiness and nausea that depend only on physics state the twin already computes.
- Queue and rider averages on the existing read paths (queue status, telemetry stream),
  plus a Rider Experience panel showing them.

**Non-Goals:**

- Ratings that change ride behaviour: nausea does not trigger an e-stop or an unboarding,
  and happiness does not change arrivals.
- Happiness loss from nausea, or from a ride that is *too gentle* for a rider's preference.
  The request does not ask for it. See Open Questions.
- Recovery after unboarding. A person leaves the model when they unboard.
- Per-person or per-gondola experience on the wire or in the UI. Only averages are exposed.
- Persisting ratings, or publishing them as integration events.

## Decisions

### 1. Ratings are a validated value in each module, not a shared type

The Queue `Person` gains `Happiness`, `PreferredIntensity` and `Nausea` (its initial
values), validated to `[0, 100]` with `DomainValidationException`. The DigitalTwin
`Passenger` gains a `PassengerExperience` value (a record with the same three ratings,
validated the same way) and two intent-revealing methods, `GainHappiness(amount)` and
`GainNausea(amount)`, that **saturate** at 100 instead of throwing. Reaching the top of the
scale is a legitimate outcome, not a broken invariant.

The values cross the module boundary as plain numbers on `PersonDto`, which is how weight
already crosses it.

- *Alternative: a shared `ExperienceRating` in `Shared/Core`.* That puts module-specific
  domain in `Shared/`, which CLAUDE.md forbids, and couples the two modules' domains.
  Rejected.

### 2. Initial values come from the existing seedable `IPersonGenerator`

`PersonGenerator.Next()` draws happiness uniformly from `[65, 85]` and preferred intensity
uniformly from `[50, 100]` with the same seeded `Randomizer` it uses for names and weights.
Nausea is always 0. The bounds are named constants in the Queue module (beside the existing
`Person.MinWeightInKilograms` pattern), not inline literals. Ratings are `double`s, so the
model works continuously. They are rounded only for display.

The draw order is name, weight, happiness, preferred intensity. Adding the two draws after
the existing ones keeps the names and weights of any existing seeded test unchanged.

### 3. Queue happiness is a pure function of time waited, computed when read

Nothing ticks the Queue module, and waiting must not depend on how often someone looks. So
`QueuedGroup` records `QueuedAt` (from `RideQueueService`'s `TimeProvider`, the same instant
the event already carries), and a person's current happiness is derived in closed form:

```
w = now − QueuedAt                         (time waited)
g = QueuePatience = 5 min                  (grace period)
loss(w) = 0                                when w ≤ g
loss(w) = r₀ · τ_q · (e^((w − g)/τ_q) − 1)  when w > g
happiness(now) = clamp(initial − loss(w), 0, 100)
```

This is the integral of a decay *rate* `r₀ · e^((w − g)/τ_q)`, so the loss is zero at the
grace boundary and accelerates exponentially, which is what "decrease exponentially" asks
for. Baseline values: `r₀ = 0.02` points/s and `τ_q = 600 s`. That gives about −21 points
10 min past the grace period, −77 at 20 min, and 0 happiness for most guests by about
25 min of waiting.

`Person.HappinessAfterWaiting(TimeSpan waited)` is the domain method. `RideQueueService`
calls it with `now − QueuedAt` when it maps to `PersonDto` (in `GetStatus` and in
`TakeGroupAsync`), and it computes `AverageHappiness` over all waiting people (`null` when
the line is empty).

- *Alternative: decrement happiness on each filler cycle.* The result would depend on the
  filler interval, the state would be mutable and racy, and tests would be harder. Rejected.
- *Cost:* the loading pass calls `GetStatus` at 120 Hz while `Loading`. One `Math.Exp` per
  waiting person (a few hundred at most) is negligible. Avoiding it would mean caching
  against a clock, which is not worth the complexity.

### 4. Gondola intensity = felt load as a percentage of `G_max`, smoothed

```
I_raw = 100 · √(ForwardG² + LateralG² + 1) / G_max        (clamped to [0, 100])
I     ← I + (I_raw − I) · (1 − e^(−dt/τ_I))               (exponential moving average)
```

This reads the request literally ("50 % of the max allowed G-forces" is 2.25 g). At rest
`I ≈ 22`. Every rider prefers at least 50, so nobody gains or sickens while the ride stands
still. `τ_I = 2 s` is long enough to ride through the ~1–3 s beat and short enough that a
deliberate power change registers within seconds. The happiness and overshoot rules use the
**smoothed** `I`. The over-G episode (decision 7) uses the **instantaneous** felt load,
because it is about a sustained physical peak.

Riders in the same gondola share its intensity. `Gondola` owns `I` and updates it in the
same physics step that already updates its G-forces.

- *Alternative: rescale so that 1 g = 0 %, `(|G| − 1)/(G_max − 1)`.* Arguably more
  intuitive, but it departs from the wording of the request. The scale is one formula in
  one place, so it is cheap to change if the user prefers it.

### 5. Matching the preference makes riders happier

```
d = |I − P|                     (P = rider's preferred intensity)
gain rate = h_max · (1 − d / B)  when d < B, else 0
```

`B = 15` points (half-width of the "around" band) and `h_max = 1.0` points/s. A rider who
gets exactly what they want for 30 s gains about +30, which is "significantly happier". A
50 % rider is rewarded between 35 and 65 % (about 1.6–2.9 g). A 100 % rider is rewarded only
above 85 % (about 3.8 g), so only when the ride is close to `G_max`. Both match the
request's examples. The rate is linear in time, so it is applied exactly as `rate · dt`.

### 6. Overshooting the preference by ≥ 30 points causes exponentially growing nausea

Each passenger keeps an **overshoot exposure** timer `e`, which counts up while
`I − P ≥ 30` and resets to 0 the moment the overshoot clears. While it runs:

```
nausea rate = n₀ · e^(e/τ_n)
Δnausea over [e, e + dt] = n₀ · τ_n · (e^((e + dt)/τ_n) − e^(e/τ_n))   (exact integral)
```

`n₀ = 0.5` points/s and `τ_n = 20 s`. That gives about +6.5 after 10 s of overshoot, +35
after 30 s, and +85 after 45 s. Pure "rate ∝ current nausea" growth would never start from
the initial 0, which is why the growth runs on exposure time rather than on the nausea
value. Integrating exactly makes the result independent of step size, which keeps it
deterministic and testable with large steps. Nausea never decreases while seated
(Non-Goals).

### 7. Over-G episodes: +25 nausea once per sustained episode

`Gondola` keeps an over-G timer that counts up while the instantaneous `|G| ≥ G_max`. The
first step in which it passes **1 s** adds **25 points** of nausea to every occupant and
marks the episode as penalised. The timer and the mark reset when `|G|` drops below
`G_max`. A second sustained episode adds another 25.

"Gain 25 % nausea rating" is read as 25 points on the 0–100 scale (a quarter of the scale),
not as +25 % of the current value. The current value starts at 0, so a relative reading
would never trigger anything.

### 8. Where the per-tick update runs

`Ride.Advance(dt)` → `GreatMill` → each `Gondola.UpdateExperience(dt)` runs once per
physics step, after the G-forces are updated. It refreshes `I`, advances the over-G timer
and, for each occupied `Seat`, applies decisions 5–7 to its `Passenger`. It runs in every
ride state, because the rules depend only on intensity. At rest they are inert (decision 4).
Every constant (`τ_I`, `B`, `h_max`, the 30-point threshold, `n₀`, `τ_n`, 1 s, 25 points,
and the 0/100 scale bounds) goes in `RideParameters`. Its derivation goes in the new
`docs/06-passenger-experience.md`, and its baseline value in `docs/appendix-parameters.md`.

### 9. Ratings travel with the person at boarding

`IRideStore.BoardGroup` changes from taking `PassengerWeight[]` to taking a boarding value
per member (weight plus `PassengerExperience`). `RideLoadingCoordinator` builds it from the
`PersonDto` it already takes. Those ratings are the person's happiness at the moment they
leave the queue. The operator-facing `BoardPassenger` command (manual boarding, with no
queue history) boards with defaults from `RideParameters`: happiness 75 and preferred
intensity 75 (the midpoints of the arrival ranges), and nausea 0.

### 10. Averages on the wire

- **Queue.** `GetQueueStatusResponse` gains `double? AverageHappiness`. `PersonDto` gains
  `double Happiness`, `double PreferredIntensity` and `double Nausea` (current values).
- **Ride.** `RideTelemetry` gains `RiderExperienceTelemetry RiderExperience(int RiderCount,
  double? AverageHappiness, double? AveragePreferredIntensity, double? AverageNausea)`. The
  averages are `null` when nobody is aboard. That differs from 0, which would wrongly read
  as "very unhappy".

All of these changes are additive. `RideTelemetry` is touched, so the new record goes in the
layout the `dto-organization` skill prescribes. CLAUDE.md lists the telemetry records at the
Abstractions root as a known discrepancy to fix when touched, so they move in the same step,
with `api-contract-guardian` checking both sides.

### 11. The Rider Experience panel

New presentational component `ride-dashboard/panels/rider-experience-panel`
(`bb-rider-experience-panel`). It is `OnPush` and signal-based, with four
`input<number | null>()`s: `queueHappiness`, `riderHappiness`, `riderIntensity` and
`riderNausea`. `ride-dashboard.html` mounts it in the right rail **after** the gondola
panel. Queue happiness comes from `QueueStateService` (already polled every 5 s). The three
rider values come from the ride telemetry store.

- Each bar shows a visible label and its value as an integer `NN / 100`. It has an
  accessible name, `aria-valuemin=0`, `aria-valuemax=100` and `aria-valuenow`.
- `null` renders an empty bar with the text "No one waiting" or "No riders" and no
  `aria-valuenow`. It never shows a misleading 0.
- Nausea is the one metric where high is bad. Its bar uses a distinct visual treatment *and*
  keeps its label and number, so the meaning never depends on colour alone (WCAG AA).
- Values are rounded to integers before they reach the template, so the 30 Hz stream does
  not change the DOM, or a polite live region, on every frame.
- Component library: the one CLAUDE.md mandates when this is applied. Today that is PrimeNG
  22 `p-progressbar` (consult the `primeng` MCP server first). If
  `replace-primeng-with-angular-material` has landed first, use `mat-progress-bar`. The
  panel's own inputs and spec are the same either way.

## Risks / Trade-offs

- **100 % riders are hard to please.** Baseline driving peaks at about 2.8 g (62 %), so they
  are only rewarded when the operator drives near `G_max`, and the `passenger-safety`
  over-speed trip (proposed) may cut in first. That follows from the request, but it is
  surfaced as an open question. → All the levers are `RideParameters` constants.
- **Tuning values are invented.** The request names shapes ("exponentially",
  "significantly"), not numbers. → They are all named, documented in `docs/06`, and covered
  by tests that assert behaviour shapes (zero below the threshold, monotonic, accelerating,
  saturating) rather than exact figures where possible.
- **Merge overlap with `single-riders-queue`.** Both extend `PersonDto` and
  `GetQueueStatusResponse`. → The additions are disjoint fields, and whichever lands later
  rebases. Single riders get ratings through the same `PersonGenerator`, so no extra design
  is needed.
- **Hot path.** The per-tick experience update adds at most 32 passengers × a few `exp`
  calls per 1/120 s step. That is negligible, and there is no allocation in the step.

## Migration Plan

All changes are additive on the wire. Old frontends ignore the new fields. The in-memory
store means there is no data to migrate. Rollback means reverting the PR.

## Open Questions

1. Should nausea also *reduce* happiness, and should a ride that is far too gentle for a
   thrill-seeker cost happiness? This design does neither (Non-Goals).
2. Is "intensity = felt load / `G_max`" the intended scale, or should 1 g count as 0 %
   (decision 4)?
3. Is "+25 points once per sustained > 1 s episode" the intended reading of "gain 25 %
   nausea every time this occurs" (decision 7)?
