# Công cụ hỗ trợ

> Watchlist, nhật ký giao dịch, nhiệm vụ hàng ngày, và trợ lý AI.

---

## Watchlist (`/watchlist`)

Theo dõi cổ phiếu quan tâm trước khi giao dịch:

- **Tạo nhiều danh sách**: VD: "Cổ phiếu theo dõi", "Chờ mua", "VN30"
- **Thêm mã**: Tìm kiếm autocomplete, thêm nhanh
- **Giá realtime**: Giá, % thay đổi, khối lượng cho mỗi mã
- **Import VN30**: Nhập 30 mã VN30 bằng 1 click
- **Ghi chú & giá mục tiêu**: Note + target buy/sell cho từng mã
- **Tạo Trade Plan**: Nút nhanh → `/trade-plan?symbol=X`

---

## Nhật ký (`/journals`)

Một danh sách nhật ký duy nhất cho mọi mã: lọc theo mã, loại, danh mục; tạo mục mới ngay trên trang. Nhật ký gắn với lệnh hoặc kế hoạch cụ thể thì tạo từ trang Giao dịch, Kế hoạch hoặc Wizard; cùng nhật ký đó cũng hiện ở trang Dòng thời gian của mã.

### 5 loại nhật ký

1. **Quan sát**: theo dõi, ghi nhận thị trường hoặc một mã
2. **Trước giao dịch**: phân tích trước khi vào lệnh
3. **Đang nắm giữ**: ghi chú trong khi giữ vị thế
4. **Sau giao dịch**: đánh giá sau khi đóng lệnh, bài học rút ra
5. **Tổng kết**: tổng kết một giai đoạn

### Thông tin ghi nhận

- **Cảm xúc** (đúng 7 giá trị, bỏ trống nếu không muốn ghi): Tự tin / Bình tĩnh / Hào hứng / Lo lắng / Sợ hãi / Tham lam / FOMO. Hệ thống dùng các giá trị này để nhận diện mẫu hành vi (vào lệnh vì FOMO, bán vội vì sợ hãi) nên không nhận giá trị khác.
- **Mức tự tin**: 1–10 (bỏ trống nếu không ghi, không có giá trị mặc định)
- **Nội dung**: lý do, thiết lập kỹ thuật, bài học, viết tự do
- **Liên kết**: danh mục, lệnh, kế hoạch (tùy chọn)
- **Snapshot giá**: tự lưu giá cổ phiếu tại thời điểm ghi

### Nhật ký cũ

Các nhật ký ghi theo từng lệnh ở phiên bản trước hiện ở khối **Nhật ký cũ** cuối trang, chỉ để xem. Chúng sẽ được chuyển sang danh sách mới; trong lúc chờ, AI phân tích chưa đọc các mục này.

### AI phân tích nhật ký

Nút **"AI Phân tích"** → AI đọc 20 nhật ký gần nhất (theo danh mục đang lọc; chọn một danh mục thì chỉ đọc mục gắn danh mục đó, mục không gắn danh mục chỉ vào lượt phân tích toàn bộ danh mục) → phân tích:
- Xu hướng cảm xúc
- Pattern hành vi (FOMO, revenge trading?)
- Gợi ý cải thiện tâm lý giao dịch

---

## Nhiệm vụ hàng ngày (`/daily-routine`)

### 7 Template sẵn có

| Template | Thời gian | Số bước | Phù hợp khi |
|----------|:---------:|:-------:|-------------|
| **Giao dịch viên — ngày** | ~20 phút | 9 | Ngày giao dịch bình thường (thứ Ba đến thứ Sáu được gợi ý) |
| **Giao dịch viên văn phòng** | ~15 phút | 8 | Đi làm giờ hành chính: ba lần chạm ngắn (trước 08:00, nghỉ trưa, sau 17:30) |
| **Nhà đầu tư — tuần** | ~30 phút | 5 | Rà soát tuần cho người nắm giữ dài hạn (thứ Hai được gợi ý) |
| **Cuối tuần — review** | ~20 phút | 8 | Thứ Bảy, Chủ nhật: đọc kết quả theo R và chốt MỘT điều chỉnh cho tuần tới |
| **DCA** | ~15 phút | 8 | Ngày mua DCA theo lịch |
| **Onboarding** | ~20 phút | 8 | Lần đầu sử dụng app |
| **Crisis** | ~15 phút | 8 | Thị trường giảm mạnh |

