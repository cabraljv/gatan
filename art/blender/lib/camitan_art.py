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

import bmesh
import bpy
from mathutils import Matrix, Vector

TILE_TOP = 0.12
TILE_BOTTOM = -0.3
TILE_RADIUS = 0.975


def srgb_to_linear(channel):
    return channel / 12.92 if channel <= 0.04045 else ((channel + 0.055) / 1.055) ** 2.4


def hex_color(value):
    value = value.lstrip("#")
    return tuple(int(value[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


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
    "field_soil": hex_color("b98a4a"),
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
    "accent": hex_color("d0d0d0"),
}

ACCENT_PREVIEW = hex_color("c8463c")


def color(name):
    return PALETTE[name]


class MeshBuilder:
    """Accumulates colored primitives into one bmesh."""

    def __init__(self, seed):
        self.bm = bmesh.new()
        self.layer = self.bm.loops.layers.float_color.new("Col")
        self.rng = random.Random(seed)

    # -- painting ---------------------------------------------------------
    def _paint(self, start, col, top=None, accent=False, accent_top=None):
        self.bm.faces.ensure_lookup_table()
        for face in self.bm.faces[start:]:
            face.normal_update()
            is_top = face.normal.z > 0.7
            use = top if (top is not None and is_top) else col
            alpha = 0.0 if (accent if not is_top or accent_top is None else accent_top) else 1.0
            linear = tuple(srgb_to_linear(c) for c in use) + (alpha,)
            for loop in face.loops:
                loop[self.layer] = linear

    def _start(self):
        self.bm.faces.ensure_lookup_table()
        return len(self.bm.faces)

    @staticmethod
    def _matrix(location, rotation_z=0.0, scale=(1.0, 1.0, 1.0), tilt=(0.0, 0.0)):
        return (Matrix.Translation(Vector(location))
                @ Matrix.Rotation(rotation_z, 4, "Z")
                @ Matrix.Rotation(tilt[0], 4, "X")
                @ Matrix.Rotation(tilt[1], 4, "Y")
                @ Matrix.Diagonal(Vector((scale[0], scale[1], scale[2], 1.0))))

    # -- primitives ---------------------------------------------------------
    def box(self, location, size, col, rotation_z=0.0, top=None, accent=False, accent_top=None, tilt=(0.0, 0.0)):
        """Axis-aligned box whose base is centered on location."""
        start = self._start()
        loc = (location[0], location[1], location[2])
        matrix = self._matrix(loc, rotation_z, size, tilt) @ Matrix.Translation((0.0, 0.0, 0.5))
        bmesh.ops.create_cube(self.bm, size=1.0, matrix=matrix)
        self._paint(start, col, top, accent, accent_top)

    def cylinder(self, location, radius, height, col, segments=8, radius_top=None, top=None,
                 rotation_z=0.0, scale_xy=(1.0, 1.0), accent=False, accent_top=None, tilt=(0.0, 0.0)):
        """Cylinder or frustum standing on location."""
        start = self._start()
        radius_top = radius if radius_top is None else radius_top
        matrix = (self._matrix(location, rotation_z, (scale_xy[0], scale_xy[1], 1.0), tilt)
                  @ Matrix.Translation((0.0, 0.0, height * 0.5)))
        bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segments,
                              radius1=radius, radius2=max(radius_top, 0.0), depth=height, matrix=matrix)
        self._paint(start, col, top, accent, accent_top)

    def cone(self, location, radius, height, col, segments=8, rotation_z=0.0, accent=False, tilt=(0.0, 0.0)):
        self.cylinder(location, radius, height, col, segments=segments, radius_top=0.0,
                      rotation_z=rotation_z, accent=accent, tilt=tilt)

    def sphere(self, location, radius, col, subdivisions=1, scale=(1.0, 1.0, 1.0), rotation_z=0.0,
               jitter=0.0, accent=False):
        """Icosphere centered on location."""
        start = self._start()
        before = len(self.bm.verts)
        matrix = self._matrix(location, rotation_z, scale)
        bmesh.ops.create_icosphere(self.bm, subdivisions=subdivisions, radius=radius, matrix=matrix)
        if jitter > 0.0:
            self.bm.verts.ensure_lookup_table()
            for vert in self.bm.verts[before:]:
                vert.co += Vector((self.rng.uniform(-jitter, jitter), self.rng.uniform(-jitter, jitter),
                                   self.rng.uniform(-jitter, jitter)))
        self._paint(start, col, accent=accent)

    def gable_roof(self, location, width, depth, height, col, overhang=0.02, rotation_z=0.0, accent=True,
                   gable_col=None):
        """Triangular prism roof; ridge runs along local X, base centered on location."""
        start = self._start()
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
        for face in faces:
            self.bm.faces.new(face)
        self._paint(start, col, accent=accent)
        if gable_col is not None:
            self.bm.faces.ensure_lookup_table()
            for face in self.bm.faces[start + 2:start + 4]:
                linear = tuple(srgb_to_linear(c) for c in gable_col) + (1.0,)
                for loop in face.loops:
                    loop[self.layer] = linear

    def hex_tile(self, top_col, side_col, top_variation=0.06, rim_col=None, bumps=0.0):
        """Pointy-top hex slab with a subdivided, color-varied top surface."""
        start = self._start()
        rings = 3
        corners = [(math.cos(math.radians(30 + 60 * k)), math.sin(math.radians(30 + 60 * k))) for k in range(6)]
        grid = {}

        def vertex(ring, k, i):
            key = (ring, k, i) if ring else (0, 0, 0)
            if ring and i == ring:
                key = (ring, (k + 1) % 6, 0)
            if key in grid:
                return grid[key]
            r = TILE_RADIUS * ring / rings
            a = corners[key[1]]
            b = corners[(key[1] + 1) % 6]
            t = key[2] / ring if ring else 0.0
            x = (a[0] + (b[0] - a[0]) * t) * r
            y = (a[1] + (b[1] - a[1]) * t) * r
            z = TILE_TOP
            if 0 < ring < rings and bumps > 0.0:
                z += self.rng.uniform(0.0, bumps)
            grid[key] = self.bm.verts.new((x, y, z))
            return grid[key]

        top_faces = []
        for ring in range(1, rings + 1):
            for k in range(6):
                for i in range(ring):
                    outer_a = vertex(ring, k, i)
                    outer_b = vertex(ring, k, i + 1)
                    inner_a = vertex(ring - 1, k, i) if ring > 1 else vertex(0, 0, 0)
                    top_faces.append(self.bm.faces.new((inner_a, outer_a, outer_b)))
                    if i < ring - 1:
                        inner_b = vertex(ring - 1, k, i + 1)
                        top_faces.append(self.bm.faces.new((inner_a, outer_b, inner_b)))
        rim = [vertex(rings, k, i) for k in range(6) for i in range(rings)]
        lip = [self.bm.verts.new((v.co.x, v.co.y, TILE_TOP - 0.035)) for v in rim]
        bottom = [self.bm.verts.new((v.co.x * 0.94, v.co.y * 0.94, TILE_BOTTOM)) for v in rim]
        lip_faces = []
        side_faces = []
        count = len(rim)
        for i in range(count):
            j = (i + 1) % count
            lip_faces.append(self.bm.faces.new((rim[j], rim[i], lip[i], lip[j])))
            side_faces.append(self.bm.faces.new((lip[j], lip[i], bottom[i], bottom[j])))
        self.bm.faces.new(list(reversed(bottom)))
        self._paint(start, side_col)
        for face in top_faces + lip_faces:
            factor = 1.0 + self.rng.uniform(-top_variation, top_variation)
            linear = tuple(srgb_to_linear(c) for c in shade(top_col, factor)) + (1.0,)
            for loop in face.loops:
                loop[self.layer] = linear
        if rim_col is not None:
            for face in lip_faces:
                linear = tuple(srgb_to_linear(c) for c in rim_col) + (1.0,)
                for loop in face.loops:
                    loop[self.layer] = linear

    def ground_patch(self, location, radius, col, segments=7, height=0.006, scale_xy=(1.0, 1.0), rotation_z=0.0):
        self.cylinder(location, radius, height, col, segments=segments, scale_xy=scale_xy, rotation_z=rotation_z)

    def merge_mesh(self, mesh, matrix, col, accent=False):
        start = self._start()
        temp = bmesh.new()
        temp.from_mesh(mesh)
        bmesh.ops.transform(temp, matrix=matrix, verts=temp.verts)
        mapping = [self.bm.verts.new(v.co) for v in temp.verts]
        for face in temp.faces:
            try:
                self.bm.faces.new([mapping[v.index] for v in face.verts])
            except ValueError:
                pass
        temp.free()
        self._paint(start, col, accent=accent)

    # -- output -------------------------------------------------------------
    def to_object(self, name):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=0.0001)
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
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=path,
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
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
