# Sàng lọc cổ phiếu

## Trang này làm gì

Giữa hàng trăm mã trên sàn, trang **Sàng lọc cổ phiếu** (mở từ trang Dữ liệu Thị trường, hoặc chip **Danh sách lọc (không xếp hạng)** ở Bảng giá nhanh) quét toàn thị trường theo tiêu chí và cho ra danh sách các mã **thoả tiêu chí**.

> **Đây là danh sách lọc theo tiêu chí, không phải khuyến nghị mua.** Không có điểm số, không có thứ hạng "tiềm năng nhất". Danh sách xếp theo bảng chữ cái; bạn tự bấm vào tiêu đề cột để sắp theo thanh khoản, vốn hoá, ROE, P/E hay sức mạnh 3 tháng.

## Ba tầng lọc

**Tầng 1 — loại bỏ** (mã bị loại ghi rõ lý do đầu tiên không đạt):

| Luật | Mặc định |
|---|---|
| Thuộc diện đặc biệt của HOSE (cảnh báo, kiểm soát, hạn chế giao dịch, tạm ngừng, đình chỉ) | loại, kèm tên danh sách và lý do HOSE nêu |
| HOSE đã công bố hủy niêm yết (năm nay hoặc năm sau) | loại |
| Thanh khoản: giá trị giao dịch bình quân 10 phiên | từ 5 tỷ đồng/phiên |
| Giá | từ 5.000 đ |
| Vốn hoá | từ 1.000 tỷ đồng |

**Tầng 2 — chất lượng** (có thể tắt bằng **Bỏ qua tầng chất lượng**):

- Lợi nhuận sau thuế dương.
- ROE từ 12%.
- **Trần P/E** là tuỳ chọn và **mặc định tắt**: P/E cao không phải lý do loại ngầm định. Chỉ khi bạn nhập một số vào ô "Trần P/E" thì mới lọc theo P/E.

**Tầng 3 — xu hướng:** xếp hạng sức mạnh giá 3 tháng từ **P50** trở lên **trong toàn bộ mã niêm yết**. Con số này là **xếp hạng phân vị 1–99** (99 = mạnh hơn 99% số mã), **không phải tỉ suất sinh lời** và không phải "mạnh hơn VN-Index". Chỉnh ngưỡng ở ô "Xếp hạng sức mạnh 3 tháng tối thiểu". Mã nguồn không có xếp hạng này bị loại với lý do **Thiếu dữ liệu xu hướng** (không bị bỏ qua lặng lẽ).

Mặc định quét **HOSE và HNX**. **UPCOM** chỉ khi bạn tick, vì nhiều mã thanh khoản thấp, hay đầu cơ và chưa có danh sách cảnh báo chính thức.

## Cờ biến động

Mã đạt có thể kèm **cờ biến động**. Cờ **chỉ để bạn cân nhắc, không loại mã**, và mỗi cờ ghi giá trị:

- `RS1T 96/99, vốn hoá nhỏ`: xếp hạng sức mạnh 1 tháng từ 95 và vốn hoá dưới 5.000 tỷ.
- `beta cao (2.1)`: beta từ 1,8 trở lên.
- `RS52T 95/99, vốn hoá nhỏ`: xếp hạng sức mạnh 52 tuần từ 90 và vốn hoá dưới 5.000 tỷ.
- `tăng nóng rồi gãy`: xếp hạng 52 tuần từ 90 nhưng 1 tháng chỉ từ 20 trở xuống.

Cờ dựa trên **xếp hạng tương đối**, không phải đánh giá rủi ro.

## Đọc kết quả

