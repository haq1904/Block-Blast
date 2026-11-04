# Block Blast - Workflow & Coding Standards

Quy chuẩn quy trình phát triển, viết mã, lập kế hoạch, kiểm thử và cam kết Git cho dự án Block Blast.

---

## 1. Hiệu quả Token & Giao tiếp (Token Efficiency)
* **Brevity First**: Trả lời trực diện, đúng trọng tâm. Loại bỏ hoàn toàn các câu chào hỏi xã giao, lời dẫn rườm rà.
* **Token Saving**: Tiết kiệm token tối đa. Chỉ cung cấp thông tin cần thiết nhất để giải quyết công việc.
* **Efficient Code Edits**: Không in toàn bộ nội dung file lớn vào chat; dùng tool sửa code chính xác và tóm tắt ngắn gọn.

---

## 2. Phong cách Viết mã & Ngôn ngữ (Code Style)
* **English Only**: Toàn bộ code comments, `[Tooltip]`, debug logs, tên biến, phương thức và lớp **BẮT BUỘC** viết hoàn toàn bằng tiếng Anh.

---

## 3. Lập Kế hoạch
Toàn bộ tiêu chí tạo plan, cấu trúc, cross-plan review, auto-submit, approval và retention tuân thủ **duy nhất** [plan_authoring.md](plan_authoring.md); không sao chép hoặc biến thể quy trình tại file khác.

---

## 4. Chính sách Kiểm thử Đơn vị (Unit Testing Policy)
* **Chỉ chạy cho Model / Controller / Core Logic**: NUnit EditMode unit tests (`unityMCP:run_tests`) **CHỈ ĐƯỢC CHẠY** khi thay đổi business logic, thuật toán toán học, data models hoặc controllers (ví dụ: `GridModel`, `GridController`, `BlockSpawnGenerator`).
* **Bỏ qua cho View / Visual / Game Juice**: Các thay đổi thuần View, shaders, materials, audio, particle VFX hoặc DOTween (`GridView`, `ScoreView`, `PreClearEffectSO`) **KHÔNG ĐƯỢC CHẠY UNIT TESTS**. Xác minh bằng compiler diagnostics (`read_console`) và kiểm thử trực quan trên PlayMode để tối ưu tốc độ.

### 4.1. Ổn định Unity Test Runner & MCP
* **Không chạy toàn bộ test suite mặc định**: Mỗi task chỉ chạy assembly, namespace, category hoặc danh sách test liên quan trực tiếp đến phần vừa thay đổi. Chỉ chạy full suite khi người dùng yêu cầu tường minh hoặc khi một regression check toàn dự án thực sự cần thiết và đã nêu rõ lý do.
* **Chia batch nhỏ**: Khi phạm vi liên quan vẫn có nhiều test, chia thành các batch tối đa 50 test và chờ batch hiện tại kết thúc hoàn toàn trước khi chạy batch tiếp theo. Tuyệt đối không khởi tạo nhiều test run đồng thời.
* **Không làm nghẽn Editor đang test**: Khi Test Runner đang bận, không gửi lặp lại `run_tests`, PlayMode hoặc các MCP command nặng khác. Chỉ được poll trạng thái test job ở tần suất hợp lý.
* **Async test phải có điểm kết thúc hữu hạn**: Test dùng `TaskCompletionSource`, tween completion, scene transition, event hoặc cancellation phải có timeout/cancellation hữu hạn và cleanup trong teardown/finally. Phải giải phóng event listeners, static/service state, tween và object tạm để không làm ảnh hưởng test kế tiếp.
* **Điều kiện xác nhận Unity bị treo**: Chỉ coi Editor bị treo khi test hiện tại, test-job progress và `Editor.log` đều không tiến triển liên tục quá 3 phút. Không được kết luận chỉ dựa vào cửa sổ `Hold on` nếu log vẫn đang tiến triển.
* **Quy trình phục hồi bắt buộc sau 3 phút không tiến triển**:
  1. Dừng gửi thêm MCP command và ghi lại test/batch cuối cùng cùng dòng log cuối để phục vụ cô lập lỗi.
  2. Checkpoint các thay đổi file đã lưu; không được chủ động bỏ unsaved scene/prefab changes.
  3. Nếu Editor còn phản hồi, dừng test và đóng project/Unity theo cách graceful trước.
  4. Nếu graceful close không hoàn tất, chỉ kết thúc đúng Unity process đang mở project Block Blast; không được đóng các Unity project khác.
  5. Mở lại đúng project bằng Unity Hub, chờ import/compile hoàn tất, xác nhận không còn compiler error rồi mới tiếp tục.
  6. Không chạy lại nguyên batch gây treo quá hai lần. Nếu tái diễn, chia nhỏ batch để cô lập test lỗi trước khi tiếp tục.
