# 미리보기 렌더: blender -b GodHand.blend -P render_preview.py -- <출력 폴더>
# hero.png (정면 3/4) + sheet_<Anim>.png (게임 카메라처럼 옆에서 본 프레임 6장)
import bpy, sys, os, math
import numpy as np
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
scene = bpy.context.scene
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")

for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        scene.render.engine = eng
        break
    except TypeError:
        pass
scene.render.resolution_x = scene.render.resolution_y = 360
scene.render.film_transparent = False
scene.render.use_motion_blur = False
world = bpy.data.worlds.new("W")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.045, 0.06, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
scene.world = world
scene.view_settings.view_transform = "Standard"

# 바닥
bpy.ops.mesh.primitive_plane_add(size=12)
floor = bpy.context.active_object
fm = bpy.data.materials.new("Floor")
fm.diffuse_color = (0.12, 0.1, 0.09, 1)
try:
    fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.1, 0.09, 1)
except Exception:
    pass
floor.data.materials.append(fm)


def light(name, typ, loc, energy, rot=None, color=(1, 1, 1)):
    d = bpy.data.lights.new(name, typ)
    d.energy = energy
    d.color = color
    o = bpy.data.objects.new(name, d)
    o.location = loc
    if rot:
        o.rotation_euler = [math.radians(a) for a in rot]
    scene.collection.objects.link(o)


light("Key", "SUN", (0, 0, 10), 3.5, rot=(50, 0, -35), color=(1, 0.95, 0.88))
light("Rim", "SUN", (0, 0, 10), 2.0, rot=(-60, 0, 160), color=(0.7, 0.8, 1.0))

cam_d = bpy.data.cameras.new("Cam")
cam_d.lens = 40
cam = bpy.data.objects.new("Cam", cam_d)
scene.collection.objects.link(cam)
scene.camera = cam


def aim(loc, target):
    cam.location = Vector(loc)
    d = Vector(target) - cam.location
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def render(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def tile(paths, dest, cols):
    imgs = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
        imgs.append(a)
        bpy.data.images.remove(im)
    h, w = imgs[0].shape[:2]
    rows = math.ceil(len(imgs) / cols)
    sheet = np.zeros((rows * h, cols * w, 4), dtype=np.float32)
    sheet[..., 3] = 1
    for i, a in enumerate(imgs):
        r, c = divmod(i, cols)
        r = rows - 1 - r   # Blender 이미지는 아래에서 위로
        sheet[r * h:(r + 1) * h, c * w:(c + 1) * w] = a
    img = bpy.data.images.new("sheet", cols * w, rows * h, alpha=True)
    img.pixels = sheet.ravel()
    img.filepath_raw = dest
    img.file_format = "PNG"
    img.save()
    for p in paths:
        os.remove(p)


# 영웅 컷
scene.render.resolution_x, scene.render.resolution_y = 720, 900
arm.animation_data.action = bpy.data.actions["Idle"]
scene.frame_set(10)
aim((-3.4, -6.2, 2.6), (0, 0, 2.0))
render(os.path.join(out, "hero.png"))
aim((3.6, 5.8, 2.9), (0, 0, 2.0))
render(os.path.join(out, "hero_back.png"))

# 애니메이션 시트 (옆모습: 앞(-Y)이 화면 왼쪽)
scene.render.resolution_x = scene.render.resolution_y = 300
aim((8.5, -0.6, 2.0), (0, -0.6, 1.7))
ANIMS = sys.argv[sys.argv.index("--") + 2:] or [a.name for a in bpy.data.actions]
for name in ANIMS:
    act = bpy.data.actions[name]
    arm.animation_data.action = act
    s, e = int(act.frame_range[0]), int(act.frame_range[1])
    frames = [round(s + (e - s) * k / 7) for k in range(8)]
    paths = []
    for f in frames:
        scene.frame_set(f)
        p = os.path.join(out, f"_{name}_{f}.png")
        render(p)
        paths.append(p)
    tile(paths, os.path.join(out, f"sheet_{name}.png"), 4)
    print("[preview]", name, frames)
