"""Build the metre-scale toy in footprint coordinates, with the nose at -Y."""
import datetime
import hashlib
import math
from functools import partial
from pathlib import Path
from unittest.mock import patch

import bpy
from io_scene_fbx import export_fbx_bin, fbx_utils

ART = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/Visuals"
ATLAS = ART / "CarFaces.png"
OUTPUT = ART / "Car.fbx"


def material(name, colour):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*colour, 1)
    shader = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
    if shader is None:
        mat.use_nodes = True
        shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = mat.diffuse_color
    shader.inputs["Roughness"].default_value = 0.46
    return mat


def rounded_ring(width, front, back, z, radius):
    points = []
    for x, y, start in [(width/2-radius, front+radius, -90),
                        (width/2-radius, back-radius, 0),
                        (-width/2+radius, back-radius, 90),
                        (-width/2+radius, front+radius, 180)]:
        for offset in (0, 30, 60, 90):
            angle = math.radians(start + offset)
            points.append((x + radius*math.cos(angle), y + radius*math.sin(angle), z))
    return points


def object_from_mesh(name, vertices, polygons):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], polygons)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    vertices, polygons, materials = [], [], []

    def loft(rings, bands):
        # All rings wind anticlockwise about their extrusion axis.
        start, n = len(vertices), len(rings[0])
        vertices.extend(v for ring in rings for v in ring)
        polygons.append(tuple(reversed(range(start, start+n))))
        materials.append(bands[0])
        for band, slot in enumerate(bands):
            for i in range(n):
                a = start + band*n + i
                b = start + band*n + (i+1) % n
                polygons.append((a, b, b+n, a+n))
                materials.append(slot)
        end = start + (len(rings)-1)*n
        polygons.append(tuple(range(end, end+n)))
        materials.append(bands[-1])

    def shell(sections, bands):
        loft([rounded_ring(*section) for section in sections], bands)

    # Rolled lower sill, sloping lamp panel, and wide uninterrupted bonnet.
    shell([(0.58, -.347, .342, .058, .080),
           (.666, -.388, .378, .094, .032),
           (.692, -.251, .375, .294, .040),
           (.653, -.240, .357, .310, .076),
           (.585, -.218, .326, .314, .070)], [0]*4)
    # A single wraparound band of glazing between the cowl and roof lip.
    shell([(.581, -.087, .317, .312, .070),
           (.572, -.082, .310, .322, .071),
           (.483, .025, .280, .397, .072),
           (.493, .019, .284, .404, .073),
           (.455, .035, .266, .420, .069)], [0, 1, 0, 0])
    for front, back in [(-.400, -.345), (.342, .400)]:
        shell([(.420, front+.008, back-.008, .060, .017),
               (.448, front, back, .074, .021),
               (.427, front+.005, back-.005, .094, .018)], [1, 1])
    for side in (-1, 1):
        for axle in (-.225, .224):
            rings = []
            for x, radius in [(.274, .096), (.285, .112), (.349, .112), (.360, .097)]:
                ring = []
                for i in range(8):
                    angle = math.tau*(i+.5)/8
                    ring.append((side*x, axle + side*radius*math.cos(angle),
                                 .112*math.cos(math.pi/8) + radius*math.sin(angle)))
                rings.append(ring)
            loft(rings, [1]*3)
    car = object_from_mesh("Car", vertices, polygons)
    car.data.materials.append(material("Body", (.8, .8, .8)))
    car.data.materials.append(material("Trim", (.036, .059, .082)))
    for poly, index in zip(car.data.polygons, materials):
        poly.material_index = index
        poly.use_smooth = True
    # Keep the broad stamped panels flat while softening their rolled edges.
    normals = car.modifiers.new("Panel normals", "WEIGHTED_NORMAL")
    normals.mode = "FACE_AREA_WITH_ANGLE"
    normals.weight = 40
    # Match the rake of the front panel, with a 2 mm forward offset for depth precision.
    points = []
    for x, z in [(-.311,.097), (.311,.097), (.311,.292), (-.311,.292)]:
        points.append((x, -.390 + (z-.094)*(.137/.200), z))
    face = object_from_mesh("Face", points, [(0, 1, 2, 3)])
    face.parent = car
    uv = face.data.uv_layers.new(name="UVMap")
    for loop, coord in zip(uv.data, [(0,0), (.2,0), (.2,1), (0,1)]):
        loop.uv = coord
    mat = material("Face", (1, 1, 1))
    face.data.materials.append(mat)
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(str(ATLAS))
    shader = mat.node_tree.nodes["Principled BSDF"]
    for output, input_name in [("Color", "Base Color"), ("Alpha", "Alpha")]:
        mat.node_tree.links.new(tex.outputs[output], shader.inputs[input_name])
    return car, face


if __name__ == "__main__":
    car, face = build()
    for obj in (car, face):
        obj.select_set(True)
        obj.data.calc_loop_triangles()
        print(obj.name, len(obj.data.loop_triangles), "triangles")
    bpy.context.view_layer.update()
    print("Dimensions (m):", tuple(round(x, 4) for x in car.dimensions))
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    # Pin the exporter's wall clock and salted Python ID hashes.
    header = partial(export_fbx_bin.fbx_header_elements, time=datetime.datetime(2026, 1, 1))
    def stable_hash(key):
        return int.from_bytes(hashlib.sha256(str(key).encode()).digest()[:7], "big")
    with patch.object(export_fbx_bin, "fbx_header_elements", header), \
         patch.object(fbx_utils, "hash", stable_hash, create=True):
        bpy.ops.export_scene.fbx(filepath=str(OUTPUT), use_selection=True,
            object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
            apply_scale_options="FBX_SCALE_ALL", use_triangles=True,
            bake_anim=False, path_mode="RELATIVE")
