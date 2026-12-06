# ADR-0030 — Bài học: danh mục nhúng trong bản dựng, tiến độ lưu trên máy chủ theo tài khoản, chuỗi ngày tính khi đọc

- **Status:** Accepted (lát PR-1: phần backend; giao diện người học là PR-2)
- **Date:** 2026-12-05
- **Related plan:** FIFO #29 (Bài học), thiết kế đã chốt với root (Rev 2: L1–L7)
- **Affected layers:** Domain (entity `LessonProgress`) / Application (danh mục, truy vấn, lệnh, chuỗi ngày) / Infrastructure (nạp danh mục, kho `lesson_progress`) / Api (REST `/api/v1/lessons`, MCP `get_learning_progress`)

## Context

Chủ sở hữu muốn ứng dụng dạy cả cách dùng ứng dụng lẫn khái niệm đầu tư (R, cắt lỗ, cỡ vị thế, EV, Kelly, kịch bản), theo từng bài ngắn có câu hỏi, có tiến độ và chuỗi ngày, KHÔNG có lời nhắc. Phải quyết định: nội dung bài nằm ở đâu (giao diện hay backend), tiến độ lưu ở đâu, chuỗi ngày tính thế nào, và trợ lý (MCP) đọc được gì. Mọi con số và công thức trong bài khái niệm phải khớp mã của ứng dụng.

## Options Considered

### Option A — Danh mục JSON nhúng trong Infrastructure, một singleton `ILessonCatalog`; tiến độ trong Mongo
- **Pros:** một nguồn cho giao diện và trợ lý (MCP đọc cùng danh mục); số câu hỏi của bài do máy chủ biết nên kiểm được `firstTryCorrect`; kiểm thử được cấu trúc danh mục ở phía .NET (mã chủ đề trợ giúp thật, route thật, đáp án trong khoảng, tiếng Việt có dấu); tiến độ theo tài khoản, qua thiết bị.
- **Cons:** đổi nội dung bài là một lần triển khai.

### Option B — Nội dung trong frontend (TypeScript hoặc Markdown), chỉ tiến độ ở backend
- **Pros:** đổi nội dung không cần triển khai backend; gần với tài liệu trợ giúp hiện có.
- **Cons:** MCP không đọc được nội dung/tiêu đề bài; máy chủ không biết số câu hỏi nên không kiểm được tham số hoàn thành; hai nơi giữ mã bài.

### Option C — Nạp danh mục vào Mongo (như mẫu chiến lược)
- **Pros:** sửa nội dung không cần triển khai.
- **Cons:** thêm bước seed, thêm trạng thái có thể lệch bản dựng, mà nội dung bài đổi cùng đợt với mã (ví dụ công thức đổi thì bài phải đổi cùng lúc); không có người dùng quản trị nội dung nào cần sửa nóng.

## Decision

**Chọn Option A.**

