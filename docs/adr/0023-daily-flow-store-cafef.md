# ADR-0023 — Kho dòng tiền hằng ngày (khối ngoại, tự doanh, thoả thuận): nguồn CafeF không tài liệu, làm mới có ngân sách sau 15:30

- **Status:** Accepted
- **Date:** 2026-11-29
- **Related plan:** `group_indication-smart-money-design.md` (F1, Revision 2)
- **Affected layers:** Application (interface, hàm gộp) / Infrastructure / Api (DI, cấu hình)

## Context

Người dùng muốn thấy dấu vết dòng tiền lớn ngược đám đông trên biểu đồ và có cơ sở để tin. Ứng dụng chưa lưu dòng tiền theo ngày ở đâu (khối ngoại chỉ có ảnh chụp hôm nay/tuần/tháng). Phần này (F1) chỉ dựng kho dữ liệu; biểu đồ và phát hiện phân kỳ đến sau (F2a, F2b), bằng chứng sau cùng (F3). Một dòng tiền chỉ cho biết ai đã giao dịch, không cho biết họ đúng: kho này không mang ý nghĩa "cá mập".

Nguồn duy nhất tìm được: ajax không tài liệu của CafeF (`.../du-lieu/ajax/pagenew/datahistory/{GDKhoiNgoai|GDTuDoanh|PriceHistory}.ashx`). Đo bằng GET trơn: khoảng 246 phiên mỗi mã (từ 12/2025), `StartDate` không kéo dài thêm; đơn vị lẫn lộn (hai nguồn bằng đồng đầy đủ, một nguồn bằng tỷ đồng).

## Options Considered

### Option A — Gọi nguồn trực tiếp khi người dùng mở biểu đồ
- **Pros:** không cần kho.
- **Cons:** mỗi lần xem tốn 3 GET tới nguồn không tài liệu; dễ bị chặn; MCP và danh sách không dùng được; không có lịch sử quá 1 năm.

### Option B — Kho bền ở Mongo, làm mới theo lịch có ngân sách; đọc chỉ từ kho
- **Pros:** số GET bị chặn trên và dự đoán được; nguồn chết thì vẫn có dữ liệu đã lưu kèm "đến ngày X"; mọi nơi đọc (biểu đồ, MCP) cùng một kho.
- **Cons:** thêm một collection; dữ liệu trễ tới lượt làm mới kế.

## Decision

**Chọn Option B.**
- `IDailyFlowSource` (mỗi hàm đúng một GET trơn, không StartDate, không header), cài đặt `CafefDailyFlowSource`; địa chỉ gốc từ `ExternalApis:Cafef:BaseUrl` (placeholder trong appsettings, giá trị đặt ở biến môi trường `ExternalApis__Cafef__BaseUrl`; thiếu thì nguồn tắt êm).
- `CafefFlowParser` chuẩn hoá về đồng đầy đủ và số cổ phiếu (tỷ đồng × 1e9), khoá bằng bản chụp thật của test. Trang sai dạng hoặc `Success` khác true là ném lỗi, không trả một phần.
- `DailyFlowBar`: số CHƯA điều chỉnh; trường thiếu là null; gộp ba nguồn theo ngày bằng hàm thuần (bỏ qua, không điền 0, ngày thiếu ở một phía); gộp vào bản đã lưu theo ngày (trường mới ghi đè, trường nguồn tạm thiếu giữ bản cũ).
- Collection `daily_flow_series`, mỗi mã một bản ghi (`_id` = mã), PascalCase, Decimal128, tối đa 600 phiên.
- (Thay đổi: xem Cập nhật 2026-11-29) Làm mới CHỈ ở job giá có sẵn (cùng đường với lấy trước chuỗi giá), CHỈ sau 15:30 giờ Việt Nam (đồng hồ phiên của ADR-0022), mỗi mã tối đa một lần mỗi ngày giao dịch. Mã theo dõi: VN30 + mọi watchlist + vị thế mở, tối đa 60. Lần đầu một mã: tối đa 2 trang × 3 nguồn; các lần sau 1 trang nhỏ × 3 nguồn (trang hai chỉ khi trang một không chạm ngày đã lưu).
- Ngân sách: trần 200 GET mỗi ngày Việt Nam, đếm bền ở `job_state` (nguyên tử). Hết ngân sách hoặc gặp lỗi nguồn là dừng lượt, không thử lại trong lượt. Mã chỉ được ghi khi cả ba nguồn xong.
- Không có đường đọc API trong F1 (không thể trả 500 vì nguồn chết). Phần đọc dành cho F2 sẽ chỉ đọc kho, kèm "dữ liệu dòng tiền đến ngày X" và ẩn êm khi nguồn tạm không có.

