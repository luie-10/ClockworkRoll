# 떠도는 유물 (일반 적 3D) — 왕관 · 도장 · 낫 · 총 · 도끼 · 단검, 저마다 낡은 것(old) / 새것(new).
# build_relic.py가 공용 도구(재질 · 메시 빌더 · 보간) 뒤에 이 파일을 붙여 실행한다. CONCEPT · AGE · NAME이 미리 정해져 있다.
#
#   낡은 것: 녹 · 빛바랜 금 · 이 빠짐 · 금 · 꺼져 가는 불씨 빛, 비뚤게 떠서 삐걱이며 움직인다
#   새것:   반짝이는 강철 · 금 · 날 선 테두리에 푸른 빛, 곧게 떠서 날렵하게 움직인다
# 정면 = -Y (Unity에서 플레이어 쪽으로), 넓은 면 = ±X (옆에서 보는 게임 카메라 쪽).
OLD = AGE == "old"

# ─────────────────────────── 재질 (이름은 모든 유물이 같다 — Unity가 모델마다 색을 따로 칠한다) ───────────────────────────
PAL = {
    "old": dict(main=((0.46, 0.27, 0.15), 0.45, 0.85), accent=((0.47, 0.37, 0.2), 0.7, 0.6), dark=((0.07, 0.06, 0.05), 0.3, 0.7),
                glow=((1.0, 0.45, 0.15), (1.0, 0.38, 0.1), 2.0), wood=((0.28, 0.18, 0.11), 0.0, 0.9), ink=((0.45, 0.12, 0.1), 0.0, 0.8)),
    "new": dict(main=((0.85, 0.87, 0.92), 1.0, 0.2), accent=((1.0, 0.76, 0.3), 1.0, 0.25), dark=((0.04, 0.04, 0.05), 0.4, 0.4),
                glow=((0.5, 0.9, 1.0), (0.4, 0.85, 1.0), 4.0), wood=((0.35, 0.17, 0.08), 0.0, 0.45), ink=((0.85, 0.08, 0.1), 0.0, 0.5)),
}[AGE]
MAIN_OVERRIDE = {   # 개념마다 몸의 재질 (첫 재질 = 피격 번쩍임 · 사망 회색이 걸리는 곳)
    ("crown", "old"): ((0.55, 0.42, 0.2), 0.8, 0.6), ("crown", "new"): ((1.0, 0.78, 0.3), 1.0, 0.2),
    ("seal", "old"): ((0.45, 0.42, 0.38), 0.0, 0.9), ("seal", "new"): ((0.9, 0.7, 0.35), 1.0, 0.25),
    ("gun", "old"): ((0.6, 0.45, 0.22), 0.8, 0.5), ("gun", "new"): ((0.2, 0.21, 0.24), 0.9, 0.3),
}
mc, mm, mr = MAIN_OVERRIDE.get((CONCEPT, AGE), PAL["main"])
gc, ge, gs = PAL["glow"]
MATS = [
    make_mat("RL_Main", mc, mm, mr),
    make_mat("RL_Accent", *PAL["accent"]),
    make_mat("RL_Dark", *PAL["dark"]),
    make_mat("RL_Glow", gc, 0.0, 0.3, emit=ge, strength=gs),
    make_mat("RL_Wood", *PAL["wood"]),
    make_mat("RL_Ink", *PAL["ink"]),
]
MAIN, ACCENT, DARK, GLOW, WOOD, INK = range(len(MATS))
rng_state = [7 if OLD else 3]


def rnd():
    rng_state[0] = (rng_state[0] * 1103515245 + 12345) % 2147483648
    return rng_state[0] / 2147483648.0


