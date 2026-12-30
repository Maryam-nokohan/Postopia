
import bpy, math, sys, numpy as np
from mathutils import Vector, Quaternion, Euler, Matrix
M = r"F:\Games-mine\n5Jam\PostmenVsThieves\Assets\Stork\Models"
OUT = r"F:\Games-mine\n5Jam\PostmenVsThieves\StorkAnimWork"
P = "mixamorig:"

def sm(t): return t*t*(3-2*t)
def track(keys, f):
    if f <= keys[0][0]: return keys[0][1]
    for (a,va),(b,vb) in zip(keys, keys[1:]):
        if a <= f <= b: return va+(vb-va)*sm((f-a)/(b-a))
    return keys[-1][1]

# each pose: dict of channels -> value
def flap(f):
    raise_ = lambda t: track([(1,0),(3,-12),(7,78),(11,-22),(13,28),(14,-8),(17,0)], t)
    return dict(arm=raise_(f), fore=(raise_(f-1)-raise_(f))*.6, hand=(raise_(f-1.6)-raise_(f))*.6, tip=(raise_(f-2.2)-raise_(f))*.5,
        sweep=track([(1,0),(3,18),(7,-8),(11,-18),(14,-6),(17,0)],f), dip=track([(1,0),(7,0),(11,.04),(12,.02),(14,.028),(17,0)],f),
        neck=track([(1,0),(4,-6),(11,-16),(14,-10),(17,0)],f), head=track([(1,0),(11,10),(17,0)],f))
def stretch(f):
    return dict(lean=track([(1,0),(3,-7),(6,16)],f), neck=track([(1,0),(3,-22),(4,8),(5,40),(6,46)],f), head=track([(1,0),(3,20),(4,-10),(5,-40),(6,-46)],f),
        ext=track([(1,0),(3,-.02),(4,.02),(5,.07),(6,.08)],f), arm=track([(1,0),(3,10),(6,48)],f), sweep=track([(1,0),(3,5),(6,38)],f),
        dip=track([(1,0),(3,.015),(6,.035)],f), hipy=track([(1,0),(3,.02),(6,-.05)],f))
def tug(f):
    end = stretch(6); t = (f-1)/18; y = .5-.5*math.cos(4*math.pi*t)
    shake = math.sin(2*math.pi*6*t)
    d = dict(end)
    d["lean"] = end["lean"] - 30*y; d["neck"] = end["neck"] - 6*y + 1.5*shake; d["head"] = end["head"] + 16*y
    d["headyaw"] = 3*shake; d["hipy"] = end["hipy"] + .15*y; d["dip"] = end["dip"] + .05*y
    d["arm"] = 30 + (end["arm"]-30)*(1-y) + 16*math.sin(4*math.pi*t); d["fore"] = -10*math.cos(4*math.pi*t) + 10
    d["sweep"] = end["sweep"]*(1-.6*y); d["toes"] = 16*y; d["ext"] = end["ext"]
    return d
def snip(f):
    return dict(lean=track([(1,0),(9,-10),(15,20),(17,16),(20,0)],f), neck=track([(1,0),(9,-20),(12,20),(15,46),(17,38),(20,0)],f),
        head=track([(1,0),(9,12),(12,-18),(15,-48),(17,-38),(20,0)],f), roll=track([(1,0),(6,26),(9,34),(13,18),(15,-16),(16,-22),(18,-6),(20,0)],f),
        headyaw=track([(1,0),(13,0),(15,14),(17,-6),(20,0)],f), ext=track([(1,0),(9,-.015),(13,.05),(15,.08),(17,.05),(20,0)],f),
        arm=track([(1,0),(9,14),(15,42),(20,0)],f), sweep=track([(1,0),(9,-6),(15,34),(20,0)],f),
        dip=track([(1,0),(9,.02),(15,.045),(20,0)],f), hipy=track([(1,0),(9,.03),(15,-.07),(20,0)],f))
ACTIONS = {"Flap":(flap,17,[1,3,7,11,14,17]), "NeckStretch":(stretch,6,[1,3,4,5,6]), "Tug":(tug,18,[1,3,5,10,14,18]), "Snip":(snip,20,[1,6,9,13,15,20])}

