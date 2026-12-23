"""Parcel borders: one low run per hex side, each in the building tradition of its terrain.

Runs sit at BORDER_APOTHEM and span BORDER_HALF along the side, which leaves the central road lane and the corner
building plazas free (checked by test_model_geometry.py). Each run is drawn in a frame with X along the side.
"""
import math

from camitan_art import color, mix, shade, TILE_TOP

BORDER_APOTHEM = 0.79
BORDER_HALF = 0.26


def draw(b, style):
    for k in range(6):
        angle = math.radians(60 * k)
        with b.at((math.cos(angle) * BORDER_APOTHEM, math.sin(angle) * BORDER_APOTHEM, TILE_TOP), angle - math.pi / 2):
            style(b)


def _posts(count):
    return [(-BORDER_HALF + 2 * BORDER_HALF * i / (count - 1)) for i in range(count)]


def split_rail(b):
    """Forest: rough half-logs notched into mossy, axe-pointed posts."""
    xs = _posts(4)
    tops = [b.rng.uniform(0.078, 0.092) for _ in xs]
    for x, h in zip(xs, tops):
        b.rod((x, 0, -0.01), (x + b.rng.uniform(-0.004, 0.004), 0, h), 0.0115, b.tone(color("trunk"), 0.1), segments=6)
        b.cone((x, 0, h - 0.001), 0.0115, 0.014, color("moss"), segments=6)
    for x0, x1 in zip(xs, xs[1:]):
        for z in (0.03, 0.058):
            b.rod((x0 - 0.012, 0.006 * (1 if z > 0.04 else -1), z + b.rng.uniform(-0.006, 0.006)),
                  (x1 + 0.012, 0.004, z + b.rng.uniform(-0.006, 0.006)), 0.0068, b.tone(color("wood"), 0.12), segments=5,
                  cap=color("hay"))


def paddock(b):
    """Pasture: weathered whitewash on pickets with one crossed brace, tidy enough to hold sheep."""
    white = mix(color("bone"), color("wood"), 0.16)
    xs = _posts(5)
    for x in xs:
        b.box((x, 0, -0.005), (0.015, 0.015, 0.083), b.tone(white, 0.05), bevel=0)
        b.cone((x, 0, 0.078), 0.012, 0.012, white, segments=4, rotation_z=math.pi / 4)
    for z in (0.026, 0.056):
        b.box((0, 0.008, z), (2 * BORDER_HALF + 0.012, 0.006, 0.011), b.tone(white, 0.05), bevel=0)
    i = b.rng.randrange(4)
    b.beam((xs[i], 0.009, 0.03), (xs[i + 1], 0.009, 0.062), 0.006, 0.009, shade(white, 0.93))


def wattle(b):
    """Fields: willow rods woven between hazel stakes."""
    xs = _posts(6)
    for x in xs:
        b.rod((x, 0, -0.01), (x, 0, b.rng.uniform(0.074, 0.088)), 0.0072, b.tone(color("trunk"), 0.1), segments=5,
              cap=color("hay"))
    for row in range(4):
        z = 0.012 + row * 0.015
        sign = 1 if row % 2 else -1
        points = [(x, sign * (0.0078 if i % 2 else -0.0078), z + b.rng.uniform(-0.002, 0.002)) for i, x in enumerate(xs)]
        points = [(-BORDER_HALF - 0.012, 0, z)] + points + [(BORDER_HALF + 0.012, 0, z)]
        b.tube(points, 0.0066, b.tone(mix(color("wood"), color("hay"), 0.35 * (row % 3)), 0.08), segments=4)


def brick_wall(b):
    """Hills: garden wall of fired brick with a cream coping and squat piers."""
    for x in (-BORDER_HALF, 0.0, BORDER_HALF):
        b.box((x, 0, -0.005), (0.032, 0.03, 0.075), b.tone(color("brick"), 0.06), bevel=0)
        b.box((x, 0, 0.07), (0.04, 0.038, 0.009), color("clay_cream"), bevel=0)
        b.cone((x, 0, 0.079), 0.02, 0.014, color("clay_dark"), segments=4, rotation_z=math.pi / 4)
    span = BORDER_HALF - 0.032
    for side in (-1, 1):
        center = side * BORDER_HALF / 2
        b.box((center, 0, -0.005), (span, 0.014, 0.05), color("clay_cream"), bevel=0)
        for row in range(3):
            count = 5
            for i in range(count):
                x = center - span / 2 + (i + (0.5 if row % 2 else 0.25)) * span / count
                if b.rng.random() < 0.08:
                    continue
                b.box((x, 0, row * 0.0145 + 0.001), (span / count - 0.005, 0.021, 0.0125),
                      b.tone(mix(color("brick"), color("clay_light"), b.rng.uniform(0, 0.5)), 0.08), bevel=0)
        b.box((center, 0, 0.044), (span, 0.026, 0.008), b.tone(color("clay_dark"), 0.06), bevel=0)


def drystone(b):
    """Mountains: tumbled drystone wall between two cairns."""
    x = -BORDER_HALF + 0.03
    while x < BORDER_HALF - 0.03:
        w = b.rng.uniform(0.032, 0.05)
        broken = b.rng.random() < 0.2
        for row in range(1 if broken else 2):
            b.boulder((x + w / 2 + row * 0.008, b.rng.uniform(-0.004, 0.004), 0.013 + row * 0.025), w * 0.6,
                      mix(color("rock"), color("rock_warm"), b.rng.random()), scale=(1.0, 0.66, 0.62), points=8,
                      top=color("moss") if b.rng.random() < 0.18 else color("rock_light"))
        x += w
    for s in (-1, 1):
        for i, (r, z) in enumerate(((0.03, 0.01), (0.024, 0.034), (0.018, 0.056), (0.011, 0.075))):
            b.boulder((s * BORDER_HALF, 0, z), r, b.tone(color("rock_warm" if i % 2 else "rock"), 0.08),
                      scale=(1.0, 0.72, 0.6), points=8)


def rope_posts(b):
    """Desert: sun-bleached posts joined by a sagging rope with faded trail flags."""
    xs = _posts(4)
    tops = []
    for x in xs:
        lean, h = b.rng.uniform(-0.008, 0.008), b.rng.uniform(0.082, 0.098)
        b.rod((x, 0, -0.01), (x + lean, 0, h), 0.0095, b.tone(color("bone"), 0.1), segments=6, cap=color("hay"))
        b.lathe((x + lean * 0.8, 0, h - 0.024), [(0.0098, 0.0), (0.0125, 0.003), (0.0125, 0.009), (0.0098, 0.012)],
                color("rope"), segments=6)
        tops.append((x + lean * 0.8, h - 0.018))
        b.boulder((x + 0.012, 0.008, 0.003), 0.012, color("sandstone"), points=7)
    faded = [color("scarf"), color("bone"), color("water")]
    for i, ((x0, z0), (x1, z1)) in enumerate(zip(tops, tops[1:])):
        points = []
        for j in range(6):
            t = j / 5
            points.append((x0 + (x1 - x0) * t, 0, z0 + (z1 - z0) * t - math.sin(math.pi * t) * 0.026))
        b.tube(points, 0.0032, color("rope"), segments=4)
        x, _, z = points[2]
        b.leaf([(x, 0, z), (x + 0.022, 0, z - 0.002), (x + 0.011, 0.003, z - 0.026)], mix(faded[i % 3], color("sand"), 0.25))


STYLES = {
    "Forest": split_rail,
    "Pasture": paddock,
    "Fields": wattle,
    "Hills": brick_wall,
    "Mountains": drystone,
    "Desert": rope_posts,
}
