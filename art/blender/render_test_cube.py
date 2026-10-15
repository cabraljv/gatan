"""Render a graybox test-cube turntable frame for pipeline smoke checks.

Run: blender --background --python art/blender/render_test_cube.py -- --output art/renders/test-cube-turntable.png
"""
import bpy
import math
import os
import sys
from mathutils import Vector


def output_path():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--output" in args:
        return os.path.abspath(args[args.index("--output") + 1])
    return os.path.abspath("art/renders/test-cube-turntable.png")


scene = bpy.context.scene
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)

bpy.ops.mesh.primitive_cube_add(size=1.5, location=(0.0, 0.0, 0.85))
cube = bpy.context.object
cube.name = "CamitanGrayboxTestCube"
bevel = cube.modifiers.new(name="SoftGrayboxEdges", type="BEVEL")
bevel.width = 0.08
bevel.segments = 2
cube.modifiers.new(name="WeightedCornerNormals", type="WEIGHTED_NORMAL")
material = bpy.data.materials.new("GrayboxMatte")
material.diffuse_color = (0.28, 0.52, 0.62, 1.0)
material.use_nodes = True
material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.28, 0.52, 0.62, 1.0)
cube.data.materials.append(material)

bpy.ops.mesh.primitive_plane_add(size=200, location=(0.0, 0.0, 0.0))
floor = bpy.context.object
floor.name = "Ground"
floor_mat = bpy.data.materials.new("GroundMatte")
floor_mat.diffuse_color = (0.12, 0.15, 0.18, 1.0)
floor_mat.use_nodes = True
floor_mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.15, 0.18, 1.0)
floor.data.materials.append(floor_mat)

bpy.ops.object.camera_add(location=(4.0, -4.0, 3.2))
camera = bpy.context.object
scene.camera = camera
camera.data.type = "ORTHO"
camera.data.ortho_scale = 4.2
bpy.ops.object.light_add(type="AREA", location=(0.0, -2.0, 5.0))
key = bpy.context.object
key.data.energy = 480
key.data.shape = "DISK"
key.data.size = 4.0

scene.render.engine = "BLENDER_EEVEE"
scene.render.resolution_x = 512
scene.render.resolution_y = 512
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.film_transparent = False
scene.world.color = (0.035, 0.045, 0.06)
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "Medium High Contrast"

# Aim the camera from the first turntable position at the cube's center.
camera.location = (4.0, -4.0, 3.2)
direction = Vector((0.0, 0.0, 0.7)) - camera.location
camera.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

path = output_path()
os.makedirs(os.path.dirname(path), exist_ok=True)
scene.render.filepath = path
bpy.ops.render.render(write_still=True)
print("Rendered graybox turntable frame: " + path)


