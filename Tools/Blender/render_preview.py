"""Render the exported meshes and atlas with the game's orthographic tilt."""
import math
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / "Assets/_Project/Resources/Visuals"
OUT = HERE / "preview"
PALETTE = [(232,42,48), (45,94,231), (255,220,39), (49,173,73), (134,64,192)]


def tint(mat, rgb):
    def linear(c):
        v = c/255
        return v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (
        *map(linear, rgb), 1)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(ART / "Car.fbx"))
car, face = bpy.data.objects["Car"], bpy.data.objects["Face"]
assert face.parent == car and [s.name for s in car.material_slots] == ["Body", "Trim"]
assert (car.dimensions - Vector((.72, .80, .42))).length < .0001
assert set(len(p.vertices) for obj in (car, face) for p in obj.data.polygons) == {3}
body_mat = car.data.materials[0]
tint(body_mat, PALETTE[0])
face_mat = face.data.materials[0]
nodes = face_mat.node_tree.nodes
shader = nodes["Principled BSDF"]
texture = next(node for node in nodes if node.type == "TEX_IMAGE")
assert tuple(texture.image.size) == (320, 64)
face_mat.node_tree.links.new(texture.outputs["Alpha"], shader.inputs["Alpha"])
shader.inputs["Roughness"].default_value = .65

scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.render.image_settings.color_mode = "RGB"
scene.render.resolution_percentage = 100
scene.render.use_stamp = False
scene.view_settings.view_transform = "Standard"
scene.world = bpy.data.worlds.new("Studio")
scene.world.color = (.35, .35, .35)
bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -.002))
floor = bpy.data.materials.new("Studio floor")
floor.diffuse_color = (.79, .80, .80, 1)
bpy.context.object.data.materials.append(floor)


def sun(name, direction, energy, colour, angle):
    light = bpy.data.lights.new(name, "SUN")
    light.energy, light.color, light.angle = energy, colour, math.radians(angle)
    obj = bpy.data.objects.new(name, light)
    scene.collection.objects.link(obj)
    obj.rotation_euler = Vector(direction).to_track_quat("-Z", "Y").to_euler()


sun("Warm key", (.6, .8, -1.4), 2.7, (1, .95, .89), 18)
sun("Studio fill", (-.7, .6, -.8), 1.1, (.90, .94, 1), 30)
target = Vector((0, 0, .19))
tilt = math.radians(30)
offset = Vector((0, -math.sin(tilt), math.cos(tilt)))
bpy.ops.object.camera_add(location=target+offset*5)
camera = bpy.context.object
camera.rotation_euler = (-offset).to_track_quat("-Z", "Y").to_euler()
camera.data.type = "ORTHO"
scene.camera = camera
OUT.mkdir(exist_ok=True)


def render(name, width, height, scale):
    scene.render.resolution_x, scene.render.resolution_y = width, height
    camera.data.ortho_scale = scale
    scene.render.filepath = str(OUT / name)
    bpy.ops.render.render(write_still=True)


render("car_front.png", 512, 512, 1.02)
# A 50 px canvas at this framing gives a 35.3 px wide car.
thumbnail = bpy.data.images.load(str(OUT / "car_front.png"))
# Area-average every covered source pixel, including fractional edge pixels.
edges = np.linspace(0, 512, 51)
source = np.arange(512)
weights = np.maximum(0, np.minimum(edges[1:, None], source+1)
                     - np.maximum(edges[:-1, None], source)) / (512/50)
pixels = np.empty(512*512*4, dtype=np.float32)
thumbnail.pixels.foreach_get(pixels)
small = np.einsum("iy,yxc,jx->ijc", weights, pixels.reshape(512,512,4), weights,
                  optimize=True)
phone = bpy.data.images.new("Phone size", width=50, height=50, alpha=False)
phone.pixels.foreach_set(np.ascontiguousarray(small, dtype=np.float32).ravel())
phone.filepath_raw = str(OUT / "car_35px.png")
phone.file_format = "PNG"
phone.save()

car.location.x = -2*.91
for index, rgb in enumerate(PALETTE[1:], 1):
    copy = car.copy()
    scene.collection.objects.link(copy)
    copy.location.x = (index-2)*.91
    copy.material_slots[0].link = "OBJECT"
    copy.material_slots[0].material = body_mat.copy()
    tint(copy.material_slots[0].material, rgb)
    decal = face.copy()
    decal.data = face.data.copy()
    scene.collection.objects.link(decal)
    decal.parent = copy
    for uv in decal.data.uv_layers.active.data:
        uv.uv.x += index/5
render("faces_strip.png", 1600, 370, 4.68)
