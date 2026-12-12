# Block Blast - 3D Modeling & FBX Export Guidelines

1. **Đúng phạm vi yêu cầu**: Chỉ dựng chính xác vật phẩm user yêu cầu; **CẤM** tự thêm đạo cụ phụ, nền cảnh hoặc biến thể ngoài yêu cầu.
2. **Ngân sách Tam giác (Triangle Budget)**:
   | Phân loại | Mục tiêu | Giới hạn cứng | Ví dụ |
   | --- | :---: | :---: | --- |
   | **Gameplay Cell Blocks** | `100 – 300` | `500` tris | `WoodCrate`, `JellyBlock` |
   | **Micro-Debris / Particles** | `12 – 40` | `60` tris | `Mesh_MicroDebris_Wood` |
   | **Spinning Tools & Props** | `200 – 500` | `800` tris | `SawBlade`, `DrillBit` |
   | **Machinery & Complex Props** | `600 – 1,000` | `1,500` tris | `CircularSawMachine`, `Bomb` |
3. **Topology**: Chỉ dùng **Quads & Triangles** (cấm N-Gons; `Ctrl+T` mặt phức tạp); xóa mặt khuất (đáy block, mặt trong vỏ); hình trụ/bánh xe tối đa **12–16 đỉnh** (cấm 32/64); bevel chỉ **1 segment** (`Profile: 0.5`).
4. **UV & Material**: Point-collapse từng UV island về 1 điểm (`S → 0`) đặt vào ô màu trên `Assets/Art/LeapLand/tex/palette.png`. Dùng **duy nhất 1 Material slot** trỏ tới `Assets/Art/Blocks/DefaultMat.mat`; cấm tạo texture 1K/2K riêng khi chưa được duyệt.
5. **Pivot & Phân cấp**:
   * *Chi tiết xoay (lưỡi cưa, bánh răng)*: Tách `Root Empty (0,0,0) → Static Body + Rotating Part` với pivot đặt đúng tâm trục xoay.
   * *Gameplay Block / đồ đặt sàn*: Pivot tại **đáy trung tâm `(0, 0, 0)`**, cao `Y: 0 → 1.0` (bounding box `1 × 1 × 1`).
6. **Normals & FBX Export**:
   * Bật `Auto Smooth` / `Smooth by Angle` **`30°–45°`**, `Mark Sharp` cạnh cắt, `Shift+N` quay pháp tuyến ra ngoài.
   * Freeze **`Ctrl+A → All Transforms`** (`Pos 0,0,0`, `Rot 0,0,0`, `Scale 1,1,1`).
   * Xuất FBX: `Selected Objects` | chỉ `Armature` + `Mesh` | Scale `1.0`, `FBX Units Scale`, `-Z Forward`, `Y Up`, `Apply Transform` | Smoothing `Face`/`Normals Only`, `Apply Modifiers` | Tắt bake animation cho static/DOTween mesh.
7. **Checklist 5 điểm trước khi xuất**: (1) Trong hard limit tris, (2) 0 N-Gons, (3) Point-UV đúng `palette.png` & 1 mat, (4) Đúng Pivot, (5) Freeze Transforms sạch.
