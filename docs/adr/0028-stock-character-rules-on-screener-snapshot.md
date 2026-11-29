# ADR-0028 — Tính chất cổ phiếu là phân loại theo quy tắc trên kho sàng lọc đã có: nhãn trên dòng sàng lọc, ngưỡng beta theo số liệu thật, không gọi thêm nguồn

- **Status:** Accepted (lát C1a: phần backend; giao diện, MCP theo từng mã và gợi ý theo chiến lược là các lát sau)
- **Date:** 2026-11-29
- **Related plan:** FIFO #21 (tính chất cổ phiếu và độ hợp chiến lược), thiết kế đã chốt với root
- **Affected layers:** Application (quy tắc thuần, mô hình sàng lọc) / Api (tham số `characterTags` ở REST và MCP)

## Context

Người dùng muốn biết một mã "thuộc loại gì" (chu kỳ hay phòng thủ, ngân hàng, beta cao hay thấp, quy mô, đắt hay rẻ so ngành) để chọn chiến lược cho hợp, nhưng ứng dụng chỉ có danh sách sàng lọc không có nhãn. Nhãn phải dựa vào số liệu đã có sẵn trong kho sàng lọc (ADR-0020, ADR-0022, ADR-0024), không gọi thêm nguồn cho từng mã (danh sách có khoảng 1.800 dòng), và phải trung tính: là phân loại theo quy tắc kèm quy tắc và số làm căn cứ, không phải khuyến nghị.

## Options Considered

### Option A — Quy tắc thuần trên dòng của kho sàng lọc
- **Pros:** không thêm lời gọi nguồn; kiểm thử được từng ngưỡng; nhãn nào cũng ghi quy tắc và số; lọc danh sách theo nhãn gần như miễn phí.
- **Cons:** chỉ có những gì kho có (nhóm ngành cấp 1 chỉ 11 mã, beta một con số); nhãn thô hơn so với phân tích từng mã.

### Option B — Gọi nguồn từng mã để dựng nhãn tinh (tăng trưởng, cổ tức, chu kỳ theo doanh nghiệp)
- **Pros:** nhãn chính xác hơn.
- **Cons:** cả danh sách phải gọi hàng nghìn lần; không lọc được danh sách; tốn ngân sách gọi nguồn. Để lát sau cho từng mã (nhãn tăng trưởng và cổ tức), không thuộc lát này.

### Option C — Mô hình hoặc điểm số tổng hợp
- **Pros:** gọn một con số.
- **Cons:** là khuyến nghị trá hình, không giải thích được, ngược với nguyên tắc của ứng dụng (không điểm số, không thứ hạng).

## Decision

**Chọn Option A.** Hàm thuần `StockCharacterRules.ForSnapshot(ScreenerRow, IndustryComparison?)` trả `CharacterProfile` (các `CharacterTag` gồm khoá, nhãn, quy tắc và số căn cứ; ghi chú; câu `Basis` nói rõ đây là phân loại theo quy tắc, không phải khuyến nghị). Mỗi dòng đạt (cả danh sách HOSE chưa kiểm chứng) mang `character`; tham số `characterTags` (REST và MCP `screen_stocks`) lọc theo nhãn.

