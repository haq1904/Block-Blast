# Block Blast - Quy chuẩn Soạn thảo Kế hoạch (Plan Authoring)

## 1. Khi nào Tạo Plan & Phân cấp 2 Mức (2-Tier Plans)
* **Khi cần tạo**: Khi người dùng yêu cầu, hoặc task nhiều bước/dependencies, chạm nhiều file/scene/asset, cần cổng duyệt hoặc bàn giao đa chat. Task nhỏ làm trực tiếp theo [standards.md](standards.md).
* **Tên file**: `plans/<task_name>_plan.md` (tiếng Anh `snake_case`); cập nhật plan hiện có thay vì tạo bản sao trùng tính năng.
* **Chọn đúng cấp độ để tiết kiệm quota**:
  1. **Compact Plan (Mặc định khi làm trong cùng 1 chat)**: Dùng mẫu 6 mục tinh gọn bên dưới. Chỉ ghi tên class/method, chữ ký hàm và luồng thay đổi cốt lõi — **CẤM nhét hàng trăm dòng code C# nháp vào `.md`**.
  2. **Full Handoff Plan (Chỉ dùng khi bàn giao sang chat khác hoặc user yêu cầu handoff chi tiết)**: Dùng mẫu Compact Plan và bổ sung thêm: (a) Bảng *File & Quyền phụ trách* (`Chat`, `File dùng chung`, `Save/Apply gián tiếp`), (b) *Tách việc độc lập khi Editor bận vs cần lượt Editor*, và (c) *Code contract snippet* ngắn cho ranh giới tích hợp.
* **Kiểm chứng thực tế trước khi chốt Plan UI / Scene**: Nếu plan sửa Scene, UI layout, Sprite hoặc wiring `ScriptableObject`, bắt buộc kiểm tra nhanh nhánh Hierarchy thực tế (`Parent`, `LayoutGroup`, 9-slice border, serialized fields) trước khi khóa tọa độ/thiết kế để tránh phải Re-plan khi thi công.

## 2. Cổng Làm Rõ Yêu Cầu (Cấm Đoán Mò)
Khi lập một plan mới, agent **CẤM TUYỆT ĐỐI** tự suy đoán hoặc mặc định hóa những điểm chưa được user chốt:
1. **Khảo sát repo trước khi hỏi**: Đọc code/scene/asset liên quan trước để tự nắm hiện trạng kỹ thuật; **không hỏi lại** thông tin đã có sẵn trong dự án.
2. **Hỏi kỹ toàn bộ điểm còn mở**: Bắt buộc rà soát và hỏi rõ mọi phần chưa xác định về:
   * *Logic / Luật chơi*: điều kiện kích hoạt, thứ tự ưu tiên, khóa input, lưu trữ/sync dữ liệu.
   * *UI / UX / Layout*: vị trí, hành vi đóng/mở, dimmer, responsive, trạng thái rỗng/lỗi.
   * *Visual / Audio / Animation*: kiểu hiệu ứng, timing, tái sử dụng hay tạo asset mới, Pure C# Event hay GameEvent SO.
   * *Edge Cases & Scope*: xử lý khi đang tween giữa chừng, hết lượt, offline/retry, giới hạn phạm vi.
3. **Gom hỏi trong 1 lượt (tiết kiệm quota)**: Gom tất cả câu hỏi vào **1 danh sách đánh số theo nhóm**, kèm sẵn các phương án gợi ý (`A/B/C`) dựa trên kiến trúc hiện tại để user chốt nhanh trong 1 phản hồi; tránh hỏi lắt nhắt nhiều lượt.
4. **Chặn xuất plan dựa trên giả định ngầm**: Chưa xuất file `plans/<task_name>_plan.md` hoàn chỉnh khi các câu hỏi cốt lõi chưa được user trả lời (trừ khi user yêu cầu dựng khung trước, khi đó mọi mục chưa chốt phải ghi rõ `PENDING USER DECISION`).

