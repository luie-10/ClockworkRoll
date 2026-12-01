# 신의 손 (God's Hand) — 태엽 신의 거대한 손 보스
# 실행: blender -b -P build_godhand.py -- <fbx 출력 경로> <blend 출력 경로>
#
# 대리석 손 + 황금 관절 고리 + 손바닥의 시계눈 + 손등의 톱니바퀴 + 뒤에서 도는 시계 후광.
# 본 이름 / 애니메이션 이름은 Unit.PlayAnim 트리거와 같다:
#   Idle(루프) Slash Thrust Blunt Guard Evade Hit Down
import bpy, bmesh, math, sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FBX_PATH = argv[0] if len(argv) > 0 else "//GodHand.fbx"
BLEND_PATH = argv[1] if len(argv) > 1 else "//GodHand.blend"

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30

Z0 = 0.25  # 전체를 띄우는 높이 (떠 있는 손)


def P(x, y, z):
    return Vector((x, y, z + Z0))


# ─────────────────────────── 재질 ───────────────────────────
def make_mat(name, color, metallic=0.0, rough=0.5, emit=None, strength=0.0):
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    m.diffuse_color = (*color, 1.0)
    m.metallic = metallic
    m.roughness = rough
    b = m.node_tree.nodes.get("Principled BSDF")
    if b:
        b.inputs["Base Color"].default_value = (*color, 1.0)
        b.inputs["Metallic"].default_value = metallic
        b.inputs["Roughness"].default_value = rough
        if emit:
            b.inputs["Emission Color"].default_value = (*emit, 1.0)
            b.inputs["Emission Strength"].default_value = strength
    return m


# 순서 중요: 0번(대리석)이 Unit의 피격 번쩍임 / 사망 회색이 적용되는 재질
MATS = [
    make_mat("GH_Marble", (0.93, 0.89, 0.81), 0.0, 0.35),
    make_mat("GH_Gold", (1.0, 0.72, 0.28), 1.0, 0.25),
    make_mat("GH_Brass", (0.48, 0.30, 0.13), 1.0, 0.4),
    make_mat("GH_Glow", (1.0, 0.85, 0.45), 0.0, 0.3, emit=(1.0, 0.78, 0.35), strength=4.0),
    make_mat("GH_EyeWhite", (0.97, 0.95, 0.9), 0.0, 0.15),
    make_mat("GH_Pupil", (0.02, 0.01, 0.01), 0.0, 0.1),
]
MARBLE, GOLD, BRASS, GLOW, EYEWHITE, PUPIL = range(6)

# ─────────────────────────── 메시 빌더 ───────────────────────────
bm = bmesh.new()
DL = bm.verts.layers.deform.verify()
SEEN = bm.verts.layers.int.new("seen")
GROUPS = []


def gidx(name):
    if name not in GROUPS:
        GROUPS.append(name)
    return GROUPS.index(name)


def part(group, mat, smooth=True):
    """with part(...): 안에서 만든 정점/면을 본 하나에 100% 묶고 재질을 지정"""
    # 새 정점은 SEEN 표시가 0인 것 (bevel 등이 메모리 슬롯을 재사용하므로 인덱스 범위로 찾으면 안 된다)
    class Ctx:
        def __enter__(self):
            return self

        def __exit__(self, *a):
            gi = gidx(group)
            new = [v for v in bm.verts if v[SEEN] == 0]
            for v in new:
                v[SEEN] = 1
            faces = set()
            for v in new:
                v[DL][gi] = 1.0
                faces.update(v.link_faces)
            for f in faces:
                f.material_index = mat
                f.smooth = smooth
    return Ctx()


def basis(center, normal=(0, 0, 1), scale=(1, 1, 1)):
    n = Vector(normal).normalized()
    rot = Vector((0, 0, 1)).rotation_difference(n).to_matrix().to_4x4()
    S = Matrix.Diagonal((*scale, 1.0))
    return Matrix.Translation(Vector(center)) @ rot @ S


def cone(head, tail, r1, r2, seg=18):
    head, tail = Vector(head), Vector(tail)
    d = tail - head
    M = basis((head + tail) / 2, d)
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg,
                          radius1=r1, radius2=r2, depth=d.length, matrix=M)


