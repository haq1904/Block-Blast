# Block Blast - Asset Optimization Requirements

Quy chuẩn bắt buộc khi tạo mới, nhân bản hoặc import mọi tài nguyên (Mesh, Texture, Material, Prefab, VFX, Audio, UI/Font, Scene, ScriptableObject, Script).

## 1. Quy trình 5 Bước Bắt buộc
1. **Tái sử dụng trước**: Kiểm tra asset có sẵn; xác định nền tảng, góc camera và số instance đồng thời.
2. **Chốt ngân sách**: Theo chuẩn từng loại (tam giác, resolution/RAM, max particles/overdraw, bitrate, CPU/GC).
3. **Tối ưu nguồn & Import Settings**: Lọc bỏ dữ liệu thừa và cấu hình nén chuẩn mobile.
4. **Xác minh thực tế**: Kiểm tra tham chiếu, import settings và chạy thử đúng mật độ instance.
5. **Báo cáo trung thực**: Phân biệt rõ cấu hình tĩnh, quan sát trên Editor và số liệu đo thực tế. **CẤM** khẳng định giảm draw call hay tăng FPS nếu chưa đo bằng Unity Profiler / Frame Debugger.

## 2. Yêu cầu theo Loại Asset
* **Mesh / Model**: Đúng ngân sách tam giác ([modeling.md](modeling.md)), xóa mặt khuất & material slot thừa, kiểm tra UV/pivot/normals/collider, tắt import animation không dùng.
* **Texture / Sprite**: Resolution khớp kích thước hiển thị, nén mobile, chỉ bật Alpha/Mipmaps/Read-Write khi thực sự cần, gom Sprite Atlas cho UI.
* **Material / Shader**: Tái sử dụng material/shader, xóa pass thừa, **CẤM clone material runtime** (`renderer.material`), chọn SRP Batcher / MPB / GPU Instancing có đo đạc ([shaders.md](shaders.md)).
* **Prefab / VFX**: Xóa component/collider thừa, giới hạn `maxParticles` & `lifetime`, kiểm soát overdraw, dùng Object Pool có reset sạch.
* **Audio**: Chọn đúng Mono/Stereo, nén, sample rate, load mode và giới hạn số nguồn phát đồng thời.
* **UI / Animation / Font**: Xóa track thừa, tuân thủ vòng đời DOTween, tắt `Raycast Target` trên đồ họa tĩnh, dùng chung TMP Font Atlas.
* **Scene / ScriptableObject / Script**: Tối ưu light/shadow/Canvas theo camera thực; SO bắt buộc **Stateless**; script tránh GC alloc và tính toán lặp trong `Update`.

## 3. Bảo vệ Tham chiếu & Phối hợp
* **CẤM TUYỆT ĐỐI xóa file `.meta`** để sinh lại GUID.
* Phối hợp trước khi sửa Atlas, Material, Prefab hoặc Project Settings dùng chung; chỉ thao tác Editor khi đang giữ lượt MCP.