## Cập nhật F2a (2026-11-29): đường đọc đầu tiên

- Kho giờ có người đọc: `GetTechnicalSeriesQueryHandler` đọc `IDailyFlowStore.GetAsync` (chỉ kho, không bao giờ gọi nguồn) và ghép theo NGÀY vào chuỗi kỹ thuật: `foreignNetVal`, `propNetVal`, `putThroughVal` (đồng đầy đủ, chưa điều chỉnh, cùng độ dài với `dates`), kèm `flowStatus` (`ok` | `none` | `unavailable`), `flowAsOf` và `flowNote`.
- Ngày thiếu ở một phía là null, không bao giờ 0 (đã ghim bằng test). Kho đọc lỗi thì `unavailable` và chuỗi giá vẫn nguyên (không bao giờ 500); mã chưa có bản lưu thì `none`. Lỗi huỷ bỏ của người gọi vẫn được ném lại.
- `flowNote` (cũng nằm trong mô tả MCP) bắt buộc đi kèm mọi nơi trích dẫn: đây là AI đã giao dịch, không phải ai đúng; khối ngoại ròng thường lẫn ETF và cơ cấu chỉ số, tự doanh có thể là tạo lập thị trường/phòng hộ.
- Biểu đồ: ba tầng cuối của nhóm 💰 Dòng tiền (khối ngoại ròng, tự doanh ròng, thoả thuận; tỷ đồng) chỉ khi `flowStatus = ok`; trạng thái khác thì một ghi chú êm. Chưa có phát hiện phân kỳ hay thẻ (F2b, sau hiệu chỉnh).

## Cập nhật (2026-11-29): làm mới có job riêng (đã thay bởi Cập nhật lần hai)

- Quyết định "làm mới CHỈ ở job giá" sai trên môi trường thật: cron job giá là `*/15 2-7 * * 1-5` UTC (09:00-14:45 giờ Việt Nam), còn warmup chỉ làm việc sau 15:30 giờ Việt Nam, nên lượt gọi cuối job giá luôn trả "before-close" và kho không bao giờ đầy.
- Nay làm mới do endpoint riêng `POST /internal/jobs/daily-flow` kích hoạt (cùng xác thực OIDC của `InternalJobsController`), chỉ gọi `IDailyFlowWarmup.RunAsync`. Cron đề xuất `*/15 8-10 * * 1-5` UTC (15:00-17:45 giờ Việt Nam): hai lượt đầu bị cổng giờ chặn, còn 10 lượt x 8 mã = 80 >= 60 mã theo dõi.
- Giữ nguyên: lượt gọi ở cuối job giá (vô hại, bị cổng chặn), cổng 15:30, mỗi mã một lần mỗi ngày, trần 200 GET, không đổi cấu hình nào.

## Cập nhật lần hai (2026-11-29): kéo dài lịch job giá, không thêm job lịch

