# Design

## Context

- **The design file.** `designs/3d/ride-design.blend` holds the ride, a backdrop
  (`Backdrop`, `BackdropFrame`, a 16384×4096 artwork JPEG), a `Floor`, eight light poles
  (`LightPole_<k>`, `PoleLamp_<k>`, `PoleSpot_<k>`, …), scene lights and a `RIDE_CTRL`
  animation controller. The rig is a named pivot hierarchy:
  `MainPivot → HubPivot_<i> → GondolaPivot_<i>_<j> → Gondola_<i>_<j>`, with the meshes
  `MainArm_<i>`, `Hub_<i>`, `HubCap_<i>` and `HubArm_<i>_<j>`. Indices are **1-based**
  (`i` = hub 1–4, `j` = gondola 1–4). The decorative bulbs are merged meshes per part
  (`MainArmLights_<i>`, `HubArmLights_<i>_<j>`, `HubLights_<i>`, `MainCrownLights`,
  `BaseLights`, `BackdropLights`, `PoleBulbs_<k>`). Today the arms are straight and level
  and the rig sits low.
- **The visualization.** `ride-visualization.ts` builds a box-and-cylinder rig in code. It
  animates three kinds of pivot from five inputs (mill/hub speed and direction, gondola
  brake) through the pure, tested helpers `angularVelocity` and `podFreeAngle`. It has no
  seat input.
- **Seat state.** Seat state already reaches the frontend. `RideTelemetry.gondolas[]`
  carries `id = hubIndex·4 + index + 1` and `seats[].state` ∈
  {`empty`, `occupied-unsecured`, `secured`}.
- **The Blender MCP server** drives a live Blender. It is open on an unrelated default
  scene, so the design file is opened explicitly.

## Goals / Non-Goals

**Goals:**
- A Turbo-Polyp silhouette that stays recognisable at dashboard size: big arches,
  hanging hubs, and gondolas on top of the hub arms.
- Keep the existing pivot names and hierarchy, so the telemetry maths and the coming
  light show plug straight in.
- A web model that is a reproducible build artifact of the `.blend` and one script.

**Non-Goals:**
- Physics. `RideParameters`, `docs/` and the backend stay untouched (see proposal).
- The tilting/lifting main arms of a real Polyp. The arms are rigid and the ride does not
  rise or tilt.
- Lights, bloom and the night scene, which stay in `ride-light-show`. Here the bulbs are
  exported as plain static geometry.
- Showing occupancy (riders) in the gondolas.

## Decisions

### D1. Reshape the rig in place, keeping names, pivots and reach

The redesign happens in the existing file through the Blender MCP server, as small
scripted steps checked with `look`. Each pivot keeps its name, its parent and its
**horizontal** position:

- `HubPivot_<i>` stays 6 m from the mill axis.
- `GondolaPivot_<i>_<j>` stays 2 m from its hub axis.

Only heights and meshes change. The starting dimensions below are indicative and may be
tuned by eye, but the reach may not change:

| Element | Shape | Indicative height |
| --- | --- | --- |
| Arm mounts on the mill tower | — | ≈ 3.5 m |
| `MainArm_<i>` | a beveled Bézier arch, converted to a mesh, tapering towards the tip | peak ≈ 6.5 m at ≈ 2.5 m out; tip ≈ 3.8 m at 6 m out |
| `Hub_<i>` / `HubCap_<i>` | a motor housing hanging under the arm tip | ≈ 3.8 → 2.0 m |
| `HubPivot_<i>` origin | on the hub axis, at the bottom of the housing | — |
| `HubArm_<i>_<j>` | radiating from the bottom of the hub, slightly drooped | ≈ 1.2 m at the gondola pivot |
| `Gondola_<i>_<j>` | stands on top of the hub-arm tip | — |

*Why not a new file or new names:* the pivot names are the contract with
`ride-light-show` and with the loader (D4); renaming them buys nothing.

### D2. A gondola with a hinged lap bar

Each `Gondola_<i>_<j>` becomes a rounded open shell (a tub with a high back and a
two-seat bench, plus a pedestal onto the hub arm), in the same colour scheme. A new empty
`LapBarPivot_<i>_<j>`, parented to the gondola, sits on the hinge axis at the front-top
of the shell, across both seats. The lap bar mesh `LapBar_<i>_<j>` is its child.

- The bar is modelled **lowered**: rest rotation 0, lying across both seats at lap
  height.
- **Raised** is a rotation of −75° about the pivot's local hinge axis.

The bar belongs to the gondola, so it turns with it.

*Alternative:* two per-seat bars, matching the per-seat restraint in the domain. Rejected,
because the requirement is a single front bar like a real Polyp. D5 reconciles this with
the per-seat state.

### D3. Bulbs follow the new arms

