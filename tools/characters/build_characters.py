# Blender (5.x) script: Kenney "Animated Characters Bundle" (+ "Protagonists" skins) FBX -> SmuckoDome character GLBs.
# Unzip the Kenney All-in-1 pack's "3D assets/Animated Characters Bundle" and "3D assets/Animated Characters Protagonists"
# (Skins only) somewhere, then:
#   blender -b --factory-startup -P tools/characters/build_characters.py -- "<dir with 3D assets>" models/characters [look-id ...]
# Looks (id -> skin) are in looks.json next to this file; extra poses (carry, sit, fall) in poses.py.
import bpy, sys, os, math, json
from mathutils import Vector, Matrix, Quaternion

ARGS = sys.argv[sys.argv.index("--") + 1:]
SCR = os.path.join(ARGS[0], "")
PACK = SCR + "Animated Characters Bundle/"
PROTA = SCR + "Animated Characters Protagonists/"

argv = ARGS[1:]
OUT = argv[0]
ONLY = argv[1:]
LOOKS = json.load(open(os.path.join(os.path.dirname(__file__), "looks.json")))
TEX = int(os.environ.get("TEX", "512"))

# our name -> (source fbx, action name inside it)
ANIMS = {
    "idle": ("idle", "Idle"),
    "walk": ("walk", "Walk"),
    "sprint": ("run", "Run"),
    "jump": ("jump", "Jump"),
    "die": ("death", "Death"),
    "attack-melee-right": ("punch", "Punch"),
    "attack-kick-right": ("kick", "Kick"),
    "attack-swing": ("attack", "Attack"),
    "drive": ("racingIdle", "RacingIdle"),
    "drive-left": ("racingLeft", "SteerLeft"),
    "drive-right": ("racingRight", "SteerRight"),
    "crouch": ("crouchIdle", "CrouchIdle"),
    "crouch-walk": ("crouchWalk", "CrouchWalk"),
    "pick-up": ("interactGround", "Interact_ground"),
    "interact-right": ("interactStanding", "Interact_standing"),
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False, automatic_bone_orientation=False)
    return [o for o in bpy.data.objects if o not in before]


ROT_STILL = set()   # bones never animated (filled per body: fingers stay at their rest curl)


def is_deform(n):
    return not any(k in n for k in ("Ctrl", "IK", "Roll")) and not n.endswith("_end")


def order(arm):
    return sorted(arm.pose.bones, key=lambda pb: len(pb.parent_recursive))


def snapshot(arm):
    return {pb.name: {"location": pb.location.copy(), "rotation_quaternion": pb.rotation_quaternion.copy(),
                      "scale": pb.scale.copy()} for pb in arm.pose.bones}


def apply_snap(arm, snap):
    for pb in arm.pose.bones:
        d = snap[pb.name]
        pb.location = d["location"]
        pb.rotation_quaternion = d["rotation_quaternion"]
        pb.scale = d["scale"]
    bpy.context.view_layer.update()


def set_action(arm, act):
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = act
    if act is not None and act.slots:
        ad.action_slot = act.slots[0]


def write_action(arm, name, poses, step=1.0):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    slot = act.slots.new("OBJECT", "Slot")
    layer = act.layers.new("Layer")
    strip = layer.strips.new(type="KEYFRAME")
    cb = strip.channelbag(slot, ensure=True)
    for b in poses[0]:
        prev = None
        for p in poses:
            q = p[b]["rotation_quaternion"]
            if prev is not None and q.dot(prev) < 0:
                q.negate()
            prev = q
    for b in poses[0]:
        if not is_deform(b) or b in ROT_STILL:
            continue
        props = (("location", 3), ("rotation_quaternion", 4)) if b == "Hips" else (("rotation_quaternion", 4),)
        for prop, n in props:
            path = 'pose.bones["%s"].%s' % (b, prop)
            for idx in range(n):
                fc = cb.fcurves.new(path, index=idx)
                fc.keyframe_points.add(len(poses))
                for i, p in enumerate(poses):
                    k = fc.keyframe_points[i]
                    k.co = (1 + i * step, p[b][prop][idx])
                    k.interpolation = "LINEAR"
    return act


def retarget(body, fbx, want):
    """Kenney's animation files are rested in their idle pose, the models in a T-pose: copy every deform
    bone's world rotation (and the hips' position, scaled to the body) frame by frame."""
    acts_before = set(bpy.data.actions)
    objs = import_fbx(PACK + "Animations/" + fbx + ".fbx")
    src = [o for o in objs if o.type == "ARMATURE"][0]
    act = [a for a in bpy.data.actions if a not in acts_before and a.name.endswith("|" + want)][0]
    set_action(src, act)
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    scene = bpy.context.scene
    src_hip = (src.matrix_world @ src.data.bones["Hips"].head_local).z
    body_hip = (body.matrix_world @ body.data.bones["Hips"].head_local).z
    ratio = body_hip / src_hip
    bw_inv = body.matrix_world.inverted()
    bq_inv = body.matrix_world.to_quaternion().inverted()
    poses = []
    for f in range(f0, f1 + 1):
        scene.frame_set(f)
        pose_rot = {}
        for pb in body.pose.bones:
            pb.location = (0, 0, 0)
            pb.rotation_quaternion = (1, 0, 0, 0)
            pb.scale = (1, 1, 1)
        for pb in order(body):
            b = pb.bone
            rest = b.matrix_local.to_quaternion()
            par = b.parent
            p_rot = pose_rot.get(par.name, par.matrix_local.to_quaternion()) if par else Quaternion()
            p_rest = par.matrix_local.to_quaternion() if par else Quaternion()
            chain = p_rot @ p_rest.inverted() @ rest
            if is_deform(b.name) and b.name in src.pose.bones:
                sp = src.pose.bones[b.name]
                tgt = bq_inv @ (src.matrix_world @ sp.matrix).to_quaternion()
            else:
                tgt = chain
            pose_rot[b.name] = tgt
            pb.rotation_quaternion = chain.inverted() @ tgt
            if b.name == "Hips":
                hw = (src.matrix_world @ src.pose.bones["Hips"].head) * ratio
                ha = bw_inv @ hw
                pb.location = rest.inverted() @ (ha - b.head_local)
        poses.append(snapshot(body))
    set_action(src, None)
    for o in objs:
        bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.actions):
        if a not in acts_before:
            bpy.data.actions.remove(a)
    return poses


