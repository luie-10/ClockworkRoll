# 용사의 검 (Hero's Sword) — 주인을 잃고 홀로 떠도는 거대한 대검. 한 방 한 방이 무겁다.
# 실행: blender -b -P build_herosword.py -- <fbx 출력 경로> <blend 출력 경로>
#
# 강철 칼날(푸른 룬 홈) + 멈춘 시계가 박힌 황금 코등이 + 가죽 손잡이 + 푸른 보석 폼멜
# + 코등이에 묶인 붉은 리본 두 가닥 + 칼 주위를 도는 수정 조각 6개.
# 정면 = -Y (Unity에서 플레이어 쪽으로 돌린다). 칼날의 넓은 면은 ±X(옆에서 보는 게임 카메라 쪽).
# 애니메이션 이름 = Unit.PlayAnim 트리거: Idle(루프) Slash Thrust Blunt Guard Evade Hit Down
import bpy, bmesh, math, sys
from mathutils import Vector, Matrix

#
# 변형: 세 번째 인자 rusted → 녹슨 검 (RustedSword)
#   녹슨 칼날 · 부러진 칼끝 · 이 빠진 날 · 감긴 사슬 · 바랜 리본 · 꺼져 가는 불씨 빛 · 금 간 보석, 비뚤게 떠 있다.
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FBX_PATH = argv[0] if len(argv) > 0 else "//HeroSword.fbx"
BLEND_PATH = argv[1] if len(argv) > 1 else "//HeroSword.blend"
VARIANT = argv[2] if len(argv) > 2 else "hero"
RUSTED = VARIANT == "rusted"
NAME = "RustedSword" if RUSTED else "HeroSword"
PFX = "RS_" if RUSTED else "HS_"

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30


# ─────────────────────────── 재질 ───────────────────────────
def make_mat(name, color, metallic=0.0, rough=0.5, emit=None, strength=0.0):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1.0)
    m.metallic = metallic
    m.roughness = rough
    b = m.node_tree.nodes.get("Principled BSDF") if m.node_tree else None
    if b:
        b.inputs["Base Color"].default_value = (*color, 1.0)
        b.inputs["Metallic"].default_value = metallic
        b.inputs["Roughness"].default_value = rough
        if emit:
            b.inputs["Emission Color"].default_value = (*emit, 1.0)
            b.inputs["Emission Strength"].default_value = strength
    return m


# 0번(강철)이 Unit의 피격 번쩍임 / 사망 회색이 적용되는 재질
MATS = [
    make_mat("HS_Steel", (0.86, 0.88, 0.93), 0.9, 0.32),
    make_mat("HS_Gold", (1.0, 0.72, 0.28), 1.0, 0.25),
    make_mat("HS_Leather", (0.22, 0.11, 0.06), 0.0, 0.7),
    make_mat("HS_Glow", (0.5, 0.85, 1.0), 0.0, 0.3, emit=(0.35, 0.75, 1.0), strength=5.0),
    make_mat("HS_Ribbon", (0.72, 0.07, 0.08), 0.0, 0.6),
    make_mat("HS_Dial", (0.93, 0.90, 0.82), 0.0, 0.4),
    make_mat("HS_Dark", (0.05, 0.04, 0.04), 0.3, 0.4),
] if not RUSTED else [
    make_mat("RS_Rust", (0.48, 0.27, 0.15), 0.45, 0.85),
    make_mat("RS_Brass", (0.52, 0.38, 0.2), 0.8, 0.6),
    make_mat("RS_Leather", (0.14, 0.08, 0.05), 0.0, 0.85),
    make_mat("RS_Ember", (1.0, 0.45, 0.15), 0.0, 0.4, emit=(1.0, 0.38, 0.1), strength=3.0),
    make_mat("RS_Ribbon", (0.33, 0.12, 0.08), 0.0, 0.9),
    make_mat("RS_Dial", (0.62, 0.55, 0.4), 0.0, 0.7),
    make_mat("RS_Dark", (0.06, 0.05, 0.04), 0.4, 0.6),
]
STEEL, GOLD, LEATHER, GLOW, RIBBON, DIAL, DARK = range(len(MATS))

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
    """with part(...): 안에서 새로 만든 정점(SEEN=0)을 본 하나에 100% 묶고 재질 지정"""
    class Ctx:
        def __enter__(self):
            return self

        def __exit__(self, *a):
            gi = gidx(group)
            new = [v for v in bm.verts if v[SEEN] == 0]
            faces = set()
            for v in new:
                v[SEEN] = 1
                v[DL][gi] = 1.0
                faces.update(v.link_faces)
            for f in faces:
                f.material_index = mat
                f.smooth = smooth
    return Ctx()


