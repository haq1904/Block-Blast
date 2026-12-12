# Block Blast - DOTween Management Guidelines

1. **Bắt buộc DOTween (Cấm Coroutine)**: Mọi hoạt ảnh View, Game Juice và UI bắt buộc dùng DOTween (`Tween`/`Sequence`). **CẤM** dùng Unity Coroutine cho animation trừ khi được user duyệt ngoại lệ tường minh.
2. **Kill trước khi tạo mới**: Luôn gọi `target.DOKill()` (hoặc `tween?.Kill()`) trước khi khởi tạo tween mới trên cùng target.
3. **Gắn vòng đời GameObject**: Mọi tween bắt buộc gắn `.SetLink(gameObject, LinkBehaviour.KillOnDisable)` (hoặc `KillOnDestroy`) để tránh `MissingReferenceException`.
4. **Bắt buộc `.SetTarget` cho `Sequence`**: `DOTween.Sequence()` mặc định có `target == null` nên `target.DOKill()` sẽ bỏ sót lớp bọc Sequence. Luôn viết đủ cặp:
   ```csharp
   Sequence seq = DOTween.Sequence();
   seq.SetTarget(target);
   seq.SetLink(target.gameObject, LinkBehaviour.KillOnDisable);
   ```
5. **An toàn Object Pool & Reset Transform**: Khi trả object về `IPoolService` hoặc hủy preview, bắt buộc `target.DOKill()` và khôi phục ngay `localScale`, `position`, `rotation` về giá trị chuẩn; cấm để tween chạy ngầm trên object đã disable/trong pool.
6. **Stateless ScriptableObjects**: `ScriptableObject` cấm lưu tham chiếu `Tween`, `Transform` hoặc dictionary trạng thái runtime trong instance fields.
7. **Kiểm soát Loop & `Update()`**: Tween `.SetLoops(-1)` phải được giữ tham chiếu và kill ngay khi kết thúc trạng thái kích hoạt. Cấm tạo mới tween liên tục trong `Update()` mà không kiểm tra `DOTween.IsTweening(target)` hoặc cache biến `Tween`.
