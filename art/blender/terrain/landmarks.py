"""One-of-a-kind scenes that give each terrain variant its story.

A landmark is drawn in a frame on the ground with its front along local +Y; `facing_center(p)` turns that front
toward the number token. Landmarks fit a slot about 0.4 wide and 0.34 deep centered 0.57 from the hex center.
"""
import math

from mathutils import Vector

import architecture as arch
from camitan_art import color, mix, shade
from nature import on

STAGE_SCALE = 1.3  # landmarks are exaggerated so they still read from the default camera distance


def stage(b, p, angle, sink=0.0, scale=STAGE_SCALE):
    q = b.ground(p)
    return b.at((q.x, q.y, q.z - sink), angle, scale=scale)


def facing_center(p):
    return math.atan2(p.y, p.x) + math.pi / 2


# -- forest -----------------------------------------------------------------------
def log_cabin(b, p, angle):
    """Woodcutter's cabin: notched log walls, mossy shingles, a stone chimney and a stacked porch."""
    w, d, courses, r = 0.17, 0.125, 5, 0.0105
    with stage(b, p, angle):
        b.box((0, 0, -0.012), (w + 0.03, d + 0.03, 0.022), color("stone_dark"), bevel=0)
        base = 0.01
        b.box((0, 0, base), (w - 0.012, d - 0.012, courses * r * 1.9), color("dirt_dark"), bevel=0)
        for row in range(courses):
            z = base + r + row * r * 1.86
            for s in (-1, 1):
                arch.log(b, (-w / 2 - 0.016, s * d / 2, z), (w / 2 + 0.016, s * d / 2, z), r, color("wood_dark"), 6)
                arch.log(b, (s * w / 2, -d / 2 - 0.016, z + r * 0.9), (s * w / 2, d / 2 + 0.016, z + r * 0.9), r,
                         color("wood_dark"), 6)
        top = base + courses * r * 1.86 + 0.006
        with b.at((0, 0, top)):
            arch.gable_roof(b, w, d + 0.012, 0.078, mix(color("sandstone_dark"), color("wood"), 0.5), rows=4, density=30,
                            accent=False, gable=color("wood_dark"), overhang=0.024)
        with arch.wall(b, 0.0, d / 2 + r, base):
            arch.arched_door(b, -0.03, 0.036, 0.066)
            arch.window(b, 0.038, 0.034, 0.026, 0.028, shutters=color("leaf_dark"))
        arch.chimney(b, (w * 0.3, -d * 0.24, top + 0.02), 0.075, 0.026)


def ancient_oak(b, p, angle, h=0.46):
    """Hollow giant with buttress roots, bracket fungus and a lantern left by travellers."""
    bark = color("trunk")
    with on(b, p, angle):
        b.lathe((0, 0, -0.012), [(0.088, 0.0), (0.056, 0.04), (0.045, 0.11), (0.05, 0.19), (0.03, 0.25)],
                [lambda k: b.tone(bark, 0.14)] * 4, segments=11, wobble=lambda a, i: 1.0 + (0.26, 0.15, 0.08, 0.06, 0.0)[i]
                * math.sin(5 * a + 0.4))
        with arch.wall(b, 0.0, 0.04):
            b.panel(arch.arch_outline(0.036, 0.075), 0.02, shade(bark, 0.7))
            b.panel(arch.arch_outline(0.026, 0.064), 0.022, (0.09, 0.06, 0.05))
        for a, reach, z in ((0.5, 0.13, 0.27), (2.5, 0.14, 0.25), (4.0, 0.11, 0.29), (5.3, 0.13, 0.24)):
            b.tube([(0, 0, 0.15), (math.cos(a) * reach * 0.5, math.sin(a) * reach * 0.5, 0.22),
                    (math.cos(a) * reach, math.sin(a) * reach, z)], 0.021, bark, segments=5, radius_end=0.01)
        low, high = color("leaf_dark"), mix(color("leaf"), color("leaf_light"), 0.6)
        for x, y, z, r in ((0, 0, 0.36, 0.105), (0.12, 0.05, 0.3, 0.085), (-0.11, 0.075, 0.29, 0.08),
                           (-0.07, -0.1, 0.31, 0.085), (0.075, -0.095, 0.29, 0.08), (0.02, 0.03, 0.42, 0.07)):
            b.blob((x, y, z), r, low, high, scale=(1.0, 1.0, 0.72), jitter=0.12)
        for z, a in ((0.09, 0.9), (0.115, 1.1), (0.13, 0.7)):
            b.cylinder((math.cos(a) * 0.05, math.sin(a) * 0.05, z), 0.014, 0.005, color("clay_cream"), segments=6)
        b.rod((0.1, 0.075, 0.245), (0.1, 0.075, 0.19), 0.0022, color("rope"), segments=3)
        b.box((0.1, 0.075, 0.168), (0.016, 0.016, 0.02), color("glass_warm"), bevel=0)
        b.cone((0.1, 0.075, 0.188), 0.014, 0.01, color("iron"), segments=4, rotation_z=math.pi / 4)


def standing_stones(b, p, angle):
    """Mossy ring of old stones, one lintel still in place, carved with glowing runes."""
    stone = color("rock_warm")
    with stage(b, p, angle):
        b.lathe((0, 0, -0.004), [(0.14, 0.0), (0.125, 0.007), (0.05, 0.009)], [color("moss"), color("path")], segments=12,
                cap_end=color("stone"), wobble=lambda a, i: 1.0 + 0.05 * math.sin(3 * a))
        for i in range(7):
            a = math.pi * 0.62 + math.tau * i / 8
            x, y = math.cos(a) * 0.115, math.sin(a) * 0.105
            h = (0.13, 0.105, 0.12, 0.05, 0.11, 0.135, 0.135)[i]
            with b.at((x, y, -0.008), a, tilt=(b.rng.uniform(-0.07, 0.07), b.rng.uniform(-0.07, 0.07))):
                b.loft([[(-0.017, -0.026, 0), (0.017, -0.026, 0), (0.017, 0.026, 0), (-0.017, 0.026, 0)],
                        [(-0.015, -0.023, h * 0.6), (0.014, -0.024, h * 0.6), (0.015, 0.022, h * 0.6), (-0.014, 0.023, h * 0.6)],
                        [(-0.01, -0.018, h), (0.011, -0.016, h * 0.96), (0.01, 0.017, h * 0.93), (-0.011, 0.016, h)]],
                       [lambda k: b.tone(stone, 0.1), lambda k: b.tone(color("rock"), 0.1)], cap_end=color("moss"))
                if h > 0.08:
                    for z in (0.35, 0.55):
                        b.box((-0.0155, 0.0, h * z), (0.004, 0.005, h * 0.11), color("water_light"), bevel=0)
        a0, a1 = math.pi * 0.62 + math.tau * 5 / 8, math.pi * 0.62 + math.tau * 6 / 8
        b.beam((math.cos(a0) * 0.13, math.sin(a0) * 0.12, 0.135), (math.cos(a1) * 0.13, math.sin(a1) * 0.12, 0.135), 0.036,
               0.026, stone)
        b.cylinder((0, 0, 0.004), 0.032, 0.02, color("rock"), segments=7, top=color("rock_light"))


