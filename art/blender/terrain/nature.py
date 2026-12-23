"""Vegetation, rocks, water and animals for terrain tiles.

Every prop is drawn in a local frame whose origin is a point on the sculpted ground: callers pass a tile-space
point and `on(b, p, angle)` lifts it onto the surface.
"""
import math

from mathutils import Vector

import architecture as arch
from camitan_art import color, mix, shade


def on(b, p, angle=0.0, sink=0.0):
    """Local frame standing on the ground under tile-space point p."""
    q = b.ground(p)
    return b.at((q.x, q.y, q.z - sink), angle)


def turn(b):
    return b.rng.uniform(0.0, math.tau)


# -- trees ----------------------------------------------------------------------
def pine(b, p, h, tint=None):
    """Conifer with drooping, scalloped boughs and sunlit tips."""
    dark = mix(color("pine"), tint or color("leaf_dark"), b.rng.uniform(0.0, 0.7))
    with on(b, p, turn(b)) as f:
        with f.at((0.0, 0.0, 0.0), tilt=(b.rng.uniform(-0.04, 0.04), b.rng.uniform(-0.04, 0.04))):
            b.rod((0.0, 0.0, -0.01), (0.0, 0.0, h * 0.3), h * 0.05, color("trunk"), segments=5, radius_end=h * 0.035)
            tiers = 4 if h > 0.33 else 3
            for t in range(tiers):
                u = t / tiers
                radius = h * (0.285 - 0.18 * u)
                tone = mix(dark, color("pine_light"), 0.15 + 0.55 * u)
                b.star_cone((0.0, 0.0, h * (0.17 + 0.68 * u)), radius, h * (0.4 - 0.07 * u), tone, points=7,
                            droop=h * 0.05, rotation_z=t * 0.7, tip=mix(tone, color("pine_tip"), 0.42))


def cypress(b, p, h):
    with on(b, p, turn(b)):
        b.rod((0.0, 0.0, -0.01), (0.0, 0.0, h * 0.14), h * 0.035, color("trunk"), segments=5)
        profile = [(0.02, 0.08), (0.11, 0.2), (0.125, 0.4), (0.09, 0.68), (0.045, 0.88), (0.0, 1.0)]
        cols = [mix(color("leaf_dark"), color("pine_light"), t) for t in (0.0, 0.25, 0.5, 0.75, 1.0)]
        b.lathe((0.0, 0.0, 0.0), [(r * h, z * h) for r, z in profile],
                [lambda k, c=c: b.tone(c, 0.1) for c in cols], segments=8,
                wobble=lambda a, i: 1.0 + b.rng.uniform(-0.1, 0.1), cap_start=color("leaf_dark"))


def broadleaf(b, p, h, low=None, high=None, trunk=None, fruit=None):
    """Forked trunk under a crown of overlapping leaf masses."""
    low, high, trunk = low or color("leaf_dark"), high or color("leaf_light"), trunk or color("trunk")
    with on(b, p, turn(b)):
        fork = (0.0, 0.0, h * 0.34)
        b.rod((0.0, 0.0, -0.01), fork, h * 0.065, trunk, segments=6, radius_end=h * 0.045)
        for a, reach in ((0.4, 0.17), (2.6, 0.15), (4.5, 0.13)):
            b.rod(fork, (math.cos(a) * reach * h, math.sin(a) * reach * h, h * 0.55), h * 0.032, trunk, segments=4)
        lobes = [(0.0, 0.0, 0.76, 0.25), (0.19, 0.08, 0.6, 0.2), (-0.15, 0.13, 0.62, 0.19), (-0.04, -0.19, 0.58, 0.2)]
        for x, y, z, r in lobes:
            b.blob((x * h, y * h, z * h), r * h * b.rng.uniform(0.92, 1.08), low, high, scale=(1.0, 1.0, 0.86),
                   jitter=0.1, rotation_z=turn(b))
        if fruit:
            for i in range(9):
                a = i * 2.4
                r = h * 0.3
                b.sphere((math.cos(a) * r * 0.85, math.sin(a) * r * 0.85, h * (0.52 + 0.035 * i)), h * 0.028, fruit,
                         subdivisions=0)


