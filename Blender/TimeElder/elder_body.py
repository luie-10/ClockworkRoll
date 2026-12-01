# 시간 영감 (Time Elder) — 거꾸로 가는 괘종시계 영감. build_timeelder.py가 공용 도구 뒤에 이 파일을 붙여 실행한다.
#
# 키 큰 호두나무 괘종시계가 늙은 영감이 되었다. 옆면(게임 카메라 쪽) 양쪽에 문자판 얼굴 — 눈 · 흰 눈썹 · 콧수염 · 긴 흰 수염,
# 시곗바늘은 늘 거꾸로 돈다. 몸통 창 안쪽에서 빛을 받는 추가 흔들리고, 한 손에는 분침 모양 지팡이, 등 뒤에는 거꾸로 도는 톱니.
# 정면 = -Y (Unity에서 플레이어 쪽으로 돌린다). 옆면 = ±X (화면에 보이는 쪽).
# 애니메이션: Idle Slash Thrust Blunt Guard Evade Hit Down + Rewind(역행 연출)

MATS = [
    make_mat("EL_Wood", (0.33, 0.17, 0.08), 0.0, 0.45),
    make_mat("EL_Gold", (1.0, 0.74, 0.3), 1.0, 0.28),
    make_mat("EL_Dial", (0.94, 0.9, 0.8), 0.0, 0.4),
    make_mat("EL_Dark", (0.05, 0.04, 0.04), 0.2, 0.5),
    make_mat("EL_White", (0.95, 0.94, 0.9), 0.0, 0.85),
    make_mat("EL_Glow", (0.55, 0.92, 1.0), 0.0, 0.3, emit=(0.4, 0.85, 1.0), strength=4.0),
    make_mat("EL_WoodDark", (0.18, 0.09, 0.04), 0.0, 0.5),
]
WOOD, GOLD, DIAL, DARK, WHITE, GLOW, WOODD = range(len(MATS))

TRUNK_Z0, TRUNK_Z1 = 0.42, 1.55
HOOD_C = Vector((0, 0, 1.86))
DIAL_R = 0.27
SX = 0.26                      # 옆면(문자판)이 놓이는 X
PEND_PIVOT = Vector((0, 0, 1.30))
SHOULDER = 1.42

# 받침 + 발
with part("body", WOOD):
    box((0, 0, 0.27), (0.56, 0.82, 0.26))
    box((0, 0, 0.44), (0.5, 0.74, 0.06))
with part("body", GOLD):
    for sx in (1, -1):
        for sy in (1, -1):
            sphere((sx * 0.2, sy * 0.3, 0.08), 0.075, u=12, v=8)
        box((sx * 0.282, 0, 0.27), (0.012, 0.7, 0.03))
# 몸통 (창이 난 허리) + 몸통 위아래 띠
with part("body", WOOD):
    box((0, 0, (TRUNK_Z0 + TRUNK_Z1) / 2), (0.44, 0.6, TRUNK_Z1 - TRUNK_Z0))
with part("body", WOODD):
    for sx in (1, -1):
        box((sx * 0.222, 0, 0.97), (0.012, 0.42, 0.78))         # 창 테
with part("body", GLOW):
    for sx in (1, -1):
        box((sx * 0.226, 0, 0.97), (0.01, 0.34, 0.7))           # 빛나는 창 (추가 비친다)
with part("body", GOLD):
    for z in (TRUNK_Z0 + 0.03, TRUNK_Z1 - 0.03):
        box((0, 0, z), (0.47, 0.64, 0.035))
# 추: 창 바깥에 붙어 흔들린다 (양쪽)
with part("pendulum", GOLD):
    for sx in (1, -1):
        x = sx * 0.236
        box((x, 0, PEND_PIVOT.z - 0.27), (0.012, 0.025, 0.52))
        cone((x - sx * 0.012, 0, PEND_PIVOT.z - 0.56), (x + sx * 0.012, 0, PEND_PIVOT.z - 0.56), 0.11, 0.11, seg=24)
with part("pendulum", GLOW):
    for sx in (1, -1):
        cone((sx * 0.236, 0, PEND_PIVOT.z - 0.56), (sx * 0.252, 0, PEND_PIVOT.z - 0.56), 0.06, 0.06, seg=16)

# 머리 (후드): 상자 + 아치 지붕 + 꼭대기 장식
with part("head", WOOD):
    box(HOOD_C, (0.5, 0.78, 0.66))
    cone(HOOD_C + Vector((-0.25, 0, 0.33)), HOOD_C + Vector((0.25, 0, 0.33)), 0.39, 0.39, seg=32)   # 아치 (X축 반원통)
