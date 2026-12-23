"""Building parts shared by player pieces and terrain landmarks.

Parts that belong to a wall are drawn in a wall frame: local +Y points out of the wall, X runs along it,
and z = 0 is the foot of the wall. `wall(b, ...)` opens such a frame.
"""
import math

from mathutils import Vector

from camitan_art import color, mix, shade

ROOF = (0.86, 0.86, 0.86)  # neutral: player pieces tint their roofs at runtime


def wall(b, angle, distance, z=0.0, along=0.0):
    """Frame on a wall whose outward direction is `angle` (0 = local +Y), `distance` from the building center."""
    c, s = math.cos(angle), math.sin(angle)
    return b.at((along * c - distance * s, along * s + distance * c, z), angle)


def arch_outline(width, height, steps=5):
    """Counter-clockwise outline of a round-headed opening, standing on z = 0."""
    r = width / 2
    points = [(-r, 0.0), (r, 0.0)]
    for i in range(steps + 1):
        a = math.pi * i / steps
        points.append((math.cos(a) * r, height - r + math.sin(a) * r))
    return points


def window(b, x, z, width=0.03, height=0.04, arched=False, shutters=None, sill=True, frame=None):
    """Lit window with a proud frame, a mullion, and optional shutters."""
    frame = frame or color("wood_dark")
    border = 0.006
    if arched:
        with b.at((x, 0.0, z)):
            b.panel(arch_outline(width + border * 2, height + border), 0.004, frame)
            b.panel(arch_outline(width, height), 0.006, color("glass_warm"))
            b.box((0.0, 0.006, 0.0), (0.004, 0.003, height * 0.95), frame, bevel=0)
    else:
        b.box((x, 0.002, z - border), (width + border * 2, 0.006, height + border * 2), frame, bevel=0)
        b.box((x, 0.004, z), (width, 0.005, height), color("glass_warm"), bevel=0)
        b.box((x, 0.0065, z), (0.004, 0.003, height), frame, bevel=0)
        b.box((x, 0.0065, z + height * 0.5), (width, 0.003, 0.004), frame, bevel=0)
    if sill:
        b.box((x, 0.006, z - border - 0.005), (width + 0.02, 0.014, 0.006), shade(frame, 1.25), bevel=0)
    if shutters:
        for s in (-1, 1):
            b.box((x + s * (width * 0.78 + border), 0.003, z - 0.002), (width * 0.5, 0.006, height + 0.006),
                  shutters, bevel=0)


def flower_box(b, x, z, width=0.045):
    b.box((x, 0.012, z), (width, 0.014, 0.01), color("wood_dark"), bevel=0)
    for i in range(4):
        fx = x + (i - 1.5) * width * 0.26
        tone = color(("flower_red", "flower_yellow", "flower_white", "flower_red")[i])
        b.cone((fx, 0.012, z + 0.008), 0.008, 0.012, color("leaf_light"), segments=4)
        b.sphere((fx, 0.014, z + 0.02), 0.0055, tone, subdivisions=0)


def arched_door(b, x, width=0.045, height=0.075, surround=None):
    """Plank door under a stone or timber arch."""
    surround = surround or color("wood_dark")
    with b.at((x, 0.0, 0.0)):
        b.panel(arch_outline(width + 0.018, height + 0.009), 0.007, surround)
        b.panel(arch_outline(width, height), 0.009, color("door"))
        for i in (-1, 0, 1):
            b.box((i * width * 0.27, 0.009, 0.004), (0.003, 0.002, height * 0.72), shade(color("door"), 0.6), bevel=0)
        for z in (height * 0.25, height * 0.62):
            b.box((0.0, 0.0095, z), (width * 0.84, 0.003, 0.005), color("iron"), bevel=0)
        b.sphere((width * 0.28, 0.013, height * 0.42), 0.004, color("gold"), subdivisions=0)


def steps(b, x, width, count=3, rise=0.012, run=0.018, col=None):
    """Stone stairs descending outward from the wall; the top step is `count * rise` high."""
    col = col or color("stone_light")
    for i in range(count):
        depth = run * (count - i)
        b.box((x, depth / 2, rise * i), (width + 0.008 * (count - i), depth, rise), b.tone(col, 0.05), bevel=1)


