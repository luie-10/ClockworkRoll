# 도감/정보창용 초상화: blender -b GodHand.blend -P render_portrait.py -- <출력 png>
# 투명 배경, 발(받침 끝)이 아래 가장자리 — Unity에서 피벗 아래 가운데 스프라이트로 쓴다.
import bpy, sys, math
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = args[0]
VIEW = [float(v) for v in args[1].split(",")] if len(args) > 1 else [-0.45, -1, 0.18]   # 카메라가 놓이는 방향 (모델 기준)
W, H, SS = 192, 256, 4          # 최종 크기, 슈퍼샘플 배율
scene = bpy.context.scene
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
arm.animation_data.action = bpy.data.actions["Idle"]
scene.frame_set(10)

for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        scene.render.engine = eng
        break
    except TypeError:
        pass
scene.render.resolution_x, scene.render.resolution_y = W * SS, H * SS
scene.render.film_transparent = True
scene.render.use_motion_blur = False
scene.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("W")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.25, 0.22, 0.2, 1)
scene.world = world


def light(name, energy, rot, color):
    d = bpy.data.lights.new(name, "SUN")
    d.energy = energy
    d.color = color
    o = bpy.data.objects.new(name, d)
    o.rotation_euler = [math.radians(a) for a in rot]
    scene.collection.objects.link(o)


light("Key", 3.5, (50, 0, -35), (1, 0.95, 0.88))
light("Rim", 2.5, (-60, 0, 160), (0.75, 0.82, 1.0))
light("Fill", 0.8, (70, 0, 60), (1, 0.85, 0.7))

cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
scene.collection.objects.link(cam)
scene.camera = cam
cam.data.type = "ORTHO"
# 자동 구도: 평가된 메시를 카메라 평면에 투영해 꼭 맞게 (여백 6%)
d = Vector(VIEW).normalized()
rot = (-d).to_track_quat("-Z", "Y")
right, up = rot @ Vector((1, 0, 0)), rot @ Vector((0, 1, 0))
ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
pts = [ev.matrix_world @ v.co for v in ev.data.vertices]
xs, ys = [p.dot(right) for p in pts], [p.dot(up) for p in pts]
cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
cam.data.ortho_scale = max(max(ys) - min(ys), (max(xs) - min(xs)) * H / W) * 1.06
target = right * cx + up * cy
cam.location = target + d * 30
cam.rotation_euler = rot.to_euler()

tmp = out + ".big.png"
scene.render.filepath = tmp
bpy.ops.render.render(write_still=True)

# 상자 필터로 축소
im = bpy.data.images.load(tmp)
a = np.array(im.pixels[:], dtype=np.float32).reshape(H * SS, W * SS, 4)
rgb = a[..., :3] * a[..., 3:4]                      # 프리멀티플라이 후 평균 (가장자리 테두리 방지)
rgb = rgb.reshape(H, SS, W, SS, 3).mean(axis=(1, 3))
al = a[..., 3].reshape(H, SS, W, SS).mean(axis=(1, 3))
rgb = np.where(al[..., None] > 1e-4, rgb / np.maximum(al[..., None], 1e-4), 0)
small = np.concatenate([rgb, al[..., None]], axis=2)

# 아래 가장자리에 받침 끝이 닿게 (빈 줄 제거 후 아래로 붙임)
rows = np.where(small[..., 3].max(axis=1) > 0.02)[0]
if len(rows):
    shift = rows.min()                               # Blender 픽셀은 아래 줄부터
    small = np.roll(small, -shift, axis=0)
    small[H - shift:] = 0
img = bpy.data.images.new("portrait", W, H, alpha=True)
img.pixels = small.ravel()
img.filepath_raw = out
img.file_format = "PNG"
img.save()
import os
os.remove(tmp)
print("[portrait] saved", out, "bottom shift", rows.min() if len(rows) else None, "top row", rows.max() if len(rows) else None)
