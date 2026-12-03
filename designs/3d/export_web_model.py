"""Export the ride design to the web model the dashboard loads.

Turns ``designs/3d/ride-design.blend`` into
``src/FourDotnet.BoogaBooster.App/public/3dmodels/booga-booster.glb``. The GLB is a
build artifact of the .blend and this script: never edit it by hand.

Run it headless from the repository root::

    blender -b designs/3d/ride-design.blend -P designs/3d/export_web_model.py

or inside a running Blender that has ``ride-design.blend`` open (for example through
the Blender MCP server)::

    exec(open(r"<repo>/designs/3d/export_web_model.py").read())

What it does:

1. Puts the rig in its rest pose. It goes to frame 0 and mutes the pivot drivers
   (which read their speeds from ``RIDE_CTRL``). The mill and hubs keep their frame-0
   angles. The gondola and lap-bar pivots are zeroed, so the lap bars are lowered.
2. For the duration of the export, swaps the 16384x4096 backdrop artwork for an
   8192x2048 copy (most GPUs cap textures at 8192 or 16384), then restores it.
3. Exports the ride, backdrop, floor and light poles as a Y-up GLB. It leaves out the
   camera and the Blender lights (the app lights the scene itself), exports no
   animation, and applies modifiers.
4. Prints how many of each pivot family it exported. If a count is not
   1 MainPivot / 4 HubPivot / 16 GondolaPivot / 16 LapBarPivot, it fails: it exits
   non-zero when headless and raises inside a running Blender.

Nothing is saved back into the .blend: the pose, drivers and image are restored after
the export.
"""

import os
import re
import sys
import tempfile

import bpy

BACKDROP_IMAGE = "booga-booster-backdrop-16384x4096.jpg"
WEB_TEXTURE_SIZE = (8192, 2048)
OUTPUT = os.path.join("src", "FourDotnet.BoogaBooster.App", "public", "3dmodels", "booga-booster.glb")

# name pattern -> required count in the exported model
EXPECTED_PIVOTS = {
    r"MainPivot": 1,
    r"HubPivot_\d+": 4,
    r"GondolaPivot_\d+_\d+": 16,
    r"LapBarPivot_\d+_\d+": 16,
}
DRIVEN = re.compile(r"^(MainPivot|HubPivot_\d+|GondolaPivot_\d+_\d+|LapBarPivot_\d+_\d+)$")
ZEROED = re.compile(r"^(GondolaPivot_\d+_\d+|LapBarPivot_\d+_\d+)$")


def repo_root():
    blend = bpy.data.filepath
    if not blend:
        raise RuntimeError("Open designs/3d/ride-design.blend before exporting.")
    return os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(blend))))


def rest_pose(scene):
    """Mute the pivot drivers and settle the rest pose; return a function that undoes it."""
    frame = scene.frame_current
    scene.frame_set(0)
    saved = []
    for obj in scene.objects:
        if not DRIVEN.match(obj.name):
            continue
        muted = []
        if obj.animation_data:
            for fc in obj.animation_data.drivers:
                muted.append((fc, fc.mute))
                fc.mute = True
        saved.append((obj, tuple(obj.rotation_euler), muted))
        # The mill and hubs keep their frame-0 pose: each hub's driver carries a
        # constant 0/90/180/270 degree offset that places its gondolas, and the app
        # rotates every pivot relative to the pose it was exported in. Gondolas
        # (whose frame-0 pose is a swing offset) and lap bars (lowered) go to zero.
        if ZEROED.match(obj.name):
            obj.rotation_euler = (0.0, 0.0, 0.0)

    def restore():
        for obj, rot, muted in saved:
            obj.rotation_euler = rot
            for fc, was in muted:
                fc.mute = was
        scene.frame_set(frame)

    return restore


def web_backdrop():
    """Point the backdrop image at a downscaled temporary copy; return a restore function."""
    image = bpy.data.images.get(BACKDROP_IMAGE)
    if image is None:
        print(f"[export] backdrop image {BACKDROP_IMAGE} not found; exporting textures as they are")
        return lambda: None
    original = image.filepath
    tmp = os.path.join(tempfile.mkdtemp(prefix="booga-export-"), "booga-booster-backdrop-8192x2048.jpg")
    copy = image.copy()
    copy.scale(*WEB_TEXTURE_SIZE)
    copy.filepath_raw = tmp
    copy.file_format = "JPEG"
    copy.save()
    bpy.data.images.remove(copy)
    image.filepath = tmp
    image.reload()

    def restore():
        image.filepath = original
        image.reload()

    return restore


def export_objects(scene):
    return [o for o in scene.objects if o.type not in {"CAMERA", "LIGHT"} and o.visible_get()]


def check_counts(names):
    report, ok = [], True
    for pattern, want in EXPECTED_PIVOTS.items():
        got = sum(1 for n in names if re.fullmatch(pattern, n))
        ok &= got == want
        report.append(f"{pattern}: {got}/{want}{'' if got == want else '  <-- MISMATCH'}")
    return ok, report


def main():
    scene = bpy.context.scene
    out = os.path.join(repo_root(), OUTPUT)
    os.makedirs(os.path.dirname(out), exist_ok=True)

    restore_pose = rest_pose(scene)
    restore_image = web_backdrop()
    try:
        objects = export_objects(scene)
        names = [o.name for o in objects]
        ok, report = check_counts(names)
        print("[export] pivots:\n  " + "\n  ".join(report))
        if not ok:
            raise RuntimeError("pivot counts do not match the expected rig; not exporting")

        for o in scene.objects:
            o.select_set(False)
        for o in objects:
            o.select_set(True)
        bpy.ops.export_scene.gltf(
            filepath=out,
            export_format="GLB",
            use_selection=True,
            export_yup=True,
            export_apply=True,
            export_lights=False,
            export_cameras=False,
            export_animations=False,
            export_extras=True,
            export_image_format="JPEG",
            export_jpeg_quality=85,
        )
        print(f"[export] wrote {out} ({os.path.getsize(out) / 1e6:.1f} MB, {len(objects)} objects)")
    finally:
        restore_image()
        restore_pose()


try:
    main()
except Exception as exc:  # noqa: BLE001 - report, then fail the run
    print(f"[export] FAILED: {exc}")
    if bpy.app.background:
        sys.exit(1)
    raise