def masonry(b, width, height, rows, columns, col, coverage=0.75, proud=0.005, corner=False):
    """Scatters individual proud stones over a wall face; `corner` draws only the quoins at both ends."""
    course = height / rows
    for row in range(rows):
        stagger = 0.5 if row % 2 else 0.0
        if corner:
            size = width / columns
            for s in (-1, 1):
                w = size * (1.0 if row % 2 else 0.6)
                _stone(b, s * (width / 2 - w / 2 + proud * 0.8), row * course, w, course, proud, col)
            continue
        for i in range(columns + 1):
            u0 = max(0.0, (i - stagger) / columns)
            u1 = min(1.0, (i + 1 - stagger) / columns)
            if u1 - u0 < 0.02 or b.rng.random() > coverage:
                continue
            _stone(b, ((u0 + u1) / 2 - 0.5) * width, row * course, (u1 - u0) * width, course, proud, col)


def _stone(b, x, z, width, height, proud, col):
    """Five-sided pillow stone: an inset front face over four chamfers."""
    tone = b.tone(col, 0.11)
    depth = proud * b.rng.uniform(0.75, 1.2)
    w, gap = width / 2 - 0.0012, 0.0012
    inset = min(width, height) * 0.16
    back = [(x + w, 0.0, z + gap), (x - w, 0.0, z + gap), (x - w, 0.0, z + height - gap), (x + w, 0.0, z + height - gap)]
    front = [(x + w - inset, depth, z + gap + inset), (x - w + inset, depth, z + gap + inset),
             (x - w + inset, depth, z + height - gap - inset), (x + w - inset, depth, z + height - gap - inset)]
    b.face(front, tone)
    for i, light in enumerate((0.72, 0.9, 1.1, 0.9)):
        j = (i + 1) % 4
        b.face((back[i], back[j], front[j], front[i]), shade(tone, light))


def stone_block(b, width, depth, height, col, rows=3, density=22.0, coverage=0.75, corner=False):
    """Stone body centered on the frame with masonry on its four faces."""
    b.box((0.0, 0.0, 0.0), (width, depth, height), shade(col, 0.86), bevel=0)
    for k in range(4):
        span, reach = (width, depth) if k % 2 == 0 else (depth, width)
        with wall(b, k * math.pi / 2, reach / 2):
            masonry(b, span, height, rows, max(2, round(span * density)), col, coverage, corner=corner)


def timber_frame(b, width, height, braces=True, posts=2, col=None):
    """Exposed framing on a plaster wall: sill, plate, studs and diagonal braces."""
    col = col or color("wood_dark")
    t = 0.011
    for z in (0.0, height - t):
        b.box((0.0, 0.001, z), (width + 0.006, 0.008, t), b.tone(col), bevel=0)
    for i in range(posts):
        x = (i / (posts - 1) - 0.5) * (width - t)
        b.box((x, 0.001, 0.0), (t, 0.009, height), b.tone(col), bevel=0)
    if braces:
        for s in (-1, 1):
            b.beam((s * (width / 2 - t), 0.002, height * 0.52), (s * (width / 2 - height * 0.46), 0.002, t * 0.5),
                   0.006, 0.008, b.tone(col), up=(1.0, 0.0, 0.0))


def gable_roof(b, width, depth, height, col=ROOF, overhang=0.022, rows=5, density=34.0, accent=True, gable=None,
               timber=None, ridge=True):
    """Shingled gable roof with its ridge along X, barge boards, and a framed gable; z = 0 is the wall top."""
    timber = timber or color("wood_dark")
    w = width / 2 + overhang
    slope = height / (depth / 2)
    d = depth / 2 + overhang
    low = -overhang * slope
    # soffit and gable infill
    inner = 0.004
    for s in (-1, 1):
        end = [(-w, s * d, low - inner), (w, s * d, low - inner), (w, 0.0, height - inner), (-w, 0.0, height - inner)]
        b.face(end if s > 0 else list(reversed(end)), shade(timber, 0.7))
        face = [(s * width / 2, -depth / 2, 0.0), (s * width / 2, depth / 2, 0.0), (s * width / 2, 0.0, height)]
        b.face(face if s > 0 else list(reversed(face)), gable or color("plaster"))
        a, c = (s * -w, s * -d, low), (s * w, s * -d, low)
        b.shingles(a, c, (s * w, 0.0, height), (s * -w, 0.0, height), rows, round(width * density), col, accent=accent)
        for side in (-1, 1):
            b.beam((s * w, side * d, low + 0.001), (s * w, 0.0, height + 0.001), 0.009, 0.018, b.tone(timber))
        b.beam((-w, s * d, low - 0.002), (w, s * d, low - 0.002), 0.008, 0.012, b.tone(timber))
    if ridge:
        count = max(4, round(width * density * 0.55))
        for i in range(count):
            x0 = -w + 2 * w * i / count
            x1 = -w + 2 * w * (i + 1) / count
            b.rod((x0, 0.0, height + 0.003), (x1 + 0.003, 0.0, height + 0.003), 0.0085, b.tone(shade(col, 1.08), 0.05),
                  segments=6, radius_end=0.0105, accent=accent)


