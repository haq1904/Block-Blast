# Block Blast - Nguyên tắc Thiết kế & Triển khai UI Portrait Mobile

Quy chuẩn xây dựng và tối ưu UI màn hình dọc (`LobbyScene`, `IntroScene`, `LoadingScreen`, HUD, popups, modals, overlays).

## 1. CanvasScaler, SafeArea & Layout Responsive
* **Tỉ lệ hỗ trợ**: Baseline **`1080 × 1920` ($9:16$)**, smartphone dài ($19.5:9, 20:9$) và tablet ($3:4, 2:3$).
* **Chuẩn `CanvasScaler`**: `Scale With Screen Size` | `Reference Resolution = 1080 × 1920` | `Match Width Or Height` | `Match = 0` (mặc định smartphone; `0..0.5` hoặc stretch thích ứng cho tablet để không tràn dọc) | `Reference PPU = 100`.
* **Kiến trúc 2 lớp**:
  1. `Background Layer`: Full-bleed stretch `(0,0) → (1,1)` tràn ngoài SafeArea (không viền đen trên `20:9`).
  2. `SafeArea Container`: Map `Screen.safeArea` sang `anchorMin/anchorMax`; chứa toàn bộ thành phần tương tác (Buttons, Toggles, Sliders, CTAs, Header/Content/Bottom Nav).
* **Giới hạn LayoutGroup**: Tối đa **2 tầng** `LayoutGroup` + `ContentSizeFitter` lồng nhau (tránh rebuild $O(N^2)$). Khung cố định dùng `RectTransform` anchors/offsets tĩnh; **CẤM** gọi `LayoutRebuilder.ForceRebuildLayoutImmediate()` trong `Update`/`LateUpdate`/hot callbacks.

## 2. Thứ bậc Thị giác, Sorting & Chống Bấm Xuyên
* **1 Primary CTA duy nhất**: Mỗi màn hình/popup chỉ có tối đa 1 nút hành động chính nổi bật nhất; nút phụ nhỏ/dịu hơn.
* **Phân vùng ngón cái (Thumb Zones)**: Top `10–15%` (Title, Status, Close/Settings) | Middle `50–60%` (Bàn cờ, Cards, Nội dung chính) | Action `20–25%` (Primary CTA, Khay gạch) | Bottom Nav `8–12%` (trên đệm Home Indicator).
* **Input Bleed & Sorting Order**:
  * Mọi popup/modal bắt buộc có lớp chặn full-screen (`GraphicRaycaster` + `Image` có `Raycast Target = true`, dimmer mờ hoặc trong suốt theo thiết kế) để chặn click xuyên xuống cảnh/nút 3D phía sau.
  * `Sorting Order`: Background `0–5` | Gameplay/HUD `10–20` | Overlay/Drawer `30–40` | Popup/Modal `50–60` | Toast `80–90` | Loading/Curtain `100+`.

## 3. Tương tác, TextMeshPro & Kiến trúc Code/Tween
* **Touch Target**: Hit area tối thiểu **`88 × 88` px** tại `1080 × 1920` (icon nhỏ phải mở rộng `RectTransform` hoặc vùng hit trong suốt).
* **Button States**: Đủ `Normal`, `Pressed` (`0.95×` scale hoặc tối màu + DOTween punch nhẹ), `Disabled` (`alpha 0.4–0.5` hoặc xám, `interactable = false`).
* **TMP Responsive**: Bật `Auto Size` có cận `Min/Max` hợp lý; cấu hình `Wrapping` phù hợp và `Overflow = Truncate/Ellipsis` (cấm tràn khung hoặc gãy dòng số liệu); bảo đảm độ tương phản nền–chữ.
* **MVC & DOTween UI**:
  * `UI View` (`MonoBehaviour`) chỉ giữ serialized refs, hiển thị DTO và phát `event Action` thuần C#; cấm chứa logic nghiệp vụ/điểm số.
  * Mọi chuyển động UI dùng DOTween (cấm Coroutine), `DOKill()` trước khi tween, `.SetTarget()` + `.SetLink(gameObject, LinkBehaviour.KillOnDisable)`, khóa `canvasGroup.blocksRaycasts = false` trong lúc chuyển cảnh và khôi phục state chuẩn trong `OnDisable`.

## 4. Vệ sinh Hiệu năng & Checklist Nghiệm thu
* **Asset Hygiene**: Tách **Static Canvas** và **Dynamic Sub-Canvas**; tắt **`Raycast Target = false`** trên mọi `Image`/`RawImage`/`TMP_Text` không nhận click; hạn chế transparent overdraw full-screen; gom Sprite Atlas & dùng chung TMP Font; cấm clone material runtime (`Graphic.color` hoặc shared UI material). Mọi khẳng định FPS/draw-call/RAM phải có số liệu Profiler/Frame Debugger.
* **Checklist nghiệm thu bắt buộc**: (1) Chuẩn `9:16` (`1080×1920`), (2) Màn dài `19.5:9, 20:9` không hở nền/lẹm notch, (3) Tablet `3:4` không tràn đầu/đáy, (4) Không bấm xuyên qua popup, (5) Hit area `≥ 88×88 px`, (6) Đóng/mở không lỗi DOTween/`MissingReferenceException`, (7) Đã quét tắt `Raycast Target` thừa, (8) `0` lỗi/cảnh báo Console.
