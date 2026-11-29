# ADR-0027 — Provider số liệu doanh nghiệp hỏng phải ra tiếng: phân loại lỗi từng khối, đếm theo số mã phân biệt, kênh cảnh báo vận hành tách khỏi cảnh báo người dùng

- **Status:** Accepted (số ADR tạm, root đánh số lại khi merge)
- **Date:** 2026-11-29
- **Related plan:** `docs/plans/p1-provider-fail-loudly.md` (Phần A)
- **Affected layers:** Application (giao diện, kiểu kết quả) / Infrastructure (provider, bộ đếm, kênh log) / Api (đăng ký DI, cấu hình)

## Context

`HmoneyComprehensiveDataProvider` có 10 hàm lấy dữ liệu, tất cả đều kết thúc bằng `catch (Exception) { LogWarning; return null; }`. Giá trị `null` gộp bốn tình huống rất khác nhau: nguồn đổi cấu trúc (JSON lệch hợp đồng), vỏ rỗng (đổi tên khoá, parse trót lọt nhưng mọi field null), nguồn lỗi nhất thời, và mã thật sự không có khối dữ liệu đó. Giao diện chỉ thấy "không lấy được dữ liệu", nên lệch hợp đồng trông y hệt "công ty này không có số liệu"; lỗi sau PR #158 sống nhiều tháng và chỉ lộ tình cờ qua log của một server còn sót lại.

Ràng buộc: người dùng không được thấy gì khác đi (`unavailableSections` giữ nguyên); không đụng `AlertEvaluationService` (cảnh báo giá và danh mục của người dùng); không sửa ba provider Hmoney còn lại; phần Telegram (Phần B) thuộc việc khác và chỉ cần cắm vào một giao diện.

## Options Considered

### Option A — Chỉ nâng mức log lên Error ở 10 chỗ catch
- **Pros:** gần như không tốn công.
- **Cons:** vẫn không phân biệt được drift với lỗi nhất thời; một mã lạ cũng ra Error nên ồn; không bắt được vỏ rỗng vì không có exception nào.

### Option B — Cảnh báo theo từng lần gọi lỗi
- **Pros:** đơn giản.
- **Cons:** cache 15 phút theo mã và hai đường gọi (panel, MCP) làm tần suất không đều; một mã thiếu dữ liệu cũng bắn; ồn rồi bị tắt, tệ hơn hiện tại vì tưởng đã có giám sát.

### Option C — Phân loại kết quả từng khối, đếm theo số mã phân biệt trong cửa sổ, kênh cảnh báo vận hành riêng
- **Pros:** chỉ bắn khi cùng một khối hỏng kiểu drift ở nhiều mã khác nhau; vỏ rỗng được bắt; kênh thay được (log trước, Telegram sau) mà không đụng provider.
- **Cons:** thêm một carrier trên `ComprehensiveStockData`, một bộ đếm trong bộ nhớ và hai giao diện; diff đổi kiểu trả về của 10 hàm khá lớn (làm cơ học, tách commit).

## Decision

**Chọn Option C.**

