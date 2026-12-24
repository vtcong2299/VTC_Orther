# Environment VFX

For effects that loop forever and are placed many times in a level: dust, falling leaves, fireflies, rain, snow, waterfalls, torches, fog,
god rays. Cost is counted for the whole level, not per effect.

## Loop without a visible seam

- `loop`, emit with `rateOverTime` (no bursts), lifetime no longer than duration, `prewarm` on.
- Copies standing next to each other are out of phase: random seed or start delay.
- When turned on late, `Simulate(t, true, true)` then `Play()` so it appears mid-cycle.

## Off-screen and far away

- Unity skips off-screen systems by itself when `ps.proceduralSimulationSupported`. World space, noise, collision, trails and sub-emitters
  disable that: then set `main.cullingMode = Pause`.
- Many copies in a level: one `CullingGroup` with distance bands (full, light version, off); do not let each effect compute it in its own
  update.

## How to build

| Element | Build |
|---|---|
| Grass, flags, butterflies, petals near the path | mesh with vertex animation, not particles |
| Water | UV-scrolling mesh, two textures at different speeds; foam only where it collides |
| Waterfall | curved strip mesh, mist at the base, few but large splash particles |
| Torch fire | 6-12 flames, 1 glow, 10-30 embers, 2-4 smoke; no `lights` module |
| Rain, snow | emitter follows the camera but simulates in World space; rain Stretch, snow slower with noise |
| Lightning | 2-3 light beats within 0.2-0.4s, bolt 0.05-0.1s, at most 3 per second |
| Fog, god rays | few quads, fading near the camera and at grazing angles; avoid soft particles on mobile |

Wind, time of day and weather intensity come from one shared source (`Shader.SetGlobal*` or one manager), not set separately in each
effect.

Self-check: no jump between `t` and `t + duration`; turn the camera away and back without seeing it restart; measure at the view with the
most effects.