with part("head", WOODD):
    box(HOOD_C + Vector((0, 0, -0.35)), (0.54, 0.82, 0.06))
with part("head", GOLD):
    sphere(HOOD_C + Vector((0, 0, 0.78)), 0.07, u=12, v=8)
    cone(HOOD_C + Vector((0, 0, 0.8)), HOOD_C + Vector((0, 0, 0.98)), 0.035, 0.0, seg=8)
    for sy in (1, -1):
        sphere(HOOD_C + Vector((0, sy * 0.36, 0.42)), 0.05, u=10, v=6)
# 양쪽 문자판 얼굴
for sx in (1, -1):
    face = Vector((sx * SX, 0, HOOD_C.z - 0.04))
    nrm = (sx, 0, 0)
    with part("head", DIAL):
        cone(face - Vector((sx * 0.01, 0, 0)), face + Vector((sx * 0.02, 0, 0)), DIAL_R, DIAL_R, seg=36)
    with part("head", GOLD):
        torus(face + Vector((sx * 0.02, 0, 0)), nrm, DIAL_R + 0.012, 0.022, su=40, sv=6)
    with part("head", DARK):
        for k in range(12):
            a = k * math.pi / 6
            d = Vector((0, math.sin(a), math.cos(a)))
            box(face + Vector((sx * 0.024, 0, 0)) + d * (DIAL_R - 0.04), (0.006, 0.014, 0.05 if k % 3 == 0 else 0.028), normal=d)
    # 눈 (문자판 위쪽) · 흰 눈썹 · 콧수염 · 긴 수염
    with part("head", WHITE):
        for sy in (1, -1):
            sphere(face + Vector((sx * 0.03, sy * 0.09, 0.1)), 0.048, scale=(0.6, 1, 1.15), u=12, v=8)
    with part("eyes", DARK):
        for sy in (1, -1):
            sphere(face + Vector((sx * 0.055, sy * 0.085, 0.09)), 0.022, scale=(0.5, 1, 1.2), u=10, v=6)
    with part("brows", WHITE):
        for sy in (1, -1):
            box(face + Vector((sx * 0.045, sy * 0.1, 0.19)), (0.03, 0.12, 0.035), normal=(0, -sy * 0.35, 1))
    with part("head", WHITE):
        for sy in (1, -1):
            sphere(face + Vector((sx * 0.05, sy * 0.07, -0.08)), 0.05, scale=(0.6, 1.4, 0.7), u=12, v=8)
        sphere(face + Vector((sx * 0.04, 0, -0.03)), 0.03, scale=(0.6, 1, 1), u=10, v=6)   # 코 (축 뚜껑)
    BEARD = [face + Vector((sx * 0.03, 0, -0.14 - k * 0.15)) for k in range(4)]
    for k in range(3):
        with part(f"beard_{k + 1:02d}", WHITE):
            cone(BEARD[k], BEARD[k + 1] + Vector((sx * 0.01, 0, 0)), 0.13 - k * 0.035, 0.1 - k * 0.035, seg=14)
            sphere(BEARD[k], 0.13 - k * 0.035, scale=(0.5, 1, 1), u=12, v=8)
    with part("beard_03", WHITE):
        cone(BEARD[3], BEARD[3] + Vector((0, 0, -0.12)), 0.035, 0.0, seg=10)
    # 시곗바늘 (거꾸로 돈다)
    with part("hand_min", DARK):
        box(face + Vector((sx * 0.035, 0, 0.09)), (0.008, 0.02, 0.2))
    with part("hand_hour", GOLD):
        box(face + Vector((sx * 0.042, 0, 0.055)), (0.008, 0.03, 0.12))

# 팔 (양쪽, 앞으로 내민 늙은 팔 + 흰 장갑) · 분침 모양 지팡이 (왼팔)
ARM = {}
for side, sx in (("l", -1), ("r", 1)):
    sh = Vector((sx * 0.29, -0.06, SHOULDER))
    el = Vector((sx * 0.33, -0.2, SHOULDER - 0.27))
    hd = Vector((sx * 0.33, -0.38, SHOULDER - 0.45))
    ARM[side] = (sh, el, hd)
    with part(f"arm_{side}_up", WOOD):
        cone(sh, el, 0.065, 0.055, seg=12)
        sphere(sh, 0.075, u=12, v=8)
    with part(f"arm_{side}_low", WOOD):
        cone(el, hd, 0.055, 0.045, seg=12)
        sphere(el, 0.058, u=10, v=6)
    with part(f"arm_{side}_low", WHITE):
        sphere(hd, 0.075, scale=(1, 1.1, 0.9), u=12, v=8)
    with part(f"arm_{side}_low", GOLD):
        torus(el + (hd - el) * 0.75, (hd - el), 0.05, 0.012, su=16, sv=5)