def blade(z_top, z_bot, w_top, w_bot, t, tip, notches=None, curve=0.0):
    """세로 칼날 (넓이 Y, 두께 X). curve = 아래로 갈수록 앞(-Y)으로 휘는 정도. notches = {단면 번호: 앞날 남은 비율}"""
    secs = []
    N = 12
    for k in range(N):
        s = k / (N - 1)
        z = z_top + (z_bot - z_top) * s
        w = w_top + (w_bot - w_top) * s
        f = (notches or {}).get(k, 1.0)
        y0 = -curve * s * s
        secs.append([Vector(p) for p in ((0, y0 + w / 2, z), (t / 2, y0 + w * 0.2, z), (t / 2, y0 - w * 0.2 * f, z),
                                          (0, y0 - w / 2 * f, z), (-t / 2, y0 - w * 0.2 * f, z), (-t / 2, y0 + w * 0.2, z))])
    loft(secs, cap_top=True, tip=Vector(tip))


def eyes(center, spread, r, mat_white=GLOW, mat_pupil=DARK):
    """옆면 양쪽에 눈 두 개 (게임 카메라 쪽에서 보이게)"""
    with part("eyes", mat_white):
        for sx in (1, -1):
            for sy in (1, -1):
                sphere(Vector(center) + Vector((sx * spread[0], sy * spread[1], 0)), r, scale=(0.5, 1, 1.2), u=10, v=6)
    with part("eyes", mat_pupil):
        for sx in (1, -1):
            for sy in (1, -1):
                sphere(Vector(center) + Vector((sx * (spread[0] + r * 0.3), sy * spread[1] - 0.01, -0.005)), r * 0.5, scale=(0.5, 1, 1.3), u=8, v=6)


# ─────────────────────────── 모양 ───────────────────────────
# PIVOT = 휘두르는 축 (body 본 머리). HEAD_UP = 무거운 쪽이 위 (낫) → 휘두르는 방향이 반대
HEAD_UP = False
PIVOT = Vector((0, 0, 1.6))
FX_AT = Vector((0, 0, 0.04))       # 효과(총구 불꽃 · 도장 자국 · 충격파)가 펼쳐지는 곳
FX_ON_BODY = False
ORBIT_AT = Vector((0, 0, 1.2))

if CONCEPT == "dagger":
    # 단검: 작고 날렵한 양날 단검. 낡은 것은 녹슬고 이가 빠졌다
    PIVOT = Vector((0, 0, 1.72))
    with part("body", MAIN):
        blade(1.5, 0.48, 0.2, 0.12, 0.05, (0, 0, 0.32), notches={3: 0.6, 7: 0.7} if OLD else None)
    with part("body", ACCENT):
        box((0, 0, 1.53), (0.09, 0.42, 0.06))
        for sy in (1, -1):
            sphere((0, sy * 0.22, 1.53), 0.035, u=10, v=6)
    with part("body", WOOD):
        cone((0, 0, 1.56), (0, 0, 1.86), 0.035, 0.032, seg=12)
    with part("body", ACCENT):
        sphere((0, 0, 1.9), 0.05, u=12, v=8)
        for k in range(3):
            torus((0, 0, 1.62 + k * 0.08), (0, 0, 1), 0.037, 0.007, su=14, sv=5)
    with part("body", GLOW):
        for sx in (1, -1):
            box((sx * 0.026, 0, 1.0), (0.006, 0.02, 0.8 if not OLD else 0.25))
    ORBIT_AT = Vector((0, 0, 1.0))
    with part("orbit", MAIN if OLD else GLOW, smooth=False):
        for k in range(3):
            a = k * 2 * math.pi / 3
            crystal(ORBIT_AT + Vector((math.cos(a) * 0.38, math.sin(a) * 0.38, 0)), 0.03, 0.08)

