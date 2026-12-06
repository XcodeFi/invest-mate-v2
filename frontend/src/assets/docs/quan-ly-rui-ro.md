# Quản lý rủi ro

> Thiết lập hồ sơ rủi ro, theo dõi drawdown, cảnh báo, và tính position size.

---

## Risk Profile (tab **Hồ sơ & mô phỏng** của trang Rủi ro)

Trang Rủi ro (`/risk-dashboard`) có 4 tab: **Tổng quan**, **Vị thế & SL/TP**, **Danh mục** (drawdown, tương quan) và **Hồ sơ & mô phỏng**. Địa chỉ cũ `/risk` tự chuyển sang trang này; tab đang mở nằm trong địa chỉ (`?tab=`).

Thiết lập giới hạn rủi ro cá nhân:

| Thông số | Mô tả | Giá trị gợi ý |
|----------|-------|----------------|
| **% rủi ro mỗi lệnh** | Tối đa bao nhiêu % vốn có thể mất nếu lệnh thua | 1–2% |
| **% tối đa một vị thế** | Giá trị 1 cổ phiếu không vượt bao nhiêu % danh mục | 10–20% |
| **Drawdown tối đa** | Ngưỡng thua lỗ tích luỹ cần dừng giao dịch | 10–15% |
| **Số vị thế tối đa** | Đa dạng hoá — không nắm quá nhiều mã cùng lúc | 4–8 |

Hệ thống sẽ cảnh báo khi bạn vi phạm các giới hạn này.

**Số lệnh tối đa/ngày** và **Giới hạn lỗ/ngày (%)** là hai giới hạn tuỳ chọn trong Risk Dashboard → hồ sơ rủi ro. Để trống rồi lưu nghĩa là **không giới hạn** (kể cả khi trước đó đã đặt một giá trị).

---

## Risk Dashboard (`/risk-dashboard`)

Bảng điều khiển rủi ro tổng quan:

### Chỉ số chính

| Chỉ số | Ý nghĩa |
|--------|---------|
| **VaR (95%)** | Value at Risk — mức lỗ tối đa dự kiến trong 1 ngày với xác suất 95%, tính bằng % giá trị danh mục (không phải số tiền) |
| **Max Drawdown** | Mức thua lỗ lớn nhất từ đỉnh đến đáy trong lịch sử |
| **Win Rate** | Tỷ lệ giao dịch có lãi / tổng giao dịch |
| **Profit Factor** | Tổng lãi / Tổng lỗ — > 1.5 là tốt |

### Cảnh báo tự động

Dashboard hiển thị cảnh báo khi:

- **Stop-loss gần ngưỡng**: ≤ 5% → warning (vàng), ≤ 2% → danger (đỏ)
- **Drawdown**: có hai loại, đừng nhầm.
  - **Drawdown hiện tại** = hôm nay danh mục đang thấp hơn đỉnh gần nhất bao nhiêu %. Thẻ sức khoẻ trên Risk Dashboard hiện một trong ba dòng theo ngưỡng **cố định**: **Drawdown thấp** (tới 8%), **Drawdown trung bình** (trên 8%, vàng) hoặc **Drawdown cao** (trên 15%, đỏ). Ô giới hạn **Drawdown hiện tại** (phần tuân thủ hồ sơ) là chuyện khác: so với **ngưỡng cảnh báo sụt giảm bạn tự đặt** trong tab Hồ sơ & mô phỏng (trang Rủi ro).
  - **Drawdown tối đa** = lần sụt sâu nhất từ đỉnh xuống đáy trong lịch sử danh mục (số này không tự hồi lại khi giá phục hồi). Tab Danh mục của trang Rủi ro tô đỏ khi trên 10% (còn lại màu vàng); điểm sức khoẻ ở thanh trên cùng bị trừ 15 điểm khi trên 10% và 30 điểm khi trên 20%; việc trừ tính cho từng danh mục: **mỗi danh mục vượt ngưỡng trừ một lần** và các lần cộng dồn.
- **Tập trung danh mục**: Một vị thế chiếm quá nhiều % → cảnh báo
- **Tập trung ngành**: Một ngành vượt hạn mức trong Risk Profile (mặc định 40%) → cảnh báo

