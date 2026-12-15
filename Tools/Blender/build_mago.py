"""
Builds the Mage Tower low-poly mage in Blender, headless.

    blender --background --factory-startup --python Tools/Blender/build_mago.py -- [--render DIR]

Writes:
  - Assets/_Project/Art/Mago/Mago.fbx  (mesh + armature + Idle, Run, Jump animations)
  - Tools/Blender/Mago.blend            (editable Blender file)
  - with --render DIR: preview images in DIR

Style: faceted geometry, flat shading, one flat-color material per piece, big-headed
proportions, like a tabletop miniature.

Conventions:
  - Blender: Z up. Geometry is built facing -Y and then the Armature object is rotated
    180° around Z, so in the final .blend the character faces +Y and in Unity it faces +Z
    (the CharacterController's forward).
  - ~1.75 m to the top of the head (fits the 1.8 m CharacterController).
  - Rigid weights: every piece belongs 100% to one bone (articulated miniature style).
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FBX_PATH = os.path.join(REPO, "Assets", "_Project", "Art", "Mago", "Mago.fbx")
BLEND_PATH = os.path.join(REPO, "Tools", "Blender", "Mago.blend")

ARM_DOWN_DEG = 60.0  # A-pose: arms lowered 60° from horizontal
FPS = 30

# Palette (flat colors)
PALETTE = {
    "Tunica": (0.36, 0.20, 0.66),
    "TunicaOscura": (0.22, 0.12, 0.42),
    "Capa": (0.13, 0.20, 0.50),
    "Sombrero": (0.17, 0.18, 0.46),
    "Dorado": (0.98, 0.74, 0.22),
    "Piel": (0.97, 0.74, 0.58),
    "Barba": (0.93, 0.93, 0.96),
    "Ojos": (0.08, 0.06, 0.10),
    "Cuero": (0.42, 0.25, 0.13),
    "Botas": (0.30, 0.18, 0.11),
    "Pantalon": (0.24, 0.21, 0.30),
    "Madera": (0.52, 0.33, 0.17),
    "Cristal": (0.45, 0.88, 1.00),
}
EMISSIVE = {"Cristal": 3.0}

MATERIALS = {}


def make_materials():
    for name, rgb in PALETTE.items():
        mat = bpy.data.materials.new(f"Mago_{name}")
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.85
        if name in EMISSIVE:
            bsdf.inputs["Emission Color"].default_value = (*rgb, 1.0)
            bsdf.inputs["Emission Strength"].default_value = EMISSIVE[name]
        mat.diffuse_color = (*rgb, 1.0)
        MATERIALS[name] = mat


# Modeling helpers
PARTS = []  # objects that get joined into a single mesh


def finish(obj, material, bone):
    """Applies transforms, assigns the material and the bone (weight 1)."""
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.data.materials.clear()
    obj.data.materials.append(MATERIALS[material])
    for poly in obj.data.polygons:
        poly.use_smooth = False
    group = obj.vertex_groups.new(name=bone)
    group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    PARTS.append(obj)
    return obj


def frustum(name, material, bone, base, direction, length, r0, r1, sides=8, scale=(1.0, 1.0), spin=0.0):
    """Truncated cone from 'base' along 'direction' (r0 bottom, r1 top)."""
    direction = Vector(direction).normalized()
    bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=r0, radius2=r1, depth=length)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = (scale[0], scale[1], 1.0)
    # Orientation: first the spin around the cone's own axis, then aim along 'direction'.
    align = Vector((0, 0, 1)).rotation_difference(direction).to_matrix()
    obj.rotation_euler = (align @ Euler((0, 0, spin)).to_matrix()).to_euler()
    obj.location = Vector(base) + direction * (length / 2.0)
    return finish(obj, material, bone)


def box(name, material, bone, center, size, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=center)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    obj.rotation_euler = [math.radians(a) for a in rotation]
    return finish(obj, material, bone)


def ball(name, material, bone, center, radius, scale=(1, 1, 1), segments=8, rings=6, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=radius, location=center)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    obj.rotation_euler = [math.radians(a) for a in rotation]
    return finish(obj, material, bone)


def diamond(name, material, bone, center, radius, height, sides=5):
    """Crystal: two pyramids joined at the base."""
    top = frustum(name + "_sup", material, bone, center, (0, 0, 1), height * 0.6, radius, 0.0, sides)
    bottom = frustum(name + "_inf", material, bone, center, (0, 0, -1), height * 0.4, radius, 0.0, sides)
    return top, bottom


def slab(name, material, bone, top_center, bottom_center, top_width, bottom_width, thickness):
    """Trapezoidal prism (cape)."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    t = Vector(top_center)
    b = Vector(bottom_center)
    h = thickness / 2.0
    verts = [
        bm.verts.new(t + Vector((-top_width / 2, -h, 0))),
        bm.verts.new(t + Vector((top_width / 2, -h, 0))),
        bm.verts.new(b + Vector((bottom_width / 2, -h, 0))),
        bm.verts.new(b + Vector((-bottom_width / 2, -h, 0))),
        bm.verts.new(t + Vector((-top_width / 2, h, 0))),
        bm.verts.new(t + Vector((top_width / 2, h, 0))),
        bm.verts.new(b + Vector((bottom_width / 2, h, 0))),
        bm.verts.new(b + Vector((-bottom_width / 2, h, 0))),
    ]
    faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    for f in faces:
        bm.faces.new([verts[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj, material, bone)


# Armature
SHOULDER_Z = 1.27
SHOULDER_X = 0.25
UPPER_ARM = 0.29
LOWER_ARM = 0.26
HAND = 0.11


def arm_dir(side):
    """Arm direction in A-pose. side = +1 left (+X), -1 right (-X)."""
    a = math.radians(ARM_DOWN_DEG)
    return Vector((side * math.cos(a), 0.0, -math.sin(a)))


def arm_points(side):
    d = arm_dir(side)
    shoulder = Vector((side * SHOULDER_X, 0.0, SHOULDER_Z))
    elbow = shoulder + d * UPPER_ARM
    wrist = elbow + d * LOWER_ARM
    hand_end = wrist + d * HAND
    return shoulder, elbow, wrist, hand_end


def build_armature():
    bpy.ops.object.armature_add(enter_editmode=True, location=(0, 0, 0))
    arm_obj = bpy.context.active_object
    arm_obj.name = "Armature"
    arm = arm_obj.data
    arm.name = "MagoRig"
    eb = arm.edit_bones
    eb.remove(eb[0])

    def bone(name, head, tail, parent=None, roll=0.0):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.roll = roll
        if parent:
            b.parent = eb[parent]
            b.use_connect = False
        return b

    bone("Hips", (0, 0, 0.92), (0, 0, 1.04))
    bone("Spine", (0, 0, 1.04), (0, 0, 1.16), "Hips")
    bone("Chest", (0, 0, 1.16), (0, 0, 1.32), "Spine")
    bone("Neck", (0, 0, 1.32), (0, 0, 1.40), "Chest")
    bone("Head", (0, 0, 1.40), (0, 0, 1.75), "Neck")

    for side, prefix in ((1, "Left"), (-1, "Right")):
        shoulder, elbow, wrist, hand_end = arm_points(side)
        bone(f"{prefix}UpperArm", shoulder, elbow, "Chest")
        bone(f"{prefix}LowerArm", elbow, wrist, f"{prefix}UpperArm")
        bone(f"{prefix}Hand", wrist, hand_end, f"{prefix}LowerArm")

        x = side * 0.12
        bone(f"{prefix}UpperLeg", (x, 0, 0.90), (x, 0, 0.50), "Hips")
        bone(f"{prefix}LowerLeg", (x, 0, 0.50), (x, 0, 0.12), f"{prefix}UpperLeg")
        bone(f"{prefix}Foot", (x, 0, 0.12), (x, -0.16, 0.04), f"{prefix}LowerLeg")

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


# Model

def build_body():
    up = (0, 0, 1)

    # Legs and boots
    for side, prefix in ((1, "Left"), (-1, "Right")):
        x = side * 0.12
        frustum(f"Muslo{prefix}", "Pantalon", f"{prefix}UpperLeg", (x, 0, 0.48), up, 0.44, 0.08, 0.09, 6)
        frustum(f"Pierna{prefix}", "Pantalon", f"{prefix}LowerLeg", (x, 0, 0.12), up, 0.40, 0.065, 0.08, 6)
        frustum(f"CañaBota{prefix}", "Botas", f"{prefix}LowerLeg", (x, 0, 0.08), up, 0.17, 0.095, 0.10, 6)
        box(f"Bota{prefix}", "Botas", f"{prefix}Foot", (x, -0.05, 0.06), (0.16, 0.27, 0.12))
        box(f"Puntera{prefix}", "Botas", f"{prefix}Foot", (x, -0.18, 0.045), (0.14, 0.08, 0.09), (-20, 0, 0))

    # Robe: skirt, trim, torso and shoulders
    frustum("Falda", "Tunica", "Hips", (0, 0, 0.30), up, 0.66, 0.39, 0.25, 8, spin=math.radians(22.5))
    frustum("Ribete", "TunicaOscura", "Hips", (0, 0, 0.26), up, 0.08, 0.40, 0.39, 8, spin=math.radians(22.5))
    frustum("Torso", "Tunica", "Chest", (0, 0, 0.94), up, 0.38, 0.25, 0.28, 8, spin=math.radians(22.5))
    frustum("Hombros", "TunicaOscura", "Chest", (0, 0, 1.30), up, 0.10, 0.285, 0.14, 8, spin=math.radians(22.5))

    # Belt, buckle and pouch
    frustum("Cinturon", "Cuero", "Hips", (0, 0, 0.90), up, 0.07, 0.268, 0.268, 8, spin=math.radians(22.5))
    box("Hebilla", "Dorado", "Hips", (0, -0.265, 0.935), (0.08, 0.03, 0.065))
    box("Bolsa", "Cuero", "Hips", (0.22, -0.13, 0.84), (0.10, 0.08, 0.12), (0, 0, -30))
    box("TapaBolsa", "Dorado", "Hips", (0.225, -0.175, 0.88), (0.05, 0.02, 0.03), (0, 0, -30))

    # Cape (back, flares out downward)
    slab("Capa", "Capa", "Chest", (0, 0.24, 1.34), (0, 0.40, 0.30), 0.46, 0.80, 0.04)
    box("BrocheIzq", "Dorado", "Chest", (0.17, -0.18, 1.30), (0.06, 0.03, 0.06), (0, 45, 0))
    box("BrocheDer", "Dorado", "Chest", (-0.17, -0.18, 1.30), (0.06, 0.03, 0.06), (0, 45, 0))

    # Arms in A-pose
    for side, prefix in ((1, "Left"), (-1, "Right")):
        shoulder, elbow, wrist, hand_end = arm_points(side)
        d = arm_dir(side)
        frustum(f"Manga{prefix}", "Tunica", f"{prefix}UpperArm", shoulder - d * 0.03, d, UPPER_ARM + 0.04, 0.10, 0.115, 7)
        frustum(f"Antebrazo{prefix}", "Tunica", f"{prefix}LowerArm", elbow - d * 0.02, d, LOWER_ARM, 0.115, 0.16, 7)
        frustum(f"Puño{prefix}", "TunicaOscura", f"{prefix}LowerArm", wrist - d * 0.03, d, 0.04, 0.165, 0.165, 7)
        ball(f"Mano{prefix}", "Piel", f"{prefix}Hand", wrist + d * 0.07, 0.085, (1.0, 0.95, 1.05), 7, 5)

    # Head
    ball("Cabeza", "Piel", "Head", (0, 0, 1.56), 0.215, (1.0, 0.95, 1.0), 10, 7)
    box("OjoIzq", "Ojos", "Head", (0.075, -0.19, 1.585), (0.045, 0.03, 0.06))
    box("OjoDer", "Ojos", "Head", (-0.075, -0.19, 1.585), (0.045, 0.03, 0.06))
    box("CejaIzq", "Barba", "Head", (0.08, -0.19, 1.64), (0.09, 0.035, 0.025), (0, -12, 0))
    box("CejaDer", "Barba", "Head", (-0.08, -0.19, 1.64), (0.09, 0.035, 0.025), (0, 12, 0))
    frustum("Nariz", "Piel", "Head", (0, -0.17, 1.54), (0, -1, -0.25), 0.11, 0.05, 0.0, 5)

    # White hair peeking out under the hat (nape and sideburns)
    ball("Pelo", "Barba", "Head", (0, 0.07, 1.57), 0.205, (1.06, 0.95, 0.85), 8, 5)
    box("PatillaIzq", "Barba", "Head", (0.19, -0.02, 1.58), (0.06, 0.16, 0.16), (0, 0, 10))
    box("PatillaDer", "Barba", "Head", (-0.19, -0.02, 1.58), (0.06, 0.16, 0.16), (0, 0, -10))

    # Beard and mustache
    frustum("Barba", "Barba", "Head", (0, -0.06, 1.50), (0, -0.25, -1), 0.50, 0.19, 0.02, 7)
    box("Bigote", "Barba", "Head", (0, -0.205, 1.50), (0.22, 0.06, 0.05), (0, 0, 0))
    box("BigoteIzq", "Barba", "Head", (0.11, -0.2, 1.47), (0.08, 0.05, 0.045), (0, -35, 0))
    box("BigoteDer", "Barba", "Head", (-0.11, -0.2, 1.47), (0.08, 0.05, 0.045), (0, 35, 0))

    # Hat: brim, band and a body that bends backward
    frustum("AlaSombrero", "Sombrero", "Head", (0, 0.0, 1.70), up, 0.04, 0.40, 0.37, 10)
    frustum("BandaSombrero", "Dorado", "Head", (0, 0.0, 1.735), up, 0.06, 0.22, 0.215, 8)
    base = Vector((0, 0.0, 1.73))
    segments = [
        # (length, start radius, end radius, backward tilt in degrees)
        (0.24, 0.215, 0.16, 0),
        (0.20, 0.16, 0.10, 22),
        (0.17, 0.10, 0.05, 50),
        (0.11, 0.05, 0.0, 85),
    ]
    for i, (length, r0, r1, tilt) in enumerate(segments):
        t = math.radians(tilt)
        d = Vector((0, math.sin(t), math.cos(t)))
        frustum(f"Sombrero{i}", "Sombrero", "Head", base, d, length, r0, r1, 8)
        base = base + d * (length - 0.02)

    # Staff in the right hand (vertical in A-pose)
    _, _, wrist, _ = arm_points(-1)
    grip = wrist + arm_dir(-1) * 0.07
    staff_x, staff_y = grip.x, grip.y - 0.02
    frustum("Baston", "Madera", "RightHand", (staff_x, staff_y, 0.05), up, 1.62, 0.028, 0.034, 6)
    frustum("NudoBaston", "Madera", "RightHand", (staff_x, staff_y, 1.60), up, 0.10, 0.05, 0.065, 6)
    diamond("Cristal", "Cristal", "RightHand", (staff_x, staff_y, 1.80), 0.075, 0.26, 5)
    for k in range(3):
        a = math.radians(120 * k)
        prong_base = (staff_x + 0.045 * math.cos(a), staff_y + 0.045 * math.sin(a), 1.66)
        frustum(f"Garra{k}", "Dorado", "RightHand", prong_base,
                (0.35 * math.cos(a), 0.35 * math.sin(a), 1.0), 0.13, 0.018, 0.006, 4)


def join_parts(arm_obj):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in PARTS:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = PARTS[0]
    bpy.ops.object.join()
    mesh_obj = bpy.context.active_object
    mesh_obj.name = "Mago"
    mesh_obj.data.name = "MagoMesh"

    # Light cleanup: duplicate vertices within each piece.
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0005)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    mesh_obj.parent = arm_obj
    modifier = mesh_obj.modifiers.new("Armature", "ARMATURE")
    modifier.object = arm_obj
    return mesh_obj


# Animations

def rot_local(pose_bone, x=0.0, y=0.0, z=0.0):
    """Rotation given in armature axes (degrees), converted to the bone's local space."""
    rest = pose_bone.bone.matrix_local.to_3x3()
    r = Euler((math.radians(x), math.radians(y), math.radians(z)), "XYZ").to_matrix()
    return (rest.inverted() @ r @ rest).to_quaternion()


def new_action(arm_obj, name, length):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = action
    # Neutral key on every bone so no action inherits another's pose.
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
        for frame in (0, length):
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            pb.keyframe_insert("location", frame=frame)
    action.frame_range = (0, length)
    return action


def key_rot(arm_obj, bone, frame, x=0.0, y=0.0, z=0.0):
    pb = arm_obj.pose.bones[bone]
    pb.rotation_quaternion = rot_local(pb, x, y, z)
    pb.keyframe_insert("rotation_quaternion", frame=frame)


def key_up(arm_obj, bone, frame, dz):
    """Moves the bone up in world space (bones pointing to +Z: local Y axis)."""
    pb = arm_obj.pose.bones[bone]
    pb.location = (0, dz, 0)
    pb.keyframe_insert("location", frame=frame)


def build_idle(arm):
    n = 60
    new_action(arm, "Idle", n)
    for f, k in ((0, 0.0), (30, 1.0), (60, 0.0)):
        key_up(arm, "Hips", f, -0.012 * k)
        key_rot(arm, "Chest", f, x=-2.0 * k)
        key_rot(arm, "Head", f, x=2.5 * k, z=3.0 * k)
        key_rot(arm, "LeftUpperArm", f, x=-3.0 * k, y=-2.0 * k)
        key_rot(arm, "LeftLowerArm", f, x=-14.0 - 3.0 * k)
        key_rot(arm, "RightUpperArm", f, x=-2.0 * k)
        key_rot(arm, "RightLowerArm", f, x=-6.0)
        key_rot(arm, "RightHand", f, x=6.0)  # compensates so the staff stays vertical


def build_run(arm):
    n = 16
    new_action(arm, "Run", n)
    for f, phase in ((0, 1.0), (8, -1.0), (16, 1.0)):
        # phase = 1: left leg forward
        key_rot(arm, "LeftUpperLeg", f, x=-32.0 * phase if phase > 0 else 26.0)
        key_rot(arm, "LeftLowerLeg", f, x=12.0 if phase > 0 else 55.0)
        key_rot(arm, "RightUpperLeg", f, x=26.0 if phase > 0 else -32.0)
        key_rot(arm, "RightLowerLeg", f, x=55.0 if phase > 0 else 12.0)
        key_rot(arm, "LeftUpperArm", f, x=28.0 * phase)
        key_rot(arm, "RightUpperArm", f, x=-12.0 * phase)
        key_rot(arm, "Chest", f, z=5.0 * phase)
    for f, bob in ((0, 0.0), (4, 1.0), (8, 0.0), (12, 1.0), (16, 0.0)):
        key_up(arm, "Hips", f, 0.045 * bob - 0.02)
    for f in (0, 16):
        key_rot(arm, "Spine", f, x=10.0)
        key_rot(arm, "Head", f, x=-8.0)
        key_rot(arm, "LeftLowerArm", f, x=-40.0)
        key_rot(arm, "RightLowerArm", f, x=-18.0)
        key_rot(arm, "RightHand", f, x=18.0)


def build_jump(arm):
    n = 20
    new_action(arm, "Jump", n)
    for f, k in ((0, 0.0), (10, 1.0), (20, 0.0)):
        # Moderate angles: the robe skirt is rigid and the knee mustn't poke through it.
        key_rot(arm, "LeftUpperLeg", f, x=-18.0 - 3.0 * k)
        key_rot(arm, "LeftLowerLeg", f, x=48.0 + 5.0 * k)
        key_rot(arm, "RightUpperLeg", f, x=-4.0 + 2.0 * k)
        key_rot(arm, "RightLowerLeg", f, x=26.0)
        key_rot(arm, "LeftUpperArm", f, y=-35.0 - 4.0 * k)
        key_rot(arm, "LeftLowerArm", f, x=-20.0)
        key_rot(arm, "RightUpperArm", f, y=28.0 + 3.0 * k)
        key_rot(arm, "RightHand", f, y=-28.0 - 3.0 * k)
        key_rot(arm, "Spine", f, x=-5.0)
        key_rot(arm, "Head", f, x=6.0)
        key_up(arm, "Hips", f, 0.01 * k)


# Preview

def render_previews(out_dir, arm):
    os.makedirs(out_dir, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    # Raw colors (without Blender's desaturating view transform), as they'll look in Unity.
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x = 640
    scene.render.resolution_y = 800
    scene.render.film_transparent = False

    world = bpy.data.worlds.new("Preview")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.62, 0.68, 0.78, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    scene.world = world

    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(50), math.radians(10), math.radians(-35)))
    bpy.context.active_object.data.energy = 3.5

    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.9, depth=0.06, location=(0, 0, -0.03))
    floor = bpy.context.active_object
    floor_mat = bpy.data.materials.new("Base")
    floor_mat.use_nodes = True
    floor_mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.35, 0.4, 0.3, 1)
    floor.data.materials.append(floor_mat)

    bpy.ops.object.camera_add()
    cam = bpy.context.active_object
    scene.camera = cam
    cam.data.lens = 50

    def shoot(name, action, frame, yaw_deg, dist=4.6, height=1.25):
        arm.animation_data.action = bpy.data.actions[action] if action else None
        if action is None:
            for pb in arm.pose.bones:
                pb.rotation_quaternion = (1, 0, 0, 0)
                pb.location = (0, 0, 0)
        scene.frame_set(frame)
        yaw = math.radians(yaw_deg)
        cam.location = (dist * math.sin(yaw), -dist * math.cos(yaw), height)
        target = Vector((0, 0, 1.0))
        cam.rotation_euler = (target - Vector(cam.location)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(out_dir, name)
        bpy.ops.render.render(write_still=True)

    shoot("mago_frente.png", None, 0, -25)
    shoot("mago_espalda.png", None, 0, 155)
    shoot("mago_correr.png", "Run", 0, -60)
    shoot("mago_salto.png", "Jump", 10, -30)

    arm.animation_data.action = None
    bpy.data.objects.remove(floor)
    bpy.data.objects.remove(cam)


# Main

def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    render_dir = argv[argv.index("--render") + 1] if "--render" in argv else None

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    make_materials()
    arm = build_armature()
    build_body()
    mesh = join_parts(arm)

    build_idle(arm)
    build_run(arm)
    build_jump(arm)
    arm.animation_data.action = bpy.data.actions["Idle"]

    tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
    print(f"[Mago] Triangles: {tris}  Vertices: {len(mesh.data.vertices)}  Materials: {len(mesh.data.materials)}")

    # 180° turn so it faces +Z in Unity. It's on the Armature object (not the bones), so the
    # animations don't change and the turn is exported as the root node's transform.
    arm.rotation_euler = (0.0, 0.0, math.pi)

    os.makedirs(os.path.dirname(FBX_PATH), exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0  # no .blend1 backups
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        path_mode="AUTO",
    )
    print(f"[Mago] FBX exported: {FBX_PATH}")

    if render_dir:
        # The preview cameras are set up for the model facing -Y.
        arm.rotation_euler = (0.0, 0.0, 0.0)
        render_previews(render_dir, arm)
        print(f"[Mago] Previews in: {render_dir}")


if __name__ == "__main__":
    main()
