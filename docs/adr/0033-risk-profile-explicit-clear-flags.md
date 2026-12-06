# ADR-0033 — Bỏ giới hạn tuỳ chọn của hồ sơ rủi ro bằng cờ xóa tường minh

- **Status:** Accepted
- **Date:** 2026-12-06
- **Related plan:** `C:\Users\a\.claude\handoffs\group_indication-fifo35-plan.md` (ruling R2)
- **Affected layers:** Domain / Application / Frontend

## Context

`SetRiskProfileCommand` là lệnh ghi một phần: trường để `null` nghĩa là "giữ nguyên". Hai giới hạn tuỳ chọn — `MaxDailyTrades` (số lệnh/ngày) và `DailyLossLimitPercent` (lỗ/ngày) — mặc định `null` = "không giới hạn". Hệ quả: một khi đã đặt, không có cách nào đưa về "không giới hạn", vì `null` bị hiểu là giữ nguyên. Ô nhập ghi "Không giới hạn" nhưng xóa trống rồi lưu không làm gì.

## Options Considered

### Option A — Hai cờ bool `ClearMaxDailyTrades`, `ClearDailyLossLimit`
- **Pros:** Tương thích ngược (thiếu cờ = hành vi cũ, client MCP/agent cũ không đổi); không đổi kiểu trường; ý định hiện rõ trong payload.
- **Cons:** Thêm hai trường; cần luật "giá trị + cờ không đi cùng".

### Option B — Dùng giá trị sentinel (0 hoặc -1 = không giới hạn)
- **Pros:** Không thêm trường.
- **Cons:** Số magic dễ rò vào tính toán ngân sách rủi ro (0 lệnh/ngày = khóa luôn), mơ hồ với giá trị hợp lệ.

### Option C — Đổi sang PATCH ba trạng thái (thiếu / null / giá trị)
- **Pros:** Chuẩn JSON merge-patch.
- **Cons:** System.Text.Json không phân biệt thiếu và null mặc định; phải viết converter cho một hồ sơ nhỏ.

## Decision

Option A. `RiskProfile.Update`: `if (clear) X = null; else if (HasValue) X = v` (cờ thắng). Validator `SetRiskProfileCommandValidator` từ chối giá trị cùng cờ xóa của nó (400). Form hồ sơ rủi ro luôn nạp giá trị hiện có, nên ô trống khi lưu = gửi cờ xóa.

Tool MCP `set_risk_profile` chưa tồn tại (`RiskController.SetRiskProfile` vẫn `Pending` ở lát W6-misc-writes trong `McpParityTests`); hai cờ này được ghi vào hợp đồng của lát đó khi tool được làm.

## Consequences

- Tích cực: có đường bỏ giới hạn; không phá client cũ.
- Đánh đổi: hai trường thêm vào hợp đồng REST; mọi client mới phải gửi cờ để xóa.
- Việc theo sau: tool MCP `set_risk_profile` (W6) phải nhận hai cờ, schema tuỳ chọn đặt sau `ct` với `= null`.
