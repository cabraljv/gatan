"""Generate the die model and its baked throw animations, export FBX, and render review media.

Run (from the repository root):
  blender --background --factory-startup --python art/blender/build_dice.py -- [--no-render] [--no-export] [--no-video]

Outputs:
  Packages/com.camitan.content/Models/Pieces/Die.fbx                (static die, pivot at its center)
  Packages/com.camitan.content/Models/Pieces/DiceTray.fbx           (felt tray the throws land in, pivot on the felt)
  Packages/com.camitan.content/Animations/Dice/DiceThrow_<n>.fbx     (two animated dice per throw)
  art/renders/dice-turntable.png                                     (four-angle model review strip)
  art/renders/dice-throws.png                                        (throw trajectories, frame strip)
  art/renders/dice-throws.mp4                                        (every throw, played back to back)
  art/renders/dice-throws.blend                                      (the preview scene, for Blender review)

Each throw lands with face 1 up on both dice; the result is shown by rotating the die mesh under
the animated root (`dice.result_rotation`). Throws travel along local +X and land on the plane z = 0.
"""
import math
import os
import sys
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
for sub in ("lib", "terrain", "buildings", "dice"):
    sys.path.insert(0, os.path.join(HERE, sub))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import camitan_art as art  # noqa: E402
import dice  # noqa: E402
import tiles  # noqa: E402
import pieces  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CONTENT = os.path.join(ROOT, "Packages", "com.camitan.content")
RENDER_DIR = os.path.join(ROOT, "art", "renders")
THROW_COUNT = 4
# Results shown in the review media, one pair per throw.
PREVIEW_RESULTS = [(3, 5), (6, 6), (1, 4), (2, 6)]


def parse_args():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return "--no-render" not in args, "--no-export" not in args, "--no-video" not in args


def make_rig(name, die_mesh, value=1):
    """Animated root (pivot at the die center) with the die mesh as a child."""
    root = bpy.data.objects.new(name, None)
    root.empty_display_type = "CUBE"
    root.empty_display_size = dice.HALF
    root.rotation_mode = "QUATERNION"
    bpy.context.scene.collection.objects.link(root)
    mesh_obj = bpy.data.objects.new(name + "_Mesh", die_mesh)
    mesh_obj.rotation_mode = "QUATERNION"
    mesh_obj.rotation_quaternion = dice.result_rotation(value)
    mesh_obj.parent = root
    bpy.context.scene.collection.objects.link(mesh_obj)
    return root, mesh_obj


def key_track(root, frames, offset=0):
    previous = None
    for index, (position, rotation) in enumerate(frames):
        if previous is not None and previous.dot(rotation) < 0.0:
            rotation = -rotation  # keep quaternion keys on one hemisphere for clean interpolation
        root.location = position
        root.rotation_quaternion = rotation
        root.keyframe_insert("location", frame=offset + index)
        root.keyframe_insert("rotation_quaternion", frame=offset + index)
        previous = rotation


def export_throw(index, throw, die_mesh):
    art.clear_scene()
    scene = bpy.context.scene
    scene.name = f"DiceThrow_{index}"
    scene.render.fps = dice.FPS
    mesh = die_mesh()
    roots = []
    for lane, frames in zip(("A", "B"), throw):
        root, mesh_obj = make_rig(f"Die_{lane}", mesh.data)
        key_track(root, frames)
        roots += [root, mesh_obj]
    bpy.data.objects.remove(mesh)
    scene.frame_start = 0
    scene.frame_end = len(throw[0]) - 1
    path = os.path.join(CONTENT, "Animations", "Dice", f"DiceThrow_{index}.fbx")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    # A dot-prefixed sibling stays on the same volume and is ignored by Unity's importer.
    handle, pending = tempfile.mkstemp(prefix=".camitan-", suffix=".fbx", dir=os.path.dirname(path))
    os.close(handle)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in roots:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=pending,
        use_selection=True,
        object_types={"EMPTY", "MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="OFF",
        colors_type="SRGB",
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=False,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        use_metadata=False,
    )
    art.replace_file(pending, path)
    print(f"[camitan-art] Animations/Dice/DiceThrow_{index}: {len(throw[0])} frames")


