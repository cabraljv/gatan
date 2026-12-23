"""Hex terrain tiles: a painted, sculpted slab, a border in the local building tradition, and one scene per variant.

Layout contract (checked by art/blender/test_model_geometry.py):
- the disc of radius CENTER_CLEAR belongs to the number token and stays flat and empty;
- the lane outside the borders and a CORNER_CLEAR radius around each corner belong to roads and buildings;
- props closer to the token are shorter (`cap_height`), so any 60 degree tile rotation keeps numbers readable.
"""
import math

from mathutils import Vector

import borders
import landmarks as lm
import nature as nat
from camitan_art import MeshBuilder, color, fbm, mix, scatter, shade, smoothstep

CENTER_CLEAR = 0.34
CORNER_CLEAR = 0.32
PROP_MAX = 0.72
TOKEN_AVOID = (0.0, 0.0, CENTER_CLEAR)

VARIANTS = 3
SOIL = [color("soil"), color("dirt"), color("dirt_dark")]


# -- layout -------------------------------------------------------------------------
def polar(degrees, radius):
    a = math.radians(degrees)
    return Vector((math.cos(a) * radius, math.sin(a) * radius, 0.0))


def apothem(x, y):
    """Distance from the center toward the nearest side; 0.864 on the rim."""
    return max(x * math.cos(math.radians(60 * k)) + y * math.sin(math.radians(60 * k)) for k in range(6))


def cap_height(p, h):
    """Tallest prop at p that cannot hide the token from the default 52 degree camera."""
    return min(h, max(0.12, (p.length - 0.27) * 1.45))


def fit_crown(p, h, spread=0.27):
    """Shrinks a tree whose crown would hang over the number token, a road lane or a building plaza."""
    room = min(0.79 - apothem(p.x, p.y), p.length - 0.3)
    for k in range(6):
        room = min(room, (p - polar(30 + 60 * k, 1.0)).length - 0.235)
    return max(0.12, min(cap_height(p, h), room / spread))


def open_ground(x, y):
    """1 where the ground may be sculpted, 0 under the token, borders, lanes and corner plazas."""
    r = math.hypot(x, y)
    corner = min((Vector((x, y)) - Vector((math.cos(math.radians(30 + 60 * k)), math.sin(math.radians(30 + 60 * k))))).length
                 for k in range(6))
    return smoothstep(0.32, 0.44, r) * (1.0 - smoothstep(0.66, 0.765, apothem(x, y))) * smoothstep(0.3, 0.42, corner)


def lane_paint(x, y, base, dust, strength=0.42):
    """Worn earth along the road lanes and around the token."""
    lane = smoothstep(0.795, 0.835, apothem(x, y))
    ring = 1.0 - smoothstep(0.3, 0.37, math.hypot(x, y))
    return mix(base, dust, strength * max(lane, ring * 0.7))


def slab(b, paint, relief, soil, lip, dust, rings=12, strength=0.42):
    def painted(x, y, rng):
        return shade(lane_paint(x, y, paint(x, y), dust, strength), 1.0 + rng.uniform(-0.03, 0.03))

    b.hex_slab(painted, lambda x, y: relief(x, y) * open_ground(x, y), soil, lip, rings=rings)


def fill(b, count, spacing, avoid, r_min=CENTER_CLEAR + 0.02, r_max=0.74, corner=CORNER_CLEAR):
    return [p for p in scatter(b.rng, count, r_min, r_max, spacing, avoid=[TOKEN_AVOID] + list(avoid), corner_clearance=corner,
                               attempts=1800) if apothem(p.x, p.y) < 0.742]


def keep_out(points, radius):
    return [(p.x, p.y, radius) for p in points]


