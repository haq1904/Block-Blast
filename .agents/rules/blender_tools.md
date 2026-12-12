# Block Blast - Blender Python Tool & Addon Guidelines

## 1. Truy cập Dữ liệu & Quản lý Mode
* **CẤM gọi `bpy.ops` trong vòng lặp** (push undo & depsgraph gây đơ Blender):
  * Đọc/ghi hàng loạt (`10,000+` đỉnh): dùng `foreach_get` / `foreach_set` kết hợp NumPy.
  * Sửa topology, selection, UV/Color layers: dùng `bmesh`.
  * `bpy.ops` chỉ dùng cho thao tác vĩ mô 1 lần (`export_scene.fbx`, `mode_set`).
* **Hạn chế đổi Mode**: Đang ở Edit Mode thì dùng `bm = bmesh.from_edit_mesh(obj.data)` → sửa → `bmesh.update_edit_mesh(obj.data)` 1 lần cuối. Ở Object/Headless Mode dùng `bm = bmesh.new()` → `from_mesh` → `to_mesh` → **`bm.free()`** ngay lập tức.

## 2. Color Attributes & UV (Blender 3.4+)
* Kiểm tra cả `bm.loops.layers.float_color` (`FLOAT_COLOR` linear) và `bm.loops.layers.color` (`BYTE_COLOR` sRGB) theo tên chuẩn `"BT_TIER_COLORS"` trước khi `.new()` để không đẻ layer trùng `.001`, `.002` (xóa các layer `.001/.002` khi chuẩn hóa).
* `bm.loops.layers.color.active` là **READ-ONLY**; gán layer active qua `obj.data.color_attributes.active_color = target_ca`.
* FBX lượng tử hóa vertex color về sRGB 8-bit: khi đọc khôi phục phải so khớp cả Linear lẫn sRGB ($c^{2.2}$) với dung sai `0.38`.

## 3. Thuật toán Hình học, UI Panel & Lifecycle
* **Căn trục Bounding Box tối thiểu (`< 5ms`)**: Chiếu đỉnh xuống 2D XY → tính Convex Hull bằng Andrew's Monotone Chain ($O(N \log N)$) → tìm hộp bao diện tích nhỏ nhất theo cạnh → xoay $-\theta$ về trực giao trục X/Y.
* **Truy vấn không gian**: Dùng `mathutils.kdtree.KDTree` / `BVHTree` thay vì vòng lặp lồng $O(N \times M)$.
* **UI & Non-destructive**: **CẤM** duyệt mesh/tính bbox trong `Panel.draw()`; phải tính trong `execute()` rồi cache vào `PropertyGroup`. Lưu tọa độ/UV gốc vào `BT_ORIGINAL_CO` và `BT_ORIGINAL_UV` để hỗ trợ reset.
* **Đăng ký & An toàn**: `unregister()` theo `reversed(classes)` và xóa prop trên `bpy.types.Scene`; operator sửa dữ liệu phải có `bl_options = {'REGISTER', 'UNDO'}`; bọc I/O trong `try...except` + `self.report({'ERROR'}, msg)`; dọn sạch dead code/operator cũ.
