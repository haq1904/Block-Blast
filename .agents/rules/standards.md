# Block Blast - Workflow & Coding Standards

## 1. Token & Quota Efficiency
* **Brevity First**: Trả lời trực diện, bỏ lời chào/dẫn dắt rườm rà; không in toàn bộ file lớn ra chat.
* **Targeted Reads**: Với file `> 200` dòng, dùng `Select-String` / grep tìm vị trí rồi đọc theo khoảng dòng (`StartLine..EndLine`) thay vì đọc trọn file nhiều lần.
* **Batch Edits**: Hoàn tất toàn bộ chỉnh sửa C# của pha hiện tại rồi mới gọi `unityMCP:refresh_unity` một lần (xem [tools.md](tools.md)).

## 2. Code Style
* **100% English**: Toàn bộ code, comments, `[Tooltip]`, debug logs, tên biến/hàm/lớp bắt buộc viết bằng tiếng Anh.

## 3. Lập Kế hoạch & Workflow
* Tiêu chí tạo plan, cấu trúc 2 cấp (Compact / Full Handoff), cổng làm rõ yêu cầu, cross-plan review, approval gate và retention tuân thủ duy nhất [plan_authoring.md](plan_authoring.md).
* **Clarification Gate**: Khi lập plan mới, cấm đoán mò điểm chưa rõ — phải đọc code/scene trước rồi gom hỏi kỹ trong 1 lượt theo [plan_authoring.md](plan_authoring.md).
* **Approval Gate**: Khi tạo plan phải dừng chờ người dùng duyệt tường minh trước khi sửa code. Sau khi duyệt (hoặc qua `/auto-submit-plan`), thực thi liền mạch đến hết và tự kiểm tra diagnostics.
* **Direct Task**: Làm ngay không tạo plan đối với tác vụ nhỏ/trực tiếp ngoài tiêu chí bắt buộc lập plan.

## 4. Chính sách Unit Test & Ổn định Test Runner
* **Phạm vi chạy NUnit EditMode (`unityMCP:run_tests`)**: **CHỈ CHẠY** khi sửa Model, Controller, thuật toán hoặc business/data logic. **KHÔNG CHẠY** unit test cho thay đổi thuần View, UI visual, VFX, shader, audio hoặc DOTween (xác minh bằng `read_console` + PlayMode/Editor inspection).
* **Batch & Timeout an toàn**:
  * Chỉ chạy test liên quan trực tiếp (không chạy full suite trừ khi user yêu cầu hoặc cần check regression toàn cục có nêu lý do).
  * Chia tối đa **`≤ 50` tests/batch**, chạy tuần tự từng batch (chờ `get_test_job` xong hoàn toàn mới chạy batch kế tiếp).
  * Luôn truyền **`init_timeout: 45000`** cho `run_tests` để tránh auto-fail `15000ms` sau PlayMode/cleanup.
  * Khi Test Runner đang chạy, cấm gửi lặp `run_tests`, PlayMode hoặc lệnh MCP nặng.
* **Async Test**: Phải có timeout/cancellation hữu hạn và dọn sạch event listeners, static/service state, DOTween, object tạm trong `TearDown`/`finally`.
* **Phục hồi khi Editor treo** (chỉ kết luận treo khi test hiện tại, job progress và `Editor.log` đứng yên liên tục **> 3 phút** — không dựa vào popup `Hold on` nếu log vẫn chạy; chỉ chat giữ lượt Editor được thao tác):
  1. Dừng gửi lệnh MCP; ghi lại batch/test cuối và dòng log cuối.
  2. Bảo toàn file đã lưu; không tự bỏ unsaved scene/prefab changes.
  3. Dừng test và đóng Unity gracefully trước; nếu bất thành, chỉ kill đúng process Unity của project Block Blast.
  4. Mở lại project qua Unity Hub, chờ import/compile xong và `0` compiler errors mới tiếp tục.
  5. Không chạy lại nguyên batch gây treo quá 2 lần; phải tách nhỏ để cô lập test lỗi.

## 5. Quy chuẩn Commit Git (Conventional Commits)
Định dạng: `<type>(<scope>): <short description in imperative mood>`
* **Types**: `feat` | `fix` | `refactor` | `chore` | `docs` | `test` | `data`. **Scope**: tên phân hệ viết thường (`(grid)`, `(block)`, `(lobby)`...).
* **5 Quy tắc cứng**: (1) **CẤM commit** khi chưa có chỉ đạo tường minh từ user; (2) 100% tiếng Anh; (3) động từ mệnh lệnh viết thường (`add`, `fix`, `refactor`...); (4) không có dấu `.` cuối dòng; (5) atomic, `≤ 72` ký tự, chỉ stage đúng file thuộc phạm vi.

## 6. Quét Dọn Mã Thừa Bắt buộc (Dead Code Elimination)
Sau mọi thay đổi (C#, Python, Shader, Editor tool), bắt buộc quét phân hệ liên quan và xóa sạch helper/field/enum/asset không còn tham chiếu, nhánh dead code, code comment-out và workaround cũ song song.
