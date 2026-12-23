"""Player pieces and board props: settlement, city, road, bandit, number tokens, harbor.

Silhouettes follow the HUD action icons (`art/ui/source/action-icons-atlas.png`), so a piece on the board and
its button read as the same object. Accent faces (vertex alpha 0) are tinted at runtime: player color for
buildings and roads, the traded resource color for harbors.

Fronts (doors, the bandit's face) look along local +Y; the board yaws them toward the default camera.
"""
import math
import os

import bpy
from mathutils import Matrix, Vector

import architecture as arch
from camitan_art import MeshBuilder, color, mix, shade

ACCENT = (0.85, 0.85, 0.85)


def _plinth(b, radius, segments):
    """Dark foot, ivory rim and player inlay: contrast on every terrain. Returns the walkable height."""
    b.lathe((0.0, 0.0, 0.0), [(radius, 0.0), (radius, 0.02), (radius * 0.985, 0.022)],
            color("window"), segments=segments)
    b.lathe((0.0, 0.0, 0.0), [(radius * 0.985, 0.022), (radius * 0.985, 0.038), (radius * 0.965, 0.044),
                              (radius * 0.875, 0.044)], color("snow"), segments=segments)
    b.lathe((0.0, 0.0, 0.0), [(radius * 0.875, 0.044), (radius * 0.865, 0.052), (radius * 0.79, 0.052)],
            ACCENT, segments=segments, accent=True)
    return 0.052


def _tuft(b, x, y, z, size=0.022):
    for i in range(4):
        a = i * 1.7 + x * 40
        b.cone((x + math.cos(a) * size * 0.25, y + math.sin(a) * size * 0.25, z), size * 0.16,
               size * b.rng.uniform(0.7, 1.1), b.tone(color("leaf_light"), 0.12), segments=3,
               tilt=(math.sin(a) * -0.35, math.cos(a) * 0.35))


def _bush(b, x, y, z, size=0.024):
    for dx, dy, s in ((0.0, 0.0, 1.0), (0.7, 0.3, 0.72), (-0.5, 0.55, 0.65)):
        b.blob((x + dx * size, y + dy * size, z + size * 0.5 * s), size * s, color("leaf_dark"), color("leaf_light"),
               scale=(1.0, 1.0, 0.85))


def build_settlement():
    """Timber-framed cottage on a stone footing, with a jettied front wing."""
    b = MeshBuilder(seed=101)
    radius = 0.221
    top = _plinth(b, radius, 32)
    b.lathe((0.0, 0.0, 0.0), [(radius * 0.79, top), (radius * 0.77, top + 0.006), (radius * 0.4, top + 0.009)],
            [lambda k: b.tone(color("grass"), 0.08)] * 2, segments=20, cap_end=color("path"))
    ground = top + 0.008
    plaster, timber = color("plaster"), color("wood_dark")
    stone_h, wall_h = 0.05, 0.075
    width, depth = 0.215, 0.13

    with b.at((0.0, -0.028, ground)):
        arch.stone_block(b, width, depth, stone_h, color("stone"), rows=3, density=24)
        with b.at((0.0, 0.0, stone_h)):
            b.box((0.0, 0.0, 0.0), (width + 0.008, depth + 0.008, wall_h), plaster, bevel=0)
            for k in range(4):
                span, reach = ((width, depth) if k % 2 == 0 else (depth, width))
                with arch.wall(b, k * math.pi / 2, reach / 2 + 0.004):
                    arch.timber_frame(b, span + 0.008, wall_h, posts=3 if k % 2 == 0 else 2)
            for side in (-1, 1):
                with arch.wall(b, side * math.pi / 2, width / 2 + 0.004):
                    arch.window(b, 0.0, 0.022, 0.03, 0.036, shutters=color("door"))
                    arch.window(b, 0.0, wall_h + 0.018, 0.02, 0.026, arched=True, sill=False)
            with arch.wall(b, math.pi, depth / 2 + 0.004):
                for x in (-0.055, 0.055):
                    arch.window(b, x, 0.022, 0.028, 0.034)
            with b.at((0.0, 0.0, wall_h)):
                arch.gable_roof(b, width + 0.008, depth + 0.008, 0.105, ACCENT, rows=6, gable=shade(plaster, 0.96))
        arch.chimney(b, (-0.072, -0.03, stone_h + wall_h + 0.03), 0.105, 0.032)

    # Front wing: stone below, a jettied gable above, facing the camera.
    with b.at((-0.047, 0.058, ground)):
        arch.stone_block(b, 0.09, 0.07, stone_h + 0.004, color("stone"), rows=3, density=26)
        with b.at((0.0, 0.004, stone_h)):
            b.box((0.0, 0.0, 0.0), (0.1, 0.08, wall_h - 0.006), plaster, bevel=0)
            with arch.wall(b, 0.0, 0.04):
                arch.timber_frame(b, 0.1, wall_h - 0.006, braces=True)
                arch.window(b, 0.0, 0.02, 0.034, 0.038)
                arch.flower_box(b, 0.0, 0.004, 0.044)
                b.panel([(-0.007, wall_h + 0.012), (0.007, wall_h + 0.012), (0.0, wall_h + 0.028)], 0.004,
                        color("glass_warm"))
            with b.at((0.0, -0.012, wall_h - 0.006), math.pi / 2):
                arch.gable_roof(b, 0.105, 0.1, 0.074, ACCENT, overhang=0.017, rows=4, gable=shade(plaster, 0.98))

    # Entrance beside the wing: steps, arched door and a small tiled canopy on brackets.
    with b.at((0.056, 0.037, ground)):
        with arch.wall(b, 0.0, 0.004):
            with b.at((0.0, 0.0, 0.018)):
                arch.arched_door(b, 0.0, 0.044, 0.08, surround=color("stone_light"))
            arch.steps(b, 0.0, 0.05, count=2, rise=0.009, run=0.02)
            for s in (-1, 1):
                b.beam((s * 0.034, 0.002, 0.082), (s * 0.034, 0.034, 0.108), 0.007, 0.007, timber)
            b.shingles((0.042, 0.044, 0.104), (-0.042, 0.044, 0.104), (-0.042, 0.0, 0.127), (0.042, 0.0, 0.127),
                       2, 5, ACCENT)
            b.face([(0.042, 0.0, 0.126), (-0.042, 0.0, 0.126), (-0.042, 0.044, 0.103), (0.042, 0.044, 0.103)][::-1],
                   timber)
    for i in range(3):  # stepping stones to the gate
        b.cylinder((0.056 + 0.004 * (-1) ** i, 0.092 + i * 0.03, ground - 0.003), 0.015, 0.007,
                   b.tone(color("stone_light")), segments=6, rotation_z=i, scale_xy=(1.2, 0.8))

    # Lived-in clutter.
    arch.barrel(b, (0.118, 0.055, ground), 0.015, 0.034)
    for row in range(3):
        for i in range(4 - row):
            y = -0.075 + (i + row * 0.5) * 0.019
            arch.log(b, (0.122, y, ground + 0.009 + row * 0.016), (0.152, y, ground + 0.009 + row * 0.016), 0.009,
                     segments=6)
    _bush(b, -0.122, 0.05, ground, 0.022)
    _bush(b, -0.005, 0.122, ground, 0.016)
    arch.lantern(b, (0.098, 0.105, ground - 0.002), 0.07)
    for x, y in ((-0.07, 0.132), (0.02, 0.145), (-0.14, -0.05), (0.09, -0.125), (-0.06, -0.14)):
        _tuft(b, x, y, ground - 0.003)
    return b.to_object("Settlement")