def sphere(center, r, scale=(1, 1, 1), normal=(0, 0, 1), u=18, v=12):
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=r,
                              matrix=basis(center, normal, scale))


def box(center, size, normal=(0, 0, 1)):
    bmesh.ops.create_cube(bm, size=1.0, matrix=basis(center, normal, size))


def torus(center, normal, R, r, su=36, sv=8, scale=(1, 1, 1)):
    M = basis(center, normal, scale)
    rows = []
    for i in range(su):
        u = 2 * math.pi * i / su
        row = []
        for j in range(sv):
            v = 2 * math.pi * j / sv
            p = Vector(((R + r * math.cos(v)) * math.cos(u),
                        (R + r * math.cos(v)) * math.sin(u),
                        r * math.sin(v)))
            row.append(bm.verts.new(M @ p))
        rows.append(row)
    for i in range(su):
        for j in range(sv):
            a, b = rows[i][j], rows[(i + 1) % su][j]
            c, d = rows[(i + 1) % su][(j + 1) % sv], rows[i][(j + 1) % sv]
            bm.faces.new((a, b, c, d))


def gear(center, normal, R, teeth, thick, depth=None):
    """톱니바퀴: 별 모양 윤곽을 중심에서 부채꼴로 채운 판"""
    depth = depth or R * 0.18
    M = basis(center, normal)
    r0 = R - depth
    prof = []
    a = 2 * math.pi / teeth
    for k in range(teeth):
        for frac, rad in ((0.0, r0), (0.22, R), (0.5, R), (0.72, r0)):
            ang = (k + frac) * a
            prof.append((math.cos(ang) * rad, math.sin(ang) * rad))
    h = thick / 2
    top = [bm.verts.new(M @ Vector((x, y, h))) for x, y in prof]
    bot = [bm.verts.new(M @ Vector((x, y, -h))) for x, y in prof]
    ct = bm.verts.new(M @ Vector((0, 0, h)))
    cb = bm.verts.new(M @ Vector((0, 0, -h)))
    n = len(prof)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((ct, top[i], top[j]))
        bm.faces.new((cb, bot[j], bot[i]))
        bm.faces.new((top[i], bot[i], bot[j], top[j]))


# ─────────────────────────── 형태 ───────────────────────────
# 손가락: (이름, 뿌리 위치, 방향, 마디 길이 3개, 뿌리 반지름, 끝 반지름)
FINGERS = [
    ("index",  P(-0.27, 0.0, 2.02), (-0.12, 0.0, 1.0), (0.42, 0.28, 0.22), 0.085, 0.064),
    ("middle", P(-0.09, 0.0, 2.05), (-0.03, 0.0, 1.0), (0.48, 0.32, 0.24), 0.090, 0.068),
    ("ring",   P(0.09, 0.0, 2.03),  (0.05, 0.0, 1.0),  (0.44, 0.30, 0.22), 0.085, 0.064),
    ("pinky",  P(0.27, 0.0, 1.97),  (0.15, 0.0, 1.0),  (0.34, 0.22, 0.18), 0.072, 0.055),
    ("thumb",  P(-0.30, -0.05, 1.52), (-0.75, -0.35, 0.62), (0.30, 0.25, 0.20), 0.105, 0.078),
]


def finger_chain(base, direction, lens, r0, r1):
    d = Vector(direction).normalized()
    pts = [Vector(base)]
    for L in lens:
        pts.append(pts[-1] + d * L)
    rads = [r0 + (r1 - r0) * k / 3 for k in range(4)]
    return pts, rads, d


HALO_C = P(0, 0.42, 2.15)
EYE_C = P(0, -0.10, 1.70)
GEAR_A = P(0.12, 0.165, 1.86)
GEAR_B = P(-0.13, 0.165, 1.59)
GEAR_W = P(0, 0, 1.22)

# 아래팔 + 받침
with part("forearm", MARBLE):
    cone(P(0, 0, 0.55), P(0, 0, 1.33), 0.17, 0.235, seg=24)
    sphere(P(0, 0, 0.55), 0.17, u=24)