sh, el, hd = ARM["l"]
CANE_TOP, CANE_BOT = hd + Vector((0, -0.02, 0.32)), Vector((hd.x, hd.y - 0.08, 0.04))
with part("arm_l_low", GOLD):
    box((CANE_TOP + CANE_BOT) / 2, (0.03, 0.035, (CANE_TOP - CANE_BOT).length), normal=(CANE_TOP - CANE_BOT))
    cone(CANE_TOP, CANE_TOP + Vector((0, 0, 0.18)), 0.07, 0.0, seg=4)                 # 분침 화살촉
    torus(CANE_TOP - Vector((0, 0, 0.1)), (1, 0, 0), 0.05, 0.012, su=16, sv=5)       # 평형추 고리

# 등 뒤에서 거꾸로 도는 톱니 셋
GEARS_C = HOOD_C + Vector((0, 0.42, 0.05))
with part("gears", GOLD, smooth=False):
    gear(GEARS_C, (0, 1, 0), 0.24, 14, 0.035)
with part("gears", DARK, smooth=False):
    gear(GEARS_C + Vector((0.0, 0.02, -0.36)), (0, 1, 0), 0.15, 10, 0.03)
    gear(GEARS_C + Vector((0.0, 0.02, 0.33)), (0, 1, 0), 0.12, 9, 0.03)
# 역행 고리 (평소 0 크기 — 역행 연출에서 펼쳐진다)
with part("rewind_ring", GLOW, smooth=False):
    torus(Vector((0, 0, 0.04)), (0, 0, 1), 1.0, 0.03, su=48, sv=4, scale=(1, 1, 0.5))
    for k in range(12):
        a = k * math.pi / 6
        d = Vector((math.cos(a), math.sin(a), 0))
        box(d * 1.12 + Vector((0, 0, 0.04)), (0.03, 0.12 if k % 3 == 0 else 0.07, 0.02), normal=(0, 0, 1))

assert all(len(v[DL]) == 1 for v in bm.verts), "가중치가 없거나 둘 이상인 정점"
bm.verts.layers.int.remove(SEEN)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for e in bm.edges:
    if e.is_manifold and e.calc_face_angle(0) > math.radians(38):
        e.smooth = False
me = bpy.data.meshes.new("TimeElder_Mesh")
bm.to_mesh(me)
bm.free()
for m in MATS:
    me.materials.append(m)
mesh_obj = bpy.data.objects.new("TimeElder_Mesh", me)
scene.collection.objects.link(mesh_obj)
for g in GROUPS:
    mesh_obj.vertex_groups.new(name=g)

# ─────────────────────────── 뼈대 ───────────────────────────
arm = bpy.data.objects.new("TimeElder", bpy.data.armatures.new("TimeElder_Rig"))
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
    return b


bone("root", (0, 0, 0), (0, 0.4, 0), roll_to=UP)
bone("facing", (0, -0.5, 0), (0, -0.8, 0), "root", roll_to=UP)
bone("body", (0, 0, 0.3), (0, 0, 1.5), "root")                      # 받침에서 일어선 축: local X 회전 = 앞뒤로 숙임
bone("head", (0, 0, 1.52), (0, 0, 2.2), "body")
bone("eyes", HOOD_C + Vector((0, 0, 0.05)), HOOD_C + Vector((0, 0, 0.2)), "head")
bone("brows", HOOD_C + Vector((0, 0, 0.15)), HOOD_C + Vector((0, 0, 0.3)), "head")
FACE_C = Vector((0, 0, HOOD_C.z - 0.04))
bone("hand_min", FACE_C, FACE_C + Vector((0.15, 0, 0)), "head", roll_to=UP)
bone("hand_hour", FACE_C, FACE_C + Vector((0.15, 0, 0)), "head", roll_to=UP)
bone("beard_01", (0, 0, HOOD_C.z - 0.18), (0, 0, HOOD_C.z - 0.33), "head")
bone("beard_02", (0, 0, HOOD_C.z - 0.33), (0, 0, HOOD_C.z - 0.48), "beard_01")
bone("beard_03", (0, 0, HOOD_C.z - 0.48), (0, 0, HOOD_C.z - 0.63), "beard_02")
bone("pendulum", PEND_PIVOT, PEND_PIVOT - Vector((0, 0, 0.5)), "body")
for side in ("l", "r"):
    sh, el, hd = ARM[side]
    bone(f"arm_{side}_up", sh, el, "body")
    bone(f"arm_{side}_low", el, hd, f"arm_{side}_up")