def build_city():
    """Walled stone hall: a tall square tower, hipped wings and round gate turrets with gilded finials."""
    b = MeshBuilder(seed=202)
    radius = 0.3125
    top = _plinth(b, radius, 40)
    inner = radius * 0.79
    b.lathe((0.0, 0.0, 0.0), [(inner, top), (inner * 0.98, top + 0.005), (inner * 0.7, top + 0.006),
                              (inner * 0.35, top + 0.007)],
            [color("stone_dark"), lambda k: b.tone(color("stone"), 0.13), lambda k: b.tone(color("stone"), 0.1)],
            segments=26, cap_end=color("stone"))
    ground = top + 0.005
    stone, pale = color("stone_light"), shade(color("stone_light"), 1.05)

    # Great tower: stepped base, lit lancets, corbelled belfry.
    with b.at((0.0, -0.055, ground)):
        arch.stone_block(b, 0.118, 0.118, 0.05, shade(stone, 0.86), rows=2, density=24, coverage=0.9)
        arch.stone_block(b, 0.1, 0.1, 0.33, stone, rows=11, density=34, coverage=0.3)
        for k in range(4):
            with arch.wall(b, k * math.pi / 2, 0.05):
                arch.masonry(b, 0.1, 0.33, 11, 5, pale, corner=True)
                arch.window(b, 0.0, 0.215, 0.022, 0.05, arched=True)
        b.box((0.0, 0.0, 0.325), (0.116, 0.116, 0.012), color("stone_dark"), bevel=1)
        with b.at((0.0, 0.0, 0.337)):
            b.box((0.0, 0.0, 0.0), (0.108, 0.108, 0.058), stone, bevel=0)
            for k in range(4):
                with arch.wall(b, k * math.pi / 2, 0.054):
                    for x in (-0.025, 0.025):
                        arch.window(b, x, 0.01, 0.022, 0.038, arched=True, sill=False)
        with b.at((0.0, 0.0, 0.405)):
            arch.hip_roof(b, 0.108, 0.108, 0.135, ACCENT, rows=6, density=42, overhang=0.014)
        b.rod((0.0, 0.0, 0.565), (0.0, 0.0, 0.64), 0.0035, color("wood_dark"), segments=4)
        arch.pennant(b, (0.003, 0.0, 0.618), 0.075, 0.036, ACCENT)

    # Wings: stone to the right, half-timbered to the left, so the city keeps its settlement roots.
    with b.at((0.118, -0.045, ground)):
        arch.stone_block(b, 0.125, 0.135, 0.145, stone, rows=6, density=26, coverage=0.4)
        with b.at((0.0, 0.0, 0.157)):
            arch.hip_roof(b, 0.125, 0.135, 0.09, ACCENT, rows=5, ridge=0.02)
        for k, x in ((0, -0.03), (0, 0.03), (3, 0.0), (2, 0.0)):
            with arch.wall(b, k * math.pi / 2, 0.0675 if k % 2 == 0 else 0.0625):
                arch.window(b, x, 0.075, 0.024, 0.046, arched=True)
    with b.at((-0.118, -0.045, ground)):
        arch.stone_block(b, 0.12, 0.13, 0.06, shade(stone, 0.92), rows=3, density=24)
        with b.at((0.0, 0.0, 0.06)):
            b.box((0.0, 0.0, 0.0), (0.13, 0.14, 0.075), color("plaster"), bevel=0)
            for k in range(4):
                with arch.wall(b, k * math.pi / 2, 0.07 if k % 2 == 0 else 0.065):
                    arch.timber_frame(b, 0.13 if k % 2 == 0 else 0.14, 0.075)
                    if k != 3:
                        arch.window(b, 0.0, 0.022, 0.03, 0.036)
            with b.at((0.0, 0.0, 0.075), math.pi / 2):
                arch.gable_roof(b, 0.14, 0.13, 0.085, ACCENT, rows=5)
        arch.chimney(b, (-0.035, -0.035, 0.155), 0.075, 0.026)

    # Gatehouse with a flight of steps.
    with b.at((0.0, 0.045, ground)):
        arch.stone_block(b, 0.105, 0.1, 0.125, pale, rows=5, density=28, coverage=0.45)
        with b.at((0.0, 0.0, 0.125), math.pi / 2):
            arch.gable_roof(b, 0.1, 0.105, 0.078, ACCENT, rows=5, gable=stone, overhang=0.015)
        with arch.wall(b, 0.0, 0.05):
            with b.at((0.0, 0.0, 0.026)):
                arch.arched_door(b, 0.0, 0.05, 0.08, surround=color("stone_dark"))
            arch.steps(b, 0.0, 0.056, count=3, rise=0.0085, run=0.018)
        with arch.wall(b, 0.0, 0.05, 0.142):
            b.rod((0.0, 0.0, 0.012), (0.0, 0.006, 0.012), 0.014, color("gold"), segments=10)
            b.rod((0.0, 0.006, 0.012), (0.0, 0.008, 0.012), 0.0095, color("glass_warm"), segments=10)

    # Curtain wall and turrets sweep around the front, leaving the gate open.
    for s in (-1, 1):
        angles = [math.radians(90 - s * a) for a in (24, 38, 52, 66)]
        points = [(math.cos(a) * 0.212, math.sin(a) * 0.212) for a in angles]
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            mid, length = ((x0 + x1) / 2, (y0 + y1) / 2), math.hypot(x1 - x0, y1 - y0)
            with b.at((mid[0], mid[1], ground), math.atan2(y1 - y0, x1 - x0) + (0 if s < 0 else math.pi)):
                b.box((0.0, 0.0, 0.0), (length + 0.006, 0.02, 0.042), shade(stone, 0.9), bevel=0)
                with arch.wall(b, 0.0, 0.01):
                    arch.masonry(b, length, 0.042, 3, 3, stone, 0.8, proud=0.004)
                for i in (-1, 1):
                    b.box((i * length * 0.25, 0.0, 0.042), (length * 0.27, 0.022, 0.014), b.tone(pale), bevel=0)
        for angle, r, h in ((angles[0], 0.024, 0.075), (angles[-1], 0.03, 0.105)):
            with b.at((math.cos(angle) * 0.208, math.sin(angle) * 0.208, ground)):
                b.lathe((0.0, 0.0, 0.0), [(r * 1.12, 0.0), (r, h * 0.2), (r, h * 0.82), (r * 1.2, h * 0.9),
                                          (r * 1.2, h)],
                        [lambda k: b.tone(shade(stone, 0.88), 0.08), lambda k: b.tone(stone, 0.07),
                         color("stone_dark"), pale], segments=8, cap_end=pale)
                with b.at((0.0, 0.0, h)):
                    arch.cone_roof(b, r * 1.35, h * 0.62, ACCENT, sides=8, rows=4)
        _bush(b, s * 0.088, 0.112, ground, 0.018)
    for x, y in ((-0.2, 0.05), (0.215, 0.02), (-0.06, -0.21), (0.09, -0.2), (0.0, -0.225)):
        _bush(b, x, y, ground, 0.018)
    return b.to_object("City")