### Tập trung ngành

Hạn mức ngành trả lời một câu mà hạn mức từng vị thế không trả lời được: *ba mã khác nhau nhưng cùng chết vì một lý do thì có phải là ba vị thế, hay là một?*

**Đọc kỹ nếu bạn đã dùng ứng dụng trước 10/08/2026:** mục tỷ trọng ngành trên trang Rủi ro **chưa từng cảnh báo lần nào** cho tới bản v2.72.0 — nguồn tra ngành bị nối vào một dịch vụ trả về rỗng, nên mọi mã rơi vào rổ "Không xác định" và rổ đó được lập trình để không bao giờ báo vượt. Nếu trước đây bạn nhìn trang Rủi ro và thấy không có cảnh báo ngành nào, **đừng coi đó là bằng chứng danh mục đã phân bổ tốt**. Mở lại trang Rủi ro sau bản này.

Vài điều nên biết khi đọc con số:

- **Rổ "Không xác định" cũng bị so hạn mức.** Không biết mình đang dồn vào đâu là điều đáng cảnh báo, không phải điều đáng bỏ qua. Rổ này lớn nghĩa là nguồn dữ liệu chưa trả về ngành cho phần lớn danh mục.
- **Ngành là thước đo gần đúng, không phải thước đo đúng.** Thép và xây dựng là hai ngành khác nhau nhưng chung một cú; chứng khoán và bất động sản cũng vậy. Hạn mức ngành bắt được trường hợp dễ, không bắt được trường hợp khó — phần khó vẫn là việc của bạn khi viết rủi ro trong hồ sơ công ty.
- **Tiền mặt nằm trong mẫu số.** Tỷ trọng tính trên tổng giá trị danh mục gồm cả tiền chưa dùng, nên giữ nhiều tiền mặt sẽ làm mọi tỷ trọng ngành nhỏ đi.

### Tỷ trọng ngành ngay trên form lập kế hoạch

Khi bạn đã chọn danh mục và điền đủ mã + số lượng + giá vào + số dư, khối kiểm-trước trên form lập kế hoạch hiện thêm một dòng: ngành của mã, tỷ trọng **đang giữ**, tỷ trọng **sau lệnh này**, hạn mức, và các mã cùng ngành bạn đang giữ.

Đây là **thông tin, không phải điều kiện chặn** — không nút nào bị khoá, kể cả khi lệnh đẩy ngành vượt xa hạn mức. Khung màu xám trung tính là để phân biệt với khung cảnh báo chặn màu vàng/đỏ của cổng hồ sơ công ty ngay phía trên. Lý do không chặn: nhãn ngành đến từ nguồn dữ liệu bên ngoài, và một cửa chặn dựa trên dữ liệu có thể sai sẽ chặn oan — rồi bạn học được cách bỏ qua các cửa chặn, kể cả cửa đang hoạt động đúng.

Mã mà nguồn dữ liệu không trả về ngành sẽ hiện **"n/a"** chứ không hiện "0%". Hai câu này khác nhau: "n/a" là *chưa tính được*, "0%" là *chưa giữ gì ngành đó*.

### Trần khối lượng theo ngân sách biến động

Cùng khối kiểm-trước đó còn một dòng nữa: **mã này mua tối đa bao nhiêu cổ** mà biến động danh mục vẫn nằm trong ngân sách.

**Vì sao cần con số này.** Ba ràng buộc còn lại — tỷ trọng vị thế, tỷ trọng ngành, tỷ lệ lãi/lỗ — đều tính trên từng mã riêng lẻ. Không cái nào nhìn vào *quan hệ* giữa mã sắp mua và những mã bạn đang giữ. Mua một mã chạy cùng nhịp với vị thế lớn nhất của bạn, và mua một mã chạy độc lập, là hai việc rủi ro khác hẳn nhau — nhưng nếu chỉ nhìn tỷ trọng vốn thì chúng giống hệt nhau.

**Panel hiện gì:**

