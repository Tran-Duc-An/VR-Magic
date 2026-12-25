"""Simulate fire, smoke or an explosion in Blender and pack it into an 8x8 flipbook sheet.

    blender -b --factory-startup --python render_flipbook.py -- KIND OUT.png CACHE_DIR [--res 96] [--samples 24] [--cell 256]

KIND: fire (seamless loop), smoke (one puff), explosion (one shot).
Output: straight-alpha PNG, frame 0 at the top left, 64 frames.
"""
import argparse
import math
import os
import sys

import bpy
import numpy as np

GRID = 8
FRAMES = GRID * GRID
LOOP_BLEND = 16

# first: first rendered frame. step: simulation frames per sheet frame.
KINDS = {
    "fire": dict(first=50, step=1, count=FRAMES + LOOP_BLEND, height=3.3, center=1.05, view=2.6),
    "smoke": dict(first=8, step=1, count=FRAMES, height=3.6, center=1.5, view=3.85),
    "explosion": dict(first=2, step=1, count=FRAMES, height=4.6, center=1.5, view=3.9),
}


def args():
    p = argparse.ArgumentParser()
    p.add_argument("kind", choices=KINDS)
    p.add_argument("out")
    p.add_argument("cache")
    p.add_argument("--res", type=int, default=96)
    p.add_argument("--samples", type=int, default=24)
    p.add_argument("--cell", type=int, default=256)
    p.add_argument("--reuse", action="store_true", help="shade the bake already in CACHE_DIR again")
    return p.parse_args(sys.argv[sys.argv.index("--") + 1:])


def key(owner, path, frames):
    for frame, value in frames:
        setattr(owner, path, value)
        owner.keyframe_insert(path, frame=frame)


def add_domain(kind, spec, a, last):
    h = spec["height"]
    width = h * 0.9
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, h / 2 - 0.25))
    dom = bpy.context.object
    dom.scale = (width, width, h)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    mod = dom.modifiers.new("Fluid", "FLUID")
    mod.fluid_type = "DOMAIN"
    d = mod.domain_settings
    d.domain_type = "GAS"
    d.resolution_max = a.res
    d.use_adaptive_domain = False
    d.use_noise = True
    d.noise_scale = 2
    d.noise_strength = 0.7 if kind == "fire" else 1.4
    d.cache_type = "ALL"
    d.cache_directory = a.cache
    d.cache_frame_start = 1
    d.cache_frame_end = last
    d.use_dissolve_smoke = True
    if kind == "fire":
        d.vorticity = 0.45
        d.alpha, d.beta = 0.25, 3.0
        d.burning_rate = 0.5
        d.flame_smoke = 0.05
        d.flame_vorticity = 1.3
        d.flame_max_temp = 2.4
        d.dissolve_speed = 12
    elif kind == "smoke":
        d.vorticity = 0.25
        d.alpha, d.beta = 0.05, 0.35
        d.time_scale = 0.8
        d.dissolve_speed = 110
    else:
        d.vorticity = 0.3
        d.alpha, d.beta = 0.1, 1.0
        d.time_scale = 0.75
        d.burning_rate = 0.22
        d.flame_smoke = 1.3
        d.flame_vorticity = 0.9
        d.flame_max_temp = 3.0
        d.dissolve_speed = 85
    return dom, d


def add_flow(name, loc, radius, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=radius, location=loc)
    o = bpy.context.object
    o.name = name
    o.scale = scale
    o.hide_render = True
    mod = o.modifiers.new("Fluid", "FLUID")
    mod.fluid_type = "FLOW"
    f = mod.flow_settings
    f.flow_behavior = "INFLOW"
    f.surface_distance = 0.5
    tex = bpy.data.textures.new(name, "CLOUDS")
    tex.noise_scale = 0.22
    tex.contrast = 1.8
    f.use_texture = True
    f.noise_texture = tex
    f.texture_size = 1.0
    key(f, "texture_offset", [(1, 0.0), (200, 25.0)])
    return o, f


def stir(location, strength, size):
    bpy.ops.object.effector_add(type="TURBULENCE", location=location)
    field = bpy.context.object.field
    field.strength, field.size, field.flow = strength, size, 0.0