def build_road():
    """Cobbled causeway: a cambered bed of fitted player-colored setts between kerbs and log posts."""
    b = MeshBuilder(seed=303)
    length, half = 0.6, 0.036
    outline = []
    for i in range(13):  # ragged gravel shoulder
        outline.append((-length / 2 + length * i / 12, -0.05 - b.rng.uniform(0.0, 0.005)))
    outline += [(-x, -y) for x, y in outline]
    b.prism(outline, 0.0, 0.012, color("soil"), top=color("path"))
    b.box((0.0, 0.0, 0.0), (length - 0.01, half * 2, 0.022), color("stone_dark"), bevel=0)

    rows = 3
    row_w = 2 * half / rows
    for row in range(rows):
        y0 = -half + row * row_w
        x = -length / 2 + 0.008 + (0.02 if row % 2 else 0.0)
        if row % 2:
            _sett(b, -length / 2 + 0.008, x, y0, row_w)
        while x < length / 2 - 0.012:
            nxt = min(x + b.rng.uniform(0.034, 0.05), length / 2 - 0.008)
            if length / 2 - 0.008 - nxt < 0.016:
                nxt = length / 2 - 0.008
            _sett(b, x, nxt, y0, row_w)
            x = nxt
    for s in (-1, 1):
        x = -length / 2
        while x < length / 2 - 0.01:
            step = min(b.rng.uniform(0.055, 0.085), length / 2 - x)
            b.box((x + step / 2, s * 0.042, 0.004), (step - 0.004, 0.012, b.rng.uniform(0.028, 0.035)),
                  b.tone(color("stone_light"), 0.1), bevel=1)
            x += step
        for end in (-1, 1):
            p = (end * (length / 2 - 0.022), s * 0.052)
            b.cylinder((p[0], p[1], 0.0), 0.011, 0.058, color("trunk"), segments=7, top=color("wood"))
            b.lathe((p[0], p[1], 0.036), [(0.0112, 0.0), (0.0128, 0.003), (0.0128, 0.008), (0.0112, 0.011)],
                    ACCENT, segments=7, accent=True)
        for x in (-0.19, -0.05, 0.12):
            _tuft(b, x + s * 0.03, s * 0.051, 0.008, 0.016)
    return b.to_object("Road")


