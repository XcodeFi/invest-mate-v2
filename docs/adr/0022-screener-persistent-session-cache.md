# ADR-0022 — Bộ đệm sàng lọc: lưu bền ở Mongo và hạn theo phiên giao dịch

- **Status:** Accepted
- **Date:** 2026-11-28
- **Related plan:** `group_indication-screener-cache-design.md`
- **Affected layers:** Application (interface) / Infrastructure / Api (DI)

## Context

Bộ sàng lọc (ADR-0020) lấy cả thị trường một lần (~1.800 dòng, nhiều trang) rồi lọc trong bộ nhớ, đệm 6 giờ lăn, chỉ ở RAM. Cloud Run chạy `--min-instances=0 --max-instances=10`: mỗi lần khởi động nguội hoặc nhân bản instance lại lấy lại cả thị trường. 6 giờ lăn cũng không bám phiên giao dịch. Người dùng chọn "theo phiên".

## Options Considered

### Option A — Giữ RAM, chỉnh TTL
- **Pros:** không đụng hạ tầng.
- **Cons:** không giải quyết khởi động nguội và nhiều instance.

### Option B — RAM, rồi Mongo, rồi nguồn; hạn theo phiên (UTC+7)
- **Pros:** instance mới không gọi nguồn khi bản đã lưu còn tươi; số lần gọi nguồn bám phiên giao dịch.
- **Cons:** thêm một collection; đua giữa các instance (chấp nhận, tối đa vài lần lấy trùng).

## Decision

**Chọn Option B.**
- Collection `screener_snapshots`, hai bản ghi `universe` và `hose`, POCO PascalCase (`ScreenerSnapshotStore`), ghi đè bằng upsert. Kích thước ~0,5 MB cho 2.000 dòng (test khoá dưới 4 MB).
- Độ tươi (`ScreenerSession`, hàm thuần, UTC+7 cố định, không dùng `FindSystemTimeZoneById`): trong phiên (09:00 đến 15:30, thứ Hai đến thứ Sáu) tươi khi tuổi dưới `InSessionTtlMinutes` (60); từ 15:30 tươi khi bản được lấy từ 15:30 trở đi (một bản chốt, dùng đến 09:00 phiên sau); trước 09:00 và cuối tuần tươi khi bản được lấy từ 15:30 của ngày giao dịch trước. Khoảng 15:00–15:30 vẫn dùng TTL trong phiên vì dữ liệu còn chốt.
- Bản cũ chỉ phục vụ khi làm mới lỗi, nếu `AsOf` không cũ hơn `min(now − 48 giờ, 09:00 ngày giao dịch trước)` (thứ Hai dùng được bản thứ Sáu; Tết thì cận 48 giờ).
- Nạp từ Mongo một lần mỗi instance, trong khoá, TRƯỚC khi quyết định lấy và TRƯỚC cổng chất lượng (để so số dòng với bản tốt đã lưu). Chỉ ghi sau khi qua cổng chất lượng. Mongo lỗi: ghi cảnh báo, đi tiếp.
- Danh sách HOSE: cũng lưu bền, nhưng TTL phẳng 6 giờ (không gắn phiên).
- Không đổi hợp đồng API/MCP; `screen_stocks` dùng cùng dịch vụ.

## Consequences

**Positive:** khởi động nguội không gọi nguồn khi bản đã lưu còn tươi; số lần gọi nguồn bám phiên; sàng lọc không hỏng vì Mongo.

**Negative / trade-offs:** ngày lễ không mô hình hoá (chỉ làm lấy lại tối đa mỗi giờ); trong phiên có thể lấy lại dữ liệu không đổi (nếu nguồn chỉ cập nhật cuối ngày, đặt `InSessionTtlMinutes` lớn bằng cấu hình, không cần đổi mã); đua giữa các instance chấp nhận.