elif CONCEPT == "axe":
    # 도끼: 자루 끝에 넓은 날 — 날이 아래로 매달려 떠 있다. 낡은 것은 이 빠지고 자루가 갈라져 끈으로 감았다
    PIVOT = Vector((0, 0, 2.05))
    with part("body", WOOD):
        cone((0, 0, 0.5), (0, 0, 2.2), 0.045, 0.04, seg=12)
        if OLD:
            for k in range(4):
                torus((0, 0, 1.3 + k * 0.05), (0, 0, 1), 0.05, 0.01, su=12, sv=4)
    with part("body", MAIN):
        box((0, 0.04, 0.73), (0.13, 0.22, 0.5))
        # 날: 앞(-Y)으로 넓게 퍼진 반달
        secs = []
        for k in range(9):
            s = k / 8
            z = 0.42 + 0.62 * s
            reach = 0.46 * math.sin(math.pi * (0.12 + 0.76 * s)) + 0.1
            if OLD and k in (3, 6):
                reach *= 0.8
            secs.append([Vector((0.05, -0.05, z)), Vector((0.012, -0.05 - reach, z)), Vector((-0.012, -0.05 - reach, z)), Vector((-0.05, -0.05, z))])
        loft(secs, cap_top=True, tip=Vector((0, -0.06, 1.07)))
        cone((0, 0.14, 0.72), (0, 0.34, 0.74), 0.05, 0.0, seg=8)   # 뒤쪽 가시
    with part("body", ACCENT):
        for z in (0.58, 0.88):
            box((0, 0.04, z), (0.13, 0.21, 0.025))
        sphere((0, 0, 2.24), 0.05, u=10, v=6)
    with part("body", GLOW):
        for sx in (1, -1):
            box((sx * 0.014, -0.32 if not OLD else -0.25, 0.72), (0.004, 0.02, 0.28 if not OLD else 0.08))
    FX_AT = Vector((0, 0, 0.04))

elif CONCEPT == "scythe":
    # 낫: 긴 자루 위에 앞으로 휘어 내려온 큰 날 (무거운 쪽이 위)
    HEAD_UP = True
    PIVOT = Vector((0, 0, 1.25))
    with part("body", WOOD):
        pts = [Vector((0, 0.04 * math.sin(k * 0.6), 0.3 + k * 0.22)) for k in range(10)]
        for a, b in zip(pts, pts[1:]):
            cone(a, b, 0.04, 0.038, seg=10)
        for z in (1.0, 1.6):
            cone((0, 0, z), (0, -0.18, z + 0.05), 0.025, 0.02, seg=8)   # 손잡이 가지
    top = pts[-1]
    with part("body", ACCENT):
        sphere(top, 0.07, u=12, v=8)
        torus(top - Vector((0, 0, 0.1)), (0, 0, 1), 0.05, 0.012, su=14, sv=5)
    with part("body", MAIN):
        secs = []
        for k in range(14):
            s = k / 13
            ang = math.radians(10 + 150 * s)
            c = top + Vector((0, -0.55 * math.sin(ang), 0.1 + 0.55 * math.cos(ang) * 0.6 - 0.25 * s))
            w = 0.16 * (1 - s) + 0.02
            if OLD and k in (4, 9):
                w *= 0.65
            secs.append([c + Vector((0.012, 0, w)), c + Vector((-0.012, 0, w)), c + Vector((-0.004, 0, -w * 0.2)), c + Vector((0.004, 0, -w * 0.2))])
        loft(secs, cap_top=True, tip=secs[-1][2] + Vector((0, 0.05, -0.12)))
    with part("body", GLOW):
        if not OLD:
            for k in range(6):
                s = (k + 2) / 13
                ang = math.radians(10 + 150 * s)
                c = top + Vector((0, -0.55 * math.sin(ang), 0.1 + 0.55 * math.cos(ang) * 0.6 - 0.25 * s))
                box(c - Vector((0, 0, 0.03)), (0.03, 0.06, 0.012))
    ORBIT_AT = top + Vector((0, 0, 0.1))
    with part("orbit", GLOW, smooth=False):
        for k in range(4):
            a = k * math.pi / 2
            crystal(ORBIT_AT + Vector((math.cos(a) * 0.45, math.sin(a) * 0.45, 0)), 0.025, 0.06)

