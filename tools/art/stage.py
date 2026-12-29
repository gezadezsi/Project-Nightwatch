import sys
from kit import *

def setup(width, height, samples, sky="8a93a0", strength=0.55):
    bpy.ops.wm.read_factory_settings(use_empty=True); MATS.clear()
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"; sc.cycles.samples = samples; sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 4; sc.cycles.use_adaptive_sampling = True
    sc.render.resolution_x, sc.render.resolution_y = width, height
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = lin(sky); bg.inputs["Strength"].default_value = strength

def sun(elev=34, az=-50, energy=4.2, colour="ffe2b8"):
    l = bpy.data.lights.new("sun", "SUN"); l.energy = energy; l.color = lin(colour)[:3]; l.angle = math.radians(2)
    o = link(bpy.data.objects.new("sun", l)); o.rotation_euler = (math.radians(90 - elev), 0, math.radians(az))

def camera(target, scale, elev=38, az=45):
    c = bpy.data.cameras.new("c"); c.type = "ORTHO"; c.ortho_scale = scale
    o = link(bpy.data.objects.new("c", c)); bpy.context.scene.camera = o
    e, a = math.radians(elev), math.radians(az)
    d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
    o.location = Vector(target) + d * 60
    o.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()

def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