with part("forearm", GOLD):
    torus(P(0, 0, 1.30), (0, 0, 1), 0.245, 0.045, su=40)
    torus(P(0, 0, 0.60), (0, 0, 1), 0.185, 0.04, su=32)
    cone(P(0, 0, 0.56), P(0, 0, -0.18), 0.2, 0.0, seg=24)   # 성유물함 같은 아래쪽 뾰족 받침
    for k in range(4):                                     # 받침 둘레의 작은 장식 침
        a = k * math.pi / 2 + math.pi / 4
        dx, dy = math.cos(a), math.sin(a)
        cone(P(dx * 0.17, dy * 0.17, 0.62), P(dx * 0.34, dy * 0.34, 0.42), 0.035, 0.0, seg=8)
with part("forearm", BRASS):
    torus(P(0, 0, 1.17), (0, 0, 1), 0.23, 0.028, su=40)
    torus(P(0, 0, 0.70), (0, 0, 1), 0.175, 0.022, su=32)
with part("gear_wrist", BRASS, smooth=False):
    gear(GEAR_W, (0, 0, 1), 0.36, 20, 0.045)
with part("gear_wrist", GOLD, smooth=False):
    torus(GEAR_W, (0, 0, 1), 0.27, 0.018, su=32, sv=6)

# 손바닥
with part("hand", MARBLE):
    box(P(0, 0, 1.71), (0.74, 0.27, 0.86))
    cube_verts = [v for v in bm.verts if v[SEEN] == 0]
    edges = list({e for v in cube_verts for e in v.link_edges})
    bmesh.ops.bevel(bm, geom=cube_verts + edges, offset=0.11, segments=4,
                    profile=0.5, affect='EDGES')
    palm = [v for v in bm.verts if v[SEEN] == 0]
    zmin = min(v.co.z for v in palm)
    zmax = max(v.co.z for v in palm)
    for v in palm:  # 손목 쪽으로 좁아지게
        t = (v.co.z - zmin) / (zmax - zmin)
        k = 0.66 + 0.34 * min(1.0, t * 1.7) ** 0.7
        v.co.x *= k
        v.co.y *= 0.85 + 0.15 * min(1.0, t * 2.0)
    sphere(P(-0.23, -0.04, 1.55), 0.16, scale=(1, 0.75, 1.3))   # 엄지 두덩
    sphere(P(0.25, -0.02, 1.62), 0.12, scale=(1, 0.7, 1.5))     # 새끼 두덩
with part("hand", EYEWHITE):
    sphere(EYE_C, 0.115, scale=(1.3, 0.62, 1.0))
with part("hand", GOLD):
    torus(EYE_C + Vector((0, -0.035, 0)), (0, -1, 0), 0.118, 0.024, su=36, scale=(1.28, 1, 1))
    for k in range(12):   # 손바닥 시계판 눈금
        a = k * math.pi / 6
        d = Vector((math.sin(a), 0, math.cos(a)))
        L = 0.07 if k % 3 == 0 else 0.04
        box(EYE_C + Vector((0, -0.04, 0)) + d * 0.27, (0.018, 0.02, L), normal=d)
with part("hand", GLOW):
    torus(EYE_C + Vector((0, -0.038, 0)), (0, -1, 0), 0.21, 0.01, su=48, sv=6)
with part("eye", GLOW):
    sphere(EYE_C + Vector((0, -0.05, 0)), 0.062, scale=(1, 0.4, 1))
with part("eye", PUPIL):
    sphere(EYE_C + Vector((0, -0.068, 0)), 0.05, scale=(0.26, 0.3, 1.0))

# 손등 톱니
with part("gear_back_a", BRASS, smooth=False):
    gear(GEAR_A, (0, 1, 0), 0.17, 12, 0.04)
with part("gear_back_a", GOLD):
    cone(GEAR_A, GEAR_A + Vector((0, 0.05, 0)), 0.045, 0.035, seg=12)
with part("gear_back_b", GOLD, smooth=False):
    gear(GEAR_B, (0, 1, 0), 0.14, 10, 0.04)
with part("gear_back_b", BRASS):
    cone(GEAR_B, GEAR_B + Vector((0, 0.05, 0)), 0.038, 0.03, seg=12)