elif CONCEPT == "gun":
    # 총: 앞(-Y)을 겨눈 채 떠 있는 장총. 낡은 것은 놋쇠 띠를 두른 화승총, 새것은 검은 강철에 빛나는 조준경
    PIVOT = Vector((0, 0.1, 1.3))
    with part("body", MAIN):
        cone((0, -1.0, 1.36), (0, 0.15, 1.36), 0.045 if OLD else 0.04, 0.05, seg=14)            # 총열
        box((0, 0.1, 1.31), (0.09, 0.38, 0.14))                                                 # 몸통
    with part("body", WOOD):
        loft([[Vector((0.045, 0.28, 1.36)), Vector((-0.045, 0.28, 1.36)), Vector((-0.045, 0.28, 1.22)), Vector((0.045, 0.28, 1.22))],
              [Vector((0.05, 0.75, 1.3)), Vector((-0.05, 0.75, 1.3)), Vector((-0.05, 0.75, 1.02)), Vector((0.05, 0.75, 1.02))]], cap_top=True)
        box((0, 0.75, 1.16), (0.1, 0.03, 0.3))
        box((0, -0.45, 1.29), (0.08, 0.7, 0.07))                                                # 총대
    with part("body", ACCENT):
        for y in ((-0.85, -0.55, -0.25) if OLD else (-0.9,)):
            torus((0, y, 1.35), (0, 1, 0), 0.058, 0.012, su=16, sv=5)
        box((0, 0.12, 1.19), (0.03, 0.1, 0.1))                                                  # 방아쇠울
    with part("body", DARK):
        cone((0, -1.0, 1.36), (0, -1.02, 1.36), 0.03, 0.03, seg=12)                             # 총구 구멍
        if not OLD:
            cone((0, -0.05, 1.46), (0, 0.3, 1.46), 0.035, 0.04, seg=12)                         # 조준경
            cone((0, -1.0, 1.29), (0, -1.35, 1.29), 0.015, 0.0, seg=6)                          # 총검
    with part("body", GLOW):
        if not OLD:
            sphere((0, -0.06, 1.46), 0.03, u=10, v=6)
        else:
            sphere((0, 0.05, 1.42), 0.025, u=8, v=6)                                            # 심지 불씨
    FX_AT = Vector((0, -1.05, 1.36))
    FX_ON_BODY = True
    with part("fx", GLOW, smooth=False):
        for k in range(6):
            a = k * math.pi / 3
            d = Vector((math.cos(a) * 0.25, 0, math.sin(a) * 0.25))
            cone(FX_AT, FX_AT + Vector((0, -0.25, 0)) + d, 0.05, 0.0, seg=4)
        sphere(FX_AT + Vector((0, -0.05, 0)), 0.1, u=8, v=6)

