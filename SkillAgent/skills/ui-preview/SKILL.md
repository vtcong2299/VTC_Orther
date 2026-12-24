---
name: ui-preview
description: Preview UI animation in a browser before coding Unity - captures the real UI, builds one offline HTML with 4 options (A/B/C/D), each with a DOTween / VTC UI recipe. MANDATORY when the prompt has "ui-preview", "ui_preview", "dùng preview", "preview trước", "cho xem trước rồi làm". Also before any UI animation whose style is undecided (panel, popup, button, reward, unlock) - "làm hiệu ứng cho X", "gợi ý animation", "cho vài option hiệu ứng", "panel này mở kiểu gì cho đẹp", "brainstorm effect".
---

# UI Preview

**Language: replies to the user, `desc` text and notes on the option cards, and code comments are in Vietnamese.** Common effect names
(Slide Up, Pop...) may stay English.

The output of this skill is **one HTML file and the user's choice**. Write no Unity code before the user has chosen.

## Mandatory

1. **One file, works offline.** No CDN, `import`, external fonts or images.
2. **Animate only `transform` / `opacity` / `filter`.** Not `width`, `height`, `top`, `left`, `margin`,
   `background-position`.
3. **Every option must be doable in Unity** with DOTween, the In/Out animation of VTC UI (`UIElement`) or VTC_Orther's `UIAnim`. If it
   needs particles and the project has no `Coffee.UIExtensions.UIParticle`, write `⚠ cần UIParticle` on the card and ask. Real blur,
   per-pixel distortion, custom shaders: drop them, or write `⚠ cần shader`.
4. **4 truly different options**; no two share the same main motion. Four scales with different easing is a failure.
5. **Use a capture of the real UI** through `UiCapture`. Use the placeholder blocks `H.panel/H.button/...` only when the UI does not
   exist in Unity yet, or VTC_Orther / Unity MCP is missing, and tell the user so.
6. **Beats of 0.15s to 0.6s.** Press feedback at most 0.3s. A reward sequence at most about 1.2s and skippable. Write the seconds on the
   card.

## Steps

### 1. Pin down the moment

You need **which element** and **when** (open / close / press / receive / unlock / idle / screen transition). Infer them from the
request; only if truly ambiguous ask **one** question covering both. Do not ask which style the user likes.

### 2. Find the existing UI and animation (3 commands at most)

- Element: Unity MCP `rql-query`, e.g. `find("Canvas") | descendants | select $path, activeSelf` or
  `assets("t:Prefab ShopPanel") | select $path`. Do not grep YAML.
- Animation: `grep -n "DOScale\|DOFade\|DOAnchorPos\|Sequence\|SetEase\|UIAnim" <PanelScript>.cs`. If the panel uses VTC UI
  (`UIPanel`/`UIElement`), read the In/Out animation from the Inspector with `rql-query`.

The aim is to reuse existing animation and know which transforms are already driven.

### 3. Capture the real UI

1. Copy `assets/template.html` to the scratchpad (or a temp folder, never inside `Assets/`), named `fx-<subject>-<moment>.html`.
2. Call Unity MCP `script-execute` (body mode):

   ```csharp
   return Vtcong.UiPreview.UiCapture.Run("<target>", "<absolute path to the html file>", splitChildren: true);
   ```

   - `target`: Hierarchy path in the open scene (`Canvas/ShopPanel/Board`) or `Assets/.../ShopPanel.prefab::Board`. Pick exactly the
     element that will move, not the whole Canvas.
   - `splitChildren: true` when children should appear one by one. `imageScale` defaults to 0.5; use 1 for a sharper image.
3. **Open `<name>-full.png` with Read** to see the real UI before thinking of options.

`UiCapture` works on a copy and does not modify the scene or the original prefab; hidden panels can be captured too. Layers available
in `render`:

| Layer | Content |
|---|---|
| `bg` | Everything in the Canvas except the target, full screen |
| `target` | The target and its children, cropped tight |
| `self` | Only the target's own Graphic (with `splitChildren`) |
| `<ChildName>` | Each direct child (with `splitChildren`), unusual characters become `_` |

Capture notes:
- Other Canvases, world-space UI, particles and 3D models are not in the image: if an effect relies on them, note it on the card.
- Blank text means the project lacks TMP Essentials: tell the user, do not draw fake text.
- A captured file cannot be captured again: copy a fresh template, capture, then paste the old `EFFECTS` array back.

### 4. Choose 4 options

Read [reference/fx-vocabulary.md](reference/fx-vocabulary.md), pick one axis, put each option at one stop. First write the name, a
one-line description and the Unity recipe for each option (web to Unity conversion:
[reference/web-to-unity.md](reference/web-to-unity.md)).

### 5. Write the effects

Replace only `SUBJECT` and the `EFFECTS` array; keep the frame as is. The `const SHOT = {...}` line is very long: do not read the whole
file, edit by script or replace exactly the `const EFFECTS = [` ... `];` block.

```js
{
  key: 'A',
  name: 'Slide Up',
  desc: 'Bảng trượt từ dưới lên, nền mờ dần.',
  unity: 'board.DOAnchorPosY(0, .36f).From(-600).SetEase(Ease.OutCubic) + cg.DOFade(1, .15f)',
  cycle: 1800,   // ms giữa hai lần phát lại, >= tổng thời gian + 700
  render(stage,H){
    const bg=H.layer(stage,'bg'), board=H.layer(stage,'target');
    H.anim(bg,[{opacity:0},{opacity:1}],{duration:150});
    H.anim(board,[{transform:`translateY(${H.u(stage,600)}px)`,opacity:0},{transform:'translateY(0)',opacity:1}],
           {duration:360,easing:H.EASE.outCubic});
  }
}
```

- `H.layer(stage, name)` places a layer at its true position with its real pivot. A layer that is not called does not show, so call
  `bg` first. Image layers do not need `translate(-50%,-50%)` the way `.m` placeholder blocks do.
- Distances are in Unity units, converted with `H.u(stage, v)`.
- Always use `H.anim` and `H.EASE.*`. Chain with `delay`, **never `setTimeout`** (it ignores the speed slider).
- Priority for the `unity` field: In/Out of `UIElement`; `UIAnim` for looping button/icon effects; otherwise a DOTween `Sequence`.
- If an effect needs sound, write it on the card (`sfx: va khi chạm`).

### 6. Open it for the user

`Invoke-Item "<full path>"` (Windows) or `open "<path>"` (macOS). Do not publish an Artifact unless the user needs a link. In chat list
the 4 options, one Vietnamese line each, no code, ending with the question to choose A / B / C / D (mixing is allowed, e.g. "A nhưng
chậm hơn").

### 7. Iterate or build it for real

- **Wants changes**: edit that same file and reopen it; do not create a second file.
- **Chosen**: build it in Unity following `game-coding` (and `prefab-naming` when creating prefabs), keep the exact durations and easing
  in the `unity` field, and keep the HTML file as the spec.
  - If the `UIElement` already has In/Out animation on, replace that setup entirely or hook into `OnInAnimationsFinish`; do not stack
    another tween on the same RectTransform.
  - Looping tweens must be killed when the panel hides.