def basis(center, normal=(0, 0, 1), scale=(1, 1, 1)):
    n = Vector(normal).normalized()
    rot = Vector((0, 0, 1)).rotation_difference(n).to_matrix().to_4x4()
    return Matrix.Translation(Vector(center)) @ rot @ Matrix.Diagonal((*scale, 1.0))


def cone(head, tail, r1, r2, seg=18):
    head, tail = Vector(head), Vector(tail)
    d = tail - head
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2,
                          depth=d.length, matrix=basis((head + tail) / 2, d))


def sphere(center, r, scale=(1, 1, 1), normal=(0, 0, 1), u=18, v=12):
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=r, matrix=basis(center, normal, scale))


def box(center, size, normal=(0, 0, 1)):
    bmesh.ops.create_cube(bm, size=1.0, matrix=basis(center, normal, size))


def torus(center, normal, R, r, su=36, sv=8, scale=(1, 1, 1)):
    M = basis(center, normal, scale)
    rows = []
    for i in range(su):
        u = 2 * math.pi * i / su
        rows.append([bm.verts.new(M @ Vector(((R + r * math.cos(2 * math.pi * j / sv)) * math.cos(u),
                                               (R + r * math.cos(2 * math.pi * j / sv)) * math.sin(u),
                                               r * math.sin(2 * math.pi * j / sv)))) for j in range(sv)])
    for i in range(su):
        for j in range(sv):
            bm.faces.new((rows[i][j], rows[(i + 1) % su][j], rows[(i + 1) % su][(j + 1) % sv], rows[i][(j + 1) % sv]))


def gear(center, normal, R, teeth, thick):
    M = basis(center, normal)
    r0 = R * 0.82
    prof = []
    a = 2 * math.pi / teeth
    for k in range(teeth):
        for frac, rad in ((0.0, r0), (0.22, R), (0.5, R), (0.72, r0)):
            prof.append((math.cos((k + frac) * a) * rad, math.sin((k + frac) * a) * rad))
    h = thick / 2
    top = [bm.verts.new(M @ Vector((x, y, h))) for x, y in prof]
    bot = [bm.verts.new(M @ Vector((x, y, -h))) for x, y in prof]
    ct, cb = bm.verts.new(M @ Vector((0, 0, h))), bm.verts.new(M @ Vector((0, 0, -h)))
    n = len(prof)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((ct, top[i], top[j]))
        bm.faces.new((cb, bot[j], bot[i]))
        bm.faces.new((top[i], bot[i], bot[j], top[j]))


