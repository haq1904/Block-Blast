# Block Blast - Tổ chức Thư mục & Thẩm quyền Tài liệu

## 1. Đường dẫn Chuẩn (Project-Relative Paths)
Mọi đường dẫn tính từ project root (chứa `Assets/`, `Packages/`, `ProjectSettings/`); cấm hardcode đường dẫn ổ đĩa cá nhân và cấm ghi `file:///` bên trong tài liệu dự án:
* `plans/`: Implementation plans và handoff specs.
* `Tools/`: Script phát triển và tự động hóa bên ngoài (giữ chữ hoa `Tools/`).
* `.agents/rules/`: Quy chuẩn dự án được điều hướng bởi `AGENTS.md`.
* `Assets/`: Mã nguồn và tài nguyên do Unity import/biên dịch.

## 2. Single Source of Truth
* **Vòng đời Kế hoạch**: Tuân thủ duy nhất [plan_authoring.md](plan_authoring.md).
* **Công cụ `Tools/` & vận hành `unityMCP`**: Tuân thủ duy nhất [tools.md](tools.md).
* **Workflow, Unit Test & Git Commit**: Tuân thủ duy nhất [standards.md](standards.md).

## 3. Thứ tự Ưu tiên
Chỉ đạo trực tiếp của người dùng → `AGENTS.md` → rule chuyên môn đúng scope → `standards.md`.
