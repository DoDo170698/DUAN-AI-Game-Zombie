"""Transfer the clips of a source model to its reduced, rescaled skeleton and export one FBX per clip.

Joint positions and rotations are kept; bone scale (IK stretch in the source rig) is not, because Unity's Humanoid
retargeting drops it and non-uniform scale does not survive FBX hierarchies reliably.
"""
import os
import re

import bpy
import numpy as np
from mathutils import Matrix

import _lodlib as lib


def loosen(arm):
    """Blender ignores the location keys of connected bones, and its importers connect bones that merely touch."""
    if not any(b.use_connect for b in arm.data.bones):
        return
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for bone in arm.data.edit_bones:
        bone.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")


def import_with_animation(path):
    before = set(bpy.data.objects)
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True, bone_heuristic="TEMPERANCE")
    new = [o for o in bpy.data.objects if o not in before]
    for ob in new:
        if ob.type == "ARMATURE":
            loosen(ob)
    return new


def play(arm, action):
    loosen(arm)
    arm.animation_data_create()
    arm.animation_data.action = action
    if action.slots:
        arm.animation_data.action_slot = action.slots[0]


def _clip_name(action):
    return re.sub(r"\W+", "_", re.sub(r"\.\d+$", "", action.name.split("|")[-1])).strip("_")


def _unscaled(m):
    return Matrix.Translation(m.translation) @ m.to_quaternion().to_matrix().to_4x4()


def _ground_speed(feet, fps):
    """Backward speed of whichever foot is lower, forward = +Z: what the body must cover to avoid foot sliding."""
    step = -np.diff(feet[:, :, 2], axis=0) * fps
    low = np.argmin((feet[1:, :, 1] + feet[:-1, :, 1]) / 2, axis=1)
    return float(np.median(step[np.arange(len(low)), low]))


