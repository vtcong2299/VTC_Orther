# UI VFX

For particles and shaders inside a Canvas: rewards, flying coins, rarity glow, shine sweeps, unlocks. If the style is not decided, do
`ui-preview` first.

## Choose how it renders

Check `Packages/manifest.json` and the Canvas Render Mode before promising particles:

| Way | When | Do |
|---|---|---|
| UIParticle (`com.coffee.ui-particle`) | installed, or the user agrees to install it | ParticleSystem is a child of `UIParticle`; `UIParticleAttractor` pulls particles to the target |
| Between Canvases | Canvas is Screen Space - Camera | split off a Canvas with `overrideSorting`, put the particle sorting in between |
| Tween only | Overlay Canvas, simple effect | pooled Images driven by DOTween; enough for flying coins, sparkles, rays |

Do not change the Canvas Render Mode just to fit an effect without asking the user.

## Material and mask

- Inside a Canvas use a UI shader with stencil and clip rect. `VTC/VFX/Uber` is a world shader; do not use it on a Graphic.
- Shine sweep, dissolve, outline on an Image: use `com.coffee.ui-effect` if installed; ask before adding a package.
- Scroll views use `RectMask2D`; `Mask` only for non-rectangular shapes.
- One shared material per style; do not call `.material` from code.

## Time and size

- Must run at `Time.timeScale = 0`: `main.useUnscaledTime`, `.SetUpdate(true)`, Animator `Unscaled Time`.
- Size in canvas units at the reference resolution. The effect root is a child of the element it decorates, not anchored to a screen
  corner.

## Numbers

| Moment | Build | Duration |
|---|---|---|
| Button press | shrink to 0.92-0.95 then spring back, plus 4-6 rays if needed | under 0.2s, never blocks input |
| Flying coins | 8-15 pooled icons, offset 0.02-0.05s, curve to the currency box, box bounces 1.15 on each arrival | 0.6-1.2s |
| Reward open | flash, flip or zoom, rays in the rarity colour, icon holds still | 0.6-1.2s, skippable |
| Unlock | lock shakes, breaks, grey to colour | 0.5-0.8s |
| Level up | whole-panel flash alpha at most 0.5, rays, bouncing number, confetti | skippable |

Idle rarity: common has nothing; rare a shine sweep every 3s; epic adds a gentle swell; legendary adds particles and rotating rays.
Offset the cards so the whole grid does not flash at once.

## Performance

- Continuously running effects sit in their own child Canvas so the static panel does not rebuild.
- Glow is sized to the element; do not add another large layer over a full-screen dim background.
- Cards outside the scroll view's visible area turn their effects off.

Self-check: run at `timeScale = 0`, at the narrowest and widest screen ratios, and in a scroll view scrolled halfway.