# -- tiles ---------------------------------------------------------------------------
def build_forest(b, variant):
    seed = 3.0 + variant

    def paint(x, y):
        n = fbm(x, y, 3.2, seed)
        base = mix(color("forest_floor"), color("leaf_dark"), smoothstep(-0.1, 0.5, n))
        base = mix(base, color("moss"), 0.75 * smoothstep(0.15, 0.55, fbm(x, y, 4.0, seed + 5)))
        return mix(base, color("soil"), 0.5 * smoothstep(0.25, 0.6, fbm(x, y, 5.0, seed + 9)))

    slab(b, paint, lambda x, y: 0.018 + 0.028 * fbm(x, y, 3.0, seed), SOIL, color("grass_dark"), color("path"))
    home = 60.0 * variant + 60.0
    spot = polar(home, 0.57)
    facing = lm.facing_center(spot)
    clearing = [(spot.x, spot.y, 0.225)]
    if variant == 0:
        lm.log_cabin(b, spot, facing)
        yard = polar(home - 26, 0.5)
        nat.log_pile(b, polar(home + 25, 0.57), facing + 1.2, base=4)
        nat.stump(b, yard, 0.034, axe=True)
        clearing += [(yard.x, yard.y, 0.1)] + keep_out([polar(home + 25, 0.57)], 0.12)
    elif variant == 1:
        lm.ancient_oak(b, spot, facing)
        ring = [spot + polar(a, 0.14) for a in range(0, 360, 60)]
        for q in ring:
            nat.mushrooms(b, q, 1, 0.024)
        friend = polar(home + 30, 0.47)
        nat.deer(b, friend, math.radians(home + 150))
        clearing += [(friend.x, friend.y, 0.1)]
    else:
        lm.standing_stones(b, spot, facing)
        friend = polar(home - 32, 0.5)
        nat.deer(b, friend, math.radians(home + 40), antlers=False)
        clearing += [(friend.x, friend.y, 0.1)]

    trees = fill(b, 28, 0.105, clearing, r_min=0.43, r_max=0.72, corner=0.29)
    for i, p in enumerate(trees):
        h = fit_crown(p, b.rng.uniform(0.38, 0.56))
        kind = (i * 7 + variant) % 10
        if variant == 2 and kind < 4:
            nat.birch(b, p, h * 0.9)
        elif kind == 0:
            nat.broadleaf(b, p, h * 0.85)
        elif kind == 1:
            nat.birch(b, p, h * 0.85)
        else:
            nat.pine(b, p, h)
    under = fill(b, 16, 0.075, clearing + keep_out(trees, 0.06), corner=0.27)
    for i, p in enumerate(under):
        kind = i % 6
        if kind in (0, 3):
            nat.fern(b, p, 0.05)
        elif kind == 1:
            nat.bush(b, p, 0.032, berries=color("flower_red") if i > 6 else None)
        elif kind == 2:
            nat.mushrooms(b, p, 3, 0.026)
        elif kind == 4:
            nat.rock(b, p, 0.034, moss=True)
        else:
            nat.stump(b, p, 0.024)


