---
name: pixel-art
description: Draw pixel art for Unity (animated characters, paper-doll equipment by slot, icons, props, tiles, backgrounds) from a reference image or description, then import it with VTC_Orther's VTC > Pixel Art tool (Sprite Library + SpriteResolver + AnimationClip). Use when the user says "vẽ pixel", "pixel art", "vẽ nhân vật/trang bị/icon/background pixel", "sprite pixel từ ảnh này", "thêm vũ khí cho nhân vật pixel", "đổi đồ pixel".
---

# Pixel art (VTC > Pixel Art)

**Language: write code comments and replies to the user in Vietnamese.**

The tool is in `VTC_Orther/Editor/PixelArt` and only compiles when the project has Odin Inspector, `com.unity.2d.sprite` and
`com.unity.2d.animation`.

## Read the settings before drawing

Size, palette, style, slots and animations come from `ProjectSettings/VtcPixelArt.asset` (VTC > Pixel Art > Settings); do not invent
other numbers.

```csharp
var s = Vtcong.Orther.Editor.PixelArtSettings.instance;
// s.kinds: name, width, height, scale, pivot, animated, notes. Grid to type = kind.Lw x kind.Lh (= frame size / scale)
// s.slots: slot[0] is the base body. s.animations: name, frames, fps, holds, loop, notes
// s.palette, s.lockPalette, s.style, s.outputFolder
var ctx = Vtcong.Orther.Editor.PixelArtImporter.Context(kind, asset, slot, variant);
var prompt = Vtcong.Orther.Editor.PixelArtSheet.BuildPrompt(kind, subject, slot, variant, refPath, null, null, true, ctx);
```

`prompt` holds every standard requirement (grid, ground line, duration of each frame, pose script, motion rules, palette): when drawing
in this session, follow that string exactly. The base frame is frame 0 of `s.animations[0]`.

## JSON grid format

```json
{"scale":4,"anims":[{"name":"Idle","frames":[
 {"rows":["<Lw characters>","...exactly Lh strings..."]},
 {"from":"Idle:0","move":[{"x":0,"y":0,"w":32,"h":23,"dx":0,"dy":1}],"put":[{"x":12,"y":10,"rows":["1ff1","...."]}]}
]}]}
```

Coordinates are in cells: `x` is the column from the left, `y` is the row from the top. Within a frame: `rows` or `from`, then all
`move`, then all `put`.

- `scale`: real pixels per grid cell, exactly `kind.Scale`.
- `rows`: exactly `Lh` strings of exactly `Lw` characters. `.` is transparent; `0`-`9`, `a`-`z`, `A`-`Z` (case-sensitive) are palette
  indexes. Omit `palette` to use `s.palette`; with `lockPalette` on, every pixel is forced to that palette.
- `from`: copies a frame before editing: `"Idle:0"`, or `"1"` for frame 1 of the same animation. Looks in the file first, then in frames
  already imported into the project.
- `move`: cuts the block with top-left corner (`x`, `y`), width `w`, height `h`, and pastes it shifted by `dx` columns (positive = right)
  and `dy` rows (positive = down). Omitting `w`/`h` means up to the edge. Transparent cells of the block do not overwrite the destination.
- `put`: replaces the area at (`x`, `y`) with small `rows`; `.` erases the old cell; omitted `x` is 0.
- Static kinds: one anim named `Default` with 1 `rows` frame.

## How to draw

1. **Base frame first.** The first file has only `s.animations[0]` with 1 `rows` frame. Import, open the PNG, fix until it looks good.
2. **One file per animation, every frame is `from` + `move` + `put`.** Do not retype the head, face or body, so lines stay consistent
   between frames. `ImportGridFile` only replaces animations present in the file (matched by name); others are kept.
   `BuildPrompt` only describes animations with `Vẽ` turned on; for the others read `frames`, `fps`, `holds`, `notes` in
   `s.animations`. Do not change the user's `generate` setting.
3. **Head and body blocks move together.** The base frame is the tallest standing pose: blocks only move down or sideways; if moved up,
   `put` patches the gap row. The supporting foot always touches the last row; in the first animation the two foot rows stay identical
   cell by cell.
4. **Duration lives in the `Giữ` column** (`holds`, number of 1/fps beats per frame); do not draw 2 identical frames to hold longer.
   Looping animation: the last frame is the one just before the first frame.
5. **The tool measures the pivot** when `pivot.y = 0`: the lowest row with pixels and the horizontal centre of the feet. The centre of
   both feet is at the middle of the frame, the ground contact width is an even number, no drop shadow.
6. **Equipment** (slot other than `s.slots[0]`): only the base frame of the layer is needed, usually one small `put` on an empty grid,
   aligned to the body (`PixelArtSheet.ToRows(ctx.Body["Idle:0"], kind)`). The tool moves the layer with the body; add frames only where
   the equipment changes shape or moves relative to the body (a weapon while attacking). Weapons, shields and hats are not drawn into
   the body.

Few colours, clear silhouette, dark outline, light from the top-left, 3 adjacent shades per material. No anti-aliasing, no smooth
gradients. Do not redraw characters, logos or sprites from real games.

## Import into the project

Write the JSON to `Temp/PixelArt/<name>.json`, then call through Unity MCP `script-execute`:

```csharp
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/hero_walk.json", "Character", "Hero");
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/sword.json", "Character", "Hero", "Weapon", "IronSword");
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/potion.json", "Icon", "Potion");
```

After each import read the Console: `[PixelArt] N cảnh báo` lists the problems it found (wrong row count, foot off the ground, head top
jumping, duplicate frames...). Fix and import again; the same name overwrites. Look at the PNG at high zoom and do at least 2 rounds
before reporting done.

Output for animated kinds, in `<outputFolder>/<Kind>/<Character>/`:

- `<Slot>/<Variant>.png` + `.spriteLib`: one row per animation, one column per frame. Category is the animation, Label is the frame
  number. All slots share the body's pivot.
- `<Character>.prefab`: each slot is a child with `SpriteRenderer` + `SpriteLibrary` + `SpriteResolver`, `sortingOrder` by slot order;
  the root has `SortingGroup` and an `Animator` using `<Character>.controller` (states named after animations: `animator.Play("Walk")`).
- `<Character>_<Anim>.anim`: keys the `SpriteResolver` of every slot on the `Giữ` beats, so changing equipment never needs new clips.

At runtime keep a reference to the slot's `SpriteLibrary`: change equipment with `slotLibrary.spriteLibraryAsset = otherVariant;`, remove
it with `slotLibrary.gameObject.SetActive(false);`.