def _sett(b, x0, x1, y0, width):
    """One domed cobble; its crown follows the camber of the road."""
    if x1 - x0 < 0.008:
        return
    gap = 0.0016
    crown = 0.036 - 60.0 * (y0 + width / 2) ** 2 * 0.06 + b.rng.uniform(-0.002, 0.002)
    tone = b.tone((0.88, 0.88, 0.88), 0.12)
    low = [(x0 + gap, y0 + gap), (x1 - gap, y0 + gap), (x1 - gap, y0 + width - gap), (x0 + gap, y0 + width - gap)]
    inset = 0.0045
    high = [(x0 + gap + inset, y0 + gap + inset), (x1 - gap - inset, y0 + gap + inset),
            (x1 - gap - inset, y0 + width - gap - inset), (x0 + gap + inset, y0 + width - gap - inset)]
    b.loft([[(x, y, 0.02) for x, y in low], [(x, y, crown) for x, y in high]], shade(tone, 0.82), accent=True,
           cap_end=tone)


def build_bandit():
    """Hooded cat burglar: folded cloak, crimson bandana, striped tail and a sack of stolen goods."""
    b = MeshBuilder(seed=404)
    cloak, lining = color("cloak"), color("cloak_light")
    b.lathe((0.0, 0.0, 0.0), [(0.158, 0.0), (0.158, 0.016), (0.148, 0.026)], color("stone_dark"), segments=20)
    b.lathe((0.0, 0.0, 0.0), [(0.148, 0.026), (0.1, 0.031)], lambda k: b.tone(color("rock_dark"), 0.12), segments=20,
            cap_end=color("rock_dark"))
    for x, y, s in ((-0.12, 0.05, 0.022), (0.115, -0.07, 0.026), (-0.09, -0.1, 0.018)):
        b.boulder((x, y, 0.032), s, color("rock"), points=9)
    base = 0.03

    # Boots step out from under the cloak.
    for s, y in ((-1, 0.098), (1, 0.078)):
        b.blob((s * 0.042, y, base + 0.018), 0.027, color("door"), color("trunk"), scale=(0.85, 1.35, 0.75), jitter=0.04)

    # Cloak: deep folds at the hem that close toward the shoulders, open at the front over a leather tunic.
    def folds(angle, level):
        strength = (0.13, 0.1, 0.06, 0.03, 0.0, 0.0)[level]
        swing = 1.0 + (0.1 if level < 2 else 0.04) * math.cos(angle - math.radians(250))
        return (1.0 + strength * math.sin(angle * 7 + 0.6)) * swing

    profile = [(0.118, base + 0.006), (0.106, base + 0.08), (0.092, base + 0.17), (0.084, base + 0.25),
               (0.07, base + 0.31), (0.03, base + 0.345)]
    b.lathe((0.0, 0.0, 0.0), profile,
            [lambda k: shade(cloak, 0.82 + 0.3 * (k % 4 > 1)), lambda k: shade(cloak, 0.88 + 0.26 * (k % 4 > 1)),
             lambda k: shade(cloak, 0.95 + 0.18 * (k % 4 > 1)), lambda k: shade(cloak, 1.1), lining],
            segments=28, wobble=folds, cap_start=shade(cloak, 0.5))
    tunic = [(-0.03, 0.03), (0.03, 0.03), (0.024, 0.16), (0.03, 0.27), (-0.03, 0.27), (-0.024, 0.16)]
    with b.at((0.0, 0.085, base), 0.0, tilt=(0.16, 0.0)):
        b.panel(tunic, 0.028, color("trunk"), side=shade(color("trunk"), 0.7))
        b.box((0.0, 0.028, 0.125), (0.062, 0.008, 0.018), color("door"), bevel=0)
        b.box((0.0, 0.033, 0.122), (0.02, 0.006, 0.024), color("gold"), bevel=0)
        for z in (0.17, 0.2, 0.23):
            b.sphere((0.0, 0.03, z), 0.0045, color("brass"), subdivisions=0)

    # Shoulder mantle and crimson bandana with a knotted tail.
    b.lathe((0.0, 0.0, base), [(0.1, 0.235), (0.088, 0.285), (0.05, 0.33)],
            [lambda k: shade(lining, 0.85 + 0.2 * (k % 2)), lining], segments=16,
            wobble=lambda a, i: 1.0 + (0.07 * math.sin(a * 8) if i == 0 else 0.0))
    b.lathe((0.0, 0.012, base), [(0.066, 0.3), (0.074, 0.325), (0.06, 0.352)],
            [lambda k: b.tone(color("scarf_dark"), 0.08), lambda k: b.tone(color("scarf"), 0.1)], segments=14)
    b.panel([(-0.04, 0.325), (0.0, 0.262), (0.04, 0.325)], 0.012, color("scarf"), y=0.082)

    # Hooded head: fur-lined opening, muzzle mask, slit eyes, and ears through the hood.
    with b.at((0.0, 0.012, base + 0.4), tilt=(-0.1, 0.0)):
        b.blob((0.0, -0.012, 0.0), 0.088, shade(cloak, 0.85), shade(lining, 1.12), scale=(1.02, 0.98, 1.0),
               subdivisions=2, jitter=0.025)
        b.blob((0.0, -0.075, -0.03), 0.04, cloak, lining, scale=(0.9, 1.1, 0.9), jitter=0.05)
        rim = []
        for r, y in ((0.079, 0.028), (0.08, 0.058), (0.064, 0.066)):
            rim.append([(math.cos(a) * r, y, math.sin(a) * r * 0.96 - 0.004)
                        for a in (-math.tau * k / 16 for k in range(16))])
        b.loft(rim, [lining, shade(lining, 1.2)], cap_end=color("fur_dark"))
        b.blob((0.0, 0.052, -0.006), 0.056, color("fur_dark"), color("fur"), scale=(1.02, 0.55, 0.88), subdivisions=2,
               jitter=0.02)
        for s in (-1, 1):
            b.sphere((s * 0.026, 0.078, 0.008), 0.0185, color("eye"), subdivisions=1, scale=(1.0, 0.45, 0.85))
            b.sphere((s * 0.026, 0.0855, 0.008), 0.0095, (0.05, 0.04, 0.06), subdivisions=1, scale=(0.36, 0.3, 1.1))
            b.beam((s * 0.007, 0.084, 0.022), (s * 0.046, 0.078, 0.034), 0.008, 0.007, color("cloak"))
            _ear(b, s)
        # Bandana over the muzzle.
        b.loft([[(-0.05, 0.058, -0.012), (-0.052, 0.05, -0.05)], [(-0.026, 0.083, -0.007), (-0.026, 0.078, -0.054)],
                [(0.0, 0.094, -0.004), (0.0, 0.086, -0.062)], [(0.026, 0.083, -0.007), (0.026, 0.078, -0.054)],
                [(0.05, 0.058, -0.012), (0.052, 0.05, -0.05)]][::-1],
               [color("scarf_dark"), color("scarf"), color("scarf"), color("scarf_dark")], closed=False)

    # Right arm shoulders the loot; the left paw holds a dagger.
    b.tube([(-0.072, 0.0, base + 0.28), (-0.118, 0.035, base + 0.235), (-0.112, 0.092, base + 0.205)], 0.028, lining,
           segments=7, radius_end=0.021)
    b.blob((-0.11, 0.102, base + 0.203), 0.021, color("fur"), color("fur"), jitter=0.05)
    with b.at((-0.11, 0.108, base + 0.205), tilt=(-0.45, 0.0)):
        b.box((0.0, 0.0, 0.014), (0.036, 0.011, 0.007), color("gold"), bevel=0)
        b.loft([[(-0.0085, 0.0, 0.02), (0.0, -0.004, 0.02), (0.0085, 0.0, 0.02), (0.0, 0.004, 0.02)],
                [(-0.0065, 0.0, 0.072), (0.0, -0.003, 0.072), (0.0065, 0.0, 0.072), (0.0, 0.003, 0.072)],
                [(-0.0004, 0.0, 0.098), (0.0, -0.0004, 0.098), (0.0004, 0.0, 0.098), (0.0, 0.0004, 0.098)]],
               [lambda k: color("snow") if k % 2 else color("rock_light")] * 2)
    b.tube([(0.07, 0.0, base + 0.285), (0.112, 0.03, base + 0.25), (0.088, 0.068, base + 0.288)], 0.028, lining,
           segments=7, radius_end=0.02)
    b.blob((0.084, 0.072, base + 0.295), 0.02, color("fur"), color("fur"), jitter=0.05)
    b.tube([(0.084, 0.076, base + 0.3), (0.098, 0.02, base + 0.325), (0.105, -0.05, base + 0.3)], 0.011,
           color("rope"), segments=6, radius_end=0.018)
    b.blob((0.108, -0.095, base + 0.225), 0.078, shade(color("rope"), 0.7), color("rope"), scale=(1.0, 0.92, 1.12),
           subdivisions=2, jitter=0.045)
    b.box((0.17, -0.1, base + 0.215), (0.014, 0.036, 0.036), color("wood_dark"), rotation_z=0.1, bevel=0)
    for i, (dx, dy) in enumerate(((0.0, 0.0), (0.02, 0.012), (0.006, 0.026), (0.03, -0.01))):
        b.cylinder((0.092 + dx, 0.07 + dy, base + 0.002 + 0.004 * (i % 2)), 0.0115, 0.005, color("gold"), segments=8,
                   top=shade(color("gold"), 1.1))

    # Striped tail curls out from under the hem.
    tail = [(-0.06, -0.085, base + 0.03), (-0.115, -0.105, base + 0.03), (-0.155, -0.075, base + 0.05),
            (-0.158, -0.045, base + 0.1), (-0.178, -0.05, base + 0.145)]
    for i in range(4):
        a, c = Vector(tail[i]), Vector(tail[i + 1])
        mid = a.lerp(c, 0.55)
        b.rod(a, mid, 0.0175, color("fur"), segments=7)
        b.rod(mid, c + (c - a) * 0.05, 0.018, color("fur_dark"), segments=7)
    b.blob(tail[-1], 0.0195, color("fur_dark"), color("fur_dark"), jitter=0.05, scale=(1.0, 1.0, 1.5))
    return b.to_object("Bandit", scale=1.12)