def birch(b, p, h):
    with on(b, p, turn(b)):
        lean = h * 0.05
        b.rod((0.0, 0.0, -0.01), (lean, 0.0, h * 0.72), h * 0.035, color("birch"), segments=6, radius_end=h * 0.02)
        for z in (0.1, 0.19, 0.31, 0.4):
            b.box((lean * z / 0.72 + (0.02 if z in (0.1, 0.31) else -0.02) * h, 0.0, h * z), (h * 0.034, h * 0.045, h * 0.018),
                  color("sheep_face"), bevel=0)
        for x, y, z, r in ((0.05, 0.0, 0.84, 0.17), (0.14, 0.05, 0.66, 0.15), (-0.08, -0.04, 0.63, 0.15)):
            b.blob((x * h, y * h, z * h), r * h, shade(color("birch_leaf"), 0.72), mix(color("birch_leaf"), color("leaf_light"), 0.25),
                   scale=(1.0, 1.0, 1.15), jitter=0.12)


def palm(b, p, h):
    with on(b, p, turn(b)):
        bend = [(0.0, 0.0, -0.01), (h * 0.05, 0.0, h * 0.3), (h * 0.15, 0.0, h * 0.62), (h * 0.3, 0.0, h * 0.9)]
        for i, (a, c) in enumerate(zip(bend, bend[1:])):
            b.rod(a, c, h * (0.058 - 0.01 * i), b.tone(color("wood"), 0.12), segments=6, radius_end=h * (0.04 - 0.006 * i))
        top = Vector(bend[-1])
        for i in range(8):
            a = math.tau * i / 8 + b.rng.uniform(-0.15, 0.15)
            out, side = Vector((math.cos(a), math.sin(a), 0.0)), Vector((-math.sin(a), math.cos(a), 0.0))
            tone = b.tone(mix(color("leaf"), color("leaf_light"), (i % 3) / 2), 0.08)
            spine = [top, top + out * h * 0.2 + Vector((0, 0, h * 0.09)), top + out * h * 0.4 + Vector((0, 0, -h * 0.03)),
                     top + out * h * 0.5 + Vector((0, 0, -h * 0.17))]
            widths = [0.02, 0.075, 0.06, 0.0]
            for s in (-1, 1):
                for j in range(3):
                    edge0 = spine[j] + side * s * widths[j] * h - Vector((0, 0, widths[j] * h * 0.45))
                    edge1 = spine[j + 1] + side * s * widths[j + 1] * h - Vector((0, 0, widths[j + 1] * h * 0.45))
                    quad = [spine[j], edge0, edge1, spine[j + 1]] if j < 2 else [spine[j], edge0, spine[j + 1]]
                    b.leaf(quad if s < 0 else list(reversed(quad)), shade(tone, 1.0 if s < 0 else 0.88))
        for a in (0.3, 2.2, 4.4):
            b.sphere((top.x + math.cos(a) * h * 0.045, math.sin(a) * h * 0.045, top.z - h * 0.03), h * 0.032,
                     color("wood_dark"), subdivisions=1)


def dead_tree(b, p, h):
    with on(b, p, turn(b)):
        bark = color("bone")
        b.tube([(0, 0, -0.01), (0.03 * h, 0, 0.35 * h), (-0.02 * h, 0, 0.6 * h)], h * 0.06, shade(bark, 0.75), segments=5,
               radius_end=h * 0.03)
        for a, z, l in ((0.0, 0.42, 0.4), (2.4, 0.55, 0.42), (4.2, 0.5, 0.34)):
            mid = (math.cos(a) * l * h * 0.55, math.sin(a) * l * h * 0.55, h * (z + 0.12))
            b.tube([(0, 0, z * h), mid, (math.cos(a) * l * h, math.sin(a) * l * h, h * (z + 0.36))], h * 0.027,
                   shade(bark, 0.8), segments=4, radius_end=h * 0.006)


# -- undergrowth ------------------------------------------------------------------
def bush(b, p, s=0.05, low=None, high=None, berries=None):
    low, high = low or color("leaf_dark"), high or color("leaf_light")
    with on(b, p, turn(b)):
        for x, y, r in ((0.0, 0.0, 1.0), (0.75, 0.25, 0.7), (-0.35, 0.7, 0.64)):
            b.blob((x * s, y * s, r * s * 0.5), r * s, low, high, scale=(1.0, 1.0, 0.8), jitter=0.11)
        if berries:
            for i in range(5):
                a = i * 1.3
                b.sphere((math.cos(a) * s * 0.75, math.sin(a) * s * 0.75, s * (0.75 + 0.1 * (i % 2))), s * 0.12, berries,
                         subdivisions=0)