def loft(sections, cap_top=True, tip=None):
    """같은 꼭짓점 수의 단면 목록(위→아래)을 이어 붙인다. tip이 있으면 마지막 단면을 한 점으로 모은다"""
    rings = [[bm.verts.new(p) for p in sec] for sec in sections]
    n = len(sections[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if cap_top:
        bm.faces.new(list(reversed(rings[0])))
    if tip is not None:
        t = bm.verts.new(tip)
        last = rings[-1]
        for i in range(n):
            bm.faces.new((last[i], t, last[(i + 1) % n]))


def crystal(center, r, h):
    """팔면체 수정 조각 (위아래로 길쭉)"""
    c = Vector(center)
    top, bot = bm.verts.new(c + Vector((0, 0, h))), bm.verts.new(c - Vector((0, 0, h)))
    mid = [bm.verts.new(c + Vector((math.cos(k * math.pi / 2) * r, math.sin(k * math.pi / 2) * r, 0))) for k in range(4)]
    for k in range(4):
        bm.faces.new((top, mid[k], mid[(k + 1) % 4]))
        bm.faces.new((bot, mid[(k + 1) % 4], mid[k]))


# ─────────────────────────── 형태 ───────────────────────────
G = Vector((0, 0, 2.55))          # 손잡이 가운데 = 휘두르는 축
GUARD_Z = 2.30                    # 칼날이 시작하는 높이 (코등이 아래)
TIP_Z = 0.22                      # 칼끝
CLOCK = Vector((0, 0, 2.38))      # 코등이 가운데 시계
POMMEL = Vector((0, 0, 3.02))
ORBIT = Vector((0, 0, 1.55))
RIB_A = Vector((0.07, 0.10, 2.27))
RIB_B = Vector((-0.07, -0.08, 2.27))


def blade_section(z, w, t, front=1.0, back=1.0):
    """칼날 단면: 넓이 w(Y, 앞뒤), 두께 t(X, 카메라 쪽) — 가운데가 두툼한 육각형. front/back = 앞날 · 뒷날이 남은 비율 (이 빠짐)"""
    wf, wb = w / 2 * front, w / 2 * back
    return [Vector(p) for p in ((0, wb, z), (t / 2, min(w * 0.22, wb * 0.8), z), (t / 2, -min(w * 0.22, wf * 0.8), z),
                                (0, -wf, z), (-t / 2, -min(w * 0.22, wf * 0.8), z), (-t / 2, min(w * 0.22, wb * 0.8), z))]


# 칼날
with part("sword", STEEL):
    secs = []
    if not RUSTED:
        N = 14
        for k in range(N):
            s = k / (N - 1)                      # 0 = 코등이, 1 = 칼끝 직전
            z = GUARD_Z + (TIP_Z + 0.22 - GUARD_Z) * s
            w = 0.36 * (1 - 0.18 * s) - (0.10 * max(0.0, (s - 0.8) / 0.2) ** 1.5)
            if k == 0:
                w = 0.40                         # 코등이 밑 리카소
            secs.append(blade_section(z, w, 0.085 * (1 - 0.35 * s)))
        loft(secs, cap_top=True, tip=Vector((0, 0, TIP_Z)))
    else:
        # 녹슨 검: 칼날의 2할을 잃고 비스듬히 부러졌다. 앞날(-Y)은 군데군데 이가 빠졌다
        N = 22
        BREAK = 0.78
        notches = {4: 0.62, 5: 0.7, 9: 0.55, 13: 0.68, 14: 0.75, 17: 0.6}
        for k in range(N):
            s = BREAK * k / (N - 1)
            z = GUARD_Z + (TIP_Z + 0.22 - GUARD_Z) * s
            w = 0.36 * (1 - 0.18 * s)
            if k == 0:
                w = 0.40
            secs.append(blade_section(z, w, 0.085 * (1 - 0.3 * s), front=notches.get(k, 1.0), back=0.9 if k in (7, 15) else 1.0))
        z_end = GUARD_Z + (TIP_Z + 0.22 - GUARD_Z) * BREAK
        loft(secs, cap_top=True, tip=Vector((0, 0.09, z_end - 0.16)))   # 뒷날 쪽으로 비스듬히 부러진 끝
TIP_TOP = TIP_Z if not RUSTED else GUARD_Z + (TIP_Z + 0.22 - GUARD_Z) * 0.78 - 0.16   # 칼끝 높이 (Down에서 땅에 꽂히는 깊이)
# 룬 홈 (양면, 빛나는 선) + 룬 마디 — 녹슨 검은 금 간 자리에만 불씨가 남았다
with part("sword", GLOW):
    for sx in (1, -1):
        x = sx * 0.040
        if not RUSTED:
            box((x, 0, 1.55), (0.012, 0.045, 1.35))
            for k in range(5):
                box((x * 1.05, 0, 2.05 - k * 0.26), (0.014, 0.085, 0.03))
        else:
            for z0, ang in ((2.0, 25), (1.55, -30), (1.2, 15)):
                d = Vector((0, math.sin(math.radians(ang)), math.cos(math.radians(ang))))
                box((x, 0.02, z0), (0.012, 0.022, 0.16), normal=d)
if RUSTED:
    # 칼날을 휘감은 끊어진 사슬 (봉인)
    with part("sword", DARK):
        for k in range(9):
            a = k * 0.85
            p = Vector((math.cos(a) * 0.075, math.sin(a) * 0.2, 2.1 - k * 0.075))
            nrm = (1, 0.2, 0.4) if k % 2 == 0 else (0, 1, 0.4)
            torus(p, nrm, 0.055, 0.014, su=14, sv=5)
        torus(Vector((0.05, -0.24, 1.36)), (0, 1, 0.2), 0.05, 0.013, su=14, sv=5)   # 끊어져 늘어진 끝
        torus(Vector((0.05, -0.25, 1.27)), (1, 0, 0.1), 0.05, 0.013, su=14, sv=5)
# 코등이: 앞뒤(Y)로 뻗은 날개, 끝이 위로 휜다
with part("sword", GOLD):
    box(CLOCK, (0.16, 0.30, 0.16))
    for sy in (1, -1):
        cone(CLOCK + Vector((0, sy * 0.12, 0)), CLOCK + Vector((0, sy * 0.48, 0.05)), 0.075, 0.05, seg=12)
        cone(CLOCK + Vector((0, sy * 0.48, 0.05)), CLOCK + Vector((0, sy * 0.66, 0.22)), 0.05, 0.0, seg=12)
        sphere(CLOCK + Vector((0, sy * 0.48, 0.05)), 0.065, u=12, v=8)
    torus(CLOCK, (1, 0, 0), 0.20, 0.03, su=40)                       # 시계 테두리
    cone(Vector((0, 0, GUARD_Z + 0.03)), Vector((0, 0, GUARD_Z - 0.12)), 0.12, 0.06, seg=6)   # 칼날을 무는 쐐기
with part("sword", DIAL):
    cone(CLOCK + Vector((-0.07, 0, 0)), CLOCK + Vector((0.07, 0, 0)), 0.19, 0.19, seg=32)
with part("sword", DARK):
    for sx in (1, -1):
        for k in range(12):
            a = k * math.pi / 6
            d = Vector((0, math.sin(a), math.cos(a)))
            L = 0.045 if k % 3 == 0 else 0.025
            box(CLOCK + Vector((sx * 0.072, 0, 0)) + d * 0.155, (0.006, 0.012, L), normal=d)
with part("sword", GOLD):
    for sx in (1, -1):
        sphere(CLOCK + Vector((sx * 0.08, 0, 0)), 0.02, u=10, v=6)
# 시곗바늘 (양면) — 본으로 돈다
with part("clock_min", DARK):
    for sx in (1, -1):
        box(CLOCK + Vector((sx * 0.078, 0, 0.065)), (0.008, 0.016, 0.14))
with part("clock_hour", GOLD):
    for sx in (1, -1):
        box(CLOCK + Vector((sx * 0.084, 0, 0.04)), (0.008, 0.024, 0.085))
# 손잡이 + 폼멜
with part("sword", LEATHER):
    cone(Vector((0, 0, 2.46)), Vector((0, 0, 2.92)), 0.05, 0.045, seg=16)
with part("sword", GOLD):
    for k in range(5):
        torus(Vector((0, 0, 2.50 + k * 0.095)), (0, 0, 1), 0.052, 0.009, su=20, sv=6)
    torus(Vector((0, 0, 2.93)), (0, 0, 1), 0.06, 0.016, su=20, sv=6)
    for k in range(4):   # 보석 받침 발톱
        a = k * math.pi / 2 + math.pi / 4
        d = Vector((math.cos(a), math.sin(a), 0))
        cone(POMMEL + d * 0.035 - Vector((0, 0, 0.07)), POMMEL + d * 0.085 + Vector((0, 0, 0.03)), 0.018, 0.006, seg=6)
    cone(POMMEL + Vector((0, 0, 0.07)), POMMEL + Vector((0, 0, 0.16)), 0.03, 0.0, seg=8)
with part("gem", GLOW, smooth=False):
    sphere(POMMEL, 0.075, scale=(1, 1, 1.25), u=8, v=6)
# 리본 두 가닥 (얇은 판 4마디)
RIB_SEG = 0.22
for name, base, w in (("ribbon_a", RIB_A, 0.10), ("ribbon_b", RIB_B, 0.085)):
    for s in range(4):
        z = base.z - s * RIB_SEG
        with part(f"{name}_{s + 1:02d}", RIBBON):
            box((base.x, base.y, z - RIB_SEG / 2), (0.012, w * (1 - 0.1 * s), RIB_SEG * 1.02))
    with part(f"{name}_04", RIBBON):   # 끝이 갈라진 꼬리
        for sy in (1, -1):
            cone((base.x, base.y + sy * w * 0.2, base.z - 4 * RIB_SEG + 0.01),
                 (base.x, base.y + sy * w * 0.32, base.z - 4 * RIB_SEG - 0.09), 0.022, 0.0, seg=4)
with part("sword", GOLD):   # 리본 매듭
    sphere(RIB_A + Vector((0, 0, 0.01)), 0.035, u=10, v=6)
    sphere(RIB_B + Vector((0, 0, 0.01)), 0.03, u=10, v=6)
# 도는 수정 조각 6개 + 빛 고리
with part("orbit", GLOW, smooth=False):
    for k in range(6):
        a = k * math.pi / 3
        crystal(ORBIT + Vector((math.cos(a) * 0.62, math.sin(a) * 0.62, 0.08 * math.sin(3 * a))), 0.05, 0.13)
# 충격파 고리 (평소엔 0 크기 — 내려찍을 때만 퍼진다)
with part("shock", GLOW, smooth=False):
    torus(Vector((0, 0, 0.03)), (0, 0, 1), 1.0, 0.035, su=48, sv=4, scale=(1, 1, 0.5))
    for k in range(16):   # 옆에서 봐도 보이게 높이 솟는 빛 가시
        a = k * math.pi / 8
        d = Vector((math.cos(a), math.sin(a), 0))
        h = 0.55 if k % 2 == 0 else 0.35
        cone(d * 0.92, d * 1.08 + Vector((0, 0, h)), 0.07, 0.0, seg=4)

assert all(len(v[DL]) == 1 for v in bm.verts), "가중치가 없거나 둘 이상인 정점"
bm.verts.layers.int.remove(SEEN)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for e in bm.edges:
    if e.is_manifold and e.calc_face_angle(0) > math.radians(38):
        e.smooth = False

me = bpy.data.meshes.new(NAME + "_Mesh")
bm.to_mesh(me)
bm.free()
for m in MATS:
    me.materials.append(m)
mesh_obj = bpy.data.objects.new(NAME + "_Mesh", me)
scene.collection.objects.link(mesh_obj)
for g in GROUPS:
    mesh_obj.vertex_groups.new(name=g)

# ─────────────────────────── 뼈대 ───────────────────────────
arm = bpy.data.objects.new(NAME, bpy.data.armatures.new(NAME + "_Rig"))
scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.data.edit_bones
UP, FRONT = (0, 0, 1), (0, -1, 0)


def bone(name, head, tail, parent=None, roll_to=FRONT):
    b = eb.new(name)
    b.head, b.tail = Vector(head), Vector(tail)
    b.align_roll(Vector(roll_to))
    if parent:
        b.parent = eb[parent]
        b.use_connect = (Vector(head) - eb[parent].tail).length < 1e-5
    return b


bone("root", (0, 0, 0), (0, 0.4, 0), roll_to=UP)
bone("facing", (0, -0.5, 0), (0, -0.8, 0), "root", roll_to=UP)   # 정면 표식 (Unity가 방향을 맞출 때 씀)
bone("sword", G, G + Vector((0, 0, 0.45)), "root")                # 손잡이 축: local X 회전 = 앞뒤로 휘두르기
bone("gem", POMMEL, POMMEL + Vector((0, 0, 0.12)), "sword")
bone("clock_min", CLOCK, CLOCK + Vector((0.12, 0, 0)), "sword", roll_to=UP)
bone("clock_hour", CLOCK, CLOCK + Vector((0.12, 0, 0)), "sword", roll_to=UP)
for name, base in (("ribbon_a", RIB_A), ("ribbon_b", RIB_B)):
    parent = "sword"
    for s in range(4):
        h = base - Vector((0, 0, s * RIB_SEG))
        bn = f"{name}_{s + 1:02d}"
        bone(bn, h, h - Vector((0, 0, RIB_SEG)), parent)
        parent = bn
bone("orbit", ORBIT, ORBIT + Vector((0, 0, 0.2)), "root")
bone("shock", (0, 0, 0.03), (0, 0, 0.3), "root")
for b in eb:
    if b.name not in GROUPS:
        b.use_deform = False
bpy.ops.object.mode_set(mode='OBJECT')

mesh_obj.parent = arm
mesh_obj.modifiers.new("Armature", 'ARMATURE').object = arm
for pb in arm.pose.bones:
    pb.rotation_mode = 'XYZ'


# ─────────────────────────── 애니메이션 ───────────────────────────
def ease(x, kind):
    x = max(0.0, min(1.0, x))
    if kind == 'l':
        return x
    if kind == 'i':
        return x * x * x
    if kind == 'o':
        return 1 - (1 - x) ** 3
    if kind == 'o5':
        return 1 - (1 - x) ** 5
    if kind == 'back':
        c1 = 1.70158
        return 1 + (c1 + 1) * (x - 1) ** 3 + c1 * (x - 1) ** 2
    return x * x * (3 - 2 * x)


def tl(f, keys):
    if f <= keys[0][0]:
        return keys[0][1]
    for a, b in zip(keys, keys[1:]):
        if f <= b[0]:
            t = ease((f - a[0]) / (b[0] - a[0]), b[2] if len(b) > 2 else 'io')
            return a[1] + (b[1] - a[1]) * t
    return keys[-1][1]


class Core:
    """한 프레임의 큰 동작 값 — 리본은 몇 프레임 전 값과의 차이로 뒤따라 흔들린다"""
    def __init__(self, **kw):
        self.rl = (0.0, 0.0, 0.0)   # root 위치
        self.yaw = 0.0              # root 수직축 회전
        self.th = 0.0               # 칼 앞뒤 회전 (+ = 칼끝이 뒤로, - = 칼끝이 앞으로)
        self.tw = 0.0               # 칼 비틀기 (세로축)
        self.rollz = 0.0            # 칼 옆 기울기
        self.orb_l = (0.0, 0.0, 0.0)
        self.orb_s = 1.0
        self.orb_spin = 0.0
        self.gem = 1.0
        self.shock = 0.0
        self.clock = 0.0            # 분침 각도
        self.hour = 0.0
        self.limp = 0.0             # 1 = 리본이 축 늘어짐
        self.__dict__.update(kw)


DEPTH = TIP_TOP - TIP_Z   # 부러진 칼은 짧으니 땅에 닿으려면 그만큼 더 내려와야 한다
CROOK = (5.0, 7.0) if RUSTED else (0.0, 0.0)   # 녹슨 검은 비뚤게 떠 있다 (앞뒤, 옆)


def idle_core(f, amt=1.0):
    ph = 2 * math.pi * f / 60
    return dict(rl=(0, 0.03 * math.sin(ph) * amt, 0.09 * math.sin(ph) * amt),
                th=CROOK[0] + 3.5 * math.sin(ph + 0.8) * amt + (1.5 * math.sin(2 * math.pi * 19 * f / 60) * amt if RUSTED else 0),
                tw=6 * math.sin(ph) * amt, rollz=CROOK[1] + 2 * math.cos(ph) * amt,
                orb_l=(0, 0, 0.06 * math.sin(ph + 1.5) * amt), orb_spin=6.0 * f, clock=-6.0 * f,
                gem=1 + 0.12 * math.sin(2 * ph) * amt)


def c_idle(f):
    return Core(**idle_core(f))


def c_slash(f):
    # 머리 위로 크게 들어 올렸다가(뒤) 앞으로 무겁게 내려 벤다
    th = tl(f, [(0, 0), (14, 165, 'io'), (19, 172), (24, -105, 'o5'), (30, -112), (46, 0)])
    k = tl(f, [(0, 0), (19, 0), (23, 1, 'o'), (30, 1), (46, 0)])
    w = tl(f, [(0, 0), (14, 1), (19, 1), (23, 0), (46, 0)])
    base = idle_core(0)
    base.update(rl=(0, 0.25 * w - 0.75 * k, 0.45 * w - 0.25 * k), th=th, yaw=-12 * k,
                orb_spin=6.0 * f, clock=-6.0 * f, gem=1 + 0.5 * w)
    return Core(**base)


def c_thrust(f):
    # 칼끝을 앞으로 겨눈 채 뒤로 당겼다가 크게 찌른다
    aim = tl(f, [(0, 0), (10, 1, 'io'), (30, 1), (42, 0)])
    lunge = tl(f, [(0, 0), (12, -0.6, 'io'), (17, -0.65), (21, 1.6, 'o5'), (28, 1.6), (42, 0)])
    base = idle_core(0)
    base.update(rl=(0, -0.0 - 0.9 * lunge * (lunge > 0) + 0.5 * (-lunge) * (lunge < 0), 0.15 * aim),
                th=-92 * aim, tw=0, orb_spin=6.0 * f, clock=-6.0 * f, gem=1 + 0.4 * aim)
    # 칼이 수평이 되면 손잡이 축이 높아 칼끝이 너무 위로 간다 → 몸을 낮춘다
    rl = list(base["rl"])
    rl[2] -= 1.05 * aim
    base["rl"] = tuple(rl)
    return Core(**base)


def c_blunt(f):
    # 높이 솟구쳤다가 칼끝부터 땅에 내리꽂는다 → 충격파
    up = tl(f, [(0, 0), (14, 1, 'o'), (19, 1.05), (23, -0.42, 'i'), (34, -0.42), (48, 0)])
    th = tl(f, [(0, 0), (14, 12), (19, 14), (23, -4, 'i'), (34, -4), (48, 0)])
    shock = tl(f, [(0, 0), (22, 0), (23, 0.3, 'l'), (31, 1.9, 'o'), (35, 0, 'i'), (48, 0)])
    sq = tl(f, [(0, 0), (22, 0), (23, 1, 'l'), (28, 0, 'o'), (48, 0)])
    base = idle_core(0)
    base.update(rl=(0.03 * sq * math.sin(f * 2.7), 0.15 * max(up, 0), 1.0 * up - DEPTH * max(0.0, -up) / 0.42), th=th,
                orb_l=(0, 0, -0.6 * sq), orb_s=1 + 0.4 * sq, orb_spin=6.0 * f + 30 * sq,
                shock=shock, clock=-6.0 * f, gem=1 + 0.6 * max(up, 0) + 0.5 * sq)
    return Core(**base)


def c_guard(f):
    # 칼을 세워 넓은 면으로 막는다. 수정 조각이 앞으로 모여 방패가 된다
    g = tl(f, [(0, 0), (7, 1, 'back'), (24, 1), (32, 0)])
    base = idle_core(0)
    base.update(rl=(0, 0.2 * g, 0.1 * g), th=-8 * g, tw=90 * g, rollz=1.2 * g * math.sin(f * 2.1),
                orb_l=(0, -0.55 * g, 0.6 * g), orb_s=1 - 0.35 * g, orb_spin=6.0 * f + 14 * f * g,
                clock=-6.0 * f, gem=1 + 0.3 * g)
    return Core(**base)


def c_evade(f):
    # 뒤로 튀어 오르며 한 바퀴 공중제비
    e = tl(f, [(0, 0), (8, 1, 'o'), (16, 1), (26, 0)])
    flip = tl(f, [(0, 0), (2, 0), (14, 360, 'io'), (26, 360)])
    base = idle_core(0)
    base.update(rl=(0, 0.9 * e, 0.6 * e), th=flip, orb_spin=6.0 * f, clock=-6.0 * f)
    return Core(**base)


def c_hit(f):
    h = tl(f, [(0, 0), (3, 1, 'o'), (22, 0)])
    base = idle_core(0)
    base.update(rl=(0.05 * h * math.sin(f * 2.5), 0.35 * h, 0.05 * h), th=22 * h, rollz=6 * h * math.sin(f * 1.7),
                orb_spin=6.0 * f, clock=-6.0 * f + 25 * h * math.sin(f * 3), hour=12 * h * math.sin(f * 2),
                gem=1 - 0.4 * h)
    return Core(**base)


def c_down(f):
    # 힘이 빠져 휘청이다가 칼끝부터 땅에 꽂혀 비스듬히 선다 (주인 잃은 검의 무덤)
    live = 1 - tl(f, [(0, 0), (10, 0), (30, 1)])
    wob = tl(f, [(0, 0), (4, 1, 'o'), (14, 0.5), (24, 0)])
    drop = tl(f, [(0, 0), (16, 0), (27, 1, 'i'), (31, 0.94, 'o'), (35, 1, 'i'), (50, 1)])
    tilt = tl(f, [(0, 0), (16, 0), (30, 1, 'o'), (34, 0.9), (50, 1)])
    orb = tl(f, [(0, 0), (12, 0), (26, 1, 'i'), (30, 0.95, 'o'), (34, 1), (50, 1)])
    base = idle_core(f, amt=live)
    base.update(rl=(0, 0.3 * wob * live, -(0.62 + DEPTH) * drop), th=18 * wob * live - 14 * tilt, rollz=9 * tilt,
                orb_l=(0, 0, -1.48 * orb), orb_s=1 + 0.35 * orb,
                orb_spin=6.0 * (f if f < 12 else 12 + 10 * (1 - (1 - min(1, (f - 12) / 25)) ** 2)),
                clock=-6.0 * min(f, 12), gem=max(0.05, 1 - drop), limp=tilt)
    return Core(**base)


def build_pose(cfn, f, lag=3):
    c, p = cfn(f), cfn(f - lag)
    out = {}
    out["root"] = (c.rl, (0, 0, c.yaw), (1, 1, 1))
    out["sword"] = ((0, 0, 0), (c.th, c.tw, c.rollz), (1, 1, 1))
    out["gem"] = ((0, 0, 0), (0, 0, 0), (c.gem,) * 3)
    out["clock_min"] = ((0, 0, 0), (0, c.clock, 0), (1, 1, 1))
    out["clock_hour"] = ((0, 0, 0), (0, -60 + c.hour, 0), (1, 1, 1))
    # 위를 향한 본의 로컬 축: x = X, y = Z(위), z = -Y(앞) → 월드 (x, y, z) 이동을 로컬로 바꾼다
    ox, oy, oz = c.orb_l
    out["orbit"] = ((ox, oz, -oy), (0, c.orb_spin, 0), (c.orb_s,) * 3)
    s = max(c.shock, 0.001)
    out["shock"] = ((0, 0, 0), (0, 0, 0), (s, s, s))
    # 리본: 칼이 돈 만큼 반대로 뒤처지고, 몸이 움직인 반대쪽으로 날린다 + 늘 잔물결
    # 리본 본(아래를 향함)의 로컬 +X 회전 = 리본 끝이 앞(-Y)으로. 칼이 +dth 돌면 리본은 상대적으로 +dth 쪽으로 뒤처진다
    dth = c.th - p.th
    vel_y = (c.rl[1] - p.rl[1]) / lag
    for name, ph0 in (("ribbon_a", 0.0), ("ribbon_b", 1.7)):
        for sgi in range(4):
            wave = (9 + 4 * sgi) * math.sin(2 * math.pi * f / 30 - sgi * 0.9 + ph0) * (1 - c.limp)
            drag = max(-55, min(55, dth * 0.35 + vel_y * 140))
            rx = wave + drag * (0.6 + 0.25 * sgi) + (8 if sgi == 0 else 0) * (1 - c.limp)
            out[f"{name}_{sgi + 1:02d}"] = ((0, 0, 0), (rx, 0, 4 * math.sin(f * 0.21 + sgi + ph0) * (1 - c.limp)), (1, 1, 1))
    return out


ANIMS = [("Idle", 60, c_idle), ("Slash", 46, c_slash), ("Thrust", 42, c_thrust), ("Blunt", 48, c_blunt),
         ("Guard", 32, c_guard), ("Evade", 26, c_evade), ("Hit", 22, c_hit), ("Down", 50, c_down)]

bpy.context.preferences.edit.keyframe_new_interpolation_type = 'LINEAR'
arm.animation_data_create()
names = [b.name for b in arm.pose.bones]
R = math.radians
for name, T, cfn in ANIMS:
    arm.animation_data.action = None
    for f in range(T + 1):
        pose = build_pose(cfn, f)
        for bn in names:
            pb = arm.pose.bones[bn]
            l, r, s = pose.get(bn, ((0, 0, 0), (0, 0, 0), (1, 1, 1)))
            pb.location = l
            pb.rotation_euler = (R(r[0]), R(r[1]), R(r[2]))
            pb.scale = s
            for prop in ("location", "rotation_euler", "scale"):
                pb.keyframe_insert(prop, frame=f, group=bn)
    act = arm.animation_data.action
    act.name = name
    act.use_fake_user = True
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, T
    act.use_cyclic = name == "Idle"
    print(f"[{NAME}] action {name}: {T} frames")

arm.animation_data.action = bpy.data.actions["Idle"]
scene.frame_start, scene.frame_end = 0, 60
print(f"[{NAME}] verts={len(me.vertices)} bones={len(names)}")

bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=FBX_PATH, use_selection=False, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, use_armature_deform_only=False,
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
    bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    mesh_smooth_type='FACE', use_mesh_modifiers=True, path_mode='AUTO')
print(f"[{NAME}] exported", FBX_PATH)
bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
