# 6. Rider Experience — Guest Mood

Docs 1–5 say whether the ride is *safe*. This one says whether anyone is *enjoying it*.
Every guest carries three scores on a 0–100 scale:

| Score | 0 means | 100 means |
|-------|---------|-----------|
| Happiness `H` | very sad | extremely happy |
| Preferred ride intensity `I_pref` | the gentlest ride | the most intense ride |
| Nausea `N` | fine | extremely nauseous |

Every score is clamped to [0, 100]. Mood is a **deterministic function of state and
time**: seeded draws on arrival, a closed-form function of the wait in the queue, and
fixed-step (`dt = 1/120 s`) updates on the ride. Mood has no effect on behaviour — nobody
leaves the queue or refuses to board, and nausea does not lower happiness.

## 6.1 Arrival mood

When a guest joins the queue the seeded person generator draws, after name and weight:

- `H₀` — a whole number, uniform on **65–85** (`ArrivalHappinessMin`, `ArrivalHappinessMax`);
- `I_pref` — a whole number, uniform on **50–100** (`PreferredIntensityMin`, `PreferredIntensityMax`);
- `N = 0`.

A guest boarded straight into a seat by weight alone has the *neutral mood*
`H = 75`, `I_pref = 75`, `N = 0` (`NeutralHappiness`, `NeutralPreferredIntensity`,
`NeutralNausea`): the midpoints of the arrival ranges.

## 6.2 Queue wait — happiness that loses patience

Arrival happiness `H₀` is stored unchanged. The current happiness after a wait `w` is a
pure function of the wait, evaluated when the queue is read:

```
h(w) = H₀                                              w ≤ P
h(w) = max(0, H₀ − A · (2^((w − P) / T) − 1))          w > P
```

`P = 5 min` (`QueuePatience`) is the patience window, `T = 5 min`
(`QueueLossDoublingTime`) the time for the *excess* loss to double, and `A = 5 pts`
(`QueueLossScale`) the loss scale. The loss accelerates, as a crowd losing patience does.
Waiting changes neither preferred intensity nor nausea.

| Wait `w` | Loss `A·(2^((w−P)/T) − 1)` | `h` for `H₀ = 75` |
|---------:|---------------------------:|------------------:|
| 4 min 59 s | 0 (inside patience) | 75 |
| 10 min | 5 | 70 |
| 15 min | 15 | 60 |
| 20 min | 35 | 40 |
| 25 min | 75 | 0 |
| 30 min | 155 → floored | 0 |

Why not exponential *decay* `H₀·2^(−(w−P)/T½)`? It loses most in the first minute after
the threshold and then flattens — the opposite of growing impatience.

Why not a stored, ticking value? A closed form needs no timer loop, no lock-protected
mutable state and no timer-driven tests. A persistent queue must therefore store the
**arrival** happiness and the time the group joined, not the reduced value.

The mood a guest has when they leave the queue is `h(w)` at that moment, and it is the
mood they board with.

## 6.3 Ride intensity of a gondola

The felt G of a gondola combines its horizontal specific force (doc 5 §5.1) with 1 g of
gravity, and intensity is its fraction of the allowed maximum `G_max = 4.5 g`:

```
G_felt    = √(F² + L² + 1)                 F, L = forward and lateral G (in g)
intensity = min(100, 100 · G_felt / G_max)
```

- `G_felt = 2.25 g` → **50** — "50 % of the max allowed G".
- `G_felt = 4.5 g` or more → **100** (capped).
- At rest `G_felt = 1 g` → **22.2**, below every possible preference (≥ 50), so a parked
  ride pleases nobody.

The alternative `(G_felt − 1)/(G_max − 1)` (rest reads 0) was rejected: it would move
"50 %" to 2.75 g.

**Range reached in normal running.** Doc 5 §5.3 puts the felt-G beat between roughly
1.0 and 2.8 g, so intensity spans about **22–62**. Riders who prefer 100 % rarely reach
their peak, and the over-G shock (§6.6) does not fire in normal running. Pushing the ride
towards `G_max` pleases thrill-seekers and makes everyone else sick.

## 6.4 Happiness while riding — a triangular comfort band

With `Δ = intensity − I_pref` in percentage points, each step adds

```
dH/dt = R_h · max(0, 1 − |Δ| / B)          R_h = 1 pt/s, B = 15 pp
```

`R_h` is `HappinessGainRate`, `B` is `HappinessBand`. The gain is maximal for a perfect
match and falls linearly to zero 15 points either side. A well-matched minute adds about
60 points, against a 65–85 start. A mismatch adds nothing and **takes nothing away**.

| `I_pref` | intensity | Duration | Gain |
|---------:|----------:|---------:|-----:|
| 50 | 50 | 10 s | +10 |
| 100 | 100 | 10 s | +10 |
| 60 | 52.5 | 10 s | +5 |
| 100 | 50 | 10 s | 0 |

## 6.5 Nausea — exponential once the ride is far too intense

If `Δ ≥ G_n` (`NauseaGap` = 30 pp, signed: only a ride that is too intense counts), nausea
obeys

```
dN/dt = k · (N + N₀)          k = ln 2 / 10 s,  N₀ = 1
```

`k` is `NauseaGrowthRate` and `N₀` is `NauseaOffset`. The offset is needed because plain
`dN/dt = kN` never leaves 0, and every guest boards with `N = 0`. The exact solution over
a step `dt` is used, so the result does not depend on the step size:

```
N ← (N + N₀) · e^(k·dt) − N₀
```

From `N = 0`, `N(t) = N₀ · (2^(t/10 s) − 1)`:

| Time at `Δ ≥ 30` | Nausea |
|-----------------:|-------:|
| 20 s | 3 |
| 40 s | 15 |
| 60 s | 63 |

Nausea caps at 100. Below the gap it holds steady; it does not recover during the ride
(a gap of 29, or a negative gap, causes none).

## 6.6 Over-G shock — once per sustained episode

Each time a gondola's `G_felt` stays at or above `G_max` for **more than 1 s**
(`OverGDwell`) without a break, every passenger in it gains **25** nausea points
(`OverGShock`), clamped to 100. The shock fires **once per uninterrupted episode**; a new
episode starts only after `G_felt` has dropped below `G_max`.

Reading "every time" as "every further second" was rejected: it would pin every rider at
100 within 4 s of a sustained over-G and leave nothing to display.

| Scenario | Effect |
|----------|--------|
| 4.6 g held for 3 s, riders at `N = 10` | `N = 35` |
| 4.6 g for 0.9 s, then 3 g | none |
| two episodes > 1 s with a dip below 4.5 g between | +50 |

## 6.7 When mood changes

Only while the physics runs (Started, Stopping, EmergencyStop), on the fixed `dt`. Loading,
offloading and idle never change a seated passenger's mood. Mood is dropped when a
passenger leaves the ride.

## 6.8 What this doc gives the test suite

- the queue decline table (§6.2), the arrival ranges (§6.1) and neutral mood;
- intensity at 2.25 g, 5 g and rest (§6.3);
- the happiness table (§6.4) and the nausea table (§6.5);
- the over-G scenarios (§6.6).