def grass(b, p, s=0.035, col=None, blades=5):
    col = col or color("leaf_light")
    with on(b, p, turn(b)):
        for i in range(blades):
            a = math.tau * i / blades
            b.cone((math.cos(a) * s * 0.28, math.sin(a) * s * 0.28, -0.002), s * 0.13, s * b.rng.uniform(0.7, 1.2),
                   b.tone(col, 0.12), segments=3, tilt=(-0.35 * math.sin(a), 0.35 * math.cos(a)))


def fern(b, p, s=0.06):
    with on(b, p, turn(b)):
        for i in range(6):
            a = math.tau * i / 6
            out, side = Vector((math.cos(a), math.sin(a), 0.0)), Vector((-math.sin(a), math.cos(a), 0.0))
            tone = b.tone(color("leaf"), 0.14)
            mid = out * s * 0.55 + Vector((0, 0, s * 0.5))
            tip = out * s * 1.05 + Vector((0, 0, s * 0.22))
            b.leaf([Vector((0, 0, 0)), mid - side * s * 0.2, tip, mid + side * s * 0.2], tone)


def flowers(b, p, count=5, spread=0.05, palette=("flower_red", "flower_yellow", "flower_white")):
    for _ in range(count):
        q = p + Vector((b.rng.uniform(-spread, spread), b.rng.uniform(-spread, spread), 0.0))
        tone = color(b.rng.choice(palette))
        with on(b, q, turn(b)):
            b.cone((0, 0, -0.002), 0.004, 0.026, color("leaf"), segments=3)
            b.cone((0, 0, 0.018), 0.0125, 0.005, tone, segments=5)
            b.cone((0, 0, 0.0215), 0.005, 0.005, color("flower_yellow") if tone != color("flower_yellow") else color("wood"),
                   segments=4)


def mushrooms(b, p, count=3, s=0.03):
    for i in range(count):
        a = i * 2.3
        q = p + Vector((math.cos(a), math.sin(a), 0.0)) * s * (0.9 if i else 0.0)
        k = s * (1.0 - 0.2 * i)
        with on(b, q):
            b.lathe((0, 0, -0.002), [(k * 0.22, 0.0), (k * 0.16, k * 0.7)], color("bone"), segments=5)
            b.lathe((0, 0, 0), [(k * 0.18, k * 0.62), (k * 0.62, k * 0.58), (k * 0.5, k * 0.88), (0.0, k * 1.1)],
                    [color("parchment"), color("flower_red"), shade(color("flower_red"), 1.1)], segments=7)
            for d in (0.5, 2.6, 4.7):
                b.sphere((math.cos(d) * k * 0.38, math.sin(d) * k * 0.38, k * 0.93), k * 0.085, color("snow"), subdivisions=0)


def reeds(b, p, count=6, h=0.09):
    for i in range(count):
        q = p + Vector((b.rng.uniform(-0.03, 0.03), b.rng.uniform(-0.03, 0.03), 0.0))
        k = h * b.rng.uniform(0.7, 1.1)
        with on(b, q, turn(b)):
            b.cone((0, 0, -0.004), 0.004, k, b.tone(color("leaf"), 0.12), segments=3, tilt=(0.08, 0.0))
            if i % 2 == 0:
                b.rod((0, 0, k * 0.72), (0, -k * 0.02, k * 0.98), 0.0055, color("trunk"), segments=5)


# -- rocks and water --------------------------------------------------------------
def rock(b, p, s, col=None, moss=False):
    col = col or mix(color("rock_dark"), color("rock"), b.rng.uniform(0.4, 1.0))
    with on(b, p, turn(b)):
        b.boulder((0.0, 0.0, s * 0.22), s, col, scale=(1.0, 0.82, b.rng.uniform(0.6, 0.85)), points=11,
                  top=color("moss") if moss else None)