# -- pasture ------------------------------------------------------------------------
def shepherd_wagon(b, p, angle):
    """Barrel-roofed shepherd's hut on iron-tyred wheels."""
    with stage(b, p, angle):
        w, d, z = 0.17, 0.095, 0.036
        for x in (-0.055, 0.055):
            for s in (-1, 1):
                y = s * (d / 2 + 0.004)
                b.rod((x, y - 0.005, 0.027), (x, y + 0.005, 0.027), 0.028, color("iron"), segments=12)
                b.rod((x, y - 0.0065, 0.027), (x, y + 0.0065, 0.027), 0.021, color("hay"), segments=12)
                b.rod((x, y - 0.008, 0.027), (x, y + 0.008, 0.027), 0.0065, color("wood_dark"), segments=6)
        b.box((0, 0, z), (w, d, 0.01), color("wood_dark"), bevel=0)
        for i in range(8):  # vertical boards
            x = (i - 3.5) * w / 8
            b.box((x, 0, z + 0.01), (w / 8 - 0.0015, d, 0.062), b.tone(color("water"), 0.09), bevel=0)
        ribs = 7
        arc = [(math.cos(math.pi * i / ribs) * (d / 2 + 0.012), z + 0.068 + math.sin(math.pi * i / ribs) * 0.036)
               for i in range(ribs + 1)]
        for i in range(5):
            x0, x1 = -w / 2 - 0.012 + i * (w + 0.024) / 5, -w / 2 - 0.012 + (i + 1) * (w + 0.024) / 5
            ring0 = [(x0, y, zz) for y, zz in arc]
            ring1 = [(x1, y, zz) for y, zz in arc]
            b.loft([ring0, ring1], b.tone(color("bone"), 0.07), cap_start=color("wood"), cap_end=color("wood"))
        with arch.wall(b, 0.0, d / 2):
            arch.window(b, 0.045, z + 0.034, 0.024, 0.024, shutters=color("flower_red"))
            with b.at((-0.02, 0, z + 0.004)):
                arch.arched_door(b, 0.0, 0.034, 0.062)
            for i in range(3):
                b.box((-0.02, 0.012 + i * 0.013, z - 0.006 - i * 0.012), (0.036, 0.012, 0.005), color("wood"), bevel=0)
        b.rod((0.058, -0.02, z + 0.09), (0.058, -0.02, z + 0.135), 0.0065, color("iron"), segments=6)
        b.cone((0.058, -0.02, z + 0.135), 0.012, 0.009, color("iron"), segments=6)
        b.beam((-w / 2, 0, 0.034), (-w / 2 - 0.07, 0, 0.008), 0.008, 0.008, color("wood"))


def stone_byre(b, p, angle):
    """Thatched stone byre with a hay loft and a water trough."""
    with stage(b, p, angle):
        w, d, h = 0.19, 0.12, 0.072
        arch.stone_block(b, w, d, h, color("rock_warm"), rows=4, density=24, coverage=0.6)
        with b.at((0, 0, h)):
            thatch = color("thatch")
            arch.gable_roof(b, w, d, 0.092, thatch, rows=4, density=24, accent=False, gable=color("wood"),
                            overhang=0.028, timber=color("wood_dark"), ridge=False)
            b.rod((-w / 2 - 0.032, 0, 0.094), (w / 2 + 0.032, 0, 0.094), 0.013, shade(thatch, 0.78), segments=6)
        with arch.wall(b, 0.0, d / 2 + 0.003):
            b.box((-0.03, 0.001, 0), (0.062, 0.007, 0.058), color("bone"), bevel=0)
            b.box((-0.03, 0.004, 0.003), (0.052, 0.007, 0.05), color("scarf"), bevel=0)
            for s in (-1, 1):
                b.beam((-0.03 - s * 0.023, 0.012, 0.006), (-0.03 + s * 0.023, 0.012, 0.05), 0.004, 0.005, color("bone"))
            arch.window(b, 0.048, 0.03, 0.024, 0.024)
        b.box((0.075, 0.105, -0.004), (0.075, 0.03, 0.022), color("stone_dark"), top=color("water_light"), bevel=0)


def hay_bales(b, p, angle, count=3):
    with stage(b, p, angle):
        for i, (x, y, z) in enumerate(((-0.04, 0, 0), (0.04, 0.006, 0), (0.0, 0.002, 0.062))[:count]):
            b.rod((x, y - 0.03, z + 0.032), (x, y + 0.03, z + 0.032), 0.034, lambda k: b.tone(color("hay"), 0.09),
                  segments=11, cap=color("wheat_dark"))
            for s in (-1, 1):
                b.rod((x, y + s * 0.03, z + 0.032), (x, y + s * 0.0307, z + 0.032), 0.02, color("hay"), segments=9)
                b.rod((x, y + s * 0.012, z + 0.032), (x, y + s * 0.016, z + 0.032), 0.0348, color("trunk"), segments=11)


