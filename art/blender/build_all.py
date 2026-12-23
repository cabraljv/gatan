"""Generate every Camitan model, export FBX into com.camitan.content, and render review PNGs.

Run (from the repository root):
  blender --background --factory-startup --python art/blender/build_all.py -- [--only NAME[,NAME...]] [--no-render] [--no-export]
      [--no-preview] [--compose]

Models are independent, so several `--only` runs may work side by side; finish with `--compose`, which only
rebuilds the contact sheet (from the per-model frames) and the board preview.

Outputs:
  Packages/com.camitan.content/Models/Terrain/Tile_<Terrain>_<n>.fbx
  Packages/com.camitan.content/Models/Pieces/<Piece>.fbx and NumberToken_<n>.fbx
  art/renders/models/<name>.png  (one review frame per model)
  art/renders/board-preview.png  (a composed board for overall look review)
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
for sub in ("lib", "terrain", "buildings"):
    sys.path.insert(0, os.path.join(HERE, sub))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import camitan_art as art  # noqa: E402
import pieces  # noqa: E402
import tiles  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
MODELS_DIR = os.path.join(ROOT, "Packages", "com.camitan.content", "Models")
RENDER_DIR = os.path.join(ROOT, "art", "renders")


def parse_args():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = args[args.index("--only") + 1].split(",") if "--only" in args else None
    if "--compose" in args:
        return [], True, False, True
    return only, "--no-render" not in args, "--no-export" not in args, "--no-preview" not in args


def catalog():
    for terrain in tiles.BUILDERS:
        for variant in range(tiles.VARIANTS):
            yield f"Tile_{terrain}_{variant}", "Terrain", (lambda t=terrain, v=variant: tiles.build_tile(t, v))
    for name, builder in pieces.BUILDERS.items():
        yield name, "Pieces", builder
    for number in pieces.NUMBERS:
        yield f"NumberToken_{number}", "Pieces", (lambda n=number: pieces.build_number_token(n))


FRONTED = ("Settlement", "City", "Bandit")
TURNTABLES = ("Settlement", "City", "Bandit", "Harbor")


def produce(name, folder, builder, do_render, do_export):
    art.clear_scene()
    obj = builder()
    obj.name = name
    obj.data.name = name
    if do_export:
        art.export_fbx(obj, os.path.join(MODELS_DIR, folder, name + ".fbx"))
    if do_render:
        art.match_unity_normals(obj)
        obj.data.materials.append(art.preview_material())
        camera = art.setup_render(384)
        # Pieces with a front are reviewed from the side the board turns toward the player.
        yaw = 145.0 if name in FRONTED else 0.0 if name.startswith("NumberToken") else -35.0
        art.frame_camera(camera, [obj], yaw_degrees=yaw, margin=0.95)
        art.render(os.path.join(RENDER_DIR, "models", name + ".png"))
        if name in TURNTABLES:
            frames = []
            for index in range(4):
                frame = f"{name}_Review_{index}"
                art.frame_camera(camera, [obj], yaw_degrees=145 + 90 * index, margin=0.95)
                art.render(os.path.join(RENDER_DIR, "models", frame + ".png"))
                frames.append(frame)
            contact_sheet(frames, os.path.join(RENDER_DIR, name.lower() + "-turntable.png"), columns=4)
            for frame in frames:
                os.remove(os.path.join(RENDER_DIR, "models", frame + ".png"))
    print(f"[camitan-art] {folder}/{name}: {len(obj.data.polygons)} faces")


def board_preview():
    """Compose a small board in Blender to review the overall look before Unity import."""
    art.clear_scene()
    material = art.preview_material()
    rng_terrains = ["Forest", "Pasture", "Fields", "Hills", "Mountains", "Fields", "Pasture", "Forest",
                    "Hills", "Desert", "Mountains", "Forest", "Pasture", "Fields", "Hills", "Forest",
                    "Pasture", "Fields", "Mountains"]
    numbers = [11, 12, 9, 4, 6, 5, 10, None, 3, 11, 4, 8, 8, 10, 9, 3, 5, 2, 6]
    coords = [(q, r) for q in range(-2, 3) for r in range(-2, 3) if abs(q + r) <= 2]
    objects = []
    for index, (q, r) in enumerate(coords):
        terrain = rng_terrains[index] if numbers[index] is not None else "Desert"
        obj = tiles.build_tile(terrain, index % tiles.VARIANTS)
        obj.location = (math.sqrt(3) * (q + r / 2), 1.5 * r, 0.0)
        objects.append(obj)
        if numbers[index] is not None:
            token = pieces.build_number_token(numbers[index])
            token.location = obj.location + Vector((0.0, 0.0, art.TILE_TOP))
            objects.append(token)
    pieces_layout = [("Settlement", (0.0, 1.0)), ("City", (math.sqrt(3) / 2, -0.5)),
                     ("Bandit", (0.0, 0.0))]
    for name, (x, y) in pieces_layout:
        obj = pieces.BUILDERS[name]()
        obj.location = (x, y, art.TILE_TOP)
        obj.rotation_euler = (0.0, 0.0, math.pi)  # fronts face the camera, as on the real board
        objects.append(obj)
    road = pieces.build_road()
    road.location = (math.sqrt(3) / 4, 0.75, art.TILE_TOP)
    road.rotation_euler = (0.0, 0.0, math.radians(-30))
    objects.append(road)
    for obj in objects:
        art.match_unity_normals(obj)
        obj.data.materials.append(material)
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0.0, 0.0, 0.0))
    water = bpy.context.object
    water_material = bpy.data.materials.new("Water")
    water_material.use_nodes = True
    water_material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.05, 0.25, 0.4, 1.0)
    water.data.materials.append(water_material)
    camera = art.setup_render(1024)
    art.frame_camera(camera, objects, yaw_degrees=0.0, pitch_degrees=50.0, margin=0.8)
    art.render(os.path.join(RENDER_DIR, "board-preview.png"))


def contact_sheet(names, path, columns=6):
    """Tile the per-model review frames into a single PNG."""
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
        row = rows - 1 - index // columns  # Blender pixel rows start at the bottom.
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
    only, do_render, do_export, do_preview = parse_args()
    names = []
    for name, folder, builder in catalog():
        names.append(name)
        if only is None or any(part in name for part in only):
            produce(name, folder, builder, do_render, do_export)
    # Partial runs only refresh their own frames; the full set is composed at the end.
    if do_render and not only:
        contact_sheet(names, os.path.join(RENDER_DIR, "models-contact-sheet.png"))
        if do_preview:
            board_preview()


main()
