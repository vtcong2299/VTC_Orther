---
name: pixel-art
description: Vẽ pixel art cho Unity (nhân vật có animation, trang bị theo slot paper doll, icon, prop, tile, background) từ ảnh tham khảo hoặc mô tả, rồi đưa vào project bằng tool VTC > Pixel Art của VTC_Orther (Sprite Library + SpriteResolver + AnimationClip). Dùng khi user nói "vẽ pixel", "pixel art", "vẽ nhân vật/trang bị/icon/background pixel", "sprite pixel từ ảnh này", "thêm vũ khí cho nhân vật pixel", "đổi đồ pixel".
---

# Pixel art (VTC > Pixel Art)

Tool nằm trong `VTC_Orther/Editor/PixelArt`, chỉ biên dịch khi project có Odin Inspector, `com.unity.2d.sprite` và
`com.unity.2d.animation`. Mọi kích thước, palette, phong cách, slot, animation đọc từ cài đặt của project:
`ProjectSettings/VtcPixelArt.asset` (VTC > Pixel Art > Settings). Không tự đặt số khác với cài đặt.

## Đọc cài đặt trước khi vẽ

```csharp
var s = Vtcong.Orther.Editor.PixelArtSettings.instance;
// s.kinds (name, width, height, pivot, animated, notes), s.slots (slot[0] = thân gốc), s.animations (name, frames, fps, loop),
// s.palette, s.lockPalette, s.style, s.outputFolder
```

Prompt chuẩn mà tool gửi cho backend lấy bằng
`PixelArtSheet.BuildPrompt(kind, subject, slot, variant, refPath, baseSheetPath, PixelArtImporter.BaseRows(baseSheetPath), true)`. Tự vẽ trong session thì theo
đúng các yêu cầu trong chuỗi đó.

## Định dạng lưới JSON

```json
{"palette":["#1a1c2c","#b13e53"],"anims":[{"name":"Idle","frames":[{"rows":["....","...."]}]}]}
```

- Mỗi frame có đúng `height` chuỗi trong `rows`, từ trên xuống. Mỗi chuỗi dài đúng `width` ký tự.
- `.` là trong suốt. `0`-`9`, rồi `a`-`z`, rồi `A`-`Z` (phân biệt hoa thường) là chỉ số trong `palette` (tối đa 62 màu).
  Bỏ trống `palette` thì tool dùng `s.palette`. Khi `lockPalette` bật thì dùng
  nguyên `s.palette`; tool cũng ép mọi pixel về palette đó.
- Loại tĩnh: một anim tên `Default` có 1 frame. Loại có animation: mỗi anim trong `s.animations` có `generate = true`, theo
  đúng tên và số frame (`PixelArtSheet.Layout(kind)`). Con nào không cần một animation thì tắt `generate` trước khi vẽ và nhập.
  Thiếu frame thì tool lặp frame cuối; thiếu anim thì hàng đó trống.

## Quy tắc vẽ

- Thân gốc (`s.slots[0]`) vẽ trước. Trang bị (slot khác) chỉ vẽ phần trang bị, còn lại trong suốt, và phải khớp dáng
  thân trong từng frame: mở sheet thân (`PixelArtImporter.BaseSheetPath(kind, asset)`) ra xem rồi canh theo.
- Mọi frame giữ cùng vị trí, tỉ lệ; chân nằm đúng pivot. Animation lặp thì frame cuối nối liền frame đầu.
- Ít màu, silhouette rõ, viền tối, sáng từ trên-trái. Không khử răng cưa, không gradient mượt.
- Không vẽ lại nhân vật, logo hay sprite của game có thật.

## Đưa vào project

Ghi JSON vào `Temp/PixelArt/<tên>.json`, rồi gọi qua `script-execute`:

```csharp
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/sword.json", "Character", "Hero", "Weapon", "IronSword");
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/potion.json", "Icon", "Potion");
```

Kết quả với loại có animation, nằm trong `<outputFolder>/<Kind>/<Nhân vật>/`:

- `<Slot>/<Biến thể>.png` + `.spriteLib`: Category là animation, Label là số frame.
- `<Nhân vật>.prefab`: mỗi slot là một con có `SpriteRenderer` + `SpriteLibrary` + `SpriteResolver`, `sortingOrder` theo thứ
  tự slot. Có `Animator` dùng `<Nhân vật>.controller`.
- `<Nhân vật>_<Anim>.anim`: key `SpriteResolver` của mọi slot cùng lúc, nên đổi đồ không phải làm lại clip.

Đổi trang bị lúc chạy: `slotTransform.GetComponent<SpriteLibrary>().spriteLibraryAsset = otherVariant;`.

Sau khi nhập, mở PNG ra xem ở zoom lớn. Sửa chỗ xấu nhất rồi nhập lại (cùng tên thì ghi đè). Làm ít nhất 2 vòng
trước khi báo xong.