### Tính năng đặc biệt

- **Auto-suggest**: Gợi ý template theo ngữ cảnh (lần đầu → Onboarding, VN-Index giảm mạnh → Crisis, cuối tuần → Cuối tuần — review, thứ Hai → Nhà đầu tư — tuần, ngày còn lại → Giao dịch viên — ngày)
- **Ngày không có lệnh vẫn là một ngày đủ**: chỉ các bước bắt buộc (dấu *) được tính vào tiến độ và streak; các bước "Trong phiên" là tuỳ chọn
- **Lý do ngắn dưới mỗi bước**: một dòng giải thích vì sao có bước đó
- **Tự xác nhận tâm trạng**: bước "Ghi tâm trạng hôm nay" hiện "Đã tự xác nhận lúc …" khi hôm nay bạn đã ghi tâm trạng. Đây chỉ là gợi ý nhìn, bạn vẫn bấm vòng tròn để đánh dấu hoàn thành
- **Ghi chú từng bước**: nút ✎ cạnh mỗi bước (tối đa 500 ký tự), dùng cho ô "MỘT điều chỉnh cho tuần tới"
- **Nhờ AI nhắc**: trợ lý AI qua MCP đọc được routine hôm nay (công cụ `get_daily_routine`), chỉ đọc, không tự tick hay tạo ngày
- **Deep links**: Mỗi item có link đến trang liên quan
- **Streak 🔥**: Đếm ngày liên tiếp hoàn thành → gamification
- **Custom template**: Tạo mẫu riêng theo nhu cầu
- **Heatmap 30 ngày**: Xanh = hoàn thành, Vàng = một phần, Xám = chưa làm

---

## Trợ lý AI

### Cách dùng

1. Nhấn nút **AI** trên thanh header (hoặc nút AI trên mỗi trang)
2. Panel chat trượt ra từ bên phải
3. AI tự lấy context từ trang đang xem
4. Trả lời streaming (real-time)
5. Hỗ trợ follow-up questions

### 12 use case

| Trang | AI làm gì |
|-------|-----------|
| Nhật ký | Phân tích pattern cảm xúc & hành vi |
| Danh mục | Đánh giá phân bổ & hiệu suất |
| Kế hoạch GD | Tư vấn entry/SL/TP + risk compliance |
| Phân tích → Theo tháng | Lợi nhuận từng tháng + AI Tổng kết gợi ý cải thiện |
| Thị trường | Đánh giá cổ phiếu (kỹ thuật + cơ bản) |
| Risk Dashboard | Phân tích rủi ro tổng thể |
| Vị thế | Tư vấn hold/sell cho từng vị thế |
| Giao dịch | Phân tích pattern win/loss |
| Watchlist | Quét cơ hội giao dịch |
| Dashboard | Bản tin hàng ngày |

### Dùng không cần API key

Nhấn nút **"Copy Prompt"** → AI tạo prompt đầy đủ + copy vào clipboard → dán vào Claude/Gemini web app. Hoàn toàn miễn phí.

### Cài đặt AI (`/ai-settings`)

- Chọn provider: **Claude** (Anthropic) hoặc **Gemini** (Google)
- Nhập API key riêng cho từng provider
- Chọn model (Sonnet/Opus hoặc Flash/Pro)
- Test kết nối
- Xem thống kê sử dụng token

---

## Symbol Timeline (`/symbol-timeline/:symbol`)

**Mở từ menu (chưa có mã):** mục **Dòng thời gian mã** mở màn chọn mã thay vì trang trống. Gõ mã (tự viết hoa) rồi nhấn Enter hoặc **Xem** để sang `/symbol-timeline/:mã`. Bên dưới có các chip bấm nhanh, nhóm nào rỗng thì ẩn: **Gần đây** (8 mã bạn mở gần nhất, lưu trong trình duyệt), **Đang nắm giữ** (vị thế đang mở) và **Watchlist** (10 mã đầu của watchlist mặc định). Khi chưa chọn mã, biểu đồ, dòng thời gian, bảng luận điểm và các nút (Ghi nhật ký, Sự kiện, Cập nhật tin tức, AI Review) đều ẩn và không gọi dữ liệu nào.