def build_pasture(b, variant):
    seed = 11.0 + variant
    home = 60.0 * variant + 30.0 + 30.0
    spot = polar(home, 0.57)

    def paint(x, y):
        n = fbm(x, y, 2.6, seed)
        base = mix(color("pasture"), color("grass"), smoothstep(-0.2, 0.55, n))
        base = mix(base, color("sprout"), 0.6 * smoothstep(0.1, 0.5, fbm(x, y, 4.4, seed + 4)))
        return mix(base, color("wheat"), 0.3 * smoothstep(0.3, 0.6, fbm(x, y, 5.0, seed + 8)))

    slab(b, paint, lambda x, y: 0.026 + 0.042 * fbm(x, y, 2.4, seed), SOIL, color("grass"), color("path"))
    facing = lm.facing_center(spot)
    taken = [(spot.x, spot.y, 0.2)]
    if variant == 0:
        lm.shepherd_wagon(b, spot, facing)
        tree = polar(home + 60, 0.62)
        nat.broadleaf(b, tree, 0.36, fruit=color("flower_red"))
        taken += keep_out([tree], 0.14)
    elif variant == 1:
        nat.pond(b, spot, 0.11, angle=facing, bank=color("rock_light"))
        for a in (-0.13, 0.12):
            nat.reeds(b, spot + polar(home + 90, a), 7)
        nat.duck(b, spot + polar(home + 100, 0.04), 1.0)
        nat.duck(b, spot + polar(home + 250, 0.045), 2.2)
        tree = polar(home + 62, 0.6)
        nat.broadleaf(b, tree, 0.38, high=color("birch_leaf"))
        taken += keep_out([tree], 0.14)
    else:
        lm.stone_byre(b, spot, facing)
        bales = polar(home - 58, 0.6)
        lm.hay_bales(b, bales, facing + 0.5)
        tree = polar(home + 120, 0.62)
        nat.broadleaf(b, tree, 0.34)
        taken += keep_out([tree], 0.13) + keep_out([bales], 0.13)

    flock = fill(b, 7, 0.16, taken, r_min=0.42, r_max=0.7)
    for i, p in enumerate(flock):
        lamb = i in (2, 5)
        wool = shade(color("fur_dark"), 0.9) if i == 3 and variant == 1 else None
        nat.sheep(b, p, nat.turn(b), grazing=i % 2 == 1, scale=0.68 if lamb else 1.0, wool=wool)
    deco = fill(b, 30, 0.07, taken + keep_out(flock, 0.09))
    for i, p in enumerate(deco):
        kind = i % 5
        if kind in (0, 3):
            nat.flowers(b, p, 5)
        elif kind == 1:
            nat.grass(b, p, 0.05, color("sprout"), blades=7)
        elif kind == 2:
            nat.bush(b, p, 0.036)
        else:
            nat.rock(b, p, 0.026, color("rock_light"), moss=True)


def _plot(k, inner=0.405, outer=0.735):
    """Rows of (start, end) running along side k, clipped to the wedge and away from the corner plazas."""
    normal, tangent = polar(60 * k, 1.0), polar(60 * k + 90, 1.0)
    corners = [polar(60 * k + s * 30, 1.0) for s in (-1, 1)]

    def span(distance):
        half = distance * math.tan(math.radians(30)) - 0.028
        while half > 0.0 and any((normal * distance + tangent * s * half - c).length < 0.335 for s, c in zip((-1, 1), corners)):
            half -= 0.01
        return half
    return normal, tangent, span, inner, outer


