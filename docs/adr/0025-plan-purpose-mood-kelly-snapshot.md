# ADR-0025 — Kế hoạch: Purpose/Hypothesis và ảnh chụp MoodAtReady, KellyAtLock khoá ở lần khớp đầu

- **Status:** Accepted
- **Date:** 2026-11-29
- **Related plan:** `group_indication-ev-1r-kelly-design.md` (FIFO #23, P1a, Revision 2)
- **Affected layers:** Domain / Application / Api (REST, MCP) / Frontend

## Context

Đề xuất "EV Gate, 1R, Half-Kelly là ba bộ lọc nối tiếp" phần lớn đã có (cổng EV, 1R khoá, Kelly với cận Wilson). Chỗ còn thiếu là khép vòng: tách lệnh thử nghiệm khỏi lệnh cốt lõi, và biết bối cảnh LÚC VÀO LỆNH (tâm trạng, gợi ý cỡ vị thế) để sau này quy lỗ theo nguyên nhân (chọn kèo, kỷ luật, định cỡ). Bối cảnh chụp sau khi biết kết quả thì vô nghĩa, nên phải khoá cùng lúc với ước lượng và 1R ở lần khớp đầu. Bước này (P1a) chỉ lưu trường; báo cáo ở các bước sau.

## Options Considered

### Option A — Tính lại khi review (hậu kiến)
- **Cons:** Kelly và tâm trạng "lúc đó" không tính lại đúng được; dễ thành tự biện minh.

### Option B — Chụp và khoá ở lần khớp đầu, nhúng trong TradePlan
- **Pros:** cùng cơ chế với `Estimate`/`InitialRisk` (đã quen), bất biến, kế hoạch cũ đọc ra null.
- **Cons:** thêm trường vào tài liệu; handler phải đưa bối cảnh vào trước khi khoá (domain không tự đọc được nguồn).

## Decision

**Chọn Option B.**
- Trường mới (nhúng trong `trade_plans`, PascalCase, tài liệu cũ không có thì mặc định/null, không cần migration): `Purpose` {Core, Experiment} (mặc định Core), `Hypothesis` (Experiment: bắt buộc, 10 đến 300 ký tự), `MoodAtReady` (`MoodState?`), `KellyAtLock` {`N`, `SuggestionFraction?`, `WilsonLowerBound`} (null khi dưới 20 lệnh thắng/thua), `SnapshotLockedAt`.
- `SetPurpose` được phép tới khi `SnapshotLockedAt` có giá trị; `CaptureMoodAtReady`/`CaptureKellyAtLock` bỏ qua (không ném) sau khi khoá. Khoá nằm trong `LockEstimateAndRecordGate`, tức cùng chỗ khoá `Estimate` và `InitialRisk` ở `MarkInProgress` và `ExecuteLot` đầu tiên. Restore về Nháp xoá mood/Kelly/khoá, giữ Purpose/Hypothesis.
- `PlanSnapshotCapture` (Application) chụp trước mọi đường có thể khớp lệnh đầu: mood từ `MoodCheckIn` theo ngày VN (không hỏi thêm; chụp lúc chốt Sẵn sàng, không ghi đè lúc khớp), Kelly từ `GetKellyFromHistory` theo chiến lược của kế hoạch. Lỗi nguồn thì null và KHÔNG chặn việc ghi lại lệnh đã khớp.
- Experiment đã khoá TRƯỚC lần khớp bị loại khỏi đầu vào Kelly (`IsExcludedFromKellyInput`, cờ `ExcludeLockedExperiments` của `GetStrategyExpectancy` do `GetKellyFromHistory` đặt); thống kê kỳ vọng R vẫn gồm mọi lệnh. Kế hoạch chưa khoá hoặc cũ không bao giờ bị loại.
- Hợp đồng: `purpose`/`hypothesis` thêm vào Create/Update/UpdateStatus (REST và MCP, tuỳ chọn); gửi lại đúng giá trị cũ trên kế hoạch đã khoá là no-op, khác đi là 400. DTO đọc (REST và MCP) thêm `purpose`, `hypothesis`, `moodAtReady`, `kellyAtLock`, `snapshotLockedAt` (test allow-list tên trường).
- UI tối thiểu: ô Mục đích và Giả thuyết ở form kế hoạch, khoá sau lần khớp đầu.

## Consequences

**Positive:** nền dữ liệu cho báo cáo "R theo nguyên nhân" mà không phải đoán lại sau; lệnh thử nghiệm không làm nhiễu gợi ý cỡ vị thế; kế hoạch cũ không đổi.

**Negative / trade-offs:** Kelly chụp một lần nên có thể cũ so với lúc khớp muộn (kế hoạch Sẵn sàng lâu mới khớp: chụp lúc khớp đầu nên vẫn là lúc khoá); kế hoạch cũ không có dữ liệu nên báo cáo sau này phải ghi "không có dữ liệu định cỡ lúc vào" thay vì tính hậu kiến; mỗi lần khớp đầu thêm 2 truy vấn nhẹ (mood theo khoá, thống kê R).

**Việc sau:** P1b tách thống kê theo trạng thái cổng EV; P1c báo cáo R theo nguyên nhân (thứ tự ưu tiên ghim) và MCP; P2 các lời nhắc; P3 vệ sinh đầu vào.
