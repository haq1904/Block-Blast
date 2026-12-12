# Block Blast - Core Architecture Guidelines

## 1. Directory Structure & Service Locator
* **`Core/`**: Chỉ chứa reusable patterns/services độc lập dự án (`ServiceLocator`, `StateMachine<T>`, `ObjectPool`, `AudioSystem`, `IPoolService`); **CẤM** chứa logic riêng của Block Blast.
* **`Features/`**: Mỗi tính năng nằm trong thư mục độc lập kèm interface riêng (`IGridService`, `IBlockService`... không đặt vào `Core/`).
* **Giao tiếp đồng bộ**: Giữa các hệ thống độc lập gọi qua interface từ `ServiceLocator` (`ServiceLocator.Get<IGridService>()`).

## 2. Phân tách MVC
* **Model (Pure C# Data & State)**: Sở hữu domain state và mọi phép tính nội bộ (matrix/line-clear/edge queries, bounds, combo, tray state). Chỉ dùng kiểu dữ liệu/toán học (`Vector2Int`, `Vector3`, `Color`, primitives). **CẤM** giữ `GameObject`/`Transform`/`MonoBehaviour`/`Renderer`, phát event, hay gọi `ServiceLocator`/Model khác.
* **Controller (Orchestrator & Bridge)**: Chuyển đổi tọa độ grid ↔ world, điều phối luồng liên hệ thống, xử lý luật chơi/state transitions, chuẩn bị sẵn tọa độ/centers/intersections/edges và phát Pure C# events cho View.
* **View (Passive Presentation)**: Chỉ hiển thị, chuyển tiếp input và chạy DOTween (được phép toán hiển thị nhẹ như clamp, Lerp/Slerp, tilt, format chuỗi). **CẤM** duyệt ma trận domain, tính giao điểm/chu vi/điểm số hoặc sửa Model/luật chơi.

## 3. Giới hạn `≤ 600` Dòng & Chiến lược Tách File
* Mọi file `.cs` bắt buộc **`≤ 600` dòng**; không tự ý refactor/tách file lớn khi chưa có plan được duyệt.
* **Hub & Satellites khi tách**:
  1. *Model*: `partial` theo vai trò (`Core`, `Queries`, `Operations`).
  2. *Controller*: Thin `MonoBehaviour` + pure C# handlers khởi tạo bằng `new` trong `Awake()` (test được ở EditMode).
  3. *View*: View hub điều phối xuống các sub-view `MonoBehaviour` chuyên biệt (`GridShadowView`, `GridPreClearAnimator`...).

## 4. State Machine & Interface Conventions
* Dùng Generic `StateMachine<T>` và `State<T>` (truyền kiểu Controller làm `T`; gọi trực tiếp biến `core` có kiểu mạnh, không dùng Singleton hay `FindObjectOfType`).
* Trừu tượng hóa mọi Service qua Interface; dùng C# implicit interface implementation (không dùng `override` trừ khi kế thừa virtual/abstract class). Không commit `Library/`, `Logs/`.