# 손가락
CHAINS = {}
for name, base, direction, lens, r0, r1 in FINGERS:
    pts, rads, d = finger_chain(base, direction, lens, r0, r1)
    CHAINS[name] = pts
    for s in range(3):
        bone = f"{name}_{s + 1:02d}"
        h, t = pts[s], pts[s + 1]
        with part(bone, MARBLE):
            cone(h, t, rads[s], rads[s + 1])
            sphere(h, rads[s] * 1.04)
            if s == 2:
                sphere(t, rads[3], scale=(1, 1, 1))
        with part(bone, GOLD):
            if s > 0:
                torus(h, d, rads[s] * 1.02, 0.017, su=24, sv=6)
            else:
                torus(h + d * 0.04, d, rads[s] * 1.0, 0.022, su=24, sv=6)
            if s == 2:   # 황금 손톱 (발톱)
                cone(t - d * 0.03, t + d * 0.16, rads[3] * 0.92, 0.0, seg=12)

# 후광: 바깥 고리 + 빛살 12개 (halo), 안쪽 눈금 고리 (halo_inner)
with part("halo", GOLD):
    torus(HALO_C, (0, 1, 0), 0.95, 0.035, su=64, sv=8)
    for k in range(12):
        a = k * math.pi / 6
        d = Vector((math.cos(a), 0, math.sin(a)))
        L = 0.34 if k % 3 == 0 else 0.2
        cone(HALO_C + d * 0.97, HALO_C + d * (0.97 + L), 0.045, 0.0, seg=8)
with part("halo_inner", GLOW):
    torus(HALO_C + Vector((0, 0.02, 0)), (0, 1, 0), 0.80, 0.016, su=64, sv=6)
with part("halo_inner", GOLD):
    for k in range(12):
        a = k * math.pi / 6
        d = Vector((math.cos(a), 0, math.sin(a)))
        L = 0.12 if k % 3 == 0 else 0.07
        box(HALO_C + Vector((0, 0.02, 0)) + d * 0.87, (0.035, 0.025, L), normal=d)

unweighted = [v for v in bm.verts if len(v[DL]) != 1]
assert not unweighted, f"weightless/multi-weight verts: {len(unweighted)}"
bm.verts.layers.int.remove(SEEN)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for e in bm.edges:   # 각진 곳은 날카롭게 (매끈한 곳만 부드럽게)
    if e.is_manifold and e.calc_face_angle(0) > math.radians(42):
        e.smooth = False

me = bpy.data.meshes.new("GodHand_Mesh")
bm.to_mesh(me)
bm.free()
for m in MATS:
    me.materials.append(m)
mesh_obj = bpy.data.objects.new("GodHand_Mesh", me)
scene.collection.objects.link(mesh_obj)
for g in GROUPS:
    mesh_obj.vertex_groups.new(name=g)

# ─────────────────────────── 뼈대 ───────────────────────────
arm_data = bpy.data.armatures.new("GodHand_Rig")
arm = bpy.data.objects.new("GodHand", arm_data)
scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
arm.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones


def bone(name, head, tail, parent=None, roll_to=(0, -1, 0), connect=False):
    b = eb.new(name)
    b.head, b.tail = Vector(head), Vector(tail)
    b.align_roll(Vector(roll_to))
    if parent:
        b.parent = eb[parent]
        b.use_connect = connect
    return b


UP = (0, 0, 1)
bone("root", (0, 0, 0), (0, 0.4, 0), roll_to=UP)
bone("forearm", P(0, 0, 0.55), P(0, 0, 1.30), "root")
bone("hand", P(0, 0, 1.30), P(0, 0, 2.08), "forearm", connect=True)
bone("gear_wrist", GEAR_W, GEAR_W + Vector((0, 0, 0.12)), "forearm")
bone("eye", EYE_C, EYE_C + Vector((0, -0.12, 0)), "hand", roll_to=UP)
bone("gear_back_a", GEAR_A, GEAR_A + Vector((0, 0.12, 0)), "hand", roll_to=UP)
bone("gear_back_b", GEAR_B, GEAR_B + Vector((0, 0.12, 0)), "hand", roll_to=UP)
bone("halo", HALO_C, HALO_C + Vector((0, 0.15, 0)), "root", roll_to=UP)
bone("halo_inner", HALO_C, HALO_C + Vector((0, 0.12, 0)), "root", roll_to=UP)
for name, pts in CHAINS.items():
    parent = "hand"
    for s in range(3):
        bn = f"{name}_{s + 1:02d}"
        bone(bn, pts[s], pts[s + 1], parent, connect=(s > 0))
        parent = bn
for b in eb:
    if b.name not in GROUPS:
        b.use_deform = False