def crop(b, k, kind):
    """One wedge-shaped plot: ripe wheat, stubble with stooks, or green sprouts."""
    normal, tangent, span, inner, outer = _plot(k)
    rows = {"ripe": 8, "stubble": 6, "sprout": 5}[kind]
    for r in range(rows):
        d = inner + (outer - inner) * (r + 0.5) / rows
        half = span(d)
        if half < 0.05:
            continue
        a, c = b.ground(normal * d - tangent * half), b.ground(normal * d + tangent * half)
        width = (outer - inner) / rows
        # ploughed ridge
        lift = Vector((0, 0, 0.011))
        soil = b.tone(color("soil") if kind != "stubble" else mix(color("soil"), color("stubble"), 0.6), 0.08)
        edge = normal * width * 0.44
        b.face([a - edge, a + lift, c + lift, c - edge][::-1], shade(soil, 0.92))
        b.face([a + edge, c + edge, c + lift, a + lift][::-1], soil)
        step = {"ripe": 0.021, "stubble": 0.034, "sprout": 0.05}[kind]
        count = max(2, int(2 * half / step))
        for i in range(count):
            q = normal * d + tangent * (((i + 0.5) / count * 2 - 1) * half + b.rng.uniform(-0.005, 0.005))
            with nat.on(b, q, nat.turn(b)), b.at((0, 0, 0.006)):
                if kind == "ripe":
                    h = b.rng.uniform(0.062, 0.092)
                    tone = b.tone(mix(color("wheat"), color("wheat_dark"), b.rng.uniform(0, 0.6)), 0.05)
                    with b.at((0, 0, 0), tilt=(b.rng.uniform(-0.16, 0.16), b.rng.uniform(-0.16, 0.16))):
                        b.lathe((0, 0, 0), [(0.004, 0.0), (0.0105, h * 0.62), (0.0, h)],
                                [shade(mix(color("sprout"), tone, 0.75), 0.86), shade(tone, 1.14)], segments=3)
                elif kind == "stubble":
                    b.cone((0, 0, 0), 0.006, b.rng.uniform(0.014, 0.022), b.tone(color("stubble"), 0.08), segments=3)
                else:
                    tone = b.tone(color("sprout"), 0.1)  # leafy cabbages
                    b.blob((0, 0, 0.006), 0.0105, tone, shade(tone, 1.2), jitter=0.1, subdivisions=1)
                    for j in range(5):
                        t = math.tau * j / 5
                        out, side = polar(math.degrees(t), 1.0), polar(math.degrees(t) + 90, 1.0)
                        b.leaf([out * 0.004, out * 0.017 - side * 0.01 + Vector((0, 0, 0.008)), out * 0.025 + Vector((0, 0, 0.013)),
                                out * 0.017 + side * 0.01 + Vector((0, 0, 0.008))], shade(tone, 0.82))
    if kind == "stubble":
        for d, t in ((0.5, -0.12), (0.5, 0.12), (0.64, 0.0), (0.66, -0.17), (0.66, 0.17)):
            stook(b, normal * d + tangent * t)


def stook(b, p):
    """Wheat sheaf tied at the waist, ears fanning out."""
    with nat.on(b, p, nat.turn(b)), b.at((0, 0, 0), scale=1.3):
        b.lathe((0, 0, 0), [(0.024, 0.0), (0.0125, 0.036), (0.013, 0.042), (0.026, 0.07), (0.014, 0.083)],
                [lambda k: b.tone(color("hay"), 0.12), color("trunk"), lambda k: b.tone(color("wheat"), 0.1),
                 lambda k: b.tone(color("wheat_dark"), 0.12)], segments=9, cap_end=color("wheat_dark"),
                wobble=lambda a, i: 1.0 + (0.12 * math.sin(a * 4) if i in (0, 3) else 0.0))


def build_fields(b, variant):
    seed = 23.0 + variant

    def paint(x, y):
        base = mix(color("field_soil"), color("path"), smoothstep(-0.2, 0.5, fbm(x, y, 3.0, seed)))
        return mix(base, color("grass"), 0.8 * smoothstep(0.0, 0.42, fbm(x, y, 4.0, seed + 3)))

    slab(b, paint, lambda x, y: 0.008 + 0.012 * fbm(x, y, 2.5, seed), SOIL, color("grass"), color("path"))
    slot = variant * 2
    spot = polar(60 * slot, 0.57)
    facing = lm.facing_center(spot)
    plan = (["ripe", "stubble", "ripe", "sprout", "ripe"], ["ripe", "ripe", "sprout", "ripe", "stubble"],
            ["ripe", "sprout", "ripe", "stubble", "ripe"])[variant]
    for i, kind in enumerate(plan):
        crop(b, (slot + 1 + i) % 6, kind)
    tangent = polar(60 * slot + 90, 1.0)
    if variant == 0:
        lm.windmill(b, spot, facing)
        stook(b, spot + tangent * 0.15 + polar(60 * slot, -0.06))
        stook(b, spot + tangent * 0.18)
        lm.hay_cart(b, spot - tangent * 0.17 - polar(60 * slot, 0.05), facing + 1.0)
    elif variant == 1:
        lm.red_barn(b, spot + tangent * 0.03, facing)
        lm.hay_cart(b, spot - tangent * 0.14 - polar(60 * slot, 0.03), facing + 1.4)
        stook(b, spot + tangent * 0.19)
    else:
        lm.pumpkins(b, spot + tangent * 0.06 + polar(60 * slot, 0.05), facing, 6)
        lm.scarecrow(b, spot - tangent * 0.09, facing)
        lm.hay_cart(b, spot + tangent * 0.06 - polar(60 * slot, 0.09), facing + 2.6)
        nat.broadleaf(b, spot - tangent * 0.1 + polar(60 * slot, 0.1), 0.26, fruit=color("gold"))
    for k in range(6):  # flower strips in the wedges between plots
        p = polar(60 * k + 30, 0.5)
        nat.flowers(b, p, 4, 0.022, ("flower_red", "flower_red", "flower_white"))
        nat.grass(b, polar(60 * k + 30, 0.6), 0.034)


