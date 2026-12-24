---
name: vtc-vfx
description: Uber material, meshes, pixel textures, pixelfx import and a reference image library for Unity VFX. Use together with matrix-vfx for "vệt chém", "sóng xung kích", "dissolve", "lửa có gradient", "vfx pixel", "hiệu ứng 2D pixel", "nhập pixelfx", "mesh vfx"; combat "vfx chiêu", "vùng sát thương", "đạn", "nổ", "buff"; UI "coin bay", "glow item hiếm", "hiệu ứng mở rương"; environment "mưa", "lửa đuốc", "sương mù"; or "chưa giống ref", "vfx chưa đẹp".
---

# VTC VFX (tool `vtc-vfx`)

**Language: write code comments and replies to the user in Vietnamese.**

The tool only compiles when the project has `com.vtcong.mcp`; action `pixelfx` also needs `com.unity.2d.sprite` and pixelfx installed
(VTC > Add Package > PixelFX). It is off by default: enable with `tool-set-enabled-state` `vtc-vfx` = true. The VFX workflow is still the
`matrix-vfx` skill (JSON spec, preview, history); assets made by this tool are used in `vfx-apply` by path.

## Workflow: the user approves a preview before anything real is created

1. Build a draft in `Assets/_MxVfxDraft/`: the prefab, plus materials/meshes/textures prefixed `_draft_`.
2. `vfx-preview` the draft (add a light `bg` if there is alpha blending). Send the image with a 1-2 line description, then stop and wait.
3. If the user wants changes, edit the draft and preview again. Once approved, create the real one at the target path (`Assets/VFX/...`
   or the path the user gave) with the same spec and recipes, then move the draft to the trash.

## Rules by effect type

Read exactly one more file when the effect is of that type:

- Skills, attacks, projectiles, damage areas, buffs: [reference/combat.md](reference/combat.md)
- Inside a Canvas, rewards, rarity: [reference/ui.md](reference/ui.md)
- Looping forever in a level, weather, water, fire, fog: [reference/environment.md](reference/environment.md)

For every type:

- Mobile: the backbone is a simple mesh with a texture moving on it; particles are only secondary. The limit is overlapping covered area,
  not particle count: a mesh shockwave is far lighter than the same ring made of smoke.
- Each overlapping transparent layer has its own `sortingOrder`, brightest on top, so nothing flickers when the camera moves.
- Data textures (noise, mask, flow) have sRGB off; ramps are uncompressed, Clamp, no mipmaps.
- Take from a pool, prewarm at load, `Clear` then `Play` on reuse, random seed on every spawn.
- An effect never deals damage or decides timing: gameplay calls it.

## Reference image library

Look here before guessing further when: the draft does not match the ref, the user has no ref, or better texture/shape ideas are needed.