- `SectionFailure { None, NoData, ContractDrift, Upstream }` và `SectionOutcome<T>(Value, Failure, Detail)`. `JsonException` là `ContractDrift`; HTTP lỗi và timeout là `Upstream`; trả 200 mà không có dữ liệu cho mã là `NoData`. `OperationCanceledException` chỉ được ném lại khi `ct.IsCancellationRequested` (người dùng đóng tab) và không tính vào bộ đếm nào; hết hạn của `HttpClient` (TaskCanceledException khi `ct` chưa huỷ) là `Upstream`.
- `IComprehensiveStockDataProvider.GetComprehensiveFetchAsync` trả `ComprehensiveFetch` (dữ liệu, có thể null, kèm lỗi từng khối): khi CẢ HAI phần lõi cùng hỏng thì dữ liệu là null nhưng lỗi vẫn tới query và sổ, vì lệch hợp đồng toàn phần là ca phải ra tiếng nhất. `GetComprehensiveDataAsync` giữ nguyên hành vi (null) cho hai nơi dùng còn lại.
- Provider điền `ComprehensiveStockData.SectionFailures` (khối, loại lỗi, chi tiết ngắn, không stack trace). Carrier này KHÔNG được xuất hiện ở bất kỳ DTO REST hay MCP nào (test khoá danh sách trường).
- Vỏ rỗng được phát hiện ở tầng query bằng vị từ `HasAnyValue` sẵn có (không nhân đôi vị từ sang provider): parse được mà `HasAnyValue` sai thì nâng lên `ContractDrift`.
- `IProviderHealthTracker.Record(section, failure, symbol, detail)` cài bằng `IMemoryCache` và `TimeProvider`, đăng ký singleton. Bắn khi cùng một khối ở trạng thái `ContractDrift` với ít nhất `DriftDistinctSymbols` mã phân biệt trong `WindowHours` giờ; mặc định 3 mã và 6 giờ, đọc từ mục cấu hình `ProviderHealth`, kẹp trong 2 đến 50 mã và 1 đến 48 giờ để cấu hình sai không tắt cảnh báo trong im lặng. Dấu "đã bắn" được ghi NGAY sau khi qua cổng và TRƯỚC khi gửi, để hai request song song cùng vượt ngưỡng không bắn đôi. `Upstream` không bao giờ bắn theo ngưỡng này.
- `IOpsAlertChannel.SendAsync(OpsAlert)`; bản mặc định `LogOpsAlertChannel` ghi `Error`. Lỗi của chính kênh bị nuốt (không làm hỏng request) và ghi log ở mức khác.
- Chỉ query `GetCompanyFundamentals` ghi vào bộ đếm. Provider còn hai nơi dùng khác (`AiAssistantService`, `RiskCalculationService`); hai nơi đó KHÔNG nuôi bộ đếm. Chấp nhận: query là nơi duy nhất thấy vỏ rỗng, và panel lẫn MCP đều đi qua query, nên drift vẫn lộ ra.

## Consequences

**Positive:**
- Lệch hợp đồng lần sau ra tiếng ngay khi đủ ba mã, thay vì sống nhiều tháng.
- Phần A hữu ích ngay cả khi chưa có Telegram: drift ra `Error` có tên khối và mã, không lẫn trong hàng nghìn dòng `Warning`.
- Thêm kênh khác chỉ là thêm một bản cài và một dòng DI.

**Negative / Trade-offs:**
- Bộ đếm nằm trong bộ nhớ một tiến trình: khởi động lại hoặc nhiều instance làm đếm lại từ đầu (chấp nhận, ngưỡng thấp).
- Hai nơi dùng provider khác không nuôi bộ đếm; drift chỉ xuất hiện ở đó thì không báo.
- `Upstream` không có cảnh báo; nếu cần phải thêm ngưỡng riêng, cao hơn và cửa sổ dài hơn.
- `IMemoryCache.GetOrCreate` không nguyên tử: hai request đầu tiên đồng thời có thể làm mất một lần đếm lúc tạo trạng thái. Chấp nhận với ứng dụng một chủ; ngưỡng là số mã phân biệt trong một cửa sổ nên mất một lần đếm hiếm khi đổi kết quả.
- Hạn tuyệt đối 2× cửa sổ làm trạng thái đặt lại khi lệch kéo dài liên tục, nên cảnh báo nhắc lại tối đa khoảng một lần mỗi 2 cửa sổ. Chấp nhận như một giới hạn tần suất tự nhiên.
- Luật vỏ rỗng của khối `company` có thể báo giả với một mã thưa dữ liệu hợp lệ. Theo dõi ở bước chạy thật chỉnh ngưỡng của kế hoạch.
- Ngưỡng 3 mã trong 6 giờ đặt trên giấy, chưa đo; kế hoạch yêu cầu chạy thật vài ngày với kênh log trước khi nối Telegram.

**Follow-ups:**
- Phần B (Telegram) thuộc FIFO #25 PR-C: chỉ cài `IOpsAlertChannel` và đăng ký DI.
- Nhân rộng sang `HmoneyMarketDataProvider`, `HmoneyGoldPriceProvider`, `HmoneyBankRateProvider` sau khi đo mức ồn thực tế.

## References

- Plan: `docs/plans/p1-provider-fail-loudly.md`
- PR: #161 (kế hoạch); PR của phần A điền sau khi mở
