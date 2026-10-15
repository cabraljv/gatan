"""Hex terrain tiles: a slab plus terrain props (trees, sheep, crops, clay works, peaks, dunes).

Props stay inside the annulus [CENTER_CLEAR, PROP_MAX] and away from the corners so the
number token, settlements, and roads remain readable.
"""
import math

from mathutils import Vector

from camitan_art import MeshBuilder, color, mix, scatter, shade, TILE_TOP

CENTER_CLEAR = 0.36
PROP_MAX = 0.72
TOKEN_AVOID = (0.0, 0.0, CENTER_CLEAR)

VARIANTS = 3


# -- shared props -------------------------------------------------------------
def pine(b, p, h):
    b.cylinder((p.x, p.y, TILE_TOP), 0.025, h * 0.25, color("trunk"), segments=5)
    tiers = 3 if h > 0.3 else 2
    for t in range(tiers):
        base = TILE_TOP + h * (0.18 + 0.24 * t)
        radius = h * (0.34 - 0.07 * t)
        tone = mix(color("pine"), color("pine_light"), b.rng.uniform(0.0, 1.0))
        b.cone((p.x, p.y, base), radius, h * 0.42, tone, segments=7, rotation_z=b.rng.uniform(0, 1))


def round_tree(b, p, h):
    b.cylinder((p.x, p.y, TILE_TOP), 0.028, h * 0.45, color("trunk"), segments=5, radius_top=0.02)
    tone = mix(color("leaf"), color("leaf_light"), b.rng.uniform(0.0, 1.0))
    b.sphere((p.x, p.y, TILE_TOP + h * 0.62), h * 0.3, tone, subdivisions=1, jitter=0.012,
             scale=(1.0, 1.0, 0.9))
    b.sphere((p.x + h * 0.12, p.y - h * 0.06, TILE_TOP + h * 0.5), h * 0.2, shade(tone, 0.92), subdivisions=1,
             jitter=0.01)


def bush(b, p, s=0.06, tone=None):
    tone = tone or mix(color("leaf"), color("leaf_light"), b.rng.uniform(0.2, 0.9))
    b.sphere((p.x, p.y, TILE_TOP + s * 0.5), s, tone, subdivisions=1, jitter=s * 0.15, scale=(1.0, 1.0, 0.75))


def rock(b, p, s, tone=None):
    tone = tone or mix(color("rock_dark"), color("rock"), b.rng.uniform(0.3, 1.0))
    b.sphere((p.x, p.y, TILE_TOP + s * 0.25), s, tone, subdivisions=0, jitter=s * 0.2,
             scale=(1.0, 0.85, 0.6), rotation_z=b.rng.uniform(0, math.tau))


def flowers(b, p, n=4):
    for _ in range(n):
        q = p + Vector((b.rng.uniform(-0.05, 0.05), b.rng.uniform(-0.05, 0.05), 0.0))
        tone = color(b.rng.choice(["flower_red", "flower_yellow", "flower_white"]))
        b.sphere((q.x, q.y, TILE_TOP + 0.018), 0.014, tone, subdivisions=0)


def stump(b, p):
    b.cylinder((p.x, p.y, TILE_TOP), 0.035, 0.035, color("trunk"), segments=6, top=color("wood"))


def log_pile(b, p, angle):
    for dx, dz in [(-0.025, 0.0), (0.025, 0.0), (0.0, 0.04)]:
        offset = Vector((math.cos(angle + math.pi / 2) * dx, math.sin(angle + math.pi / 2) * dx, 0.0))
        b.cylinder((p.x + offset.x, p.y + offset.y, TILE_TOP + 0.022 + dz), 0.022, 0.16, color("wood"),
                   segments=6, top=color("wood_dark"), rotation_z=angle, tilt=(math.pi / 2, 0.0))


def fence(b, a, c, posts=4):
    a = Vector(a)
    c = Vector(c)
    direction = c - a
    angle = math.atan2(direction.y, direction.x)
    for i in range(posts):
        p = a + direction * (i / (posts - 1))
        b.box((p.x, p.y, TILE_TOP), (0.018, 0.018, 0.075), color("wood_dark"), rotation_z=angle)
    mid = (a + c) * 0.5
    for z in (0.03, 0.058):
        b.box((mid.x, mid.y, TILE_TOP + z), (direction.length, 0.012, 0.012), color("wood"), rotation_z=angle)