elif CONCEPT == "crown":
    # 왕관: 주인을 잃고 떠다니는 왕관. 테 안의 어둠에 두 눈이 빛나고, 보석이 둘레를 돈다. 낡은 것은 보석이 빠지고 찌그러졌다
    PIVOT = Vector((0, 0, 1.45))
    R = 0.36
    with part("body", MAIN):
        torus((0, 0, 1.3), (0, 0, 1), R, 0.04, su=40, sv=8)
        torus((0, 0, 1.52), (0, 0, 1), R, 0.03, su=40, sv=8)
        cone((0, 0, 1.28), (0, 0, 1.54), R, R, seg=40)
        for k in range(8):
            a = k * math.pi / 4
            d = Vector((math.cos(a), math.sin(a), 0))
            tilt = (0.06 * math.sin(k * 2.1)) if OLD else 0
            cone(Vector((0, 0, 1.52)) + d * R, Vector((0, 0, 1.82 + (0.06 if k % 2 == 0 else -0.04))) + d * (R + 0.02 + tilt), 0.07, 0.0, seg=8)
    with part("body", DARK):
        cone((0, 0, 1.27), (0, 0, 1.55), R - 0.03, R - 0.03, seg=40)   # 테 안쪽의 어둠
    with part("body", ACCENT):
        for k in range(8):
            if OLD and k in (1, 4, 6):
                continue   # 빠진 보석 자리
            a = k * math.pi / 4
            d = Vector((math.cos(a), math.sin(a), 0))
            sphere(Vector((0, 0, 1.85 + (0.06 if k % 2 == 0 else -0.04))) + d * (R + 0.02), 0.035, u=10, v=6)
    with part("body", INK if OLD else GLOW, smooth=False):
        for k in range(4):
            if OLD and k == 2:
                continue
            a = k * math.pi / 2 + math.pi / 4
            d = Vector((math.cos(a), math.sin(a), 0))
            crystal(Vector((0, 0, 1.41)) + d * (R + 0.04), 0.045, 0.06)
    eyes((0, 0, 1.41), (R + 0.005, 0.11), 0.055)   # 띠 바깥 옆면에 눈 (옆에서 보는 카메라에 보이게)
    ORBIT_AT = Vector((0, 0, 1.4))
    with part("orbit", GLOW if not OLD else ACCENT, smooth=False):
        for k in range(5 if not OLD else 3):
            a = k * 2 * math.pi / (5 if not OLD else 3)
            crystal(ORBIT_AT + Vector((math.cos(a) * 0.62, math.sin(a) * 0.62, 0.1 * math.sin(a * 2))), 0.04, 0.07)

elif CONCEPT == "seal":
    # 도장: 손잡이 달린 큰 관인. 바닥에 붉은 인주, 옆면에 두 눈. 낡은 것은 돌이 깨지고 인주가 바랬다
    PIVOT = Vector((0, 0, 1.9))
    with part("body", MAIN):
        box((0, 0, 0.62), (0.5, 0.5, 0.42))
        box((0, 0, 0.88), (0.42, 0.42, 0.1))
        cone((0, 0, 0.93), (0, 0, 1.55), 0.09, 0.07, seg=16)
    with part("body", ACCENT):
        sphere((0, 0, 1.68), 0.17, scale=(1, 1, 0.85), u=16, v=10)
        torus((0, 0, 1.55), (0, 0, 1), 0.085, 0.02, su=16, sv=6)
        box((0, 0, 0.78), (0.52, 0.52, 0.04))
    with part("body", INK):
        box((0, 0, 0.405), (0.46, 0.46, 0.015))
    with part("body", DARK):
        for sx in (1, -1):   # 옆면에 새긴 글자 무늬
            for k in range(3):
                box((sx * 0.252, -0.12 + k * 0.12, 0.6), (0.006, 0.05, 0.16 - 0.04 * (k % 2)))
        if OLD:
            for sx in (1, -1):
                box((sx * 0.253, 0.13, 0.7), (0.004, 0.015, 0.22), normal=(0, 0.4, 1))   # 금
    eyes((0, 0, 1.12), (0.08, 0.06), 0.035, mat_white=GLOW if not OLD else ACCENT)
    FX_AT = Vector((0, 0, 0.03))
    with part("fx", INK, smooth=False):
        box(FX_AT, (0.55, 0.55, 0.01))
        for k in range(10):
            a = k * math.pi / 5
            d = Vector((math.cos(a), math.sin(a), 0))
            sphere(FX_AT + d * 0.4, 0.05 + 0.03 * (k % 3), scale=(1, 1, 0.2), u=8, v=4)

# 모든 유물: 효과 고리 (내려찍을 때 · 쓰러질 때) — 개념마다 따로 효과가 없으면 이 고리를 쓴다
if CONCEPT not in ("gun", "seal"):
    with part("fx", GLOW, smooth=False):
        torus(FX_AT, (0, 0, 1), 0.8, 0.03, su=40, sv=4, scale=(1, 1, 0.5))
        for k in range(10):
            a = k * math.pi / 5
            d = Vector((math.cos(a), math.sin(a), 0))
            cone(FX_AT + d * 0.72, FX_AT + d * 0.9 + Vector((0, 0, 0.3 if k % 2 == 0 else 0.18)), 0.05, 0.0, seg=4)