# -- fields ----------------------------------------------------------------------------
def windmill(b, p, angle):
    """Tower mill: stone skirt, plaster body, timber gallery and canvas sails on lattice arms."""
    with stage(b, p, angle, scale=1.15):
        arch_z = 0.05
        b.lathe((0, 0, -0.008), [(0.084, 0.0), (0.08, arch_z)], lambda k: b.tone(color("stone"), 0.12), segments=10)
        b.lathe((0, 0, 0), [(0.09, arch_z - 0.008), (0.09, arch_z), (0.07, arch_z)], color("wood_dark"), segments=10)
        b.lathe((0, 0, arch_z), [(0.07, 0.0), (0.058, 0.09), (0.05, 0.165)], [lambda k: b.tone(color("plaster"), 0.04)] * 2,
                segments=10)
        for i in range(10):
            a = math.tau * i / 10
            b.rod((math.cos(a) * 0.087, math.sin(a) * 0.087, arch_z), (math.cos(a) * 0.087, math.sin(a) * 0.087, arch_z + 0.026),
                  0.0032, color("wood"), segments=4)
        b.lathe((0, 0, arch_z + 0.024), [(0.085, 0), (0.09, 0.002), (0.085, 0.005)], color("wood"), segments=10)
        with b.at((0, 0, 0.212)):
            b.lathe((0, 0, -0.006), [(0.05, 0), (0.06, 0.003), (0.058, 0.012)], color("wood_dark"), segments=10)
            arch.cone_roof(b, 0.063, 0.085, color("clay"), sides=8, rows=4, accent=False)
        with arch.wall(b, 0.0, 0.0):
            with b.at((0, 0.077, 0)):
                arch.arched_door(b, 0.0, 0.034, 0.046, surround=color("stone_light"))
            with b.at((0, 0.058, 0)):
                arch.window(b, 0.0, 0.125, 0.018, 0.026, arched=True)
        hub_y, hub_z = 0.078, 0.224
        b.rod((0, 0.03, hub_z), (0, hub_y + 0.012, hub_z), 0.011, color("wood_dark"), segments=7, cap=color("gold"))
        for k in range(4):
            a = math.radians(24 + 90 * k)
            along, across = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
            root = Vector((0, hub_y, hub_z))
            b.beam(root, root + along * 0.155, 0.006, 0.007, color("wood_dark"), up=(0, 1, 0))
            b.beam(root + along * 0.03 + across * 0.034, root + along * 0.15 + across * 0.034, 0.004, 0.004,
                   color("wood"), up=(0, 1, 0))
            for i in range(5):
                q = root + along * (0.034 + 0.028 * i)
                b.beam(q, q + across * 0.034, 0.0035, 0.004, color("wood"), up=(0, 1, 0))
            lift = Vector((0, 0.0045, 0))
            b.leaf([root + along * 0.034 + across * 0.004 + lift, root + along * 0.034 + across * 0.03 + lift,
                    root + along * 0.146 + across * 0.03 + lift, root + along * 0.146 + across * 0.004 + lift],
                   color("bone"))


def red_barn(b, p, angle):
    """Gambrel barn with white trim, a hay door and a loaded cart."""
    red, white = color("scarf"), color("bone")
    w, d, h = 0.13, 0.17, 0.07
    with stage(b, p, angle):
        b.box((0, 0, -0.008), (w + 0.012, d + 0.012, 0.018), color("stone_dark"), bevel=0)
        b.box((0, 0, 0.008), (w, d, h - 0.008), red, bevel=0)
        for k in (1, 3):
            with arch.wall(b, k * math.pi / 2, w / 2):
                for i in range(9):
                    b.box(((i - 4) * d / 9, 0, 0.01), (d / 9 - 0.004, 0.003, h - 0.012), b.tone(red, 0.1), bevel=0)
                for x in (-0.045, 0.045):
                    arch.window(b, x, 0.028, 0.02, 0.022, frame=white)
        profile = [(w / 2, h), (w / 2 * 0.72, h + 0.05), (0.0, h + 0.078)]
        outline = [(-x, z) for x, z in profile[:2]] + [(0.0, h + 0.078)] + [(x, z) for x, z in reversed(profile[:2])]
        for s in (-1, 1):
            with arch.wall(b, 0.0 if s > 0 else math.pi, d / 2 - 0.004):
                b.panel(list(reversed(outline)), 0.004, red)
        slate = color("slate")
        y0 = d / 2 + 0.016
        for s in (-1, 1):
            low, mid = (s * (w / 2 + 0.012), h - 0.008), (s * w / 2 * 0.74, h + 0.052)
            for (xa, za), (xb, zb), rows in ((low, mid, 3), (mid, (0.0, h + 0.082), 2)):
                b.shingles((xa, -s * y0, za), (xa, s * y0, za), (xb, s * y0, zb), (xb, -s * y0, zb), rows, 8, slate,
                           accent=False)
            for e in (-1, 1):
                b.beam((low[0], e * y0, low[1]), (mid[0], e * y0, mid[1]), 0.006, 0.011, white)
                b.beam((mid[0], e * y0, mid[1]), (0, e * y0, h + 0.083), 0.006, 0.011, white)
        with arch.wall(b, 0.0, d / 2):
            b.box((0, 0.001, 0.008), (0.066, 0.005, 0.056), white, bevel=0)
            for s in (-1, 1):
                b.box((s * 0.0155, 0.004, 0.01), (0.028, 0.004, 0.05), shade(red, 0.85), bevel=0)
                b.beam((s * 0.004, 0.009, 0.014), (s * 0.027, 0.009, 0.056), 0.003, 0.004, white)
            b.box((0, 0.001, 0.082), (0.03, 0.005, 0.028), white, bevel=0)
            b.box((0, 0.003, 0.085), (0.022, 0.005, 0.021), color("hay"), bevel=0)


def hay_cart(b, p, angle):
    with stage(b, p, angle, scale=1.4):
        for s in (-1, 1):
            b.rod((0, s * 0.034 - 0.004, 0.026), (0, s * 0.034 + 0.004, 0.026), 0.027, color("wood_dark"), segments=12)
            b.rod((0, s * 0.034 - 0.0055, 0.026), (0, s * 0.034 + 0.0055, 0.026), 0.019, color("hay"), segments=12)
            b.beam((0.04, s * 0.02, 0.034), (0.115, s * 0.017, 0.012), 0.006, 0.006, color("wood"))
        b.box((0, 0, 0.032), (0.095, 0.056, 0.008), color("wood_dark"), bevel=0)
        for s in (-1, 1):
            b.box((0, s * 0.028, 0.04), (0.095, 0.004, 0.018), color("wood"), bevel=0)
        b.blob((0, 0, 0.056), 0.034, color("wheat_dark"), color("hay"), scale=(1.35, 0.85, 0.85), jitter=0.1)