def sheep(b, p, angle):
    fwd = Vector((math.cos(angle), math.sin(angle), 0.0))
    side = Vector((-fwd.y, fwd.x, 0.0))
    for fx, sx in ((0.035, 0.022), (0.035, -0.022), (-0.035, 0.022), (-0.035, -0.022)):
        leg = p + fwd * fx + side * sx
        b.box((leg.x, leg.y, TILE_TOP), (0.014, 0.014, 0.045), color("sheep_face"), rotation_z=angle)
    b.sphere((p.x, p.y, TILE_TOP + 0.075), 0.055, color("wool"), subdivisions=1, jitter=0.006,
             scale=(1.25, 0.95, 0.85), rotation_z=angle)
    head = p + fwd * 0.07
    b.sphere((head.x, head.y, TILE_TOP + 0.09), 0.026, color("sheep_face"), subdivisions=1,
             scale=(1.3, 0.9, 1.0), rotation_z=angle)
    b.sphere((head.x - fwd.x * 0.012, head.y - fwd.y * 0.012, TILE_TOP + 0.112), 0.02, color("wool"),
             subdivisions=0)


def wheat_patch(b, center, angle, rows, length, spacing=0.05):
    fwd = Vector((math.cos(angle), math.sin(angle), 0.0))
    side = Vector((-fwd.y, fwd.x, 0.0))
    for r in range(rows):
        offset = (r - (rows - 1) / 2) * spacing
        p = Vector(center) + side * offset
        tone = mix(color("wheat"), color("wheat_dark"), b.rng.uniform(0.0, 0.6))
        b.gable_roof((p.x, p.y, TILE_TOP + 0.004), length, 0.03, 0.06, tone, overhang=0.004,
                     rotation_z=angle, accent=False)
        tufts = int(length / 0.05)
        for t in range(tufts):
            q = p + fwd * ((t + 0.5) / tufts - 0.5) * length * 0.95
            b.cone((q.x, q.y, TILE_TOP + 0.03), 0.018, 0.05 + b.rng.uniform(0.0, 0.02),
                   shade(tone, 1.06), segments=4, rotation_z=b.rng.uniform(0, 1))


def haystack(b, p):
    b.cylinder((p.x, p.y, TILE_TOP), 0.06, 0.06, color("hay"), segments=8, radius_top=0.055)
    b.cone((p.x, p.y, TILE_TOP + 0.06), 0.06, 0.07, shade(color("hay"), 0.93), segments=8)


def windmill(b, p, angle):
    b.cylinder((p.x, p.y, TILE_TOP), 0.075, 0.24, color("plaster"), segments=8, radius_top=0.055)
    b.cone((p.x, p.y, TILE_TOP + 0.24), 0.075, 0.1, color("clay_dark"), segments=8)
    fwd = Vector((math.cos(angle), math.sin(angle), 0.0))
    hub = p + fwd * 0.07
    door = p + fwd * 0.062
    b.box((door.x, door.y, TILE_TOP), (0.012, 0.04, 0.065), color("door"), rotation_z=angle)
    for k in range(4):
        blade_angle = math.radians(20 + 90 * k)
        b.box((hub.x, hub.y, TILE_TOP + 0.21), (0.012, 0.035, 0.17), color("wood"), rotation_z=angle,
              tilt=(blade_angle, 0.0))
        b.box((hub.x, hub.y, TILE_TOP + 0.21), (0.008, 0.01, 0.17), color("wood_dark"), rotation_z=angle,
              tilt=(blade_angle, 0.0))


def barn(b, p, angle):
    b.box((p.x, p.y, TILE_TOP), (0.16, 0.11, 0.09), color("clay"), rotation_z=angle)
    b.gable_roof((p.x, p.y, TILE_TOP + 0.09), 0.16, 0.11, 0.06, color("wood_dark"), rotation_z=angle,
                 accent=False, gable_col=color("clay"))
    fwd = Vector((math.cos(angle + math.pi / 2), math.sin(angle + math.pi / 2), 0.0))
    door = p + fwd * 0.056
    b.box((door.x, door.y, TILE_TOP), (0.05, 0.01, 0.06), color("plaster"), rotation_z=angle)


def kiln(b, p):
    b.sphere((p.x, p.y, TILE_TOP), 0.085, color("clay_dark"), subdivisions=1, scale=(1.0, 1.0, 0.95))
    b.cylinder((p.x + 0.035, p.y + 0.02, TILE_TOP + 0.05), 0.02, 0.1, color("stone_dark"), segments=6)
    b.sphere((p.x - 0.07, p.y - 0.02, TILE_TOP + 0.03), 0.022, color("glass_warm"), subdivisions=0)


