"""Player pieces and board props: settlement, city, road, bandit, number tokens, harbor.

Accent faces (vertex alpha 0) are tinted at runtime: player color for buildings and roads,
the traded resource color for harbors.
"""
import math

import bpy
from mathutils import Matrix, Vector

from camitan_art import MeshBuilder, color, shade


def _house(b, center, angle, width, depth, wall_h, roof_h, wall_col, chimney=True, door_side=1):
    cx, cy, cz = center
    b.box((cx, cy, cz), (width, depth, wall_h), wall_col, rotation_z=angle)
    # timber frame corners
    for sx in (-1, 1):
        for sy in (-1, 1):
            local = Vector((sx * (width / 2 - 0.006), sy * (depth / 2 - 0.006), 0.0))
            p = Matrix.Rotation(angle, 3, "Z") @ local
            b.box((cx + p.x, cy + p.y, cz), (0.016, 0.016, wall_h), color("wood_dark"), rotation_z=angle)
    b.gable_roof((cx, cy, cz + wall_h), width, depth, roof_h, (0.85, 0.85, 0.85), overhang=0.022,
                 rotation_z=angle, accent=True, gable_col=wall_col)
    fwd = Matrix.Rotation(angle, 3, "Z") @ Vector((0.0, door_side * (depth / 2 + 0.001), 0.0))
    side = Matrix.Rotation(angle, 3, "Z") @ Vector((1.0, 0.0, 0.0))
    b.box((cx + fwd.x, cy + fwd.y, cz), (0.034, 0.008, wall_h * 0.62), color("door"), rotation_z=angle)
    for s in (-1, 1):
        w = fwd + side * s * width * 0.3
        b.box((cx + w.x, cy + w.y, cz + wall_h * 0.42), (0.026, 0.008, 0.026), color("glass_warm"),
              rotation_z=angle)
    if chimney:
        c = Matrix.Rotation(angle, 3, "Z") @ Vector((width * 0.28, -depth * 0.18, 0.0))
        b.box((cx + c.x, cy + c.y, cz + wall_h), (0.026, 0.026, roof_h + 0.03), color("stone_dark"),
              rotation_z=angle, top=shade(color("stone_dark"), 0.6))


def build_settlement():
    b = MeshBuilder(seed=101)
    b.cylinder((0.0, 0.0, 0.0), 0.15, 0.03, color("stone"), segments=8, top=color("grass"),
               rotation_z=math.radians(22.5))
    _house(b, (0.0, 0.01, 0.03), 0.0, 0.2, 0.15, 0.12, 0.1, color("plaster"))
    b.box((0.115, -0.06, 0.03), (0.04, 0.03, 0.03), color("wood"), top=color("wood_dark"))
    b.sphere((-0.11, -0.07, 0.04), 0.025, color("leaf_light"), subdivisions=1)
    return b.to_object("Settlement")


def build_city():
    b = MeshBuilder(seed=202)
    b.cylinder((0.0, 0.0, 0.0), 0.24, 0.04, color("stone"), segments=8, top=color("stone_dark"),
               rotation_z=math.radians(22.5))
    # main hall
    _house(b, (0.02, 0.05, 0.04), 0.0, 0.24, 0.15, 0.17, 0.12, color("plaster"))
    # side house
    _house(b, (-0.12, -0.08, 0.04), math.pi / 2, 0.14, 0.11, 0.1, 0.08, shade(color("plaster"), 0.94),
           chimney=False, door_side=-1)
    # tower
    b.cylinder((0.12, -0.08, 0.04), 0.055, 0.28, color("stone"), segments=8, top=color("stone_dark"))
    b.cylinder((0.12, -0.08, 0.32), 0.066, 0.025, color("stone_dark"), segments=8)
    b.cone((0.12, -0.08, 0.345), 0.072, 0.13, (0.85, 0.85, 0.85), segments=8, accent=True)
    for z in (0.12, 0.22):
        b.box((0.12, -0.137, 0.04 + z), (0.018, 0.008, 0.03), color("glass_warm"))
    # flag
    b.cylinder((0.12, -0.08, 0.47), 0.004, 0.09, color("wood_dark"), segments=4)
    b.box((0.145, -0.08, 0.53), (0.05, 0.004, 0.03), (0.85, 0.85, 0.85), accent=True)
    # wall segment
    b.box((-0.02, -0.17, 0.04), (0.16, 0.03, 0.05), color("stone_dark"), top=color("stone"))
    return b.to_object("City")


def build_road():
    b = MeshBuilder(seed=303)
    length = 0.6
    b.box((0.0, 0.0, 0.0), (length, 0.11, 0.022), color("stone_dark"))
    b.box((0.0, 0.0, 0.022), (length - 0.02, 0.08, 0.012), (0.82, 0.82, 0.82), accent=True)
    stones = 9
    for i in range(stones):
        x = (i + 0.5) / stones * (length - 0.04) - (length - 0.04) / 2
        for y in (-0.018, 0.018):
            jitter = b.rng.uniform(-0.006, 0.006)
            b.box((x + jitter, y + (0.009 if i % 2 else -0.009) * 0.5, 0.034), (0.05, 0.03, 0.01),
                  (0.95, 0.95, 0.95), accent=True, rotation_z=b.rng.uniform(-0.1, 0.1))
    for s in (-1, 1):
        b.box((0.0, s * 0.052, 0.018), (length, 0.012, 0.022), color("stone"))
    return b.to_object("Road")