def add_flows(kind):
    if kind == "fire":
        # Several small, uneven sources, so that separate tongues rise with gaps between them.
        for i, (x, y, z, r, fuel) in enumerate([(-0.3, 0.05, 0.06, 0.17, 1.0), (0.02, -0.08, 0.0, 0.21, 1.3),
                                                (0.31, 0.06, 0.1, 0.15, 0.9), (0.08, 0.2, 0.04, 0.14, 0.8)]):
            o, f = add_flow(f"Bed{i}", (x, y, z), r, (1, 1, 0.55))
            f.flow_type = "FIRE"
            f.fuel_amount = fuel
            f.noise_texture.noise_scale = 0.16
            f.noise_texture.contrast = 2.6
            key(f, "texture_offset", [(1, i * 3.7), (200, i * 3.7 + 45.0)])
        return
    if kind == "smoke":
        # A short burst of unequal lumps flung apart, then stirred by turbulence, gives a billowing puff.
        for i, (x, y, z, r) in enumerate([(0, 0, 1.0, 0.36), (0.27, 0.05, 1.15, 0.24), (-0.25, -0.08, 1.2, 0.22),
                                          (0.05, -0.1, 1.4, 0.23), (-0.12, 0.12, 0.8, 0.22)]):
            _, f = add_flow(f"Puff{i}", (x, y, z), r)
            f.flow_type = "SMOKE"
            f.density = 1.0
            f.temperature = 0.6
            f.use_initial_velocity = True
            f.velocity_normal = 0.9
            f.velocity_random = 0.5
            f.velocity_coord = (x * 1.1, y * 1.1, (z - 1.1) * 0.8 + 0.1)
            f.noise_texture.contrast = 2.6
            key(f, "use_inflow", [(1, True), (7, False)])
        stir((0, 0, 1.3), 2.5, 0.45)
        return
    # Several offset bursts, so that the fireball is lumpy instead of a ball.
    for i, (x, y, z, r) in enumerate([(0, 0, 0.55, 0.42), (0.34, 0.1, 0.45, 0.27), (-0.32, -0.12, 0.5, 0.28), (0.05, -0.25, 0.9, 0.25)]):
        _, f = add_flow(f"Blast{i}", (x, y, z), r)
        f.flow_type = "BOTH"
        f.fuel_amount = 2.6
        f.density = 1.4
        f.temperature = 1.5
        f.use_initial_velocity = True
        f.velocity_normal = 1.1
        f.velocity_random = 0.8
        f.velocity_coord = (x * 1.6, y * 1.6, (z - 0.6) * 1.2 + 0.25)
        f.noise_texture.contrast = 2.6
        key(f, "use_inflow", [(1, True), (6 + i % 2, False)])
    stir((0, 0, 1.2), 1.4, 0.4)


def add_material(dom, kind):
    m = bpy.data.materials.new("Volume")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    vol = nt.nodes.new("ShaderNodeVolumePrincipled")
    nt.links.new(vol.outputs[0], out.inputs["Volume"])
    vol.inputs["Density Attribute"].default_value = "density"
    vol.inputs["Color Attribute"].default_value = ""
    vol.inputs["Temperature Attribute"].default_value = ""
    vol.inputs["Anisotropy"].default_value = 0.2
    if kind == "smoke":
        vol.inputs["Color"].default_value = (0.82, 0.82, 0.82, 1)
        vol.inputs["Density"].default_value = 9.0
    else:
        vol.inputs["Color"].default_value = (0.13, 0.115, 0.1, 1) if kind == "fire" else (0.22, 0.2, 0.185, 1)
        vol.inputs["Density"].default_value = 1.5 if kind == "fire" else 11.0
        # Flame field -> color ramp (deep red to pale yellow) and steep emission.
        attr = nt.nodes.new("ShaderNodeAttribute")
        attr.attribute_name = "flame"
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        cr = ramp.color_ramp
        cr.elements[0].position, cr.elements[0].color = 0.05, (0.3, 0.015, 0.0, 1)
        cr.elements[1].position, cr.elements[1].color = 0.95, (1.0, 0.72, 0.34, 1)
        for pos, col in ((0.35, (0.7, 0.07, 0.004, 1)), (0.65, (1.0, 0.27, 0.025, 1))):
            e = cr.elements.new(pos)
            e.color = col
        power = nt.nodes.new("ShaderNodeMath")
        power.operation = "POWER"
        power.inputs[1].default_value = 2.0 if kind == "fire" else 1.7
        gain = nt.nodes.new("ShaderNodeMath")
        gain.operation = "MULTIPLY"
        gain.inputs[1].default_value = 11.0 if kind == "fire" else 75.0
        nt.links.new(attr.outputs["Fac"], ramp.inputs[0])
        nt.links.new(attr.outputs["Fac"], power.inputs[0])
        if kind == "explosion":
            # Moving dark patches of soot, with bright cracks between them.
            coord = nt.nodes.new("ShaderNodeTexCoord")
            noise = nt.nodes.new("ShaderNodeTexNoise")
            noise.noise_dimensions = "4D"
            noise.inputs["Scale"].default_value = 2.6
            noise.inputs["Detail"].default_value = 4.0
            noise.inputs["Roughness"].default_value = 0.6
            w = noise.inputs["W"]
            for frame, value in ((1, 0.0), (100, 3.0)):
                w.default_value = value
                w.keyframe_insert("default_value", frame=frame)
            crack = nt.nodes.new("ShaderNodeMapRange")
            crack.interpolation_type = "SMOOTHSTEP"
            crack.inputs["From Min"].default_value = 0.46
            crack.inputs["From Max"].default_value = 0.62
            crack.inputs["To Min"].default_value = 0.04
            patched = nt.nodes.new("ShaderNodeMath")
            patched.operation = "MULTIPLY"
            nt.links.new(coord.outputs["Object"], noise.inputs["Vector"])
            nt.links.new(noise.outputs["Fac"], crack.inputs["Value"])
            nt.links.new(power.outputs[0], patched.inputs[0])
            nt.links.new(crack.outputs["Result"], patched.inputs[1])
            nt.links.new(patched.outputs[0], gain.inputs[0])
        else:
            nt.links.new(power.outputs[0], gain.inputs[0])
        nt.links.new(ramp.outputs[0], vol.inputs["Emission Color"])
        nt.links.new(gain.outputs[0], vol.inputs["Emission Strength"])
    dom.data.materials.clear()
    dom.data.materials.append(m)


