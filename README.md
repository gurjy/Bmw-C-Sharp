# BMW M4 2021 — PBR Renderer with Dynamic Sunset

A real-time physically-based renderer for the BMW M4 2021 model written in C# for **Unity 6** (ported from the original C/raylib 6.0 version). Features a procedural atmospheric sunset sky that the car paint reflects in real time (IBL), with multiple factory paint colors selectable at runtime.

![BMW M4 PBR](https://img.shields.io/badge/renderer-PBR-blue) ![language](https://img.shields.io/badge/language-C%23-orange) ![unity](https://img.shields.io/badge/Unity-6-green)

---

## ✨ Features

- **Full PBR Pipeline** — Cook-Torrance BRDF with GGX normal distribution, Smith geometry, Schlick Fresnel
- **Clearcoat Layer** — Second specular lobe for realistic automotive paint depth
- **Analytic IBL** — Car body reflects the procedural sky in real time (no pre-baked cubemaps)
- **Procedural Sunset Sky** — Physics-based atmospheric scattering:
  - Rayleigh scattering (blue zenith)
  - Mie scattering (warm horizon, sun glow)
  - Solar disk with angular falloff
  - Star field at night
  - Smooth day → sunset → night cycle
- **Real GLB Materials** — 57 PBR materials extracted from the glTF 2.0 file (metallic, roughness, clearcoat, emissive, alpha mode)
- **Per-Mesh Rendering** — Each of the 202 meshes uses its correct material (not just `materials[0]`)
- **5 Factory Paint Colors** — Switch at runtime (keys 1–5):
  1. Carbon Black
  2. Marina Bay Blue (default)
  3. Frozen Silver
  4. San Marino Red
  5. Sunset Orange
- **Car Physics** — Drag, roll resistance, bicycle model; progressive steering with self-centering, grip-limited at speed, handbrake drift with side slip. Front wheels steer, all wheels spin, the steering wheel turns
- **4 Camera Modes** — FOLLOW (chase cam), FIRST PERSON (cockpit), FREE FLY, ORBITAL — switch with TAB, `V` toggles first person
- **Environment** — Straight road with dashed center line, grass and crop fields, wooden fence, pine/broadleaf/birch trees, bushes, rocks, farmhouses with lit windows, hay bales, street lamps that light the road at dusk, roadside posts, drifting clouds, distant mountains, haze. Transparent car windows. Everything is fixed in the world and recycled along the road, so it never ends
- **Cross-Platform** — Any platform Unity builds for

---

## 🎮 Controls

| Key / Action | Effect |
|--------------|--------|
| `W` / `↑` | Accelerate |
| `S` / `↓` | Brake / Reverse |
| `A` / `←` | Steer left |
| `D` / `→` | Steer right |
| `SPACE` | Handbrake (drift) |
| `1` – `5` | Switch paint color |
| `TAB` | Switch camera mode (FOLLOW → FIRST PERSON → FREE → ORBITAL) |
| `V` | First person on/off |
| Mouse | Orbit (ORBITAL) / Look around (FIRST PERSON, FREE) |
| Scroll wheel | Zoom (ORBITAL/FOLLOW) / FOV (FREE) |
| `SHIFT` | Speed boost (FREE mode) |
| `Q` / `E` | Up / Down (FREE mode) |
| `ESC` | Quit |

---

## 📦 Open & Run (Unity)

### Prerequisites
- **Unity 6** (6000.3 LTS or newer) via Unity Hub

### Run
1. Unity Hub → **Add** → **Add project from disk** → select this folder
2. Open the scene `Assets/BMW/BmwM4.unity`
3. Press **Play**

Packages (`glTFast` for the `.glb`, `Input System`) are resolved automatically from `Packages/manifest.json`.

### Build an executable
**File → Build Profiles** → pick the platform → **Build**. The scene is already in the build list; window 1280×720.

---

## 🏗 Project Structure

```
.
├── Assets/BMW/
│   ├── bmw_m4.glb          # Source model (glTF 2.0, imported by glTFast, textures embedded)
│   ├── BmwM4.unity         # Scene: one camera with the BmwM4 component
│   ├── BmwM4.cs            # Physics, cameras, sun cycle, paint, HUD (port of main.c)
│   ├── BmwWorld.cs         # Environment: grass, road, trees, rocks, lamps, posts
│   ├── GlbMaterials.cs     # 57 PBR materials from the GLB (port of matdata.h)
│   ├── BmwPbr.shader       # Cook-Torrance + clearcoat + sky IBL (port of pbrVS/pbrFS)
│   ├── BmwSky.shader       # Procedural sunset sky used as skybox (port of skyboxVS/FS)
│   └── BmwSky.cginc        # SkyColor() + tone mapping, shared by both shaders
├── Packages/manifest.json
├── ProjectSettings/
└── README.md
```

> The original C/raylib version (CMake, `src/main.c`, `matdata.h`, `mattex.h`) is in git history at commit `1ca04af`.

---

## 🔬 Technical Details

### PBR Shader (`BmwPbr.shader`)
- **BRDF**: Cook-Torrance with GGX NDF, Smith-GGX geometry, Schlick Fresnel
- **Clearcoat**: Thin-film approximation with separate roughness
- **IBL**: Single `SkyColor()` call for reflection + diffuse ambient
- **Tone mapping**: Reinhard-ish `x/(x+1)` + gamma 2.2
- **No cubemap** — sky is a pure shader function (`BmwSky.cginc`) shared with the skybox

### Sky Model (`SkyColor()` in `BmwSky.cginc`)
```hlsl
float3 SkyColor(float3 viewDir, float3 sunDir) {
    // Rayleigh (zenith) + Mie (horizon/sun) + solar disk + stars
    // Driven by sunDir.y (elevation) — fully analytic, no textures
}
```
- Sun elevation drives color temperature, horizon warmth, disk intensity
- Stars fade in when `sunDir.y < -0.08`

### Material Pipeline
1. glTFast imports `bmw_m4.glb` (meshes, hierarchy, embedded textures)
2. At startup `BmwM4.cs` replaces every glTF material with a `BMW/Pbr` material, matched by name against `GlbMaterials.cs` (clearcoat is not imported by glTFast in the Built-in pipeline, hence the table)
3. Glass (`alphaMode BLEND`) goes in the transparent queue without depth write

### Camera System
- **FOLLOW**: Spring-damped chase camera behind car, adjustable distance (scroll wheel)
- **ORBITAL**: Mouse orbit around car, zoom with scroll wheel
- **FIRST PERSON**: Driver's eyes behind the steering wheel, mouse look relative to the car, view leans into turns
- **FREE**: WASD+QE movement, mouse look, SHIFT for speed

### Physics Model
- Bicycle model steering: `angularVel = speed * tan(steerAngle) / wheelbase` (wheelbase measured from the model's wheels)
- Steering input ramps in over 0.4 s and returns to center; max angle limited by lateral grip: `tan(steer) <= a_lat * wheelbase / v²`
- Grip: the travel direction follows the heading; with the handbrake rear grip drops and the car slides
- Drag force: `F_drag = -C_d * v * |v|`
- Rolling resistance: `F_roll = -C_rr * v`
- Handbrake: Additional braking force and reduced grip for drifting

---

## 📸 Screenshots

*(Add your own screenshots here — the app renders at 1280×720 by default)*

---

## 📄 License

MIT License — free to use, modify, and distribute.

---

## 🙏 Credits

- **Model**: "2021 BMW M4 Competition" by Ricy on Sketchfab — CC-BY-NC-4.0 (non-commercial)
- **Engine**: Unity 6 + glTFast (original renderer: raylib 6.0 by @raysan5)
- **Atmospheric scattering**: Simplified Hosek/Wilkie model
- **PBR reference**: "Real-Time Rendering, 4th Ed.", Karis (2013), Lagarde (2014)