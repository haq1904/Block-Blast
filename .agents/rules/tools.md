# Block Blast - Quy chuẩn Công cụ (`Tools/`) & Vận hành Unity MCP

## 1. Vị trí & Đặt tên Công cụ Bên ngoài (`Tools/`)
* **Vị trí**: Mọi script phát triển bên ngoài (Python, PowerShell, automation) đặt trong `Tools/` hoặc `Tools/<Domain>/` (`Tools/Blender/`, `Tools/UIAssets/`...).
* **Đặt tên**: Tiếng Anh `snake_case` rõ hành động và đối tượng: `<action>_<subject>.<ext>` (ví dụ `generate_pet_clear_props.py`); cấm tên mơ hồ (`tool.py`, `helper.py`, `temp.py`).
* **Tách biệt với Unity**: Script C# do Unity biên dịch bắt buộc đặt trong `Assets/` (Editor tool đặt trong `Assets/.../Editor/`), cấm đưa vào `Tools/`. Không để script tạm tại project root.

## 2. Tài liệu & Đường dẫn `Tools/`
* Tạo/cập nhật `README.md` trong thư mục tool (mục đích, điều kiện chạy, lệnh chạy từ project root, tham số, input/output, ví dụ verify).
* Giải quyết đường dẫn tương đối từ vị trí script hoặc project root; không hardcode ổ đĩa cá nhân.
* Asset sinh ra đặt đúng chỗ trong `Assets/` và bảo toàn `.meta`; không lưu log/cache tạm vào `Tools/`.

## 3. Bảo trì & An toàn
* Ưu tiên tái sử dụng/mở rộng tool sẵn có trước khi viết mới.
* Công cụ không được tự chạy lệnh phá hủy dữ liệu, bypass cổng duyệt, tự commit hay can thiệp lượt Editor của chat khác.

## 4. Quy tắc Vận hành `unityMCP` Tiết kiệm Quota
1. **`execute_code` dùng backend `codedom` (C# 6)**:
   * Chỉ viết phần thân hàm C# 6: **CẤM đặt `using` ở đầu script**, cấm local functions, value tuples và cú pháp C# 7+. Dùng `System.Action`/`System.Func` và ghi đầy đủ namespace (`UnityEngine.Object`, `TMPro.TMP_Text`, `UnityEditor.SceneManagement.EditorSceneManager`).
   * Khi gọi `EditorSceneManager.OpenScene(..., OpenSceneMode.Single)`, các `ScriptableObject`/`Sprite` không tham chiếu bởi scene mới có thể bị unload — luôn gọi `AssetDatabase.LoadAssetAtPath` **sau** lệnh `OpenScene`.
2. **Gom Batch trước khi `refresh_unity`**:
   * Hoàn thành toàn bộ chỉnh sửa file `.cs` của bước hiện tại rồi mới gọi `refresh_unity(compile="request", mode="if_dirty")` một lần; chỉ dùng `mode="force"` khi import asset ngoài hoặc kẹt cache.
3. **Chạy Unit Test ổn định**:
   * Luôn truyền `init_timeout: 45000` cho `run_tests` (chia batch `≤ 50` tests) và đợi bằng `get_test_job(wait_timeout=45)` để tránh lỗi timeout giả `15000ms` sau PlayMode.
4. **Vệ sinh Screenshot & Scene State**:
   * Xóa các file ảnh chụp kiểm tra tạm thời (`screenshot-*.png` + `.meta`) trong `Assets/Screenshots/` trước lần refresh cuối (giữ nguyên các file đã được Git track), khôi phục scene gốc (`BoostrapScene.unity`) và xóa các key `PlayerPrefs` test tạm sau khi thoát PlayMode.