def build_hills(b, variant):
    seed = 37.0 + variant

    def paint(x, y):
        n = fbm(x, y, 3.0, seed)
        base = mix(color("hill_ground"), color("clay_light"), 0.55 * smoothstep(-0.1, 0.5, n))
        return mix(base, color("grass"), 0.85 * smoothstep(0.02, 0.4, fbm(x, y, 3.2, seed + 6)))

    slab(b, paint, lambda x, y: 0.016 + 0.03 * fbm(x, y, 3.0, seed), [color("clay"), color("clay_dark"), color("dirt_dark")],
         color("grass"), color("clay_cream"))
    home = 60.0 * variant + 60.0
    spot = polar(home, 0.57)
    facing = lm.facing_center(spot)
    taken = [(spot.x, spot.y, 0.2)]
    hills = [polar(home + a, r) for a, r in ((120, 0.565), (180, 0.56), (240, 0.565))]
    for i, p in enumerate(hills):
        r = (0.185, 0.2, 0.175)[(i + variant) % 3]
        crown = lm.terraced_hill(b, p, r, (0.17, 0.22, 0.15)[(i + variant) % 3],
                                 math.atan2(-p.y, -p.x) + b.rng.uniform(-0.5, 0.5), steps=(4, 5, 3)[(i + variant) % 3])
        with b.at(crown):  # something always grows on top
            for j in range(3):
                b.blob((0.026 * (j - 1), 0.02 * (j % 2), 0.012), 0.02 + 0.008 * (j == 1), color("leaf_dark"), color("leaf_light"))
    taken += keep_out(hills, 0.21)
    side_a, side_b = polar(home + 60, 0.58), polar(home - 60, 0.58)
    if variant == 0:
        lm.beehive_kiln(b, spot, facing)
        lm.drying_shed(b, side_a, lm.facing_center(side_a))
        lm.brick_pallet(b, side_b, facing)
        taken += keep_out([side_a], 0.14) + keep_out([side_b], 0.08)
    elif variant == 1:
        lm.clay_pit(b, spot, facing)
        lm.wheelbarrow(b, side_a, 1.0)
        lm.brick_pallet(b, side_b, facing + 0.4, 3)
        taken += keep_out([side_a, side_b], 0.09)
    else:
        lm.bottle_kiln(b, spot + polar(home + 90, 0.085), 1.0)
        lm.bottle_kiln(b, spot + polar(home - 90, 0.085) + polar(home, 0.03), 0.82)
        lm.brick_pallet(b, side_a, facing + 0.9)
        lm.wheelbarrow(b, side_b, 4.0)
        taken += keep_out([side_a, side_b], 0.09)
    trees = fill(b, 4, 0.2, taken, r_min=0.55, corner=0.3)
    for p in trees:
        nat.cypress(b, p, fit_crown(p, b.rng.uniform(0.24, 0.32), 0.15))
    for i, p in enumerate(fill(b, 28, 0.07, taken + keep_out(trees, 0.06))):
        if i % 4 == 0:
            nat.bush(b, p, 0.034)
        elif i % 4 == 1:
            nat.grass(b, p, 0.036)
        elif i % 4 == 2:
            nat.rock_cluster(b, p, 0.026, b.rng.choice([color("clay"), color("clay_light")]))
        else:
            nat.flowers(b, p, 4, 0.03, ("flower_yellow", "flower_white"))