def brick_stack(b, p, angle, layers=3):
    for layer in range(layers):
        rot = angle + (math.pi / 2 if layer % 2 else 0.0)
        for i in (-1, 0, 1):
            off = Vector((math.cos(rot + math.pi / 2), math.sin(rot + math.pi / 2), 0.0)) * i * 0.024
            tone = shade(color("clay"), 1.0 + b.rng.uniform(-0.08, 0.08))
            b.box((p.x + off.x, p.y + off.y, TILE_TOP + layer * 0.022), (0.068, 0.022, 0.02), tone, rotation_z=rot)


def clay_mound(b, p, s):
    tone = mix(color("clay"), color("clay_dark"), b.rng.uniform(0.15, 0.55))
    rot = b.rng.uniform(0, math.tau)
    b.sphere((p.x, p.y, TILE_TOP - s * 0.3), s, tone, subdivisions=2, jitter=s * 0.05, scale=(1.25, 1.0, 1.0),
             rotation_z=rot)
    # grassy crown so the mounds read as hills, not splotches
    b.sphere((p.x, p.y, TILE_TOP + s * 0.42), s * 0.62, shade(color("grass"), 0.9), subdivisions=2,
             scale=(1.25, 1.0, 0.55), rotation_z=rot)


def peak(b, p, h, r, snow=True):
    tone = mix(color("rock_dark"), color("rock"), b.rng.uniform(0.3, 0.9))
    segments = 6
    rot = b.rng.uniform(0, math.tau)
    b.cone((p.x, p.y, TILE_TOP - 0.01), r, h, tone, segments=segments, rotation_z=rot)
    b.cone((p.x + r * 0.35, p.y - r * 0.2, TILE_TOP - 0.01), r * 0.7, h * 0.6, shade(tone, 0.88),
           segments=segments, rotation_z=rot + 0.4)
    if snow:
        cap_h = h * 0.32
        b.cone((p.x, p.y, TILE_TOP - 0.01 + h - cap_h - 0.004), r * cap_h / h * 1.08, cap_h + 0.006,
               color("snow"), segments=segments, rotation_z=rot)


def mine_entrance(b, p, angle):
    fwd = Vector((math.cos(angle), math.sin(angle), 0.0))
    side = Vector((-fwd.y, fwd.x, 0.0))
    b.sphere((p.x, p.y, TILE_TOP - 0.02), 0.13, color("rock_dark"), subdivisions=1, jitter=0.01,
             scale=(1.0, 1.0, 0.8))
    front = p + fwd * 0.1
    b.box((front.x, front.y, TILE_TOP), (0.02, 0.07, 0.075), (0.08, 0.07, 0.07), rotation_z=angle)
    for s in (-1, 1):
        post = front + fwd * 0.012 + side * s * 0.04
        b.box((post.x, post.y, TILE_TOP), (0.016, 0.016, 0.09), color("wood"), rotation_z=angle)
    beam = front + fwd * 0.012
    b.box((beam.x, beam.y, TILE_TOP + 0.085), (0.02, 0.105, 0.018), color("wood_dark"), rotation_z=angle)
    # rails and a cart full of ore
    for s in (-1, 1):
        rail = front + fwd * 0.1 + side * s * 0.02
        b.box((rail.x, rail.y, TILE_TOP), (0.16, 0.006, 0.006), color("rock_dark"), rotation_z=angle)
    cart = front + fwd * 0.13
    b.box((cart.x, cart.y, TILE_TOP + 0.012), (0.06, 0.05, 0.035), color("wood_dark"), rotation_z=angle)
    for i in range(3):
        o = cart + side * (i - 1) * 0.015
        b.sphere((o.x, o.y, TILE_TOP + 0.05), 0.018, color("ore"), subdivisions=0)


def ore_rocks(b, p):
    rock(b, p, 0.05)
    b.sphere((p.x + 0.02, p.y + 0.01, TILE_TOP + 0.035), 0.016, color("ore_glint"), subdivisions=0)
    b.sphere((p.x - 0.015, p.y - 0.02, TILE_TOP + 0.025), 0.013, color("ore"), subdivisions=0)


def cactus(b, p, h):
    tone = shade(color("cactus"), b.rng.uniform(0.9, 1.1))
    b.cylinder((p.x, p.y, TILE_TOP), 0.022, h, tone, segments=6, radius_top=0.018)
    b.sphere((p.x, p.y, TILE_TOP + h), 0.018, tone, subdivisions=0)
    rot = b.rng.uniform(0, math.tau)
    for s, frac in ((1, 0.45), (-1, 0.6)):
        arm = Vector((math.cos(rot), math.sin(rot), 0.0)) * s * 0.04
        b.box((p.x + arm.x * 0.5, p.y + arm.y * 0.5, TILE_TOP + h * frac), (0.04, 0.022, 0.018), tone,
              rotation_z=rot)
        b.cylinder((p.x + arm.x, p.y + arm.y, TILE_TOP + h * frac), 0.014, h * 0.3, tone, segments=5)