def scarecrow(b, p, angle):
    with stage(b, p, angle, scale=1.4):
        b.rod((0, 0, -0.01), (0, 0, 0.13), 0.005, color("wood_dark"), segments=5)
        b.rod((-0.055, 0, 0.098), (0.055, 0, 0.102), 0.0045, color("wood_dark"), segments=5)
        b.lathe((0, 0, 0.05), [(0.03, 0.0), (0.02, 0.03), (0.017, 0.055)], [color("water"), shade(color("water"), 0.85)],
                segments=7, wobble=lambda a, i: 1 + (0.15 * math.sin(4 * a) if i == 0 else 0), cap_start=color("trunk"))
        for s in (-1, 1):
            b.rod((s * 0.014, 0, 0.1), (s * 0.045, 0, 0.1), 0.0095, color("water"), segments=6, cap=color("hay"))
            b.cone((s * 0.046, 0, 0.1), 0.007, 0.02, color("hay"), segments=5, tilt=(0, s * math.pi / 2))
        b.sphere((0, 0, 0.123), 0.018, color("rope"), subdivisions=1)
        b.cylinder((0, 0, 0.133), 0.031, 0.004, color("trunk"), segments=9)
        b.cone((0, 0, 0.137), 0.017, 0.024, color("trunk"), segments=8, tilt=(0.12, 0.1))