- **Mã đạt tiêu chí**: bảng chính. Cột **Ngành (mã ICB)** ghi dạng **"Tên ngành (mã)"**, ví dụ "Ngân hàng (8301)"; mã chưa có tên thì chỉ ghi "(mã)" và rê chuột vào sẽ thấy "chưa có tên ngành" (tên chỉ được thêm khi đã đối chiếu với nguồn dữ liệu, không đoán theo chuẩn ICB; mã của nguồn không trùng chuẩn ICB 2019). Bấm **Vì sao đạt** để xem từng tầng đã qua. Dòng HNX/UPCOM có ghi chú *chưa kiểm được danh sách cảnh báo*.
- **Chưa kiểm được trạng thái (HOSE)**: nếu không đọc được danh sách diện đặc biệt của HOSE, các mã HOSE qua mọi tầng được tách riêng ở đây và **không** xếp vào danh sách đạt, vì chưa biết chúng có bị cảnh báo hay không.
- **Mã bị loại theo lý do** và **theo ngành** (cũng ghi dạng "Tên ngành (mã)"): để thấy tiêu chí đang loại nhiều nhất ở đâu, và có nghiêng về ngành nào không (ví dụ ROE ≥ 12% loại nhiều mã ngành xây dựng, bất động sản).
- Dòng **"N mã bị loại vì định giá/chất lượng nhưng xu hướng tốt"**: những mã chỉ trượt tầng chất lượng hoặc trần P/E. Muốn xem thì bật "Bỏ qua tầng chất lượng" hoặc nới ROE.
- **Vì sao mã X không có?**: nhập một mã để biết nó đạt, bị loại (kèm lý do) hay không có trong dữ liệu.

## So sánh với nhóm ngành và cùng kỳ

Dưới **P/E 4 quý**, **ROE** và **vốn hoá** của mỗi mã có một dòng chữ nhỏ cho biết mã đang đứng ở đâu so với **nhóm ngành cấp 1** của nó, ví dụ "nhóm ngành 9,8 · thấp hơn 28,6% · P20 (n=34)": trung vị của nhóm, chênh so với trung vị, vị trí trong nhóm (P20 nghĩa là thấp hơn khoảng 80% mã cùng nhóm) và số mã dùng để so (n). Bấm **So sánh** ở một dòng để mở thẻ đầy đủ của đúng mã đó: bảng trung vị, P25–P75, vị trí của P/E 4 quý, P/B, ROE, vốn hoá, và **tăng trưởng LNST, doanh thu** của quý gần nhất so với cùng quý năm trước, 4 quý so với 4 quý trước (kèm "đến quý …": nguồn có thể chậm một quý).

- **Chỉ là số đo**, không phải điểm hay kết luận "rẻ" hay "đắt". Mã rẻ hơn nhóm có thể vì chất lượng thấp hơn, hoặc vì lợi nhuận sắp giảm; thẻ chỉ nêu các số, bạn tự đọc.
- **So sánh thô**: nguồn chỉ có 11 nhóm ngành cấp 1 (ví dụ nhóm 2000 có gần 700 mã khác nhau), chưa có ngành chi tiết. Ngân hàng (mã 8301) chỉ so trong nhóm ngân hàng; nhóm tài chính dẫn bằng P/B.
- **P/E**: là P/E 4 quý của nguồn, chỉ so P/E từ 0 đến 100. Lỗ thì ghi "không áp dụng (lỗ hoặc vốn chủ âm)"; số 0 từ nguồn là chưa có dữ liệu, không phải lỗ. Nhóm dưới 5 mã dùng được thì ghi "nhóm ngành quá ít mã để so".
- **Tăng trưởng**: cơ sở âm hoặc gần 0 thì không tính phần trăm, chỉ ghi chênh tuyệt đối; thay đổi trên 300% được ghi "biến động rất lớn".
- Không có P/E hay vốn hoá của một năm trước (không có nguồn lịch sử).
- Trợ lý AI đọc cùng số liệu qua công cụ `get_valuation_picture` (một mã) và trường `industry` của `screen_stocks`.

## Gửi mã sang Bảng giá nhanh

Tick các mã muốn xem (tối đa 30) rồi bấm **Gửi N mã sang Bảng giá nhanh**. Trang Thị trường mở ra với đúng những mã đó và nhớ cho lần sau. **Danh sách này thay thế danh sách Bảng giá nhanh bạn đã nhớ trước đó.** Không có gì tự điền. Nếu trình duyệt chặn lưu trữ (chế độ riêng tư), trang sẽ báo và hiện danh sách để bạn tự gõ sang.

## Thêm mã vào Watchlist

Tick các mã (tối đa 30), chọn watchlist (mặc định là watchlist mặc định của bạn) rồi bấm **⭐ Thêm N mã vào watchlist**. Mã nào **đã có sẵn** trong watchlist đó thì được bỏ qua, không lỗi và không đổi ghi chú cũ; trang báo **"Đã thêm N, bỏ qua M (đã có)"**.

