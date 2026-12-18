"""
Renders every animation of the mage model to numbered PNG frames, for quick previews.

    blender --background --factory-startup --python Tools/Blender/render_animations.py -- OUT_DIR [--samples N] [--size WxH]

Builds the model with build_mage.py in memory (nothing is exported or saved) and writes
OUT_DIR/<Action>/0000.png ... Join them into a video with ffmpeg, for example:

    ffmpeg -framerate 30 -i OUT_DIR/Run/%04d.png -c:v libx264 -pix_fmt yuv420p run.mp4
"""

import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_mage as mage  # noqa: E402


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not argv:
        raise SystemExit("Usage: ... render_animations.py -- OUT_DIR [--samples N] [--size WxH]")
    out_dir = argv[0]
    samples = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 12
    size = argv[argv.index("--size") + 1] if "--size" in argv else "480x600"
    width, height = (int(v) for v in size.split("x"))
    return out_dir, samples, width, height


def build_model():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = mage.FPS
    mage.make_materials()
    arm = mage.build_armature()
    mage.build_body()
    mage.join_parts(arm)
    for build in mage.ACTION_BUILDERS:
        build(arm)
    return arm


def setup_scene(samples, width, height):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = samples
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("Preview")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.62, 0.68, 0.78, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    scene.world = world

    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(50), math.radians(10), math.radians(-35)))
    bpy.context.active_object.data.energy = 3.5

    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
    floor = bpy.context.active_object
    material = bpy.data.materials.new("Base")
    material.use_nodes = True
    material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.35, 0.4, 0.3, 1)
    floor.data.materials.append(material)

    bpy.ops.object.camera_add()
    camera = bpy.context.active_object
    camera.data.lens = 45
    scene.camera = camera
    yaw = math.radians(-60)
    distance, camera_height = 5.0, 1.3
    camera.location = (distance * math.sin(yaw), -distance * math.cos(yaw), camera_height)
    target = Vector((0, 0, 0.95))
    camera.rotation_euler = (target - Vector(camera.location)).to_track_quat("-Z", "Y").to_euler()
    return scene


def main():
    out_dir, samples, width, height = parse_args()
    arm = build_model()
    scene = setup_scene(samples, width, height)

    for action in bpy.data.actions:
        arm.animation_data.action = action
        start, end = (int(v) for v in action.frame_range)
        folder = os.path.join(out_dir, action.name)
        os.makedirs(folder, exist_ok=True)
        # The last frame repeats the first in looping clips, so it's skipped.
        for i, frame in enumerate(range(start, end)):
            scene.frame_set(frame)
            scene.render.filepath = os.path.join(folder, f"{i:04d}.png")
            bpy.ops.render.render(write_still=True)
        print(f"[Mage] {action.name}: {end - start} frames in {folder}")


if __name__ == "__main__":
    main()