bone("gears", GEARS_C, GEARS_C + Vector((0, 0.15, 0)), "head", roll_to=UP)
bone("rewind_ring", (0, 0, 0.04), (0, 0, 0.3), "root")
for b in eb:
    if b.name not in GROUPS:
        b.use_deform = False
bpy.ops.object.mode_set(mode='OBJECT')
mesh_obj.parent = arm
mesh_obj.modifiers.new("Armature", 'ARMATURE').object = arm
for pb in arm.pose.bones:
    pb.rotation_mode = 'XYZ'


# ─────────────────────────── 애니메이션 ───────────────────────────
# 위로 선 본(body · head · 수염 · 추): local X 회전 + = 끝이 앞(-Y)으로. 아래로 뻗은 본(팔 · 수염 · 추)도 + = 앞으로.
# 바늘 본(옆을 향함): local Y 회전 = 문자판 위에서 돈다 — 시간 영감의 바늘은 늘 '+' (다른 시계들과 반대 방향)
class P:
    def __init__(self):
        self.d = {}

    def add(self, b, l=None, r=None, s=None):
        e = self.d.setdefault(b, [[0, 0, 0], [0, 0, 0], [1, 1, 1]])
        if l:
            e[0] = [e[0][i] + l[i] for i in range(3)]
        if r:
            e[1] = [e[1][i] + r[i] for i in range(3)]
        if s:
            e[2] = [e[2][i] * s[i] for i in range(3)]


def base(p, f, amt=1.0, hands=6.0):
    ph = 2 * math.pi * f / 60
    p.add("root", l=(0, 0, 0.015 * abs(math.sin(ph)) * amt))
    p.add("body", r=(2.0 * math.sin(ph) * amt, 0, 1.5 * math.sin(ph + 1.0) * amt))
    p.add("head", r=(3.0 * math.sin(ph + 0.7) * amt, 0, 2.0 * math.cos(ph) * amt))
    p.add("pendulum", r=(18 * math.sin(2 * ph) * amt, 0, 0))
    p.add("hand_min", r=(0, hands * f, 0))
    p.add("hand_hour", r=(0, 60, 0))
    p.add("gears", r=(0, -4.0 * f, 0))
    for k in range(3):
        p.add(f"beard_{k + 1:02d}", r=((4 + 2 * k) * math.sin(ph - k * 0.8) * amt, 0, 0))
    p.add("arm_l_up", r=(10 + 2 * math.sin(ph) * amt, 0, 0))
    p.add("arm_r_up", r=(6 + 3 * math.sin(ph + 2) * amt, 0, 0))
    blink = 1.0 if (f % 60) not in (40, 41, 42) else 0.15
    p.add("eyes", s=(1, blink, 1))   # 위로 선 본의 local Y = 위아래
    p.add("rewind_ring", s=(0.001,) * 3)


def a_idle(f):
    p = P(); base(p, f); return p


def a_slash(f):
    # 분침 지팡이를 뒤로 크게 들었다가 앞으로 휘둘러 시간을 베어 낸다
    p = P(); base(p, 0, hands=0); p.add("hand_min", r=(0, 6 * f, 0)); p.add("gears", r=(0, -6 * f, 0))
    w = tl(f, [(0, 0), (12, 1, 'io'), (15, 1.05), (20, -1, 'o5'), (26, -1.05), (40, 0)])
    up, dn = max(w, 0), max(-w, 0)
    p.add("body", r=(-8 * up + 16 * dn, 0, 6 * up - 8 * dn))
    p.add("arm_l_up", r=(-70 * up + 75 * dn, 0, 0))
    p.add("arm_l_low", r=(-30 * up + 20 * dn, 0, 0))
    p.add("root", l=(0, 0.1 * up - 0.3 * dn, 0))
    return p


