---
name: 3d-preview
description: Preview 3D work in a browser before building it in Unity - one offline HTML with 4 options (A/B/C/D) on the game's real model and camera. Use for "/3d-preview", "preview 3D", "html 3D", "cho xem mẫu 3D trước", or any request for a new 3D model, material, VFX, skill effect or motion whose style is not decided. Not for 2D UI (use ui-preview) or small edits such as changing a color or a number.
---

# 3D Preview

**Language: replies, text on the page, README and code comments are in Vietnamese.**

## Rules

1. **Create or edit nothing in `Assets/` until the user has chosen.**
2. **Use the game's real model, camera angle and scale.** Missing model: export it from Unity ([reference/unity.md](reference/unity.md)),
   never draw a stand-in. Export impossible: stop and tell the user. If the model itself is what is being designed, draw only the new
   part and put real game models beside it for scale.
3. **4 options by default, truly different** in shape or main motion, not the same idea in 4 colours. A number from the user wins.
4. **Only effects that URP mobile can do.** Anything needing a custom shader or heavy goes in `warn` on that option.
5. **Look before showing**: run `shots.mjs`, open its images with Read, fix, repeat until it exits 0 and looks right. Then `Invoke-Item`.
6. **One preview = `UIPreview/<name>.html` + `UIPreview/<name>-src/`** with a short README. Changes go into those same files, no `-v2`.
7. **After the choice**: build in Unity with the exact numbers, compare side by side, fix differences, only then report done.
8. **VFX**: choose the style here first, then draft with `matrix-vfx` + `vtc-vfx`.

## Steps

Run from the project root. Needs only Node 22+ and Chrome or Edge; `A=.claude/skills/3d-preview/assets`.

1. **Pin down** the object, the moment and the game scene. Ask one question only if truly ambiguous; do not ask which style.
   If `UIPreview/` already has this subject, read its README and continue there.
2. **Create**: `node $A/build.mjs new UIPreview/<name>-src` (kebab-case English name).
3. **Export** the model, camera and light: [reference/unity.md](reference/unity.md).
4. **Write only `options.js`**, starting from the template. Never edit `assets/frame/` for one preview; if the frame lacks something, tell the user.
5. **Build**: `node $A/build.mjs UIPreview/<name>-src`.
6. **Check**: `node $A/shots.mjs UIPreview/<name>.html <temp dir> 0.1,0.4,0.8 [dark]`. It catches console errors, clicks every control and
   writes `sheet.jpg` (options x times) and `page.jpg`. Pick times at the key moments. Check light and dark if anything glows.
7. **Show**: `Invoke-Item`, then one Vietnamese line per option, and ask for A / B / C / D (mixing is fine: "A nhưng chậm hơn").

## Writing options.js

```js
{
  name: 'Dậm đất', desc: 'Nhảy lên, đáp xuống, sóng loang.', unity: 'DOLocalMoveY 0.35s OutQuad, mesh ring + uber add',
  build(E) {                        // chạy 1 lần: dựng vật thể vào E.scene
    const m = uber({ pattern: 'ring', color: '#ffb347' }), ring = decal(E.scene, m);
    return t => {                   // chạy mỗi khung: đặt mọi thứ theo t
      const k = seg(t, .8, .6), s = lerp(.4, 2.6, ease.OutCubic(k));
      E.hero.position.y = ease.OutQuad(seg(t, .15, .35)) - ease.InQuad(seg(t, .5, .3));
      ring.scale.set(s, 1, s); m.set({ alpha: k > 0 ? 1 - k : 0 });
    };
  },
}
```

- The update function depends on `t` only: no `Math.random`, `setTimeout`, clocks or accumulated values, or seeking breaks. Use `rnd(i, k)`.
- `E.add(MODEL, x, y, z)` returns the model: `.part('Head')` rotates around its real pivot, `.mat('Body')` is this option's own material.
- The rest (`uber`, `overlay`, `particles`, `shards`, `decal`, `ease`) is in `assets/frame/kit.js`; read it once before writing.
- `duration: 0` for still subjects (model, material): the time controls hide.
- `unity` states how it will be built, with the numbers. If you cannot write that line, drop the option.

## After the choice

1. README: status, chosen option, the user's note, every number (time, easing, colour, size, count).
2. Build in Unity with those numbers, converted by [reference/unity.md](reference/unity.md); follow `game-coding`, `prefab-naming`, and for VFX
   `matrix-vfx` + `vtc-vfx` (its draft still needs approval).
3. Capture Unity at the same moment, run `shots.mjs ... --vs <unity.png> <letter> <seconds>`, open `vs.jpg`, fix, repeat. Send `vs.jpg` with the report.
4. README status becomes `đã dựng`, with the prefab path.