- **Danh mục:** tệp nhúng `Lessons/lessons.vi.json` trong Infrastructure, nạp MỘT lần (singleton `ILessonCatalog`), tái dùng bộ đọc tài nguyên nhúng của dữ liệu mẫu (nay là `EmbeddedJson.Load`, không thêm bộ nạp phản chiếu mới). Không seed vào Mongo. Hỏng tệp thì nổ lúc khởi động. Lưu ý kỹ thuật: tên tệp có đuôi `.vi` bị MSBuild hiểu là mã văn hoá và tạo tài nguyên vệ tinh, nên `EmbeddedResource` đặt `WithCulture="false"`.
- **Bài** = `{ id, topicId (mã chủ đề trợ giúp = tên tệp trong assets/docs), kind (app|concept), order, title, minutes, steps[] }`; bước = `read {markdown}` | `quiz {question, options 2–4, answerIndex, explain}` | `try {tourId, route}`.
- **Tiến độ:** collection `lesson_progress` (trường PascalCase `UserId, LessonId, CompletedAt (UTC), FirstTryCorrect, QuizCount, Attempts`), unique index `(UserId, LessonId)`. Ghi bằng **upsert nguyên tử**: `$setOnInsert` cho mọi trường lần đầu và `$inc Attempts` mọi lần, KHÔNG có `$set`. Hai POST đồng thời không thể đâm unique index, và hoàn thành lại giữ nguyên `CompletedAt`/`FirstTryCorrect`/`QuizCount` của lần đầu (làm lại bài cũ không kéo chuỗi ngày sang hôm nay).
- **API:** `GET /api/v1/lessons` (danh mục + tiến độ người gọi + chuỗi ngày + bài tiếp theo = `order` thấp nhất chưa xong) và `POST /api/v1/lessons/{id}/complete {firstTryCorrect}`. Số câu hỏi lấy từ danh mục (không từ client); `firstTryCorrect` ngoài 0..số câu là 400; mã bài lạ là 404; `UserId` chỉ lấy từ token. `firstTryCorrect` là con số người dùng tự báo: nó là thông tin cho chính họ, không phải bằng chứng hay điểm số.
- **Chuỗi ngày:** số ngày lịch Việt Nam (UTC+7, `VietnamDate`) liên tiếp có ít nhất một lần hoàn thành LẦN ĐẦU của một bài, kết thúc hôm nay hoặc hôm qua; tính khi đọc, không lưu, đồng hồ tiêm qua `TimeProvider` để kiểm thử qua nửa đêm VN và khoảng trống. Không có lời nhắc.
- **MCP `get_learning_progress`** (chỉ đọc, tham số `topicId` tuỳ chọn sau `ct` với `= null`): đã xong/tổng theo chủ đề, chuỗi ngày, bài tiếp theo (tên + mã). Không có công cụ ghi vì hoàn thành bài cần người dùng trả lời trong giao diện (đưa vào danh sách loại trừ của rà soát #27).
- **Hình dạng ở lớp Application:** kho trả `LessonProgressRecord` (record) thay vì entity Mongo, để handler không phụ thuộc kiểu có setter riêng của driver.

## Consequences

**Positive:**
- Một nguồn danh mục cho giao diện và trợ lý; kiểm thử cấu trúc và tiếng Việt có dấu chạy ở CI cùng bộ .NET.
- Ghi tiến độ idempotent, an toàn khi bấm hai lần hoặc hai tab.
- Chuỗi ngày không cần job hay trường phụ; đúng ở biên nửa đêm giờ VN.

**Negative / Trade-offs:**
- Đổi nội dung bài = một lần triển khai (chấp nhận: nội dung đổi cùng đợt với công thức trong mã).
- Phần glue Mongo (`RecordCompletionAsync`) không dựng được trong test đơn vị: hình dạng bộ lọc và cập nhật được khoá bằng test render BSON (chỉ `$setOnInsert` + `$inc`, luôn kèm `UserId`). Index unique `(UserId, LessonId)` (`UniqueIndexModel`) và tuỳ chọn upsert (`CompletionOptions`: `IsUpsert`, `ReturnDocument.After`) được tách thành hàm tĩnh để test khoá được. Hành vi upsert thật trên Mongo vẫn chưa có test tích hợp.
- Bài tiến độ của bài đã gỡ khỏi danh mục bị bỏ qua khi đếm "đã xong" nhưng vẫn tính vào chuỗi ngày (đó là những lần học thật).
- Bước `try` tham chiếu `tourId` của tour trang (FIFO #28); tour chưa có thì giao diện chỉ hiện đường dẫn tới trang.

**Follow-ups:**
- PR-2: giao diện (mục "Bài học" ở /help, trình phát `/help/lessons/:lessonId`, bước làm thử qua `TourService`, cập nhật chủ đề trợ giúp).

## References

- ADR-0013 (tâm trạng, ngày lịch VN và `VietnamDate`); FIFO #23 (khoá 1R, ảnh chụp ước lượng); nguồn của từng con số trong bài được trích dẫn theo `tệp:dòng` trong mô tả PR.
