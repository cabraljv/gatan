"""Shared helpers for Camitan art-as-code generators (ADR 0009).

Models are built with bmesh into a single mesh per asset. Every face carries a
vertex color (sRGB palette value written as linear floats); alpha 0 marks the
"accent" region that the runtime tints with a player or harbor color.

Conventions (Blender space, Z up, 1 unit = 1 Unity unit):
- Hex tiles are pointy-top with corner radius 1 and corners at 30 + 60k degrees.
- Tile tops sit at TILE_TOP; pieces have their pivot on the ground (z = 0).
"""
import math
import os
import random
import tempfile
import time

from contextlib import contextmanager

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

TILE_TOP = 0.12
TILE_BOTTOM = -0.3
TILE_RADIUS = 0.9975


def srgb_to_linear(channel):
    return channel / 12.92 if channel <= 0.04045 else ((channel + 0.055) / 1.055) ** 2.4


def hex_color(value):
    value = value.lstrip("#")
    return tuple(int(value[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def fbm(x, y, scale=1.0, seed=0.0):
    """Smooth deterministic noise in about [-1, 1] for painting and sculpting ground."""
    p = Vector((x * scale + seed * 17.3, y * scale - seed * 9.1, seed * 3.7))
    return noise.noise(p) + 0.5 * noise.noise(p * 2.1 + Vector((5.2, 1.3, 0.0)))


def smoothstep(lo, hi, value):
    t = max(0.0, min(1.0, (value - lo) / (hi - lo)))
    return t * t * (3.0 - 2.0 * t)


def shade(color, factor):
    return tuple(max(0.0, min(1.0, c * factor)) for c in color)


def mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


# sRGB palette shared by every generator.
PALETTE = {
    "grass": hex_color("7fb14a"),
    "grass_dark": hex_color("4f8a3a"),
    "forest_floor": hex_color("3f7a34"),
    "pasture": hex_color("9ccc5a"),
    "field_soil": hex_color("c4a552"),
    "wheat": hex_color("e9c24a"),
    "wheat_dark": hex_color("cf9c2e"),
    "clay": hex_color("c0643a"),
    "clay_dark": hex_color("8f4126"),
    "hill_ground": hex_color("b9875a"),
    "rock": hex_color("8b8f97"),
    "rock_dark": hex_color("5f636b"),
    "mountain_ground": hex_color("8e9a7c"),
    "snow": hex_color("f4f6f8"),
    "sand": hex_color("e8cf8f"),
    "sand_dark": hex_color("d2b06b"),
    "dirt": hex_color("7a5634"),
    "dirt_dark": hex_color("5a3d25"),
    "trunk": hex_color("6b4528"),
    "wood": hex_color("a8743f"),
    "wood_dark": hex_color("7b5230"),
    "leaf": hex_color("3e8f3a"),
    "leaf_light": hex_color("5fae45"),
    "pine": hex_color("2f6d3a"),
    "pine_light": hex_color("3f8546"),
    "wool": hex_color("f3efe2"),
    "sheep_face": hex_color("3a3230"),
    "plaster": hex_color("efe2c4"),
    "stone": hex_color("b3aa9a"),
    "stone_dark": hex_color("8a8174"),
    "door": hex_color("5b3a22"),
    "window": hex_color("3a4a5a"),
    "glass_warm": hex_color("ffcf6a"),
    "ore": hex_color("6f8fb3"),
    "ore_glint": hex_color("c9d8ea"),
    "cactus": hex_color("5c9a4a"),
    "parchment": hex_color("f1e3bf"),
    "ink": hex_color("3b2a1c"),
    "ink_red": hex_color("b3261e"),
    "cloak": hex_color("2c2a33"),
    "cloak_light": hex_color("45414f"),
    "eye": hex_color("ffd34d"),
    "flower_red": hex_color("e2574c"),
    "flower_yellow": hex_color("f2d14b"),
    "flower_white": hex_color("f5f2ea"),
    "hay": hex_color("e2bd5c"),
    "brass": hex_color("c9a24a"),
    "accent": hex_color("d0d0d0"),
    "moss": hex_color("6f9440"),
    "pine_tip": hex_color("6aa84f"),
    "leaf_dark": hex_color("2c6b33"),
    "leaf_gold": hex_color("c9b23c"),
    "birch": hex_color("e6e0d0"),
    "birch_leaf": hex_color("a3bf4a"),
    "path": hex_color("c2a26c"),
    "soil": hex_color("8a6238"),
    "sprout": hex_color("8db946"),
    "stubble": hex_color("d9bd72"),
    "clay_light": hex_color("dc8a58"),
    "clay_cream": hex_color("e6bd8c"),
    "brick": hex_color("b9512f"),
    "rock_light": hex_color("b4b6b8"),
    "rock_warm": hex_color("9a8f84"),
    "sandstone": hex_color("d99a5b"),
    "sandstone_dark": hex_color("b06f3f"),
    "sandstone_light": hex_color("efc48a"),
    "bone": hex_color("efe8d6"),
    "water": hex_color("3f9fb8"),
    "water_light": hex_color("8fd3dc"),
    "stone_light": hex_color("d2c9b6"),
    "slate": hex_color("5a5f6e"),
    "iron": hex_color("4a4d55"),
    "gold": hex_color("e8b83a"),
    "rope": hex_color("c7a86b"),
    "scarf": hex_color("a3262f"),
    "scarf_dark": hex_color("74182a"),
    "fur": hex_color("6d6a74"),
    "fur_dark": hex_color("4a4852"),
    "ear_pink": hex_color("d98a86"),
    "thatch": hex_color("c9a255"),
}

ACCENT_PREVIEW = hex_color("c8463c")


def color(name):
    return PALETTE[name]


def _rank(sequence, key):
    """Sorts a BMesh sequence by any comparable key (BMesh itself only accepts numbers)."""
    sequence.index_update()
    order = {item.index: rank for rank, item in enumerate(sorted(sequence, key=key))}
    sequence.sort(key=lambda item: order[item.index])
    sequence.index_update()


class MeshBuilder:
    """Accumulates colored primitives into one bmesh."""

    def __init__(self, seed):
        self.bm = bmesh.new()
        self.layer = self.bm.loops.layers.float_color.new("Col")
        self.rng = random.Random(seed)
        self.frame = Matrix.Identity(4)
        self.height = None

    # -- local frames ---------------------------------------------------------
    @contextmanager
    def at(self, location, rotation_z=0.0, tilt=(0.0, 0.0), scale=1.0):
        """Every primitive inside the block is placed relative to this frame."""
        previous = self.frame
        self.frame = previous @ self._local(location, rotation_z, (scale,) * 3, tilt)
        try:
            yield self
        finally:
            self.frame = previous

    def ground(self, p):
        """Point on the sculpted tile surface under p (tile space)."""
        lift = self.height(p[0], p[1]) if self.height else 0.0
        return Vector((p[0], p[1], TILE_TOP + lift))

    def tone(self, col, amount=0.06):
        """Palette color with a small random value shift, so repeated parts never look stamped."""
        return shade(col, 1.0 + self.rng.uniform(-amount, amount))

    # -- painting ---------------------------------------------------------
    def _paint(self, faces, col, top=None, accent=False, accent_top=None):
        for face in faces:
            face.normal_update()
            is_top = face.normal.z > 0.7
            use = top if (top is not None and is_top) else col
            alpha = 0.0 if (accent if not is_top or accent_top is None else accent_top) else 1.0
            self._fill(face, use, alpha)

    def _fill(self, face, col, alpha=1.0):
        linear = tuple(srgb_to_linear(c) for c in col) + (alpha,)
        for loop in face.loops:
            loop[self.layer] = linear

    def _matrix(self, location, rotation_z=0.0, scale=(1.0, 1.0, 1.0), tilt=(0.0, 0.0)):
        return self.frame @ self._local(location, rotation_z, scale, tilt)

    @staticmethod
    def _local(location, rotation_z=0.0, scale=(1.0, 1.0, 1.0), tilt=(0.0, 0.0)):
        return (Matrix.Translation(Vector(location))
                @ Matrix.Rotation(rotation_z, 4, "Z")
                @ Matrix.Rotation(tilt[0], 4, "X")
                @ Matrix.Rotation(tilt[1], 4, "Y")
                @ Matrix.Diagonal(Vector((scale[0], scale[1], scale[2], 1.0))))

    # -- primitives ---------------------------------------------------------
    def box(self, location, size, col, rotation_z=0.0, top=None, accent=False, accent_top=None, tilt=(0.0, 0.0),
            bevel=2):
        """Axis-aligned box whose base is centered on location; bevel=0 keeps tiny parts at 12 triangles."""
        matrix = self._matrix(location, rotation_z, size, tilt) @ Matrix.Translation((0.0, 0.0, 0.5))
        result = bmesh.ops.create_cube(self.bm, size=1.0, matrix=matrix)
        faces = self._faces(result)
        # Seed the original loops before bevel so replacement inset faces inherit color, too.
        self._paint(faces, col, top, accent, accent_top)
        if not bevel:
            return
        edges = dict.fromkeys(edge for face in faces for edge in face.edges)
        bevel = bmesh.ops.bevel(self.bm, geom=list(edges), offset=min(0.006, min(size) * 0.18),
                                segments=bevel, affect="EDGES", clamp_overlap=True)
        self._paint([f for f in faces if f.is_valid] + list(bevel["faces"]), col, top, accent, accent_top)

    def cylinder(self, location, radius, height, col, segments=8, radius_top=None, top=None,
                 rotation_z=0.0, scale_xy=(1.0, 1.0), accent=False, accent_top=None, tilt=(0.0, 0.0)):
        """Cylinder or frustum standing on location."""
        radius_top = radius if radius_top is None else radius_top
        matrix = (self._matrix(location, rotation_z, (scale_xy[0], scale_xy[1], 1.0), tilt)
                  @ Matrix.Translation((0.0, 0.0, height * 0.5)))
        result = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segments,
                                       radius1=radius, radius2=max(radius_top, 0.0), depth=height, matrix=matrix)
        self._paint(self._faces(result), col, top, accent, accent_top)

    def cone(self, location, radius, height, col, segments=8, rotation_z=0.0, accent=False, tilt=(0.0, 0.0)):
        self.cylinder(location, radius, height, col, segments=segments, radius_top=0.0,
                      rotation_z=rotation_z, accent=accent, tilt=tilt)

    def sphere(self, location, radius, col, subdivisions=1, scale=(1.0, 1.0, 1.0), rotation_z=0.0,
               jitter=0.0, accent=False):
        """Icosphere centered on location."""
        matrix = self._matrix(location, rotation_z, scale)
        result = bmesh.ops.create_icosphere(self.bm, subdivisions=subdivisions, radius=radius, matrix=matrix)
        if jitter > 0.0:
            for vert in result["verts"]:
                vert.co += Vector((self.rng.uniform(-jitter, jitter), self.rng.uniform(-jitter, jitter),
                                   self.rng.uniform(-jitter, jitter)))
        self._paint(self._faces(result), col, accent=accent)

    def gable_roof(self, location, width, depth, height, col, overhang=0.02, rotation_z=0.0, accent=True,
                   gable_col=None):
        """Triangular prism roof; ridge runs along local X, base centered on location."""
        w = width * 0.5 + overhang
        d = depth * 0.5 + overhang
        matrix = self._matrix(location, rotation_z)
        points = [(-w, -d, 0.0), (w, -d, 0.0), (w, d, 0.0), (-w, d, 0.0), (-w, 0.0, height), (w, 0.0, height)]
        verts = [self.bm.verts.new(matrix @ Vector(p)) for p in points]
        faces = [
            (verts[0], verts[1], verts[5], verts[4]),
            (verts[2], verts[3], verts[4], verts[5]),
            (verts[0], verts[4], verts[3]),
            (verts[1], verts[2], verts[5]),
            (verts[0], verts[3], verts[2], verts[1]),
        ]
        created = [self.bm.faces.new(face) for face in faces]
        self._paint(created, col, accent=accent)
        if gable_col is not None:
            for face in created[2:4]:
                self._fill(face, gable_col)

    # -- freeform geometry ----------------------------------------------------
    def face(self, points, col, accent=False):
        """One polygon, counter-clockwise when seen from outside."""
        face = self.bm.faces.new([self.bm.verts.new(self.frame @ Vector(p)) for p in points])
        self._fill(face, col, 0.0 if accent else 1.0)
        return face

    def leaf(self, points, col):
        """Thin polygon visible from both sides: fronds, reeds, cloth."""
        self.face(points, col)
        points = [Vector(p) for p in points]
        normal = (points[1] - points[0]).cross(points[2] - points[0]).normalized() * 0.0012
        self.face([p - normal for p in reversed(points)], shade(col, 0.82))

    def loft(self, rings, cols, accent=False, cap_start=None, cap_end=None, closed=True):
        """Skins consecutive rings of points. A list in cols paints band by band; entries may be functions of the segment index."""
        verts = [[self.bm.verts.new(self.frame @ Vector(p)) for p in ring] for ring in rings]
        count = len(rings[0])
        for level in range(len(rings) - 1):
            col = cols[level] if isinstance(cols, list) else cols
            for k in range(count if closed else count - 1):
                j = (k + 1) % count
                quad = (verts[level][k], verts[level][j], verts[level + 1][j], verts[level + 1][k])
                face = self.bm.faces.new(quad)
                self._fill(face, col(k) if callable(col) else col, 0.0 if accent else 1.0)
        if cap_start is not None:
            self._fill(self.bm.faces.new(list(reversed(verts[0]))), cap_start, 0.0 if accent else 1.0)
        if cap_end is not None:
            self._fill(self.bm.faces.new(verts[-1]), cap_end, 0.0 if accent else 1.0)

    def lathe(self, location, profile, cols, segments=12, wobble=None, accent=False, cap_start=None, cap_end=None,
              rotation_z=0.0):
        """Revolves (radius, z) pairs; wobble(angle, level) scales the radius for folds and irregular outlines."""
        rings = []
        for level, (radius, z) in enumerate(profile):
            ring = []
            for k in range(segments):
                angle = rotation_z + math.tau * k / segments
                r = max(radius, 0.0004) * (wobble(angle, level) if wobble else 1.0)
                ring.append(Vector(location) + Vector((math.cos(angle) * r, math.sin(angle) * r, z)))
            rings.append(ring)
        self.loft(rings, cols, accent=accent, cap_start=cap_start, cap_end=cap_end)

    def rod(self, start, end, radius, col, segments=5, radius_end=None, cap=None, accent=False):
        """Cylinder between two points: logs, ropes, poles, limbs."""
        self.tube([start, end], radius, col, segments, radius_end, cap, accent)

    def tube(self, points, radius, col, segments=5, radius_end=None, cap=None, accent=False):
        points = [Vector(p) for p in points]
        radius_end = radius if radius_end is None else radius_end
        rings = []
        for i, p in enumerate(points):
            axis = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            side = axis.cross(Vector((0.0, 0.0, 1.0)) if abs(axis.z) < 0.9 else Vector((0.0, 1.0, 0.0))).normalized()
            up = side.cross(axis)
            r = radius + (radius_end - radius) * i / (len(points) - 1)
            rings.append([p + (side * math.cos(math.tau * k / segments) - up * math.sin(math.tau * k / segments)) * r
                          for k in range(segments)])
        self.loft(rings, col, accent=accent, cap_start=cap or col, cap_end=cap or col)

    def beam(self, start, end, width, depth, col, accent=False, up=(0.0, 0.0, 1.0)):
        """Square timber between two points; width is horizontal, depth along `up`."""
        start, end = Vector(start), Vector(end)
        axis = (end - start).normalized()
        side = axis.cross(Vector(up)).normalized() * width * 0.5
        lift = side.cross(axis).normalized() * depth * 0.5
        rings = [[p - side + lift, p + side + lift, p + side - lift, p - side - lift] for p in (start, end)]
        self.loft(rings, col, accent=accent, cap_start=col, cap_end=col)

    def panel(self, outline, depth, col, y=0.0, accent=False, side=None):
        """Plate from an (x, z) outline, counter-clockwise from the front, facing local +Y."""
        front = [(-x, y + depth, z) for x, z in outline]
        back = [(-x, y, z) for x, z in outline]
        self.face(front, col, accent)
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            self.face((front[j], front[i], back[i], back[j]), side or col, accent)

    def prism(self, outline, z0, z1, col, top=None, accent=False):
        """Vertical extrusion of a counter-clockwise (x, y) outline."""
        low = [(x, y, z0) for x, y in outline]
        high = [(x, y, z1) for x, y in outline]
        self.face(high, top or col, accent)
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            self.face((low[i], low[j], high[j], high[i]), col, accent)

    def shingles(self, bottom_a, bottom_b, top_b, top_a, rows, columns, col, thickness=0.006, accent=True,
                 variation=0.075):
        """Covers a sloped quad (or triangle when top_a == top_b) with staggered, overlapping shingles."""
        a, c, d, e = (Vector(p) for p in (bottom_a, bottom_b, top_b, top_a))
        normal = (c - a).cross(e - a).normalized()

        def at(u, v):
            return (a.lerp(c, u)).lerp(e.lerp(d, u), v)

        self.face([a, c, d] if (d - e).length < 1e-5 else [a, c, d, e], shade(col, 0.6), accent)  # no see-through gaps
        for row in range(rows):
            v0, v1 = row / rows, (row + 1) / rows
            width = (at(1.0, v0) - at(0.0, v0)).length / max((c - a).length, 1e-6)
            count = max(1, round(columns * width))
            stagger = 0.5 if row % 2 else 0.0
            edges = [0.0] + [(k + stagger) / count for k in range(count + 1) if 0.0 < (k + stagger) / count < 1.0] + [1.0]
            for u0, u1 in zip(edges, edges[1:]):
                tone = self.tone(col, variation)
                raised = normal * thickness * self.rng.uniform(0.85, 1.2)
                p0, p1 = at(u0, v0) + raised, at(u1, v0) + raised
                q0, q1 = at(u0, v1) + normal * thickness * 0.15, at(u1, v1) + normal * thickness * 0.15
                if (q1 - q0).length < 1e-4:
                    self.face((p0, p1, q1), tone, accent)
                else:
                    self.face((p0, p1, q1, q0), tone, accent)
                self.face((at(u0, v0), at(u1, v0), p1, p0), shade(tone, 0.72), accent)

    def star_cone(self, location, radius, height, col, points=7, droop=0.0, rotation_z=0.0, tip=None, notch=0.68):
        """Scalloped cone whose spokes droop: one layer of conifer boughs, lighter on the outer tips."""
        origin = Vector(location)
        apex = origin + Vector((0.0, 0.0, height))
        ring = []
        for k in range(points * 2):
            angle = rotation_z + math.pi * k / points
            out = k % 2 == 0
            r = radius * (self.rng.uniform(0.9, 1.1) if out else notch)
            ring.append(origin + Vector((math.cos(angle) * r, math.sin(angle) * r, -droop if out else 0.0)))
        under = shade(col, 0.55)
        for k in range(points * 2):
            j = (k + 1) % (points * 2)
            mid_a, mid_b = apex.lerp(ring[k], 0.6), apex.lerp(ring[j], 0.6)
            face_tone = self.tone(col, 0.07)
            self.face((apex, mid_a, mid_b), face_tone)
            self.face((mid_a, ring[k], ring[j], mid_b), self.tone(tip or col, 0.07))
            self.face((origin, ring[j], ring[k]), under)

    def blob(self, location, radius, low, high, scale=(1.0, 1.0, 1.0), subdivisions=1, jitter=0.12, rotation_z=0.0):
        """Faceted foliage or wool lump graded from `low` underneath to `high` on top."""
        matrix = self._matrix(location, rotation_z, scale)
        result = bmesh.ops.create_icosphere(self.bm, subdivisions=subdivisions, radius=radius, matrix=matrix)
        for vert in result["verts"]:
            vert.co += Vector([self.rng.uniform(-jitter, jitter) * radius for _ in range(3)]) * self.frame.median_scale
        for face in self._faces(result):
            face.normal_update()
            self._fill(face, self.tone(mix(low, high, min(1.0, max(0.0, face.normal.z * 0.62 + 0.45))), 0.035))

    def boulder(self, location, size, col, scale=(1.0, 0.85, 0.65), points=13, top=None, rotation_z=0.0):
        """Angular rock: the convex hull of points on a squashed sphere, lit from above by its palette."""
        matrix = self._matrix(location, rotation_z, scale)
        verts = []
        for i in range(points):
            z = 1.0 - 2.0 * (i + 0.5) / points
            angle = i * 2.39996 + self.rng.uniform(-0.5, 0.5)
            r = math.sqrt(1.0 - z * z)
            p = Vector((math.cos(angle) * r, math.sin(angle) * r, z)) * size * self.rng.uniform(0.82, 1.08)
            verts.append(self.bm.verts.new(matrix @ p))
        hull = bmesh.ops.convex_hull(self.bm, input=verts, use_existing_faces=False)
        loose = [v for v in hull["geom_interior"] if isinstance(v, bmesh.types.BMVert)]
        for face in self._faces({"verts": [v for v in verts if v not in loose]}):
            face.normal_update()
            up = face.normal.z
            base = top if (top is not None and up > 0.62) else col
            self._fill(face, self.tone(shade(base, 0.86 + 0.2 * max(up, 0.0)), 0.05))
        bmesh.ops.delete(self.bm, geom=loose, context="VERTS")

    @staticmethod
    def _faces(result):
        """Faces touching the given verts in a stable order, so seeded colors stay reproducible."""
        seen = {}
        for vert in result["verts"]:
            for face in vert.link_faces:
                seen.setdefault(face, None)
        return list(seen)

    # -- tile slab --------------------------------------------------------------
    def hex_slab(self, paint, height, side_cols, lip_col, rings=12):
        """Pointy-top slab: a finely triangulated, painted and sculpted top over layered soil sides.

        paint(x, y, rng) returns a face color; height(x, y) returns the lift above TILE_TOP and must be 0 at
        the rim. side_cols lists the strata from the turf down.
        """
        self.height = height
        corners = [Vector((math.cos(math.radians(30 + 60 * k)), math.sin(math.radians(30 + 60 * k)))) for k in range(6)]
        grid = {}

        def vertex(ring, k, i):
            if ring == 0:
                key = (0, 0, 0)
            elif i == ring:
                key = (ring, (k + 1) % 6, 0)
            else:
                key = (ring, k, i)
            if key not in grid:
                r = TILE_RADIUS * key[0] / rings
                t = key[2] / key[0] if key[0] else 0.0
                p = corners[key[1]].lerp(corners[(key[1] + 1) % 6], t) * r
                if 0 < key[0] < rings:  # break up the regular lattice
                    p += Vector((self.rng.uniform(-1, 1), self.rng.uniform(-1, 1))) * 0.16 / rings
                lift = height(p.x, p.y) if key[0] < rings else 0.0
                grid[key] = self.bm.verts.new((p.x, p.y, TILE_TOP + lift))
            return grid[key]

        for ring in range(1, rings + 1):
            for k in range(6):
                for i in range(ring):
                    outer_a, outer_b = vertex(ring, k, i), vertex(ring, k, i + 1)
                    inner_a = vertex(ring - 1, k, i)
                    triangles = [(inner_a, outer_a, outer_b)]
                    if i < ring - 1:
                        triangles.append((inner_a, outer_b, vertex(ring - 1, k, i + 1)))
                    for triangle in triangles:
                        face = self.bm.faces.new(triangle)
                        center = face.calc_center_median()
                        self._fill(face, paint(center.x, center.y, self.rng))

        rim = [vertex(rings, k, i) for k in range(6) for i in range(rings)]
        count = len(rim)
        # Turf hangs unevenly over the strata; everything below is recessed so the outline stays exact.
        def ring_at(inset, depth, wave=0.0):
            return [self.bm.verts.new((v.co.x * inset, v.co.y * inset, depth + self.rng.uniform(-wave, wave)))
                    for v in rim]

        turf = ring_at(1.0, TILE_TOP - 0.034, 0.012)
        bands = [(turf, lip_col), ([self.bm.verts.new((v.co.x * 0.985, v.co.y * 0.985, v.co.z)) for v in turf],
                                   shade(side_cols[0], 0.6))]
        for index, col in enumerate(side_cols[:-1]):
            bands.append((ring_at(0.98 - 0.006 * index, 0.045 - 0.045 * index, 0.01), col))
        bands.append((ring_at(0.94, TILE_BOTTOM), side_cols[-1]))
        previous = rim
        for current, col in bands:
            for i in range(len(rim)):
                j = (i + 1) % len(rim)
                self._fill(self.bm.faces.new((previous[j], previous[i], current[i], current[j])), self.tone(col, 0.08))
            previous = current
        self._fill(self.bm.faces.new(list(reversed(previous))), side_cols[-1])

    def merge_mesh(self, mesh, matrix, col, accent=False):
        temp = bmesh.new()
        temp.from_mesh(mesh)
        bmesh.ops.transform(temp, matrix=matrix, verts=temp.verts)
        temp.verts.index_update()
        mapping = [self.bm.verts.new(self.frame @ v.co) for v in temp.verts]
        created = []
        for face in temp.faces:
            try:
                created.append(self.bm.faces.new([mapping[v.index] for v in face.verts]))
            except ValueError:
                pass
        temp.free()
        self._paint(created, col, accent=accent)

    # -- output -------------------------------------------------------------
    def to_object(self, name, scale=1.0):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=0.0001)
        if scale != 1.0:
            bmesh.ops.scale(self.bm, vec=(scale, scale, scale), verts=self.bm.verts)
        # Bevels allocate elements in memory order; a canonical order keeps regenerated FBX files identical.
        _rank(self.bm.verts, lambda v: tuple(round(c, 5) for c in v.co))
        _rank(self.bm.faces, lambda f: tuple(sorted(v.index for v in f.verts)))
        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def scatter(rng, count, r_min, r_max, min_dist, avoid=(), corner_clearance=0.32, attempts=400):
    """Rejection-samples points in an annulus, away from hex corners and given points."""
    corners = [Vector((math.cos(math.radians(30 + 60 * k)), math.sin(math.radians(30 + 60 * k)), 0.0))
               for k in range(6)]
    points = []
    for _ in range(attempts):
        if len(points) >= count:
            break
        angle = rng.uniform(0.0, math.tau)
        radius = math.sqrt(rng.uniform(r_min * r_min, r_max * r_max))
        p = Vector((math.cos(angle) * radius, math.sin(angle) * radius, 0.0))
        if any((p - c).length < corner_clearance for c in corners):
            continue
        if any((p - q).length < min_dist for q in points):
            continue
        if any((p - Vector((a[0], a[1], 0.0))).length < a[2] for a in avoid):
            continue
        points.append(p)
    return points


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_fbx(obj, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    # A dot-prefixed sibling stays on the same volume and is ignored by Unity's importer.
    handle, pending = tempfile.mkstemp(prefix=".camitan-", suffix=".fbx", dir=os.path.dirname(path))
    os.close(handle)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=pending,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="OFF",
        colors_type="SRGB",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
        use_metadata=False,
    )
    replace_file(pending, path)


def replace_file(pending, path):
    """Publish a complete asset, allowing Windows preview/import handles to close."""
    for attempt in range(30):
        try:
            os.replace(pending, path)
            return
        except PermissionError:
            if attempt == 29:
                raise
            time.sleep(0.1)


def match_unity_normals(obj, angle_degrees=35.0):
    """Shade like the Unity import contract (normals calculated at 35 degrees), for truthful review renders."""
    obj.data.shade_smooth()
    obj.data.set_sharp_from_angle(angle=math.radians(angle_degrees))


def preview_material():
    material = bpy.data.materials.get("CamitanPreview")
    if material:
        return material
    material = bpy.data.materials.new("CamitanPreview")
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    bsdf = nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.85
    attr = nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Col"
    accent = nodes.new("ShaderNodeMix")
    accent.data_type = "RGBA"
    accent.blend_type = "MULTIPLY"
    accent.inputs["B"].default_value = tuple(srgb_to_linear(c) * 2.2 for c in ACCENT_PREVIEW) + (1.0,)
    invert = nodes.new("ShaderNodeMath")
    invert.operation = "SUBTRACT"
    invert.inputs[0].default_value = 1.0
    links.new(attr.outputs["Alpha"], invert.inputs[1])
    links.new(invert.outputs[0], accent.inputs["Factor"])
    links.new(attr.outputs["Color"], accent.inputs["A"])
    links.new(accent.outputs["Result"], bsdf.inputs["Base Color"])
    material.use_backface_culling = True  # Camitan/ToonLit culls back faces, so reviews must show flipped ones as holes
    return material


def setup_render(resolution=512):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = resolution
    scene.render.resolution_y = resolution
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = False
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.use_nodes = True
    background = scene.world.node_tree.nodes["Background"]
    background.inputs["Color"].default_value = (0.32, 0.42, 0.52, 1.0)
    background.inputs["Strength"].default_value = 0.9
    scene.view_settings.view_transform = "AgX"
    sun_data = bpy.data.lights.new("Key", type="SUN")
    sun_data.energy = 3.2
    sun_data.color = (1.0, 0.93, 0.82)
    sun_data.angle = math.radians(8)
    sun = bpy.data.objects.new("Key", sun_data)
    sun.rotation_euler = (math.radians(50), 0.0, math.radians(35))
    scene.collection.objects.link(sun)
    camera_data = bpy.data.cameras.new("Camera")
    camera_data.type = "ORTHO"
    camera = bpy.data.objects.new("Camera", camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    return camera


def frame_camera(camera, objects, yaw_degrees=-35.0, pitch_degrees=38.0, margin=1.15):
    points = [obj.matrix_world @ Vector(corner) for obj in objects for corner in obj.bound_box]
    lo = Vector((min(p.x for p in points), min(p.y for p in points), min(p.z for p in points)))
    hi = Vector((max(p.x for p in points), max(p.y for p in points), max(p.z for p in points)))
    center = (lo + hi) * 0.5
    size = max((hi - lo).length, 0.2)
    yaw = math.radians(yaw_degrees)
    pitch = math.radians(pitch_degrees)
    direction = Vector((math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch)))
    camera.location = center + direction * size * 3.0
    camera.rotation_euler = (center - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = size * margin
    camera.data.clip_end = size * 10.0


def render(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    # Write a fresh file first; image previewers may still hold the previous PNG open.
    pending = path + ".pending.png"
    bpy.context.scene.render.filepath = pending
    bpy.ops.render.render(write_still=True)
    replace_file(pending, path)