def dune(b, p, s):
    tone = shade(color("sand_dark"), b.rng.uniform(0.95, 1.05))
    b.sphere((p.x, p.y, TILE_TOP - s * 0.3), s, tone, subdivisions=2, scale=(1.6, 0.9, 0.42),
             rotation_z=b.rng.uniform(0, math.tau))


def bones(b, p, angle):
    b.box((p.x, p.y, TILE_TOP), (0.07, 0.012, 0.012), color("flower_white"), rotation_z=angle)
    b.sphere((p.x + math.cos(angle) * 0.045, p.y + math.sin(angle) * 0.045, TILE_TOP + 0.012), 0.018,
             color("flower_white"), subdivisions=0)


# -- tiles ----------------------------------------------------------------------
def build_forest(b, variant):
    b.hex_tile(color("forest_floor"), color("dirt"), rim_col=shade(color("forest_floor"), 0.85), bumps=0.01)
    points = scatter(b.rng, 22 + variant * 2, CENTER_CLEAR + 0.03, 0.76, 0.115, avoid=[TOKEN_AVOID],
                     corner_clearance=0.26, attempts=1500)
    for i, p in enumerate(points):
        h = b.rng.uniform(0.34, 0.56) * (0.8 if p.length < 0.5 else 1.0)
        if (i + variant) % 4 == 0:
            round_tree(b, p, h * 0.9)
        else:
            pine(b, p, h)
    extra = scatter(b.rng, 6, CENTER_CLEAR, 0.78, 0.08,
                    avoid=[TOKEN_AVOID] + [(q.x, q.y, 0.075) for q in points], corner_clearance=0.22)
    for i, p in enumerate(extra):
        if i == 0:
            log_pile(b, p, b.rng.uniform(0, math.pi))
        elif i == 1:
            stump(b, p)
        else:
            bush(b, p, 0.045)


def build_pasture(b, variant):
    b.hex_tile(color("pasture"), color("dirt"), rim_col=shade(color("pasture"), 0.85), top_variation=0.08)
    angle = math.radians(60 * variant + 15)
    a = Vector((math.cos(angle), math.sin(angle), 0.0)) * 0.68
    c = Vector((math.cos(angle + 0.9), math.sin(angle + 0.9), 0.0)) * 0.68
    fence(b, a, c, posts=5)
    fence_avoid = [((a.x + c.x) / 2, (a.y + c.y) / 2, 0.24)]
    points = scatter(b.rng, 7, CENTER_CLEAR + 0.04, 0.7, 0.15, avoid=[TOKEN_AVOID] + fence_avoid,
                     attempts=1500)
    for p in points:
        sheep(b, p, b.rng.uniform(0, math.tau))
    deco = scatter(b.rng, 10, CENTER_CLEAR, 0.76, 0.1,
                   avoid=[TOKEN_AVOID] + fence_avoid + [(q.x, q.y, 0.11) for q in points], attempts=1500)
    for i, p in enumerate(deco):
        if i < 2 and variant != 1:
            round_tree(b, p, 0.32)
        elif i % 3 == 0:
            bush(b, p, 0.055)
        elif i % 3 == 1:
            flowers(b, p, 6)
        else:
            rock(b, p, 0.035)


def build_fields(b, variant):
    b.hex_tile(color("field_soil"), color("dirt"), rim_col=shade(color("grass"), 0.9), top_variation=0.05)
    base_angle = math.radians(60 * variant + 30)
    landmark_slot = variant % 3
    for k in range(3):
        angle = base_angle + k * math.tau / 3
        center = Vector((math.cos(angle), math.sin(angle), 0.0)) * 0.56
        if k == landmark_slot and variant != 2:
            if variant == 0:
                windmill(b, center, angle + math.pi)
            else:
                barn(b, center, angle + math.pi / 2)
            haystack(b, center + Vector((math.cos(angle + 1.2), math.sin(angle + 1.2), 0.0)) * 0.17)
            continue
        wheat_patch(b, center, angle + math.pi / 2, rows=7, length=0.46, spacing=0.046)
    for k in range(3):
        angle = base_angle + math.pi / 3 + k * math.tau / 3
        center = Vector((math.cos(angle), math.sin(angle), 0.0)) * 0.6
        wheat_patch(b, center, angle, rows=5, length=0.26, spacing=0.046)