def hip_roof(b, width, depth, height, col=ROOF, overhang=0.016, rows=5, density=34.0, ridge=0.0, accent=True,
             trim=None, finial=True):
    """Hipped (or pyramidal, ridge = 0) shingled roof along X; z = 0 is the wall top."""
    trim = trim or color("wood_dark")
    w, d = width / 2 + overhang, depth / 2 + overhang
    corners = [(-w, -d, 0.0), (w, -d, 0.0), (w, d, 0.0), (-w, d, 0.0)]
    left, right = (-ridge / 2, 0.0, height), (ridge / 2, 0.0, height)
    b.box((0.0, 0.0, -0.012), (2 * w, 2 * d, 0.011), trim, bevel=0)
    tops = [(left, right), (right, right), (right, left), (left, left)]
    for i in range(4):
        a, c = corners[i], corners[(i + 1) % 4]
        top_a, top_b = tops[i]
        columns = max(2, round((Vector(c) - Vector(a)).length * density))
        b.shingles(a, c, top_b, top_a, rows, columns, col, accent=accent)
        b.rod(a, tops[i][0], 0.0055, shade(col, 1.06), segments=4, accent=accent)
    if ridge > 0.0:
        b.rod(left, right, 0.008, shade(col, 1.08), segments=6, accent=accent)
    if finial:
        for x in sorted({left[0], right[0]}):
            spire(b, (x, 0.0, height), 0.9)


def spire(b, location, scale=1.0):
    """Gilded roof finial."""
    b.lathe(location, [(0.008 * scale, 0.0), (0.004 * scale, 0.008 * scale), (0.0095 * scale, 0.017 * scale),
                       (0.004 * scale, 0.026 * scale), (0.0, 0.043 * scale)], color("gold"), segments=6)


def cone_roof(b, radius, height, col=ROOF, sides=8, rows=5, accent=True, finial=True):
    """Shingled conical tower roof with a slight bell-cast flare."""
    flare = (radius * 0.72, height * 0.2)
    for k in range(sides):
        a0, a1 = math.tau * k / sides, math.tau * (k + 1) / sides
        low = [(math.cos(a) * radius, math.sin(a) * radius, 0.0) for a in (a0, a1)]
        mid = [(math.cos(a) * flare[0], math.sin(a) * flare[0], flare[1]) for a in (a0, a1)]
        b.shingles(low[0], low[1], mid[1], mid[0], 1, 3, col, accent=accent)
        b.shingles(mid[0], mid[1], (0.0, 0.0, height), (0.0, 0.0, height), rows - 1, 2, col, accent=accent)
    b.face([(math.cos(-math.tau * k / sides) * radius, math.sin(-math.tau * k / sides) * radius, 0.0)
            for k in range(sides)], color("wood_dark"))
    if finial:
        spire(b, (0.0, 0.0, height - 0.004), 1.0)


def chimney(b, location, height, width=0.03):
    with b.at(location):
        stone_block(b, width, width * 0.9, height, color("stone"), rows=max(3, round(height / 0.018)), density=70,
                    coverage=0.9)
        b.box((0.0, 0.0, height), (width + 0.012, width * 0.9 + 0.012, 0.009), color("stone_dark"), bevel=1)
        b.cylinder((0.0, 0.0, height + 0.009), width * 0.28, 0.014, color("clay"), segments=6, top=(0.1, 0.08, 0.08))


