"""Dice: a rounded die with dimpled pips and baked, physically simulated throws.

The die is centered on its pivot (it tumbles about its center) and has its faces laid out so
opposite faces sum to 7: 1 = +Z, 6 = -Z, 2 = -Y, 5 = +Y, 3 = +X, 4 = -X.

Throws are simulated with a small deterministic rigid-body solver (rounded-cube corners against
the ground plane z = 0, sphere contact between the two dice), so every clip bounces, slides and
settles naturally. Each clip is canonicalized so face 1 ends up facing up; the presentation shows
any result by rotating the die mesh under the animated root with `result_rotation(value)`.
"""
import math
import random

import bmesh
import bpy
from mathutils import Quaternion, Vector

from camitan_art import MeshBuilder, color, hex_color, shade, srgb_to_linear

DIE_SIZE = 0.2
HALF = DIE_SIZE / 2
CORNER_RADIUS = 0.028
PIP_RADIUS = 0.019
PIP_DEPTH = 0.009
PIP_SPREAD = 0.048

BODY = hex_color("f4ead2")
PIP = hex_color("2b2420")
PIP_ONE = hex_color("b3261e")

FACE_NORMALS = {
    1: Vector((0, 0, 1)), 6: Vector((0, 0, -1)),
    2: Vector((0, -1, 0)), 5: Vector((0, 1, 0)),
    3: Vector((1, 0, 0)), 4: Vector((-1, 0, 0)),
}

PIP_LAYOUT = {
    1: [(0, 0)],
    2: [(-1, -1), (1, 1)],
    3: [(-1, -1), (0, 0), (1, 1)],
    4: [(-1, -1), (-1, 1), (1, -1), (1, 1)],
    5: [(-1, -1), (-1, 1), (0, 0), (1, -1), (1, 1)],
    6: [(-1, -1), (-1, 0), (-1, 1), (1, -1), (1, 0), (1, 1)],
}


def _face_axes(normal):
    """Two in-plane axes for a face, so pip patterns sit on the face."""
    u = Vector((0, 0, 1)) if abs(normal.z) < 0.5 else Vector((1, 0, 0))
    u = (u - normal * u.dot(normal)).normalized()
    return u, normal.cross(u)


def pip_centers():
    """(value, center on the face plane) for every pip."""
    centers = []
    for value, normal in FACE_NORMALS.items():
        u, v = _face_axes(normal)
        for a, b in PIP_LAYOUT[value]:
            centers.append((value, normal * HALF + u * a * PIP_SPREAD + v * b * PIP_SPREAD))
    return centers


def result_rotation(value):
    """Mesh rotation (under the animated root) that turns face `value` up at the end of a clip."""
    return FACE_NORMALS[value].rotation_difference(FACE_NORMALS[1])


