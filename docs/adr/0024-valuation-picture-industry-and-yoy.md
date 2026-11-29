# ADR-0024 — Bức tranh đắt/rẻ: so nhóm ngành cấp 1 từ kho sàng lọc và tăng trưởng LNST so cùng kỳ, chỉ số đo không kết luận

- **Status:** Accepted
- **Date:** 2026-11-29
- **Related plan:** `group_indication-valuation-compare-design.md` (V1, Revision 2)
- **Affected layers:** Application / Infrastructure / Api (REST, MCP) / Frontend

## Context

Người dùng muốn thấy một mã đang đắt hay rẻ so với chính nó trước đây và so với ngành. Đo thực tế (29/11/2026): nguồn không có lịch sử EPS, số cổ phiếu, P/E hay vốn hoá; chỉ có P/E, P/B, ROE, vốn hoá HIỆN TẠI trong kho sàng lọc (1.827 mã) và báo cáo kết quả kinh doanh 8 quý (LNST, doanh thu) qua 24hmoney. `icb_group` chỉ có 11 mã cấp 1; pe4Q/pb4Q/roe bằng 0 ở hàng trăm mã (là "chưa có số").

## Options Considered

### Option A — Điểm "rẻ/đắt" hoặc kết luận
- **Cons:** không có số nào được hiệu chỉnh; dễ đọc như lời khuyên.

### Option B — Chỉ số đo: vị trí trong nhóm ngành cấp 1 + tăng trưởng so cùng kỳ, câu ghép từ sự kiện
- **Pros:** trung thực với dữ liệu; kiểm lại được; không tốn lệnh gọi cho phần so ngành.
- **Cons:** thô (nhóm cấp 1); không so được với chính mã một năm trước (không có nguồn).

## Decision

**Chọn Option B.**
- So ngành tính từ kho sàng lọc ĐANG có trong bộ nhớ (không thêm lệnh gọi): nhóm so sánh = đúng mã như nguồn trả, không gộp; cần ≥ 5 mã dùng được SAU khi loại, nếu không thì "nhóm ngành quá ít mã để so". P/E 4 quý chỉ trong (0, 100]; 0 từ nguồn ở pe4Q/pb4Q/roe là chưa có dữ liệu (vắng mặt, không vào tập); âm là lỗ. Không trộn P/E TTM. Trung vị, P25, P75 (nội suy tuyến tính), vị trí = hạng giữa 0–100 trên cùng tập đã lọc, hạng vốn hoá trong cả nhóm. Mã 8xxx dẫn bằng P/B; ngân hàng (8301) so riêng.
- Tăng trưởng (chỉ view=2): LNST và doanh thu, quý gần nhất so cùng quý năm trước (ghép theo năm, quý), 4 quý so 4 quý trước (cần đủ 8 quý liên tiếp, thiếu một quý là không có tổng, không điền 0). Cơ sở ≤ 0 hoặc ≤ 0,5 tỷ: không tính %, chỉ chênh tuyệt đối; |%| > 300 gắn "biến động rất lớn". Không có ROE ước tính của năm trước, không dùng view=1 (để sau).
- Số liệu quý: GET trơn view=2 cho đúng một mã khi được hỏi, lưu ở collection `symbol_income_quarters`; chỉ lấy lại khi bản lưu thiếu quý đến hạn công bố (+45 ngày) và kiểm tra tối đa mỗi 7 ngày (nguồn chậm một quý không được gây lặp lại); chỉ gọi cho mã có trong kho sàng lọc (ngoài kho: không gọi nguồn, chỉ phục vụ số liệu đã lưu nếu có; thông báo "không có trong dữ liệu sàng lọc"); bộ nhớ ÂM bền ở cùng collection (bản ghi `Outcome` = `failed` | `empty`, không có quý, chỉ `CheckedAt`): nguồn lỗi hoặc khác 200 thì 1 giờ không thử lại, trả rỗng thì 24 giờ, kể cả khi chưa có bản lưu nào (nếu không thì mỗi lần xem là một lệnh gọi); có số liệu cũ thì vẫn phục vụ và không bị xoá; không toả ra cả danh sách.
- Câu tóm tắt chỉ ghép sự kiện đo được; không điểm số, kết luận, khuyến nghị hay từ nối nguyên nhân; test cấm từ trên mọi chữ sinh ra; test allow-list tên thuộc tính của DTO.
- Nhãn: luôn "nhóm ngành cấp 1" kèm câu cố định "So sánh thô theo nhóm ngành cấp 1; chưa có ngành chi tiết." ở thẻ, bảng sàng lọc và mô tả MCP.
- Hợp đồng: `GET /market/{symbol}/valuation`, MCP `get_valuation_picture` (chỉ đọc), `passed[].industry` + `industryNote` ở `screen_stocks` / `GET screener` (cộng thêm, không đổi trường cũ).

## Consequences

**Positive:** không thêm lệnh gọi cho phần so ngành; không bịa số lịch sử; MCP và giao diện cùng nguồn.

**Negative / trade-offs:** so sánh thô (11 nhóm; nhóm 2000 có ~689 mã); không có P/E hay vốn hoá một năm trước; khoá hàng báo cáo khác nhau theo loại (LNST isa20 hoặc isa22; doanh thu isa3 hoặc total_revenue của ngân hàng, đã ghim bằng bản chụp FPT, VCB, SSI) và nhãn doanh thu lấy đúng tên nguồn; bảo hiểm và phần còn lại của nhóm 8000 chưa kiểm chứng nên là "chưa có dữ liệu"; nguồn có thể chậm một quý.

**Việc sau:** tên nhóm ngành từ FIFO #19 (đưa vào thẻ qua `groupName`); khoá hàng báo cáo của bảo hiểm và các công ty tài chính khác; ROE năm trước nếu có nguồn.