# ---------------------------------------------------------------- posing helpers

def aim_bone(arm, name, d, twist=None):
    """Rotate pose bone so its Y axis points along d (armature space)."""
    pb = arm.pose.bones[name]
    m = pb.matrix.copy()
    y = m.to_3x3().col[1].normalized()
    q = y.rotation_difference(d.normalized())
    r = (q.to_matrix() @ m.to_3x3()).to_4x4()
    r.translation = m.translation
    pb.matrix = r
    bpy.context.view_layer.update()


def derive(arm, src_poses, frames, edit):
    out = []
    for i, f in enumerate(frames):
        apply_snap(arm, src_poses[min(f, len(src_poses) - 1)])
        edit(arm, i)
        out.append(snapshot(arm))
    return out


def brown_skin(img):
    """Kenney's dark skin tone is nearly brick red (#87221A) and reads as sunburnt in our lighting:
    turn those pixels (deep, saturated reds) into a warm brown. Bright red clothing is left alone."""
    import numpy as np
    px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
    r, g, b = px[:, 0], px[:, 1], px[:, 2]
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    hue_ok = (r == mx) & (g - b < 0.12) & (g >= b - 0.02)       # red, a touch towards orange
    m = hue_ok & (sat > 0.6) & (mx > 0.25) & (mx < 0.62)
    # target: same value, hue ~20 deg, saturation * 0.6
    v = mx[m]
    s = sat[m] * 0.6
    h = 20.0 / 60.0                                           # in sextants: between red and yellow
    c = v * s
    x = c * h
    px[m, 0] = v
    px[m, 1] = v - c + x
    px[m, 2] = v - c
    img.pixels[:] = px.ravel().tolist()
    print("brown_skin pixels", int(m.sum()))


def main():
    for look in LOOKS:
        if ONLY and look["id"] not in ONLY:
            continue
        build(look)


def build(look):
    reset()
    scene = bpy.context.scene
    scene.render.fps = 30
    body_path = PACK + "Models/" + look.get("body", "characterMedium") + ".fbx"
    objs = import_fbx(body_path)
    arm = [o for o in objs if o.type == "ARMATURE"][0]
    meshes = [o for o in objs if o.type == "MESH"]
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    set_action(arm, None)
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"

    # material: the skin texture, opaque (FBX materials can come in with alpha 0)
    skin = PACK + "Skins/" + look["skin"] + ".png"
    if not os.path.exists(skin):
        skin = PROTA + "Skins/" + look["skin"] + ".png"
    img = bpy.data.images.load(skin)
    if TEX and img.size[0] > TEX:
        img.scale(TEX, TEX)
    if look.get("brown_skin"):
        brown_skin(img)
    img.pack()
    mat = bpy.data.materials.new("skin")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Alpha"].default_value = 1.0
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Metallic"].default_value = 0.0
    try:
        bsdf.inputs["Specular IOR Level"].default_value = 0.2
    except KeyError:
        pass
    for m in meshes:
        m.data.materials.clear()
        m.data.materials.append(mat)

    poses = {}
    for our, (fbx, want) in ANIMS.items():
        poses[our] = retarget(arm, fbx, want)

    P = arm.pose.bones
    apply_snap(arm, poses["idle"][0])
    up = Vector((0, 0, 1))
    left = (arm.data.bones["LeftArm"].head_local - arm.data.bones["RightArm"].head_local).normalized()
    if abs(left.z) > 0.5:
        up = Vector((0, 1, 0))
    fwd = left.cross(up).normalized()
    print("FACING fwd", fwd, "up", up, "left", left)
    exec(open(os.path.join(os.path.dirname(__file__), "poses.py")).read(), {
        "arm": arm, "poses": poses, "fwd": fwd, "up": up, "left": left, "aim_bone": aim_bone,
        "derive": derive, "math": math, "Vector": Vector})

    steps = poses.pop("_steps", {})
    acts = {}
    for name, ps in poses.items():
        acts[name] = write_action(arm, name, ps, steps.get(name, 1))

    # drop the rig's control bones (IK targets, roll helpers, *_end tips): nothing is weighted to them
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for eb in list(arm.data.edit_bones):
        if not is_deform(eb.name):
            for c in eb.children:
                c.parent = eb.parent
            arm.data.edit_bones.remove(eb)
    bpy.ops.object.mode_set(mode="OBJECT")

    # NLA tracks named after our animation names
    set_action(arm, None)
    for pb in arm.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)
    ad = arm.animation_data
    for name, a in acts.items():
        tr = ad.nla_tracks.new()
        tr.name = name
        st = tr.strips.new(name, 1, a)
        st.action_slot = a.slots[0]
    for o in bpy.data.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = arm
    scene.frame_set(1)
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, look["id"] + ".glb")
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True,
                              export_animations=True, export_animation_mode="NLA_TRACKS",
                              export_force_sampling=False, export_def_bones=True,
                              export_optimize_animation_size=True, export_image_format="AUTO",
                              export_yup=True, export_apply=False)
    print("WROTE", out, os.path.getsize(out))


main()
