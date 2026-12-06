# ADR-0029 — Tour hướng dẫn từng trang dùng driver.js sau một lớp TourService

- **Status:** Accepted
- **Date:** 2026-12-05
- **Related plan:** FIFO #28 (tour theo trang)
- **Affected layers:** Frontend

## Context

Một tính năng chỉ có giá trị khi người dùng hiểu nó làm gì và dùng thế nào. Các trang nhiều khu vực (Kế hoạch giao dịch có hơn mười khối) cần một hướng dẫn xem được ngay trên trang. Quyết định của chủ sản phẩm: tour chỉ mở từ nút "Hướng dẫn" ở chính trang, không bao giờ tự bật; không nhắc nhở, không thông báo. Cần một công cụ tô sáng phần tử kèm khung giải thích, chạy được ở chế độ tối, màn 400px và bàn phím (Esc).

## Options Considered

### Option A — Tự viết lớp phủ và khung giải thích

- **Pros:** không thêm phụ thuộc.
- **Cons:** tự lo định vị, cuộn, đổi cỡ, tiêu điểm bàn phím, trợ năng; nhiều mã dễ lỗi cho một tính năng phụ.

### Option B — driver.js (MIT) đặt sau `TourService`

- **Pros:** nhỏ (khoảng 5 KB gz), không phụ thuộc phụ, đã xử lý định vị/cuộn/Esc; chỉ một tệp (`core/services/tour.service.ts`) biết tới nó nên thay thế rẻ.
- **Cons:** thêm một phụ thuộc runtime; CSS của nó là toàn cục nên phải chỉnh cho chế độ tối và cỡ nút.

## Decision

**Chọn Option B**, ghim đúng phiên bản `driver.js@1.14.0` (giấy phép MIT, xuất bản 2026-11-13), không dùng dải phiên bản. Chỉ `TourService` (qua token `TOUR_DRIVER`) import thư viện. CSS của thư viện nằm trong `angular.json` `styles` (toàn cục, không vào component vì ngân sách `anyComponentStyle` 4 KB), cùng `src/styles/tour.css` (cỡ nút ≥ 44px, màu nút đóng) và các luật `html.dark .driver-popover*` ở cuối `dark-theme.css` chỉ dùng biến `--dm-*`.

Mỏ neo là hằng số (`TOUR_ANCHORS`) gắn bằng `[attr.data-tour]`, không dùng class hay id. `tour-config.spec.ts` đọc mã nguồn mỗi trang và đỏ khi một mỏ neo của tour không còn được gắn. Lúc chạy, bước mất mỏ neo hoặc đang ẩn bị bỏ qua (cảnh báo một lần); không còn bước nào thì báo "Trang chưa sẵn sàng".

## Consequences

**Positive:**

- Mỗi trang thêm tour bằng cách thêm hằng số, một mục trong `TOURS` và một thuộc tính trong mẫu; chốt chặn bắt được mỏ neo bị xoá.
- Tour không tự bật nên không làm phiền người đã quen.

**Negative / Trade-offs:**

- Thêm một phụ thuộc; nâng phiên bản phải xem lại CSS ghi đè.
- **Lệch so với thiết kế ban đầu (`?raw`):** thiết kế đề xuất `import ... ?raw` để đọc mã nguồn trang trong spec, nhưng Karma ở đây chạy bằng webpack (`build-angular:karma`) nên không có `?raw`. Thay bằng một glob `assets` trong target `test` của `angular.json` phục vụ `src/app/features/**/*.component.ts` ở `/tour-sources` và spec `fetch()` chúng, cùng cơ chế `/theme-fixtures` đã dùng cho `favicon.spec` và `dark-theme-contrast.spec`. Glob chỉ nằm ở target `test`, không bao giờ ở `build`, nên mã nguồn không vào bản phát hành. Spec đỏ ngay khi fetch lỗi hoặc tệp rỗng.
- Tour là giao diện thuần: không có công cụ MCP (agent không cần và không thể "bấm hướng dẫn").

**Follow-ups:**

- PR-2: tour cho trang rủi ro, sàng lọc, thói quen hằng ngày.
- Bài học (FIFO #29) có bước "Làm thử trên trang" gọi `TourService.start`.
