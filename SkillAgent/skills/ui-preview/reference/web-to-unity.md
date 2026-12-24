# Web to Unity

Time: CSS ms divided by 1000 = DOTween seconds. Keep them identical so the preview is the spec.

| Preview | Unity |
|---|---|
| `transform: scale()` | `rect.DOScale(v, d)`, or Scale in the In/Out animation of `UIElement` |
| `translate()` (px) | `rect.DOAnchorPos(v, d)` / Move of `UIElement`. px match 1:1 at the `CanvasScaler` reference resolution |
| `rotate()` | `rect.DOLocalRotate(new Vector3(0,0,z), d)` / Rotate of `UIElement` |
| `opacity` | `canvasGroup.DOFade(v, d)` / Fade of `UIElement`: one CanvasGroup, do not fade each Image |
| looping button/icon effect | `UIAnim` (Pulse, Breathing, Heartbeat, Float, Shake, Wobble, Tada...) |
| buttons/icons sliding off to the edge when the panel hides | `EdgeSlide` |
| `delay:` chain | `DOTween.Sequence()` + `Insert/Append/AppendInterval` |
| particle burst | ⚠ needs UIParticle if not installed; replace with sprites flown by DOTween (from `VtcFastPool`) |
| `filter: brightness()` | `image.DOColor()` or a white Image flashing on top |
| `filter: blur()` | ⚠ no cheap way, avoid |

Easing (`H.EASE` already has these):

| DOTween | cubic-bezier |
|---|---|
| `OutQuad` | `0.5, 1, 0.89, 1` |
| `OutCubic` | `0.33, 1, 0.68, 1` |
| `OutQuart` | `0.25, 1, 0.5, 1` |
| `OutExpo` | `0.16, 1, 0.3, 1` |
| `InOutCubic` | `0.65, 0, 0.35, 1` |
| `OutBack` (overshoot 1.7) | `0.34, 1.56, 0.64, 1` |
| `InBack` | `0.36, 0, 0.66, -0.56` |
| `OutElastic` / `OutBounce` | cannot be written as a bezier: use the keyframes `H.EASE.elasticOut` / `bounceOut` |
