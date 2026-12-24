# UI layout and building UI from an image

Contents: anchors, pivot, layer order, panel placement, building from a mockup image, self-check.

## Anchor: pin to where the element clings

The default centre anchor keeps the distance to the canvas centre, so elements near an edge drift when the screen ratio changes.

| Element sits at | Anchor |
|---|---|
| Top corner: close button, badge | top / right or top / left |
| Title group: icon + text | top / left, whole group with the same anchor |
| Top or bottom edge, centred | top / center, bottom / center |
| Button column on the side | middle / left or middle / right |
| Board, wheel, popup content | middle / center |
| Dim background, touch area, full-length bar | stretch along that direction |

- Only applies to children of a rect that stretches with the screen (panel root, stretch groups). Children of a fixed-size frame keep
  the centre anchor; leave them alone.
- An element that clings to a board is a child of the board and anchors to the board's corner; do not put it at the panel root and
  align by eye.
- Notched screens: use VTC_Orther's `SafeAreaFitter` if the project already has it.
- **Changing an anchor must not move the element.** In the Editor, pick the preset without holding Alt. By script:

```csharp
// đổi anchor, giữ nguyên vị trí và kích thước
static void SetAnchor(RectTransform rt, Vector2 newMin, Vector2 newMax)
{
    var size = ((RectTransform)rt.parent).rect.size;
    var min = rt.anchorMin * size + rt.offsetMin;
    var max = rt.anchorMax * size + rt.offsetMax;
    rt.anchorMin = newMin;
    rt.anchorMax = newMax;
    rt.offsetMin = min - newMin * size;
    rt.offsetMax = max - newMax * size;
}
```

- `PrefabUtility.LoadPrefabContents` has no Canvas, so the panel root's `rect.size` is 0: work in the prefab stage, or compute the size
  from the reference resolution.
- A panel may be a prefab nested in a UI prefab or scene: the instance can keep its own `anchoredPosition`. After fixing the anchor on
  the prefab, check the instance again in Play mode.

## Pivot

Fixed-size rects keep pivot `(0.5, 0.5)`. Move the pivot to an edge only when the element grows from that edge: auto-sizing text, fill
bars, scaling out from a corner.

## Layer order

- Each panel has its own `Canvas` with `overrideSorting` on and a `sortingOrder`; do not rely on sibling order in the Hierarchy.
- Keep the project's number bands. If there are none: HUD 50, popup 200, toast 210, reward effects 290, scene transition and lost
  connection 300, tutorial 500. A dim background is 1 below its panel.

## Panel placement in the Editor

- Panels do not overlap in the Editor: each has its own cell around the centre, with an even step larger than the canvas.
- The prefab must then return to the centre at runtime: turn on `useCustomStartAnchoredPosition` with
  `customStartAnchoredPosition = (0, 0, 0)` on `UIElement`.
- An always-visible HUD sits at `(0, 0)` and does not count as an open popup, so it does not block buttons waiting for popups to close.

## Building UI from a mockup image

1. **Turn the image into a list**: which regions, which parts repeat (one item prefab per kind), which parts to skip (phone frame,
   banner ad). Ask the user once, and only once, about anything the image does not make clear.
2. **Find the right sprite by width/height ratio**, not by colour: list `name, width x height, ratio, border` with one
   `script-execute`. Search that screen's folder first, then the shared folder. The right sprite fits as `Simple` at native size; if it
   only fits after being distorted or tinted, it is the wrong sprite.
3. **A mockup at the reference resolution means 1 pixel = 1 canvas unit.** Centre origin: `x = px - width/2`, `y = height/2 - py`.
4. Write the scripts, compile, build the prefab following "Agent builds the prefab" in the main skill.
5. **Align with an overlay**: Play mode, Game View at the exact reference ratio, mockup at alpha 0.5 on top (`RawImage`,
   `raycastTarget` off), take a screenshot. A double edge means wrong position; an edge thick on one side means wrong size. Fix until
   gone, then remove the overlay.

## Self-check

1. Elements near an edge are anchored to that edge; children of fixed frames were not changed.
2. Screenshots at the narrowest and widest ratios the game supports: nothing drifts or is cut off.
3. Repeated elements are instances of a separate prefab.
