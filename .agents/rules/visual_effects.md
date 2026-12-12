# Block Blast - Visual Feedback & Strategy Pattern Guidelines

Kiến trúc ScriptableObject Strategy 4 tầng cho hiệu ứng Placement, Pre-Clear và Clear:
`Scene GridView (Humble Dispatcher)` → `ClearStaggerSO (Wave & Prop Timing)` → `ClearPropBase (Stateless Prop Choreographer)` + `ClearAnimationSO (Cell Morphing & 3-Tier VFX)`.

## 1. Animation Strategy (`ClearAnimationSO`, `PreClearAnimationSO`, `PlacementAnimationSO`)
* **Trách nhiệm (CÁI GÌ xảy ra trên từng cell theo theme)**:
  1. Điều khiển `Transform` của cell bằng DOTween (punch, squeeze, jump, twist, dissolve).
  2. Đóng gói VFX 3 tầng (`layer1_BurstPrefab`, `layer2_DynamicsPrefab`, `layer3_DebrisPrefab`) + flash shader.
  3. Cung cấp tham chiếu prop theo theme (`ClearPropBase`: SawBlade, Pickaxe, Drill — đơn hoặc ngẫu nhiên).
* **Cấm**: Tính timing/delay lan truyền sóng, điều khiển quỹ đạo prop quét hàng/cột, hoặc duyệt ma trận 8×8.

## 2. Stagger Strategy (`ClearStaggerSO` & Subclasses)
* **Trách nhiệm (KHI NÀO & NHỊP ĐIỆU lan truyền sóng)**:
  1. Tính delay từng ô (`CalculateDelay`: Sequential, Center-Outward, Checkerboard, Random, Instant).
  2. Thực thi `Play(List<ClearCellItem> lineCells, ClearAnimationSO clearAnimation, IPoolService poolService, Action<Vector2Int> onCellExploded)`:
     * Spawn prop qua `IPoolService`, tính điểm đầu/cuối & hướng `dir`, ủy quyền cho `propData.AnimatePropSequence(prop, firstPos, lastPos, dir, sweepDuration, leadOffset, poolService)`.
     * Gán delay kích hoạt `clearAnimation.Play(...)` trên từng cell; khi nổ: spawn `stepParticlePrefabs`, reset transform chuẩn, trả block về pool và gọi `onCellExploded(gridPos)`.
* **Cấm**: Lưu `Tween`/`Transform`/`GameObject` trong field của SO (bắt buộc Stateless SO); base prop mặc định phải là virtual no-op an toàn.

## 3. Prop Strategy (`ClearPropBase`) & Pure-Prefab Mandate
1. **Pure Prefab**: Prop prefab (`Axe.prefab`, `SawBlade.prefab`) chỉ chứa Unity standard components (`Transform`, `MeshFilter`, `MeshRenderer`, `ParticleSystem`) và `AutoReturnToPool`. **CẤM** gắn custom `MonoBehaviour` riêng lẻ lên prop.
2. **Stateless Choreographer & Finite Spin**: Mọi chuyển động/xoay/rung/hạt/fade do `ClearPropBase.AnimatePropSequence()` điều khiển bằng DOTween với góc xoay hữu hạn (`totalDuration = entry + sweep + exit`), **CẤM `.SetLoops(-1)`**.
3. **MPB & Base Helpers**: Fade alpha qua static cached `MaterialPropertyBlock` (không clone material, reset `renderer.SetPropertyBlock(null)` khi trả pool hoặc `alpha >= 0.999f`); dùng helper chung `SetPropAlpha` và `SetPropParticles`.

## 4. View Layer (`GridView`) & An toàn Cross-Clear
* **Humble Dispatcher**: Sở hữu `visualGrid[col, row]`; gán `visualGrid[col, row] = null` ngay khi bắt đầu nổ; đóng gói `List<ClearCellItem>` rồi ủy quyền bằng 1 lệnh `stagger?.Play(...)`. Trong `OnDisable`, dọn `activeClearingBlocks` (kill tween, reset transform, trả pool).
* **Cấm trong View**: Tự viết vòng lặp `for` nổ từng cell, tự ghép particle lẻ, tự tính đường bay prop, hoặc phát flat audio 1 lần cho chuỗi nổ nhiều nhịp.
* **Multi-Line / Cross-Clear**: Cung cấp đủ 8 waypoints cho mỗi đường cắt nhau để prop quét trọn biên, nhưng **GameObject gạch tại giao điểm `(col, row)` chỉ được nổ và trả pool đúng 1 lần**. Mọi prop phải có `AutoReturnToPool`; mọi tween phải gán `.SetTarget(obj)` và `.SetLink(obj, LinkBehaviour.KillOnDisable)`.