def _ear(b, side):
    """Pricked cat ear pushed through the hood, pink inside."""
    root = [(side * 0.022, 0.018, 0.064), (side * 0.078, 0.008, 0.036), (side * 0.05, -0.03, 0.056)]
    tip = (side * 0.074, 0.004, 0.142)
    order = root if side > 0 else [root[1], root[0], root[2]]
    front = [order[1], order[0], tip]
    b.face(front, color("fur"))
    b.face([order[0], order[2], tip], color("fur_dark"))
    b.face([order[2], order[1], tip], color("fur_dark"))
    center = sum((Vector(p) for p in front), Vector()) / 3
    normal = (Vector(front[1]) - Vector(front[0])).cross(Vector(front[2]) - Vector(front[0])).normalized()
    b.face([center + (Vector(p) - center) * 0.62 + normal * 0.0015 for p in front], color("ear_pink"))


def _digit_mesh(text):
    curve = bpy.data.curves.new(f"Digits_{text}", type="FONT")
    curve.body = text
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve.extrude = 0.012
    curve.size = 1.0
    curve.resolution_u = 3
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
    """The HUD's display face, shared with the board and free of machine-specific system fonts."""
    here = os.path.dirname(os.path.abspath(__file__))
    return os.path.join(here, "..", "..", "ui", "fonts", "BreeSerif-Regular.ttf")