## 3. Metadata & Bàn giao trong Chat
* Đầu file plan bắt buộc có: Tiêu đề, `RequestFeedback: true` (khi chờ duyệt), `Trạng thái`, `Owner/chat`, `Cập nhật: YYYY-MM-DD` và khối `## Auto submit`.
* Khi trình bày plan trong chat, bắt buộc cung cấp:
  1. Link Markdown click được tới đường dẫn tuyệt đối theo client (**không** ghi `file:///` vào nội dung file `.md`).
  2. Khối `plaintext` chứa `/auto-submit-plan plans/<task_name>_plan.md`.

## 4. Rà soát Đối chiếu Chồng lấn (Cross-Plan Review)
1. Liệt kê các file `.md` đang hoạt động trong `plans/` (**bỏ qua** ảnh trong `plans/references/` trừ khi liên quan trực tiếp).
2. Quét nhanh metadata & mục phạm vi; **chỉ đọc sâu** plan nào trùng file/scene/hệ thống hoặc dùng chung lượt Unity Editor.
3. Phân loại rõ: **xung đột ghi (conflicting write)**, **phụ thuộc chỉ đọc (read-only)**, hoặc **tuần tự**. Ghi cách phối hợp vào Mục 2 của plan.
4. Ngay trước khi thi công, kiểm tra lại trạng thái thực tế (`git status` / nội dung file mục tiêu) để không ghi đè thay đổi mới từ chat khác.

## 5. Mẫu Chuẩn Compact Plan (Mặc định)

````markdown
# [Tên task cụ thể]

RequestFeedback: true
Trạng thái: chờ duyệt.
Owner/chat: [chat-id]
Cập nhật: [YYYY-MM-DD]

## Auto submit

```plaintext
/auto-submit-plan plans/[task_name]_plan.md
```

## 1. Mục tiêu & Phạm vi
- **Mục tiêu**: [Kết quả cần đạt]
- **Được phép sửa/tạo**: [Danh sách project-relative paths, kể cả Scene/Asset save gián tiếp]
- **Ngoài phạm vi**: [File/hệ thống không được chạm; rule áp dụng chính]

## 2. Baseline & Đối chiếu Plan hiện có
- **Baseline đã kiểm chứng**: [Hiện trạng code/scene/hierarchy đã đọc thực tế; giả định còn lại]
- **Đối chiếu `plans/`**: [Không trùng ghi / hoặc ghi rõ thứ tự phối hợp nếu trùng file/Editor]

## 3. Thiết kế & Các bước Triển khai
1. [Bước 1 — file, symbol/signature thay đổi, luồng xử lý, ràng buộc asset/dead-code]
2. [Bước 2 — dependencies và wiring Scene/SO nếu có]
*(Nếu là Full Handoff đa chat: thêm bảng Ownership, phân tách Editor turn và interface/contract snippet ngắn tại đây)*

## 4. Validation Matrix
| Kiểm tra | Cách chạy | Kết quả mong đợi | Trạng thái |
| --- | --- | --- | --- |
| [Compile / Unit Test batch ≤ 50 / PlayMode] | [Tool/lệnh] | [Tiêu chí đạt] | `pending` |

## 5. Rủi ro & Quyết định cần Duyệt
- [Rủi ro kỹ thuật hoặc câu hỏi cần user chốt trước khi code]

## 6. Retention
Sau khi hoàn thành và cập nhật trạng thái kiểm thử trung thực (`pass`/`pending`/`blocked` kèm bằng chứng), hỏi người dùng có muốn xóa file plan này không; giữ file cho đến khi được duyệt xóa.
````

## 6. Nguyên tắc Thực thi & Nghiệm thu
* **Dừng chờ duyệt**: Giữ `RequestFeedback: true` và **DỪNG THỰC THI** cho tới khi user duyệt tường minh.
* **Trung thực**: Cấm đánh dấu `pass` cho mục chưa thực sự chạy/kiểm tra.
* **Dọn dẹp (`Retention`)**: Khi task hoàn tất, cập nhật trạng thái trong plan rồi hỏi quyền xóa plan đó (và ảnh tham chiếu tạm nếu có) để giữ thư mục `plans/` luôn nhẹ cho các phiên sau.