- Mã mới thêm có ghi chú tự điền, ngắn, dạng **"Từ sàng lọc 28/11 · ROE ≥ 12 · Sức mạnh 3T ≥ P50"** (đúng tiêu chí của lần lọc đang xem). Bạn sửa ghi chú ở trang Watchlist như mọi mã khác.
- Mã đã nằm trong **bất kỳ** watchlist nào của bạn có **⭐** cạnh mã ngay từ khi trang mở.
- Chưa có watchlist nào thì nút bị khoá; tạo một watchlist ở trang Watchlist trước.
- Nút này chỉ **thêm**, không bao giờ xoá hay sửa mã đã có.

### Để trợ lý AI thêm giúp mỗi ngày

Trợ lý AI nối qua khoá API có công cụ `add_watchlist_items` (thêm tối đa 30 mã một lần, mã đã có thì bỏ qua) và `screen_stocks` (mỗi dòng đạt có cờ `inWatchlist`). Gợi ý cách chạy: **sau giờ đóng cửa (khoảng 16:00)**, khi dữ liệu đã phản ánh phiên vừa xong, trợ lý gọi `screen_stocks`, **bỏ qua lần chạy nếu `status` khác `ok` hoặc `stale` là true** (và báo lại), tìm hoặc tạo watchlist riêng tên **"🔎 Từ sàng lọc"**, rồi thêm các mã đạt vào đó với ghi chú "Từ sàng lọc dd/MM". Đầu phiên sáng dữ liệu vẫn là của phiên trước, nên lúc đó chỉ nên xem lại danh sách. Trợ lý chỉ thêm vào watchlist riêng của nó, không xoá gì và không ghi vào danh sách bạn tự quản lý. Việc đặt lịch chạy là việc của bạn với trợ lý (ứng dụng không tự chạy lịch).

## Bối cảnh thị trường và sức mạnh ngành

Phía trên danh sách có một **biểu ngữ VN-Index** (tính từ nến ngày, ghi rõ "số liệu tới phiên dd/mm") và một **bảng sức mạnh nhóm ngành**. Cả hai chỉ để bạn nhìn toàn cảnh, **không loại mã nào** và không phải dự báo.

- **Thị trường thuận / nghịch / đi ngang**: thuận = chỉ số đóng cửa **trên MA50 hơn 1%** và MA20 đang dốc lên so với 5 phiên trước; nghịch = **dưới MA50 hơn 1%** và MA20 đang dốc xuống; còn lại (kể cả đúng biên 1%) là "đi ngang / chưa rõ". Bấm "Quy tắc và số liệu" để xem đủ các số.
- **"Chưa có dữ liệu VN-Index"** nghĩa là thiếu dữ liệu hoặc dữ liệu cũ quá 4 ngày; khi đó trang không đoán thị trường thuận hay nghịch.
- **Bảng ngành**: trung vị xếp hạng sức mạnh 3 tháng (P) của từng ngành so với mặt bằng toàn thị trường. Đây là so sánh **tương đối**, không phải ngành đang tăng hay giảm tuyệt đối. Bảng tính trên một tập mã cố định (đủ thanh khoản, giá, vốn hoá theo ngưỡng mặc định, mọi sàn) nên **không đổi khi bạn đổi tiêu chí**; ngành dưới 15 mã ghi "ít mã, không kết luận". Các ngành xếp theo mã, không xếp hạng.
- **Hai cờ lệch bối cảnh** (chỉ gắn nhãn, kèm số): **Ngược ngành** = mã có xếp hạng từ P70 trong khi trung vị ngành thấp hơn trung vị toàn thị trường từ 10 điểm; **Mạnh khi thị trường nghịch** = mã từ P70 khi thị trường đang nghịch. Cờ cho bạn thêm một góc nhìn, không phải tín hiệu mua: vẫn cần kế hoạch và mức cắt lỗ.

## Tính chất cổ phiếu (qua MCP và REST; giao diện sẽ có sau)