def build_number_token(number):
    """Turned wooden coaster with a parchment face; hot numbers carry a crimson band."""
    b = MeshBuilder(seed=500 + number)
    hot = number in (6, 8)
    ink = color("ink_red") if hot else color("ink")
    segments = 40

    def grain(k):
        return shade(color("wood"), 0.86 + 0.16 * math.sin(k * 1.9 + number) * math.cos(k * 0.7))

    b.lathe((0.0, 0.0, 0.0), [(0.278, 0.0), (0.29, 0.008), (0.29, 0.032), (0.281, 0.044), (0.262, 0.046),
                              (0.257, 0.041)],
            [color("wood_dark"), lambda k: shade(grain(k), 0.8), grain, lambda k: shade(grain(k), 1.18),
             color("wood_dark")], segments=segments)
    rings = [(0.257, 0.041), (0.246, 0.0455), (0.236, 0.0465)]
    b.lathe((0.0, 0.0, 0.0), rings, [shade(color("parchment"), 0.86), color("parchment")], segments=segments,
            cap_end=color("parchment"))
    band = [(0.238, 0.0465), (0.236, 0.0485), (0.226 if hot else 0.231, 0.0485), (0.224 if hot else 0.229, 0.0465)]
    b.lathe((0.0, 0.0, 0.0), band, ink if hot else mix(color("ink"), color("parchment"), 0.35), segments=segments)
    for k in range(4):  # brass tacks on the rim
        angle = math.radians(45 + 90 * k)
        b.lathe((math.cos(angle) * 0.272, math.sin(angle) * 0.272, 0.043),
                [(0.0095, 0.0), (0.0075, 0.005), (0.0, 0.0065)], color("brass"), segments=8)
    mesh = _digit_mesh(str(number))
    size = 0.41 if number < 10 else 0.37
    b.merge_mesh(mesh, Matrix.Translation((0.0, 0.036, 0.047)) @ Matrix.Diagonal((size, size, 0.75, 1.0)), ink)
    bpy.data.meshes.remove(mesh)
    pips = 6 - abs(7 - number)
    for i in range(pips):
        x = (i - (pips - 1) / 2) * 0.039
        b.lathe((x, -0.156, 0.046), [(0.0145, 0.0), (0.0125, 0.0045), (0.0, 0.006)], ink, segments=10)
    return b.to_object(f"NumberToken_{number}")