bpy.ops.object.mode_set(mode='OBJECT')

mesh_obj.parent = arm
mod = mesh_obj.modifiers.new("Armature", 'ARMATURE')
mod.object = arm

for pb in arm.pose.bones:
    pb.rotation_mode = 'XYZ'

# ─────────────────────────── 애니메이션 ───────────────────────────
D = math.radians


def clamp01(x):
    return max(0.0, min(1.0, x))


def ease(x, kind):
    x = clamp01(x)
    if kind == 'l':
        return x
    if kind == 'i':
        return x * x * x
    if kind == 'o':
        return 1 - (1 - x) ** 3
    if kind == 'back':
        c1 = 1.70158
        c3 = c1 + 1
        return 1 + c3 * (x - 1) ** 3 + c1 * (x - 1) ** 2
    return x * x * (3 - 2 * x)   # 'io'


def tl(f, keys):
    """[(frame, value, ease?), ...] 구간 보간"""
    if f <= keys[0][0]:
        return keys[0][1]
    for a, b in zip(keys, keys[1:]):
        if f <= b[0]:
            kind = b[2] if len(b) > 2 else 'io'
            t = ease((f - a[0]) / (b[0] - a[0]), kind)
            return a[1] + (b[1] - a[1]) * t
    return keys[-1][1]


class Pose:
    def __init__(self):
        self.d = {}

    def _get(self, b):
        return self.d.setdefault(b, [Vector((0, 0, 0)), Vector((0, 0, 0)), Vector((1, 1, 1))])

    def add(self, b, l=None, r=None, s=None):
        e = self._get(b)
        if l:
            e[0] += Vector(l)
        if r:
            e[1] += Vector(r)
        if s:
            e[2] = Vector([e[2][i] * s[i] for i in range(3)])


FING = ["index", "middle", "ring", "pinky"]
CURL = (70, 95, 70)     # 주먹 쥘 때 마디별 굽힘 (도)
CLAW = (5, 45, 40)      # 갈퀴 손 (끝마디만 굽힘)
SPREAD = {"index": 1.0, "middle": 0.35, "ring": -0.35, "pinky": -1.0}


def hand_pose(p, curl=0.0, spread=0.0, thumb=0.0, claw=0.0, per=None):
    per = per or {}
    for fn in FING:
        c = per.get(fn, curl)
        for s in range(3):
            p.add(f"{fn}_{s + 1:02d}", r=(CURL[s] * c + CLAW[s] * claw, 0, spread * SPREAD[fn] if s == 0 else 0))
    # 엄지: 로컬 -Z 회전이 손바닥 쪽으로 접기 (+X는 손바닥 앞으로 튀어나옴)
    for s, (kx, kz) in enumerate(((8, 40), (12, 35), (15, 30))):
        p.add(f"thumb_{s + 1:02d}", r=(kx * max(thumb, 0), 0, -kz * thumb))


def spin(p, t):
    """톱니 / 후광 회전 — t는 프레임(회전 각속도 고정, 대칭각의 배수로 루프가 이어진다)"""
    p.add("halo", r=(0, 1.0 * t, 0))
    p.add("halo_inner", r=(0, -0.5 * t, 0))
    p.add("gear_back_a", r=(0, 1.5 * t, 0))
    p.add("gear_back_b", r=(0, -1.8 * t, 0))
    p.add("gear_wrist", r=(0, 1.2 * t, 0))


def breathe(p, f, T=60, amt=1.0):
    ph = 2 * math.pi * f / T
    p.add("root", l=(0, 0, 0.07 * math.sin(ph) * amt))
    p.add("forearm", r=(4 * math.sin(ph + 0.6) * amt, 0, 3 * math.sin(ph) * amt))
    p.add("hand", r=((6 + 3 * math.sin(ph + 1.2)) * amt, 0, 2 * math.cos(ph) * amt))
    for i, fn in enumerate(FING):
        c = (0.16 + 0.08 * math.sin(ph - i * 0.7)) * amt
        for s in range(3):
            p.add(f"{fn}_{s + 1:02d}", r=(CURL[s] * c, 0, 5 * SPREAD[fn] * amt if s == 0 else 0))
    hand_pose(p, thumb=0.2 * amt)