* **Quyền điều khiển Editor**: Chỉ chat đang giữ Editor turn theo `AGENTS.md` mới được dừng, đóng hoặc mở lại Unity. Chat khác phải báo người dùng/chat phụ trách thay vì tự can thiệp process.

---

## 5. Quy chuẩn Commit Git (Conventional Commits)
Định dạng bắt buộc: `<type>(<scope>): <short description in imperative mood>`

* **Allowed Types**:
  * `feat`: Tính năng mới, cơ chế, game juice, hoặc tính năng người chơi.
  * `fix`: Sửa lỗi, khắc phục regression.
  * `refactor`: Tái cấu trúc mã nguồn không đổi hành vi ngoài và không thêm tính năng.
  * `chore`: Bảo trì, cấu hình asset, Inspector wiring, tinh chỉnh tham số.
  * `docs`: Cập nhật tài liệu, rule, walk-throughs, kiến trúc.
  * `test`: Thêm hoặc sửa EditMode/PlayMode unit tests.
  * `data`: Cấu hình game balance, shapes, test assets.
* **Scope**: Tên phân hệ viết thường trong ngoặc đơn (ví dụ: `(grid)`, `(block)`, `(spawn)`, `(score)`, `(assets)`, `(rules)`, `(effect)`).
* **Quy tắc nghiêm ngặt**:
  1. **Cổng duyệt bắt buộc**: **CẤM TUYỆT ĐỐI** tạo commit nếu chưa có chỉ đạo hoặc phê duyệt tường minh từ người dùng.
  2. **English Only**: Commit message 100% bằng tiếng Anh.
  3. **Thể mệnh lệnh (Imperative Mood)**: Bắt đầu bằng động từ mệnh lệnh viết thường (`implement`, `add`, `fix`, `configure`, `refactor`, `remove`).
  4. **Không có dấu chấm cuối câu**: Không đặt dấu `.` ở cuối dòng commit subject.
  5. **Ngắn gọn & Đơn nhiệm**: Mỗi commit là một thay đổi logic nguyên tử (atomic); subject không quá 72 ký tự.

---

## 6. Workflow
* **Task cần plan**: Áp dụng tiêu chí và approval gate trong [plan_authoring.md](plan_authoring.md). Sau khi tạo plan phải dừng; cấm sửa code trước khi người dùng duyệt tường minh.
* **Sau khi duyệt**: Thực thi plan liền mạch đến hết và tự kiểm tra compiler/diagnostics; không xin duyệt từng bước trung gian.
* **Direct task**: Chỉ làm ngay khi task không thuộc tiêu chí bắt buộc tạo plan trong `plan_authoring.md`.
* **Retention**: Sau khi task và validation hoàn tất, cập nhật plan rồi hỏi quyền xóa; giữ file đến khi được duyệt.

---

## 7. Quét Dọn Mã Thừa Bắt buộc (Dead Code Elimination)
Mỗi khi triển khai tính năng mới, chỉnh sửa hoặc sửa lỗi trong BẤT KỲ thành phần nào (C#, Python, Shaders, Editor tools):
* **Quét và Dọn dẹp**: Quét toàn bộ luồng logic của phân hệ bị ảnh hưởng để chủ động phát hiện và xóa mã thừa, không sử dụng hoặc bị bỏ qua.
* **Không để lại rác kỹ thuật**: Xóa ngay các helper methods obsolete, properties/fields deprecated, enums/assets không tham chiếu, nhánh rẽ dead code, và code bị comment-out.
* **Cấm giữ lại giải pháp cũ song song**: Không lưu giữ workaround cũ song song với giải pháp mới. Mã nguồn phải luôn tinh gọn và đơn nhiệm.
