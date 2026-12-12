# Block Blast - Shader & Material Optimization Guidelines

## 1. Cấm Clone Material & Chọn Đường Render
* **CẤM** gọi `renderer.material` lúc runtime (tạo bản sao phá batching). Trên uGUI dùng `Graphic.color` hoặc shared UI material (không coi MPB là API cho `Image`).
* **Ma trận Render** (không khẳng định tốc độ nếu chưa đo bằng Frame Debugger / Profiler):
  * **SRP Batcher**: Nhiều renderer dùng shared material, shader tương thích, **không** gắn MPB.
  * **MaterialPropertyBlock (MPB)**: Override màu/flash/alpha từng renderer không clone material (chấp nhận tách khỏi SRP Batcher).
  * **GPU Instancing**: Nhiều mesh giống hệt cùng material khi phép đo chứng minh hiệu quả hơn.

## 2. Mẫu Chuẩn MPB & Reset Pool
* Cache ID tĩnh và tái sử dụng 1 instance `MaterialPropertyBlock` (cấm tra chuỗi hoặc `new` trong loop/tween):
  ```csharp
  private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
  private static MaterialPropertyBlock s_mpb;
  private static MaterialPropertyBlock MPB => s_mpb ??= new MaterialPropertyBlock();
  ```
* Quy trình ghi: `MPB.Clear(); renderer.GetPropertyBlock(MPB); MPB.SetColor(...); renderer.SetPropertyBlock(MPB);`
* Khi trả về Object Pool, disable hoặc hủy hiệu ứng: **bắt buộc** gọi `renderer.SetPropertyBlock(null);`.

## 3. Shader Compatibility, Master Shader & Overdraw
* **URP SRP Batcher & Keywords**: Mọi property đặt trong `CBUFFER_START(UnityPerMaterial) ... CBUFFER_END`. **CẤM** gọi `EnableKeyword`/`DisableKeyword` lúc runtime — dùng biến số (`_FlashAmount`, `_EmissionIntensity`) để tránh variant stall.
* **1 Master Shader chung** cho blocks & board với các kênh chuẩn: `_BaseMap`/`_BaseColor`, `_EmissionColor`/`_EmissionIntensity`, `_FlashColor`/`_FlashAmount`, `_RimColor`/`_RimIntensity`, `_DissolveAmount`/`_DissolveMap`.
* **Atlas & Overdraw**: UV của block map vào `palette.png`; mảnh vỡ (`Mesh_MicroDebris_*`) phải dùng material có UV khớp; cắt gọn quad của hạt trong suốt để hạn chế overdraw.