def a_idle(f):
    p = Pose()
    breathe(p, f)
    spin(p, f)
    yaw = tl(f, [(0, 0), (8, 0), (12, 22, 'o'), (26, 22), (30, -18, 'o'), (44, -18), (50, 0), (60, 0)])
    p.add("eye", r=(0, 0, yaw))
    return p


def a_slash(f):
    p = Pose()
    breathe(p, 0)
    spin(p, f)
    s = tl(f, [(0, 0), (10, 1), (13, 1.05), (17, -1, 'o'), (22, -1.1), (36, 0)])
    w, k = max(s, 0), max(-s, 0)
    p.add("root", l=(0, 0.25 * w - 0.4 * k, 0.2 * w + 0.15 * k), r=(0, 0, -10 * k))
    p.add("forearm", r=(-38 * w + 42 * k, 0, 10 * w - 15 * k))
    p.add("hand", r=(-30 * w + 28 * k, 0, 0))
    hand_pose(p, spread=12 * w + 6 * k, claw=min(1.0, w + k))
    p.add("eye", s=(1 + 0.25 * w, 1, 1 + 0.25 * w))
    return p


def a_thrust(f):
    p = Pose()
    breathe(p, 0)
    spin(p, f)
    a = tl(f, [(0, 0), (9, 1), (12, 1.05), (15, 2, 'o'), (20, 2), (30, 0)])
    aim, ext = min(a, 1), max(a - 1, 0)
    p.add("root", l=(0, 0.3 * aim - 0.9 * ext, 0.55 * aim))
    p.add("forearm", r=(70 * aim, 0, 0))
    p.add("hand", r=(14 * aim, 0, 0))
    hand_pose(p, curl=-0.16 * aim, spread=-11 * aim, thumb=0.6 * aim)
    return p


def a_blunt(f):
    p = Pose()
    breathe(p, 0)
    spin(p, f)
    a = tl(f, [(0, 0), (12, 1), (15, 1.05), (18, 2, 'i'), (22, 2), (36, 0)])
    raise_, slam = min(a, 1), max(a - 1, 0)
    fist = tl(f, [(0, 0), (8, 1, 'o'), (28, 1), (36, 0)])
    sq = tl(f, [(0, 0), (17, 0), (18, 1, 'l'), (24, 0, 'o'), (36, 0)])
    p.add("root", l=(0, 0.1 * raise_ - 0.45 * slam, 0.5 * raise_ - 0.65 * slam),
          s=(1 + 0.08 * sq, 1 + 0.08 * sq, 1 - 0.12 * sq))
    p.add("forearm", r=(-25 * raise_ + 65 * slam, 0, 0))
    p.add("hand", r=(-20 * raise_ + 50 * slam, 0, 0))
    hand_pose(p, curl=1.0 * fist - 0.16 * (1 - fist), spread=-5 * fist, thumb=0.8 * fist)
    p.add("halo", l=(0.05 * sq * math.sin(f * 3.0), 0, 0.04 * sq * math.cos(f * 2.3)))
    return p


def a_guard(f):
    p = Pose()
    breathe(p, 0)
    spin(p, f)
    g = tl(f, [(0, 0), (7, 1, 'back'), (23, 1), (30, 0)])
    p.add("root", l=(0, 0.15 * g, 0))
    p.add("forearm", r=(-10 * g, 0, 1.2 * g * math.sin(f * 2.3)))
    p.add("hand", r=(-12 * g, 0, 0))
    hand_pose(p, curl=-0.28 * g, spread=12 * g, thumb=-0.25 * g)
    p.add("halo", s=(1 + 0.25 * g,) * 3)
    p.add("halo_inner", s=(1 + 0.32 * g,) * 3)
    p.add("eye", s=(1 + 0.3 * g,) * 3)
    return p


def a_evade(f):
    p = Pose()
    breathe(p, 0)
    spin(p, f)
    e = tl(f, [(0, 0), (6, 1, 'o'), (14, 1), (24, 0)])
    p.add("root", l=(0, 0.7 * e, 0.35 * e), r=(0, 0, 15 * e))
    p.add("forearm", r=(-22 * e, 0, 0))
    p.add("hand", r=(-10 * e, 0, 0))
    hand_pose(p, curl=0.3 * e, thumb=0.3 * e)
    lag = tl(f, [(0, 0), (6, 0), (10, 1, 'o'), (16, 0), (24, 0)])
    p.add("halo", l=(0, -0.15 * lag, 0))
    p.add("halo_inner", l=(0, -0.15 * lag, 0))
    return p