- Location: `~/.vtc/VTC_Ref_VFXImage/` (Windows: `%USERPROFILE%\.vtc\VTC_Ref_VFXImage\`), shared by all projects. If missing, ask the
  user to click **VTC > VFX Ref Images (tải / cập nhật)**; if they do not download it, continue and say the library was not available.
- About 4000 images. Each is a 2x2 contact sheet of a real prefab, read left to right then down in time order. The path
  `<pack>/.../<PrefabName>.jpg` tells the effect type.
- Search: `Grep -i` on `index.txt` with English keywords and synonyms (`slash|sword`, `explosion|blast|nova`, `aura|buff`), then open the
  3-5 closest images with `Read` (absolute paths).
- Extract: shapes (mesh or billboard, how many layers), colour (core, edge, falloff to dark), rhythm (burst frame, fade frame), secondary
  detail. Rebuild with our own tools; do not copy the pack's assets. When sending the preview, name the ref files used.

## When to use what

| Need | Action |
|---|---|
| Slash, shockwave, shield, light pillar, dome (mesh-first, low overdraw) | `mesh`, then renderer `{"renderMode":"Mesh","mesh":"<path>"}` |
| Fire/electric colour by gradient, dissolve with edge, noise distortion, mesh rim light | `uber`, then `"material":"<path>"` |
| Dissolve or U scroll over each particle's lifetime | `uber` with `custom:true`, then run `streams` after `vfx-apply` |
| 2D pixel game: turn a VFX texture into pixel art | `pixel`, then `uber` with `pixel:true` |
| 2D pixel game: ready-made effects (fire, explosion, magic...) | `list` with a keyword, then `pixelfx` |

## uber

`recipe` only needs the keys being changed. Outputs `Assets/VFX/_Materials/Uber/<name>.mat`; recreating with the same name keeps the GUID.

| Key | Value |
|---|---|
| `texture` | name in `Assets/VFX/_Textures` or an `Assets/...` path (default `vfx_glow`) |
| `blend` | `add` (glowing) `alpha` (smoke, dust) `premul` `mul` |
| `color`, `intensity` | `"#ff8020*3"` (HDR), multiplier |
| `tiling`, `scroll` | `[u,v]`; `scroll` errors if the texture wraps Clamp |
| `polar` | `true`: polar uv, for shockwaves/swirls |
| `ramp` | `"#200,#c20,#f80,#ffd"` dark to light: texture brightness looks up colour in the ramp |
| `mask`, `maskTiling` | texture multiplied into alpha |
| `noise`, `noiseTiling`, `noiseScroll` | noise for distort and dissolve (default `vfx_noise`, auto-generated) |
| `distort` | 0..1 uv distortion by noise, no screen refraction |
| `dissolve` | number 0..1 or `{amount, soft, edge, edgeColor}` |
| `fresnel` | exponent; only works on meshes |
| `soft` | soft range where it meets the ground; needs Depth Texture, not available in 2D/ortho |
| `pixel` | `true` or `{grid, steps}`: snaps to the texel grid, quantizes alpha |
| `custom` | `true`: reads the particle's Custom1.xy (x added to dissolve, y offsets U) |
| `cull`, `ztest`, `zwrite` | `off|back|front`, ... |

The shader is unlit and does not receive Light2D.

## streams

`path` = a prefab already through `vfx-apply`. Assigns vertex streams `Position, Normal, Color, UV, Custom1.xy` to every emitter using
uber and turns on `custom` on the material. Optional `recipe` `{"dissolve":"0:0,0.6:0.1,1:1","offset":0}`: curves over lifetime, same
syntax as `vfx-apply` (`vfx-apply` cannot set the `customData` module's curves itself yet). A non-zero `offset` on a Clamp texture pushes
the image out of view.

## mesh

Outputs `Assets/VFX/_Meshes/<name>.asset`. `uv.x` runs along the arc/ring, `uv.y` from inside to outside or bottom to top.

| Shape | Main keys (default) |
|---|---|
| `arc` | `angle` 160, `radius` 1, `inner` 0.6, `taper` 0.7, `fade` 0.15, `plane` xy\|xz |
| `ring` / `disc` | `inner` 0.8 / 0, `segments` 48 |
| `cone` / `cylinder` | `height`, `top` (top radius relative to `radius`: cylinder 1, cone 0), `axis` x\|y\|z, `twist` (degrees) |
| `dome` / `sphere` | `rings` 8 / 12 |

Mesh particles also need `"alignment":"Local"`. Preview frames by particle size, not by mesh: if the image is cut off or empty, pass
`frame` (`"1.6@0,0,0.9"`).

## pixel

`path` = source texture; `recipe {name, pixels (per frame, 32), steps (4), dither, palette, cutoff}`.
Outputs a Point-filter PNG next to the source texture and keeps the flipbook info.

## pixelfx

`name` = id (`fire/torch`), `palette` dark to light, `blend` add\|alpha, `path` = output folder (default `Assets/VFX/PixelFX`). Outputs a
ParticleSystem prefab (texture sheet in Sprites mode) with a pixel uber material. The sprite pivot is off-centre, so the preview may be
empty: pass `frame` (`"3@0,1.5,0"`).
