# Bắt đầu sử dụng Investment Mate

> Hướng dẫn nhanh giúp bạn bắt đầu quản lý danh mục đầu tư chỉ trong vài phút.

---

## Tổng quan ứng dụng

Investment Mate là công cụ quản lý giao dịch chứng khoán dành cho nhà đầu tư cá nhân. Ứng dụng giúp bạn:

- **Theo dõi danh mục** — tổng giá trị, lãi/lỗ, hiệu suất theo thời gian
- **Giao dịch có kỷ luật** — wizard 4 bước, kế hoạch giao dịch, checklist
- **Phân tích kỹ thuật** — 10 chỉ báo tự động, tín hiệu mua/bán
- **Quản lý rủi ro** — stop-loss, position sizing, cảnh báo drawdown
- **Trợ lý AI** — phân tích danh mục, tư vấn giao dịch, bản tin hàng ngày

---

## Bước 1: Tạo danh mục đầu tiên

1. Vào trang **Danh mục** (`/portfolios`)
2. Nhấn **"Tạo danh mục"**
3. Điền tên (VD: "Danh mục chính") và vốn ban đầu
4. Nhấn **Lưu**

Danh mục sẽ xuất hiện trên Dashboard và sẵn sàng để ghi giao dịch.

---

## Bước 2: Thiết lập Risk Profile

Trước khi giao dịch, thiết lập hồ sơ rủi ro cá nhân:

1. Vào **Risk Dashboard** (`/risk-dashboard`) hoặc **Rủi ro chi tiết** (`/risk`)
2. Thiết lập:
   - **% rủi ro mỗi lệnh**: thường 1–2% tổng vốn
   - **% tối đa một vị thế**: thường 10–20% danh mục
   - **Drawdown tối đa chấp nhận**: thường 10–15%
3. Lưu lại — hệ thống sẽ cảnh báo khi bạn vượt giới hạn

---

## Bước 3: Ghi giao dịch đầu tiên

Có 2 cách ghi giao dịch:

### Cách 1: Nhanh — Trang Giao dịch
- Vào **Giao dịch** (`/trades`) → **Tạo mới**
- Chọn danh mục, nhập mã CP, chọn Mua/Bán, điền giá + số lượng
- Hệ thống tự tính phí giao dịch

### Cách 2: Kỷ luật — Kế hoạch rồi Wizard 4 bước
- Lập kế hoạch ở **Kế hoạch GD** (Entry, SL, TP, Position Size), rồi bấm **Thực hiện qua Wizard** (`/trade-wizard`)
- Bước 1: Xem lại kế hoạch, chỉnh số lượng nếu cần
- Bước 2: Hoàn thành checklist GO/NO-GO
- Bước 3: Xác nhận & ghi giao dịch
- Bước 4: Viết nhật ký (tuỳ chọn, để trống thì không tạo)

---

## Bước 4: Xem Dashboard

Quay lại **Dashboard** (`/dashboard`). Trang chia thành ba vùng đọc từ trên xuống:

- **Hôm nay**: màn tĩnh tâm, Việc cần xử lý hôm nay và điểm kỷ luật, những thứ cần nhìn trước khi hành động.
- **Tài sản**: khối **Tổng quan đầu tư** (có bộ chọn khung thời gian ngay trong khối) cạnh thẻ **Tài chính cá nhân** (từ màn rộng 1280px; màn hẹp thì xếp dọc), rồi thẻ **Lãi kép** thu gọn sẵn (bấm *Xem chi tiết* để mở mục tiêu và ước tính). Số CAGR chỉ hiện một lần, ở khối Tổng quan đầu tư.
- **Theo dõi**: Watchlist, công việc hằng ngày, danh sách danh mục và vị thế nổi bật. Tạo danh mục mới bằng nút ở thẻ Danh mục của bạn.

Chi tiết từng phần:

- **🎣 Màn tĩnh tâm (đầu trang)**: một khoảng lặng trước khi bạn bấm vào bất cứ thứ gì.
  - **Cảnh người đi câu** phản ánh **số ngày bạn chưa đặt lệnh**. Vừa giao dịch xong thì nước còn động; càng lâu không động tay, mặt hồ càng phẳng và trời càng ngả hoàng hôn. Số ngày hiển thị luôn là số thật.
  - **Châm ngôn** đổi theo trạng thái bạn tự chấm.
  - **Mỗi ngày một câu hỏi**: *Giờ anh đang thế nào?* — Bình tĩnh / FOMO (sợ bỏ lỡ) / Sợ / Cay cú.
  - Bấm **xem lịch sử** cạnh nút *đổi* để mở **Nhật ký tâm trạng** (menu ĐÁNH GIÁ): lịch 90 ngày với biểu tượng ■ Bình tĩnh, ▲ FOMO, ▼ Sợ, ✕ Cay cú, □ chưa chấm, số ngày theo từng tâm trạng và danh sách ngày bạn **đặt lệnh khi đang cảm xúc**. Có nút *Xem bảng* cho cùng số liệu.
  - Tâm trạng do trợ lý AI ghi hiện kèm **(từ agent)**. Trợ lý ghi *Bình tĩnh* thì màn vẫn hỏi lại bạn: chỉ chính bạn mới mở được lớp phủ.
  - Chấm khác **Bình tĩnh** → Việc cần xử lý hôm nay bị **phủ mờ**, kèm câu *"Danh sách này tối nay vẫn ở đây."* Bạn vẫn xem được, nhưng phải bấm thêm một lần. Không ai cấm bạn — chỉ là bắt bạn dừng lại nửa giây.
  - Bấm **đổi** chỉ mở lại bảng chọn, lớp phủ vẫn còn. Và nếu bạn chấm Bình tĩnh rồi quay lại FOMO thì phải bấm qua lớp phủ lại từ đầu.
  - Tâm trạng lưu theo tài khoản nên mở máy khác vẫn thấy, sang ngày mới thì hỏi lại.