| Dòng | Nghĩa |
|---|---|
| Biến động danh mục 19,4% → 20,6%/năm | Trước và sau lệnh này |
| Ngân sách 21,1%/năm | Suy từ ngưỡng sụt giảm bạn đặt trong Risk Profile |
| Gánh 22% rủi ro · chiếm 14% vốn | Chênh lệch giữa hai số này là thứ tỷ trọng vốn không nói được |
| Tương quan 0,42 | Mức mã này chạy cùng nhịp với danh mục hiện tại |
| Trần theo ngân sách: 5.600 cổ | Vượt trần thì hiện nút **Dùng 5.600 cổ** |

**Ngân sách đến từ đâu.** Từ `Ngưỡng cảnh báo sụt giảm` bạn đã đặt sẵn — không có ô cấu hình mới. Ngưỡng đó được hiểu là mức lỗ bạn chấp nhận trong khoảng một tháng, rồi quy về biến động năm. Panel luôn ghi rõ phép suy đó, vì một con số ràng buộc mà không giải thích được thì không đáng tin.

Đặt ngưỡng sụt giảm thấp hơn ⇒ ngân sách chặt hơn ⇒ trần thấp hơn.

**Cảnh báo, không chặn** — cùng lý do với tỷ trọng ngành, và ở đây còn mạnh hơn: con số dựa trên ước lượng thống kê từ khoảng 65 phiên gần nhất. Đó là dữ liệu đủ để tham khảo, không đủ để cấm.

**Bốn trạng thái:**

- **Bình thường** — đủ dữ liệu, khối xám, có trần.
- **Vượt trần** — khối đỏ, có nút áp trần.
- **Thiếu dữ liệu một phần** — vẫn có số, kèm dòng nêu mã nào thiếu lịch sử hoặc mã nào bị loại phiên bất thường, và ước lượng trên bao nhiêu phiên.
- **Không đủ dữ liệu** — mã quá mới, chưa đủ lịch sử giá. Panel nói thẳng là chưa tính được và **không hiện con số nào**. Một panel trống dễ bị đọc thành "không có vấn đề gì", nên nó phải nói ra.
- **Chưa lấy được dữ liệu** — nguồn giá đang lỗi. Khối màu hổ phách, ghi *"Chưa lấy được lịch sử giá cho …"*. Đây là câu **khác** với "chưa đủ lịch sử": mã đó có thể có thừa dữ liệu, chỉ là lúc này không lấy về được. Thử lại sau.

**Vì sao đôi khi thấy "đã loại phiên bất thường".** Nguồn giá không điều chỉnh theo ngày giao dịch không hưởng quyền, nên một phiên chia tách làm giá rơi một nửa. Tính thẳng thì mã đó trông như biến động gấp đôi thực tế. Những phiên vượt xa biên độ sàn bị loại khỏi ước lượng, và panel nói rõ mã nào đã bị loại.

**Chỉ áp cho lệnh MUA.** Với lệnh bán, phép chiếu sẽ báo rủi ro tăng đúng lúc lệnh đó làm giảm, nên đường bán không gọi.

### Hàng đợi quyết định trên Trang chủ

Widget ở vị trí đầu Trang chủ gộp mọi việc cần quyết trong ngày, xếp theo mức khẩn cấp:

| Thẻ | Mức | Nghĩa là gì |
|---|---|---|
| **Stop-loss** | Khẩn cấp / Lưu ý | Giá đã thủng hoặc đang sát stop-loss |
| **Kịch bản** | Lưu ý | Một nhánh kịch bản trong kế hoạch đã kích hoạt |
| **Review thesis** | Khẩn cấp / Lưu ý | Luận điểm đầu tư đến hạn xem lại |
| **Thiếu stop-loss** | Lưu ý | Vị thế đang mở nhưng **chưa** đặt stop-loss ở đâu cả — kể cả trong kế hoạch |
| **Cơ hội mua** | Thông tin | Mã theo dõi có giá về ≤ "Mục tiêu mua" bạn đặt |

Hai điều nên biết:

