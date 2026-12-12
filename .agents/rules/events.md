# Block Blast - Event Communication Guidelines

Mô hình sự kiện 2 tầng: **Pure C# Event là mặc định bắt buộc**; **GameEvent SO là ngoại lệ phải xin duyệt**.

## 1. Phân định Sử dụng
* **Pure C# Event (`event Action<...>`) — Mặc định (không cần xin duyệt)**:
  * Bắt buộc dùng cho: sự kiện mang payload (`struct`, `class`, `List`), tần suất cao/streaming, giao tiếp nội bộ feature (`Controller -> View`), logic có EditMode Unit Tests, và giao tiếp liên hệ thống qua `ServiceLocator`.
  * *Lưu ý GC*: Pure C# event không tự động zero-GC; phải kiểm soát cấp phát từ closure, list hoặc payload.
* **GameEvent SO — Ngoại lệ (BẮT BUỘC người dùng duyệt trước khi tạo/dùng)**:
  * Chỉ dùng cho tín hiệu không payload ở cấp macro game flow (`OnGameStart`, `OnGameOver`, `OnGamePause`, `OnGameResume`, `OnRevive`), giao tiếp cross-scene hoặc gắn `UnityEvent` plug-and-play cho Game Juice trên Inspector. Cấm dùng cho luồng tần suất cao hoặc đối tượng cần EditMode unit test.

## 2. Ràng buộc Kiến trúc
* **Approval Gate**: Cấm tạo mới hoặc chuyển sang `GameEvent SO` khi chưa đề xuất và được user xác nhận rõ ràng.
* **Model**: CẤM phát bất kỳ loại event nào (Model chỉ giữ và biến đổi state nội bộ).