def rot(rx=0,ry=0,rz=0):
    return (Matrix.Rotation(math.radians(rz),3,'Z') @ Matrix.Rotation(math.radians(ry),3,'Y') @ Matrix.Rotation(math.radians(rx),3,'X')).to_quaternion()

def load(fp):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=M+("\\Stork_Arms_Idle.fbx" if fp else "\\Stork_Idle.fbx"))
    sc = bpy.context.scene
    idle_rig = [o for o in sc.objects if o.type=="ARMATURE"][0]
    sc.frame_set(2)
    idle = {pb.name:(pb.location.copy(), pb.rotation_quaternion.copy(), pb.scale.copy()) for pb in idle_rig.pose.bones}
    for o in list(sc.objects): bpy.data.objects.remove(o)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    bpy.ops.import_scene.fbx(filepath=M+("\\Stork_Arms.fbx" if fp else "\\Stork_Character.fbx"))
    sc.render.fps = 30
    rig = [o for o in sc.objects if o.type=="ARMATURE"][0]
    for pb in rig.pose.bones: pb.rotation_mode = 'QUATERNION'
    return sc, rig, idle

def reset(rig, idle):
    for pb in rig.pose.bones:
        l,q,s = idle.get(pb.name, (Vector(), Quaternion(), Vector((1,1,1))))
        pb.location, pb.rotation_quaternion, pb.scale = l.copy(), q.copy(), s.copy()

def turn(rig, name, q):
    pb = rig.pose.bones.get(name)
    if not pb: return
    R = pb.bone.matrix_local.to_quaternion()
    pb.rotation_quaternion = (R.inverted() @ q @ R) @ pb.rotation_quaternion
def shift(rig, name, v):
    pb = rig.pose.bones[name]
    pb.location = pb.location + pb.bone.matrix_local.to_quaternion().inverted() @ Vector(v)
def upd(): bpy.context.view_layer.update()

def aim(rig, name, child, target):
    pb = rig.pose.bones[name]; c = rig.pose.bones[child]
    h = pb.head.copy()
    q = (c.head - h).rotation_difference(target - h)
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb.matrix
    upd()

def pose_body(rig, idle, d, feet):
    g = d.get
    reset(rig, idle)
    shift(rig, P+"Hips", (0, g("hipy",0), -g("dip",0)))
    lean = g("lean",0)
    turn(rig, P+"Spine", rot(lean*.5)); turn(rig, P+"Spine1", rot(lean*.5))
    turn(rig, P+"Neck", rot(g("neck",0), g("roll",0)*.35))
    turn(rig, P+"Head", rot(g("head",0), g("roll",0)*.65, g("headyaw",0)))
    nd = (rig.data.bones[P+"Head"].head_local - rig.data.bones[P+"Neck"].head_local).normalized()
    shift(rig, P+"Head", nd*g("ext",0))
    for side,s in (("Left",1),("Right",-1)):
        turn(rig, P+side+"Arm", rot(0, -s*g("arm",0), s*g("sweep",0)))
        turn(rig, P+side+"ForeArm", rot(0, -s*g("fore",0), 0))
        turn(rig, P+side+"Hand", rot(0, -s*g("hand",0), 0))
        for fg in ("Index1","Middle1","Ring1"): turn(rig, P+side+"Hand"+fg, rot(0, -s*g("tip",g("fore",0)*.5), 0))
    upd()
    for side in ("Left","Right"):
        ankle, kneedir, footq = feet[side]
        up, low, foot = P+side+"UpLeg", P+side+"Leg", P+side+"Foot"
        H = rig.pose.bones[up].head.copy()
        l1 = rig.data.bones[up].length; l1 = (rig.data.bones[low].head_local-rig.data.bones[up].head_local).length
        l2 = (rig.data.bones[foot].head_local-rig.data.bones[low].head_local).length
        v = ankle - H; dist = min(v.length, (l1+l2)*.999); n = v.normalized()
        a = (l1*l1 - l2*l2 + dist*dist)/(2*dist); h = math.sqrt(max(l1*l1-a*a,0))
        pole = (kneedir - n*kneedir.dot(n)).normalized()
        aim(rig, up, low, H + n*a + pole*h)
        aim(rig, low, foot, ankle)
        fb = rig.pose.bones[foot]
        q = rot(-g("toes",0)) @ footq
        fb.matrix = Matrix.LocRotScale(fb.head.copy(), q, Vector((1,1,1))); upd()

