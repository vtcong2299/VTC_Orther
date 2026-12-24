# Combat VFX

For skills, attacks, projectiles, damage areas, buffs. Priority order: matches the damage area, then readable, and only then pretty.

## Read the code before building

In the skill's code find: shape and size of the damage area (`OverlapSphere`, `OverlapBox`, collider, `radius`, `range`, `angle`), the
damage frame (AnimationEvent), cast time and active time, how many copies are on screen at once.

## Drawn shape = damage area

- The effect's main edge is 0.95 to 1.1 of the damage area size. Glow, sparks and smoke may go beyond.
- Build at unit size (radius 1), every system `scalingMode = Hierarchy`; at spawn scale the root by the same config value the damage code
  reads. Do not hand-scale the prefab until it looks right.
- A cone's angle cannot be scaled: create an `arc` mesh with the exact angle, `inner` 0.
- Verify: draw a gizmo from the same config and capture top-down at the smallest and largest radius.

## Timing

- One event drives one moment: the AnimationEvent on the hit frame deals damage, spawns the hit effect and shakes. Do not time it with
  `Invoke` or a separate delay.
- The hit effect peaks within 0.05 to 0.1s after the hit frame.
- Effects end with gameplay: a buff loops and stops when the buff ends, a telegraph lasts exactly the cast time, projectile visuals are
  children of the projectile. The tail after that is under 0.5s.
- Hitstop: stop the Animator for 2-3 frames (light), 4-6 (medium), 8-10 (heavy); do not change `Time.timeScale`.
- If a gameplay effect must stop on pause, see the Pause section of `game-coding`.

## Readability

- Brightness follows importance: normal attacks are dim and small, only the ultimate is bright.
- Tell enemy from ally by both colour and shape (enemy has sharp edges, ally soft); colours come from one shared place.
- Decorative effects never cover an enemy danger telegraph.
- Projectile: bright head, fading tail; the direction is readable even in a still image.
- Test with the maximum number of simultaneous copies. If it becomes a white blob, reduce the additive core and add a darker body layer.
- At most 3 flashes per second. A full-screen flash lasts only 1-2 frames, alpha at most 0.5.

## How to build

| Element | Build |
|---|---|
| Slash | `arc` mesh spawned on the swing frame, angle = swing angle, radius = weapon reach, U scroll + dissolve 0.15-0.3s; no TrailRenderer |
| Ground telegraph | flat mesh 2-5cm above ground, **soft particles off**; an edge layer at full size from the start + a fill layer that is full exactly when damage lands |
| Projectile | Local glow core + trail + World `rateOverDistance` dust; muzzle flash 0.1-0.2s; hit effect rotated to the surface normal |
| Shockwave | `ring` mesh expanding ease-out, not a smoke ring |
| Beam | cylinder or quad stretched from muzzle to hit point, length updated every frame |
| Explosion | flash, fireball, shockwave, smoke, debris, scorch mark; body = damage radius at its peak |

Performance: pooled and prewarmed at load; cap copies per type (e.g. 8), and beyond that recycle the oldest.