def build_hills(b, variant):
    b.hex_tile(color("hill_ground"), color("dirt"), rim_col=shade(color("grass"), 0.9), top_variation=0.06,
               bumps=0.015)
    base_angle = math.radians(60 * variant + 30)
    kiln_pos = Vector((math.cos(base_angle), math.sin(base_angle), 0.0)) * 0.55
    mounds = scatter(b.rng, 5, 0.46, 0.7, 0.22, avoid=[TOKEN_AVOID, (kiln_pos.x, kiln_pos.y, 0.25)],
                     attempts=1500)
    for p in mounds:
        clay_mound(b, p, b.rng.uniform(0.13, 0.17))
    avoid = [TOKEN_AVOID, (kiln_pos.x, kiln_pos.y, 0.18)] + [(m.x, m.y, 0.2) for m in mounds]
    if variant != 1:
        kiln(b, kiln_pos)
    else:
        b.ground_patch((kiln_pos.x, kiln_pos.y, TILE_TOP), 0.14, color("clay_dark"), segments=8)
        b.ground_patch((kiln_pos.x, kiln_pos.y, TILE_TOP + 0.002), 0.09, shade(color("clay_dark"), 0.75),
                       segments=8)
    for i, p in enumerate(scatter(b.rng, 6, CENTER_CLEAR, 0.76, 0.1, avoid=avoid, attempts=1500)):
        if i < 3:
            brick_stack(b, p, b.rng.uniform(0, math.pi), layers=2 + i % 2)
        else:
            bush(b, p, 0.045, tone=shade(color("grass"), 0.9))


def build_mountains(b, variant):
    b.hex_tile(color("mountain_ground"), color("rock_dark"), rim_col=shade(color("mountain_ground"), 0.85),
               bumps=0.02)
    base_angle = math.radians(60 * variant + 90)
    peaks = []
    for k, (h, r) in enumerate([(0.7, 0.27), (0.5, 0.22), (0.56, 0.23), (0.4, 0.19)]):
        angle = base_angle + (k - 1.5) * 1.05
        peaks.append((Vector((math.cos(angle), math.sin(angle), 0.0)) * 0.55, h, r))
    for p, h, r in peaks:
        peak(b, p, h, r, snow=h > 0.45)
    mine_angle = base_angle + math.pi
    mine = Vector((math.cos(mine_angle), math.sin(mine_angle), 0.0)) * 0.55
    mine_entrance(b, mine, mine_angle + math.pi * 0.85)
    avoid = [TOKEN_AVOID, (mine.x, mine.y, 0.24)] + [(p.x, p.y, r + 0.03) for p, _, r in peaks]
    for p in scatter(b.rng, 4, CENTER_CLEAR, 0.76, 0.1, avoid=avoid, attempts=1500):
        ore_rocks(b, p)


def build_desert(b, variant):
    b.hex_tile(color("sand"), color("sand_dark"), rim_col=shade(color("sand"), 0.9), top_variation=0.04)
    dunes = scatter(b.rng, 4, 0.45, 0.7, 0.26, avoid=[TOKEN_AVOID], attempts=1500)
    for p in dunes:
        dune(b, p, b.rng.uniform(0.15, 0.2))
    avoid = [TOKEN_AVOID] + [(d.x, d.y, 0.2) for d in dunes]
    for i, p in enumerate(scatter(b.rng, 8, CENTER_CLEAR, 0.76, 0.11, avoid=avoid, attempts=1500)):
        if i < 4:
            cactus(b, p, b.rng.uniform(0.15, 0.22))
        elif i == 4 and variant == 2:
            bones(b, p, b.rng.uniform(0, math.tau))
        else:
            rock(b, p, 0.04, tone=shade(color("sand_dark"), 0.85))


BUILDERS = {
    "Forest": build_forest,
    "Pasture": build_pasture,
    "Fields": build_fields,
    "Hills": build_hills,
    "Mountains": build_mountains,
    "Desert": build_desert,
}


def build_tile(terrain, variant):
    builder = MeshBuilder(seed=_seed(terrain, variant))
    BUILDERS[terrain](builder, variant)
    return builder.to_object(f"Tile_{terrain}_{variant}")


def _seed(terrain, variant):
    value = 0
    for ch in terrain:
        value = (value * 131 + ord(ch)) % 1000003
    return value * 7 + variant