def a_thrust(f):
    # 지팡이 끝(분침 화살촉)으로 앞을 콕 찌른다 — 몸통째 미끄러지듯
    p = P(); base(p, 0, hands=0); p.add("hand_min", r=(0, 6 * f, 0)); p.add("gears", r=(0, -6 * f, 0))
    aim = tl(f, [(0, 0), (9, 1), (28, 1), (36, 0)])
    lunge = tl(f, [(0, 0), (10, -0.4), (14, 1.3, 'o5'), (22, 1.3), (36, 0)])
    p.add("arm_l_up", r=(60 * aim, 0, 0))
    p.add("arm_l_low", r=(55 * aim, 0, 0))
    p.add("body", r=(10 * max(lunge, 0), 0, 0))
    p.add("root", l=(0, -0.55 * max(lunge, 0) + 0.15 * max(-lunge, 0), 0))
    return p


def a_blunt(f):
    # 몸통째 뛰어올라 쿵 — 괘종시계가 통째로 내려앉는다 (추가 크게 출렁)
    p = P(); base(p, 0, hands=0); p.add("hand_min", r=(0, 6 * f, 0)); p.add("gears", r=(0, -6 * f, 0))
    up = tl(f, [(0, 0), (12, 1, 'o'), (16, 1.05), (19, -0.05, 'i'), (30, 0), (40, 0)])
    sq = tl(f, [(0, 0), (18, 0), (19, 1, 'l'), (26, 0, 'o'), (40, 0)])
    p.add("root", l=(0, -0.3 * max(up, 0), 0.55 * up), s=(1 + 0.08 * sq, 1 + 0.08 * sq, 1 - 0.12 * sq))
    p.add("body", r=(-10 * max(up, 0) + 12 * sq, 0, 0))
    p.add("pendulum", r=(-35 * max(up, 0) + 50 * sq * math.sin(f * 1.3), 0, 0))
    p.add("arm_l_up", r=(-40 * max(up, 0), 0, 0)); p.add("arm_r_up", r=(-50 * max(up, 0), 0, 0))
    for k in range(3):
        p.add(f"beard_{k + 1:02d}", r=(-25 * max(up, 0) + 30 * sq, 0, 0))
    return p


def a_guard(f):
    # 뒤로 버티며 지팡이를 가로로 들어 막는다. 바늘이 미친 듯이 거꾸로 돈다
    p = P(); base(p, 0, hands=0)
    g = tl(f, [(0, 0), (7, 1, 'back'), (23, 1), (30, 0)])
    p.add("hand_min", r=(0, 6 * f + 20 * f * g, 0)); p.add("gears", r=(0, -6 * f - 10 * f * g, 0))
    p.add("body", r=(-10 * g, 0, 0))
    p.add("arm_l_up", r=(70 * g, 0, 25 * g)); p.add("arm_l_low", r=(40 * g, 0, 0))
    p.add("arm_r_up", r=(60 * g, 0, -20 * g))
    p.add("brows", l=(0, -0.03 * g, 0))
    return p


def a_evade(f):
    # 뒤로 쓱 미끄러지며 몸을 젖힌다
    p = P(); base(p, 0, hands=0); p.add("hand_min", r=(0, 6 * f, 0)); p.add("gears", r=(0, -6 * f, 0))
    e = tl(f, [(0, 0), (7, 1, 'o'), (15, 1), (26, 0)])
    p.add("root", l=(0, 0.75 * e, 0.08 * e))
    p.add("body", r=(-18 * e, 0, 6 * e))
    p.add("pendulum", r=(30 * e, 0, 0))
    return p


def a_hit(f):
    p = P(); base(p, 0, hands=0)
    h = tl(f, [(0, 0), (3, 1, 'o'), (22, 0)])
    p.add("hand_min", r=(0, 6 * f + 30 * h * math.sin(f * 2.5), 0))
    p.add("hand_hour", r=(0, 20 * h * math.sin(f * 2.0), 0))
    p.add("root", l=(0.04 * h * math.sin(f * 2.6), 0.3 * h, 0))
    p.add("body", r=(-14 * h, 0, 5 * h * math.sin(f * 1.7)))
    p.add("head", r=(-12 * h, 0, 0))
    p.add("pendulum", r=(40 * h * math.sin(f * 1.4), 0, 0))
    p.add("eyes", s=(1, 1 - 0.8 * h, 1))
    for k in range(3):
        p.add(f"beard_{k + 1:02d}", r=(-25 * h, 0, 0))
    return p