def export_clips(arm, lod0, source, to_body, turn, roles, folder, name, export):
    """arm and lod0 are in their final Y-up space; to_body maps the source scene to the Z-up body."""
    objects = import_with_animation(source)
    bones = [b.name for b in arm.data.bones]
    src = max((o for o in objects if o.type == "ARMATURE"), key=lambda a: sum(n in a.data.bones for n in bones))
    skins = [o for o in objects if o.type == "MESH" and o.find_armature() == src]
    actions = [a for a in bpy.data.actions
               if any(c.data_path.startswith('pose.bones["') and c.data_path.split('"')[1] in src.data.bones
                      for c in a.fcurves)]
    scene = bpy.context.scene
    fps = scene.render.fps / scene.render.fps_base
    space = turn @ to_body
    space_q = space.to_quaternion()
    parents = {b.name: b.parent and b.parent.name for b in arm.data.bones}
    rest = {b.name: b.matrix_local.copy() for b in arm.data.bones}
    play(src, actions[0])
    scene.frame_set(int(actions[0].frame_range[0]))
    src_rest = {n: src.matrix_world @ src.data.bones[n].matrix_local for n in bones}
    off = max(((space @ src_rest[n]).translation - rest[n].translation).length for n in bones)
    if off > 1e-3:
        raise SystemExit(f"Clip skeleton is {off * 1000:.1f} mm away from the exported skeleton")
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"

    out = []
    for action in sorted(actions, key=lambda a: a.name):
        clip = _clip_name(action)
        first, last = (int(round(x)) for x in action.frame_range)
        play(src, action)
        old = arm.animation_data and arm.animation_data.action
        play(arm, bpy.data.actions.new(f"{name}_{clip}"))
        if old:
            bpy.data.actions.remove(old)
        joints, stretch, previous, errors = [], [1.0, 1.0], {}, []
        check = set(np.linspace(first, last, 5).astype(int).tolist())
        for frame in range(first, last + 1):
            scene.frame_set(frame)
            pose = {}
            for n in bones:
                world = src.matrix_world @ src.pose.bones[n].matrix
                ratio = [a / b for a, b in zip(world.to_scale(), src_rest[n].to_scale())]
                stretch = [min(stretch[0], *ratio), max(stretch[1], *ratio)]
                q = space_q @ world.to_quaternion() @ src_rest[n].to_quaternion().inverted() @ space_q.inverted()
                pose[n] = Matrix.Translation((space @ world).translation) @ (
                    q @ rest[n].to_quaternion()).to_matrix().to_4x4()
            for n in bones:
                p = parents[n]
                basis = pose[n] if not p else rest[p] @ pose[p].inverted() @ pose[n]
                basis = rest[n].inverted() @ basis
                pb = arm.pose.bones[n]
                q = basis.to_quaternion()
                if n in previous and q.dot(previous[n]) < 0:
                    q.negate()
                previous[n] = q.copy()
                pb.location, pb.rotation_quaternion, pb.scale = basis.translation, q, (1, 1, 1)
                pb.keyframe_insert("location", frame=frame - first)
                pb.keyframe_insert("rotation_quaternion", frame=frame - first)
            joints.append([tuple(pose[n].translation) for n in bones])
            if frame in check:
                bpy.context.view_layer.update()
                co, tris = [], []
                for ob in skins:
                    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
                    me = ev.to_mesh()
                    me.calc_loop_triangles()
                    tris += [tuple(i + len(co) for i in t.vertices) for t in me.loop_triangles]
                    co += [space @ ob.matrix_world @ v.co for v in me.vertices]
                    ev.to_mesh_clear()
                from mathutils.bvhtree import BVHTree
                tree = BVHTree.FromPolygons(co, tris, all_triangles=True)
                # The new action is keyed at frame - first, so read the pose set just now, not the timeline.
                errors += [tree.find_nearest(p)[3] for p in lib.posed_coords(lod0)]
        joints = np.array(joints)
        scene.frame_start, scene.frame_end = 0, last - first
        hips = joints[:, bones.index(roles["hips"])]
        feet = joints[:, [bones.index(roles["left.foot"]), bones.index(roles["right.foot"])]]
        travel = hips[-1] - hips[0]
        file = f"A_{name}_{clip}.fbx"
        # The FBX stores the pose of the current frame as the rest pose. Park the timeline on the body's own rest
        # pose, outside the exported range, or the clip gets a skeleton of its own and plays wrong on the body.
        for pb in arm.pose.bones:
            pb.location, pb.rotation_quaternion, pb.scale = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1)
            pb.keyframe_insert("location", frame=-1)
            pb.keyframe_insert("rotation_quaternion", frame=-1)
        scene.frame_set(-1)
        export(os.path.join(folder, file), [arm], animation=True)
        entry = {
            "name": clip, "fbx": file, "sourceAction": action.name, "frames": last - first + 1, "fps": round(fps, 3),
            "seconds": round((last - first) / fps, 3),
            "rootMotion": bool(np.hypot(travel[0], travel[2]) > 0.1),
            "hipsTravelXZ_m": [round(float(travel[0]), 3), round(float(travel[2]), 3)],
            "loopGapMax_mm": round(float(np.linalg.norm(joints[-1] - joints[0], axis=1).max()) * 1000, 1),
            "walkGroundSpeed_mps": round(_ground_speed(feet, fps), 3),
            "sourceBoneScaleRange": [round(x, 3) for x in stretch],
            "boneScaleKept": False,
            "surfaceVsSource_mm": lib.distance_stats_mm(np.array(errors)),
            "jointCheck": {str(f): {n: [round(float(x), 5) for x in joints[f, i]] for i, n in enumerate(bones)}
                           for f in sorted({0, (last - first) // 3, (last - first) * 2 // 3, last - first})}}
        for role in ("left.hand", "right.hand"):
            reach = joints[:, bones.index(roles[role]), 2]
            entry.setdefault("handFurthestForward_s", {})[role] = round(float(reach.argmax()) / fps, 2)
        out.append(entry)
        print("CLIP", {k: v for k, v in entry.items() if k != "jointCheck"})
    return out
