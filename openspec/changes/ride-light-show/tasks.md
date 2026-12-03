# Tasks

> Apply only after `turbo-polyp-style` is merged into `development`. This change extends
> its export script, `scenery/ride-model.ts` and `scenery/rig-lookup.ts`.

## 1. Web model export

- [ ] 1.1 Extend `designs/3d/export_web_model.py` with D1: bulb extraction into `extras.bulbs` for every light mesh (the arched-arm strings included), gondola rim bulbs on `GondolaBulbs_<i>_<j>`, theme colours on the spot heads, and `KHR_lights_punctual` export of the pole spots. Extend its report with a bulb count per group. Verify by running it in Blender and checking that the report lists every bulb group with a non-zero count.
- [ ] 1.2 Re-export `src/FourDotnet.BoogaBooster.App/public/3dmodels/booga-booster.glb`. Verify that the GLB loads in Blender's glTF importer with the expected bulb nodes and the eight pole spots.

## 2. Light-show engine (plain TypeScript)

- [ ] 2.1 Add `visualization/light-show/bulb.ts` (bulb descriptor, colours, group kinds) and `light-patterns.ts` with the 12 patterns of D3. Verify with a Vitest spec: 12 unique names, positive loop durations, and brightness in [0, 1] that is deterministic for sampled bulbs and phases.
- [ ] 2.2 Add `light-show-sequencer.ts` (D4): 5 loops per pattern, cycling forever, starting at pattern 0. Verify with a spec covering the start, the switch after the fifth loop, and the wrap after the twelfth pattern.
- [ ] 2.3 Add `spot-effects.ts` (D5): per-pole fade and blink brightness with phase offsets. Verify with a spec that the values stay in [0, 1], vary over time, and differ between poles.
- [ ] 2.4 Add the flash-rate safety spec (D7) over every pattern and spot effect. Verify that it passes with at most 3 off→on transitions per second.

## 3. Lights in the visualization

- [ ] 3.1 Extend `scenery/ride-model.ts` to build the `InstancedMesh` bulb groups and bulb descriptors from `extras.bulbs`, and to collect the pole spots, lenses and beam cones. Verify with a spec that feeds a hand-built `Object3D` tree with `userData.bulbs` and asserts the instanced groups and descriptors.
- [ ] 3.2 Extend `ride-visualization.ts` with night lighting, bloom (D6), and the light show and spot effects, with a steady glow under reduced motion. Leave the telemetry-driven rig and lap bars from `turbo-polyp-style` unchanged. Verify that the existing `ride-visualization.spec.ts` still passes.
- [ ] 3.3 Run `npm run build` and `npm test` in the Angular app. Verify both pass.

## 4. Integration

- [ ] 4.1 Run the app (`npm start`) and open the dashboard. Check that the bulb patterns render (switching after 5 loops) on the arched model, that the spots blink and fade, and that rotation and lap bars still follow telemetry. Record a screenshot in the PR.