def build_mountains(b, variant):
    seed = 51.0 + variant

    def paint(x, y):
        base = mix(color("mountain_ground"), color("rock"), smoothstep(-0.1, 0.45, fbm(x, y, 3.4, seed)))
        base = mix(base, color("moss"), 0.75 * smoothstep(0.05, 0.45, fbm(x, y, 3.0, seed + 4)))
        return mix(base, color("rock_light"), 0.45 * smoothstep(0.3, 0.6, fbm(x, y, 5.0, seed + 8)))

    slab(b, paint, lambda x, y: 0.024 + 0.05 * fbm(x, y, 3.4, seed), [color("rock"), color("rock_dark"), color("slate")],
         color("moss"), color("rock_warm"))
    home = 60.0 * variant + 90.0 - 30.0
    # A massif sweeps over three sides: high summits with lower shoulders between them.
    summits = [(149, 0.57, 0.29, 0.16), (180, 0.585, 0.49, 0.195), (211, 0.58, 0.34, 0.16), (240, 0.59, 0.43, 0.18),
               (268, 0.58, 0.26, 0.14), (120, 0.59, 0.405, 0.175)]
    blocked = []
    for a, r, h, w in summits:
        p = polar(home + a, r)
        lean = polar(home + a, 0.05)
        lm.peak(b, p, cap_height(p, h) if h < 0.5 else h, w, snowline=0.56 if h > 0.4 else 0.72, lean=(lean.x, lean.y))
        if h > 0.4:  # a lower crag leans on each summit and breaks its cone
            tangent = polar(home + a + 90, 0.62 * w * b.rng.choice((-1, 1)))
            lm.peak(b, p + tangent - polar(home + a, 0.035), h * b.rng.uniform(0.5, 0.62), w * 0.66, snowline=0.8)
        blocked.append((p.x, p.y, w * 0.95))
    spot = polar(home, 0.55)
    facing = lm.facing_center(spot)
    blocked.append((spot.x, spot.y, 0.2))
    side = polar(home + 58, 0.6)
    if variant == 0:
        lm.mine(b, polar(home, 0.575), facing + 0.2)
        lm.ore_vein(b, side, 0.062, 0.6)
    elif variant == 1:
        lm.waterfall(b, polar(home, 0.585), facing)
        nat.pond(b, polar(home, 0.455), 0.07, bank=color("rock"), stretch=(1.3, 0.75), angle=facing, stones=9)
        lm.ore_vein(b, side, 0.062, 2.0)
    else:
        lm.watch_shrine(b, spot, facing)
        lm.ore_vein(b, side, 0.066, 1.1)
        goat = polar(home - 24, 0.53)
        nat.goat(b, goat, 1.2)
        nat.goat(b, polar(home + 24, 0.48), 3.6)
        blocked += keep_out([goat], 0.08)
    blocked += keep_out([side], 0.1)
    trees = fill(b, 7, 0.1, blocked, r_min=0.5, corner=0.28)
    for p in trees:
        nat.pine(b, p, fit_crown(p, b.rng.uniform(0.22, 0.32)), tint=color("pine"))
    for i, p in enumerate(fill(b, 14, 0.075, blocked + keep_out(trees, 0.06))):
        if i == 0:
            lm.ore_vein(b, p, 0.036, b.rng.uniform(0, 6))
        elif i % 3 == 0:
            nat.grass(b, p, 0.034, color("moss"))
        else:
            nat.rock_cluster(b, p, 0.028)


