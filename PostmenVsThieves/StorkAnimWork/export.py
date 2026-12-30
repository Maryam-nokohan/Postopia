
import bpy, json
from io_scene_fbx import parse_fbx
W = r"F:\Games-mine\n5Jam\PostmenVsThieves\StorkAnimWork"
M = r"F:\Games-mine\n5Jam\PostmenVsThieves\Assets\Stork\Models"
def nodes(path):
    top, _ = parse_fbx.parse(path); out = {}
    for e in top.elems:
        if e.id != b"Objects": continue
        for m in e.elems:
            if m.id != b"Model": continue
            name = m.props[1].split(b"\x00")[0].decode()
            vals = {}
            for c in m.elems:
                if c.id == b"Properties70":
                    for p in c.elems:
                        if p.props[0] in (b"Lcl Rotation", b"Lcl Scaling"): vals[p.props[0].decode()] = [round(x,2) for x in p.props[-3:]]
            out[name] = vals
    return out
res = {}
for blend, prefix, ref in (("stork_body_anims.blend","Stork_","Stork_Peck.fbx"), ("stork_arms_anims.blend","Stork_Arms_","Stork_Arms_Peck.fbx")):
    bpy.ops.wm.open_mainfile(filepath=W+"\\"+blend)
    sc = bpy.context.scene; rig = [o for o in sc.objects if o.type=="ARMATURE"][0]
    bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active = rig
    for name in ("NeckStretch","Tug"):
        act = bpy.data.actions[name]; rig.animation_data.action = act
        if act.slots: rig.animation_data.action_slot = act.slots[0]
        sc.frame_start = 1; sc.frame_end = int(act.frame_range[1]) + (1 if name=="Tug" else 0); sc.render.fps = 30
        if name == "Tug":  # repeat frame 1 at the end so the loop has no hitch
            sc.frame_set(1)
            for pb in rig.pose.bones:
                for c in ("location","rotation_quaternion","scale"): pb.keyframe_insert(c, frame=sc.frame_end)
        sc.frame_set(1)
        out = M+"\\"+prefix+name+".fbx"
        bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
            bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0)
        a, b = nodes(out), nodes(M+"\\"+ref)
        res[prefix+name] = {"scene": sc.name, "nodes": len(a), "ref_nodes": len(b), "missing": sorted(set(b)-set(a)), "extra": sorted(set(a)-set(b)),
            "rig": {k:(a[k], b.get(k)) for k in a if k.endswith("Rig") or k=="Root"}}
print("@@@"+json.dumps(res))
