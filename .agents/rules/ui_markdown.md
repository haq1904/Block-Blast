# Block Blast - Quy chuẩn Tài liệu UI Markdown & Thiết kế Spritesheet

Quy chuẩn riêng cho tài liệu đặc tả UI Markdown và thông số lưới/cắt UI Spritesheet.

## 1. Taxonomy & Khung Metadata
* **7 loại tài liệu**: `rule` (`.agents/rules/`), `plan` (`plans/`, theo [plan_authoring.md](plan_authoring.md)), và 5 loại đặc tả UI (`design_spec`, `asset_brief`, `handoff`, `validation_report`, `decision_log` đặt tại `plans/` hoặc thư mục feature/asset UI).
* **Metadata bắt buộc** ở đầu 5 loại đặc tả UI:
  `DocumentType`, `Status` (`draft|pending_approval|approved|in_progress|completed|deprecated`), `Owner/chat`, `LastUpdated` (`YYYY-MM-DD`), `SourceRules`, `Scope`, `Baseline`, `AffectedFiles`, `ApprovalState`, `ValidationState` (`pending|pass|blocked`).

## 2. Cổng Duyệt Chiến lược Spritesheet & 8 Mục Tiền kỳ
* **Gate 1 (Bắt buộc hỏi User trước khi chốt lưới/tạo asset)**: Chọn **1. Single Master Spritesheet** (một PNG gom chung; sửa 1 món phải xuất lại sheet) hoặc **2. Multi-sheet by Category** (tách `buttons`, `panels`, `icons`, `controls`). Cấm tự quyết dựa trên suy đoán draw call; khi chưa duyệt chỉ được viết `draft`.
* **8 mục Concept bắt buộc trước khi sinh sheet**: (1) `Game Theme & Visual Mood`, (2) `Visual References`, (3) `Component Catalog` (ID tiếng Anh: `Btn_Play_Normal`...), (4) `Color Palette` (Hex/RGBA), (5) `Typography & Font` (TMP), (6) `Lighting Intent & Shading` đồng nhất, (7) `Background Transparency` (`A = 0` sạch, không halo/fringe), (8) `Target Platform & Scale` (portrait `1080 × 1920`).

## 3. Chuẩn Toán học Lưới, Căn Tâm, Padding & Slicing
* **Grid**: `canvas_width = columns × cell_width`, `canvas_height = rows × cell_height` (`columns, rows ∈ Z+`; mọi cell trong 1 sheet đồng kích thước). POT (`512..4096`) chỉ bắt buộc khi nén platform yêu cầu; NPOT hợp lệ nếu kiểm chứng import không bị rescale/tăng RAM.
* **Component Map bắt buộc**: kê khai `Component Name`, `Row` (0-indexed), `Col` (0-indexed), `Occupied Cells (W×H)`, `Bounding Box (X,Y,W,H px)`, `Expected Center (X,Y px)`.
* **Căn tâm & Slicing**:
  * Ranh giới hàng/cột thẳng, liên tục toàn sheet. Cấm dịch component khỏi tâm hình học:
    `center_x = cell_origin_x + cell_width / 2`, `center_y = cell_origin_y + cell_height / 2`.
  * **Padding tối thiểu** tới biên cell (chống bleeding): `4–8 px` (canvas 1024), `8–16 px` (canvas 2048).
  * `Sprite Mode = Multiple` → `Grid by Cell Count` hoặc `Grid by Cell Size` phải cắt chuẩn 100% trong 1 lần Slice, không chỉnh rect thủ công.
* **Xử lý Oversized Components (đúng thứ tự ưu tiên)**:
  1. *Scale to Fit* (giữ tỉ lệ & padding, không mất chi tiết).
  2. *Multi-Cell Block* (`M × N` ô liền kề, khai báo `Occupied Cells`, tâm `block_origin + (M × cell_size) / 2`).
  3. *Resize/Split* (hỏi user tăng cell size toàn sheet hoặc tách sheet riêng). Cấm tràn cell không khai báo, crop hoặc bẻ lưới cục bộ.

## 4. Quy tắc Văn bản & Vòng đời 9 Bước
* **Văn bản**: Mô tả tiếng Việt; tên file/ID/class/shader/code tiếng Anh; dùng project-relative paths (cấm ghi `file:///` trong file `.md`); dùng thuật ngữ chuẩn (`Canvas`, `SafeArea`, `Reference Resolution`, `Primary CTA`, `Touch Target`, `Sprite Atlas`, `Raycast Target`, `Slice by Count`, `Cell Size`, `Padding`, `Bleeding`); tách biệt giả định vs số liệu Profiler/Frame Debugger; tôn trọng `AffectedFiles` & ownership đa chat.
* **Vòng đời 9 bước**: (1) Source review → (2) Concept 8 mục → (3) **Gate 1: Sheet strategy** → (4) Grid spec & Component Map → (5) **Gate 2: Spec approval** → (6) Generate & slice → (7) Import & rect validation → (8) Report → (9) Retention.