- Thay lựa chọn "job lịch riêng" của mục trên: Cloud Scheduler free tier chỉ có 3 job (prices, snapshot, exchange-rate; ADR-0001, ADR-0019 "Warm-up A"), và ADR-0019 đã chọn gắn việc làm mới vào job giá. Nên chủ hệ thống kéo dài lịch job giá thành `*/15 2-10 * * 1-5` UTC (09:00-17:45 giờ Việt Nam) để lượt làm mới dòng tiền nằm sẵn trong job giá chạy được sau 15:30 (10 lượt x 8 mã = 80 >= 60 mã theo dõi).
- Endpoint `POST /internal/jobs/daily-flow` giữ lại, chỉ để kích hoạt tay hoặc khi có gói trả phí; không có lịch riêng.
- Hệ quả phụ: sau giờ đóng cửa job giá vẫn kiểm tra cắt lỗ và mục tiêu theo giá đóng cửa (mỗi cảnh báo vẫn bắn đúng một lần), và lượt làm ấm tín hiệu của ADR-0019 chạm trần 30 lệnh gọi mỗi ngày sớm hơn vì có thêm 12 lượt mỗi ngày (36 thay vì 24).

## Cập nhật lần ba (2026-11-29): nguồn lặng lẽ chặn cỡ trang, lấy ngược thích ứng

- Đo trên môi trường thật: CafeF lặng lẽ chặn `PageSize` ở **30** cho GDKhoiNgoai và PriceHistory (xin 150 vẫn trả 30 dòng, `TotalCount` 246/244); GDTuDoanh không bị chặn. Lấy ngược cũ xin 2 trang × 150 nên khối ngoại và thoả thuận chỉ có 60 phiên (từ 04/09) trong khi tự doanh có 246, và `covered` tính theo cỡ xin chứ không theo cỡ thật nên cũng sai. Tám mã trên môi trường thật (ACB BCM BID BVH CTG FPT GAS GVR) bị lưu thiếu.
- **Cỡ trang thích ứng**: chỉ ở TRANG MỘT của lấy ngược, nếu số dòng trả về < cỡ xin và < `TotalCount` thì cỡ thật = số dòng đó; chỉ số trang, `covered` và số trang đều tính theo cỡ thật. Số trang = ceil(`BackfillTargetRows` 260 / cỡ thật), chặn cứng bởi `MaxPagesPerSource` 10. Trang rỗng thì dừng. Làm mới hằng ngày không đổi.
- **Dấu phiên bản** `BackfillVersion` trên chuỗi đã lưu (thiếu trường đọc ra 0) nên chuỗi lưu thiếu tự được lấy lại mà không cần ghi tay vào DB; gộp giữ nguyên các ngày đã có. Ba giá trị: **0** (thiếu hoặc chưa từng lấy ngược) đến hạn ngay như mã chưa từng lưu; **1** = MỘT PHẦN; **2** = đủ. Chỉ đóng dấu 2 khi MỌI nguồn đã phủ hết min(`TotalCount`, `BackfillTargetRows`); nếu trần số trang chạm trước (ví dụ nguồn bị chặn ở 20 dòng mỗi trang) thì lưu phần lấy được với dấu 1 và log Warning "partial backfill {mã}: {số dòng}/{mục tiêu}". Dấu 1 đến hạn theo luật thường (mỗi ngày giao dịch một lần) nhưng vẫn lấy ngược theo trang đầy đủ, nên một nguồn bị chặn dai dẳng tốn nhiều nhất một lần lấy ngược mỗi ngày, không bao giờ thành vòng lặp; khi nguồn nới trần thì lần sau tự đóng dấu 2.
- **Giới hạn mỗi lượt**: một lần lấy ngược khoảng 20 GET và tất cả-hoặc-không, nên `BackfillSymbolsPerRun` 4 (làm mới thường vẫn theo `SymbolsPerRun` 8), và chỉ bắt đầu khi ngân sách ngày còn lại (`IFlowCallBudget.GetUsedAsync`) không ít hơn `BackfillCallEstimate` 20; không đủ thì bỏ qua các lần lấy ngược (làm mới thường vẫn chạy), nếu không làm được gì thì ghi chú `budget-low` (biên: còn đúng 20 thì bắt đầu, còn 19 thì từ chối).
- **Hạn bắt đầu** `BackfillStartDeadlineSeconds` 75: job có hạn 120 giây (ngắt trong thì trả 200 với ghi chú `timed-out`), mà một lần lấy ngược có thể mất hàng chục giây. Khi một lượt đã chạy từ 75 giây trở lên thì không bắt đầu thêm mã nào nữa (cả lấy ngược lẫn làm mới thường, vì làm mới cũng có thể chờ nguồn cả chục giây); mã đang làm dở vẫn làm xong. Ghi chú kết quả: `ok` nếu đã làm được ít nhất một mã, `time-low` nếu chưa làm được mã nào (cùng `budget-low`, `not-configured` cho các lý do dừng khác).
- Hệ quả: lấp đầy 60 mã mất khoảng 6 ngày giao dịch (60 mã x 20 GET trong trần 200 mỗi ngày). Bài học: nguồn không tài liệu có thể lặng lẽ chặn cỡ trang, luôn đối chiếu số dòng với `TotalCount`.

