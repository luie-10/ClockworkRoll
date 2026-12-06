# 떠도는 유물 빌드 — 공용 도구(용사의 검 스크립트의 재질 · 메시 빌더 · 보간) + relic_body.py
# 실행: blender -b -P build_relic.py -- <crown|seal|scythe|gun|axe|dagger> <old|new> <fbx 경로> <blend 경로>
import bpy, bmesh, math, sys, os
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
CONCEPT, AGE, FBX_PATH, BLEND_PATH = argv[0], argv[1], argv[2], argv[3]
NAME = "Relic" + CONCEPT.capitalize() + AGE.capitalize()   # 예: RelicCrownOld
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



exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "relic_body.py"), encoding="utf-8").read())