if "orbit" not in GROUPS:   # 도는 조각이 없는 유물은 작은 불씨 둘
    with part("orbit", GLOW, smooth=False):
        for k in range(2):
            a = k * math.pi
            crystal(ORBIT_AT + Vector((math.cos(a) * 0.5, math.sin(a) * 0.5, 0)), 0.02, 0.05)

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
    return b


bone("root", (0, 0, 0), (0, 0.4, 0), roll_to=UP)
bone("facing", (0, -0.5, 0), (0, -0.8, 0), "root", roll_to=UP)
bone("body", PIVOT, PIVOT + Vector((0, 0, 0.3)), "root")
if "eyes" in GROUPS:
    bone("eyes", (0, 0, PIVOT.z - 0.3), (0, 0, PIVOT.z - 0.15), "body")
bone("orbit", ORBIT_AT, ORBIT_AT + Vector((0, 0, 0.2)), "root")
bone("fx", FX_AT, FX_AT + Vector((0, 0, 0.2)), "body" if FX_ON_BODY else "root")
for b in eb:
    if b.name not in GROUPS:
        b.use_deform = False
bpy.ops.object.mode_set(mode='OBJECT')
mesh_obj.parent = arm
mesh_obj.modifiers.new("Armature", 'ARMATURE').object = arm
for pb in arm.pose.bones:
    pb.rotation_mode = 'XYZ'

# ─────────────────────────── 애니메이션 ───────────────────────────
# body 본(위를 향함): local X + = 위쪽 끝이 앞(-Y)으로 → 아래로 매달린 날은 뒤로. 낫처럼 무거운 쪽이 위면 부호를 뒤집는다.
SIGN = -1.0 if HEAD_UP else 1.0
SPEED = 0.8 if OLD else 1.15          # 낡은 것은 굼뜨고, 새것은 날렵하다
CROOK = (6.0, 8.0) if OLD else (0.0, 0.0)


class Core:
    def __init__(self, **kw):
        self.rl = (0.0, 0.0, 0.0); self.yaw = 0.0; self.th = 0.0; self.tw = 0.0; self.rollz = 0.0
        self.fx = 0.0; self.fx_rot = 0.0; self.orb_s = 1.0; self.orb_spin = 0.0; self.eyes = 1.0
        self.__dict__.update(kw)


def idle(f, amt=1.0):
    ph = 2 * math.pi * f / 60
    jit = 2.0 * math.sin(2 * math.pi * 23 * f / 60) * amt if OLD else 0.0   # 낡은 것: 삐걱이는 떨림
    blink = 1.0 if (f % 60) not in (30, 31, 32) else 0.1
    return dict(rl=(0, 0.02 * math.sin(ph) * amt, 0.07 * math.sin(ph) * amt),
                th=CROOK[0] + 3.0 * math.sin(ph + 0.8) * amt + jit, tw=8 * math.sin(ph) * amt,
                rollz=CROOK[1] + 2.0 * math.cos(ph) * amt, orb_spin=6.0 * f, eyes=blink)


def T(n):
    """동작 길이 (새것은 짧게, 낡은 것은 길게)"""
    return int(round(n / SPEED))


def c_idle(f):
    return Core(**idle(f))


def c_slash(f):
    L = T(40)
    k = f / L * 40
    if CONCEPT == "crown":   # 왕관: 팽이처럼 돌며 앞으로 들이받는다
        d = tl(k, [(0, 0), (12, 1, 'io'), (22, 1), (40, 0)])
        base = idle(0); base.update(rl=(0, -0.7 * d, 0.1 * d), tw=tl(k, [(0, 0), (22, 540, 'io'), (40, 720)]), th=12 * d, orb_spin=12.0 * f)
        return Core(**base)
    th = tl(k, [(0, 0), (12, 130, 'io'), (16, 136), (21, -95, 'o5'), (27, -100), (40, 0)])
    a = tl(k, [(0, 0), (16, 0), (20, 1, 'o'), (27, 1), (40, 0)])
    base = idle(0); base.update(rl=(0, -0.55 * a, 0.25 * (1 - a) * (th > 0)), th=SIGN * th, yaw=-10 * a, orb_spin=6.0 * f)
    return Core(**base)


