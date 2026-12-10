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
// s.kinds: name, width, height, scale, pivot, animated, notes. Lưới phải gõ = kind.Lw x kind.Lh (= khung / scale)
// s.slots: slot[0] là thân gốc. s.animations: name, frames, fps, holds, loop, notes
// s.palette, s.lockPalette, s.style, s.outputFolder
```

Frame gốc là frame 0 của `s.animations[0]`. Prompt chuẩn mà tool gửi cho backend (lưới, mặt đất, thời lượng từng frame,
kịch bản dáng, quy tắc chuyển động, bảng palette) lấy bằng:

```csharp
var ctx = Vtcong.Orther.Editor.PixelArtImporter.Context(kind, asset, slot, variant);
var prompt = Vtcong.Orther.Editor.PixelArtSheet.BuildPrompt(kind, subject, slot, variant, refPath, null, null, true, ctx);
```

Tự vẽ trong session thì theo đúng các yêu cầu trong chuỗi đó.

## Định dạng lưới JSON

```json
{"scale":4,"anims":[{"name":"Idle","frames":[
 {"rows":["<Lw ký tự>","...đủ Lh chuỗi..."]},
 {"from":"Idle:0","move":[{"x":0,"y":0,"w":32,"h":23,"dx":0,"dy":1}],"put":[{"x":12,"y":10,"rows":["1ff1","...."]}]}
]}]}
```

- `scale`: số pixel thật cho một ô lưới, lấy đúng `kind.Scale`. Toạ độ tính theo ô: `x` là cột từ trái, `y` là hàng từ trên.
- `rows`: frame gõ đủ, đúng `Lh` chuỗi từ trên xuống, mỗi chuỗi đúng `Lw` ký tự. `.` là trong suốt; `0`-`9`, `a`-`z`, `A`-`Z`
  (phân biệt hoa thường) là chỉ số trong palette. Bỏ `palette` thì dùng `s.palette`; `lockPalette` bật thì mọi pixel bị ép
  về palette đó.
- `from`: chép một frame trước khi sửa: `"Idle:0"`, hoặc `"1"` cho frame 1 của chính animation đó. Tìm trong file trước, rồi
  tới frame đã nhập vào project.
- `move`: cắt khối chữ nhật góc trên-trái (`x`, `y`), rộng `w`, cao `h`, dán lệch `dx` cột (dương là sang phải) và `dy` hàng
  (dương là xuống). Bỏ `w` hoặc `h` là lấy tới mép. Ô trong suốt của khối không đè lên chỗ mới.
- `put`: thay vùng bắt đầu tại (`x`, `y`) bằng `rows` nhỏ; `.` xoá ô cũ; bỏ `x` là 0.
- Thứ tự trong một frame: `rows` hoặc `from`, rồi mọi `move`, rồi mọi `put`.
- Loại tĩnh: một anim tên `Default` có 1 frame `rows`.

## Cách vẽ nhanh, chuẩn pivot, animation mượt

1. **Frame gốc trước.** File đầu chỉ có `s.animations[0]` với 1 frame `rows`. Nhập, mở PNG xem, sửa tới khi đẹp.
2. **Mỗi animation một file, mọi frame là `from` + `move` + `put`.** Không gõ lại đầu, mặt, thân: ô không dời thì tool giữ
   nguyên nên không bị lệch nét giữa các frame. `ImportGridFile` chỉ thay animation có trong file (khớp theo tên, không
   phụ thuộc cột `Vẽ`), animation khác đã nhập được giữ. `BuildPrompt` thì chỉ mô tả animation đang bật `Vẽ` (không bật cái
   nào thì chỉ có `s.animations[0]`): animation chưa bật thì đọc `frames`, `fps`, `holds`, `notes` của nó trong
   `s.animations`. Không tự đổi `generate` của người dùng.
3. **Khối đầu và thân dời cùng nhau.** Frame gốc là dáng đứng cao nhất: khối chỉ dời xuống hoặc ngang; dời lên thì `put`
   vá hàng hở. Bàn chân trụ luôn chạm hàng cuối; trong animation đầu tiên hai hàng bàn chân giữ nguyên từng ô.
4. **Thời lượng nằm ở cài đặt**, cột `Giữ` (`holds`, số nhịp 1/fps cho từng frame). Không vẽ 2 frame giống nhau để giữ lâu.
   Animation lặp: frame cuối là frame đứng ngay trước frame đầu.
5. **Pivot do tool đo** trên frame gốc khi `pivot.y = 0`: hàng có hình thấp nhất và tâm bề ngang bàn chân. Vẽ bàn chân
   chạm hàng cuối, tâm hai bàn chân ở giữa khung, bề ngang chạm đất là số chẵn, không vẽ bóng đổ.
6. **Trang bị** (slot khác `s.slots[0]`): file chỉ cần frame gốc của lớp, thường là một `put` nhỏ trên ô trống, canh theo
   thân (`PixelArtSheet.ToRows(ctx.Body["Idle:0"], kind)` cho thân dạng chữ). Frame không viết thì tool tự dời lớp theo
   chuyển động của thân, và tự dời lại mỗi khi thân được nhập lại. Chỉ viết thêm frame mà trang bị đổi hình hoặc đổi chỗ
   so với thân (vũ khí lúc tấn công). Vũ khí, khiên, mũ không vẽ vào thân.

Ít màu, silhouette rõ, viền tối, sáng từ trên-trái, mỗi vật liệu 3 sắc độ liền nhau. Không khử răng cưa, không gradient
mượt. Không vẽ lại nhân vật, logo hay sprite của game có thật.

## Đưa vào project

Ghi JSON vào `Temp/PixelArt/<tên>.json`, rồi gọi qua `script-execute`:

```csharp
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/hero_idle.json", "Character", "Hero");
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/hero_walk.json", "Character", "Hero");
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/sword.json", "Character", "Hero", "Weapon", "IronSword");
Vtcong.Orther.Editor.PixelArtImporter.ImportGridFile("Temp/PixelArt/potion.json", "Icon", "Potion");
```

Sau mỗi lần nhập đọc Console: dòng `[PixelArt] N cảnh báo` liệt kê lỗi soát được (sai số hàng, chân hở đất, bàn chân trụ
đổi pixel, đỉnh đầu nhảy, frame trùng, hình chạm mép khung, hàng trống giữa hình, trang bị không khớp thân). Sửa rồi nhập
lại (cùng tên thì ghi đè). Mở PNG ra xem ở zoom lớn, làm ít nhất 2 vòng trước khi báo xong.

Kết quả với loại có animation, nằm trong `<outputFolder>/<Kind>/<Nhân vật>/`:

- `<Slot>/<Biến thể>.png` + `.spriteLib`: sheet luôn đủ mọi animation trong cài đặt (mỗi hàng một animation, mỗi cột một
  frame). Category là animation, Label là số frame. Mọi sprite của mọi slot dùng chung pivot của thân.
- `<Nhân vật>.prefab`: mỗi slot là một con có `SpriteRenderer` + `SpriteLibrary` + `SpriteResolver`, `sortingOrder` theo thứ
  tự slot, gốc có `SortingGroup` và `Animator` dùng `<Nhân vật>.controller` (state đặt theo tên animation, mặc định là
  animation đầu tiên: `animator.Play("Walk")`).
- `<Nhân vật>_<Anim>.anim`: key `SpriteResolver` của mọi slot cùng lúc theo nhịp `Giữ`, nên đổi đồ không phải làm lại clip.

Đổi trang bị lúc chạy: `slotTransform.GetComponent<SpriteLibrary>().spriteLibraryAsset = otherVariant;`.
Tháo trang bị: `slotTransform.gameObject.SetActive(false);`.