def rock_cluster(b, p, s, col=None, moss=False):
    rock(b, p, s, col, moss)
    for i in range(2):
        a = b.rng.uniform(0, math.tau)
        rock(b, p + Vector((math.cos(a), math.sin(a), 0.0)) * s * 1.15, s * b.rng.uniform(0.38, 0.6), col)


def pond(b, p, radius, depth_col=None, bank=None, stretch=(1.25, 0.9), angle=0.0, stones=11):
    """Still water ringed by bank stones; the water sits just above the ground so it never z-fights."""
    bank = bank or color("rock")
    deep = depth_col or color("water")
    phase = turn(b)

    def shore(a, _level=0):
        return 1.0 + 0.1 * math.sin(2 * a + phase) + 0.06 * math.sin(3 * a)

    with on(b, p, angle):
        def ring(r, z):
            return [(math.cos(a) * r * shore(a) * stretch[0], math.sin(a) * r * shore(a) * stretch[1], z)
                    for a in (math.tau * k / 18 for k in range(18))]
        b.loft([ring(radius * 1.13, -0.004), ring(radius * 1.02, 0.007), ring(radius * 0.97, 0.004), ring(radius * 0.62, 0.0045)],
               [shade(bank, 0.8), color("water_light"), mix(deep, color("water_light"), 0.35)], cap_end=deep)
        for k in range(stones):
            a = math.tau * (k + b.rng.uniform(-0.25, 0.25)) / stones
            r = radius * 1.08 * shore(a)
            b.boulder((math.cos(a) * r * stretch[0], math.sin(a) * r * stretch[1], 0.004), b.rng.uniform(0.013, 0.024),
                      bank, points=8)


# -- animals --------------------------------------------------------------------------
def sheep(b, p, angle, grazing=False, scale=1.0, wool=None):
    """Woolly sheep facing local +X; grazing ones have their muzzle in the grass."""
    wool = wool or color("wool")
    face = color("sheep_face")
    with on(b, p, angle), b.at((0, 0, 0), scale=scale):
        for x, y in ((0.034, 0.021), (0.034, -0.021), (-0.036, 0.021), (-0.036, -0.021)):
            b.rod((x, y, -0.004), (x, y, 0.05), 0.0075, face, segments=4)
        b.blob((0.0, 0.0, 0.075), 0.05, shade(wool, 0.8), wool, scale=(1.3, 1.0, 0.9), subdivisions=2, jitter=0.085)
        b.blob((-0.066, 0.0, 0.082), 0.014, shade(wool, 0.85), wool, jitter=0.08)
        head = Vector((0.088, 0.0, 0.03 if grazing else 0.098))
        neck = Vector((0.05, 0.0, 0.085))
        b.rod(neck, neck.lerp(head, 0.7), 0.026, shade(wool, 0.92), segments=6, radius_end=0.018)
        down = -0.5 if grazing else -0.12
        nose = head + Vector((0.034 * math.cos(down), 0.0, 0.034 * math.sin(down) * 1.4))
        b.rod(head - (nose - head) * 0.3, nose, 0.0175, face, segments=6, radius_end=0.011)
        b.blob(head + Vector((-0.008, 0.0, 0.016)), 0.0165, shade(wool, 0.9), wool, jitter=0.1)
        for s in (-1, 1):
            b.cone((head.x - 0.004, head.y + s * 0.014, head.z + 0.004), 0.0065, 0.022, face, segments=4,
                   tilt=(-s * 1.75, 0.0))