The existing bulb strings (`MainArmLights_<i>`, `HubArmLights_<i>_<j>`, `HubLights_<i>`)
are rebuilt along the new curves at the same bulb spacing and with the same colour
materials, keeping their names. The new gondola shell keeps a string of rim bulbs, as the
old gondola had. This change exports them as ordinary meshes.
`ride-light-show` later extracts them into addressable bulbs from these same objects.

### D4. Export script and GLB

`designs/3d/export_web_model.py` runs inside Blender, headless
(`blender -b ride-design.blend -P export_web_model.py`) or through the MCP server. It:

1. sets the frame to 0 and mutes the pivot drivers. The mill and hubs keep their frame-0
   angles: each hub's driver carries a constant 0/90/180/270° offset that places its
   gondolas. The gondola and lap-bar pivots are zeroed, so the lap bars are lowered. The
   app turns every pivot relative to the rest orientation it was exported in;
2. swaps the 16k backdrop image for an 8192×2048 copy for the duration of the export (most
   GPUs cap textures at 8192 or 16384), then restores it;
3. exports the ride, the backdrop, the floor and the poles as
   `src/FourDotnet.BoogaBooster.App/public/3dmodels/booga-booster.glb`. It excludes the
   camera and the Blender lights, does not export animation, and applies modifiers;
4. prints a report listing the count of each pivot family found (1 / 4 / 16 / 16 lap
   bars). If any count is wrong, the script exits non-zero.

glTF is Y-up: the mill and hubs turn about Y in three.js.

### D5. Frontend: loader, rig lookup and lap-bar driver as plain TypeScript

The work splits into small modules under `visualization/scenery/`, so the logic is unit
testable without WebGL:

- **`rig-lookup.ts`: `findRig(root)`.** It walks a loaded `Object3D` tree and returns
  `{ mainPivot, hubPivots[4], gondolaPivots[16], lapBars[16] }`, keyed by gondola id
  `(i−1)·4 + j`, which is the telemetry's id. Missing names are skipped, not thrown.
- **`lap-bar.ts`.** `stepLapBar(current, target, dtSeconds, reducedMotion)` moves an
  angle toward its target at a fixed rate (full travel ≈ 1.2 s). It snaps under reduced
  motion.
- **`rig-driver.ts`.**
  - `driveRig(rig, lowered)` captures each pivot's rest quaternion.
  - `poseRig(rig, frame)` sets every pivot to `rest × R(axis, angle)`, using the
    unchanged `podFreeAngle` and brake logic, and steps the lap bars.
- **`ride-model.ts`.** It loads the GLB with `GLTFLoader` after the scene is up. On error,
  it logs to the console and leaves the scene empty.

`lapBarLowered(seats)` is `true` when at least one seat is occupied and every occupied
seat is `secured`. It lives in `models/ride.models.ts` next to the other seat-state
derivations, so the state layer does not depend on the visualization.

The component deletes its hand-built rig (the box rig code and its dimension table). It
calls `poseRig` once per frame. It gains one input,
`lapBarsLowered = input<readonly boolean[]>([])`, indexed by gondola id − 1.
`RideStateService.lapBarsLowered` computes that input from the telemetry gondolas with
`lapBarLowered`, collapsing unchanged values. Seat semantics stay in one tested function,
and no contract changes.
The camera is pulled back and raised so the arch tops stay in frame.

*Alternative:* pass the full gondola telemetry into the visualization. Rejected, because
the component only needs one boolean per gondola, and a narrow input keeps its
change-detection cheap.

### D6. The old FBX goes

`public/3dmodels/boogabooster.fbx` is unreferenced and is removed. The GLB replaces it.

## Risks / Trade-offs

- **[A taller model needs a different framing]** → The camera is re-framed (D5), and the
  integration check confirms the whole ride is in view at 1024 px and narrow widths.
- **[GLB size (≈ 8–10 MB) delays the first paint of the model]** → The model loads
  asynchronously, so the stage is visible immediately. Draco compression is possible
  later.
- **[Editing the live `.blend` through MCP can lose work if Blender crashes]** → Save
  after each sub-step. The file is versioned in git, so the worktree copy is the one being
  edited.
- **[Blender's `.blend1` backup ends up tracked]** → One is already tracked. Do not commit
  a new backup; only `ride-design.blend` changes.
- **[`ride-light-show` was written against the old geometry]** → It is amended in this
  proposal: its D1 extends this export script, and its loader task builds on `ride-model.ts`.
  The change must be applied after this one.
- **[Name-based lookup is brittle]** → The export script's count report (D4) and the
  `findRig` spec pin the expected names on both sides.

## Migration Plan

This is a visual-only change. Rolling back means reverting the PR: the previous `.blend`
and the code-built rig come back together. `ride-light-show` must not be applied before
this change is merged into `development`.
