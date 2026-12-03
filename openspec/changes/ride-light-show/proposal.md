## Why

> **Depends on `turbo-polyp-style`.** That change redesigns the ride as a
> Turbo-Polyp-style rig, adds the web-model export script and the model loader, and owns
> the `ride-3d-scenery` capability. Apply this change only after `turbo-polyp-style` is
> merged into `development`.

Once `turbo-polyp-style` lands, the dashboard shows the designed ride with its arched
arms, its half-round artwork backdrop and its eight light poles. Its thousands of
decorative bulbs, however, are static geometry. A carnival ride is sold by its lights, so
the twin should put on a light show from the moment the app opens.

## What Changes

- The web-model export (`designs/3d/export_web_model.py`, from `turbo-polyp-style`) is
  extended to turn every decorative bulb into addressable bulb data. This covers the bulb
  strings along the arched arms, the hubs, the crown, the base, the gondola rims, the
  backdrop and the poles. The pole spotlights are exported too.
- A light show drives every decorative bulb. It has **12 patterns**; from app start each
  pattern plays **5 loops**, then the next pattern starts, cycling through all 12 forever.
- Each pole carries a narrow-beam spotlight in a theme colour (pink, cyan, gold,
  purple), aimed at the ride. The spots **blink and fade** and light both the ride and
  the backdrop behind it.
- The scene switches to night lighting with bloom, so the bulbs glow.
- The show never flashes faster than 3 times per second. Under `prefers-reduced-motion`,
  the bulbs and spots hold a calm, steady glow.
- **BREAKING (visual only):** the lighting of the visualization changes. There are no
  API or data-contract changes.

## Capabilities

### New Capabilities

- `ride-light-show`: the decorative bulb patterns, their sequencing (5 loops each,
  cycling through 12), the blinking/fading pole spotlights, and their safety limits
  (flash rate, reduced motion).

### Modified Capabilities

<!-- none. The ride model, backdrop, poles, telemetry-driven rig and safe degradation
belong to `ride-3d-scenery`, introduced by `turbo-polyp-style`; nothing here changes its
requirements. ride-dashboard-layout and motor-direction-control are unaffected. -->

## Impact

- `designs/3d/export_web_model.py`: bulb extraction and spotlight export are added.
- Angular app, `ride-dashboard/visualization/`:
  - New light-show modules come with Vitest specs.
  - `scenery/ride-model.ts` gains bulb groups and spots.
  - The visualization component gains night lighting, bloom and the show loop.
- `public/3dmodels/booga-booster.glb` is re-exported with bulb data and spotlights.
- No backend, API or telemetry changes. No new npm dependencies (three.js already ships
  the bloom post-processing passes).