def pose_fp(rig, idle, d):
    g = d.get
    reset(rig, idle)
    a = g("arm",0)
    for side,s in (("Left",1),("Right",-1)):
        # low and wide: these arms point forward, so lift about X and spread outward about Z
        turn(rig, P+side+"Arm", rot(-a*.2, 0, s*(abs(a)*.12 + max(g("sweep",0),0)*.2)))
        turn(rig, P+side+"ForeArm", rot(-g("fore",0)*.35))
        turn(rig, P+side+"Hand", rot(-g("hand",0)*.45))
        for fg in ("Index1","Middle1","Ring1"): turn(rig, P+side+"Hand"+fg, rot(-g("tip",g("fore",0)*.5)*.5))
        shift(rig, P+side+"Arm", (s*.02*min(abs(a)/60,1), -.03*g("ext",0)/.08, 0))
    upd()

def camera(sc, name, loc, target, ortho=None, lens=None):
    c = bpy.data.cameras.new(name)
    if ortho: c.type='ORTHO'; c.ortho_scale=ortho
    else: c.lens = lens; c.clip_start = .02
    o = bpy.data.objects.new(name, c); sc.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (Vector(target)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    return o

def render(sc, cam, path, w, h):
    sc.camera = cam
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    if not sc.world: sc.world = bpy.data.worlds.new("w")
    sc.world.color = (.16,.2,.26)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(path)
    px = np.array(im.pixels[:], dtype=np.float32).reshape(h,w,4)
    bpy.data.images.remove(im)
    return px

def sheet(rows, path):
    big = np.concatenate([np.concatenate(r,axis=1) for r in rows[::-1]], axis=0)
    h,w,_ = big.shape
    im = bpy.data.images.new("s", w, h, alpha=True); im.pixels = big.ravel(); im.filepath_raw = path; im.file_format='PNG'; im.save()
    bpy.data.images.remove(im)

for fp in (False, True):
    sc, rig, idle = load(fp)
    feet = {}
    if not fp:
        reset(rig, idle); upd()
        for side in ("Left","Right"):
            U,L,F = (rig.pose.bones[P+side+n] for n in ("UpLeg","Leg","Foot"))
            n = (F.head-U.head).normalized(); k = L.head-U.head
            pole = (k - n*k.dot(n)) + Vector((0,-.02,0))
            feet[side] = (F.head.copy(), pole.normalized(), F.matrix.to_quaternion())
        cams = [("front", camera(sc,"cf",(0,-5,.95),(0,0,.95),ortho=2.3)), ("side", camera(sc,"cs",(5,-.1,.95),(0,-.1,.95),ortho=2.3))]
    else:
        cams = [("view", camera(sc,"cv",(0,0,0),(0,-1,0),lens=19)), ("front", camera(sc,"cf",(0,-4,-.3),(0,0,-.3),ortho=2.0)), ("side", camera(sc,"cs",(4,-.2,-.3),(0,-.2,-.3),ortho=1.4))]
    rig.animation_data_create()
    for name,(fn,n,keys) in ACTIONS.items():
        act = bpy.data.actions.new(name); act.use_fake_user = True
        rig.animation_data.action = act
        prev = {}
        for f in range(1,n+1):
            if fp: pose_fp(rig, idle, fn(f))
            else: pose_body(rig, idle, fn(f), feet)
            for pb in rig.pose.bones:
                q = pb.rotation_quaternion.copy()
                if pb.name in prev: q.make_compatible(prev[pb.name]); pb.rotation_quaternion = q
                prev[pb.name] = q
                for c in ("location","rotation_quaternion","scale"): pb.keyframe_insert(c, frame=f)
        rows = []
        for cname,cam in cams:
            row = []
            for f in keys:
                sc.frame_set(f)
                row.append(render(sc, cam, OUT+"\\_tmp.png", 320, 240 if fp else 360))
            rows.append(row)
        sheet(rows, OUT+"\\"+("FP_" if fp else "")+name+".png")
    bpy.ops.wm.save_as_mainfile(filepath=OUT+"\\"+("stork_arms_anims.blend" if fp else "stork_body_anims.blend"))
import os; os.remove(OUT+"\\_tmp.png")
print("@@@done")
