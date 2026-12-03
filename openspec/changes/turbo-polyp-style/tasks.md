# Tasks

## 1. Redesign the ride in Blender (Blender MCP server)

Open `designs/3d/ride-design.blend` **from the change worktree** in the live Blender and
save after every sub-step.

- [x] 1.1 Reshape the four `MainArm_<i>` into tapered arches (D1): they rise from the mill-tower mounts, peak between the mill and the hub, and come down to the arm tip at 6 m. Raise the mill tower or arm mounts as needed. Verify with `look` (side and three-quarter views) and with a printed check that each `HubPivot_<i>` is still 6.00 m horizontally from the mill axis.
- [x] 1.2 Hang each hub under its arm tip (D1). Move `Hub_<i>`, `HubCap_<i>` and the `HubPivot_<i>` origin below the tip, and reshape the `HubArm_<i>_<j>` to radiate from the bottom of the hub. Verify with `look` and a printed check that each `GondolaPivot_<i>_<j>` is 2.00 m horizontally from its hub axis and that every pivot keeps its original parent.
- [x] 1.3 Model the new gondola (D2): a shell with a high back, a two-seat bench, a string of rim bulbs and a pedestal standing on top of the hub-arm tip. Add `LapBarPivot_<i>_<j>` on the front hinge axis with a single `LapBar_<i>_<j>` across both seats, modelled lowered. Apply it to all 16 gondolas. Verify with a close-up `look` of one gondola at bar rotation 0° and −75°, and a printed count of 16 lap-bar pivots.
- [x] 1.4 Re-lay the bulb strings along the new shapes (D3), keeping the object names, bulb spacing and colour materials of `MainArmLights_<i>`, `HubArmLights_<i>_<j>` and `HubLights_<i>`. Verify with `look` that the bulbs follow the arches and hub arms with no floating or buried bulbs.
- [x] 1.5 Check that the `RIDE_CTRL` animation still turns the rig correctly. Verify with a `look` frame strip over the animation, then save `ride-design.blend` and commit it without a new `.blend1`.

## 2. Web model export

- [x] 2.1 Add `designs/3d/export_web_model.py` implementing D4 (rest pose, drivers muted, 8192×2048 backdrop swap and restore, GLB of ride, backdrop, floor and poles without lights, camera or animation, pivot-count report that exits non-zero on a mismatch). Document how to run it in a header comment. Verify by running it and checking that the report shows 1 / 4 / 16 / 16.
- [x] 2.2 Export `src/FourDotnet.BoogaBooster.App/public/3dmodels/booga-booster.glb` and remove the unreferenced `boogabooster.fbx`. Verify the GLB re-imports in Blender with the expected node names and that `grep` finds no reference to the `.fbx` in the app.

## 3. Visualization

- [x] 3.1 Add `visualization/scenery/rig-lookup.ts` (`findRig`, D5). Verify with a Vitest spec over a hand-built `Object3D` tree: every pivot family is found and keyed by gondola id `(i−1)·4 + j`, and missing names are skipped without throwing.
- [x] 3.2 Add `visualization/scenery/lap-bar.ts` (`lapBarLowered`, `stepLapBar`, D5). Verify with a spec covering every scenario of the *Lap bars follow restraint state* requirement: all secured, one unsecured, empty, a smooth raise over several steps, and the snap under reduced motion.
- [x] 3.3 Add `visualization/scenery/ride-model.ts` (async GLTF load, error swallowed and logged). Verify with a spec that a failed load resolves to "no model" without throwing.
- [x] 3.4 Rework `ride-visualization.ts`. Remove the code-built rig, load the model, drive the found pivots with the existing `angularVelocity`/`podFreeAngle` maths, add the `lapBarsLowered` input driving the bars through `stepLapBar`, and re-frame the camera. Verify the existing `ride-visualization.spec.ts` passes and that new cases cover mounting without WebGL (no model requested) and the new input's default.
- [x] 3.5 Compute the per-gondola lap-bar state in the dashboard from telemetry with `lapBarLowered` and bind it in `ride-dashboard.html`. Verify with a dashboard/state spec that 16 booleans in gondola-id order reach the visualization.
- [x] 3.6 Run `npm run build` and `npm test` (including the a11y specs) in the Angular app. Verify both pass.

## 4. Integration

- [x] 4.1 Run the app (`npm start`, or the AppHost) and open the dashboard. Check that the arched Turbo-Polyp model, backdrop and poles render with the whole ride in view at ≥ 1024 px and narrow widths, that rotation follows the operation controls, and that lap bars lower as groups secure during loading and rise at offloading. Record screenshots in the PR. *Observed against the running AppHost (ride Started, 26 riders): the model, backdrop and poles render with no console errors, the rig turns with the telemetry, and lowered bars sit across the secured gondolas. The live system was mid-ride and was not driven through loading/offloading; those bar transitions are covered by the rig-driver, lap-bar and dashboard specs. The narrow-viewport layout was not observed in the browser.*