def build_harbor():
    """Trading pier along +X with a square-rigged cog alongside; the pivot sits on the coastline at water level."""
    b = MeshBuilder(seed=606)
    deck_z = 0.082
    timber = color("wood_dark")

    # Pier: driven piles, cross beams, uneven planks and rope-tied bollards.
    for x in (0.045, 0.2, 0.355, 0.47):
        for s in (-1, 1):
            y = s * 0.074
            tall = x in (0.045, 0.355)
            b.rod((x, y, -0.14), (x, y, deck_z + (0.045 if tall else 0.012)), 0.0135,
                  lambda k: b.tone(timber, 0.1), segments=7, cap=color("wood"))
            b.lathe((x, y, -0.02), [(0.0155, 0.0), (0.017, 0.012), (0.0145, 0.022)], color("moss"), segments=7)
            if tall:
                b.lathe((x, y, deck_z + 0.026), [(0.014, 0.0), (0.0165, 0.003), (0.0165, 0.01), (0.014, 0.013)],
                        color("rope"), segments=7)
        b.box((x, 0.0, deck_z - 0.022), (0.018, 0.18, 0.014), timber, bevel=0)
    for s in (-1, 1):
        b.box((0.24, s * 0.05, deck_z - 0.009), (0.5, 0.014, 0.009), shade(timber, 0.85), bevel=0)
    x = -0.012
    while x < 0.485:
        w = b.rng.uniform(0.026, 0.036)
        b.box((x + w / 2, b.rng.uniform(-0.004, 0.004), deck_z), (w - 0.003, 0.168 + b.rng.uniform(-0.008, 0.01), 0.011),
              b.tone(color("wood"), 0.14), rotation_z=b.rng.uniform(-0.02, 0.02), bevel=1)
        x += w
    for a, c in (((0.045, -0.074), (0.355, -0.074)),):
        points = []
        for i in range(8):
            t = i / 7
            points.append((a[0] + (c[0] - a[0]) * t, a[1], deck_z + 0.034 - math.sin(math.pi * t) * 0.022))
        b.tube(points, 0.0035, color("rope"), segments=4)

    # Cargo, a lantern and a boom crane.
    top = deck_z + 0.011
    arch.crate(b, (0.1, -0.042, top), 0.044, 0.1)
    arch.crate(b, (0.106, -0.04, top + 0.044), 0.032, 0.5, col=color("hay"))
    arch.crate(b, (0.152, -0.05, top), 0.034, -0.15)
    arch.barrel(b, (0.2, -0.05, top), 0.0185, 0.043)
    arch.barrel(b, (0.236, -0.043, top), 0.0165, 0.038)
    arch.sack(b, (0.158, -0.012, top), 0.017)
    arch.sack(b, (0.13, 0.0, top), 0.015, color("bone"))
    arch.lantern(b, (0.02, 0.055, top), 0.1)
    with b.at((0.32, -0.045, top)):
        b.box((0.0, 0.0, 0.0), (0.036, 0.036, 0.01), timber, bevel=1)
        b.beam((0.0, 0.0, 0.0), (0.0, 0.0, 0.17), 0.015, 0.015, color("wood"), up=(0.0, 1.0, 0.0))
        b.beam((0.0, -0.03, 0.142), (0.0, 0.125, 0.198), 0.011, 0.013, color("wood"))
        b.beam((0.0, 0.004, 0.088), (0.0, 0.062, 0.172), 0.008, 0.008, timber)
        b.rod((0.0, 0.116, 0.192), (0.0, 0.116, 0.105), 0.0026, color("rope"), segments=4)
        b.cylinder((0.0, 0.116, 0.186), 0.009, 0.012, color("iron"), segments=8)
        arch.sack(b, (0.0, 0.116, 0.068), 0.02)

    # Trade banner hanging from a gallows post at the pier head: the resource at a glance.
    with b.at((0.462, -0.05, top)):
        b.rod((0.0, 0.0, 0.0), (0.0, 0.0, 0.27), 0.0065, timber, segments=6)
        b.beam((-0.008, 0.0, 0.252), (0.1, 0.0, 0.252), 0.007, 0.007, timber)
        cloth = [(0.012, 0.246), (0.012, 0.142), (0.05, 0.118), (0.088, 0.142), (0.088, 0.246)]
        for y, flip in ((-0.002, False), (0.002, True)):
            points = [(cx, y, cz) for cx, cz in cloth]
            b.face(list(reversed(points)) if flip else points, (0.95,) * 3, accent=True)
            hem = [(cx, y * 1.4, cz) for cx, cz in ((0.012, 0.232), (0.012, 0.222), (0.088, 0.222), (0.088, 0.232))]
            b.face(list(reversed(hem)) if flip else hem, color("bone"))
        arch.spire(b, (0.0, 0.0, 0.268), 0.9)

    with b.at((0.225, 0.172, 0.0), 0.05):
        _cog(b)
    b.tube([(0.355, 0.074, deck_z + 0.032), (0.34, 0.11, deck_z), (0.33, 0.14, deck_z - 0.004)], 0.003, color("rope"),
           segments=4)
    return b.to_object("Harbor")


