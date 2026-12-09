# 6. Rider Experience — How the Ride Feels to a Guest

Doc 5 turns the nested rotations into the G-force a rider feels. This document turns that
G-force into a **mood**: how happy a passenger becomes when the ride delivers the intensity
they enjoy, and how nauseous they get when it delivers far more. It is the specification the
`RiderExperienceModel`, `Passenger` and `Gondola` rider-experience code and its tests are
written against.

---

## 6.1 The three ratings

Every guest carries three ratings on the closed scale `[0, 100]`:

| Rating | 0 means | 100 means | Changes while riding? |
|--------|---------|-----------|-----------------------|
| Happiness `H` | very sad | extremely happy | yes — rises with a matching intensity (§6.3) |
| Preferred intensity `P` | wants no intensity at all | wants the ride at max G | **no** — fixed for the visit |
| Nausea `N` | not nauseous | extremely nauseous | yes — rises with too much intensity (§6.4, §6.5) |

Every update below is **clamped** to `[0, 100]`: a rating can saturate, never overflow.

The ratings arrive with the guest from the queue (where waiting may already have eroded
happiness). Mood only evolves while the physics runs — `Started`, `Stopping` and
`EmergencyStop` — because that is when the ride delivers a G-force. A seated passenger
waiting for dispatch is neither rewarded nor penalised.

---

## 6.2 Experienced intensity

A rider's **experienced intensity** is their gondola's felt horizontal G-force (doc 5 — the
`LateralG` and `ForwardG` channels the gondola emits every tick) as a percentage of the
ride's maximum allowed G-force:

```
|G| = √(G_lat² + G_fwd²)
I   = clamp(100 · |G| / G_max, 0, 100)          G_max = 4.5 g
```

Both seats of a gondola feel the same `|G|` (doc 5 models the gondola's felt force at its
centre of mass), so both passengers experience the same `I`.

| Felt `|G|` | Intensity `I` |
|-----------:|--------------:|
| 0 g (ride at rest) | 0 |
| 2.25 g | 50 |
| 4.5 g | 100 |
| > 4.5 g | 100 (capped) |

Only the **horizontal** components count: gravity's steady 1 g is the same whether the ride
spins or not, so it says nothing about how intense the ride feels. A stationary ride
therefore has `I = 0`.

---

## 6.3 Matching intensity → happiness

Each tick, happiness rises by a Gaussian reward centred on the passenger's preference:

```
Δ  = |I − P|
dH = R_h · exp(−½ · (Δ / σ)²) · dt               R_h = 1.0 pt/s,  σ = 10 pts
H' = min(100, H + dH)
```

One formula covers every preference: a guest preferring 50 % peaks near 50 % of max G, a
guest preferring 100 % peaks only when the ride touches max G.

**Why a Gaussian.** It peaks *exactly* at the preference for every value of `P`, falls off
smoothly (no cliff an operator could "game" by hovering on its edge), and becomes negligible
well before the nausea rule (§6.4) begins — so the two rules do not fight.

**Why these constants.**

- `R_h = 1.0 pt/s` — a perfect match for 10 s adds **10 points**. A short ride at the right
  intensity makes a guest visibly happier; a whole minute of it takes a 40-point guest to
  100.
- `σ = 10 pts` — the reward is generous within ±10 points of the preference and has
  practically vanished by ±30:

| `Δ` | Reward factor `exp(−½(Δ/σ)²)` | Gain rate |
|----:|------------------------------:|----------:|
| 0 | 1.000 | 1.000 pt/s |
| 10 | 0.607 | 0.607 pt/s |
| 20 | 0.135 | 0.135 pt/s |
| 30 | 0.0111 | **≈ 0.011 pt/s** (negligible) |

The reward is always ≥ 0: a poor match simply earns nothing. Mood does not punish a ride
that is too *tame* — only one that is far too *intense* (§6.4).

---

## 6.4 Far too intense → nausea grows exponentially

While the experienced intensity exceeds the preference by **30 points or more**,

```
I − P ≥ E_n                                      E_n = 30 pts
```

nausea grows by the linear ODE

```
dN/dt = r₀ + k · N                               r₀ = 0.5 pt/s,  k = 0.15 /s
```

The base rate `r₀` starts nausea from zero (a pure `k·N` term never would), and the `k·N`
term makes the rise **accelerate** in proportion to the nausea already accumulated — the
longer the ordeal, the faster it gets worse. Below the threshold this rule adds nothing, and
nausea never recovers during the ride.

### Exact discrete step

The ODE has a closed-form solution, so each tick integrates it **exactly** rather than with
an Euler step:

```
N' = N · e^(k·dt) + (r₀ / k) · (e^(k·dt) − 1)
N' = min(100, N')
```

It costs one `exp` per tick, has no step-size error, and gives the same result whether a
second is covered in one step or in 120 — so the numbers below hold regardless of the fixed
`1/120 s` timestep.

### Worked numbers (from `N = 0`)

`N(t) = (r₀/k) · (e^(k·t) − 1) = 3.333 · (e^(0.15·t) − 1)`

| Time in the condition | Nausea |
|----------------------:|-------:|
| 5 s | 3.72 |
| 10 s | **11.6 ≈ 12** |
| 20 s | **63.6 ≈ 63** |
| 22.9 s | 100 (saturated) |

Seconds 0–5 add 3.72 points; seconds 5–10 add 7.88 — the growth accelerates.

**Why these constants.** `E_n = 30` sits exactly where the happiness reward has died away
(§6.3), so a ride is either enjoyable, merely dull, or sickening — never both rewarding and
sickening at once. `r₀` and `k` are chosen so a few seconds of excess are shrugged off, ten
seconds is unpleasant, and twenty seconds is miserable.

---

## 6.5 Holding max G → a nausea penalty per episode

Whenever a gondola's felt `|G|` stays **at or above** `G_max` continuously for **longer than**
`T_maxG`, each of its passengers gains `ΔN_maxG` nausea points, capped at 100:

```
T_maxG  = 1 s
ΔN_maxG = 25 pts
```

The rule is tracked **per gondola** — it is about the gondola's G-force — with a timer and
an "already penalised" flag:

```
each tick, after the G-forces are updated:
  if |G| ≥ G_max:
      t_maxG += dt
      if t_maxG > T_maxG and not penalised:
          every occupant: N ← min(100, N + ΔN_maxG)
          penalised ← true
  else:
      t_maxG ← 0,  penalised ← false          // the episode is over
```

| Scenario | Penalty |
|----------|--------:|
| max G held 3 s continuously | +25 (once) |
| max G touched for 0.5 s | 0 |
| two separate 1.5 s episodes | +50 |
| passenger at nausea 90 completes an episode | → 100 (capped) |

The penalty stacks with §6.4: a guest who prefers 60 % and sits at max G is past the 30-point
excess too, so both rules apply.

---

## 6.6 Tick order and determinism

Within each gondola step (the fixed `1/120 s` tick of doc 1):

1. update the felt G-forces (doc 5);
2. compute `I` from them (§6.2);
3. every occupant: happiness gain (§6.3), then mismatch nausea (§6.4);
4. advance the gondola's max-G episode and apply its penalty (§6.5);
5. integrate the gondola's swing (doc 4).

Every step is a pure function of the passenger's ratings and the gondola's G-force at that
tick — no randomness, no wall clock — so replaying a seeded ride with the same operator
inputs reproduces every mood exactly. The per-tick cost is a square root and two `exp`
calls per passenger, with no allocation.

---

## 6.7 Telemetry

Each telemetry snapshot carries a rider-experience summary across everyone on board: the
rider count and the average happiness, preferred intensity and nausea. With nobody on board
the averages are **absent** (not 0), so a client can show an explicit empty state.

---

## 6.8 What this doc gives the test suite

| Behaviour | Assertion |
|-----------|-----------|
| Intensity scale | `|G| = 2.25 g` ⇒ `I = 50`; `|G| > G_max` ⇒ `I = 100`; ride at rest ⇒ `I = 0` |
| Happiness peaks at the preference | `P = 50`: 10 s at `I = 50` gains ≥ 5 points and more than 10 s at `I = 80` |
| … for every preference | `P = 100`: 10 s at `I = 100` gains ≥ 5 points and more than 10 s at `I = 60` |
| Happiness saturates | `H = 99`, a minute at `I = P` ⇒ `H = 100`, never above |
| Nausea threshold | `P = 50`: a minute at `I = 79` ⇒ `N = 0`; 5 s at `I = 85` ⇒ `N > 0` |
| Nausea accelerates | `P = 50`, `I = 90`: gain in seconds 5–10 > gain in seconds 0–5; ≈ 12 / 63 after 10 / 20 s |
| Max-G episodes | 3 s ⇒ +25 once; 0.5 s ⇒ 0; two 1.5 s episodes ⇒ +50; 90 ⇒ 100 |
| Determinism | the same seeded ride run twice ⇒ identical moods at every tick |
| Averages | riders (60, 50, 0) and (80, 90, 40) ⇒ 2 riders, averages 70 / 70 / 20; empty ⇒ absent |

---

*Back to the [index](README.md). Default numeric parameters:
[appendix-parameters.md](appendix-parameters.md).*