def build_die(name="Die"):
    """Rounded ivory die with dimpled pips, one mesh with per-face sRGB vertex colors."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=DIE_SIZE)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=CORNER_RADIUS, segments=4, profile=0.5,
                    affect="EDGES", clamp_overlap=True)
    body = bpy.data.meshes.new(name)
    bm.to_mesh(body)
    bm.free()
    obj = bpy.data.objects.new(name, body)
    bpy.context.scene.collection.objects.link(obj)

    # Pip dimples: one cutter mesh of spheres sunk into the faces, subtracted with an exact boolean.
    sphere_radius = (PIP_RADIUS ** 2 + PIP_DEPTH ** 2) / (2 * PIP_DEPTH)
    cut = bmesh.new()
    for value, center in pip_centers():
        normal = FACE_NORMALS[value]
        sphere_center = center + normal * (sphere_radius - PIP_DEPTH)
        bmesh.ops.create_uvsphere(cut, u_segments=20, v_segments=10, radius=sphere_radius,
                                  matrix=_translation(sphere_center))
    cutter_mesh = bpy.data.meshes.new(name + "_Pips")
    cut.to_mesh(cutter_mesh)
    cut.free()
    cutter = bpy.data.objects.new(name + "_Pips", cutter_mesh)
    bpy.context.scene.collection.objects.link(cutter)
    modifier = obj.modifiers.new("Pips", "BOOLEAN")
    modifier.operation = "DIFFERENCE"
    modifier.solver = "EXACT"
    modifier.object = cutter
    depsgraph = bpy.context.evaluated_depsgraph_get()
    mesh = bpy.data.meshes.new_from_object(obj.evaluated_get(depsgraph))
    obj.modifiers.clear()
    obj.data = mesh
    bpy.data.meshes.remove(body)
    bpy.data.objects.remove(cutter)
    bpy.data.meshes.remove(cutter_mesh)
    mesh.name = name
    mesh.materials.clear()  # the boolean leaves an empty slot; models carry no materials (ADR 0016)
    # Match Unity's import (normals calculated at 35 degrees): round bevels, crisp faces and pips.
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(35))
    _paint(mesh)
    return obj


def _translation(vector):
    from mathutils import Matrix
    return Matrix.Translation(vector)


def _paint(mesh):
    centers = pip_centers()
    attribute = mesh.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    linear = {key: tuple(srgb_to_linear(c) for c in col) + (1.0,)
              for key, col in (("body", BODY), ("pip", PIP), ("one", PIP_ONE))}
    for polygon in mesh.polygons:
        center = polygon.center
        key = "body"
        for value, pip in centers:
            normal = FACE_NORMALS[value]
            # Dimple faces sit below the face plane, inside the pip's footprint.
            if (center - pip).length < PIP_RADIUS * 1.05 and (center - pip).dot(normal) < -0.00003:
                key = "one" if value == 1 else "pip"
                break
        for loop_index in polygon.loop_indices:
            attribute.data[loop_index].color = linear[key]


# Felt area the throws settle in (Blender axes, pivot on the felt): every die center stays inside
# x -0.44..1.30, y -0.41..0.54 while it is low enough to touch a rim.
TRAY_INNER = ((-0.65, 1.5), (-0.7, 0.7))
TRAY_RIM = 0.07
TRAY_RIM_HEIGHT = 0.08


def build_tray(name="DiceTray"):
    """Wooden dice tray with a green felt floor at z = 0 and a slab reaching down into the sea."""
    b = MeshBuilder(seed=707)
    (x0, x1), (y0, y1) = TRAY_INNER
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    length, width = x1 - x0, y1 - y0
    outer = (length + 2 * TRAY_RIM, width + 2 * TRAY_RIM)
    b.box((cx, cy, -0.3), (outer[0] + 0.04, outer[1] + 0.04, 0.26), color("wood_dark"), top=color("wood"))
    b.box((cx, cy, -0.04), (length, width, 0.04), hex_color("2f6b4a"))
    _felt_inlay(b, cx, cy, length, width)
    walnut, oak = color("wood_dark"), color("wood")
    for s in (-1, 1):
        b.box((cx, cy + s * (width + TRAY_RIM) / 2, -0.04), (outer[0], TRAY_RIM, TRAY_RIM_HEIGHT + 0.034), oak,
              top=shade(oak, 1.08))
        b.box((cx + s * (length + TRAY_RIM) / 2, cy, -0.04), (TRAY_RIM, width, TRAY_RIM_HEIGHT + 0.034), oak,
              top=shade(oak, 1.08))
        # Walnut stringing along the rail tops and fielded panels on the outer sides.
        b.box((cx, cy + s * (width + TRAY_RIM) / 2, TRAY_RIM_HEIGHT - 0.007), (length, 0.014, 0.003), walnut, bevel=0)
        b.box((cx + s * (length + TRAY_RIM) / 2, cy, TRAY_RIM_HEIGHT - 0.007), (0.014, width, 0.003), walnut, bevel=0)
        for i in range(4):
            x = cx + (i - 1.5) * length / 4
            b.box((x, cy + s * (outer[1] / 2 + 0.018), -0.24), (length / 4 - 0.07, 0.012, 0.15), b.tone(oak, 0.06), bevel=1)
        for i in range(2):
            y = cy + (i - 0.5) * width / 2
            b.box((cx + s * (outer[0] / 2 + 0.018), y, -0.24), (0.012, width / 2 - 0.08, 0.15), b.tone(oak, 0.06), bevel=1)
    brass = color("brass")
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = cx + sx * (length + TRAY_RIM) / 2, cy + sy * (width + TRAY_RIM) / 2
            for size, dx, dy in (((0.17, TRAY_RIM + 0.012), -0.045, 0.0), ((TRAY_RIM + 0.012, 0.17), 0.0, -0.045)):
                b.box((x + sx * dx, y + sy * dy, -0.03), (size[0], size[1], TRAY_RIM_HEIGHT + 0.029), brass, bevel=1)
            for dx, dy in ((-0.1, 0.0), (0.0, -0.1)):
                b.cylinder((x + sx * dx, y + sy * dy, TRAY_RIM_HEIGHT - 0.002), 0.009, 0.004, shade(brass, 0.7), segments=8)
            b.lathe((x, y, TRAY_RIM_HEIGHT - 0.003), [(0.036, 0.0), (0.034, 0.012), (0.02, 0.022), (0.0, 0.026)],
                    [shade(brass, 0.85), brass, shade(brass, 1.12)], segments=12)
    return b.to_object(name)


def _felt_inlay(b, cx, cy, length, width):
    """Tone-on-tone border and compass rose stitched into the felt, flat enough for dice to rest at z = 0."""
    dark, light, top = hex_color("28593f"), hex_color("3b7d58"), 0.0006
    for inset, col in ((0.05, light), (0.075, dark)):
        w, h = length - 2 * inset, width - 2 * inset
        for s in (-1, 1):
            b.box((cx, cy + s * h / 2, -0.002), (w, 0.007, 0.002 + top), col, bevel=0)
            b.box((cx + s * w / 2, cy, -0.002), (0.007, h, 0.002 + top), col, bevel=0)
    b.lathe((cx, cy, 0.0), [(0.3, 0.0), (0.3, top), (0.288, top), (0.288, 0.0)], light, segments=48)
    for k in range(8):
        angle = math.radians(45 * k)
        reach = 0.27 if k % 2 == 0 else 0.17
        tip = Vector((cx + math.cos(angle) * reach, cy + math.sin(angle) * reach, top))
        for s, col in ((-1, dark), (1, light)):
            side = angle + s * math.radians(22.5)
            waist = Vector((cx + math.cos(side) * 0.075, cy + math.sin(side) * 0.075, top))
            points = [Vector((cx, cy, top)), tip, waist] if s > 0 else [Vector((cx, cy, top)), waist, tip]
            b.face(points, col)


# -- simulation ---------------------------------------------------------------

FPS = 60
SUBSTEPS = 16
GRAVITY = 9.81
RESTITUTION = 0.38
BOUNCE_THRESHOLD = 0.35
FRICTION = 0.55
DICE_RESTITUTION = 0.45
MAX_SECONDS = 4.0
HOLD_FRAMES = 18

_CORNERS = [Vector((sx, sy, sz)) * (HALF - CORNER_RADIUS)
            for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
_INERTIA = DIE_SIZE ** 2 / 6.0  # solid cube, unit mass: isotropic inertia


class _Body:
    def __init__(self, position, orientation, velocity, spin):
        self.p = Vector(position)
        self.q = orientation.normalized()
        self.v = Vector(velocity)
        self.w = Vector(spin)
        self.asleep = False
        self.calm = 0
        self.impacts = 0
        self.turned = 0.0

    def contacts(self):
        result = []
        for corner in _CORNERS:
            center = self.q @ corner + self.p
            depth = CORNER_RADIUS - center.z
            if depth > 0.0:
                result.append((center - Vector((0, 0, CORNER_RADIUS)) - self.p, depth))
        return result


def _ground(body, dt):
    contacts = body.contacts()
    if not contacts:
        return 0
    up = Vector((0, 0, 1))
    if min((body.v + body.w.cross(r)).z for r, _ in contacts) < -0.6:
        body.impacts += 1
    state = []
    for r, depth in contacts:
        vn = (body.v + body.w.cross(r)).z
        target = -RESTITUTION * vn if vn < -BOUNCE_THRESHOLD else 0.0
        state.append([r, target, 0.0, Vector((0, 0, 0))])
    for _ in range(6):
        for item in state:
            r, target, normal_sum, tangent_sum = item
            velocity = body.v + body.w.cross(r)
            rn = r.cross(up)
            k = 1.0 + rn.length_squared / _INERTIA
            impulse = (target - velocity.z) / k
            new_sum = max(normal_sum + impulse, 0.0)
            impulse = new_sum - normal_sum
            item[2] = new_sum
            body.v += up * impulse
            body.w += rn * (impulse / _INERTIA)
            # Coulomb friction along the sliding direction.
            velocity = body.v + body.w.cross(r)
            tangent = Vector((velocity.x, velocity.y, 0.0))
            speed = tangent.length
            if speed < 1e-6:
                continue
            direction = tangent / speed
            rt = r.cross(direction)
            k = 1.0 + rt.length_squared / _INERTIA
            wanted = tangent_sum - direction * (speed / k)
            limit = FRICTION * new_sum
            if wanted.length > limit:
                wanted = wanted.normalized() * limit
            applied = wanted - tangent_sum
            item[3] = wanted
            body.v += applied
            body.w += r.cross(applied) / _INERTIA
    body.p.z += max(depth for _, depth in contacts) * 0.6
    # Rolling resistance: a resting die loses spin while it touches the table.
    body.w *= max(0.0, 1.0 - 3.0 * dt * len(contacts) / 4.0)
    return len(contacts)


def _dice_contact(a, b):
    radius = HALF * 1.12
    delta = b.p - a.p
    distance = delta.length
    if distance >= 2 * radius or distance < 1e-6:
        return False
    normal = delta / distance
    approach = (b.v - a.v).dot(normal)
    if approach < 0.0:
        impulse = -(1.0 + DICE_RESTITUTION) * approach / 2.0
        a.v -= normal * impulse
        b.v += normal * impulse
        # A glancing knock also spins both dice.
        tangent = (b.v - a.v) - normal * (b.v - a.v).dot(normal)
        a.w += normal.cross(tangent) * 4.0
        b.w -= normal.cross(tangent) * 4.0
    push = (2 * radius - distance) * 0.5
    a.p -= normal * push
    b.p += normal * push
    return True


def _step(bodies, dt):
    for body in bodies:
        if body.asleep:
            continue
        body.v.z -= GRAVITY * dt
        body.v *= 1.0 - 0.05 * dt
        body.p += body.v * dt
        angle = body.w.length * dt
        if angle > 1e-9:
            body.q = (Quaternion(body.w.normalized(), angle) @ body.q).normalized()
            body.turned += angle
    for i in range(len(bodies)):
        for j in range(i + 1, len(bodies)):
            if _dice_contact(bodies[i], bodies[j]):
                for body in (bodies[i], bodies[j]):
                    body.asleep = False
    for body in bodies:
        if body.asleep:
            continue
        touching = _ground(body, dt)
        flat = max((body.q @ n).z for n in FACE_NORMALS.values()) > 0.998
        if touching and flat and body.v.length < 0.03 and body.w.length < 0.4:
            body.calm += 1
        else:
            body.calm = 0
        if body.calm > SUBSTEPS * 8:
            body.asleep = True
            body.v = Vector((0, 0, 0))
            body.w = Vector((0, 0, 0))


def _flat(q):
    """Snap a resting orientation exactly onto its lowest face; returns (orientation, up face)."""
    value = max(FACE_NORMALS, key=lambda v: (q @ FACE_NORMALS[v]).z)
    tilt = (q @ FACE_NORMALS[value]).rotation_difference(Vector((0, 0, 1)))
    return (tilt @ q).normalized(), value


def simulate_throw(seed):
    """Simulates two dice thrown along +X from the left; returns per-die frame lists or None."""
    rng = random.Random(seed)
    bodies = []
    for lane in (1, -1):
        position = (-1.05 + rng.uniform(-0.05, 0.05), lane * 0.11 + rng.uniform(-0.03, 0.03),
                    0.42 + rng.uniform(-0.05, 0.08))
        orientation = Quaternion((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1)))
        velocity = (rng.uniform(2.0, 2.5), rng.uniform(-0.25, 0.25) - lane * 0.08, rng.uniform(0.6, 1.3))
        spin = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))).normalized() * rng.uniform(12, 22)
        bodies.append(_Body(position, orientation, velocity, spin))
    frames = [[] for _ in bodies]
    dt = 1.0 / (FPS * SUBSTEPS)
    total = int(MAX_SECONDS * FPS)
    for frame in range(total):
        for index, body in enumerate(bodies):
            frames[index].append((body.p.copy(), body.q.copy()))
        if all(body.asleep for body in bodies):
            break
        for _ in range(SUBSTEPS):
            _step(bodies, dt)
    else:
        return None
    results = []
    for index, body in enumerate(bodies):
        settled, value = _flat(body.q)
        rest = Vector((body.p.x, body.p.y, HALF))
        # Ease the last few frames onto the exact resting pose so the snap is invisible.
        track = frames[index]
        last = len(track) - 1
        for k in range(6):
            p, q = track[last - 5 + k]
            t = (k + 1) / 6
            track[last - 5 + k] = (p.lerp(rest, t), q.slerp(settled, t))
        track.extend([(rest.copy(), settled.copy())] * HOLD_FRAMES)
        results.append({"frames": track, "landed": value, "impacts": body.impacts, "turned": body.turned})
    return results


def is_good_throw(dice):
    if dice is None:
        return False
    ends = [die["frames"][-1][0] for die in dice]
    seconds = len(dice[0]["frames"]) / FPS
    return (1.4 <= seconds <= 3.0
            and all(0.1 < end.x < 1.3 and abs(end.y) < 0.55 for end in ends)
            and (ends[0] - ends[1]).length > DIE_SIZE * 1.6
            and all(die["impacts"] >= 2 and die["turned"] > 4 * math.pi for die in dice))


def canonical(die):
    """Re-orients the die's body frame so face 1 ends up; every other value is a mesh rotation."""
    correction = FACE_NORMALS[1].rotation_difference(FACE_NORMALS[die["landed"]])
    return [(p, q @ correction) for p, q in die["frames"]]


def find_throws(count, first_seed=1000, attempts=400):
    throws = []
    seed = first_seed
    while len(throws) < count and seed < first_seed + attempts:
        dice = simulate_throw(seed)
        if is_good_throw(dice):
            throws.append((seed, [canonical(die) for die in dice]))
        seed += 1
    return throws