def pumpkins(b, p, angle, count=6):
    with stage(b, p, angle):
        for i in range(count):
            x, y = (i % 3 - 1) * 0.055 + b.rng.uniform(-0.01, 0.01), (i // 3 - 0.5) * 0.06 + b.rng.uniform(-0.01, 0.01)
            r = b.rng.uniform(0.017, 0.026)
            b.lathe((x, y, -0.003), [(r * 0.5, 0), (r, r * 0.5), (r * 0.92, r * 1.05), (r * 0.2, r * 1.3)],
                    [shade(color("clay_light"), 0.85), color("clay_light"), shade(color("clay_light"), 1.12)], segments=10,
                    wobble=lambda a, k: 1.0 + 0.08 * math.cos(5 * a), cap_end=color("leaf_dark"))
            b.rod((x, y, r * 1.2), (x + 0.004, y, r * 1.2 + 0.011), 0.003, color("leaf_dark"), segments=4)
            b.leaf([(x + r, y, 0.004), (x + r + 0.012, y - 0.012, 0.014), (x + r + 0.028, y, 0.008),
                    (x + r + 0.012, y + 0.012, 0.014)], color("leaf"))


# -- hills --------------------------------------------------------------------------------
def terraced_hill(b, p, radius, height, cut_angle, steps=4):
    """Grassy hill whose cut side is dug into clay terraces, exposing the colored strata."""
    strata = [color("clay_dark"), color("clay"), color("clay_light"), color("clay_cream"), color("clay")]
    phase = b.rng.uniform(0, math.tau)
    segments = 18

    def outline(a):
        return 1.0 + 0.1 * math.sin(2 * a + phase) + 0.05 * math.sin(5 * a + phase * 2)

    def dug(k):
        a = math.tau * (k + 0.5) / segments
        return math.cos(a - cut_angle) > 0.12

    with on(b, p, 0.0, sink=0.012):
        rings, cols = [], []
        back = Vector((-math.cos(cut_angle), -math.sin(cut_angle), 0.0)) * radius
        for i in range(steps):
            r = radius * (1.0 - 0.78 * (i / steps) ** 1.15)
            shift = back * 0.085 * i  # terraces retreat into the hill, so the dug face opens up
            level_phase = b.rng.uniform(-0.5, 0.5)
            z0, z1 = height * i / steps, height * (i + 0.86) / steps
            for z, lean in ((z0, 1.0), (z1, 0.94)):
                rings.append([shift + Vector((math.cos(a) * r * lean * outline(a + level_phase),
                                              math.sin(a) * r * lean * outline(a + level_phase), z))
                              for a in (math.tau * k / segments for k in range(segments))])
            turf = mix(color("grass_dark"), color("grass"), 0.35 + 0.5 * i / steps)
            cols.append(lambda k, c=strata[i % len(strata)], t=turf: b.tone(c if dug(k) else t, 0.08))
            cols.append(lambda k, c=strata[(i + 1) % len(strata)], t=turf: b.tone(shade(c, 1.1) if dug(k) else shade(t, 1.08), 0.06))
        b.loft(rings, cols[:-1], cap_end=color("grass"))
        return b.frame @ (back * 0.085 * (steps - 1) + Vector((0.0, 0.0, height * (steps - 0.14) / steps)))


def beehive_kiln(b, p, angle, lit=True):
    """Domed brick kiln: ringed courses, a glowing fire mouth and a banded stack."""
    with stage(b, p, angle):
        levels = 7
        profile = [(0.1 * math.cos(t * 1.36) ** 0.8, 0.112 * math.sin(t * 1.36)) for t in (i / levels for i in range(levels + 1))]
        b.cylinder((0, 0, -0.01), 0.112, 0.018, color("stone_dark"), segments=14, top=color("stone"))
        bricks = [lambda k, i=i: b.tone(mix(color("brick"), color("clay_dark"), 0.25 if (k + i) % 2 else 0.6), 0.07)
                  for i in range(levels)]
        b.lathe((0, 0, 0.006), profile, bricks, segments=16, cap_end=color("clay_dark"))
        b.lathe((0, 0, 0.106), [(0.027, 0.0), (0.022, 0.05), (0.028, 0.054), (0.028, 0.066), (0.018, 0.066)],
                [lambda k: b.tone(color("brick"), 0.1), color("clay_cream"), color("clay_cream"), color("clay_dark")],
                segments=9, cap_end=(0.08, 0.06, 0.06))
        with arch.wall(b, 0.0, 0.082, 0.004):
            b.panel(arch.arch_outline(0.068, 0.07), 0.026, color("clay_cream"), side=color("clay"))
            b.panel(arch.arch_outline(0.048, 0.056), 0.027, color("clay_dark"))
            b.panel(arch.arch_outline(0.036, 0.044), 0.028, color("glass_warm") if lit else (0.1, 0.07, 0.06))
            if lit:
                b.panel(arch.arch_outline(0.02, 0.026), 0.029, color("clay_light"))


def bottle_kiln(b, p, scale=1.0):
    with on(b, p, b.rng.uniform(0, math.tau)), b.at((0, 0, 0), scale=scale * 1.25):
        profile = [(0.07, -0.01), (0.072, 0.03), (0.066, 0.075), (0.042, 0.125), (0.024, 0.165), (0.02, 0.215), (0.026, 0.222),
                   (0.026, 0.234)]
        cols = [lambda k, i=i: b.tone(mix(color("brick"), color("clay_light"), 0.12 * i), 0.09) for i in range(5)]
        b.lathe((0, 0, 0), profile, cols + [color("clay_cream"), color("clay_cream")], segments=13, cap_end=(0.08, 0.06, 0.06))
        for z, r in ((0.036, 0.0735), (0.09, 0.0615)):
            b.lathe((0, 0, z), [(r - 0.001, 0), (r + 0.003, 0.002), (r + 0.002, 0.007), (r - 0.003, 0.009)], color("iron"),
                    segments=13)
        for k in range(3):
            with arch.wall(b, math.tau * k / 3, 0.062):
                b.panel(arch.arch_outline(0.034, 0.042), 0.012, color("clay_dark"))
                b.panel(arch.arch_outline(0.022, 0.03), 0.0128, color("glass_warm"))


def drying_shed(b, p, angle):
    """Open tiled shelter with racks of green bricks."""
    with stage(b, p, angle):
        for x in (-0.07, 0.0, 0.07):
            for y in (-0.032, 0.032):
                b.box((x, y, -0.008), (0.009, 0.009, 0.088), color("wood_dark"), bevel=0)
        for z in (0.016, 0.044):
            b.box((0, 0, z), (0.148, 0.05, 0.005), color("wood"), bevel=0)
            for i in range(7):
                for y in (-0.013, 0.013):
                    b.box(((i - 3) * 0.02, y, z + 0.005), (0.013, 0.02, 0.014),
                          b.tone(mix(color("clay_light"), color("clay"), b.rng.random()), 0.05), bevel=0)
        with b.at((0, 0, 0.08)):
            arch.gable_roof(b, 0.15, 0.076, 0.04, color("clay"), rows=3, density=30, accent=False, gable=color("wood"),
                            overhang=0.016)


def brick_pallet(b, p, angle, layers=4):
    with stage(b, p, angle, scale=1.4):
        b.box((0, 0, -0.004), (0.08, 0.06, 0.01), color("wood_dark"), bevel=0)
        for layer in range(layers):
            for i in range(3):
                for j in range(2):
                    if layer == layers - 1 and (i + j) % 2:
                        continue
                    across = layer % 2 == 0
                    x, y = ((i - 1) * 0.025, (j - 0.5) * 0.028) if across else ((j - 0.5) * 0.037, (i - 1) * 0.0185)
                    b.box((x, y, 0.006 + layer * 0.0145), (0.023, 0.026, 0.0135) if across else (0.035, 0.0165, 0.0135),
                          b.tone(mix(color("brick"), color("clay_light"), b.rng.uniform(0, 0.45)), 0.07), bevel=0)


def clay_pit(b, p, angle):
    """Stepped excavation with seep water, a ladder and a shovel stuck in the spoil."""
    with stage(b, p, angle, sink=0.002, scale=1.15):
        rings, cols = [], [color("clay_dark"), color("clay_cream"), color("clay_light"), color("clay"), color("clay_dark"),
                           shade(color("clay_dark"), 0.8)]
        for r, z in ((0.165, -0.006), (0.15, 0.036), (0.128, 0.034), (0.118, 0.018), (0.092, 0.017), (0.083, 0.005), (0.066, 0.004)):
            rings.append([(math.cos(a) * r * 1.12 * (1 + 0.07 * math.sin(3 * a)), math.sin(a) * r * 0.88 * (1 + 0.05 * math.sin(2 * a)), z)
                          for a in (math.tau * k / 16 for k in range(16))])
        b.loft(rings, [lambda k, c=c: b.tone(c, 0.08) for c in cols], cap_end=mix(color("water"), color("clay_cream"), 0.35))
        a, c = Vector((-0.05, 0.02, 0.006)), Vector((-0.115, 0.055, 0.08))
        side = Vector((0.009, 0.016, 0))
        for s in (-1, 1):
            b.rod(a + side * s, c + side * s, 0.0036, color("wood"), segments=4)
        for i in range(5):
            q = a.lerp(c, 0.12 + 0.19 * i)
            b.rod(q - side, q + side, 0.0028, color("wood_dark"), segments=4)
        b.blob((0.13, -0.045, 0.036), 0.04, color("clay_dark"), color("clay_light"), scale=(1.1, 1.0, 0.75), jitter=0.08)
        b.rod((0.13, -0.045, 0.05), (0.15, -0.06, 0.125), 0.0038, color("wood"), segments=5)
        b.box((0.151, -0.061, 0.122), (0.02, 0.006, 0.006), color("wood_dark"), bevel=0)


def wheelbarrow(b, p, angle):
    with stage(b, p, angle, scale=1.4):
        b.rod((0.055, -0.005, 0.016), (0.055, 0.005, 0.016), 0.017, color("wood_dark"), segments=9)
        b.loft([[(-0.02, -0.016, 0.018), (0.032, -0.013, 0.018), (0.032, 0.013, 0.018), (-0.02, 0.016, 0.018)],
                [(-0.032, -0.026, 0.044), (0.046, -0.022, 0.044), (0.046, 0.022, 0.044), (-0.032, 0.026, 0.044)]],
               color("wood"), cap_start=color("wood"), cap_end=color("clay"))
        b.blob((0.006, 0, 0.044), 0.021, color("clay_dark"), color("clay_light"), scale=(1.4, 0.9, 0.6), jitter=0.1)
        for s in (-1, 1):
            b.beam((0.055, s * 0.01, 0.018), (-0.075, s * 0.024, 0.036), 0.005, 0.005, color("wood_dark"))
            b.rod((-0.022, s * 0.021, 0.028), (-0.028, s * 0.022, -0.004), 0.0035, color("wood_dark"), segments=4)


# -- mountains ---------------------------------------------------------------------------------
def peak(b, p, h, r, snowline=0.62, lean=(0.0, 0.0), ledge_green=True):
    """Ridged crag: buttresses run from the summit, strata band the faces, snow settles above a broken line."""
    segments, levels = 18, 7
    phase = b.rng.uniform(0, math.tau)
    ridges = b.rng.choice((4, 5))
    rows = []
    base_tone = mix(color("rock"), color("rock_warm"), b.rng.uniform(0.0, 0.45))
    with on(b, p, 0.0, sink=0.015):
        for level in range(levels):
            t = level / levels
            ring = []
            for k in range(segments):
                a = math.tau * k / segments
                ridge = abs(math.sin(ridges * a / 2 + phase)) ** 0.7
                spread = 0.7 + 0.6 * (1.0 - ridge) + 0.13 * math.sin(2 * a + phase * 1.7)
                rr = r * (1.0 - t) ** 1.02 * (spread + (1.0 - spread) * t) * b.rng.uniform(0.94, 1.06)
                z = h * t + (b.rng.uniform(-0.035, 0.035) * h + 0.09 * h * (1.0 - ridge) * (1.0 - t)) * (1 if level else 0)
                ring.append(Vector((math.cos(a) * rr + lean[0] * t * t, math.sin(a) * rr + lean[1] * t * t, z)))
            rows.append(ring)
        tip = Vector((lean[0], lean[1], h))
        rows.append([tip] * segments)
        for level in range(levels):
            for k in range(segments):
                j = (k + 1) % segments
                quad = [rows[level][k], rows[level][j], rows[level + 1][j], rows[level + 1][k]]
                triangles = [quad[:3]] if level == levels - 1 else [quad[:3], [quad[0], quad[2], quad[3]]]
                for tri in triangles:
                    center = (tri[0] + tri[1] + tri[2]) / 3
                    up = (tri[1] - tri[0]).cross(tri[2] - tri[0]).normalized().z
                    t = center.z / h
                    line = snowline + 0.11 * math.sin(ridges * math.tau * k / segments + phase) - 0.22 * (up - 0.4)
                    if t > line:
                        tone = shade(color("snow"), 0.9 + 0.12 * up)
                    elif ledge_green and t < 0.16 and up > 0.3:
                        tone = b.tone(mix(color("moss"), base_tone, 0.35), 0.08)
                    else:
                        band = 0.9 + 0.13 * math.sin(center.z * 62 + phase)
                        tone = b.tone(shade(base_tone, band * (0.82 + 0.35 * up)), 0.07)
                    b.face(tri, tone)


def ore_vein(b, p, s=0.05, angle=0.0):
    """Split boulder with faceted blue ore crystals growing from the break."""
    with on(b, p, angle):
        b.boulder((-s * 0.35, 0, s * 0.2), s * 0.85, color("rock_dark"), points=10)
        for x, y, h, tx, ty in ((0.35, 0.0, 1.5, 0.25, 0.0), (0.55, 0.42, 1.0, 0.45, -0.35), (0.6, -0.4, 0.9, 0.5, 0.35),
                                (0.05, 0.45, 0.85, 0.0, -0.5)):
            with b.at((x * s, y * s, -0.004), tilt=(ty, tx)):
                r = s * 0.2
                tone = mix(color("ore"), color("ore_glint"), b.rng.uniform(0, 0.4))
                b.lathe((0, 0, 0), [(r, 0), (r * 1.1, h * s * 0.7), (0, h * s)],
                        [lambda k, t=tone: b.tone(t, 0.12), lambda k: b.tone(color("ore_glint"), 0.05)], segments=5)


def mine(b, p, angle):
    """Timbered adit in a rock face with a lantern, rails and an ore cart."""
    with stage(b, p, angle, scale=1.4):
        for x, y, z, s in ((-0.075, -0.03, 0.045, 0.075), (0.075, -0.035, 0.04, 0.07), (0.0, -0.06, 0.085, 0.085), (0.0, -0.09, 0.03, 0.1)):
            b.boulder((x, y, z), s, mix(color("rock_dark"), color("rock"), b.rng.random()), scale=(1.0, 0.75, 0.95), points=13,
                      top=color("moss") if z > 0.08 else color("rock_light"))
        with arch.wall(b, 0.0, 0.012):
            b.box((0, -0.002, -0.004), (0.074, 0.02, 0.094), (0.07, 0.055, 0.06), bevel=0)
            for s in (-1, 1):
                b.beam((s * 0.043, 0.016, -0.006), (s * 0.036, 0.016, 0.094), 0.013, 0.013, color("wood"), up=(0, 1, 0))
                b.beam((s * 0.036, 0.018, 0.066), (s * 0.014, 0.018, 0.09), 0.008, 0.008, color("wood_dark"), up=(0, 1, 0))
            b.box((0, 0.018, 0.09), (0.118, 0.018, 0.015), color("wood_dark"), bevel=0)
            b.box((0.034, 0.032, 0.064), (0.012, 0.012, 0.016), color("glass_warm"), bevel=0)
            b.cone((0.034, 0.032, 0.08), 0.011, 0.009, color("iron"), segments=4, rotation_z=math.pi / 4)
        for i in range(6):
            b.box((0, 0.03 + i * 0.027, -0.003), (0.056, 0.01, 0.007), color("wood_dark"), bevel=0)
        for s in (-1, 1):
            b.box((s * 0.018, 0.095, 0.004), (0.005, 0.16, 0.006), color("iron"), bevel=0)
        with b.at((0, 0.125, 0.01)):
            for y in (-0.017, 0.017):
                for s in (-1, 1):
                    b.rod((s * 0.0155, y, 0.009), (s * 0.0205, y, 0.009), 0.0095, color("iron"), segments=8)
            b.loft([[(-0.017, -0.026, 0.012), (0.017, -0.026, 0.012), (0.017, 0.026, 0.012), (-0.017, 0.026, 0.012)],
                    [(-0.026, -0.035, 0.045), (0.026, -0.035, 0.045), (0.026, 0.035, 0.045), (-0.026, 0.035, 0.045)]],
                   color("wood"), cap_start=color("iron"), cap_end=color("wood_dark"))
            for z, k in ((0.043, 1.02), (0.02, 0.8)):
                b.box((0, 0, z), (0.056 * k, 0.075 * k, 0.005), color("iron"), bevel=0)
            for x, y in ((-0.01, -0.016), (0.011, -0.006), (-0.006, 0.014), (0.01, 0.018)):
                b.boulder((x, y, 0.052), 0.0145, b.rng.choice([color("ore"), color("ore_glint"), color("rock")]), points=7)


def waterfall(b, p, angle):
    """Meltwater falling over two ledges into a tarn."""
    with stage(b, p, angle):
        for x, y, z, s in ((-0.07, -0.06, 0.07, 0.085), (0.07, -0.065, 0.065, 0.08), (0.0, -0.085, 0.11, 0.09), (-0.03, -0.09, 0.04, 0.11),
                           (0.055, -0.01, 0.028, 0.045), (-0.055, -0.005, 0.03, 0.05)):
            b.boulder((x, y, z), s, mix(color("rock_dark"), color("rock"), b.rng.random()), scale=(1.0, 0.75, 1.0), points=13,
                      top=color("moss") if z > 0.06 else color("rock_light"))
        falls = [(-0.09, 0.178), (-0.03, 0.182), (0.0, 0.1), (0.022, 0.097), (0.04, 0.012), (0.075, 0.007)]
        for i, ((y0, z0), (y1, z1)) in enumerate(zip(falls, falls[1:])):
            w0, w1 = 0.017 + 0.003 * i, 0.017 + 0.003 * (i + 1)
            for lane in range(3):
                u0, u1 = lane / 3 * 2 - 1, (lane + 1) / 3 * 2 - 1
                tone = color("snow") if (lane + i) % 3 == 1 else color("water_light")
                b.face([(u0 * w0, y0, z0), (u0 * w1, y1, z1), (u1 * w1, y1, z1), (u1 * w0, y0, z0)], tone)
            for s in (-1, 1):
                edge = [(s * w0, y0, z0), (s * w1, y1, z1), (s * w1, y1, z1 - 0.03), (s * w0, y0, z0 - 0.03)]
                b.face(edge if s > 0 else list(reversed(edge)), color("water"))
        for x in (-0.024, 0.0, 0.022):
            b.blob((x, 0.052, 0.01), 0.014, color("water_light"), color("snow"), jitter=0.15)


def watch_shrine(b, p, angle):
    """Weathered beacon tower of a mountain pass, still burning."""
    with stage(b, p, angle):
        b.lathe((0, 0, -0.012), [(0.07, 0), (0.06, 0.03), (0.047, 0.04), (0.041, 0.15), (0.053, 0.162), (0.053, 0.178), (0.04, 0.178)],
                [lambda k: b.tone(color("rock_warm"), 0.14), color("rock_light"), lambda k: b.tone(color("stone"), 0.12),
                 color("stone_dark"), lambda k: b.tone(color("stone_light"), 0.08), color("stone_dark")], segments=9,
                cap_end=color("stone_dark"))
        for i in range(5):
            a = math.tau * i / 5
            b.box((math.cos(a) * 0.046, math.sin(a) * 0.046, 0.165), (0.017, 0.017, 0.016), color("stone_light"), rotation_z=a,
                  bevel=0)
        b.lathe((0, 0, 0.166), [(0.012, 0), (0.024, 0.018), (0.02, 0.02)], color("iron"), segments=8, cap_end=color("trunk"))
        b.blob((0, 0, 0.196), 0.017, color("clay_light"), color("glass_warm"), scale=(1, 1, 1.35), jitter=0.12)
        b.cone((0.003, 0, 0.2), 0.011, 0.034, color("glass_warm"), segments=5)
        with arch.wall(b, 0.0, 0.043):
            arch.arched_door(b, 0.0, 0.026, 0.05, surround=color("stone_light"))
            arch.steps(b, 0.0, 0.03, count=2, rise=0.01, run=0.014)


# -- desert ------------------------------------------------------------------------------------
def saguaro(b, p, h, bloom=False):
    """Ribbed cactus with raised arms."""
    tone = b.tone(color("cactus"), 0.08)
    ribs = lambda k: shade(tone, 1.1 if k % 2 else 0.82)

    def column(points, r):
        b.tube(points, r, ribs, segments=10, cap=shade(tone, 1.1))
        end = Vector(points[-1])
        b.sphere((end.x, end.y, end.z), r * 0.98, shade(tone, 1.06), subdivisions=1, scale=(1, 1, 0.8))
        if bloom:
            b.sphere((end.x, end.y, end.z + r * 0.9), r * 0.42, color("flower_red"), subdivisions=0)

    with on(b, p, b.rng.uniform(0, math.tau)):
        column([(0, 0, -0.01), (0, 0, h)], h * 0.105)
        for s, z, reach, rise in ((1, 0.36, 0.24, 0.42), (-1, 0.5, 0.21, 0.3)):
            column([(0, 0, h * z), (s * reach * h * 0.7, 0, h * z), (s * reach * h, 0, h * (z + 0.1)),
                    (s * reach * h, 0, h * (z + rise))], h * 0.066)


def prickly_pear(b, p, s=0.04):
    with on(b, p, b.rng.uniform(0, math.tau)):
        for x, z, r, tilt in ((0.0, 0.5, 0.55, 0.0), (0.42, 1.15, 0.42, 0.5), (-0.38, 1.1, 0.4, -0.5), (0.02, 1.35, 0.36, 0.05)):
            b.blob((x * s, 0.0, z * s), r * s, shade(color("cactus"), 0.75), shade(color("cactus"), 1.1), scale=(0.95, 0.42, 1.15),
                   jitter=0.05)
            b.sphere((x * s * 1.15, 0.0, (z + r * 1.15) * s), s * 0.11, color("flower_red"), subdivisions=0)


def mesa(b, p, radius, height, layers=5):
    """Banded sandstone butte with undercut soft layers."""
    phase = b.rng.uniform(0, math.tau)
    bands = [color("sandstone_dark"), color("sandstone"), color("sandstone_light"), color("sandstone"), color("clay_light"), color("sandstone_dark")]
    segments = 13

    def ring(r, z):
        return [(math.cos(a) * r * (1 + 0.13 * math.sin(2 * a + phase) + 0.07 * math.sin(5 * a + phase)),
                 math.sin(a) * r * (1 + 0.13 * math.sin(2 * a + phase) + 0.07 * math.sin(5 * a + phase)), z)
                for a in (math.tau * k / segments for k in range(segments))]
    with on(b, p, 0.0, sink=0.01):
        rings, cols = [ring(radius * 1.25, 0.0)], []
        for i in range(layers):
            r = radius * (1.0 - 0.38 * i / layers) * (1.0 if i % 2 == 0 else 0.92)
            z0, z1 = height * (i + 0.12) / layers, height * (i + 1) / layers
            rings += [ring(r, z0), ring(r * 0.97, z1)]
            cols += [lambda k, c=bands[i]: b.tone(shade(c, 0.85), 0.06), lambda k, c=bands[i]: b.tone(c, 0.09)]
        b.loft(rings, cols, cap_end=color("sandstone_light"))


def rock_arch(b, p, angle):
    """Wind-carved arch spanning two feet of banded sandstone."""
    points = []
    for i in range(11):
        a = math.pi * i / 10
        points.append(Vector((math.cos(a) * 0.115, 0.018 * math.sin(3 * a), math.sin(a) * 0.17 - 0.012)))
    bands = [color("sandstone_dark"), color("sandstone"), color("sandstone_light"), color("sandstone"), color("clay_light")]
    with stage(b, p, angle, scale=1.4):
        rings = []
        for i, q in enumerate(points):
            thick = 0.036 + 0.02 * abs(i - 5) / 5 + b.rng.uniform(-0.004, 0.004)
            a = math.pi * i / 10
            out = Vector((math.cos(a), 0, math.sin(a)))
            rings.append([q + out * math.cos(t) * thick * 0.85 + Vector((0, math.sin(t) * thick * 1.05, 0))
                          for t in (math.tau * k / 8 for k in range(8))])
        cols = [lambda k, c=bands[min(i, 9 - i) % 5]: b.tone(c, 0.08) for i in range(10)]
        b.loft(rings, cols, cap_start=color("sandstone"), cap_end=color("sandstone"))
        for x, y, s in ((-0.165, 0.04, 0.035), (0.17, -0.03, 0.03), (0.02, 0.06, 0.02)):
            b.boulder((x, y, 0.006), s, color("sandstone"), points=10, top=color("sandstone_light"))


def ruins(b, p, angle):
    """Half-buried colonnade with a toppled drum and a gilded sun disc."""
    pale = color("sandstone_light")
    with stage(b, p, angle, sink=0.004):
        b.box((0, -0.02, 0), (0.27, 0.12, 0.014), color("sandstone"), top=pale, bevel=1)
        b.box((0, -0.024, 0.014), (0.24, 0.095, 0.012), b.tone(pale), bevel=1)
        for i, (x, h) in enumerate(((-0.095, 0.135), (-0.032, 0.135), (0.032, 0.07), (0.095, 0.11))):
            b.box((x, -0.024, 0.026), (0.036, 0.036, 0.009), color("sandstone"), bevel=0)
            b.lathe((x, -0.024, 0.035), [(0.0145, 0), (0.0125, h * 0.55), (0.0118, h)],
                    [lambda k: shade(pale, 1.04 if k % 2 else 0.86)] * 2, segments=12, cap_end=color("sandstone"))
            if h > 0.12:
                b.box((x, -0.024, 0.035 + h), (0.034, 0.034, 0.011), color("sandstone"), bevel=0)
        b.box((-0.064, -0.024, 0.181), (0.112, 0.036, 0.021), pale, bevel=1)
        b.box((-0.064, -0.024, 0.202), (0.122, 0.044, 0.007), color("sandstone"), bevel=0)
        with arch.wall(b, 0.0, -0.006, 0.192):
            b.rod((0.064, 0, 0), (0.064, 0.004, 0), 0.011, color("gold"), segments=12)
        for k in range(2):
            x = 0.06 + 0.046 * k
            b.rod((x, 0.072 + 0.012 * k, 0.011), (x + 0.038, 0.082 + 0.012 * k, 0.011), 0.0145,
                  lambda j: shade(pale, 1.02 if j % 2 else 0.85), segments=12, cap=color("sandstone"))
        b.blob((-0.125, 0.052, 0.0), 0.05, color("sand_dark"), color("sand"), scale=(1.5, 1.0, 0.42), jitter=0.04)


def skeleton(b, p, angle):
    """Ribcage and horned skull of some great beast, combed by the wind."""
    bone = color("bone")
    with stage(b, p, angle, scale=1.4):
        b.tube([(-0.09, 0, 0.004), (-0.04, 0, 0.042), (0.03, 0, 0.046), (0.068, 0, 0.03)], 0.0052, bone, segments=5)
        for i in range(5):
            x = -0.05 + i * 0.022
            k = 1.0 - 0.13 * abs(i - 2)
            for s in (-1, 1):
                b.tube([(x, 0, 0.042), (x + 0.003, s * 0.034 * k, 0.04 * k), (x + 0.005, s * 0.036 * k, 0.012), (x + 0.004, s * 0.022, -0.004)],
                       0.0036, b.tone(bone, 0.06), segments=4)
        b.blob((0.093, 0, 0.02), 0.02, shade(bone, 0.85), bone, scale=(1.35, 0.85, 0.8), jitter=0.05)
        for s in (-1, 1):
            b.sphere((0.1, s * 0.0135, 0.025), 0.0052, (0.12, 0.09, 0.08), subdivisions=0)
            b.tube([(0.082, s * 0.014, 0.03), (0.08, s * 0.038, 0.038), (0.094, s * 0.05, 0.06)], 0.0055, shade(bone, 0.9), segments=5,
                   radius_end=0.001)


def nomad_tent(b, p, angle):
    """Striped awning with a rug and a cooking fire."""
    with stage(b, p, angle):
        stripes = [color("bone"), color("scarf")]
        n = 8
        for s in (-1, 1):
            for i in range(n):
                x0, x1 = -0.075 + 0.15 * i / n, -0.075 + 0.15 * (i + 1) / n
                quad = [(x0, s * 0.062, 0.0), (x1, s * 0.062, 0.0), (x1, 0, 0.1), (x0, 0, 0.1)]
                b.leaf(quad if s < 0 else list(reversed(quad)), b.tone(stripes[i % 2], 0.05))
        for x in (-0.077, 0.077):
            b.rod((x, 0, -0.01), (x, 0, 0.112), 0.0045, color("wood_dark"), segments=5)
        b.leaf([(-0.07, 0.056, 0.002), (-0.07, -0.056, 0.002), (-0.072, 0, 0.094)], color("trunk"))
        b.box((0.115, 0.0, 0.0), (0.05, 0.065, 0.004), color("scarf"), bevel=0)
        b.box((0.115, 0.0, 0.004), (0.034, 0.048, 0.001), color("gold"), bevel=0)