def build_bandit():
    b = MeshBuilder(seed=404)
    b.cylinder((0.0, 0.0, 0.0), 0.11, 0.025, color("stone_dark"), segments=8, top=color("rock_dark"))
    b.cylinder((0.0, 0.0, 0.025), 0.1, 0.27, color("cloak"), segments=8, radius_top=0.045)
    b.sphere((0.0, 0.0, 0.33), 0.075, color("cloak_light"), subdivisions=1, scale=(1.0, 1.0, 1.15))
    b.cone((0.0, 0.012, 0.37), 0.05, 0.11, color("cloak_light"), segments=6, tilt=(-0.45, 0.0))
    b.sphere((0.0, -0.05, 0.325), 0.05, (0.05, 0.05, 0.06), subdivisions=1, scale=(1.0, 0.5, 0.8))
    for s in (-1, 1):
        b.sphere((s * 0.02, -0.074, 0.33), 0.011, color("eye"), subdivisions=0)
    # arms and sack of loot
    for s in (-1, 1):
        b.cylinder((s * 0.085, 0.0, 0.14), 0.026, 0.12, color("cloak"), segments=6, radius_top=0.022,
                   tilt=(0.0, s * 0.35))
    b.sphere((0.1, 0.05, 0.08), 0.06, color("hay"), subdivisions=1, scale=(1.0, 1.0, 1.1), jitter=0.004)
    b.cylinder((0.1, 0.05, 0.135), 0.022, 0.03, color("wood_dark"), segments=6)
    return b.to_object("Bandit")


def _digit_mesh(text):
    curve = bpy.data.curves.new(f"Digits_{text}", type="FONT")
    curve.body = text
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve.extrude = 0.012
    curve.size = 1.0
    font_path = _bold_font()
    if font_path:
        curve.font = bpy.data.fonts.load(font_path, check_existing=True)
    obj = bpy.data.objects.new(f"Digits_{text}", curve)
    bpy.context.scene.collection.objects.link(obj)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    mesh = bpy.data.meshes.new_from_object(obj.evaluated_get(depsgraph))
    bpy.data.objects.remove(obj)
    return mesh


def _bold_font():
    for path in ("C:/Windows/Fonts/georgiab.ttf", "C:/Windows/Fonts/arialbd.ttf",
                 "/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf"):
        try:
            with open(path, "rb"):
                return path
        except OSError:
            continue
    return None


def build_number_token(number):
    b = MeshBuilder(seed=500 + number)
    b.cylinder((0.0, 0.0, 0.0), 0.25, 0.03, color("wood_dark"), segments=16)
    b.cylinder((0.0, 0.0, 0.03), 0.23, 0.012, color("parchment"), segments=16)
    hot = number in (6, 8)
    ink = color("ink_red") if hot else color("ink")
    mesh = _digit_mesh(str(number))
    size = 0.2 if number < 10 else 0.17
    b.merge_mesh(mesh, Matrix.Translation((0.0, 0.03, 0.042)) @ Matrix.Diagonal((size, size, 1.0, 1.0)), ink)
    bpy.data.meshes.remove(mesh)
    pips = 6 - abs(7 - number)
    for i in range(pips):
        x = (i - (pips - 1) / 2) * 0.03
        b.sphere((x, -0.12, 0.042), 0.011, ink, subdivisions=0, scale=(1.0, 1.0, 0.5))
    return b.to_object(f"NumberToken_{number}")


def build_harbor():
    """Pier pointing along +X (out to sea); its pivot sits on the coastline at water level."""
    b = MeshBuilder(seed=606)
    deck_z = 0.07
    for x in (0.05, 0.2, 0.35):
        for y in (-0.065, 0.065):
            b.cylinder((x, y, -0.12), 0.014, deck_z + 0.12, color("wood_dark"), segments=6)
    for i in range(9):
        x = 0.0 + i * 0.044
        b.box((x + 0.022, 0.0, deck_z), (0.04, 0.17, 0.016), shade(color("wood"), 1.0 + b.rng.uniform(-0.08, 0.06)))
    # boat moored alongside
    b.box((0.27, 0.15, -0.01), (0.2, 0.08, 0.05), color("wood_dark"), top=color("wood"))
    b.cylinder((0.37, 0.15, -0.01), 0.04, 0.05, color("wood_dark"), segments=6, scale_xy=(1.0, 1.0),
               top=color("wood"))
    b.cylinder((0.25, 0.15, 0.04), 0.006, 0.18, color("wood_dark"), segments=4)
    b.box((0.25, 0.155, 0.08), (0.004, 0.09, 0.11), color("flower_white"), tilt=(0.0, 0.0))
    # cargo
    b.box((0.08, -0.04, deck_z + 0.016), (0.05, 0.05, 0.05), color("wood"), top=color("wood_dark"))
    b.cylinder((0.14, -0.045, deck_z + 0.016), 0.022, 0.05, color("wood_dark"), segments=8, top=color("wood"))
    # trade flag (accent = resource color)
    b.cylinder((0.36, -0.06, deck_z + 0.016), 0.007, 0.26, color("wood_dark"), segments=4)
    b.box((0.395, -0.06, deck_z + 0.2), (0.07, 0.006, 0.05), (0.9, 0.9, 0.9), accent=True)
    b.sphere((0.36, -0.06, deck_z + 0.28), 0.012, color("wheat"), subdivisions=0)
    return b.to_object("Harbor")


NUMBERS = (2, 3, 4, 5, 6, 8, 9, 10, 11, 12)

BUILDERS = {
    "Settlement": build_settlement,
    "City": build_city,
    "Road": build_road,
    "Bandit": build_bandit,
    "Harbor": build_harbor,
}