- **Chu kỳ / phòng thủ** chỉ theo NHÓM NGÀNH CẤP 1, ánh xạ gọn sang siêu ngành Morningstar: chu kỳ = 1000 (Nguyên vật liệu); phòng thủ = 4000 (Y tế), 7000 (Tiện ích). Các nhóm lẫn (2000, 3000, 5000, 8000) và nhóm nhạy theo chu kỳ kinh tế khác (0001, 6000, 9000) không có nhãn này. Hai danh sách rời nhau. Không còn ngưỡng beta nào cho Phòng thủ (thiết kế cũ có 0,8, đã bỏ vì danh sách ngành thay thế).
- **Ngân hàng:** nhóm 8301, nhãn riêng, không xếp chu kỳ hay phòng thủ.
- **Quy mô:** nhỏ dưới 5.000 tỷ, lớn từ 30.000 tỷ, còn lại vừa. Ngưỡng cố định của ứng dụng, ghi rõ không phải chuẩn thị trường.
- **Giá trị so ngành:** P/E 4 quý và P/B cùng từ P30 trở xuống trong nhóm ngành cấp 1 (nhóm tài chính chỉ P/B), từ `IndustryComparer`.
- **Beta (hiệu chỉnh bằng số liệu thật ngày 29/11/2026):** 1.827 dòng, 1.604 có beta, chỉ 263 mã có thanh khoản trung bình 10 phiên từ 1 tỷ. Trong 263 mã đó: trung vị 0,76; dưới 0,8 là 53% (140 mã); dưới 0,5 là 27% (72 mã); từ 1,8 trở lên là 5% (14 mã); 18 mã beta âm (thấp nhất -3,18, cao nhất +5,73). Vì vậy: **beta cao: từ 1,8** (không đổi); **beta thấp: trên 0 và dưới 0,5** ("biến động chưa tới một nửa thị trường chung"); **beta không dương không gắn nhãn** mà ghi chú "Beta ≤ 0: không dùng, không đáng tin trên dữ liệu ngày" (không im lặng bỏ, không có chip riêng); **không chặn trên** cho beta cực cao (nhãn đã ghi số); **giữ bỏ beta khi thanh khoản dưới 1 tỷ** (kèm ghi chú).
- **Một hằng, một dấu so sánh:** `StockCharacterRules.HighBeta` (1,8) dùng chung cho nhãn và cờ "beta cao" có sẵn của sàng lọc, cùng toán tử `>=`; trước đó cờ dùng `>` nên beta đúng 1,80 có nhãn mà không có cờ. Không thêm cổng thanh khoản cho cờ cũ trong PR này (đổi hành vi ngoài phạm vi; tầng 1 của sàng lọc đã lọc mã mỏng theo mặc định).
- **Lọc theo nhãn:** ngữ nghĩa VÀ (mã phải có MỌI nhãn đã chọn), nhất quán với `ScreenerRules.Evaluate`; nhãn mâu thuẫn cho danh sách rỗng và lý do loại giải thích điều đó (`character_filter`). Chỉ nhận các nhãn tính từ chính kho sàng lọc; nhãn khác bị từ chối kèm danh sách nhãn hợp lệ.
- **Câu chữ trung tính** được khoá bằng test cấm các từ khuyến nghị (nên, tránh, khuyến nghị, đáng mua, hấp dẫn, rẻ, đắt, bán, mua, tốt, xấu, an toàn, chắc chắn).

Các phương án ngưỡng beta đã cân nhắc và bỏ:
- **Giữ 0,8 kèm ghi chú:** nhãn nhất quán với thiết kế gốc nhưng bật trên một nửa số mã thanh khoản đủ, mất nghĩa "yếu hơn thị trường".
- **Ngưỡng theo phân vị của danh sách (ví dụ P25 và P95):** bền hơn khi nguồn đổi, nhưng phải tính trên toàn kho mỗi lần, một nhãn đổi theo mã khác và khó giải thích cho người dùng ("beta thấp" đổi nghĩa mỗi ngày). Có thể xét lại nếu nguồn beta đổi cách tính.

## Consequences

**Positive:**
- Mọi dòng sàng lọc có tính chất kèm quy tắc và số, tự kiểm được; lọc theo nhãn không tốn lời gọi nguồn.
- Beta thấp có ý nghĩa (khoảng một phần tư mã thanh khoản đủ); beta không dương không còn bị đọc nhầm là "biến động thấp".
- Nhãn và cờ beta cao cùng một ngưỡng và dấu so sánh.

**Negative / Trade-offs:**
- Nhãn thô: chu kỳ và phòng thủ chỉ theo nhóm ngành cấp 1 (11 mã), nhiều mã không có nhãn này dù thực tế có.
- Beta của nguồn có trung vị dưới 1 (0,76) và nhiều mã nhiễu; chỉ 263 mã đủ thanh khoản để tin. Ngưỡng 0,5 và 1,8 dựa trên một mẫu ngày, nên cần xem lại nếu nguồn đổi cách tính.
- Cờ "beta cao" cũ không có cổng thanh khoản trong khi nhãn có: một mã mỏng có thể có cờ mà không có nhãn (chấp nhận trong PR này).
- Nhãn tăng trưởng và cổ tức không có ở lát này (cần gọi nguồn từng mã).

**Follow-ups:**
- Giao diện: chip trên dòng sàng lọc, ô lọc "Tính chất", thẻ ở trang mã và kế hoạch giao dịch.
- MCP `get_valuation_picture` thêm `stockCharacter` theo từng mã (cùng kho và `IndustryComparer`, không gọi nguồn mới).
- Gợi ý theo chiến lược chỉ ở bộ chọn mẫu của kế hoạch giao dịch (lát C2).

## References

- ADR-0020 (sàng lọc), ADR-0022 (bộ đệm theo phiên), ADR-0024 (so ngành, đắt rẻ).
- Phân loại siêu ngành: Morningstar (Cyclical, Defensive, Sensitive).