def barrel(b, location, radius=0.018, height=0.04, open_top=None):
    b.lathe(location, [(radius * 0.84, 0.0), (radius, height * 0.3), (radius, height * 0.7), (radius * 0.84, height)],
            [lambda k: b.tone(color("wood"), 0.12)] * 3, segments=9, cap_end=open_top or color("wood_dark"))
    for z in (0.2, 0.74):
        b.lathe(location, [(radius * 0.99, height * z), (radius * 1.05, height * (z + 0.02)),
                           (radius * 1.05, height * (z + 0.1)), (radius * 0.99, height * (z + 0.12))],
                color("iron"), segments=9)


def crate(b, location, size=0.04, rotation_z=0.0, col=None):
    col = col or color("wood")
    with b.at(location, rotation_z):
        b.box((0.0, 0.0, 0.0), (size * 0.92,) * 3, shade(col, 0.8), bevel=0)
        t = size * 0.16
        for sx in (-1, 1):
            for sy in (-1, 1):
                b.box((sx * (size - t) / 2, sy * (size - t) / 2, 0.0), (t, t, size), b.tone(col), bevel=0)
        for z in (0.0, size - t):
            for s in (-1, 1):
                b.box((0.0, s * (size - t) / 2, z), (size - t, t, t), b.tone(col), bevel=0)
                b.box((s * (size - t) / 2, 0.0, z), (t, size - t, t), b.tone(col), bevel=0)


def sack(b, location, size=0.02, col=None):
    col = col or color("rope")
    b.lathe(location, [(size * 0.8, 0.0), (size, size * 0.5), (size * 0.75, size * 1.2), (size * 0.25, size * 1.55),
                       (size * 0.5, size * 1.9)], col, segments=7, wobble=lambda a, i: 1 + 0.08 * math.sin(3 * a + i),
            cap_end=shade(col, 0.8), rotation_z=b.rng.uniform(0, 1))


def lantern(b, location, height=0.075):
    """Post lantern; the warm pane reads as a light even without emission."""
    x, y, z = location
    b.rod((x, y, z), (x, y, z + height), 0.0045, color("wood_dark"), segments=5)
    b.beam((x, y, z + height), (x + 0.02, y, z + height), 0.006, 0.006, color("wood_dark"))
    b.box((x + 0.018, y, z + height - 0.024), (0.013, 0.013, 0.016), color("glass_warm"), bevel=0)
    b.cone((x + 0.018, y, z + height - 0.009), 0.012, 0.009, color("iron"), segments=4, rotation_z=math.pi / 4)


def log(b, start, end, radius, col=None, segments=7):
    """Barked log with pale sawn ends."""
    bark = col or color("trunk")
    start, end = Vector(start), Vector(end)
    b.rod(start, end, radius, lambda k: b.tone(bark, 0.12), segments=segments, cap=shade(bark, 0.8))
    axis = (end - start).normalized() * 0.0006
    for p, q in ((start - axis, start), (end, end + axis)):
        b.rod(p, q, radius * 0.76, color("wood"), segments=segments, cap=mix(color("wood"), color("hay"), 0.45))


def pennant(b, location, length=0.06, height=0.032, col=ROOF, accent=True, waves=3):
    """Swallow-tailed flag flying along +X, built as a thin closed ribbon so both sides render."""
    x, y, z = location
    points = []
    for i in range(waves + 1):
        t = i / waves
        points.append((x + length * t, y + math.sin(t * 5.0) * 0.007, z + math.sin(t * 4.0) * 0.004, 1.0 - 0.18 * t))
    for i in range(waves):
        (x0, y0, z0, h0), (x1, y1, z1, h1) = points[i], points[i + 1]
        tone = shade(col, 1.0 if i % 2 else 0.88)
        a0, a1 = (x0, y0, z0 - height * h0 / 2), (x0, y0, z0 + height * h0 / 2)
        b0, b1 = (x1, y1, z1 - height * h1 / 2), (x1, y1, z1 + height * h1 / 2)
        if i == waves - 1:
            notch = (x0 + (x1 - x0) * 0.35, (y0 + y1) / 2, z1)
            faces = [(a0, b0, notch), (a0, notch, a1), (a1, notch, b1)]
        else:
            faces = [(a0, b0, b1, a1)]
        for points_ in faces:
            b.face(points_, tone, accent)
            b.face([(px, py + 0.0004, pz) for px, py, pz in reversed(points_)], tone, accent)