def c_thrust(f):
    L = T(36)
    k = f / L * 36
    if CONCEPT == "gun":   # 총: 겨누고 탕! 반동으로 뒤로 튀고 총구 불꽃
        aim = tl(k, [(0, 0), (8, 1), (30, 1), (36, 0)])
        kick = tl(k, [(0, 0), (12, 0), (13, 1, 'l'), (22, 0, 'o'), (36, 0)])
        flash = tl(k, [(0, 0), (12, 0), (13, 1.6, 'l'), (17, 0, 'o'), (36, 0)])
        base = idle(0); base.update(rl=(0, 0.35 * kick, 0.05 * aim), th=-6 * aim + 18 * kick, fx=flash, fx_rot=40 * k)
        return Core(**base)
    aim = tl(k, [(0, 0), (9, 1, 'io'), (28, 1), (36, 0)])
    lunge = tl(k, [(0, 0), (10, -0.5), (13, 1.4, 'o5'), (21, 1.4), (36, 0)])
    base = idle(0); base.update(rl=(0, -0.75 * max(lunge, 0) + 0.25 * max(-lunge, 0), (0.0 if HEAD_UP else 0.35) * aim),
                                th=SIGN * -80 * aim if CONCEPT not in ("crown", "seal") else -15 * aim, orb_spin=6.0 * f)
    return Core(**base)


def c_blunt(f):
    L = T(42)
    k = f / L * 42
    low = -0.53 if CONCEPT == "seal" else -0.25   # 도장은 바닥까지 꾹 눌러 찍는다
    up = tl(k, [(0, 0), (13, 1, 'o'), (17, 1.05), (20, low, 'i'), (30, low), (42, 0)])
    hit = tl(k, [(0, 0), (19, 0), (20, 1, 'l'), (27, 0, 'o'), (42, 0)])
    ring = tl(k, [(0, 0), (19, 0), (20, 0.3, 'l'), (28, 1.6, 'o'), (31, 0, 'i'), (42, 0)])
    th = 0.0 if CONCEPT in ("seal", "crown") else SIGN * tl(k, [(0, 0), (13, 20), (20, -10, 'i'), (30, -10), (42, 0)])
    base = idle(0)
    base.update(rl=(0.03 * hit * math.sin(k * 2.7), 0.1 * max(up, 0), 0.75 * up), th=th,
                fx=(1.0 + 0.5 * hit) * min(1.0, ring * 2) if CONCEPT == "seal" else ring, orb_s=1 + 0.4 * hit, orb_spin=6.0 * f + 30 * hit)
    if CONCEPT == "seal":   # 도장: 쿵 찍고 잠깐 그대로 — 인주 자국이 남았다가 사라진다
        stamp = tl(k, [(0, 0), (19, 0), (20, 1, 'l'), (34, 1), (42, 0, 'io')])
        base["fx"] = stamp
    return Core(**base)


def c_guard(f):
    L = T(30)
    k = f / L * 30
    g = tl(k, [(0, 0), (6, 1, 'back'), (22, 1), (30, 0)])
    base = idle(0); base.update(rl=(0, 0.18 * g, 0.05 * g), th=-6 * g, tw=80 * g, rollz=1.2 * g * math.sin(k * 2.1), orb_s=1 - 0.35 * g, orb_spin=6.0 * f + 12 * f * g)
    return Core(**base)


def c_evade(f):
    L = T(26)
    k = f / L * 26
    e = tl(k, [(0, 0), (7, 1, 'o'), (15, 1), (26, 0)])
    base = idle(0); base.update(rl=(0, 0.8 * e, 0.3 * e), th=SIGN * tl(k, [(0, 0), (14, 360 if not OLD else 40, 'io'), (26, 360 if not OLD else 0)]), orb_spin=6.0 * f)
    return Core(**base)