- Mỗi mã đạt có thêm **tính chất** (`character`): chu kỳ hoặc phòng thủ (chỉ theo **nhóm ngành cấp 1**, theo siêu ngành của Morningstar; nhiều nhóm lẫn nên không có nhãn này), ngân hàng, **beta cao** (từ 1,8), **beta thấp** (trên 0 và dưới 0,5), quy mô nhỏ / vừa / lớn (ngưỡng 5.000 và 30.000 tỷ là ngưỡng cố định của ứng dụng) và giá trị so ngành. Mỗi nhãn ghi **quy tắc** và **số** làm căn cứ.
- Đây là **phân loại theo quy tắc** từ số liệu đã công bố, **không phải khuyến nghị**, không phải dự báo hay chiến lược nên dùng.
- Beta không dương, hoặc mã có thanh khoản trung bình dưới 1 tỷ, không có nhãn beta (beta của mã mỏng không đáng tin); phần ghi chú nói rõ vì sao.
- Tham số **`characterTags`** lọc danh sách theo nhãn (cách nhau bởi dấu phẩy); mã phải có **mọi** nhãn đã chọn, nên các nhãn mâu thuẫn (ví dụ chu kỳ và phòng thủ) cho danh sách rỗng.

## Chế độ "Thị trường giảm: chất lượng, P/E thấp hơn trung vị ngành"

Khi thị trường giảm, tầng xu hướng gần như loại hết mã rẻ. Nút **Thị trường giảm** (và dòng gợi ý trên biểu ngữ khi thị trường nghịch) đổi sang một bộ tiêu chí khác, **chỉ khi bạn bấm**:

- **Giữ** tầng loại trừ (thanh khoản, giá, vốn hoá, danh sách HOSE) và tầng chất lượng (lãi ròng dương, ROE tối thiểu).
- **Bỏ** tầng xu hướng (ô xếp hạng sức mạnh 3 tháng bị bỏ qua).
- **Thêm** điều kiện **P/E thấp hơn trung vị ngành**: so với trung vị P/E 4 quý của các mã có P/E dương trong cùng ngành (toàn thị trường, không đổi theo ô lọc). Ngành có ít hơn 15 mã như vậy thì không so được ("Chưa đủ mã để so P/E") và không mã nào của ngành được coi là rẻ; P/E âm, bằng 0 hoặc thiếu cũng không được coi là rẻ; P/E bằng đúng trung vị là không đạt.
- Mỗi dòng ghi **trung vị P/E ngành** và số mã, kèm nút **Lập kế hoạch** (kế hoạch luôn buộc đặt mức cắt lỗ). Cờ "Mạnh khi thị trường nghịch" vẫn gắn như thường.

**Rẻ có thể rẻ hơn nữa.** Đây là danh sách theo dõi, không phải tín hiệu mua. Chế độ này không có số "mã bị loại vì định giá nhưng xu hướng tốt" vì không còn tầng xu hướng. Bấm **Về tiêu chí mặc định** để quay lại.

**Hai thước đo "rẻ" khác nhau.** Nhãn **Giá trị so ngành** (P/E và P/B, P/B chỉ áp cho nhóm tài chính, đều từ P30 của nhóm trở xuống, nhóm từ 5 mã) và điều kiện **P/E thấp hơn trung vị ngành** của chế độ Thị trường giảm (trung vị trên tập cố định, ngành từ 15 mã, chỉ P/E) là hai phép đo riêng, nên một mã có thể khớp phép này mà không khớp phép kia.

## Giới hạn cần biết

- **Nguồn không chính thức**: dữ liệu lấy từ 24hmoney và danh sách công khai của HOSE, có thể trễ hoặc đổi dạng. Dữ liệu được lưu tạm theo phiên giao dịch (giờ Việt Nam): trong phiên 09:00–15:30 làm mới tối đa mỗi 60 phút; sau 15:30 dùng một bản chốt đến 09:00 phiên giao dịch sau; cuối tuần dùng bản chiều thứ Sáu. Bản lưu được giữ cả khi máy chủ khởi động lại.
- **Dữ liệu cũ**: nếu làm mới lỗi, trang dùng bản tốt gần nhất và báo **Dữ liệu cũ** kèm giờ; khi bản đã quá cũ (quá 48 giờ, hoặc cũ hơn 09:00 của ngày giao dịch trước nếu khoảng nghỉ dài hơn) thì không hiện kết quả và nói rõ lý do.
- **HNX và UPCOM** chưa có danh sách cảnh báo chính thức để đối chiếu.
- **Sống sót**: mã đã hủy niêm yết không còn trong dữ liệu, nên không thể kiểm tra "mã này từng ra sao".
- Mã thiếu giá hoặc vốn hoá ở nguồn không quét được.
- Các ngưỡng (ROE 12%, thanh khoản 5 tỷ, P50...) là lựa chọn có chủ ý, không phải chân lý. Mọi ngưỡng chỉnh được.