def _cog(b):
    """Small clinker cargo ship, bow toward +X, with a bellied sail in the traded resource color."""
    stations = [(-0.15, 0.04, 0.082, 0.02), (-0.11, 0.055, 0.066, -0.02), (-0.04, 0.066, 0.052, -0.045),
                (0.04, 0.064, 0.052, -0.045), (0.11, 0.042, 0.066, -0.025), (0.158, 0.006, 0.096, 0.03)]
    strakes = 4
    wood = [color("wood_dark"), shade(color("wood"), 0.84), color("wood"), shade(color("wood"), 1.12)]
    for s in (-1, 1):
        for strake in range(strakes):
            t0, t1 = strake / strakes, (strake + 1) / strakes
            for (xa, wa, za, ka), (xb, wb, zb, kb) in zip(stations, stations[1:]):
                def at(x, w, gunwale, keel, t, proud=0.0):
                    return (x, s * (w * math.sin(t * math.pi / 2) ** 0.7 + proud), keel + (gunwale - keel) * t)
                quad = [at(xa, wa, za, ka, t0, 0.003), at(xb, wb, zb, kb, t0, 0.003), at(xb, wb, zb, kb, t1),
                        at(xa, wa, za, ka, t1)]
                b.face(quad if s < 0 else list(reversed(quad)), b.tone(wood[strake], 0.05))
        rail = [(x, s * w, z + 0.003) for x, w, z, _ in stations]
        b.tube(rail, 0.0055, color("wood_dark"), segments=5)
    stern = [(-0.15, 0.0, 0.02), (-0.15, 0.028, 0.045), (-0.15, 0.04, 0.082), (-0.15, -0.04, 0.082),
             (-0.15, -0.028, 0.045)]
    b.face(stern[::-1] if _normal_x(stern) > 0 else stern, color("wood_dark"))
    # Inside of the bulwarks and the deck.
    for (xa, wa, za, _), (xb, wb, zb, _) in zip(stations, stations[1:]):
        b.face([(xa, -wa * 0.92, 0.04), (xb, -wb * 0.92, 0.04), (xb, wb * 0.92, 0.04), (xa, wa * 0.92, 0.04)],
               b.tone(color("hay"), 0.06))
        for s in (-1, 1):
            quad = [(xa, s * wa, za), (xb, s * wb, zb), (xb, s * wb * 0.92, 0.04), (xa, s * wa * 0.92, 0.04)]
            b.face(quad if s < 0 else list(reversed(quad)), shade(color("wood"), 0.8))
    b.box((-0.122, 0.0, 0.04), (0.05, 0.082, 0.03), color("wood"), top=color("hay"), bevel=0)
    arch.crate(b, (0.055, 0.012, 0.04), 0.03, 0.2)
    arch.barrel(b, (0.088, -0.012, 0.04), 0.012, 0.028)

    mast = -0.005
    b.rod((mast, 0.0, 0.03), (mast, 0.0, 0.3), 0.0065, color("wood_dark"), segments=6)
    b.rod((mast + 0.01, -0.078, 0.262), (mast + 0.01, 0.078, 0.262), 0.0048, color("wood_dark"), segments=5)
    columns, rows = 5, 4
    grid = [[(mast + 0.012 + 0.034 * math.sin(math.pi * (j + 0.35) / (rows + 0.7)) * math.sin(math.pi * (i + 0.4) / (columns + 0.8)),
              -0.072 + 0.144 * i / columns, 0.258 - 0.148 * j / rows) for i in range(columns + 1)] for j in range(rows + 1)]
    for j in range(rows):
        for i in range(columns):
            quad = [grid[j][i], grid[j + 1][i], grid[j + 1][i + 1], grid[j][i + 1]]
            striped = i % 2 == 0
            tone = (0.95, 0.95, 0.95) if striped else color("bone")
            b.face(quad, tone, accent=striped)
            b.face([(x - 0.0016, y, z) for x, y, z in reversed(quad)], shade(tone, 0.92), accent=striped)
    for s in (-1, 1):
        b.rod((mast, 0.0, 0.285), (-0.09, s * 0.056, 0.074), 0.0022, color("rope"), segments=3)
        b.rod((mast + 0.012, s * 0.072, 0.11), (0.07, s * 0.056, 0.06), 0.0022, color("rope"), segments=3)
    b.rod((mast, 0.0, 0.285), (0.155, 0.0, 0.1), 0.0022, color("rope"), segments=3)
    with b.at((mast, 0.0, 0.0), math.pi):
        arch.pennant(b, (0.003, 0.0, 0.288), 0.05, 0.022)


def _normal_x(points):
    a, c, d = (Vector(p) for p in points[:3])
    return (c - a).cross(d - a).x


NUMBERS = (2, 3, 4, 5, 6, 8, 9, 10, 11, 12)

BUILDERS = {
    "Settlement": build_settlement,
    "City": build_city,
    "Road": build_road,
    "Bandit": build_bandit,
    "Harbor": build_harbor,
}