def c_hit(f):
    L = 22
    h = tl(f, [(0, 0), (3, 1, 'o'), (L, 0)])
    base = idle(0); base.update(rl=(0.05 * h * math.sin(f * 2.5), 0.3 * h, 0.04 * h), th=SIGN * 20 * h, rollz=7 * h * math.sin(f * 1.7), eyes=1 - 0.7 * h)
    return Core(**base)


def c_down(f):
    # 힘이 빠져 휘청이다가 바닥에 털썩 — 날붙이는 꽂히고, 왕관 · 도장 · 총은 굴러 눕는다
    wob = tl(f, [(0, 0), (4, 1, 'o'), (14, 0.5), (24, 0)])
    drop = tl(f, [(0, 0), (14, 0), (26, 1, 'i'), (30, 0.94, 'o'), (34, 1, 'i'), (50, 1)])
    live = 1 - tl(f, [(0, 0), (12, 0), (28, 1)])
    base = idle(f, amt=live)
    lay = CONCEPT in ("crown", "seal", "gun")
    fall_z = {"crown": -1.2, "seal": -0.4, "gun": -1.15}.get(CONCEPT, -0.45)
    tilt = 0.0 if lay else -12.0 * drop                                              # 날붙이: 비스듬히 꽂힌다
    side = {"crown": 80.0, "seal": 75.0, "gun": 0.0}.get(CONCEPT, 9.0) * drop         # 왕관 · 도장: 옆으로 눕는다
    base.update(rl=(0, 0.25 * wob * live, fall_z * drop), th=SIGN * 18 * wob * live + tilt, rollz=side,
                orb_s=max(0.05, 1 - drop), orb_spin=6.0 * min(f, 20), eyes=max(0.05, 1 - drop))
    return Core(**base)


def build_pose(cfn, f):
    c = cfn(f)
    out = {}
    out["root"] = (c.rl, (0, 0, c.yaw), (1, 1, 1))
    out["body"] = ((0, 0, 0), (c.th, c.tw, c.rollz), (1, 1, 1))
    out["orbit"] = ((0, 0, 0), (0, c.orb_spin, 0), (c.orb_s,) * 3)
    s = max(c.fx, 0.001)
    out["fx"] = ((0, 0, 0), (0, c.fx_rot, 0), (s, s, s))
    if "eyes" in GROUPS:
        out["eyes"] = ((0, 0, 0), (0, 0, 0), (1, max(0.05, c.eyes), 1))   # 위로 선 본의 local Y = 위아래
    return out


ANIMS = [("Idle", 60, c_idle), ("Slash", T(40), c_slash), ("Thrust", T(36), c_thrust), ("Blunt", T(42), c_blunt),
         ("Guard", T(30), c_guard), ("Evade", T(26), c_evade), ("Hit", 22, c_hit), ("Down", 50, c_down)]

bpy.context.preferences.edit.keyframe_new_interpolation_type = 'LINEAR'
arm.animation_data_create()
names = [b.name for b in arm.pose.bones]
Rd = math.radians
for name, L, fn in ANIMS:
    arm.animation_data.action = None
    for f in range(L + 1):
        pose = build_pose(fn, f)
        for bn in names:
            pb = arm.pose.bones[bn]
            l, r, s = pose.get(bn, ((0, 0, 0), (0, 0, 0), (1, 1, 1)))
            pb.location = l
            pb.rotation_euler = (Rd(r[0]), Rd(r[1]), Rd(r[2]))
            pb.scale = s
            for prop in ("location", "rotation_euler", "scale"):
                pb.keyframe_insert(prop, frame=f, group=bn)
    act = arm.animation_data.action
    act.name = name
    act.use_fake_user = True
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, L
    act.use_cyclic = name == "Idle"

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