def build_desert(b, variant):
    seed = 71.0 + variant
    wind = math.radians(25 + 40 * variant)

    def crest(x, y):
        """Crescent dunes: a slow windward rise and a sharp slip face."""
        u = x * math.cos(wind) + y * math.sin(wind) + 0.12 * fbm(x, y, 2.0, seed)
        phase = (u * 3.1 + seed) % 1.0
        return phase / 0.72 if phase < 0.72 else (1.0 - phase) / 0.28

    def relief(x, y):
        return 0.1 * crest(x, y) * smoothstep(-0.45, 0.35, fbm(x, y, 1.8, seed + 2)) + 0.004

    def paint(x, y):
        t = crest(x, y) * open_ground(x, y)
        base = mix(color("sand"), color("sand_dark"), 0.5 * (1.0 - t) * open_ground(x, y))
        base = mix(base, color("sandstone_light"), 0.4 * smoothstep(0.1, 0.5, fbm(x, y, 3.5, seed + 5)))
        return shade(base, 1.0 + 0.05 * math.sin((x * math.cos(wind) + y * math.sin(wind)) * 95))

    slab(b, paint, relief, [color("sand_dark"), color("sandstone"), color("sandstone_dark")], color("sand"), color("sandstone_light"),
         rings=17, strength=0.5)
    home = 60.0 * variant + 60.0
    spot = polar(home, 0.57)
    facing = lm.facing_center(spot)
    taken = [(spot.x, spot.y, 0.2)]
    across = polar(home + 180, 0.58)
    side_a, side_b = polar(home + 90 + 30, 0.6), polar(home - 90 - 30, 0.6)
    if variant == 0:
        nat.pond(b, spot, 0.115, bank=color("sandstone_light"), angle=facing)
        for a, r, h in ((97, 0.155, 0.33), (262, 0.155, 0.3), (130, 0.14, 0.24)):
            nat.palm(b, spot + polar(home + a, r), cap_height(spot + polar(home + a, r), h))
        for a in (20, 60, 200, 320):
            nat.grass(b, spot + polar(home + a, 0.15), 0.045, color("sprout"))
        lm.nomad_tent(b, across, lm.facing_center(across) + math.pi / 2)
        lm.mesa(b, side_a, 0.085, 0.12, 4)
    elif variant == 1:
        lm.rock_arch(b, spot, facing)
        lm.mesa(b, side_a, 0.11, 0.24)
        lm.mesa(b, polar(home + 150, 0.6), 0.075, 0.13, 4)
        lm.skeleton(b, side_b, 0.6)
        taken += [(polar(home + 150, 0.6).x, polar(home + 150, 0.6).y, 0.12)]
    else:
        lm.ruins(b, spot, facing)
        lm.skeleton(b, across, 2.4)
        lm.mesa(b, side_b, 0.095, 0.19)
        nat.dead_tree(b, side_a, 0.24)
    taken += keep_out([across, side_a, side_b], 0.15)
    cacti = fill(b, 5, 0.17, taken, r_min=0.46)
    for i, p in enumerate(cacti):
        lm.saguaro(b, p, cap_height(p, b.rng.uniform(0.17, 0.26)), bloom=i % 2 == 0)
    for i, p in enumerate(fill(b, 13, 0.085, taken + keep_out(cacti, 0.08))):
        if i % 4 == 0:
            lm.prickly_pear(b, p, 0.036)
        elif i % 4 == 2:
            nat.grass(b, p, 0.034, color("thatch"))
        else:
            nat.rock(b, p, 0.028, color("sandstone"))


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
    borders.draw(builder, borders.STYLES[terrain])
    return builder.to_object(f"Tile_{terrain}_{variant}")


def _seed(terrain, variant):
    value = 0
    for ch in terrain:
        value = (value * 131 + ord(ch)) % 1000003
    return value * 7 + variant