def add_view(kind, spec):
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    bpy.context.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = spec["view"]
    cam.location = (0, -12, spec["center"])
    cam.rotation_euler = (math.pi / 2, 0, 0)
    bpy.context.scene.camera = cam

    def sun(rot, energy, color):
        l = bpy.data.lights.new("Sun", "SUN")
        l.energy, l.color, l.angle = energy, color, 0.4
        o = bpy.data.objects.new("Sun", l)
        o.rotation_euler = rot
        bpy.context.collection.objects.link(o)

    # Smoke is lit again in Unity, so it gets broad, nearly neutral light with some shape.
    k = 1.0 if kind == "smoke" else 0.35
    sun((math.radians(35), 0, math.radians(-25)), 3.0 * k, (1, 0.98, 0.95))
    world = bpy.data.worlds.new("World")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.9, 0.95, 1, 1)
    bg.inputs[1].default_value = 0.55 * k


def setup_render(a):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.samples = a.samples
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 4
    s.cycles.volume_bounces = 2
    s.render.film_transparent = True
    s.render.resolution_x = s.render.resolution_y = a.cell
    s.render.resolution_percentage = 100
    s.view_settings.view_transform = "Standard"
    s.render.image_settings.file_format = "OPEN_EXR"
    s.render.image_settings.color_mode = "RGBA"
    s.render.image_settings.color_depth = "16"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for backend in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            if any(d.type == backend for d in prefs.devices):
                for d in prefs.devices:
                    d.use = d.type == backend
                s.cycles.device = "GPU"
                print("DEVICE", backend)
                return
        except TypeError:
            continue
    print("DEVICE CPU")


def render_frames(spec, a):
    s = bpy.context.scene
    frames = []
    for i in range(spec["count"]):
        s.frame_set(spec["first"] + i * spec["step"])
        path = os.path.join(a.cache, f"r_{i:03d}.exr")
        s.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        px = np.empty(a.cell * a.cell * 4, np.float32)
        img.pixels.foreach_get(px)
        bpy.data.images.remove(img)
        frames.append(px.reshape(a.cell, a.cell, 4))
        print("FRAME", i, "alpha", round(float(frames[-1][..., 3].mean()), 4), flush=True)
    return np.stack(frames)


def edge_mask(n, inner=0.86):
    c = np.abs(np.linspace(-1, 1, n))
    f = np.clip((1 - c) / (1 - inner), 0, 1)
    f = f * f * (3 - 2 * f)
    return f[None, :, None] * f[:, None, None]