def deer(b, p, angle, antlers=True):
    hide, pale = color("wood"), color("bone")
    with on(b, p, angle):
        for x, y in ((0.04, 0.016), (0.034, -0.016), (-0.04, 0.016), (-0.046, -0.016)):
            b.rod((x, y, -0.004), (x * 0.95, y, 0.075), 0.005, shade(hide, 0.75), segments=4, radius_end=0.008)
        b.blob((0.0, 0.0, 0.092), 0.034, pale, hide, scale=(1.65, 0.9, 0.95), jitter=0.05)
        b.rod((0.042, 0.0, 0.1), (0.068, 0.0, 0.15), 0.017, hide, segments=6, radius_end=0.011)
        b.rod((0.06, 0.0, 0.155), (0.1, 0.0, 0.145), 0.0145, hide, segments=6, radius_end=0.007, cap=color("sheep_face"))
        b.cone((-0.056, 0.0, 0.1), 0.008, 0.02, pale, segments=4, tilt=(0.0, -0.9))
        for s in (-1, 1):
            b.cone((0.062, s * 0.012, 0.163), 0.006, 0.02, shade(hide, 0.85), segments=4, tilt=(-s * 1.0, 0.0))
            if antlers:
                b.tube([(0.064, s * 0.006, 0.165), (0.052, s * 0.026, 0.195), (0.062, s * 0.034, 0.226)], 0.0035, pale,
                       segments=4, radius_end=0.0015)
                b.rod((0.052, s * 0.026, 0.195), (0.078, s * 0.03, 0.208), 0.003, pale, segments=4, radius_end=0.001)


def goat(b, p, angle):
    coat = color("snow")
    with on(b, p, angle):
        for x, y in ((0.026, 0.013), (0.026, -0.013), (-0.026, 0.013), (-0.026, -0.013)):
            b.rod((x, y, -0.004), (x, y, 0.045), 0.005, color("rock_dark"), segments=4)
        b.blob((0.0, 0.0, 0.06), 0.028, color("rock_light"), coat, scale=(1.45, 0.9, 1.0), jitter=0.07)
        b.rod((0.03, 0.0, 0.07), (0.05, 0.0, 0.1), 0.013, coat, segments=5)
        b.rod((0.042, 0.0, 0.105), (0.072, 0.0, 0.092), 0.012, coat, segments=5, radius_end=0.006)
        b.cone((0.066, 0.0, 0.092), 0.005, 0.02, color("rock_light"), segments=4, tilt=(math.pi, 0.0))
        for s in (-1, 1):
            b.tube([(0.046, s * 0.006, 0.112), (0.036, s * 0.012, 0.135), (0.018, s * 0.016, 0.14)], 0.0045,
                   color("trunk"), segments=4, radius_end=0.0015)


def duck(b, p, angle, lift=0.008):
    with on(b, p, angle):
        b.blob((0.0, 0.0, lift + 0.008), 0.014, color("wood"), color("bone"), scale=(1.5, 0.9, 0.8), jitter=0.05)
        b.sphere((0.018, 0.0, lift + 0.026), 0.0085, color("leaf_dark"), subdivisions=1)
        b.cone((0.024, 0.0, lift + 0.025), 0.004, 0.011, color("gold"), segments=4, tilt=(0.0, math.pi / 2))


# -- timber ------------------------------------------------------------------------------
def stump(b, p, r=0.036, axe=False):
    with on(b, p, turn(b)):
        b.lathe((0, 0, -0.004), [(r * 1.3, 0.0), (r, r * 0.4), (r * 0.96, r * 1.1)],
                [lambda k: b.tone(color("trunk"), 0.12)] * 2, segments=9, wobble=lambda a, i: 1.0 + 0.09 * math.sin(4 * a))
        z = r * 1.1 - 0.004
        b.lathe((0, 0, z), [(r * 0.98, -0.001), (r * 0.86, 0.001), (r * 0.5, 0.0014)],
                [color("trunk"), color("hay")], segments=9, cap_end=color("wood"))
        if axe:
            b.rod((0.0, 0.0, z + 0.008), (0.062, 0.0, z + 0.07), 0.0045, color("wood"), segments=5)
            b.panel([(-0.018, z - 0.004), (0.012, z - 0.004), (0.008, z + 0.022), (-0.01, z + 0.022)], 0.008,
                    color("rock_light"), y=-0.004)


def log_pile(b, p, angle, base=4, length=0.17, r=0.02):
    with on(b, p, angle):
        for row in range(base - 1):
            for i in range(base - row):
                x = (i - (base - row - 1) / 2) * r * 2.02
                push = b.rng.uniform(-0.008, 0.008)
                arch.log(b, (x, -length / 2 + push, r + row * r * 1.74), (x, length / 2 + push, r + row * r * 1.74),
                         r * b.rng.uniform(0.9, 1.0))
        for s in (-1, 1):
            b.box((s * r * (base + 0.4), 0.0, 0.0), (0.01, 0.012, r * 3.2), color("wood_dark"), bevel=0)