def a_down(f):
    # 휘청이다가 뒤로 쿵 쓰러진다. 바늘이 멈추고 눈이 감긴다
    T = 52
    fall = tl(f, [(0, 0), (10, 0), (32, 1, 'i'), (37, 0.94, 'o'), (42, 1, 'i'), (T, 1)])
    wob = tl(f, [(0, 0), (4, 1, 'o'), (12, 0.4), (20, 0)])
    live = 1 - fall
    p = P(); base(p, 0, amt=live, hands=0)
    stop = 6 * (f if f < 12 else 12 + 8 * (1 - (1 - min(1, (f - 12) / 20)) ** 2))
    p.add("hand_min", r=(0, stop, 0)); p.add("gears", r=(0, -stop, 0))
    p.add("body", r=(-8 * wob - 84 * fall, 0, 4 * wob))
    p.add("root", l=(0, 0.1 * wob, 0.05 * fall))
    p.add("pendulum", r=(25 * wob + 70 * fall, 0, 0))
    p.add("arm_l_up", r=(-60 * fall, 0, 20 * fall)); p.add("arm_r_up", r=(-50 * fall, 0, -20 * fall))
    p.add("eyes", s=(1, max(0.05, 1 - fall), 1))
    for k in range(3):
        p.add(f"beard_{k + 1:02d}", r=(30 * fall, 0, 0))
    return p


def a_rewind(f):
    # 역행: 두 팔을 번쩍 들고 바늘 · 톱니 · 추가 거꾸로 미친 듯이 감긴다. 발밑에 빛나는 시계 고리가 펼쳐졌다 접힌다
    T = 48
    p = P(); base(p, 0, hands=0)
    k = tl(f, [(0, 0), (8, 1, 'o'), (38, 1), (T, 0)])
    spin = tl(f, [(0, 0), (40, 1), (T, 1)])
    p.add("hand_min", r=(0, 1440 * spin, 0)); p.add("hand_hour", r=(0, 360 * spin, 0))
    p.add("gears", r=(0, -900 * spin, 0))
    p.add("pendulum", r=(-35 * k * math.sin(f * 0.9), 0, 0))
    p.add("root", l=(0, 0, 0.25 * k + 0.03 * k * math.sin(f * 1.7)))
    p.add("body", r=(-6 * k, 0, 2 * k * math.sin(f * 2.1)))
    p.add("head", r=(-14 * k, 0, 0))
    p.add("arm_l_up", r=(-150 * k, 0, 15 * k)); p.add("arm_r_up", r=(-150 * k, 0, -15 * k))
    p.add("arm_l_low", r=(-20 * k, 0, 0)); p.add("arm_r_low", r=(-20 * k, 0, 0))
    ring = tl(f, [(0, 0.001), (6, 0.001), (16, 1.4, 'o'), (36, 1.6), (T, 0.001, 'i')])
    p.d["rewind_ring"] = [[0, 0, 0], [0, -12 * f, 0], [ring, ring, ring]]   # 위로 선 본: local Y 회전 = 바닥에서 돈다
    for kk in range(3):
        p.add(f"beard_{kk + 1:02d}", r=(-20 * k * math.sin(f * 0.8 - kk), 0, 0))
    return p


ANIMS = [("Idle", 60, a_idle), ("Slash", 40, a_slash), ("Thrust", 36, a_thrust), ("Blunt", 40, a_blunt),
         ("Guard", 30, a_guard), ("Evade", 26, a_evade), ("Hit", 22, a_hit), ("Down", 52, a_down),
         ("Rewind", 48, a_rewind)]

bpy.context.preferences.edit.keyframe_new_interpolation_type = 'LINEAR'
arm.animation_data_create()
names = [b.name for b in arm.pose.bones]
R = math.radians
for name, T, fn in ANIMS:
    arm.animation_data.action = None
    for f in range(T + 1):
        pose = fn(f).d
        for bn in names:
            pb = arm.pose.bones[bn]
            l, r, s = pose.get(bn, ([0, 0, 0], [0, 0, 0], [1, 1, 1]))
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
    print(f"[TimeElder] action {name}: {T} frames")

arm.animation_data.action = bpy.data.actions["Idle"]
scene.frame_start, scene.frame_end = 0, 60
print(f"[TimeElder] verts={len(me.vertices)} bones={len(names)}")
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(
    filepath=FBX_PATH, use_selection=False, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, use_armature_deform_only=False,
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
    bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    mesh_smooth_type='FACE', use_mesh_modifiers=True, path_mode='AUTO')
print("[TimeElder] exported", FBX_PATH)
bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