def main():
    a = args()
    os.makedirs(a.cache, exist_ok=True)
    spec = KINDS[a.kind]
    last = spec["first"] + spec["step"] * spec["count"] + 1
    scene_file = os.path.join(a.cache, "baked.blend")
    if a.reuse:
        # The saved file points at its bake; only shading, camera and lights are built again.
        bpy.ops.wm.open_mainfile(filepath=scene_file)
        dom = bpy.data.objects["Domain"]
        for o in [o for o in bpy.data.objects if o.type in {"CAMERA", "LIGHT"}]:
            bpy.data.objects.remove(o)
    else:
        bpy.ops.object.select_all(action="SELECT")
        bpy.ops.object.delete()
        s = bpy.context.scene
        s.frame_start, s.frame_end = 1, last
        dom, _ = add_domain(a.kind, spec, a, last)
        dom.name = "Domain"
        add_flows(a.kind)
        bpy.context.view_layer.objects.active = dom
        dom.select_set(True)
        print("BAKE", a.kind, "res", a.res, "frames", last, flush=True)
        with bpy.context.temp_override(object=dom, active_object=dom):
            print("BAKE RESULT", bpy.ops.fluid.bake_all(), flush=True)
        bpy.ops.wm.save_as_mainfile(filepath=scene_file)
    add_material(dom, a.kind)
    add_view(a.kind, spec)
    setup_render(a)

    f = render_frames(spec, a)  # linear, premultiplied, bottom row first
    if a.kind == "fire":
        # Fade the flat underside at the sources and the faint tips before the top (rows start at the bottom).
        z = spec["center"] + (np.linspace(0, 1, a.cell, dtype=np.float32) - 0.5) * spec["view"]
        foot = np.clip((z + 0.12) / 0.4, 0, 1)
        tip = np.clip((spec["center"] + spec["view"] / 2 - z) / 0.6, 0, 1)
        f = f * (foot * foot * (3 - 2 * foot) * tip * tip * (3 - 2 * tip))[None, :, None, None]
    if a.kind != "fire":
        # Round off the thin outer smoke, which would otherwise take the square shape of the domain.
        c = np.linspace(-1, 1, a.cell, dtype=np.float32)
        u = np.clip((1 - np.hypot(c[None, :], c[:, None])) / 0.3, 0, 1)
        f = f * (u * u * (3 - 2 * u))[None, :, :, None]
    border = np.concatenate([f[:, 0, :, 3], f[:, -1, :, 3], f[:, :, 0, 3], f[:, :, -1, 3]], axis=1)
    print("BORDER max alpha", round(float(border.max()), 4), "mean", round(float(border.mean()), 5))
    if a.kind == "fire":
        # Cross-fade the extra tail into the head, so that frame 63 runs into frame 0.
        w = np.linspace(0, 1, LOOP_BLEND, dtype=np.float32)[:, None, None, None]
        f[:LOOP_BLEND] = f[FRAMES:FRAMES + LOOP_BLEND] * (1 - w) + f[:LOOP_BLEND] * w
        f = f[:FRAMES]
    f = f * edge_mask(a.cell)

    if a.kind != "fire":
        # One shot: thin out to nothing by the last frame.
        t = np.linspace(0, 1, FRAMES, dtype=np.float32)
        start = 0.3 if a.kind == "smoke" else 0.55
        u = np.clip((t - start) / (1 - start), 0, 1)
        f = f * (1 - u * u * (3 - 2 * u))[:, None, None, None]

    # Emissive volumes add light without covering, so take alpha from brightness too.
    rgb, alpha = np.clip(f[..., :3], 0, None), np.clip(f[..., 3], 0, 1)
    if a.kind != "smoke":
        # Each channel saturates on its own, so that thick flame turns pale yellow and thin flame stays red.
        rgb = 1 - np.exp(-1.5 * np.power(rgb, 1.15))
    if a.kind != "smoke":
        alpha = np.maximum(alpha, np.clip(rgb.max(axis=-1), 0, 1))
    straight = rgb / np.maximum(alpha, 1e-4)[..., None]
    straight = straight / (1 + np.maximum(straight.max(axis=-1, keepdims=True) - 1, 0))  # keep hue when too bright
    srgb = np.where(straight <= 0.0031308, straight * 12.92, 1.055 * np.power(np.maximum(straight, 1e-8), 1 / 2.4) - 0.055)

    n = a.cell
    sheet = np.zeros((GRID * n, GRID * n, 4), np.float32)
    for i in range(FRAMES):
        row, col = i // GRID, i % GRID
        y = (GRID - 1 - row) * n  # image rows start at the bottom
        sheet[y:y + n, col * n:(col + 1) * n, :3] = srgb[i]
        sheet[y:y + n, col * n:(col + 1) * n, 3] = alpha[i]
    img = bpy.data.images.new("Sheet", GRID * n, GRID * n, alpha=True)
    img.alpha_mode = "STRAIGHT"
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(sheet.ravel())
    img.filepath_raw = os.path.abspath(a.out)
    img.file_format = "PNG"
    img.save()
    print("SAVED", a.out, "coverage", round(float(alpha.mean()), 4))


main()