- **"Thiếu stop-loss" là tình trạng nền, ở mức Lưu ý.** Thẻ này nằm dưới các thẻ Khẩn cấp (như stop-loss đã bị thủng), và khi cùng một mã có thẻ khác cùng mức thì thẻ khác được hiện thay. Nhưng vị thế không có stop-loss là vị thế có mức lỗ không giới hạn, nên đừng bỏ qua. Trước đây các vị thế này không xuất hiện ở đâu cả, nên hàng đợi rỗng dễ bị hiểu nhầm thành "danh mục an toàn".
- **Stop-loss trong kế hoạch cũng được tính.** Không cần đặt lại ngưỡng ở trang Quản lý rủi ro: nếu mã đó có kế hoạch (Sẵn sàng / Đang chờ / Đã thực hiện) với ô Stop-Loss đã điền, hệ thống lấy luôn ngưỡng đó. Thẻ "Thiếu stop-loss" chỉ nổi khi **không có ngưỡng ở bất kỳ đâu**. Trên trang Quản lý rủi ro, ngưỡng lấy từ kế hoạch có nhãn **KH** cạnh con số.
- **Dời stop-loss theo từng giai đoạn.** Một kế hoạch là cả chiến dịch, không phải một lệnh — pyramid xong thì dời SL cả cụm lên, chốt 50% thì dời SL phần còn lại. Nút **"Dời SL"** có ở ba nơi: hàng kế hoạch (cạnh "Đóng chiến dịch"), thẻ stop-loss trên Trang chủ, và dòng vị thế ở trang Quản lý rủi ro. Kế hoạch **Đã thực hiện** vẫn dời được — nó nghĩa là "đang giữ vị thế", chỉ khi bấm "Đóng chiến dịch" mới thật sự đóng.
  - Siết SL (kéo lên gần giá hơn với vị thế mua): làm tự do, ghi lý do tuỳ ý.
  - **Nới SL (kéo xa ra, chấp nhận lỗ lớn hơn): bắt buộc ghi lý do**, và lần nới đó bị đếm vào điểm kỷ luật. Đây là chủ ý — không chặn bạn, nhưng để lại dấu vết cho lần review chiến dịch.
- **"Cơ hội mua" luôn nằm dưới cùng.** Đó là chủ ý: dọn xong vị thế đang chảy máu rồi hãy tính chuyện mua thêm. Muốn nhận thẻ này, vào **Danh sách theo dõi** và điền **"Mục tiêu mua"** cho mã — để trống thì hệ thống không có mốc nào để so sánh và sẽ không bao giờ báo.

Bấm **"Giữ + ghi lý do"** (tối thiểu 20 ký tự) để tạm gác một thẻ — nó sẽ im đến hết ngày rồi quay lại vào hôm sau nếu tình trạng chưa đổi.

---

## Position Sizing

Tính số cổ phiếu nên mua dựa trên rủi ro:

### Công thức Fixed % Risk

```
Rủi ro mỗi lệnh = Tổng vốn × % Rủi ro
Số CP = Rủi ro mỗi lệnh ÷ (Giá vào - Stop-Loss)
```

**Ví dụ:** Vốn 100 triệu, rủi ro 2%, Entry = 50,000đ, SL = 47,000đ
- Rủi ro = 100tr × 2% = 2 triệu
- Số CP = 2,000,000 ÷ 3,000 = 666 CP → làm tròn 600 CP (lô chẵn)

### Kelly thận trọng theo dữ liệu của bạn

Khối **So sánh mô hình** ở phần tính vị thế của trang **Kế hoạch giao dịch** có công tắc **Dùng dữ liệu của tôi**. Khi bật, khối hiện thêm mô hình Kelly (nếu có lợi thế) và phần "Cỡ vị thế thận trọng" tính từ R của chính các chiến dịch đã review của bạn:

- Cần **tối thiểu 20 chiến dịch thắng/thua**. Chưa đủ thì khối nói rõ còn thiếu bao nhiêu và không đưa ra con số.
- **Vì sao dùng cận dưới 95% của % thắng, không dùng % thắng thô:** với vài chục lệnh, tỉ lệ thắng thô dao động rất mạnh và Kelly cực kỳ nhạy với nó; dùng thô dễ ra cỡ vị thế quá lớn đúng lúc may mắn. Cận dưới Wilson là mức thắng mà dữ liệu đủ tin để nói "ít nhất cỡ này".
- Công thức: f* = (b·p − (1 − p)) ÷ b với p là cận dưới đó, b = R thắng trung bình ÷ |R thua trung bình|. Lấy **một nửa (half-Kelly)** và **trần 25%** danh mục.
- Không có lợi thế theo dữ liệu (f* ≤ 0, hoặc toàn lệnh thua) thì hiện "Kelly = 0". Chưa có lệnh thua nào thì không ước lượng được b và khối ghi rõ.
- Luôn hiện n, cận dưới đã dùng và tỉ lệ R. Đây là **cỡ vị thế thận trọng theo dữ liệu, không phải lời khuyên vào lệnh**: vẫn phải khớp với stop-loss, giới hạn danh mục và ngân sách rủi ro.

### Position size tự tính trong Trade Plan

Khi bạn nhập Entry và SL trong Kế hoạch GD, hệ thống tự tính:
- Số CP gợi ý
- Giá trị lệnh
- % danh mục
- R:R ratio

---

## Stop-Loss

### Nguyên tắc vàng

> **Không bao giờ giao dịch mà không có Stop-Loss**

### Các phương pháp đặt SL

| Phương pháp | Cách tính | Phù hợp |
|-------------|-----------|---------|
| **Fixed %** | SL = Entry × (1 - X%) | Người mới (3–7%) |
| **ATR** | SL = Entry - k × ATR(14) | Swing Trading (k=2) |
| **Swing Low** | SL dưới đáy gần nhất | Price Action |
| **EMA** | SL dưới EMA(21) hoặc SMA(50) | Trend Following |
| **Chandelier Exit** | HH(22) - 3×ATR (mua) / LL(22) + 3×ATR (bán) | Trailing stop mạnh |

### SL Method Selector (tự động)

Khi tra cứu mã CP trong Kế hoạch GD, hệ thống hiển thị pill selector dưới ô Stop-Loss với 5 phương pháp:

1. **Cố định**: Nhập tay, tự do chọn giá
2. **ATR**: Tự tính từ biến động — chọn hệ số 1.5× (ngắn hạn), 2× (trung hạn), 3× (dài hạn)
3. **Chandelier Exit**: Dựa trên đỉnh cao nhất 22 phiên trừ 3×ATR
4. **MA Trailing**: EMA(21) làm mức SL sàn
5. **Hỗ trợ/Kháng cự**: Swing low gần nhất (mua) hoặc Swing high (bán)

Click vào pill để áp dụng. Giá SL tự cập nhật khi thay đổi giá vào lệnh.

### Trailing Stop

Bảo vệ lợi nhuận bằng cách nâng SL theo giá:
- Khi lệnh có lời → nâng SL lên
- Không bao giờ hạ SL ngược lại
- Chấp nhận bị stopped out → giữ phần lớn lợi nhuận

---

## R:R Ratio (Risk:Reward)

Tỷ lệ lời/lỗ tiềm năng:

```
R:R = (Target - Entry) / (Entry - Stop-Loss)
```

| R:R | Ý nghĩa | Win Rate cần thiết |
|-----|---------|-------------------|
| 1:1 | Lời = Lỗ | > 50% |
| 1:2 | Lời gấp đôi lỗ | > 33% |
| 1:3 | Lời gấp ba lỗ | > 25% |

**Quy tắc**: Chỉ vào lệnh khi R:R ≥ 1:2.

---

## Correlation Matrix

Ma trận tương quan giữa các cổ phiếu trong danh mục:
- Tương quan cao (>0.7) = rủi ro tập trung
- Nên đa dạng hoá bằng các mã có tương quan thấp

---

## Mẹo quản lý rủi ro

1. **Không quá 5% rủi ro tổng danh mục cùng lúc**
2. **Phân bổ 4–8 cổ phiếu khác ngành**
3. **Nếu lỗ 6–10% trong tháng → dừng giao dịch, xem lại chiến lược**
4. **Luôn xác định SL trước khi vào lệnh**
5. **Position size tự động → tin tưởng hệ thống, không tự ý tăng size**