def review_turntable(die_mesh):
    art.clear_scene()
    obj = die_mesh()
    obj.data.materials.append(art.preview_material())
    camera = art.setup_render(384)
    frames = []
    for index, (yaw, pitch) in enumerate([(-35, 38), (55, 38), (145, 20), (235, 60)]):
        name = f"Die_Review_{index}"
        art.frame_camera(camera, [obj], yaw_degrees=yaw, pitch_degrees=pitch, margin=1.0)
        art.render(os.path.join(RENDER_DIR, "models", name + ".png"))
        frames.append(name)
    _contact_sheet(frames, os.path.join(RENDER_DIR, "dice-turntable.png"), columns=4)
    _remove_frames(frames)


def preview_scene(throws, die_mesh):
    """Every throw back to back on a table beside a few tiles, with the preview results applied."""
    art.clear_scene()
    scene = bpy.context.scene
    scene.render.fps = 30
    mesh = die_mesh()
    material = art.preview_material()
    mesh.data.materials.append(material)
    rigs = [make_rig(f"Die_{lane}", mesh.data) for lane in ("A", "B")]
    bpy.data.objects.remove(mesh)
    offset = 0
    pauses = []
    for throw, results in zip(throws, PREVIEW_RESULTS):
        for (root, mesh_obj), frames, value in zip(rigs, throw, results):
            # Preview at 30 fps: keep every other simulated frame.
            key_track(root, frames[::2] + [frames[-1]], offset)
            mesh_obj.rotation_quaternion = dice.result_rotation(value)
            mesh_obj.keyframe_insert("rotation_quaternion", frame=offset)
        offset += len(throw[0][::2]) + 1 + 12
        pauses.append(offset)
    for rig in rigs:
        for fcurve in _fcurves(rig[1]):
            for point in fcurve.keyframe_points:
                point.interpolation = "CONSTANT"
    scene.frame_start = 0
    scene.frame_end = offset - 1

    table = _plane((0.6, 0.0, -0.3), 8.0, art.hex_color("8a5a35"))
    table.data.materials.append(_flat_material("Table", art.hex_color("8a5a35")))
    props = []
    for (terrain, variant), (q, r) in zip([("Fields", 0), ("Forest", 1), ("Pasture", 2)],
                                          [(0, 0), (1, 0), (0, 1)]):
        tile = tiles.build_tile(terrain, variant)
        tile.location = (math.sqrt(3) * (q + r / 2) - 0.6, 1.5 * r + 2.2, 0.0)
        props.append(tile)
    tray = dice.build_tray()
    props.append(tray)
    settlement = pieces.build_settlement()
    settlement.location = props[0].location + Vector((0.0, 1.0, art.TILE_TOP))
    props.append(settlement)
    for obj in props:
        obj.data.materials.append(material)

    camera = art.setup_render(720)
    scene.render.resolution_x = 1280
    camera.data.type = "PERSP"
    camera.data.lens = 50
    camera.location = (0.5, -2.3, 3.0)
    camera.rotation_euler = (Vector((0.5, 0.05, 0.1)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    return rigs, pauses


def check_results(rigs, pauses):
    """Every preview throw must come to rest showing its requested pair face-up."""
    scene = bpy.context.scene
    for pause, results in zip(pauses, PREVIEW_RESULTS):
        scene.frame_set(pause - 13)
        for (root, mesh_obj), value in zip(rigs, results):
            up = max(dice.FACE_NORMALS, key=lambda v: (mesh_obj.matrix_world.to_3x3() @ dice.FACE_NORMALS[v]).z)
            if up != value or abs(root.matrix_world.translation.z - dice.HALF) > 1e-4:
                raise RuntimeError(f"{root.name} rests on {up} at frame {pause - 13}, expected {value}")
    print("[camitan-art] preview results verified:", PREVIEW_RESULTS)


def _fcurves(obj):
    action = obj.animation_data.action
    if hasattr(action, "fcurves"):
        return action.fcurves
    # Layered actions (Blender 4.4+): curves live in the channelbag of the object's slot.
    from bpy_extras import anim_utils
    return anim_utils.action_get_channelbag_for_slot(action, obj.animation_data.action_slot).fcurves


def _plane(location, size, col):
    bpy.ops.mesh.primitive_plane_add(size=size, location=location)
    return bpy.context.object


def _flat_material(name, col):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    bsdf = material.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = tuple(art.srgb_to_linear(c) for c in col) + (1.0,)
    bsdf.inputs["Roughness"].default_value = 0.8
    return material


def render_strip(pauses):
    """Six moments of the first throw, side by side."""
    scene = bpy.context.scene
    end = pauses[0] - 12
    names = []
    for index, frame in enumerate([int(end * 0.05), int(end * 0.12), int(end * 0.25), int(end * 0.4), int(end * 0.6), end]):
        scene.frame_set(frame)
        name = f"Dice_Strip_{index}"
        art.render(os.path.join(RENDER_DIR, "models", name + ".png"))
        names.append(name)
    _contact_sheet(names, os.path.join(RENDER_DIR, "dice-throws.png"), columns=3)
    _remove_frames(names)


def render_video():
    scene = bpy.context.scene
    settings = scene.render.image_settings
    if hasattr(settings, "media_type"):
        settings.media_type = "VIDEO"
    settings.file_format = "FFMPEG"
    scene.render.ffmpeg.format = "MPEG4"
    scene.render.ffmpeg.codec = "H264"
    scene.render.ffmpeg.constant_rate_factor = "HIGH"
    path = os.path.join(RENDER_DIR, "dice-throws.mp4")
    scene.render.filepath = path
    bpy.ops.render.render(animation=True)
    if hasattr(settings, "media_type"):
        settings.media_type = "IMAGE"
    settings.file_format = "PNG"


def _remove_frames(names):
    """Delete intermediate frames, allowing Windows preview/indexer handles to close."""
    for name in names:
        path = os.path.join(RENDER_DIR, "models", name + ".png")
        for attempt in range(50):
            try:
                os.remove(path)
                break
            except PermissionError:
                time.sleep(0.1)


def _contact_sheet(names, path, columns):
    import numpy as np

    frames = []
    for name in names:
        image = bpy.data.images.load(os.path.join(RENDER_DIR, "models", name + ".png"))
        width, height = image.size
        frames.append(np.array(image.pixels[:], dtype=np.float32).reshape(height, width, 4))
        bpy.data.images.remove(image)
    height, width = frames[0].shape[:2]
    rows = (len(frames) + columns - 1) // columns
    sheet = np.zeros((rows * height, columns * width, 4), dtype=np.float32)
    for index, frame in enumerate(frames):
        row = rows - 1 - index // columns
        col = index % columns
        sheet[row * height:(row + 1) * height, col * width:(col + 1) * width] = frame
    out = bpy.data.images.new("ContactSheet", columns * width, rows * height, alpha=True)
    out.pixels[:] = sheet.ravel()
    pending = path + ".pending.png"
    out.filepath_raw = pending
    out.file_format = "PNG"
    out.save()
    art.replace_file(pending, path)


def main():
    do_render, do_export, do_video = parse_args()
    throws = dice.find_throws(THROW_COUNT)
    if len(throws) < THROW_COUNT:
        raise RuntimeError(f"only {len(throws)} acceptable throws found")
    print("[camitan-art] throw seeds:", [seed for seed, _ in throws])
    throws = [frames for _, frames in throws]
    if do_export:
        art.clear_scene()
        die = dice.build_die()
        art.export_fbx(die, os.path.join(CONTENT, "Models", "Pieces", "Die.fbx"))
        print(f"[camitan-art] Pieces/Die: {len(die.data.polygons)} faces")
        art.clear_scene()
        tray = dice.build_tray()
        art.export_fbx(tray, os.path.join(CONTENT, "Models", "Pieces", "DiceTray.fbx"))
        print(f"[camitan-art] Pieces/DiceTray: {len(tray.data.polygons)} faces")
        for index, throw in enumerate(throws):
            export_throw(index, throw, dice.build_die)
    if do_render:
        review_turntable(dice.build_die)
        rigs, pauses = preview_scene(throws, dice.build_die)
        check_results(rigs, pauses)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(RENDER_DIR, "dice-throws.blend"), compress=True,
                                    check_existing=False)
        render_strip(pauses)
        if do_video:
            render_video()


main()