Xem lịch sử toàn bộ hoạt động liên quan đến 1 mã CP:
- Nhật ký, giao dịch, sự kiện thị trường, cảnh báo
- Sắp xếp theo thời gian

### Thẻ "Luận điểm" cạnh biểu đồ

Thẻ **🧭 Luận điểm** nằm cạnh biểu đồ (dưới biểu đồ trên màn hẹp), thu gọn sẵn. Mở ra để xem tóm tắt hồ sơ công ty của mã (mô hình kinh doanh, rủi ro hàng đầu, điều kiện vô hiệu, ngày ký) mà không rời biểu đồ; nút **➕ Tạo kế hoạch** mở form kế hoạch đã điền sẵn mã.

### Quay lại đúng chỗ đang xem

Khoảng thời gian (1T/3T/6T/1N/3N/5N), nhóm chỉ báo đang chọn và mục bạn vừa bấm trong danh sách được ghi lên **địa chỉ trang** (ví dụ `?range=6T&grp=xu-huong&focus=2026-11-20`). Bấm Back, tải lại trang hoặc gửi link cho chính mình thì trang mở lại đúng khoảng, đúng nhóm chỉ báo và đúng mục đó (được cuộn tới). Từ trang **Hồ sơ công ty** có nút **📈 Dòng thời gian** sang đây, và ở đầu trang này có chip **🏢 Hồ sơ công ty** để quay lại.

### Biểu đồ chỉ báo trên dòng thời gian
Biểu đồ ở đầu trang giống trang **Phân tích thị trường**: bấm một nhóm chỉ báo (Tổng hợp, Xu hướng, Động lượng, Biến động, Dòng tiền, Mốc giá) để vẽ nhóm đó, bấm lại để bỏ. Dưới biểu đồ có khối **📖 Cách đọc** của nhóm đang chọn (đọc hướng dẫn đầy đủ ở mục Phân tích thị trường).
- Nến là nến thật đã điều chỉnh theo sự kiện quyền (cổ tức, chia thưởng, phát hành thêm). Nếu thấy ghi chú "chưa điều chỉnh" hoặc "cập nhật tới ngày …" thì nguồn dữ liệu đang có sự cố.
- **Mốc trên biểu đồ:** T = giao dịch (mũi tên lên là mua, xuống là bán), J = nhật ký, E = sự kiện, A = cảnh báo, H = hồ sơ công ty. Ngày không có phiên (cuối tuần, lễ) thì mốc nằm ở phiên liền trước. Trỏ chuột vào phiên có mốc để xem chi tiết.
- **Giá giao dịch là giá gốc.** Nến đã điều chỉnh nên có thể thấp hơn giá bạn đã khớp nếu sau đó có cổ tức, chia thưởng hoặc phát hành thêm. Khi giá bạn khớp nằm ngoài khoảng giá của phiên đó trên biểu đồ, mốc ghi "(giá gốc)": vị trí mốc vẫn đúng ngày, chỉ mặt bằng giá khác nhau. Nhãn này đến từ việc so giá giao dịch với khoảng giá của phiên, nên một điều chỉnh nhỏ (ví dụ cổ tức tiền mặt nhỏ) có thể không hiện nhãn.
- Các nút **1T / 3T / 6T / 1N / 3N / 5N** đổi khoảng hiển thị (3N là 3 năm, 5N là 5 năm nếu nguồn có đủ). Nếu nguồn chưa có đủ lịch sử cho khoảng đang chọn, trang ghi **"Nguồn chỉ có dữ liệu từ dd/mm/yyyy"** (ngày nến đầu tiên) thay vì để bạn tưởng đã xem đủ. Chỉ báo luôn được tính trên cùng một lịch sử dài (tối đa 60 tháng) rồi mới cắt, nên đầu khoảng không bị trống và giá trị phiên cuối (kể cả EMA 200) không đổi khi đổi khoảng. Vì lịch sử dài hơn (60 tháng), giá trị chỉ báo ở đây có thể lệch rất nhỏ so với trang Phân tích thị trường, nơi chỉ báo tính từ 36 tháng. Các mốc hỗ trợ, kháng cự và Fibonacci vẫn là mốc trong 12 tháng gần nhất.
- Nút **⛶ Toàn màn hình** phóng biểu đồ ra kín màn hình, khung **Cách đọc** của nhóm đang chọn nằm bên phải (điện thoại: ngăn kéo phía dưới); thu phóng và so sánh được giữ, **Thu nhỏ** hoặc **Esc** để quay lại. Chi tiết ở mục Phân tích thị trường.
- Tầng **Cảm xúc** (cột màu ở dưới cùng) xuất hiện khi bạn có nhật ký ghi cảm xúc: độ cao cột là mức tự tin, màu là cảm xúc.