## Cập nhật lần bốn (2026-11-29): theo dõi theo mối quan tâm, lấy theo yêu cầu

- **Tập theo dõi theo tầng** (tối đa 60, tầng cao bị cắt trước): (1) vị thế đang mở, (2) mọi watchlist chưa xoá, (3) mã có người xem hoặc yêu cầu trong 14 ngày gần đây (mới nhất trước). **Rổ VN30 bị bỏ** khỏi `FlowTrackedSymbols`: một người dùng không cần dòng tiền của cả rổ. Hệ quả: bằng chứng cho F3 (phát hiện phân kỳ, thẻ) sẽ cần dựng lại một rổ riêng để hiệu chỉnh, không dựa vào tập theo dõi này.
- **Mối quan tâm** lưu ở một kho nhỏ `flow_symbol_interest` (`_id` = mã, `lastViewedAt`, `requestedAt`; không có trường theo người dùng vì kho dòng tiền cũng chia sẻ theo mã). `GetTechnicalSeriesQueryHandler` ghi `lastViewedAt` chỉ khi giá trị đang lưu cũ hơn một ngày (không có một lần ghi cho mỗi request) cho mã có chuỗi giá và có dạng mã hợp lệ. Nếu mã CHƯA CÓ dữ liệu dòng tiền thì ghi thêm `requestedAt` (một lần mỗi ngày lịch VN) và trả `flowStatus = "pending"` kèm lời nhắn; không ghi nhận được thì giữ `none`. Lỗi kho này không bao giờ làm hỏng chuỗi giá.
- **Không lấy trong request**: Cloud Run hạn chế CPU sau khi trả lời nên một lượt lấy nền sẽ bị đói; yêu cầu chỉ được GHI, lượt làm mới kế tiếp (tối đa ~15 phút trong giờ làm việc) mới lấy.
- **Thứ tự làm mới**: mã đã yêu cầu mà chưa có dữ liệu đứng ĐẦU (kể cả tầng ba), rồi theo tầng, rồi mã chưa có bản lưu hoặc chưa lấy đủ, rồi cũ nhất.
- **Ngoại lệ trước giờ đóng cửa**: người dùng đang chờ nên không đợi đến 15:30. Trong ngày giao dịch TRƯỚC 15:30, lượt làm mới VẪN chạy nhưng chỉ cho mã vừa là đã yêu cầu vừa ở phiên bản lấy ngược 0 (chưa có dữ liệu), ở chế độ lấy ngược, và bỏ mọi hàng có ngày là hôm nay (giờ VN) vì mới có nửa phiên. `refreshedAt` vì thế còn trước mốc đóng cửa của hôm nay, nên lượt làm mới thường sau 15:30 thêm hàng hôm nay. Mọi mã khác vẫn bị cổng "before-close" chặn. Ngân sách ngày, `BackfillSymbolsPerRun`, hạn bắt đầu 75 giây và `not-configured` áp dụng nguyên vẹn.

### Vòng 1 của review (2026-11-29): mã lỗi không chặn cả lượt, chỗ dành riêng cho mã được yêu cầu