def a_hit(f):
    p = Pose()
    breathe(p, 0)
    spin(p, f)
    h = tl(f, [(0, 0), (3, 1, 'o'), (20, 0)])
    p.add("root", l=(0.06 * h * math.sin(f * 2.2), 0.28 * h, 0))
    p.add("forearm", r=(-18 * h, 0, 0))
    p.add("hand", r=(-15 * h, 0, 0))
    hand_pose(p, curl=-0.3 * h, spread=12 * h)
    p.add("eye", s=(1, 1, 1 - 0.6 * h))
    p.add("halo", r=(8 * h * math.sin(f * 1.5), 0, 0))
    return p


def a_down(f):
    p = Pose()
    T = 48
    j = tl(f, [(0, 0), (4, 1, 'o'), (10, 0.6), (48, 0.6)])
    fall = tl(f, [(0, 0), (8, 0), (30, 1, 'i'), (35, 0.92, 'o'), (40, 1, 'i'), (T, 1)])
    hf = tl(f, [(0, 0), (14, 0), (34, 1, 'i'), (38, 0.92, 'o'), (42, 1, 'i'), (T, 1)])
    live = 1 - fall
    breathe(p, 0, amt=live)
    sf = f if f <= 8 else 8 + 15 * (1 - (1 - min(1.0, (f - 8) / 30)) ** 2)   # 톱니가 점점 멈춘다
    spin(p, sf)
    p.add("root", l=(0, 0.28 * j * live, -0.62 * fall))
    p.add("forearm", r=(-18 * j * live - 88 * fall, 0, 0))
    p.add("hand", r=(-15 * j * live - 10 * fall, 0, 0))
    hand_pose(p, curl=-0.3 * j * live + 0.55 * fall, spread=10 * j * live + 6 * fall, thumb=0.4 * fall)
    p.add("eye", s=(max(0.05, live),) * 3)
    p.add("halo", l=(0, 0, -1.83 * hf), r=(88 * hf, 0, 0))
    p.add("halo_inner", l=(0, 0, -1.83 * hf), r=(88 * hf, 0, 0))
    return p


ANIMS = [  # (이름, 길이(프레임), 함수)
    ("Idle", 60, a_idle),
    ("Slash", 36, a_slash),
    ("Thrust", 30, a_thrust),
    ("Blunt", 36, a_blunt),
    ("Guard", 30, a_guard),
    ("Evade", 24, a_evade),
    ("Hit", 20, a_hit),
    ("Down", 48, a_down),
]

bpy.context.preferences.edit.keyframe_new_interpolation_type = 'LINEAR'
arm.animation_data_create()
bone_names = [b.name for b in arm.pose.bones]
for name, T, fn in ANIMS:
    arm.animation_data.action = None
    for f in range(T + 1):
        p = fn(f)
        for bn in bone_names:
            pb = arm.pose.bones[bn]
            l, r, s = p.d.get(bn, (Vector((0, 0, 0)), Vector((0, 0, 0)), Vector((1, 1, 1))))
            pb.location = l
            pb.rotation_euler = (D(r[0]), D(r[1]), D(r[2]))
            pb.scale = s
            pb.keyframe_insert("location", frame=f, group=bn)
            pb.keyframe_insert("rotation_euler", frame=f, group=bn)
            pb.keyframe_insert("scale", frame=f, group=bn)
    act = arm.animation_data.action
    act.name = name
    act.use_fake_user = True
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, T
    act.use_cyclic = (name == "Idle")
    print(f"[GodHand] action {name}: {T} frames")

arm.animation_data.action = bpy.data.actions["Idle"]
scene.frame_start, scene.frame_end = 0, 60

print(f"[GodHand] verts={len(me.vertices)} tris~={sum(len(pl.vertices) - 2 for pl in me.polygons)} bones={len(bone_names)}")

bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=FBX_PATH, use_selection=False, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, use_armature_deform_only=False,
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
    bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    mesh_smooth_type='FACE', use_mesh_modifiers=True, path_mode='AUTO')
print("[GodHand] exported", FBX_PATH)
bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
print("[GodHand] saved", BLEND_PATH)