### Đánh giá sau khi bán (post-trade review)
Sau khi có lệnh BÁN, lệnh sẽ hiện ở Dashboard card "Chờ đánh giá" và trong trang Giao dịch với biểu tượng ✎ vàng ("Chưa đánh giá"). Bấm vào để mở Symbol Timeline ở chế độ review:
- Banner cam hiện lên ghi rõ giao dịch đang được đánh giá (loại, số lượng, giá, ngày).
- Form nhật ký tự mở, tiêu đề + giá + thời điểm đã được điền sẵn, loại nhật ký đặt là **"Sau giao dịch"** (PostTrade).
- Chỉ cần điền cảm xúc + nhận định, bấm **Lưu đánh giá**.
- Sau khi lưu: dấu ✎ vàng chuyển thành ✓ xanh ("Đã đánh giá") ở trang Giao dịch, và lệnh biến mất khỏi card "Chờ đánh giá" ở Dashboard.

Nếu bấm Hủy (✕ trên banner hoặc nút Hủy) sẽ thoát chế độ đánh giá và xóa `tradeId` khỏi URL.

---

## Cảnh báo (`/alerts`)

Trang **Hệ thống Cảnh báo** có các quy tắc cảnh báo giá, drawdown và giá trị danh mục của bạn. Điều cần biết:

- **Không phải cảnh báo thời gian thực.** Quy tắc chỉ được kiểm tra **mỗi lần job giá chạy** (vài lần mỗi ngày), bằng giá đã lưu của phiên giao dịch gần nhất. Cần báo giá tức thời thì dùng ứng dụng 24hmoney; Investment Mate chỉ kiểm tra theo lịch job.
- Nhãn **"Đang theo dõi — kiểm tra mỗi lần job giá chạy"** nghĩa là quy tắc còn hiệu lực. Dưới mỗi quy tắc có dòng **lần kiểm tra gần nhất**; nếu giá đã lưu cũ hơn phiên gần nhất thì ghi **"chưa có giá mới"** và quy tắc **không bắn**.
- **Bắn một lần.** Bắn xong quy tắc chuyển **"Đã bắn: cần theo dõi lại"**; bấm **Theo dõi lại** (hoặc đổi ngưỡng, điều kiện) để nó bắn tiếp. Nội dung cảnh báo ghi giá và **"Giá cập nhật lúc job dd/MM HH:mm"**.
- **Ngưỡng tự điều chỉnh theo sự kiện quyền** (chia tách, thưởng cổ phiếu, cổ tức tiền) có ngày GDKHQ sau lúc bạn đặt ngưỡng, dựa trên sự kiện bạn đã ghi ở các danh mục của mình; nhờ vậy không báo nhầm sau ngày giá bị điều chỉnh.
- Mã của quy tắc giá và của kế hoạch đang chạy được job giá lấy giá dù bạn chưa có giao dịch mã đó.
- Chỉ còn kênh **Trong ứng dụng** (Email chưa có bộ gửi; quy tắc cũ chọn Email vẫn chạy như Trong ứng dụng).
- Trợ lý AI đọc các quy tắc qua `list_alert_rules` (`isArmed`, `lastCheckedAt`, `lastCheckNote`).

## Chiến lược (`/strategies`)

Thư viện chiến lược giao dịch:
- Tạo chiến lược với tên, mô tả, khung thời gian
- SL% và R:R gợi ý → tự điền vào Trade Plan
- Theo dõi hiệu suất: Win rate, P&L theo từng chiến lược