- **🚨 Decision Queue (vị trí #2)**: Việc cần xử lý hôm nay — gộp Stop-loss / Scenario trigger / Thesis review thành 1 list. Mỗi item có 2 button:
  - **🔪 BÁN THEO KẾ HOẠCH** — mở màn hình ghi lệnh bán với form đã điền sẵn theo kế hoạch (mã, danh mục, giá hiện tại, số lượng). Bạn sửa lại số lượng muốn bán rồi mới bấm lưu — không có gì được ghi lúc bấm nút này. Chỉ hiện khi thẻ có gắn Kế hoạch.
  - **✋ GIỮ + GHI LÝ DO** — bắt buộc nhập ≥ 20 ký tự để buộc nghĩ kỹ trước khi bỏ qua tín hiệu.
  - Danh sách hiện 5 việc đầu; còn nhiều hơn thì bấm **Xem thêm** để mở đủ ngay trong thẻ (cuộn được, vẫn có đủ nút BÁN/GIỮ cho mọi việc), **Thu gọn** để về 5 việc.
  - Empty state: khi không có alert → `✅ Hôm nay đang kỷ luật + 🔥 streak X ngày`.
- **NetWorth + Reality Gap CAGR**: cảnh báo lệch so với mục tiêu CAGR.
- **Discipline Score**: điểm kỷ luật thesis.
- **Summary cards**: Tổng giá trị, Đã đầu tư, Lãi/Lỗ, CAGR.
- **Vị thế nổi bật**: Top 6 cổ phiếu đang nắm giữ.
- **Watchlist**: phá pre-trade routine, kỷ luật entry.
- Equity Curve đầy đủ ở trang `/analytics`. Chỉ số thị trường (VNINDEX/HNX/UPCOM/VN30) ở trang `/market-data`.

---

## Bước 5: Thiết lập nhiệm vụ hàng ngày

Vào **Nhiệm vụ ngày** (`/daily-routine`):

- Chọn template phù hợp (Giao dịch viên — ngày, Giao dịch viên văn phòng, Nhà đầu tư — tuần, Cuối tuần — review, DCA, hoặc tự tạo)
- Hệ thống tự gợi ý template theo ngữ cảnh (thị trường giảm → Crisis, cuối tuần → Cuối tuần — review, thứ Hai → Nhà đầu tư — tuần)
- Ngày không có lệnh vẫn là một ngày đủ: chỉ các bước bắt buộc được tính
- Hoàn thành nhiệm vụ hàng ngày để xây dựng kỷ luật giao dịch
- Theo dõi streak 🔥 (số ngày liên tiếp hoàn thành)

---

## Nút Hướng dẫn

Trang nào có nút **Hướng dẫn trang này** ở đầu trang (hiện có: **Kế hoạch giao dịch**, **Quản lý rủi ro**, **Sàng lọc cổ phiếu**, **Nhiệm vụ hàng ngày**, **Dòng thời gian** của một mã) thì bấm vào để xem một tour ngắn: từng khu vực của trang được tô sáng kèm lời giải thích nó làm gì và việc tiếp theo cần làm.

- Đừng nhầm với liên kết **❓ Hướng dẫn** trên thanh đầu: liên kết đó mở trang trợ giúp đầy đủ (bài này và các chủ đề khác), còn nút **Hướng dẫn trang này** chỉ chạy tour của trang bạn đang xem.
- Tour **chỉ mở khi bạn bấm**, không tự bật và không nhắc nhở.
- **Tiếp** / **Quay lại** để đi qua các bước, **Esc** hoặc nút **×** để đóng bất cứ lúc nào; đóng xong con trỏ về lại nút **Hướng dẫn trang này**.
- Khu vực nào chưa hiện trên trang (ví dụ chưa có dữ liệu) thì bước đó được bỏ qua; nếu cả trang chưa sẵn sàng, ứng dụng nhắc đợi tải xong rồi bấm lại.

---

## Bài học

Ở đầu trang **Hướng dẫn** (menu trái, mục **Hướng dẫn**) có mục **Bài học**: các bài ngắn (khoảng 3-5 phút) dạy khái niệm đầu tư (R và 1R, cắt lỗ đặt ở đâu, cỡ vị thế theo rủi ro, kỳ vọng EV, Kelly) và cách dùng từng trang của ứng dụng.

- Mỗi bài đi **từng bước một màn hình**: đọc, trả lời câu hỏi trắc nghiệm, và (với bài về cách dùng ứng dụng) bước **Thử trên trang thật**.
- Chọn sai thì có giải thích và được **chọn lại**; không bị trừ gì. Bước thử trên trang thật không bắt buộc, bấm **Tiếp** để bỏ qua.
- **Tiến độ lưu theo tài khoản**: đổi máy vẫn còn. Mỗi thẻ chủ đề ở trang Hướng dẫn ghi số bài đã xong, nút **Học tiếp** đi tới bài chưa xong đầu tiên.
- **Chuỗi ngày học** = số ngày liên tiếp (theo ngày Việt Nam) có ít nhất một bài xong. Ứng dụng **không nhắc** và không có điểm số hay bảng xếp hạng; nghỉ một ngày thì chuỗi bắt đầu lại, không sao cả.
- Bài chỉ mang tính giáo dục, không phải khuyến nghị đầu tư.

---

## Giao diện sáng/tối

Ứng dụng mở ở **chế độ tối** theo mặc định để dịu mắt. Nút **☀️/🌙** ở góc phải thanh trên cùng (cả trên điện thoại) đổi qua lại giữa **Chế độ sáng** và **Chế độ tối**; lựa chọn được nhớ trên trình duyệt này (đổi trình duyệt hay máy thì chọn lại). Biểu đồ đổi màu theo.

---

## Điều hướng: menu trái

Trên máy tính (màn hình từ 1024px), menu nằm ở **cột bên trái**, xếp theo thời điểm làm việc:

- **HÔM NAY**: Tổng quan, Nhiệm vụ ngày, Cảnh báo.
- **TÌM CƠ HỘI**: Thị trường, Sàng lọc, Watchlist, Hồ sơ công ty, Dòng thời gian mã.
- **KẾ HOẠCH & GD**: Kế hoạch GD, Giao dịch, Vị thế, Wizard GD, Chiến lược, Backtest.
- **ĐÁNH GIÁ**: Chờ review, Kỳ vọng & chiến dịch, Rủi ro, Phân tích (có tab Theo tháng), Nhật ký, Lịch sử snapshot.
- **TIỀN & TÀI SẢN**: Danh mục, Dòng vốn, Sự kiện quyền, Tài chính CN.
- **Cài đặt** (thu gọn sẵn): Cài đặt AI, Khóa API, Hướng dẫn.

Trang đang mở được tô sáng. Bấm **« Thu gọn** ở cuối menu để chuyển thành thanh biểu tượng hẹp (rê chuột lên biểu tượng để thấy tên trang). Ở các trang nhiều biểu đồ (Dòng thời gian mã, Kế hoạch GD, Thị trường, Replay) menu tự thu gọn để biểu đồ rộng hơn; nếu bạn đã chọn thu gọn hoặc mở rộng, **lựa chọn của bạn được nhớ và luôn thắng**. Trên điện thoại, menu ở nút ba gạch trên thanh trên cùng và thanh điều hướng dưới như cũ.

### Tìm nhanh: Ctrl+K

Bấm **Ctrl+K** (hoặc **Cmd+K** trên Mac, hoặc nút **🔍** ở thanh trên) để mở ô tìm nhanh. Gõ tên trang (không cần dấu) rồi Enter để tới đó; gõ một mã cổ phiếu (VD: FPT) để mở **Dòng thời gian** của mã. Dùng ↑↓ để chọn, **Esc** để đóng.

## Các trang chính

| Trang | Mô tả |
|-------|-------|
| Dashboard | Tổng quan danh mục, equity curve, cảnh báo |
| Giao dịch | Lịch sử mua/bán, import CSV |
| Kế hoạch GD | Lập kế hoạch entry/SL/TP, checklist |
| Thị trường | Tra cứu giá, phân tích kỹ thuật 10 chỉ báo |
| Phân tích | Equity curve, win rate, monthly returns |
| Risk Dashboard | Drawdown, VaR, cảnh báo rủi ro |
| Watchlist | Theo dõi cổ phiếu quan tâm |
| Nhật ký | Danh sách nhật ký mọi mã: suy nghĩ, cảm xúc, bài học |
| AI Assistant | Trợ lý thông minh phân tích danh mục |

---

## Mẹo sử dụng

- **Giá tự động**: Nhập mã CP → hệ thống tự lấy giá hiện tại từ 24hmoney
- **Phím tắt**: Mã CP luôn tự động viết HOA — không cần Caps Lock
- **Mobile**: Ứng dụng hoạt động tốt trên điện thoại — cài PWA để dùng như app
- **AI miễn phí**: Dùng nút "Copy Prompt" để dùng với Claude/Gemini mà không cần API key
