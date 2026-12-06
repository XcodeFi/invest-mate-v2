# ADR-0032 — PositionBuilder phát thêm sự kiện lãi/lỗ đã chốt theo từng lệnh bán

- **Status:** Accepted
- **Date:** 2026-12-06
- **Related plan:** `docs/superpowers/plans/2026-12-06-investment-tree-backend.md`
- **Affected layers:** Application

## Context

Cây đầu tư cần đếm "trái ngọt / trái rụng" theo tháng, quý, năm: mỗi lần bán đã chốt lãi hay lỗ, kèm tổng tiền. `PositionBuilder.Build` chỉ trả lãi/lỗ đã chốt cộng dồn theo mã, không biết lần bán nào đóng góp bao nhiêu. Giá vốn bình quân, sự kiện quyền và việc chặn bán vượt đều nằm trong vòng lặp này.

## Options Considered

### Option A — Thêm `BuildWithEvents` vào `PositionBuilder`

- **Pros:** một đường tính giá vốn duy nhất; Σ sự kiện theo mã bằng `AdjustedPosition.RealizedPnL` bằng cấu trúc; `Build` giữ nguyên chữ ký và kết quả.
- **Cons:** hợp đồng của lớp được dùng khắp nơi rộng thêm một kiểu trả về.

### Option B — Dựng lại giá vốn trong một lớp anh em

- **Pros:** không đụng `PositionBuilder`.
- **Cons:** công thức thứ hai (giá vốn, thưởng cổ phiếu, bán vượt) sẽ lệch dần với công thức gốc.

## Decision

**We choose Option A.** `Build` giờ gọi `BuildWithEvents(...).Positions`. Sự kiện gồm `TradeId, PortfolioId, Symbol, Date, RealizedPnL, TradeDate` (`TradeDate` là mốc gốc của lệnh để đổi sang ngày lịch VN); `RealizedPnL` đã trừ phí và thuế, không gồm cổ tức, dùng số lượng bán được sau khi chặn bán vượt (lệnh bán hoàn toàn vượt không phát sự kiện).

## Consequences

**Positive:**

- Bài kiểm tra ghim Σ sự kiện theo mã == `RealizedPnL` (có ca thưởng cổ phiếu và bán vượt).

**Negative / Trade-offs:**

- Một lệnh bán bị chặn một phần vẫn trừ đủ phí và thuế (đúng như `Build` vẫn làm).

**Follow-ups:**

- Trang Vị thế/Review có thể dùng lại sự kiện nếu cần danh sách lệnh bán.

## References

- Spec: `docs/superpowers/specs/2026-12-06-investment-tree-design.md`