- **Một mã lỗi không chặn cả lượt**: mã nào cũng có thể lỗi nguồn (mã mới, trang hỏng), và mã chưa có dữ liệu được xếp ĐẦU nên một mã hỏng sẽ đứng đầu mọi lượt và chặn tất cả. Nay lỗi nguồn của MỘT mã ghi dấu `daily-flow-fail:{ngày VN}:{mã}` vào `job_state` (cùng kho và cùng kiểu khoá với bộ đếm ngân sách `daily-flow:{ngày}`, không đổi schema, tự hết tác dụng khi sang ngày VN mới), lượt đi tiếp mã kế; mã bị đánh dấu bị bỏ qua tới hết ngày VN và ngày mai thử lại. Dấu được đọc MỘT lần mỗi lượt. Chỉ khi HAI mã lỗi LIÊN TIẾP (bộ đếm trong bộ nhớ, về 0 khi một mã thành công) lượt mới dừng với `source-failed`. GET đã gửi cho mã lỗi vẫn trừ ngân sách và vẫn nằm trong số GET báo cáo. Kho dấu hỏng thì lượt chạy như cũ (không dấu), không làm hỏng lượt.
- **Chỗ dành riêng cho mã được yêu cầu**: `FlowTrackedSymbols.GetAsync` để tầng một và hai lấy tối đa `max − min(5, số mã được yêu cầu chưa nằm ở tầng một hay hai)`, rồi tầng ba (mã đã yêu cầu trước, rồi lần quan tâm gần nhất) lấp phần còn lại. Không có yêu cầu thì hai tầng vẫn giữ đủ 60 chỗ. **Giới hạn**: khi hai tầng đầy và có hơn 5 yêu cầu mới, phần dư phải chờ tới khi có chỗ (một mã được yêu cầu vẫn nhận `pending` nhưng chưa được theo dõi). Phương án "chỉ báo pending nếu đã được theo dõi" bị loại vì handler phải quét toàn bộ giao dịch và watchlist ở mỗi request và vẫn có đua.

## Consequences

**Positive:** số GET có trần cứng; nguồn chết không làm hỏng job giá hay trang nào; dữ liệu thô có thể dùng lại cho nhiều tính năng.

**Negative / trade-offs:** phụ thuộc vào ajax không tài liệu (có thể đổi dạng hoặc chặn bất kỳ lúc nào; parser nghiêm khắc nên đổi dạng sẽ làm dừng êm chứ không ghi sai); chỉ ~1 năm lịch sử nên các kiểm chứng sau này nhiều loại sẽ "chưa đủ mẫu"; backfill 60 mã × 6 GET trải nhiều ngày trong trần 200.

**Cập nhật (2026-11-29): chẩn đoán cấu hình.** Địa chỉ gốc đọc qua `CafefSourceConfig.TryResolveBaseAddress`: bóc ở hai đầu khoảng trắng, ký tự điều khiển, ký tự định dạng ẩn (BOM, ZWSP, ZWNJ, ZWJ, word joiner) và mọi kiểu dấu nháy (kể cả nháy cong và dấu huyền); sau khi phân tích, host phải là tên DNS thuần ASCII (ký tự ẩn nằm GIỮA host không bị vá êm mà bị từ chối). Lý do: ok, missing, placeholder, not-absolute, invalid-host. Khởi động log một dòng chỉ có host (kèm số ký tự ẩn đã bóc nếu có) hoặc lý do kèm độ dài và số ký tự không ASCII của giá trị thô, không bao giờ in giá trị. `IDailyFlowSource.IsConfigured` là false khi nguồn không có địa chỉ gốc: lượt làm mới trả ghi chú `not-configured` ngay sau các kiểm tra tắt và chưa đến giờ đóng cửa, TRƯỚC khi đọc mã theo dõi hay kho và không đụng tới ngân sách, thay vì ném `InvalidOperationException` rồi bị gộp vào `source-failed`.

**Việc cần làm trước khi triển khai:** đặt biến môi trường `ExternalApis__Cafef__BaseUrl` (địa chỉ gốc CafeF) trên Cloud Run; chưa đặt thì kho không được làm mới (không lỗi).
