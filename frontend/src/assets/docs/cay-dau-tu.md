# Cây đầu tư

## Vì sao có cây

Của cải lớn lên như cây: chậm, đều, không thể giục. Cây đầu tư cho thấy tiến độ chậm đó bằng một bức tranh, và cho thấy ngay khi có thứ kéo kết quả xuống. Mọi phần của cây là **một con số thật** mà trang cũng in ra. Cây không chữa được lỗ và không có cớ cho lỗ.

Cây hiện ở đầu **Tổng quan** (bấm vào tranh để mở trang Cây đầu tư) và có trang riêng ở menu **Hôm nay → Cây đầu tư**. Cả hai đọc cùng một nguồn số liệu, kể cả với trợ lý AI (công cụ `get_investment_tree`).

## Đọc cây

| Phần của cây | Nói điều gì | Con số quyết định |
|---|---|---|
| **Thân và tán** (to nhỏ) | Kết quả của bạn trong 12 tháng | Lợi suất TWR 12 tháng tròn đến cuối tháng trước, **đã loại tiền nạp/rút** |
| **Cành rủ** | Tháng này đang âm | Lợi suất TWR từ cuối tháng trước đến hôm nay; chỉ rủ khi âm |
| **Cành** (nhiều ít) | Số quyết định đã thực hiện | Số kế hoạch Đã thực hiện hoặc Đã review có lệnh mua đầu tiên trong 12 tháng |
| **Rễ** | Hiểu biết và bài học | Bài học đã học, review kế hoạch; review một lệnh lỗ làm một rễ dày hơn |
| **Lá** (màu và độ rậm) | Kỷ luật và chăm sóc | Màu theo điểm kỷ luật; độ rậm theo số ngày hoàn thành thói quen trong 14 ngày gần nhất |
| **Quả** | Kết quả đã chốt | Lệnh bán lãi (trái ngọt), lệnh bán lỗ (trái rụng), vị thế đang lãi chưa chốt (trái xanh) |
| **Bầu trời** | Bối cảnh thị trường | Xu hướng VN-Index: nắng, nhiều mây, giông |
| **Gió** | Bạn có hay động tay | Số ngày chưa đặt lệnh: càng lâu càng lặng |

Nạp thêm tiền **không** làm cây lớn: kích thước chỉ đọc lợi suất đã loại dòng vốn.

Trái xanh chỉ đếm số vị thế đang lãi. Tổng lãi/lỗ chưa chốt của **tất cả** vị thế (kể cả vị thế đang lỗ) nằm ở dòng riêng "Chưa chốt (tất cả vị thế)", nên có thể âm dù có trái xanh.

**Số bất thường:** người chỉ mua không thể lỗ quá 100%. Khi lợi suất 12 tháng hoặc tháng này thấp hơn −100%, trang vẫn in đúng con số đó kèm "(bất thường — kiểm tra dữ liệu nạp/rút)" và cây **không** to lên, nhỏ đi hay rủ cành theo số ấy. Thường do tiền nạp/rút hoặc ảnh chụp tài sản ghi lệch; hãy kiểm tra lại các khoản nạp/rút.

## Những trạng thái đặc biệt

- **Chưa có kết quả:** chưa có lệnh nào, cây là cây con.
- **Cây non:** có lệnh nhưng dữ liệu chưa đủ 12 tháng, cây giữ kích thước cơ sở và trang nói rõ vì sao chưa có số 12 tháng.
- **Dữ liệu cũ (dd/MM):** bản chụp danh mục mới nhất đã quá 5 ngày; cây giữ nguyên theo dữ liệu cuối, không đoán thêm.
- **Cắt lỗ bị bỏ qua:** có vị thế đã xuyên mức cắt lỗ mà chưa xử lý. Lá héo nâu, dòng trạng thái nêu tên mã, và dòng thời tiết **bị ẩn**: không có cớ "do thị trường" cho một mức cắt lỗ bị bỏ qua.

## Quả theo tháng, quý, năm

Bấm **Tháng / Quý / Năm** ở khối Quả: số và tranh đổi cùng lúc. Trái ngọt và trái rụng là các lệnh bán đã chốt, đã trừ phí và thuế, không gồm cổ tức. Tranh vẽ tối đa 12 trái ngọt, 6 trái rụng, 8 trái xanh; con số thật luôn in ở khối Quả.

## Gợi ý

Mỗi lần chỉ **một** việc, theo thứ tự cố định: xử lý cắt lỗ đang bị vượt, viết nhận xét cho lệnh đã đóng, review kế hoạch quá hạn, hoàn thành thói quen hôm nay, học bài tiếp theo. Không việc nào thì "Cây đang ổn — cứ chăm đều". Gợi ý chỉ dẫn tới màn hình có sẵn, **không phải khuyến nghị mua bán**.
