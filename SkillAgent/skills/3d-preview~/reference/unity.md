# Unity to preview, preview to Unity

## Export a model

1. Open the game scene (the camera and light come from it). Prefer a scene path as `source`: scale and camera are then the game's own.
2. Copy `assets/export-model.cs.txt`, change the parameters at the top, run it with `script-execute` (`isMethodBody: true`). It only reads;
   the one file it writes is `outFile`, which goes in `UIPreview/<name>-src/models/`.
3. Paste the returned `camera:` and `light:` lines into `options.js`. Read every line under `CẢNH BÁO`.

One JSON per model; `import` each and call `E.add(MODEL, x, y, z)`. Runtime-spawned model: enter play mode, or use the prefab path with
`sceneScale` and set `camera` by hand. Pose: `clipPath` + `clipTime` (asset only); clips are not played, only one pose is baked.

| Warning or symptom | Do |
|---|---|
| Shader is not URP Lit/Unlit | Compare with a game capture, adjust the colour, write the difference in the README |
| Mesh has vertex colours | Set `vertexColors = true` if the shader uses them |
| Noise or dissolve does nothing on a model | The mesh has no UV; the uber material will fail in Unity too |
| Unity MCP not connected, or export fails | Stop and tell the user. Do not draw a stand-in |

## Conversion

| | three.js (preview) | Unity |
|---|---|---|
| Position | `(x, y, z)` | `(-x, y, z)` |
| Rotation (quaternion) | `(x, y, z, w)` | `(x, -y, -z, w)` |
| Rotation around one axis, radians | `rotation.x`, `.y`, `.z` | degrees: `x`, `-y`, `-z`. Several axes at once: convert the quaternion |
| Part pivot | `part('Head')`, axes of the model root | same pivot, but the bone or FBX child may have rotated axes: rotate around the root's axis |
| Unit | 1 | 1 (exported at world scale) |
| Camera, sun in `options.js` | already Unity numbers | copy as is |
| Colour hex | sRGB | same hex in the Inspector |
| `intensity` of `uber` | multiplier on linear colour | HDR colour intensity = log2(value) stops; clips at 1 without HDR + bloom |
| Light intensity | handled (x PI) | 1 = 1 |
| `roughness` | r | `_Smoothness` = 1 - r |

The preview blends in linear space, like a project with Color Space = Linear. In a Gamma project additive layers look brighter in Unity.

| `blend` | Unity blend | vtc-vfx `uber` |
|---|---|---|
| `add` | SrcAlpha One | `add` |
| `alpha` | SrcAlpha OneMinusSrcAlpha | `alpha` |
| `premul` | One OneMinusSrcAlpha | `premul` |
| `mul` | DstColor Zero | `mul` |

| Kit | Unity |
|---|---|
| `particles` `n`, burst at one time | one emitter, `bursts: [[t, n]]`; Max Particles = n |
| `particles` looping (`(t * f + rnd(i)) % 1`) | `rateOverTime` = n x f, lifetime 1 / f |
| `o.w`, `o.h` | Start Size (diameter, world units); different values = 3D Start Size |
| `o.a`, `o.color` over time | Color over Lifetime |
| `o.w` over time | Size over Lifetime |
| `o.dir` | Render Mode Stretched Billboard; long side = `o.h` |
| Position eased with `OutQuad` / `OutCubic` | Start Speed = 2 or 3 x distance / lifetime, plus Limit Velocity (drag), or a Velocity curve |
| `a*x - b*x*x` on Y | Start Speed `a` upward, gravity = 2 x b / 9.81 |
| `shape` | `glow`, `soft`, `dot`, `ring`, `star`, `smoke`: closest texture from `vfx-texture` |
| `shards` | Mesh emitter, or pooled objects when they must land and stay |
| `uber` `pattern`, `scroll`, `tiling`, `fresnel`, `dissolve`, `edge` | same keys of `vtc-vfx` `uber`; `pattern` becomes the texture |
| `overlay` | extra material on the Renderer. A mesh with several submeshes needs a second Renderer |
| `decal` | mesh `ring` / `disc` lying on the ground, not a URP Decal |
| `mat('Body').color` | `MaterialPropertyBlock`, or a second material when SRP Batcher matters |
| `rnd` | random seed; the exact scatter differs, the count and range must not |

`ease.*` uses DOTween's names and formulas: `ease.OutBack(seg(t, .2, .4))` = `.SetEase(Ease.OutBack)`, duration 0.4, delay 0.2.

## What URP mobile can do

- Fine: Lit, Simple Lit, Unlit, `uber`, up to about 5 emitters per effect, one additive or alpha overlay on a model.
- Write `warn` on the option: custom shader or Shader Graph, screen distortion or refraction (needs Opaque Texture), soft particles
  (needs Depth Texture), bloom as the main look, extra realtime lights or shadows, large stacked transparent areas, fluid or cloth simulation.
- `new THREE.ShaderMaterial(...)` in `options.js` is a custom shader: `warn` is mandatory.

## Compare after building

Capture Unity from the game camera (`screenshot-game-view`), same pose and moment, UI hidden, then:
`node .claude/skills/3d-preview/assets/shots.mjs UIPreview/<name>.html <dir> --vs <unity.png> B 0.8`
Check in this order: size and position on screen, silhouette, timing, colour, density. Particles: use `ParticleSystem.Simulate(t, true, true)`.
