# ADR-0026 — Cảnh báo của người dùng được đánh giá trong job giá: bắn một lần, chống giá cũ, điều chỉnh quyền

- **Status:** Accepted
- **Date:** 2026-11-29
- **Related plan:** `group_indication-alerts-design.md` (FIFO #25, PR-A, Revision 2)
- **Affected layers:** Domain / Application / Infrastructure / Api (MCP) / Frontend

## Context

Người dùng tạo cảnh báo ("HHV vượt 12.5", trạng thái Active, kênh Trong app) nhưng không bao giờ thấy nó bắn. `EvaluateRulesAsync` không có nơi nào gọi, nên mọi quy tắc đều im lặng. Cloud Run bản miễn phí chỉ có hai job tự chạy mỗi ngày nên không thể là động cơ cảnh báo thời gian thực, và ứng dụng phải nói rõ điều đó. Giá lưu là một dòng mỗi ngày (job giá lưu theo mã và ngày) và truy vấn "mới nhất" không kiểm tuổi; job giá chỉ lấy mã từ giao dịch. Cắt lỗ/chốt lời của vị thế đã được job giá kích hoạt (có điều chỉnh quyền), kịch bản playbook cũng ghi lịch sử, nên KHÔNG xây động cơ thứ ba cho các thứ đó.

## Options Considered

### Option A — Bộ lập lịch riêng chạy dày trong phiên
- **Cons:** không có hạ tầng (hai job mỗi ngày), nguồn giá cũng chỉ trễ theo ngày.

### Option B — Đánh giá trong chính job giá, ngay sau khi lưu giá
- **Pros:** không thêm hạ tầng; giá vừa lưu; cùng đường với cắt lỗ/chốt lời.
- **Cons:** chỉ kiểm tra vài lần mỗi ngày (phải nói rõ với người dùng).

## Decision

**Chọn Option B.**
- `PriceSnapshotJobService` lấy giá cho mã giao dịch + mã quy tắc giá còn lên đạn + mã kế hoạch Sẵn sàng/Đang chạy (`ITradePlanRepository.GetOpenForPricesAsync`), rồi gọi `IAlertRuleRunner` ngay sau khi lưu giá, cô lập lỗi, hạn 60 giây.
- `AlertRule` thêm `IsArmed` (bắn một lần, `Rearm()`; đổi ngưỡng/điều kiện tự lên đạn lại), `ThresholdSetAt`, `LastCheckedAt`, `LastCheckNote`. Tài liệu cũ không có trường nào: lên đạn, chưa kiểm tra, không cần migration. Email chuẩn hoá thành InApp.
- Chống giá cũ: giá phải thuộc phiên gần nhất đã kết thúc (`VietnamDate.LastCompletedSessionDate`: thứ Hai đến thứ Sáu, từ 15:30 giờ VN; ngày lễ chưa mô hình hoá), nếu không thì `stale` và không bắn.
- Điều chỉnh ngưỡng bằng `CorporateActionAdjuster` từ `ThresholdSetAt`, chỉ với sự kiện của các danh mục của chính chủ quy tắc, cùng mã, bỏ trùng; chặn trên là hôm nay.
- Giành quyền bắn TRƯỚC: tắt đạn bằng một lệnh ghi có điều kiện (`TryApplyEvaluationAsync`, $set trên bộ lọc Id + ngưỡng + điều kiện + còn lên đạn + còn bật, chưa xoá), CHỈ khi giành được mới ghi `AlertHistory` (đúng chủ quy tắc); không khớp (người dùng sửa hay đặt lại giữa lúc job chạy) thì bỏ qua và lần chạy sau đánh giá trạng thái mới, nên không ghi đè chỉnh sửa của người dùng và không bắn hai lần. Ghi lịch sử lỗi sau khi đã tắt đạn thì trả đạn lại (có điều kiện). Phần bộ lọc Mongo là mã dán, không có test đơn vị. Nội dung có "Giá cập nhật lúc job dd/MM HH:mm". Nhãn giao diện "Đang theo dõi — kiểm tra mỗi lần job giá chạy" và dòng giải thích không phải thời gian thực.
- Không Telegram, không liên kết kế hoạch, không đánh giá khi mở app (PR sau hoặc bỏ).

## Consequences

**Positive:** cảnh báo của người dùng thật sự bắn, đúng một lần, không bắn bằng giá cũ, không báo nhầm sau ngày giao dịch không hưởng quyền; không thêm hạ tầng.

**Negative / trade-offs:** độ trễ bằng chu kỳ job (vài lần mỗi ngày); ngày lễ chưa mô hình hoá nên có thể ghi "chưa có giá mới" vào ngày lễ; kiểm tra tuần tự theo người dùng trong một lượt job (hạn 60 giây, lỗi một người không ảnh hưởng người khác).

**Việc sau:** PR-B (một dòng thời gian gộp cắt lỗ/playbook/quy tắc, chuông chưa đọc), PR-C (Telegram qua Bot API, chỉ chủ cấu hình), PR-D (khối sao chép mức giá cho 24hmoney).
