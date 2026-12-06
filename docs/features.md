# Investment Mate v2 — Tài liệu Tính năng

> **Cập nhật lần cuối:** 2026-08-12
> **Trạng thái:** Phase 7 đang tiếp tục + P0.7 (Campaign Review) + P1-P4 (Post-Trade Review, Stress Test, Bollinger/ATR, Risk Budget) + Symbol Timeline (P7) + Tài chính cá nhân (Tier 3) + Thesis-driven Plan Discipline (Vin-style)
> **Xem thêm:** [AI Integration — Tài liệu kỹ thuật chi tiết](ai-integration.md)

---

## Tổng quan các Phase

| Phase | Tên | Trạng thái | Branch |
|:---:|-----|:---:|--------|
| 1–2 | Nền tảng & Workflow | ✅ Done | `master` |
| 3–4 | Charts & Links | ✅ Done | `master` |
| 5 | Auto-fill, Risk & Compound | ✅ Done | `feature/phase5-autofill-risk-compound` |
| 6 | Trade Plan Template | ✅ Done | `feature/phase6-trade-plan-template` |
| 7 | UX Improvements & Thuật ngữ | 🔄 In Progress | `feature/phase7-improvements` |

---

## Phase 1–2: Nền tảng & Workflow

### Wizard Giao dịch (`/trade-wizard`)

Flow 5 bước dẫn dắt giao dịch có kỷ luật:

| Bước | Nội dung | Ghi chú |
|:---:|---------|---------|
| 1 | Chọn Chiến lược | Tùy chọn, bỏ qua được |
| 2 | Lập Kế hoạch | Entry/SL/TP + Position Sizing realtime |
| 3 | Checklist | 8 mục (5 bắt buộc) → GO/NO-GO |
| 4 | Xác nhận & Ghi GD | Tóm tắt + gọi API tạo trade |
| 5 | Nhật ký | Để trống; chỉ ghi một mục PreTrade (JournalEntry) khi người dùng điền ít nhất một ô — không mặc định Bình tĩnh/5 (FIFO #35 J1) |

**Enforcement:** Không thể sang bước tiếp nếu chưa đủ điều kiện.
**Component:** `trade-wizard.component.ts`
**Services dùng:** `StrategyService`, `TradeService`, `RiskService`, `JournalService`, `MarketDataService`

---

### Dashboard Cockpit (`/dashboard`)

**Bố cục ba vùng (2026-11-28, Home PR3):** `Hôm nay` (patience hero → decision queue → discipline) · `Tài sản` (hero "Tổng quan đầu tư" kèm bộ chọn khung thời gian ở trong + `app-networth-summary` cạnh nhau từ 1280px, `min-[1280px]:grid-cols-2`; rồi thẻ Lãi kép gập, mặc định thu gọn, không lặp số CAGR) · `Theo dõi` (watchlist + daily routine, danh mục + vị thế). Dưới 1024px một cột. Đã bỏ nút "+ Tạo Danh mục mới" ở header. Không thêm dữ liệu/API.

**Summary cards:** Tổng Giá trị, Đã Đầu tư, Tổng Lãi/Lỗ, CAGR

**Compound Growth Tracker:**
- CAGR hiện tại (tính từ equity curve hoặc ước tính từ P&L)
- Đặt mục tiêu CAGR + kỳ hạn → so sánh Thực tế vs Mục tiêu
- Ước tính vốn sau 5/10/20 năm
- Progress bar % đạt mục tiêu

**Mini Equity Curve:**
- Line chart Chart.js, hiển thị khi có đủ snapshot data
- Range filter: 30D / 90D / 1Y / All

**Risk Alert Banner:**
- Stop-loss proximity (≤5% → warning, ≤2% → danger)
- Drawdown (sửa 2026-12-05 cho khớp mã; không có biểu ngữ cảnh báo drawdown riêng): Risk Dashboard thẻ sức khoẻ có ba dòng "Drawdown thấp / trung bình / cao" theo drawdown hiện tại cố định (>8% vàng, >15% đỏ; `risk-dashboard.component.ts:723-728`), còn "Drawdown hiện tại" là tên của ô giới hạn so với `maxDrawdownAlertPercent` người dùng đặt trong Hồ sơ rủi ro (`:710-713`); trang `/risk` tô đỏ drawdown TỐI ĐA (lịch sử) khi >10% (`risk.component.ts:51`); điểm sức khoẻ ở header trừ 15 khi drawdown tối đa >10% và 30 khi >20%, tính cho từng danh mục (mỗi danh mục vượt ngưỡng trừ một lần, cộng dồn; `header.component.ts:253-255`)
- **Cảnh báo tập trung danh mục** (positionSizePercent > maxPositionSizePercent từ Risk Profile)

**Market Overview Strip (v2.9):** 4 index cards (VN-INDEX, VN30, HNX, UPCOM) — giá, %, KL — dữ liệu real-time từ 24hmoney

**Vị thế nổi bật (v2.8):** Top 6 positions theo giá trị, hiện symbol/SL/qty/P&L%, link đến `/positions`

**Portfolio List:** Vốn ban đầu, giá trị hiện tại, P&L, performance progress bar

---

### Trade Plan (`/trade-plan`)

> **Tài liệu chi tiết:** [Trade Plans — Tài liệu chi tiết](trade-plans.md)

Module lập kế hoạch giao dịch đầy đủ: Auto-fill giá, Position Sizing, Checklist 13 mục, Multi-lot (ScalingIn/DCA), Exit Targets, **Scenario Playbook** (kịch bản nâng cao với decision tree + tự động đánh giá), Template save/load, Risk enforcement, Order Sheet.

**Advanced Position Sizing (5 mô hình):**
- **Cố định % rủi ro** (có sẵn): `Size = (Vốn × %Risk) / RiskPerShare`
- **Theo ATR**: `Size = (Vốn × %Risk) / (N × ATR)` — tự điều chỉnh theo biến động
- **Kelly Criterion**: Half-Kelly, cap 25% — sizing tối ưu dựa trên win rate và avg win/loss
- **Turtle (1 unit)**: `1 Unit = 1% Vốn / ATR` — thêm tối đa 3 unit nếu lời
- **Điều chỉnh biến động**: Scale theo ATR percentile (ATR thấp → tăng size, ATR cao → giảm size)
- Bảng so sánh tất cả mô hình: số CP, % danh mục, rủi ro. Click chọn để áp dụng.
- API: `POST /api/v1/risk/position-sizing`
- Trang riêng `/position-sizing` đã gỡ (2026-12-06): địa chỉ chỉ còn chuyển hướng sang `/trade-plan`; tính cỡ vị thế nằm trong Kế hoạch giao dịch và Wizard GD.

**Advanced Stop Loss (5 phương pháp):**
- **Cố định (nhập tay)**: Nhập SL trực tiếp
- **ATR Stop Loss**: `Entry ∓ k × ATR(14)`, k = 1.5 (ngắn hạn) / 2.0 (trung hạn) / 3.0 (dài hạn)
- **Chandelier Exit**: `HighestHigh(22) - 3×ATR` (mua) hoặc `LowestLow(22) + 3×ATR` (bán)
- **MA Trailing**: EMA(21) làm SL floor
- **Hỗ trợ/Kháng cự gần nhất**: Swing low (mua) hoặc Swing high (bán)
- Pill selector dưới ô SL, hỗ trợ cả Buy/Sell direction
- ATR multiplier selector: 1.5×/2×/3× với gợi ý ngắn/trung/dài hạn

**Strategy Templates (16 mẫu, 7 có P5 data):**
- 7 chiến lược kỹ thuật có đầy đủ: R:R, SL%, SL method, ATR multiplier, sizing model
- Scalping (SL 1.5%, R:R 1.5), Day Trading (ATR×1.5, R:R 2), Swing Trading (Hỗ trợ, R:R 2), Position Trading (Chandelier, R:R 3, Turtle), Breakout (Hỗ trợ, R:R 2), Mean Reversion (ATR×1.5, Volatility), Momentum (MA Trailing, R:R 2)
- Chọn template → tự động set SL method, R:R, SL% trong Trade Plan
- Template detail hiển thị badges: R:R, SL%, SL method, sizing model

**Dynamic Checklist (P6):**
- Checklist thay đổi theo `timeFrame` của chiến lược (Scalping/DayTrading/Swing/Position)
- Mỗi timeFrame có checklist items khác nhau cho phân tích kỹ thuật
- **Multi-Timeframe Gate**: Bắt buộc xác nhận xu hướng khung lớn (Daily/Weekly/Monthly) tùy strategy
- **Weighted scoring**: item weight 1-3 (●3 bắt buộc, ●2 quan trọng, ●1 tham khảo)
- GO/NO-GO: cần tất cả ●3 items + tổng điểm ≥ 70%
- Progress bar + chi tiết thiếu khi chưa đủ điều kiện

---

## Phase 3–4: Charts & Links

### Analytics (`/analytics`)

Tabs:
1. **Overview** — Bar chart P&L theo cổ phiếu, Donut chart phân bổ, Top Holdings table, Risk Metrics
2. **Trade Statistics** — Win rate, Profit Factor, Expectancy, Gross P&L
3. **Equity Curve** — Line chart ngày/giá trị (tension 0, nhãn trục không lặp), bảng daily return/cumulative return **+ Tiền mặt / Đầu tư / Lãi-lỗ chưa thực hiện** (FIFO #34 PR-B: gộp trang Lịch sử snapshot vào đây; tooltip có đủ cột; bấm điểm → `/snapshots?portfolioId&date=YYYY-MM-DD` ngày UTC; Analytics đọc `?portfolioId&tab=`). Thẻ Tổng lợi nhuận ghi rõ "Tất cả danh mục". Trang `/snapshots` chỉ còn Tra cứu ngày + So sánh (bỏ tab Timeline và hộp chi tiết), có liên kết sang Equity Curve
4. **Monthly Returns** — Matrix năm × tháng, color-coded

**Services:** `PnlService`, `AnalyticsService`, `AdvancedAnalyticsService`

---

### Market Data (`/market-data`)

**Nguồn dữ liệu:** 24hmoney.vn API (real-time, cache IMemoryCache TTL 15s configurable)

- **Chỉ số thị trường**: Overview 4 index (VN-INDEX, VN30, HNX, UPCOM) — giá, thay đổi, KL, GT, NN mua/bán
- **Tra cứu cổ phiếu chi tiết**: Company info, giá OHLC, trần/sàn/tham chiếu, order book 3 mức (bid/ask), giao dịch nước ngoài, biến động giá (1D/1W/1M/3M/6M)
- **Tìm kiếm mã**: Autocomplete từ danh sách ~1800 công ty (cache 30 phút), debounce 300ms
- **Top biến động**: Tab HOSE/HNX/UPCOM, bảng mã biến động mạnh nhất
- **Bảng giá nhanh**: Nhập nhiều mã, xem giá close + KL; nhớ danh sách lần trước (localStorage `imv2.quickBoard.symbols`) và chip "Gợi ý xem nhanh hôm nay" (vị thế đang nắm, kế hoạch đang mở, từng danh sách theo dõi)
- **Lịch sử giá**: Khoảng thời gian tùy chọn, bảng OHLCV
- **Phân tích kỹ thuật (Smart Signals)**: Auto phân tích 10 chỉ báo:
  - **Xu hướng:** EMA(20/50/200), ADX(14) + DI (trending/sideway/strong_trend)
  - **Động lượng:** RSI(14), MACD(12,26,9), Stochastic(14,3,3)
  - **Khối lượng:** Volume ratio, OBV (dòng tiền vào/ra), MFI(14) (quá mua/quá bán có volume)
  - **Biến động:** Bollinger Bands(20,2) (squeeze/breakout), ATR(14)
  - **Hỗ trợ/Kháng cự:** Swing high/low, Fibonacci Retracement/Extension
  - **Biểu đồ theo nhóm (2026-11-24):** bấm một trong 6 nút nhóm (thanh phía trên biểu đồ; khi màn hình ≥1024×800 thanh + biểu đồ dính dưới header khi cuộn các thẻ) để vẽ chỉ báo của khối đó lên biểu đồ nến (EMA/Bollinger/mốc giá đè lên nến; RSI, MACD, Stochastic, ADX, ATR, OBV, MFI, khối lượng ở các tầng dưới, chung trục thời gian và crosshair). Mỗi lần một nhóm; chuỗi lấy từ `GET /market/stock/{symbol}/analysis/series`, điểm cuối khớp thẻ
  - Tín hiệu tổng hợp 10 chỉ báo: Mua mạnh/Mua/Chờ/Bán/Bán mạnh. Gợi ý giao dịch (entry, SL, TP, R:R). **Cắt lỗ = min(max(hỗ trợ thứ 2, entry − 2×ATR14), entry − 1×ATR14)** (2026-11-28, `TradeSuggestionCalculator`): cách giá vào 1–2 ATR (hỗ trợ 2 sát hơn 1 ATR thì kéo ra 1 ATR, tránh R:R ảo); thiếu ATR thì luật cũ (hỗ trợ thứ 2 hoặc −5%); cắt lỗ ≤ 0 hoặc ≥ entry thì không gợi ý. `suggestedStopLossMethod` (`support2`/`atr2x`/`atr1x`/`percent5`) có trên API, MCP `get_technical_analysis` và hiện cạnh mức cắt lỗ; R:R < 1 hiện ghi chú "R:R thấp — không đủ hấp dẫn". Link "Tạo Trade Plan từ gợi ý". Tín hiệu cũng hiển thị trên Watchlist.
- **Điểm Confluence (0-100)**: Tổng hợp trọng số 5 nhóm: Xu hướng 30%, Động lượng 25%, Khối lượng 20%, Biến động 15%, Vị trí giá 10%. Hiển thị progress bar + đánh giá tích cực/tiêu cực/trung tính.
- **Trạng thái thị trường**: Phân loại tự động dựa trên ADX — Xu hướng rất mạnh (≥40) / Có xu hướng (≥25) / Đi ngang (<25). Gợi ý chiến lược: Trend Following hoặc Mean Reversion.
- **Phát hiện phân kỳ (Divergence)**: Auto-detect phân kỳ RSI và MACD so với giá. Phân kỳ tăng (bullish) = giá thấp hơn nhưng RSI/MACD cao hơn. Phân kỳ giảm (bearish) = ngược lại. Hiển thị alert card với chi tiết RSI/MACD.

**Nhà đầu tư lão luyện dùng chỉ báo và sao nhóm (2026-11-28):** `GuideItem` có `howToRead: {how, why}[]` và `usedBy: {who, how, why, source, note?}[]` (rỗng thì phải có `noUsers`); spec bắt buộc mọi mục có lý do và mọi nhà đầu tư có nguồn. Thanh nhóm có nút ☆/★ riêng (khoá localStorage `ta-group-stars`, lọc theo khoá nhóm hợp lệ, nhóm có sao lên đầu), nhóm có sao đầu tiên mở sẵn ở lần tải đầu khi URL không có `grp` (không ghi ngược lên URL; trang Thị trường chỉ mở ở lần tra cứu đầu). Nội dung phản chiếu trong `phan-tich-thi-truong.md`.

**Chú giải và hướng dẫn cho người mới trên biểu đồ chỉ báo (2026-11-24):** mỗi tầng có chú giải ô màu + tên kèm tham số + giá trị tô màu đường (phiên cuối hoặc phiên đang trỏ), tầng giá có hàng Mở/Cao/Thấp/Đóng kèm thay đổi và chú giải nến, các đường ngang có danh sách dưới biểu đồ, vạch tham chiếu có nhãn (Quá mua/Quá bán/Có xu hướng), nhãn giá cuối của từng đường trên trục. Khối "📖 Cách đọc nhóm..." dưới biểu đồ: đọc nhanh giá trị hiện tại thành câu + giải thích từng chỉ báo (là gì, nhìn trên biểu đồ, cách đọc, bẫy hay gặp), thu gọn được và nhớ trạng thái. Help "Phân tích thị trường" có mục Đọc biểu đồ cho người mới; `/help?topic=phan-tich-thi-truong` mở thẳng chủ đề.

**Cách đọc 10 chỉ báo:**

| Card | Giá trị | Ý nghĩa |
|------|---------|---------|
| **EMA (20/50)** | Xu hướng TĂNG / GIẢM | EMA20 > EMA50 = uptrend, ngược lại = downtrend |
| **RSI (14)** | 0–100 | < 30 = quá bán (cơ hội mua), > 70 = quá mua (cẩn trọng) |
| **MACD (12,26,9)** | Tín hiệu MUA / BÁN | MACD cắt lên Signal = mua, cắt xuống = bán |
| **Khối lượng** | Đột biến / Cao / Thấp | Volume spike xác nhận tín hiệu, thấp = thiếu dòng tiền |
| **Bollinger (20,2)** | Nén / Phá lên / Phá xuống | Squeeze = sắp biến động mạnh, phá dải = xu hướng mạnh |
| **ATR (14)** | Biến động cao / TB / thấp | Dùng tính SL: SL = Entry ± k × ATR (k=1.5–3) |
| **Stochastic (14,3,3)** | %K / %D, Quá mua / Quá bán | < 20 = quá bán, > 80 = quá mua. Nhạy hơn RSI, timing vào lệnh |
| **ADX (14)** | Trending / Đi ngang / Rất mạnh | > 25 = có xu hướng rõ, < 20 = sideway. +DI > -DI = hướng tăng |
| **OBV** | Dòng tiền vào / ra | OBV tăng = smart money mua, OBV giảm = smart money bán |
| **MFI (14)** | 0–100, Quá mua / Quá bán | Giống RSI nhưng tính cả volume → phản ánh dòng tiền thực tế hơn |

**Flow đọc kết hợp (khuyến nghị):**

```
Bước 1: ADX → Thị trường có xu hướng hay đi ngang?
  └─ ADX > 25 → Có xu hướng → dùng chiến lược Trend Following
  └─ ADX < 20 → Đi ngang → dùng chiến lược Mean Reversion

Bước 2: EMA + ADX DI → Hướng đi?
  └─ EMA20 > EMA50 + (+DI > -DI) → Xu hướng TĂNG → tìm MUA
  └─ EMA20 < EMA50 + (-DI > +DI) → Xu hướng GIẢM → tìm BÁN

Bước 3: RSI / Stochastic → Timing vào lệnh?
  └─ RSI pullback về 40–50 rồi bật lên (uptrend) → MUA
  └─ Stochastic < 20 + %K cắt lên %D → MUA

Bước 4: OBV / MFI → Dòng tiền có ủng hộ?
  └─ OBV rising + MFI chưa quá mua → Xác nhận ✅
  └─ OBV falling hoặc MFI > 80 → Cẩn trọng ⚠️

Bước 5: ATR → Đặt SL ở đâu?
  └─ SL = Entry - 2 × ATR (swing trading)
  └─ Bollinger Squeeze → chuẩn bị breakout, chờ hướng rồi vào
```

**Ví dụ thực tế:** Tra mã FPT, kết quả:
- ADX = 35 (trending) + +DI > -DI → **hướng tăng, xu hướng rõ**
- EMA20 > EMA50 → **xác nhận uptrend**
- RSI = 45 → **chưa quá mua, còn room tăng**
- OBV rising + MFI = 55 → **dòng tiền vào, chưa quá nóng** ✅
- ATR = 1,200đ → SL = Entry - 2 × 1,200 = Entry - 2,400đ
- → Tín hiệu tổng hợp: **"Mua"** → Click "Tạo Trade Plan từ gợi ý" → auto-fill Entry/SL/TP

**Tham chiếu công thức & chiến lược:** [`docs/references/`](references/README.md) — 3 tài liệu kiến thức nền tảng

**Quy tắc giá:** API 24hmoney trả giá cổ phiếu ÷1000 → nhân ×1000 khi mapping. Chỉ số index giữ nguyên.

**API endpoints:**

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `GET` | `/market/price/{symbol}` | Giá hiện tại (OHLCV) |
| `GET` | `/market/price/{symbol}/history` | Lịch sử giá |
| `GET` | `/market/prices?symbols=` | Bảng giá nhanh (batch) |
| `GET` | `/market/index/{symbol}` | Chi tiết chỉ số (VN-INDEX, VN30, HNX, UPCOM) |
| `GET` | `/market/overview` | Tổng quan tất cả chỉ số |
| `GET` | `/market/stock/{symbol}/detail` | Chi tiết cổ phiếu + order book |
| `GET` | `/market/search?keyword=` | Tìm kiếm mã/tên công ty |
| `GET` | `/market/top-fluctuation?floor=` | Top biến động (10=HOSE, 02=HNX, 03=UPCOM) |
| `GET` | `/market/stock/{symbol}/summary` | Biến động giá 1D/1W/1M/3M/6M |
| `GET` | `/market/stock/{symbol}/analysis/series` | Chuỗi chỉ báo theo từng phiên (18 chuỗi + nến) để vẽ biểu đồ theo nhóm; điểm cuối khớp `/analysis` |
| `GET` | `/market/stock/{symbol}/analysis` | Phân tích kỹ thuật (EMA, RSI, MACD, Stochastic, ADX, OBV, MFI, Bollinger, ATR, Volume, S&R, Fibonacci, Signal, Confluence Score, Market Condition, Divergence) |
| `GET` | `/market/{symbol}/signal-setups` | Lịch sử setup Pullback trên một mã (tối đa 4 năm giá đã điều chỉnh): số tín hiệu, lệnh mô phỏng đã đóng/mở/bỏ qua theo luật thị trường VN (T+2,5, biên độ, khoá sàn, chi phí), tín hiệu đang kích hoạt (vào/cắt lỗ/mục tiêu). Tỉ lệ thắng và EV chỉ khi ≥ 30 lệnh đã đóng; không có danh sách từng lệnh. Khối "Setup Pullback trên <mã>" nằm dưới khối phân tích trang Thị trường. **Mã thuộc VN30 có thêm `baseRate` (2026-11-28, ADR-0019):** tỉ lệ nền gộp cả rổ VN30 (k mã, n lệnh, số tháng, thắng và EV kèm khoảng 95% xấp xỉ theo bootstrap khối tháng), chỉ khi k ≥ 15, n ≥ 30, ≥ 24 tháng; không thì `baseRateReason`. Là tỉ lệ của rổ, không phải bằng chứng riêng của mã; không điền sẵn vào form kế hoạch. Chuỗi giá VN30 được lấy trước qua job `prices` (≤ 1 mã/lượt, ≤ 30 lần gọi/ngày). MCP: `get_signal_setups`. ADR-0018, ADR-0019 |
| `GET` | `/market/screener` | Sàng lọc cổ phiếu toàn thị trường theo tiêu chí (ADR-0020): `floors`, `includeUpcom`, `minAdtv`, `minPrice`, `minCap`, `minRoe`, `maxPe` (mặc định tắt), `minRs3m` (xếp hạng sức mạnh 3 tháng, mặc định 50), `skipQualityLayer`, `includeExcluded` (+ `excludedSkip`/`excludedTake`), `lookupSymbol`. Trả `passed[]` (xếp bảng chữ cái, không điểm số, kèm cờ biến động; `sector` = mã ICB của 24hmoney và `sectorName` = tên ngành, chỉ khi mã đã đối chiếu với nguồn, vắng thì chưa có tên), `unverifiedHose[]`, `excludedCounts`, `sectorCounts` (mỗi mã ngành kèm `name`), `tradeoffCount`, `status` (ok/stale/unavailable), `asOf`. Mỗi dòng đạt có thẻ chữ so với nhóm ngành cấp 1 (P/E 4 quý, ROE, vốn hoá; ADR-0024) và nút "So sánh" mở thẻ đắt/rẻ của đúng mã đó. `GET /market/{symbol}/valuation`, MCP `get_valuation_picture` (90 tool). Dữ liệu đệm theo phiên (trong phiên mỗi 60 phút, một bản sau 15:30 dùng đến 09:00 phiên sau) và lưu bền để instance mới không phải lấy lại cả thị trường. MCP `screen_stocks` (86 tool). Giao diện: trang `/screener` "Sàng lọc cổ phiếu". **Chế độ giảm (FIFO #26 PR-B, 2026-11-29):** tham số `preset` = `default` | `downturn-value` ("Thị trường giảm: săn hàng chất lượng giá rẻ"): giữ tầng 1 (kể cả HOSE đóng khi thiếu danh sách) và tầng 2, bỏ tầng 3 bằng cờ riêng (`minRs3m` bị bỏ qua), thêm "P/E thấp hơn trung vị ngành" (trung vị P/E 4 quý trên tập cố định, chỉ P/E dương, ngành từ 15 mã; ngành ít hơn → "Chưa đủ mã để so P/E", không coi là rẻ; bằng trung vị là không đạt); kết quả có `preset`, `presetNote`, mỗi mã đạt có `sectorMedianPe`/`sectorPeN`, `tradeoffCount` vắng mặt. Giao diện: nút chế độ, gợi ý trên biểu ngữ chỉ khi thị trường nghịch, mỗi dòng có "Lập kế hoạch". Hai thước đo "rẻ" khác nhau: nhãn "Giá trị so ngành" (P/E và P/B, P/B chỉ nhóm tài chính, ≤ P30 của nhóm, nhóm từ 5 mã) và "P/E thấp hơn trung vị ngành" (trung vị trên tập cố định, ngành từ 15 mã, chỉ P/E) là hai phép đo riêng nên một mã có thể khớp phép này mà không phép kia. **Bối cảnh (FIFO #26 PR-A, 2026-11-29):** kết quả có thêm `marketContext` (VN-Index từ nến ngày: `state` thuan/nghich/sideways, `banner`, `rule`, `asOf` = phiên của nến cuối, các số đo; `available = false` kèm "Chưa có dữ liệu VN-Index" khi thiếu, dưới 55 phiên, nến cũ hơn 4 ngày hoặc đóng cửa lệch khoảng [200, 5000] điểm sau khi chia 1000) và `sectors` (trung vị RS3T của từng ngành trên tập mã CỐ ĐỊNH: mọi sàn, chỉ áp thanh khoản/giá/vốn hoá mặc định; ngành dưới 15 mã thì "ít mã, không kết luận"; xếp theo mã ngành, không xếp hạng ngành); mỗi mã đạt có `sectorMedianRs3m`, `sectorN` và hai cờ chỉ gắn nhãn: "Ngược ngành" (RS3T ≥ 70 và trung vị ngành ≤ trung vị toàn thị trường − 10) và "Mạnh khi thị trường nghịch" (RS3T ≥ 70 khi nghịch). Quy tắc: thuận = đóng cửa trên MA50 hơn 1% và MA20 hôm nay cao hơn MA20 của 5 phiên trước; nghịch = dưới MA50 hơn 1% và MA20 thấp hơn; còn lại (kể cả đúng biên) là đi ngang. Bối cảnh chỉ hiển thị, KHÔNG loại mã. |

**Lịch sử giá ngày là nến thật đã điều chỉnh (2026-11-28):** nguồn UDF của biểu đồ web 24hmoney (mặc định xin 5 năm, `TradingViewHistoryYears`; FIFO #32 đổi từ 3 năm; nguồn có thể có ít hơn nên giao diện ghi ngày nến đầu), có dự phòng sang nguồn cũ chỉ giá đóng cửa; trường `adjusted` ở analysis/series/history; trang Thị trường ghi chú khi giá chưa điều chỉnh hoặc chuỗi đã điều chỉnh lùi hơn 1 phiên (`adjustedAsOf`); EMA200 có giá trị và được vẽ trên nhóm Xu hướng; mỗi mã gọi nguồn tối đa 2 lần/ngày (lấy lại một lần sau 15:10), lỗi thì nghỉ, có bản lưu bền dự phòng (`adjusted_price_series`).

**Services:** `MarketDataService` (FE), `HmoneyMarketDataProvider` (BE — implements `IMarketDataProvider` + `IStockInfoProvider`), `TechnicalIndicatorService` (BE — implements `ITechnicalIndicatorService`)

---

## Phase 5: Auto-fill, Risk & Compound

### Auto-fill giá cổ phiếu trong Trade Wizard

**File:** `trade-wizard.component.ts`

Khi blur khỏi ô "Mã chứng khoán":
- Gọi `MarketDataService.getCurrentPrice(symbol)`
- Spinner trong ô khi đang fetch
- Hiển thị "Giá hiện tại: X đ" bên dưới
- Tự điền `entryPrice` nếu đang trống → trigger `calculate()`

---

### Fix lỗi module market-data

**File:** `market-data.service.ts` dòng 5–6

Hai `import` bị viết dính trên 1 dòng, gây webpack chunk loading error khi vào `/market-data`. Đã tách thành 2 dòng riêng.

---

### Cảnh báo tập trung danh mục

**File:** `dashboard.component.ts` — `loadRiskAlerts()`

Logic mới trong `loadRiskAlerts()`:
1. Song song fetch `getPortfolioRiskSummary()` + `getRiskProfile()` bằng `forkJoin`
2. Với từng position: so sánh `positionSizePercent` vs `profile.maxPositionSizePercent`
3. Vượt giới hạn → warning; vượt 1.5× giới hạn → danger
4. Alert hiển thị: "Tập trung quá mức: X% danh mục (giới hạn Y%)"

---

## Phase 6: Trade Plan Template

### Tổng quan

Cho phép lưu kế hoạch giao dịch thành template tái sử dụng. Chọn template → điền sẵn toàn bộ form.

---

### Backend

**Entity:** `TradePlanTemplate.cs` (`InvestmentApp.Domain/Entities/`)

```
Id, UserId, Name, Symbol?, Direction, EntryPrice?, StopLoss?,
Target?, StrategyId?, MarketCondition, Reason?, Notes?,
CreatedAt, UpdatedAt
```

**API Endpoints** (`TemplatesController.cs` — yêu cầu JWT):

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `GET` | `/api/v1/templates/trade-plans` | Danh sách templates của user |
| `POST` | `/api/v1/templates/trade-plans` | Tạo template mới |
| `DELETE` | `/api/v1/templates/trade-plans/{id}` | Xoá template |

**Auth:** `[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]`
**Scoping:** UserId từ JWT claim `sub` — user chỉ thấy template của mình.

---

### Frontend

**Service:** `TradePlanTemplateService` (`core/services/trade-plan-template.service.ts`)

```typescript
getAll(): Observable<TradePlanTemplate[]>
create(request): Observable<TradePlanTemplate>
delete(id): Observable<void>
```

**UI trong `/trade-plan`** (trên đầu trang, full-width panel):

```
[ Tải template: [-- Chọn --  ▼]  [Tải]  [Xoá] ]   [ + Lưu làm template ]
                                                      ↓ khi click:
                                              [ Tên template... ] [Lưu] [✕]
```

**Hành vi:**
- **Load:** Điền symbol, direction, entry/SL/TP, strategyId, marketCondition, reason, notes vào form → `recalculate()` tự động
- **Save:** Đặt tên → gọi API → prepend vào dropdown ngay lập tức
- **Delete:** Xoá khỏi API + xoá khỏi dropdown; reset `selectedTemplateId`

---

## Phase 7: UX Improvements & Thuật ngữ

### Quick Trade Widget (Dashboard)

**File:** `dashboard.component.ts`

Panel thu gọn được (collapsible) trên Dashboard:

- Nhập mã CP → blur → auto-fetch giá hiện tại (MarketDataService)
- Chọn hướng Mua/Bán, Entry Price, Stop-Loss → tính Position Size từ Risk Profile
- Hiển thị: Rủi ro/lệnh, Số CP gợi ý, % danh mục, R:R
- Nút "Mở trong Trade Plan" → navigate đến `/trade-plan` với queryParams đã điền sẵn

---

### Multi-timeframe Switcher (Dashboard)

**File:** `dashboard.component.ts`

Tab row: **Hôm nay / Tuần này / Tháng này / Năm nay / Toàn bộ**

- Lọc equity curve data theo cutoff date của từng kỳ
- Hiển thị period return % và period P&L
- Không cần API call thêm — tính từ snapshot data đã có sẵn

---

### positionSize trong Trade Plan Template

**File:** `TradePlanTemplate.cs`, `TemplatesController.cs`, `trade-plan-template.service.ts`

- Thêm field `PositionSize?: int` vào entity và API
- `saveAsTemplate()` trong Trade Plan: lưu luôn `quantity` vào template
- `applyTemplate()`: điền lại số lượng CP + set `manualQuantity = true`

---

### Strategy SuggestedSlPercent & SuggestedRrRatio

**Backend:** `Strategy.cs` (Domain entity), `CreateStrategyCommand`, `UpdateStrategyCommand`, `GetStrategiesQuery` (CQRS), `StrategyDto`

**Frontend:** `strategy.service.ts`, `strategies.component.ts`

Hai trường mới trên Strategy:

- `SuggestedSlPercent`: % Stop-Loss gợi ý dưới giá vào (VD: 5 → SL = Entry × 0.95)
- `SuggestedRrRatio`: R:R gợi ý (VD: 2 → TP = Entry + 2 × Risk)

Form tạo chiến lược hiển thị 2 input với giải thích inline.

---

### Strategy Auto-fill SL/TP trong Trade Plan

**File:** `trade-plan.component.ts` — `onStrategyChange()`

Khi chọn chiến lược trong Trade Plan:

1. Nếu `suggestedSlPercent` tồn tại và entry price đã nhập → tính SL = Entry × (1 ± SL%) theo hướng Buy/Sell
2. Nếu `suggestedRrRatio` tồn tại và SL đã có → tính TP = Entry ± Risk × R:R
3. Chỉ điền khi ô đang trống (không ghi đè nếu người dùng đã tự nhập)
4. Hiển thị badge "✓ Tự động điền từ chiến lược" + gợi ý giá kể cả khi không tự điền

---

### Glossary thuật ngữ chuyên ngành

Hai cơ chế song song trong project:

**1. Footnote badge** — số thứ tự `(1)(2)(3)` trên nhãn field → glossary card tĩnh ở cuối form/trang:

| Component | Thuật ngữ được giải thích |
|-----------|--------------------------|
| `risk-dashboard` | VaR 95%(1), Max Drawdown(2), Win Rate(3), Profit Factor(4), Beta(5), Correlation(6) |
| `trade-wizard` | Stop-Loss(1), Take-Profit(2), % Rủi ro(3), R:R(4), Thiết lập kỹ thuật(5), FOMO(6) |
| `journals` | Setup kỹ thuật(1), Trạng thái cảm xúc/FOMO(2), Mức tự tin(3), Post-trade Review(4) |
| `strategies` | Khung thời gian(*), Win Rate(1), P&L(2), Profit Factor(3) |
| `trade-plan` | Stop-Loss(1), Take-Profit(2), Số lượng(3), Mức tự tin(4), R:R(5) |

**CSS:** `sup[class*="text-"]` với `::before`/`::after` tự thêm dấu ngoặc — không cần thay đổi HTML.

**2. Hover tooltip** — icon `ⓘ` (Heroicons SVG) cạnh tên chỉ số → dark popup xuất hiện khi hover:

| Component | Thuật ngữ có tooltip |
| --------- | -------------------- |
| `analytics` (header cards) | CAGR, Sharpe, Sortino, Max Drawdown, Win Rate |
| `analytics` (Chỉ số rủi ro) | Win Rate, Profit Factor, Value at Risk (95%), Expectancy |
| `analytics` (Equity Curve) | Equity Curve, Lợi nhuận ngày, Lợi nhuận tích luỹ |

**CSS:** `.tooltip-trigger` + `.tooltip-box` trong `styles.css` — dùng lại được toàn project.

---

### Vị thế đang mở (`/positions`)

**File:** `positions.component.ts`, `positions.service.ts`

- Gom nhóm theo danh mục (portfolio): mỗi nhóm hiện tên, số vị thế, tổng giá trị, tổng P&L
- Mỗi vị thế: symbol, số lượng, giá TB, giá hiện tại, P&L (xanh/đỏ), linked plan
- Expand giao dịch gần nhất cho từng mã
- Dùng shared TradeType utilities cho hiển thị Mua/Bán
- **SL/TP distance bar (v2.8)**: thanh gradient SL→TP với marker giá hiện tại, cảnh báo khi gần SL
- **Sắp xếp (v2.8)**: dropdown sort theo Giá trị / Lãi-Lỗ / % / Mã CK

---

### Trade Plan Multi-lot & Order Sheet (`/trade-plan`)

**File:** `trade-plan.component.ts`, `trade-plan.service.ts`

- **Entry mode**: Một lần / Chia lô (ScalingIn) / DCA — mỗi mode có UI riêng
- **Lot editor** (ScalingIn): bảng dynamic add/remove lot, preset phân bổ (40/30/30, 50/50, equal)
- **DCA editor**: số tiền/lần, tần suất (tuần/2 tuần/tháng), số kỳ, ngày bắt đầu, khoảng giá, bảng lịch mua dự kiến với tích luỹ
- **Exit targets**: TP1, TP2, CutLoss, Trailing Stop với giá + % vị thế
- **Stop-loss history**: ghi nhận lịch sử thay đổi SL
- **Phiếu lệnh (Order Sheet)**: panel toggle hiển thị tóm tắt lệnh, nút copy clipboard, nút In (print), hiện danh mục + giá trị lệnh
- **Saved plans**: danh sách kế hoạch đã lưu, filter trạng thái, lot progress bar, thực hiện từng lot
- **Empty-when-zero placeholders**: các trường Giá vào, SL, TP, Số lượng hiện placeholder khi chưa nhập (không hiện "0")
- **Query param pre-fill**: nhận `?symbol=XXX` → tự điền mã CP + fetch giá (liên kết từ trang trades)
- **Save buttons trong sidebar**: nút "Lưu nháp" / "Lưu & Sẵn sàng" nằm ở cột phải (sidebar) thay vì header, đúng luồng UX cuộn xuống

**Backend:** `TradePlan.cs` entity, `TradePlansController.cs`, lifecycle Draft→Ready→InProgress→Executed→Reviewed→Cancelled

**Form Editability Matrix (v2.39, strict state-based locking):**
- Draft/Ready: chỉnh sửa tự do
- InProgress: chỉ được **tighten SL** (Long: newSl ≥ currentSl; Short: newSl ≤ currentSl) + sửa lot chưa khớp + cập nhật ghi chú/context
- Executed/Reviewed/Cancelled: read-only (Cancelled khoá cả ghi chú)
- **Ngoại lệ — dời SL (ADR-0017):** plan `InProgress`/`Executed` dời được SL qua nút "Dời SL" (ngoài form, đi `PATCH /{id}/stop-loss`), hoặc qua tool MCP `move_stop_loss` cho agent. Nới SL bắt buộc lý do + đếm vào điểm kỷ luật; luật này nằm trong `TradePlan.UpdateStopLossWithHistory` nên mọi đường ghi đều bị chặn như nhau, không chỉ modal. `Executed` là trạng thái **đang giữ vị thế**, không phải đã đóng — `Reviewed` mới là đã đóng.
- **Review bán vượt số mua đã gắn + nút Tính lại (2026-11-28):** bán nhiều hơn lệnh mua đã gắn thì P&L chỉ phần khớp, R = n/a và loại khỏi thống kê (cờ `thieu-lenh-mua-lien-ket`); kế hoạch chỉ có lệnh mua mà lệnh bán ở kế hoạch khác được ghi chú (cờ `lenh-ban-o-ke-hoach-khac`); nút "Tính lại theo công thức mới" trên review đã lưu (xác nhận trước/sau, giữ bài học, số cũ lưu một lần). MCP (2026-11-28): `recompute_plan_review` (ghi, cùng command với nút web), `calculate_position_size` (định cỡ vị thế, có `useHistory`/`strategyId`) và `list_corporate_actions` (sự kiện quyền của danh mục của người gọi); `realizedR` vắng mặt = không tính được, không phải 0R.
- **Review chỉ tính phần đã chốt (2026-11-28):** P&L/R chỉ của số cổ phiếu đã bán (giá vốn bình quân gồm phí mua, có sự kiện quyền) + cổ tức tiền mặt theo quyền hưởng; còn cổ phiếu chưa bán thì UI cảnh báo và chiến dịch bị loại khỏi kỳ vọng R, độ khớp ước lượng, Kelly.
- State banner đầu form + readonly affordance (`bg-gray-50 cursor-not-allowed`) + save buttons theo state
- Template panel "Tải/Lưu template" ẩn khi editing non-Draft plan (tránh overwrite field khoá)
- Chi tiết matrix: [`docs/plans/done/p2-trade-plan-editability.md`](plans/done/p2-trade-plan-editability.md)

---

### Trade Create Improvements (`/trades/create`)

**File:** `trade-create.component.ts`

- **Lô chẵn**: lệnh MUA bắt buộc bội số 100
- **Kiểm tra số dư**: giá trị lệnh không vượt tiền còn lại danh mục
- **Dropdown danh mục**: hiện thêm tổng vốn bên cạnh tên
- **Position info**: hiện thông tin vị thế khi bán (đang nắm giữ, giá TB, P&L)
- **Fee auto-calculation**: tự tính phí + thuế từ FeeService
- **Auto-suggest 2 chiều Portfolio ↔ Symbol**: chọn danh mục → hiện chips cổ phiếu có vị thế, chọn symbol → auto-select danh mục chứa vị thế. BÁN: chỉ hiện CP có quantity > 0, disable nút bán + alert banner nếu symbol không khớp danh mục

---

### Trades History Improvements (`/trades`)

**File:** `trades.component.ts`

- **Click symbol filter**: nhấn vào mã CK → tự fill ô filter, nút × clear
- **Pagination fix**: sửa lỗi nextPage/previousPage reset về trang 1
- Dùng shared TradeType utilities
- **Link KH (v2.8)**: nút "Gắn KH" cho trade chưa liên kết plan, dropdown chọn KH theo symbol. Nếu chưa có KH cho mã đó → nút "Tạo kế hoạch" navigate đến `/trade-plan?symbol=XXX`
- **Import CSV (v2.8)**: nút "Import CSV" → trang `/trades/import` — upload, preview, validate, bulk import

### Import CSV (`/trades/import`) — v2.8

**File:** `trade-import.component.ts`, `trade.service.ts`

- Upload file CSV, tự detect header
- Hỗ trợ separator: dấu phẩy, chấm phẩy, tab
- Preview table với validation (mã CK, loại, số lượng, giá)
- Hiện số dòng hợp lệ / lỗi
- Bulk import via `POST /api/v1/trades/bulk`
- **Ghi lệnh kèm kế hoạch trong một lời gọi (FIFO #35 E1, v2.158.0):** `POST /api/v1/trades` và tool MCP `create_trade` nhận `planId`/`lotNumber`/`exitLevel`; trade-create và Wizard gửi `planId` trong chính lệnh tạo (bỏ các lời gọi nối tiếp không xử lý lỗi, Wizard bỏ phí/thuế cứng 0/0). Lệnh bán vào kế hoạch Mua = lần thoát của kế hoạch. Chi tiết: [business-domain.md](business-domain.md).
- **Chọn kế hoạch khi ghi lệnh bán (FIFO #35 E1b, v2.161.0):** `GET /api/v1/trade-plans/open-for-exit?portfolioId&symbol` trả các kế hoạch Mua (hướng rỗng/null của kế hoạch cũ tính là Mua, chỉ loại Bán) Đang chạy/Đã khớp còn số đang giữ > 0 (số liệu từ `ReviewMetricsLoader`, cùng cổng với CreateTrade) kèm mốc chốt lời; trade-create (BÁN) có ô chọn kế hoạch + mốc, chọn sẵn chỉ khi đúng một; Vị thế/Trang chủ chỉ truyền thẳng kế hoạch BÁN. Không có tool MCP: agent đọc số đang giữ qua `preview_plan_review(planId)` và thoát bằng `create_trade(planId, exitLevel)`, server áp cùng cổng.
- Kết quả: số thành công / thất bại + chi tiết lỗi

### Journal tự động (Wizard) — v2.8

**File:** `trade-wizard.component.ts`

- Step 4 (Record Trade) tự động tạo journal entry với thông tin pre-fill
- Step 5 (Journal) update journal đã tạo thay vì tạo mới (tránh duplicate)
- `goToDashboard()` prompt save nếu chưa lưu

---

### Shared TradeType Enum

**File:** `shared/constants/trade-types.ts`

Refactor toàn bộ project (6+ components) sử dụng:
- `TradeType.BUY` / `TradeType.SELL` thay vì hardcode string
- `isBuyTrade()`, `isSellTrade()` — so sánh case-insensitive
- `getTradeTypeDisplay()` — trả về 'Mua'/'Bán'
- `getTradeTypeClass()` — trả về Tailwind CSS classes

Components đã refactor: `trade-plan`, `trade-wizard`, `trade-create`, `backtesting`, `positions`, `trades`

---

### Trade Replay (`/trade-replay/:id`)

Visualize toàn bộ vòng đời kế hoạch giao dịch trên biểu đồ giá thực:

| Thành phần | Mô tả |
|------------|-------|
| Biểu đồ giá | Chart.js line chart giá đóng cửa (từ 24hmoney API), phạm vi tự động từ ngày tạo KH đến ngày hoàn thành |
| Sự kiện vào lệnh | Scatter points tam giác xanh ▲ tại ngày/giá thực hiện từng lô |
| Sự kiện thoát lệnh | Scatter points tam giác đỏ ▼ tại ngày/giá trigger exit target |
| Stop-Loss | Đường ngang nét đứt đỏ, hiển thị lịch sử điều chỉnh SL theo thời gian |
| Mục tiêu | Đường ngang nét đứt xanh tại giá target |
| Tạo kế hoạch | Scatter point ngôi sao xanh ★ tại ngày tạo plan |
| Summary cards | Giá vào lệnh (KH/TT), Lãi/Lỗ, R:R (KH/TT), Phí GD |
| Timeline | Dòng thời gian sự kiện theo thứ tự: Tạo KH → Vào lệnh → Điều chỉnh SL → Thoát lệnh → Hoàn thành |

**Entry point:** Nút "Xem replay" (icon film) trên bảng kế hoạch đã lưu — chỉ hiện cho status `Executed` / `Reviewed`.

**Dữ liệu kết hợp từ:** `TradePlanService`, `MarketDataService.getPriceHistory()`, `PortfolioService.getTrades()`

---

### Mobile Responsive (B1)

**Mô tả:** Tối ưu toàn bộ giao diện cho mobile (320px–768px).

**Thành phần:**

| Cải tiến | Chi tiết |
|----------|----------|
| Bottom Navigation | `BottomNavComponent` — fixed bar 5 mục (Tổng quan, GD, Kế hoạch, Rủi ro, Thêm), hiện trên `< md` |
| Mobile card layout | 14 bảng dữ liệu chuyển sang card layout trên mobile (`hidden md:block` table + `md:hidden` cards) |
| Grid stacking | `grid-cols-2` → `grid-cols-1 sm:grid-cols-2` trên ~15 component |
| Tab overflow | Tab navigation cuộn ngang với `scrollbar-hide` trên mobile |
| Header stacking | Page header xếp dọc trên mobile (`flex-col sm:flex-row`) |
| Tooltip responsive | `max-width: calc(100vw - 2rem)` cho tooltip không bị tràn |
| Content padding | `pb-14 md:pb-0` trên `<main>` tránh nội dung bị bottom nav che |

**Components mới:** `shared/components/bottom-nav/bottom-nav.component.ts`

**Files đã sửa:** ~20 component files + `styles.css` + `app.component.ts`

---

## Trader's Daily Todo List & Routine Templates

### Tổng quan

Widget ngay trên Dashboard (dưới Risk Alert Banner) + trang riêng `/daily-routine`.

**7 Templates sẵn có (cập nhật 2026-11-29, FIFO #24 PR-1):**

| Template (Id) | Emoji | Thời gian | Bước | Mô tả |
|----------|:-----:|:---------:|:----:|-------|
| Giao dịch viên — ngày (`swing-trading`) | 🌅 | ~20 phút | 9 | Trước phiên (tâm trạng, vị thế, sàng lọc, hồ sơ) → trong phiên chỉ khi có kèo đạt chuẩn → sau đóng cửa ghi sổ và nhật ký |
| DCA (`dca`) | 📈 | ~15 phút | 8 | Ngày mua DCA: kiểm tra giá → đặt lệnh → ghi nhận |
| Cuối tuần — review (`research`) | 🔍 | ~20 phút | 8 | Đọc theo R, đối chiếu luận điểm, độ khớp ước lượng (chỉ khi đủ 15 chiến dịch), MỘT điều chỉnh cho tuần tới |
| Onboarding (`onboarding`) | 🚀 | ~20 phút | 8 | Lần đầu: tạo danh mục → Risk Profile → chiến lược |
| Crisis (`crisis`) | ⚠️ | ~15 phút | 8 | Thị trường giảm mạnh: SL → drawdown → cắt lỗ → tâm lý |
| Nhà đầu tư — tuần (`investor-weekly`) | 🏦 | ~30 phút | 5 | Danh mục và tỷ trọng, hồ sơ công ty sắp quá hạn, cổ tức và quyền, kế hoạch mua định kỳ |
| Giao dịch viên văn phòng (`office-worker`) | 💼 | ~15 phút | 8 | Ba lần chạm: trước 08:00, nghỉ trưa, sau 17:30. Lệnh đặt ở công ty chứng khoán từ sáng; app không đặt lệnh và không dựa vào cảnh báo giá |

### Điểm đặc biệt

- **Deep links**: Mỗi item có link đến trang tương ứng (click → navigate thẳng)
- **Auto-suggest**: Template gợi ý dựa trên ngữ cảnh:
  1. First-time user → Onboarding
  2. VN-Index ≤ -3% → Crisis
  3. Weekend (Sat/Sun) → Cuối tuần — review (`research`)
  4. Thứ Hai → Nhà đầu tư — tuần (`investor-weekly`)
  5. Thứ Ba đến thứ Sáu → Giao dịch viên — ngày (`swing-trading`)
  Một gợi ý duy nhất (`GetSuggestedTemplateQueryHandler.PickTemplateId`); mẫu DCA và văn phòng chọn tay. Mẫu văn phòng sẽ được gợi ý khi có hồ sơ thói quen (PR-2).
- **Ngày không có lệnh là một ngày đủ**: ngày hoàn thành khi MỌI mục bắt buộc xong (mục "Trong phiên" tuỳ chọn); tiến độ, thời gian còn lại và chuỗi 🔥 chỉ tính mục bắt buộc (`DailyRoutine.RecalculateCounts`, `RequiredCount`, `RequiredCompletedCount`). Mẫu không có mục bắt buộc nào thì cần xong hết.
- **Hint**: mỗi mục có thể kèm một dòng "vì sao" dưới nhãn.
- **Tự xác nhận (chỉ tâm trạng)**: mục có `AutoCheck = MoodLoggedToday` hiện "Đã tự xác nhận lúc hh:mm" khi hôm nay đã ghi tâm trạng (ngày tâm trạng là ngày lịch VN; "Bình tĩnh" do agent ghi không tính, cùng luật với `GetTodayMood`). Suy ra lúc đọc, KHÔNG ghi và KHÔNG làm mục thành hoàn thành; người dùng vẫn tự tick. Nhật ký và giao dịch chưa tự xác nhận (cần đổi UTC sang khoảng ngày VN).
- **Ghi chú từng mục**: nút ✎ mở ô ghi chú (tối đa 500 ký tự, `PUT /daily-routines/{id}/items/{index}/note`); dùng cho ô "MỘT điều chỉnh cho tuần tới" của Cuối tuần — review.
- **Seed làm mới (upsert)**: khi khởi động, `SeedDataService` ghi đè mẫu có sẵn theo Id nếu nội dung đổi (`RoutineSeedPlanner`); không đụng mẫu tuỳ chỉnh của người dùng và các ngày đã tạo (ngày sao chép mục lúc tạo nên giữ nguyên nội dung cũ).
- **Giữ ba nhóm cũ**: `Sáng` = trước phiên / trước giờ làm, `Trong phiên` = trong phiên / nghỉ trưa, `Cuối ngày` = sau đóng cửa / cuối tuần; giao diện chỉ gom ba nhóm này.
- **MCP `get_daily_routine`** (chỉ đọc, 90 tool): routine hôm nay (giờ VN) kèm trạng thái từng mục và tự xác nhận; chưa mở routine hôm nay thì trả bản xem trước của mẫu được gợi ý (`exists = false`) và không tạo gì.
- **Streak counter**: Gamification đếm ngày liên tiếp hoàn thành (🔥 3, 5, 10, 30 ngày)
- **Custom templates**: User tạo mẫu riêng, CRUD đầy đủ
- **3 nhóm thời gian**: Sáng / Trong phiên / Cuối ngày
- **History heatmap**: 30 ngày gần nhất (xanh=hoàn thành, vàng=một phần, xám=chưa làm)

### Backend

- **Domain:** `DailyRoutine` (AggregateRoot), `RoutineTemplate`, `RoutineItem`, `RoutineItemTemplate` (ValueObjects)
- **Collection:** `daily_routines` (compound index UserId+Date, non-unique — soft-deleted docs are hard-deleted before insert), `routine_templates`
- **CQRS:** GetOrCreateTodayRoutine, CompleteRoutineItem, SetRoutineItemNote, SwitchTemplate, CreateCustomTemplate, UpdateCustomTemplate, DeleteCustomTemplate
- **Queries:** GetTodayRoutine, GetRoutineHistory, GetRoutineTemplates, GetSuggestedTemplate, GetDailyRoutineForAgent (MCP)
- **Seed:** 7 built-in templates trong `routine_templates.json`, upsert theo Id

### Frontend

- **Service:** `daily-routine.service.ts`
- **Full page:** `features/daily-routine/daily-routine.component.ts`
- **Dashboard widget:** Compact card trong `dashboard.component.ts` (progress bar + next items + streak badge)
- **Navigation:** Header (Quản lý group) + Bottom nav (moreItems)

---

## Watchlist Thông minh

> **Branch:** `feature/watchlist` | **Trạng thái:** ✅ Done

Theo dõi cổ phiếu quan tâm trước khi tạo Trade Plan — cầu nối Market Data → Trade Plan.

### Tính năng chính

- **CRUD watchlist**: Tạo/sửa/xoá nhiều danh sách (VD: "Cổ phiếu theo dõi", "Chờ mua", "VN30")
- **Thêm/xoá mã**: Tìm kiếm symbol autocomplete (24hmoney API), thêm nhanh vào danh sách
- **Giá realtime**: Batch price lookup hiển thị giá, % thay đổi, khối lượng cho mỗi mã
- **Import VN30**: Nhập 30 mã VN30 bằng 1 click (tạo watchlist mới hoặc thêm vào watchlist hiện tại)
- **Ghi chú & giá mục tiêu**: Note + target buy/sell price cho từng mã
- **Deep link đến Trade Plan**: Nút [Tạo Plan] → `/trade-plan?symbol=X` pre-filled
- **Dashboard widget**: Top 5 mã từ watchlist đầu tiên hiển thị trên Dashboard

### Backend

- **Entities:** `Watchlist` (AggregateRoot), `WatchlistItem` (ValueObject embedded)
- **Collection:** `watchlists` (compound index UserId)
- **API:** `WatchlistsController` (`api/v1/watchlists`) — 10 endpoints (CRUD + items + import-vn30 + `POST {id}/items/bulk` thêm tối đa 30 mã, bỏ qua mã đã có, trả `{ added, skipped }`; cùng lệnh ở `ai/agent/watchlists/{id}/items/bulk` và MCP `add_watchlist_items`). Trang Sàng lọc có nút "⭐ Thêm vào watchlist" (ghi chú tự điền) và `screen_stocks` / `GET market/screener` trả cờ `inWatchlist` theo người gọi (2026-11-28)
- **CQRS:** 7 commands (Create/Update/Delete watchlist, Add/Update/Remove item, ImportVn30) + 2 queries

### Frontend

- **Service:** `watchlist.service.ts`
- **Full page:** `features/watchlist/watchlist.component.ts`
- **Dashboard widget:** Top movers grid trong `dashboard.component.ts`
- **Navigation:** Header (Phân tích group) + Bottom nav (moreItems)

---

## Khóa API cá nhân (Personal Access Token)

> **Trạng thái:** ✅ Done | **ADR:** ADR-0003

Cho phép công cụ ngoài (VD: trợ lý NPU kéo bản tin hằng ngày) truy cập API không tương tác, mà không cần luồng đăng nhập Google OAuth.

### Tính năng chính

- **Tạo nhiều khóa có tên**: mỗi khóa có tên tự đặt, thời hạn bắt buộc từ 1–365 ngày (mặc định 90 ngày).
- **Định dạng token**: `imk_` + chuỗi ngẫu nhiên. Token chỉ hiển thị **một lần duy nhất** khi tạo — hệ thống không lưu token gốc, chỉ lưu hash SHA-256.
- **Soft revoke**: thu hồi khóa bất kỳ lúc nào; khóa bị thu hồi hoặc hết hạn không thể dùng để xác thực.

### Quản lý tại `/api-keys`

Menu: **Quản lý → Khóa API 🔑**

- Danh sách khóa: tên, prefix, ngày tạo, ngày hết hạn, lần dùng cuối, trạng thái (Hoạt động / Hết hạn / Đã thu hồi).
- Modal tạo khóa mới: nhập tên + thời hạn → token hiển thị 1 lần, sau đó không thể xem lại.
- Nút thu hồi (soft revoke) cho từng khóa.

### Backend

- **Entity:** `ApiKey` — UserId, Name, KeyPrefix (8 ký tự đầu để nhận diện), HashedSecret (SHA-256), ExpiresAt, LastUsedAt, RevokedAt.
- **Auth middleware:** `ApiKeyAuthenticationHandler` — extract header `X-Api-Key: imk_...`, hash SHA-256 và so sánh với DB, kiểm tra hết hạn/revoke, populate claim `sub` = UserId của khóa.
- **Auth scheme:** song song với JwtBearer; scheme `ApiKey` KHÔNG bao giờ là default → chỉ endpoint opt-in mới nhận (không blanket toàn API).

**API Endpoints — quản lý khóa** (yêu cầu JWT — người dùng tự quản lý khóa của mình):

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `GET` | `/api/v1/api-keys` | Danh sách khóa (không trả token gốc) |
| `POST` | `/api/v1/api-keys` | Tạo khóa mới — trả token gốc **duy nhất lần này** |
| `DELETE` | `/api/v1/api-keys/{id}` | Thu hồi khóa (soft revoke) |

**Endpoint tiêu thụ ApiKey scheme** (xác thực bằng `X-Api-Key`, KHÔNG JWT):

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `POST` | `/api/v1/ai/daily-digest` | Bản tin hằng ngày (`{ systemPrompt, userMessage }`) + **cash/net-worth** + **position-sizing** cho pending plans + **bối cảnh thị trường** (VN-Index/độ rộng/khối ngoại) + **watchlist** (giá + khoảng cách target). Controller riêng `AiDigestController`. Scope theo owner của khóa. NPU kéo theo cron → đẩy vào Claude. |
| `GET/POST/PUT/PATCH/GET` | `/api/v1/ai/agent/*` | **AI Agent write surface** — xem mục bên dưới. |

### Frontend

- **Page:** `features/api-keys/api-keys.component.ts` (`/api-keys`)
- **Service:** `api-key.service.ts`
- **Navigation:** Header (Quản lý group) — "Khóa API 🔑"

---

## AI Agent Write Surface (ADR-0004)

> **Trạng thái:** ✅ Done 2026-07-21 | **ADR:** ADR-0004 | **Extends:** ADR-0003 (per-user API keys)

Cho phép NPU assistant / Claude lập, sửa, chuyển trạng thái, thực hiện trade plans và ghi trade trực tiếp qua API key — không cần đăng nhập trình duyệt. Re-dispatches toàn bộ MediatR commands hiện có, không thêm business logic trùng.

### Tính năng chính

- **Lập plan mới**: `POST /api/v1/ai/agent/trade-plans` (force Draft state, không thể tạo thẳng Ready).
- **Đọc plans**: `GET /api/v1/ai/agent/trade-plans` + `GET /api/v1/ai/agent/trade-plans/{id}`.
- **Sửa plan**: `PUT /api/v1/ai/agent/trade-plans/{id}` — cùng shape `UpdateTradePlanCommand`.
- **Chuyển trạng thái**: `PATCH /api/v1/ai/agent/trade-plans/{id}/status` — chấp nhận mọi transition hợp lệ; `restore` bị chặn (400) để bảo vệ integrity.
- **Ghi trade**: `POST /api/v1/ai/agent/trades` — tạo BUY/SELL trade với ownership-check đầy đủ.
- **Tài liệu nhúng**: `GET /api/v1/ai/agent/doc` — trả API reference Markdown (file `AI-Agent-TradePlan-API.md`) với ETag = docVersion; NPU đọc để biết schema trước khi gọi.

### Bảo mật

- **Auth**: `[Authorize(Scheme=ApiKey)]` — xác thực bằng `X-Api-Key` header, giống `AiDigestController`. JWT không được chấp nhận tại endpoint này.
- **IDOR fix**: `CreateTradeCommand` + `BulkCreateTradesCommand` handlers đã được vá — assert `portfolio.UserId == sub` sau khi load portfolio (trước chỉ kiểm tra tồn tại, không kiểm tra ownership). Fix áp dụng cho mọi caller, không chỉ AI Agent.
- **Audit trail**: Mọi write action từ controller này ghi `Source=AI_AGENT` vào `Metadata` — có thể trace lại hành động nào do AI thực hiện.
- **Scope**: mỗi ApiKey chỉ thao tác data của user sở hữu khóa (`sub` claim = UserId).

### Backend

- **Controller**: `src/InvestmentApp.Api/Controllers/AiAgentController.cs` — `[Authorize(Scheme=ApiKey)]` class-level. Pattern giống `AiDigestController`.
- **Docs file**: `src/InvestmentApp.Api/Docs/AI-Agent-TradePlan-API.md` — nguồn sự thật cho NPU/Claude về request/response shapes.

### Endpoint summary

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `GET` | `/api/v1/ai/agent/trade-plans` | Danh sách trade plans của owner |
| `GET` | `/api/v1/ai/agent/trade-plans/{id}` | Chi tiết 1 plan (ownership-checked) |
| `POST` | `/api/v1/ai/agent/trade-plans` | Tạo plan mới (force Draft) |
| `PUT` | `/api/v1/ai/agent/trade-plans/{id}` | Sửa plan |
| `PATCH` | `/api/v1/ai/agent/trade-plans/{id}/status` | Chuyển trạng thái (restore blocked) |
| `POST` | `/api/v1/ai/agent/trades` | Ghi trade BUY/SELL |
| `GET` | `/api/v1/ai/agent/doc` | API reference Markdown (ETag cache) |

---

## AI Agent Surface — mở rộng watchlist / danh mục / nhật ký (extends ADR-0004)

> **Trạng thái:** ✅ Done 2026-07-23 | **Extends:** ADR-0004 | **Spec:** `docs/superpowers/specs/done/2026-07-23-agent-watchlist-positions-expose-design.md`

Mở rộng agent surface từ trade-plans/trades sang 5 nhóm nữa để NPU/Claude thao tác trực tiếp như tool, không phải đi vòng qua bản tin `daily-digest`. 5 controller anh em nhỏ cùng kế thừa `AiAgentControllerBase` (giữ `IMediator` + `GetUserId()`), mỗi controller pin scheme `ApiKey`. Mirror 5 controller JWT nguồn — re-dispatch MediatR sẵn có, `UserId` từ `sub`, **không thêm business logic**. Watchlist/journal write là low-stakes (không bắt gate "chốt" như trade plan/trade).

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `GET` | `/api/v1/ai/agent/positions?portfolioId=` | Holdings thật (qty, giá vốn, P/L) |
| `GET` | `/api/v1/ai/agent/watchlists` | Danh sách watchlist |
| `GET` | `/api/v1/ai/agent/watchlists/{id}` | Chi tiết + items |
| `POST` | `/api/v1/ai/agent/watchlists` | Tạo watchlist (201) |
| `PUT` | `/api/v1/ai/agent/watchlists/{id}` | Sửa (204) |
| `DELETE` | `/api/v1/ai/agent/watchlists/{id}` | Xóa (204, soft) |
| `POST` | `/api/v1/ai/agent/watchlists/{id}/items` | Thêm mã |
| `PUT` | `/api/v1/ai/agent/watchlists/{id}/items/{symbol}` | Sửa mã |
| `DELETE` | `/api/v1/ai/agent/watchlists/{id}/items/{symbol}` | Xóa mã |
| `POST` | `/api/v1/ai/agent/watchlists/import-vn30` | Nạp rổ VN30 |
| `POST/PUT/DELETE` | `/api/v1/ai/agent/journal-entries[/{id}]` | Nhật ký theo mã (create/update→404/delete→404) |
| `GET` | `/api/v1/ai/agent/journal-entries/pending-review` | Lệnh chờ viết nhật ký |
| `GET` | `/api/v1/ai/agent/journal-entries?symbol=&from=&to=` | Nhật ký theo mã (symbol bắt buộc, thiếu→400); xuyên mã: MCP `list_journal_entries` |
| `GET` | `/api/v1/ai/agent/journals?portfolioId=` | Nhật ký theo trade |
| `GET` | `/api/v1/ai/agent/journals/trade/{tradeId}` | Nhật ký của 1 trade (null→404) |
| `POST/PUT/DELETE` | `/api/v1/ai/agent/journals[/{id}]` | create (201) / update (204) / delete (204, soft) |
| `GET` | `/api/v1/ai/agent/symbols/{symbol}/timeline?from=&to=` | Dòng thời gian sự kiện của mã |

Ownership khóa theo `sub` = chủ khóa ở tầng handler. Tài liệu 5 nhóm gộp vào `GET /ai/agent/doc` (5 mục mới, guard test chống drift).

---

## API Endpoints tổng hợp (Frontend → Backend)

| Module | Endpoint | Auth |
|--------|----------|:----:|
| Auth | `POST /api/v1/auth/google` | — |
| Portfolios | `GET/POST/PUT/DELETE /api/v1/portfolios` | ✅ |
| Trades | `GET/POST /api/v1/portfolios/{id}/trades` | ✅ |
| P&L | `GET /api/v1/pnl/summary` | ✅ |
| Analytics | `GET /api/v1/analytics/portfolio/{id}/performance` | ✅ |
| Advanced Analytics | `GET /api/v1/analytics/portfolio/{id}/equity-curve` | ✅ |
| Risk | `GET/POST /api/v1/risk/portfolio/{id}/profile` | ✅ |
| Risk | `GET /api/v1/risk/portfolio/{id}/summary` | ✅ |
| **Risk** | `GET /api/v1/risk/portfolio/{id}/optimization` | ✅ |
| **Risk** | `GET /api/v1/risk/portfolio/{id}/trailing-stop-alerts` | ✅ |
| Market Data | `GET /api/v1/market/price/{symbol}` | ✅ |
| Market Data | `GET /api/v1/market/prices?symbols=...` | ✅ |
| Market Data | `GET /api/v1/market/index/{symbol}` | ✅ |
| Strategies | `GET/POST/PUT/DELETE /api/v1/strategies` | ✅ |
| Journals | `GET/POST /api/v1/journals` | ✅ |
| Snapshots | `GET/POST /api/v1/snapshots` | ✅ |
| Templates (system) | `GET /api/v1/templates/strategies` | — |
| Templates (system) | `GET /api/v1/templates/risk-profiles` | — |
| **Templates (user)** | `GET/POST/DELETE /api/v1/templates/trade-plans` | ✅ |
| **Trade Plans** | `GET/POST/PUT/DELETE /api/v1/trade-plans` | ✅ |
| **Trade Plans** | `POST /api/v1/trade-plans/{id}/review` | ✅ |
| **Trade Plans** | `GET /api/v1/trade-plans/{id}/review/preview` | ✅ |
| **Trade Plans** | `PATCH /api/v1/trade-plans/{id}/review/lessons` | ✅ |
| **Trade Plans** | `GET /api/v1/trade-plans/pending-review` | ✅ |
| **Trade Plans** | `GET /api/v1/trade-plans/campaign-analytics` | ✅ |
| **Trade Plans** | `PATCH /api/v1/trade-plans/{id}/lots/{lotNumber}/execute` | ✅ |
| **Trade Plans** | `PATCH /api/v1/trade-plans/{id}/stop-loss` | ✅ |
| **Trade Plans** | `PATCH /api/v1/trade-plans/{id}/exit-targets/{level}/trigger` | ✅ |
| **Trade Plans** | `PATCH /api/v1/trade-plans/{id}/scenario-nodes/{nodeId}/trigger` | ✅ |
| **Trade Plans** | `GET /api/v1/trade-plans/scenario-templates` | ✅ |
| **Positions** | `GET /api/v1/positions` | ✅ |
| **Daily Routines** | `GET/POST /api/v1/daily-routines` | ✅ |
| **Daily Routines** | `PATCH /api/v1/daily-routines/{id}/items/{index}` | ✅ |
| **Daily Routines** | `PUT /api/v1/daily-routines/{id}/items/{index}/note` | ✅ |
| **Daily Routines** | `POST /api/v1/daily-routines/switch-template` | ✅ |
| **Daily Routines** | `GET /api/v1/daily-routines/history` | ✅ |
| **Daily Routines** | `GET/POST/PUT/DELETE /api/v1/daily-routines/templates` | ✅ |
| **Daily Routines** | `GET /api/v1/daily-routines/templates/suggest` | ✅ |
| **Watchlists** | `GET/POST /api/v1/watchlists` | ✅ |
| **Watchlists** | `GET/PUT/DELETE /api/v1/watchlists/{id}` | ✅ |
| **Watchlists** | `POST /api/v1/watchlists/{id}/items` | ✅ |
| **Watchlists** | `PUT/DELETE /api/v1/watchlists/{id}/items/{symbol}` | ✅ |
| **Watchlists** | `POST /api/v1/watchlists/import-vn30` | ✅ |
| **AI Settings** | `GET/PUT/DELETE /api/v1/ai-settings` | ✅ |
| **AI Settings** | `POST /api/v1/ai-settings/test` | ✅ |
| **AI** | `POST /api/v1/ai/journal-review` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/portfolio-review` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/trade-plan-advisor` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/chat` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/monthly-summary` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/stock-evaluation` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/risk-assessment` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/position-advisor` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/trade-analysis` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/watchlist-scanner` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/daily-briefing` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/comprehensive-analysis` (SSE) | ✅ |
| **AI** | `POST /api/v1/ai/build-context` (JSON) | ✅ |
| **API Keys** | `GET/POST/DELETE /api/v1/api-keys` | ✅ |
| **AI Digest (ApiKey)** | `POST /api/v1/ai/daily-digest` | 🔑 ApiKey |
| **AI Agent (ApiKey)** | `GET/POST/PUT/PATCH /api/v1/ai/agent/trade-plans` | 🔑 ApiKey |
| **AI Agent (ApiKey)** | `POST /api/v1/ai/agent/trades` | 🔑 ApiKey |
| **AI Agent (ApiKey)** | `GET /api/v1/ai/agent/doc` | 🔑 ApiKey |
| **Company Dossiers** | `GET/PUT /api/v1/company-dossiers[/{symbol}]` | ✅ |
| **Company Dossiers** | `POST /api/v1/company-dossiers/{symbol}/confirm` | ✅ |
| **Company Dossiers** | `GET /api/v1/company-dossiers/{symbol}/gate-status` | ✅ |

---

## Frontend Routes

| Path | Component | Mô tả |
|------|-----------|-------|
| `/dashboard` | `DashboardComponent` | Investor Cockpit |
| `/trade-wizard` | `TradeWizardComponent` | Wizard 5 bước |
| `/trade-plan` | `TradePlanComponent` | Lập kế hoạch + Template |
| `/market-data` | `MarketDataComponent` | Dữ liệu thị trường |
| `/analytics` | `AnalyticsComponent` | Phân tích danh mục |
| `/risk` | (chuyển hướng) | → `/risk-dashboard`; Hồ sơ rủi ro, SL/TP, tương quan, drawdown nay là các tab của trang Rủi ro (`?tab=positions|portfolio|profile`) |
| `/risk-dashboard` | `RiskDashboardComponent` | Risk monitoring |
| `/monthly-review` | (chuyển hướng) | → `/analytics?tab=monthly`; tab Theo tháng của Phân tích có KPI tháng + AI Tổng kết (v2.157.0) |
| `/strategies` | `StrategiesComponent` | Thư viện chiến lược |
| `/journals` | `JournalsComponent` | Nhật ký giao dịch |
| `/snapshots` | `SnapshotsComponent` | Lịch sử snapshot |
| `/capital-flows` | `CapitalFlowsComponent` | Dòng vốn |
| `/portfolios` | `PortfoliosRoutes` | Quản lý danh mục |
| `/positions` | `PositionsComponent` | Vị thế đang mở |
| `/trades` | `TradesComponent` | Lịch sử giao dịch |
| `/trades/create` | `TradeCreateComponent` | Tạo giao dịch mới |
| `/trade-replay/:id` | `TradeReplayComponent` | Replay kế hoạch giao dịch trên biểu đồ giá |
| `/daily-routine` | `DailyRoutineComponent` | Nhiệm vụ hàng ngày & Routine Templates |
| `/watchlist` | `WatchlistComponent` | Theo dõi cổ phiếu & tìm cơ hội giao dịch |
| `/ai-settings` | `AiSettingsComponent` | Cấu hình AI đa nhà cung cấp (Claude/Gemini, API keys, model, usage) |
| `/campaign-analytics` | `CampaignAnalyticsComponent` | Phân tích chiến dịch cross-plan: summary, so sánh, best/worst, lessons (P0.7) |
| `/help` | `HelpComponent` | Hướng dẫn sử dụng: chủ đề, mục **Bài học** (tiến độ, chuỗi ngày, Học tiếp), full-text search tiếng Việt (không dấu), markdown rendering |
| `/help/lessons/:lessonId` | `LessonPlayerComponent` | Trình phát bài học: từng bước đọc / câu hỏi / thử trên trang, màn "Đã xong" |
| `/api-keys` | `ApiKeysComponent` | Quản lý khóa API cá nhân: danh sách, tạo mới (modal hiện token 1 lần), thu hồi |
| `/company-dossier` | `CompanyDossierListComponent` | Danh sách hồ sơ công ty theo mã + badge trạng thái tươi |
| `/company-dossier/:symbol` | `CompanyDossierDetailComponent` | Chi tiết hồ sơ, **hai chế độ**: mở ra là bản đọc (`DossierViewComponent`), bấm Sửa mới ra form. Kèm **Sao chép cho AI** (trợ lý không nối MCP), **Chia sẻ** (gửi cho tài khoản khác qua clipboard) và **Dán nội dung** (nhận cả hai nguồn) |

---

## Tích hợp AI Claude + Gemini (Multi-provider)

> **Branch:** `feature/ai-integration`, `feature/enhance-ai-prompts` | **Trạng thái:** ✅ Done

Tích hợp AI làm trợ lý thông minh trong app — hỗ trợ đa nhà cung cấp: **Claude (Anthropic)** + **Gemini (Google)**. 12 use case, streaming SSE, mỗi user tự quản API key (mã hóa, mỗi provider riêng). Hỗ trợ **Copy Prompt** để dùng với Claude/Gemini client app (không cần API key). Prompt được làm giàu với cross-referencing data: market data, technical signals, risk profile, historical trades, comprehensive stock data.

### Multi-provider Architecture

- **Provider support:** Claude (Anthropic) + Gemini (Google)
- **Provider tabs trong settings UI:** chuyển đổi giữa Claude / Gemini, lưu API key riêng cho từng provider
- **Dual API key storage:** `EncryptedClaudeApiKey` + `EncryptedGeminiApiKey` (mã hóa, mỗi provider riêng)
- **Factory pattern:** `IAiChatServiceFactory` resolve đúng service theo provider đang chọn (`ClaudeApiService` | `GeminiApiService`)
- **Gemini models:** `gemini-2.0-flash`, `gemini-2.5-flash`, `gemini-2.5-pro`

### 12 Use Cases

| # | Use Case | Trigger | Dữ liệu context |
|---|----------|---------|------------------|
| 1 | **AI Journal Review** | Nút "🤖 AI Phân tích" trên `/journals` | 20 nhật ký gần nhất + trades liên quan + thống kê (avg confidence, avg rating, emotion distribution) + portfolio context |
| 2 | **AI Portfolio Review** | Nút "🤖 AI Đánh giá" trên portfolio detail | Vị thế, P&L, risk metrics + risk profile + risk summary + active trade plans count |
| 3 | **AI Trade Plan Advisor** | Nút "🤖 AI Tư vấn" trên `/trade-plan` | Full plan (entry/SL/TP/lots/exits) + portfolio balance + **current market data** + **technical signals** (RSI/MACD/EMA/S&R) + **risk compliance** + **historical trades on symbol** |
| 4 | **AI Chat Assistant** | Nút "AI" trên header | Active positions (top 5) + watchlist summary + portfolio summary + conversation history + current date |
| 5 | **AI Monthly Summary** | Nút "🤖 AI Tổng kết" trên Phân tích → tab Theo tháng (`/analytics?tab=monthly`) | Trades in month + **performance metrics** (win/loss/win rate/realized P&L) + **previous month comparison** + **per-symbol P&L** |
| 6 | **AI Stock Evaluation** | Nút "✨ AI Đánh giá" trên `/market-data` | Fundamental (P/E, EPS, ROE, D/E từ TCBS) + Technical (EMA/RSI/MACD/S&R) + Stock detail + **user position** + **watchlist target prices** + **active trade plan** |
| 7 | **AI Risk Assessment** | Nút "🤖 AI Phân tích Rủi ro" trên `/risk-dashboard` | Portfolio risk summary, drawdown, correlation, risk profile, compliance violations |
| 8 | **AI Position Advisor** | Nút "🤖 AI Tư vấn" trên `/positions` | Active positions với PnL, linked trade plans, technical signals cho top 5 |
| 9 | **AI Trade Analysis** | Nút "🤖 AI Phân tích" trên `/trades` | Trades grouped by symbol, win/loss stats, profit factor, plan adherence |
| 10 | **AI Watchlist Scanner** | Nút "🤖 AI Quét Watchlist" trên `/watchlist` | Watchlist items + current prices + technical signals (top 15) + fundamentals (top 10) |
| 11 | **AI Daily Briefing** | Nút "🤖 AI Bản tin Hôm nay" trên `/dashboard` | Overall PnL, top positions, risk alerts, pending trade plans, watchlist alerts |
| 12 | **AI Comprehensive Analysis** | Nút "🤖 AI Phân tích Toàn diện" trên `/market-data` | Chỉ số tài chính (P/E, P/B, ROE, ROA, EPS, Beta, MarketCap), BCTC, kế hoạch kinh doanh, cổ tức, cổ phiếu cùng ngành, giao dịch NN, báo cáo phân tích từ CTCK — dữ liệu toàn diện từ 24hmoney |

### Backend

- **Entity:** `AiSettings` — UserId, Provider ("claude" | "gemini"), EncryptedClaudeApiKey, EncryptedGeminiApiKey (nullable), Model, TotalInputTokens, TotalOutputTokens, EstimatedCostUsd
- **Encryption:** ASP.NET Data Protection (`AiKeyEncryptionService`)
- **Factory:** `IAiChatServiceFactory` → resolve `ClaudeApiService` hoặc `GeminiApiService` theo provider
- **Low-level Claude:** `ClaudeApiService` — gọi Anthropic Messages API (`stream: true`), parse SSE events
- **Low-level Gemini:** `GeminiApiService` — gọi Gemini streaming API, role mapping "assistant" → "model", SSE format
- **High-level:** `AiAssistantService` — 13 use cases (incl. `portfolio-critique` 2026-05-04 — adversarial HLV phản biện coach role thay daily-briefing trên Dashboard), gather context, build Vietnamese system prompts with XML tagging, track token usage. Enriched prompts with cross-referencing data (market data, technicals, risk profile, historical trades, comprehensive stock data)
- **Context builders:** Refactored — mỗi use case có private `BuildXxxContext()` method trả về `AiContextResult` (systemPrompt + userMessage), dùng chung cho cả streaming lẫn copy-prompt
- **New dependencies:** `IRiskCalculationService`, `IRiskProfileRepository`, `IWatchlistRepository` — cho phép cross-reference data giữa các domain
- **XML tagging:** Tất cả prompt dùng XML tags (`<portfolio>`, `<positions>`, `<fundamental_metrics>`, `<technical_signals>`, `<trade_plan>`, etc.) + markdown tables cho dữ liệu có cấu trúc → AI parse chính xác hơn
- **Fundamental data:** `IFundamentalDataProvider` + `TcbsFundamentalDataProvider` — lấy P/E, P/B, EPS, ROE, ROA, D/E, revenue growth, net profit growth từ TCBS API (`apipubaws.tcbs.com.vn`)
- **Comprehensive stock data:** `IComprehensiveStockDataProvider` + `HmoneyComprehensiveDataProvider` — lấy chỉ số tài chính (P/E, P/B, ROE, ROA, EPS, Beta, MarketCap), BCTC, kế hoạch kinh doanh, cổ tức, cổ phiếu cùng ngành, giao dịch NN, báo cáo phân tích từ 24hmoney API. Models: `HmoneyComprehensiveApiModels.cs`
- **API:** `AiSettingsController` (CRUD) + `AiController` (12 SSE streaming endpoints + 1 JSON build-context endpoint)
- **Claude models:** `claude-sonnet-4-6-20250514` (mặc định), `claude-opus-4-6-20250514`
- **Gemini models:** `gemini-2.0-flash`, `gemini-2.5-flash`, `gemini-2.5-pro`

### Frontend

- **Service:** `ai.service.ts` — CRUD settings (HttpClient) + streaming (fetch + ReadableStream → Observable)
- **Reusable panel:** `AiChatPanelComponent` — sliding panel từ phải, markdown rendering (marked), follow-up questions, token usage display, model selector dropdown, **📋 Copy Prompt button**
- **Copy Prompt (clipboard):** Nút 📋 trong AI panel header → gọi `POST /ai/build-context` → format system prompt + user message → copy vào clipboard. **Không cần API key** — dùng với Claude Max / Gemini client app bên ngoài
- **Settings page:** `/ai-settings` — provider tabs (Claude / Gemini), nhập/thay đổi API key cho từng provider, chọn model, test kết nối, xem thống kê sử dụng, xóa key
- **Integration points:** journals, portfolio-detail, trade-plan, analytics (tab Theo tháng), **market-data** (stock evaluation), header (global chat), **risk-dashboard**, **positions**, **trades**, **watchlist**, **dashboard** (daily briefing)

### Chi phí token

**Claude (Anthropic):**

| Model | Input | Output |
|-------|-------|--------|
| Sonnet 4.6 | $3/M tokens | $15/M tokens |
| Opus 4.6 | $15/M tokens | $75/M tokens |

**Gemini (Google):** Chi phí tính theo pricing của Google AI Studio, khác nhau theo model và tier.

---

## Capital Flows Visibility

> **Branch:** `feat/capital-flows-visibility` | **Trạng thái:** ✅ Done

Nâng cao vai trò của Capital Flows — từ trang riêng lẻ thành dữ liệu hiển thị xuyên suốt app.

### Dashboard Integration

- **Card "Tiền mặt khả dụng"**: Grid 5 cột, hiển thị cash balance = InitialCapital + NetCashFlow - TotalInvested
- **TWR % dưới Lãi/Lỗ**: So sánh P&L thô với hiệu suất điều chỉnh dòng vốn
- **Flow markers trên Equity Curve**: Scatter points tam giác xanh ▲ (Deposit/Dividend/Interest) và đỏ ▼ (Withdraw/Fee)
- **Smart Nudge banner**: Tự động phát hiện thay đổi giá trị >20% mà không có flow gần đây → gợi ý ghi nhận

### Analytics Integration

- **TWR vs MWR card**: So sánh song song, giải thích context (TWR > MWR = timing kém, MWR > TWR = timing tốt)
- **Flow markers trên Equity Curve**: Cùng logic với Dashboard, kích thước marker lớn hơn

### Components sửa đổi

| Component                | Thay đổi                                                          |
|--------------------------|-------------------------------------------------------------------|
| `dashboard.component.ts` | +CapitalFlowService, +cashBalance card, +TWR, +flow markers, +nudge |
| `analytics.component.ts` | +CapitalFlowService, +TWR/MWR card, +flow markers                 |

---

## Portfolio Optimizer & Risk Dashboard Improvements

> **Branch:** `feat/portfolio-optimizer-risk-dashboard` | **Trạng thái:** ✅ Done

### Portfolio Optimizer (`/risk-dashboard`)

Phân tích tối ưu hóa danh mục tích hợp trong trang Risk Dashboard:

- **Concentration Alerts**: Cảnh báo khi vị thế vượt giới hạn MaxPositionSizePercent (từ Risk Profile). Severity: warning (<1.5× limit) / danger (≥1.5× limit)
- **Sector Diversification**: Nhóm vị thế theo ngành (từ `IFundamentalDataProvider`), tính exposure %, cảnh báo khi vượt MaxSectorExposurePercent
- **Correlation Warnings**: Hiển thị cặp cổ phiếu tương quan cao (>0.5), phân loại high (>0.7) / medium (>0.5)
- **Diversification Score**: Điểm 0-100 dựa trên concentration, sector diversity, correlation, số vị thế
- **Recommendations**: Gợi ý giảm tỷ trọng, đa dạng hóa ngành, cảnh báo tương quan cao

### Risk Dashboard Improvements

- **PositionRiskItem mở rộng**: Thêm `sector`, `beta`, `positionVaR` cho từng vị thế
- **Trailing Stop Monitoring**: Giám sát trailing stop real-time, cảnh báo khi giá gần trigger (danger ≤2%, warning ≤5%), gợi ý nâng trailing stop khi giá tăng

### Backend

- **CQRS:** `GetPortfolioOptimizationQuery`, `GetTrailingStopAlertsQuery`
- **Service:** `RiskCalculationService.GetPortfolioOptimizationAsync()`, `GetTrailingStopAlertsAsync()`
- **Dependencies mới:** `IRiskProfileRepository`, `IFundamentalDataProvider` (inject vào RiskCalculationService)

**API Endpoints:**

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `GET` | `/api/v1/risk/portfolio/{portfolioId}/optimization` | Phân tích tối ưu hóa danh mục |
| `GET` | `/api/v1/risk/portfolio/{portfolioId}/trailing-stop-alerts` | Cảnh báo trailing stop real-time |

### Frontend

- **Service:** `RiskService` — thêm `getPortfolioOptimization()`, `getTrailingStopAlerts()`
- **UI:** Tích hợp trong `risk-dashboard.component.ts` — section Tối ưu hóa danh mục + Giám sát Trailing Stop

---

## Scenario Playbook cho Trade Plan

> **Branch:** `feat/capital-flows-visibility` | **Trạng thái:** ✅ Done

Mở rộng Trade Plan với chế độ kịch bản nâng cao — cây quyết định tự động đánh giá và kích hoạt hành động dựa trên điều kiện thị trường.

### Hai chế độ thoát lệnh (ExitStrategyMode)

| Chế độ | Mô tả |
|--------|--------|
| **Cơ bản (Simple)** | Mục tiêu thoát hiện tại (ExitTarget: TP/CL/Trailing) — không thay đổi |
| **Nâng cao (Advanced)** | Cây kịch bản (ScenarioNodes) với điều kiện + hành động tự động |

### ScenarioNode — Cây quyết định

Mỗi node gồm:
- **Condition**: Điều kiện kích hoạt — `PriceAbove`, `PriceBelow`, `PricePercentChange`, `TrailingStopHit`, `TimeElapsed`
- **Action**: Hành động thực thi — `SellPercent`, `SellAll`, `MoveStopLoss`, `MoveStopToBreakeven`, `ActivateTrailingStop`, `AddPosition`, `SendNotification`
- **Children**: Các node con (đệ quy) — tạo thành cây quyết định nhiều tầng

### TrailingStopConfig

| Thuộc tính | Mô tả |
|------------|--------|
| Method | `Percentage`, `ATR`, `FixedAmount` |
| TrailValue | Giá trị trail (%, ATR multiplier, hoặc số tiền cố định) |
| ActivationPrice | Giá kích hoạt trailing stop |
| StepSize | Bước nhảy tối thiểu khi nâng stop |

### 3 Preset Templates

| Template | Mô tả |
|----------|--------|
| **An toàn** | Ưu tiên bảo toàn vốn, SL chặt, chốt lời sớm |
| **Cân bằng** | Cân đối rủi ro/lợi nhuận, trailing stop vừa phải |
| **Tích cực** | Chấp nhận rủi ro cao hơn, trailing rộng, chốt lời muộn |

### Tự động đánh giá (Worker)

- `ScenarioEvaluationService` chạy trong Worker mỗi **15 phút**
- Duyệt tất cả TradePlan có `ExitStrategyMode = Advanced` và `Status = InProgress`
- So sánh giá hiện tại với điều kiện từng ScenarioNode
- Khi điều kiện khớp → kích hoạt hành động + tạo `AlertHistory` entry
- Phát domain event `ScenarioNodeTriggeredEvent`

### Backend

- **Domain:** `TradePlan` entity — thêm `ExitStrategyMode`, `ScenarioNodes` properties + methods `SetExitStrategyMode()`, `SetScenarioNodes()`, `TriggerScenarioNode()`
- **Domain Events:** `ScenarioNodeTriggeredEvent`
- **Value Objects:** `ScenarioNode` (Condition, Action, Children), `TrailingStopConfig` (Method, TrailValue, ActivationPrice, StepSize)
- **CQRS:** `TriggerScenarioNodeCommand`, `GetScenarioTemplatesQuery`, `GetScenarioHistoryQuery`, `SaveScenarioTemplateCommand`, `DeleteScenarioTemplateCommand`
- **Service:** `IScenarioEvaluationService` + `ScenarioEvaluationService` — đánh giá cây kịch bản (dùng ATR(14) thực tế cho trailing stop)
- **Entity:** `ScenarioTemplate` — user-scoped custom scenario templates

**API Endpoints:**

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `PATCH` | `/api/v1/trade-plans/{id}/scenario-nodes/{nodeId}/trigger` | Kích hoạt scenario node thủ công |
| `GET` | `/api/v1/trade-plans/scenario-templates` | Lấy danh sách templates (preset + user custom) |
| `POST` | `/api/v1/trade-plans/scenario-templates` | Lưu mẫu kịch bản tùy chỉnh |
| `DELETE` | `/api/v1/trade-plans/scenario-templates/{id}` | Xoá mẫu kịch bản |
| `GET` | `/api/v1/trade-plans/{id}/scenario-history` | Lịch sử kích hoạt scenario nodes |

### Frontend

- **Toggle mode:** Chuyển đổi Cơ bản / Nâng cao trong form Trade Plan
- **Tree editor:** Giao diện soạn cây kịch bản (thêm/xoá node, chọn condition/action)
- **Preset templates:** Chọn template An toàn / Cân bằng / Tích cực → điền sẵn cây kịch bản
- **Custom templates:** Lưu/tải mẫu kịch bản tùy chỉnh (Mẫu hệ thống | Mẫu của tôi)
- **Scenario history panel:** Hiển thị trạng thái + lịch sử kích hoạt từng node (Đã kích hoạt / Chờ / Bỏ qua)

### Tests

| Test file | Số test |
|-----------|:-------:|
| `TradePlanScenarioTests.cs` (Domain) | 20 |
| `TriggerScenarioNodeCommandHandlerTests.cs` (Application) | 3 |
| `GetScenarioHistoryQueryHandlerTests.cs` (Application) | 3 |
| `GetScenarioTemplatesQueryHandlerTests.cs` (Application) | 3 |
| `SaveScenarioTemplateCommandHandlerTests.cs` (Application) | 2 |
| `DeleteScenarioTemplateCommandHandlerTests.cs` (Application) | 3 |
| `ScenarioEvaluationServiceTests.cs` (Infrastructure) | 13 |
| `TechnicalIndicatorServiceFibonacciEma200Tests.cs` (Infrastructure) | 6 |
| `ScenarioConsultantServiceTests.cs` (Infrastructure) | 6 |
| `ScenarioAdvisoryServiceTests.cs` (Infrastructure) | 7 |

---

## P7: Symbol Timeline — Nhật ký trên Biểu đồ Giá

**Branch:** `feat/p7-symbol-timeline`

### Phase 7A: Standalone Journal Entry + Candlestick Chart

**Backend:**
- `JournalEntry` entity — nhật ký standalone gắn symbol, không cần Trade
  - 5 loại: Observation / PreTrade / DuringTrade / PostTrade / Review
  - Cảm xúc (7 trạng thái) + ConfidenceLevel (1-10) + snapshot giá + VN-Index
  - Optional link: TradeId, TradePlanId, PortfolioId
- `IJournalEntryRepository` + MongoDB implementation (collection: `journal_entries`)
- CQRS: CreateJournalEntry, UpdateJournalEntry, DeleteJournalEntry
- Query: GetJournalEntriesBySymbol, GetSymbolTimeline (unified timeline)
- API: `POST/PUT/DELETE /api/v1/journal-entries`, `GET /api/v1/symbols/{symbol}/timeline`

**Frontend:**
- `JournalEntryService` — HTTP service cho JournalEntry + Timeline
- `SymbolTimelineComponent` (`/symbol-timeline/:symbol`) — trang chính (không có mã: `SymbolPickerComponent` chọn mã với chip Gần đây / Đang nắm giữ / Watchlist, không gọi dữ liệu nào; 2026-11-29, v2.130.2):
  - Biểu đồ nến (lightweight-charts v4) với OHLCV data
  - Journal markers (📓), Trade markers (▲/▼), Alert markers (⚠️) trên chart
  - **Cập nhật 2026-11-28 (WS3):** biểu đồ là `app-indicator-chart` dùng chung với trang Thị trường: thanh chọn 6 nhóm chỉ báo, khối "Cách đọc", EMA 200 là đường thật (thay cho 3 nút EMA / S/R / Fibonacci cũ và đường EMA ngang), mốc T/J/E/A/H có tooltip, tầng cảm xúc nhật ký; nút khoảng thời gian cắt chuỗi đã tính trên dữ liệu dài hơn
  - Holding period zones tính từ BUY/SELL trades
  - Quick-add form: nhật ký inline với auto-fill giá
  - **Toàn màn hình (FIFO #33, cả trang Thị trường):** `shared/components/chart-fullscreen/ChartFullscreenComponent` bọc thanh nhóm + biểu đồ; mở = lớp phủ `fixed inset-0 z-[60]` của CÙNG cây DOM (không biểu đồ thứ hai, không tải lại, zoom/so sánh còn nguyên), khoá cuộn kiểu iOS, bẫy tiêu điểm, Esc (bỏ qua khi tour đang chạy), trả tiêu điểm; khung Cách đọc (`app-indicator-guide` riêng theo nhóm đang chọn) bên phải từ 1025px, ngăn kéo dưới (≤ 50vh) dưới đó; `indicator-chart` có input `totalHeight` (không dựng lại, chỉ `applyHeights`; tầng giá ≥ 55%, tầng dưới chia đều, không trần 120px). Chỉ giao diện: không có route hay REST mới nên không có công cụ MCP (agent không phóng to biểu đồ, chủ ý).
  - Date range selector: 1T / 3T / 6T / 1N / 3N / 5N (FIFO #32; 3N = 36 tháng, 5N = 60 tháng; trần `months` của `/analysis` và `/analysis/series` là 60). Chuỗi giá tải MỘT lần 60 tháng cho mọi khoảng rồi cắt; khoảng bắt đầu trước nến đầu của nguồn (quá 7 ngày) thì ghi "Nguồn chỉ có dữ liệu từ dd/mm/yyyy". Tỉ lệ nền VN30 và bài đếm theo mã cùng dùng `SignalSetupService.HistoryYears` = 4 năm.
  - **Thẻ "Luận điểm" (2026-11-28, item 3 PR3):** `ThesisCardComponent` cạnh biểu đồ (>1024px; xếp dưới từ 1024px trở xuống), thu gọn mặc định, tải lười `GET /company-dossier/:symbol` ở lần mở đầu (404 = "Chưa có hồ sơ" + "Tạo hồ sơ"); hiện mô hình kinh doanh, 3 rủi ro đầu, điều kiện vô hiệu (observableSignal của rủi ro isDealBreaker), ngày ký + tuổi, "Mở hồ sơ đầy đủ →" và "➕ Tạo kế hoạch" (`/trade-plan?symbol=`).
  - **Trạng thái trên URL (2026-11-28, item 3 PR1):** `range` (1T/3T/6T/1N/3N/5N), `grp` (nhóm chỉ báo) và `focus` (ngày YYYY-MM-DD giờ VN của mục đang chọn), đọc qua `queryParamMap`, ghi bằng merge + `replaceUrl`; không đụng `symbol`/`tradeId`. Trang hồ sơ công ty có nút "📈 Dòng thời gian" sang đây (chip "🏢 Hồ sơ công ty" ở chiều ngược lại đã có).
  - **Huy hiệu "hồ sơ lúc đó" trên từng giao dịch (2026-11-28, item 3 PR2):** server tính `dossierAtTrade` (`CompanyDossier.DescribeAtTrade`: unsigned / resigned-after / signed + `daysSigned` + `freshness` theo ngưỡng 90/180 của entity, ngày lịch VN); lệnh trước lần ký hiện tại chỉ báo "ký lại sau lệnh", không phán quyết. FE chỉ hiển thị (`dossier-at-trade.ts`). MCP `get_symbol_timeline` trả cùng trường.
  - Timeline detail list phía dưới chart

### Phase 7B: Event/News Overlay

**Backend:**
- `MarketEvent` entity — sự kiện thị trường (7 loại: Earnings, Dividend, RightsIssue, ShareholderMtg, InsiderTrade, News, Macro)
- `IMarketEventRepository` + MongoDB (collection: `market_events`)
- API: `POST /api/v1/market-events`, `GET /api/v1/market-events?symbol=...`
- Events được merge vào Unified Timeline API response

**Frontend:**
- `MarketEventService` — HTTP service cho sự kiện
- Event markers trên chart (📊/💰/📰/🏦) với icon theo loại
- Quick-add event form
- Filter checkboxes: toggle Nhật ký / Giao dịch / Sự kiện / Cảnh báo

### Phase 7C: Emotion Analytics & AI Review

**Emotion Ribbon (7C.1):**
- Histogram sub-chart bên dưới candlestick
- Color mapping: Tự tin=🟢, Bình tĩnh=🔵, Hào hứng=🟡, Lo lắng=🟠, Sợ hãi=🔴, Tham lam=🟣, FOMO=⚫
- Height = confidence level

**Emotion Summary Panel (7C.2):**
- Tổng nhật ký, Tự tin TB, Cảm xúc chính
- Distribution bars theo cảm xúc

**AI Timeline Review (7C.3):**
- AI chat panel use case `timeline-review`
- Context: journals + trades + emotion distribution + holding periods
- AI phân tích pattern cảm xúc → giao dịch → kết quả

**Entry points:** Watchlist 📊, Trades 📊 (icon riêng), và **mọi mã hiển thị trong danh sách trên toàn app** — 48 chỗ trên 20 file dùng `appSymbolLink` (`SymbolLinkDirective`), xem quy tắc gắn/không gắn ở [`CLAUDE.md`](../CLAUDE.md) mục *Symbol Display*.

**Đường sang hồ sơ công ty** — nút `🏢 Hồ sơ công ty` cạnh tiêu đề trang, luôn hiện. Link trong từng mốc feed chỉ xuất hiện khi hồ sơ đã có mốc ký/agent, nên mã **chưa có hồ sơ** — đúng lúc cần viết nhất — trước đây không có đường nào từ timeline sang.

**Mốc hồ sơ công ty trên timeline** (`TimelineItemDto.Type = "dossier"`):
- `signed` — mốc `ConfirmedAt`, "Ký hồ sơ công ty".
- `agent-drafted` — mốc `AgentDraftedAt`, "Trợ lý AI sửa hồ sơ — chờ bạn ký lại".
- **Giới hạn:** `CompanyDossier` không lưu snapshot theo từng lần ký, nên đây là **tối đa 2 mốc gần nhất**, không phải lịch sử tiến hoá của luận điểm. Và vì `UpdateByAgent` đặt `ConfirmedAt = null`, sau khi agent sửa thì mốc ký **không còn dữ liệu để dựng** — chỉ ca "agent soạn rồi người dùng ký lại" mới thấy đủ cả hai.

### P7 Improvements (feat/p7-improvements)

**P7.1: Emotion ↔ P&L Correlation:**
- Tính correlation giữa cảm xúc tại thời điểm giao dịch và kết quả P&L
- EmotionCorrelationDto: emotion, tradeCount, averagePnlPercent, winRate, totalPnl
- Bảng correlation với color-coded win rate + insight text

**P7.2: Confidence Calibration:**
- So sánh mức tự tin với win rate thực tế (Low/Medium/High/Very High)
- ConfidenceCalibrationDto: range, winRate, isCalibrated
- Widget thanh ngang hiển thị calibration state (Phù hợp/Quá tự tin/Chưa tự tin)

**P7.3: Behavioral Pattern Detection:**
- IBehavioralAnalysisService detect 4 patterns: FOMO, PanicSell, RevengeTrading, Overtrading
- Pattern alerts panel với severity (Critical/Warning) + mô tả + ngày xảy ra
- Tích hợp vào SymbolTimelineDto.behavioralPatterns

**P7.4: Chart UX Enhancements:**
- Chuyển từ CandlestickSeries sang LineSeries (match thực tế hiển thị)

**P7.5: Dedicated AI Timeline Review:**
- AI context phong phú: correlation + calibration + behavioral patterns + full journal/trade history
- Prompt template chuyên biệt cho trading psychology coach

**P7.6: Emotion Trend Over Time:**
- EmotionTrendDto: group theo tháng, dominant emotion, average confidence
- Stacked bar chart theo tháng + trend insight text

**P7.7: Export Timeline:**
- Xuất CSV (Ngày, Loại, Tiêu đề, Cảm xúc, Confidence, Giá, Ghi chú)
- Sao chép tóm tắt vào clipboard

**P7.8: Vietstock Event Crawl:**
- IVietstockEventProvider: GetNews + GetEvents từ Vietstock API
- CSRF token flow, /Date(ms)/ parser, ChannelID → MarketEventType mapping
- CrawlVietstockEventsCommand: on-demand crawl với dedup (Symbol + Title + Date)
- Nút "Cập nhật tin tức" trên Symbol Timeline page
- API: POST /api/v1/market-events/crawl

---

## P1: Post-Trade Review Workflow

**Branch:** `feat/p1-post-trade-review` (core); `feat/personal-finance-debt-api-frontend` (v2.48.1 fix — wire tradeId into review form)

**Backend:**

- `GetTradesPendingReviewQuery` — lấy SELL trades chưa có JournalEntry PostTrade
- Endpoint: `GET /api/v1/journal-entries/pending-review?portfolioId={id}`

**Frontend:**

- Dashboard widget "Chờ đánh giá" — hiện SELL trades chưa review, click → Symbol Timeline (kèm `tradeId` query param).
- Trades list cột "Nhật ký" — icon check/pencil cho mỗi SELL trade; pencil link cũng kèm `tradeId`.
- Symbol Timeline ở **chế độ review** khi nhận `?tradeId=...`:
  - Mở rộng khoảng thời gian mặc định lên 12 tháng để tìm được lệnh cũ từ danh sách Dashboard.
  - Banner cam "Đang đánh giá giao dịch BÁN ..." (hoặc banner xanh "Đã đánh giá" nếu journal PostTrade đã gắn trade đó).
  - Form nhật ký tự mở, prefill `entryType=PostTrade`, `priceAtTime`, `timestamp`, tiêu đề gợi ý. Khi lưu, `tradeId` được gửi kèm → backend cross-reference thành công, lệnh chuyển sang trạng thái đã review.
  - Sau lưu / bấm Hủy: `tradeId` bị xóa khỏi URL (`replaceUrl: true`) để refresh không mở lại form.

---

## P2: Stress Test — Dynamic Beta

**Branch:** `feat/p1-post-trade-review`

**Backend:**

- `CalculateStressTestAsync` trong `IRiskCalculationService` — dynamic beta từ API, fallback tính từ price correlation, fallback cuối 1.0
- Endpoint: `POST /api/v1/risk/portfolio/{id}/stress-test`

**Frontend:**

- Thay thế `estimatedBetas` hardcoded bằng API call `riskService.stressTest()`

---

## P3: Technical Indicators — Bollinger Bands + ATR

**Branch:** `feat/p1-post-trade-review`

**Backend:**

- Bollinger Bands(20, 2): upper, middle (SMA20), lower, bandwidth, %B, signal (squeeze/breakout)
- ATR(14): giá trị, ATR% (% giá hiện tại)
- Signal scoring: 6 indicators (EMA, RSI, MACD, Volume, Bollinger, ATR)

**Frontend:**

- 2 indicator cards mới trong market-data component

---

## P4: Risk Budgeting — Daily Trade Limits

**Branch:** `feat/p1-post-trade-review`

**Backend:**

- RiskProfile mở rộng: `MaxDailyTrades`, `DailyLossLimitPercent`
- `CheckRiskBudgetAsync` — đếm trades hôm nay, tính daily P&L
- Endpoint: `GET /api/v1/risk/portfolio/{id}/budget`
- `ITradeRepository.GetByPortfolioIdAndDateRangeAsync` — filter trades theo ngày

**Frontend:**

- Risk budget card "Ngân sách rủi ro hôm nay" — trades/limit, P&L, trạng thái khóa
- Risk profile form: 2 fields mới (số lệnh/ngày, giới hạn lỗ/ngày)

---

## Nền R — rủi ro ban đầu, R thực tế, kỳ vọng theo R (2026-11-24)

Mọi kết quả quy về bội số của rủi ro ban đầu (1R). Chỉ kế hoạch **Mua**; lệnh Bán chưa hỗ trợ (ẩn khỏi thống kê R). Đặc tả: `docs/superpowers/specs/2026-11-24-expectancy-decision-design.md`; plan: `docs/superpowers/plans/2026-11-24-expectancy-r-foundation.md`.

- **1R cố định:** `TradePlan.InitialRisk` {Entry, StopLoss, Quantity, RiskAmount, RiskBasis} chụp lần đầu rời Draft (qua `MarkReady` hoặc `ExecuteLot` từ Draft), chụp lại mỗi lần `Update`/`SetLots` khi còn Ready, **khoá** ở lần khớp đầu (`MarkInProgress`/`ExecuteLot`), xoá khi `Restore`. Entry nhiều lot = bình quân giá dự tính theo khối lượng dự tính. `UpdateStopLossWithHistory` không đổi 1R.
- **R:R tính khi đọc:** `RMath.ComputeRiskReward` = (giá thoát bình quân − Entry) / (Entry − SL), bình quân theo `PercentOfPosition` (không có thì `Target`). DTO có `effectiveRiskReward` + `riskRewardComputed`; field `RiskRewardRatio` đã gõ giữ nguyên. AI so ngưỡng bằng giá trị hiệu lực.
- **R thực tế:** `CampaignReviewData.RealizedR` = PnL ròng / `RiskAmount`; `RiskBasis`: `chot-ke-hoach` | `uoc-tinh` (kế hoạch cũ, theo `StopLossHistory[0].OldPrice` > 0 rồi SL hiện tại) | `khop-mot-phan` (có lot chưa khớp). Review cũ thiếu `RealizedR` được tính khi đọc, **chỉ trong DTO** (không gán vào entity vì `UpdateReviewLessons` lưu cả `ReviewData`).
- **Thắng/thua/hoà:** R > +0,1 thắng, R < −0,1 thua, còn lại hoà. % thắng = thắng / (thắng + thua), kèm khoảng Wilson 95%. **Kỳ vọng R = trung bình R của MỌI chiến dịch đã đóng, kể cả hoà.** PF theo R = tổng R thắng / |tổng R thua|, null khi không có lệnh thua (không dùng 999,99).
- **Thống kê:** `GET /api/v1/trade-plans/expectancy` — nhóm theo `StrategyId` của kế hoạch đã review (nhóm "Không gắn chiến lược", "Chiến lược không còn tồn tại", và dòng tổng); kế hoạch không tính được R bị loại khỏi mẫu. Lọc theo người gọi. FE: khối `app-expectancy-r-block` trên trang Chiến lược và Phân tích; n < 10 ghi "chưa đủ mẫu để tin". Chỉ số tiền cũ giữ nguyên, ghi chú "theo lệnh, gồm cả lãi/lỗ chưa chốt".
- **Đợt 2 (2026-11-24) — bảng kịch bản, EV và cổng kỳ vọng:** `TradePlan.OutcomeScenarios` (nhãn, xác suất %, giá thoát của CẢ vị thế), `ExpectedValue.ForPlan` = Σ (xác suất × R ròng) với R ròng = (lãi/lỗ gộp − phí khứ hồi) / 1R, chỉ tính khi tổng xác suất = 100% ± 0,5, mọi giá thoát > 0 và 1R > 0; `ImpliedWin` = tổng xác suất các kịch bản có R > +0,1. Ba dòng mặc định (Đạt kế hoạch = giá thoát bình quân các mốc chốt lời hoặc Target / Cắt lỗ / Thoát sớm–hoà tại giá vào) với xác suất để trống (chống neo). `TradePlan.Estimate` (ảnh chụp EV + % thắng ngầm định) chụp khi rời Draft, chụp lại mỗi lần sửa khi còn Ready, **khoá ở lần khớp đầu** cùng chỗ khoá `InitialRisk`, xoá khi Restore.
- **Cổng kỳ vọng — cảnh báo + lý do:** `MarkReadyWithEvGate(reason, fee)` (EV null hoặc ≤ 0 thì cần lý do ≥ 10 ký tự, lưu ở `EvGateReason`, lệnh bán không có cổng) → 400 `EV_GATE_REASON_REQUIRED`. `MarkReady()` không tham số giữ nguyên (85 test cũ và các đường ghi lại sau sự kiện). **Mọi đường rời Draft của kế hoạch Mua:** REST/AI agent/MCP `status = ready` và tạo thẳng ở Ready → qua cổng; `inprogress`/`executed` tự chuỗi từ Draft, tạo thẳng ở Executed, `ExecuteLot` từ Draft → ghi lại lệnh đã khớp, không chặn, lúc khoá ảnh chụp đặt `EvGateSkipped` nếu EV ≤ 0/chưa ước lượng và không có lý do (kể cả khi sửa xác suất thành âm sau khi qua cổng rồi mới khớp). Phí ước tính: `PlanFees` dựng từ `IFeeCalculationService` (không có thì EV chưa trừ phí, `FeesIncluded = false`).
- **Đợt 3 (2026-11-24) — độ khớp ước lượng và Kelly thận trọng:** `Calibration.Compute` so % thắng ước lượng (`Estimate.ImpliedWinProbability`, đã khoá, ÷ 100) với kết quả thật theo 4 mức [0–40) [40–55) [55–70) [70–100]; hoà (|R| ≤ 0,1) loại; mức n < 5 là chưa đủ mẫu; Brier = TB (p − o)² và lệch lạc quan (điểm %) chỉ có khi tổng n ≥ 15 (dưới ngưỡng là null). `GET /api/v1/trade-plans/calibration?strategyId` (chỉ kế hoạch Mua đã review của người gọi, ước lượng đã khoá). `KellyFromHistory.Compute`: chỉ khi thắng + thua ≥ 20; p = cận dưới Wilson 95%, b = R thắng TB / |R thua TB|, f* = (b·p − (1 − p)) / b, half-Kelly trần 25%; f* ≤ 0 hoặc toàn thua → "Không có lợi thế theo dữ liệu — Kelly = 0"; chưa có lệnh thua → "Chưa có lệnh thua để ước lượng". `POST /api/v1/risk/position-sizing?useHistory=true&strategyId=` thêm khối `kellyFromHistory` và mô hình `kelly` từ dữ liệu của người gọi; không bật thì không đổi. Trang Chiến lược/Phân tích có khối Độ khớp ước lượng; trang Kế hoạch giao dịch (khối So sánh mô hình) có công tắc "Dùng dữ liệu của tôi" (theo chiến lược của kế hoạch nếu có). MCP: `get_estimate_calibration`.

## P0.7: Campaign Review — Đóng chiến dịch & Phân tích hiệu suất

**Branch:** `feat/p7-improvements` | **Trạng thái:** ✅ Done

Cho phép đóng (review) TradePlan đã Executed với auto-calculated P&L metrics, xem trước kết quả, cập nhật bài học, và phân tích cross-plan theo tầm nhìn đầu tư.

### Domain

- **TimeHorizon enum:** `ShortTerm` (< 3 tháng) / `MediumTerm` (3-12 tháng) / `LongTerm` (> 1 năm) — gán cho TradePlan
- **CampaignReviewData value object:** Embedded trong TradePlan khi review — chứa P&L amount, P&L %, VND/ngày, annualized return, target achievement %, lessons
- **MarkReviewed(CampaignReviewData):** Thay thế MarkReviewed() cũ — bắt buộc truyền review data
- **SetTimeHorizon():** Gán tầm nhìn đầu tư cho plan
- **UpdateReviewLessons():** Cập nhật bài học sau review
- **PlanReviewedEvent:** Domain event mới khi plan được review

### Backend

- **Service:** `ICampaignReviewService` + `CampaignReviewService` — auto-calculate P&L metrics từ trades thực tế
- **Repositories mới:**
  - `ITradePlanRepository`: `GetExecutedByUserIdAsync`, `GetReviewedByUserIdAsync`, `GetReviewedByUserIdAndTimeHorizonAsync`
  - `ITradeRepository`: `GetByTradePlanIdAsync`
- **Commands:** `ReviewTradePlanCommand` (đóng chiến dịch), `UpdateReviewLessonsCommand` (sửa bài học)
- **Queries:** `PreviewPlanReviewQuery`, `GetExecutedPlansForReviewQuery`, `GetCampaignAnalyticsQuery`

**API Endpoints:**

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `POST` | `/api/v1/trade-plans/{id}/review` | Đóng chiến dịch với auto-metrics |
| `GET` | `/api/v1/trade-plans/{id}/review/preview` | Xem trước metrics trước khi đóng |
| `PATCH` | `/api/v1/trade-plans/{id}/review/lessons` | Cập nhật bài học rút ra |
| `GET` | `/api/v1/trade-plans/pending-review` | Danh sách plans chờ review (Executed) |
| `GET` | `/api/v1/trade-plans/campaign-analytics?timeHorizon=ShortTerm` | Phân tích cross-plan theo tầm nhìn |

### Frontend

- **trade-plan.service.ts:** Thêm interfaces (CampaignReviewData, CampaignAnalytics, TimeHorizon) + methods cho 5 endpoints
- **trade-plan.component.ts:**
  - Dropdown TimeHorizon trên form
  - Review panel cho plans Executed — preview + confirm
  - Hiển thị review data (P&L, lessons) cho plans Reviewed
- **campaign-analytics.component.ts:** Trang `/campaign-analytics` mới:
  - Summary cards (tổng plans, win rate, avg P&L, avg holding days)
  - Comparison table (từng plan đã review)
  - Best/Worst plan highlight
  - Lessons feed (bài học từ tất cả campaigns)
- **app.routes.ts:** Route `/campaign-analytics` → `CampaignAnalyticsComponent`

### Tests

| Test file | Số test |
|-----------|:-------:|
| `TradePlanReviewTests.cs` (Domain) | 24 |
| `CampaignReviewServiceTests.cs` (Infrastructure) | 9 |

Tổng: 796 tests pass (Domain: 603, Application: 65, Infrastructure: 127)

---

## Tài chính cá nhân (Tier 3) — 2026-04-22

Tính năng cross-cutting: tổng quan tài sản của user (CK + vàng + tiết kiệm + dự phòng + nhàn rỗi) + nguyên tắc sức khỏe tài chính + crawler giá vàng live. Shipped qua 6 PR tuần 2026-04-22, kết hợp Domain + Application + Infrastructure (gold crawler mới) + API + Frontend + Docs.

### User flow

```
1. Dashboard widget (onboarding) → click "Bắt đầu"
2. /personal-finance (onboarding form) → nhập MonthlyExpense → tạo profile
3. + Thêm tài khoản → modal form:
   • Type=Savings/Emergency/IdleCash → nhập Balance (+ InterestRate cho Savings)
   • Type=Gold → chọn Brand + Type + Quantity → FE fetch /gold-prices → hiển thị live Balance preview → Save
4. /summary refresh sau mỗi mutation → totalAssets + healthScore + ruleChecks update
5. Widget Dashboard reflect realtime
```

### 5 loại tài khoản + default accounts

Profile tạo tự động với 4 default accounts (Securities/Savings/Emergency/IdleCash). Gold account tạo on-demand khi user có nhu cầu.

| Type | Mô tả | Balance nguồn |
|------|-------|---------------|
| Securities | Chứng khoán | Auto-sync từ `IPnLService.CalculatePortfolioPnLAsync(...).TotalMarketValue` live, aggregate across all user portfolios |
| Savings | Tiết kiệm (bank) | Manual + optional InterestRate (%/năm) + optional DepositDate/MaturityDate (cho sổ có kỳ hạn) |
| Emergency | Quỹ dự phòng | Manual (không đụng vào trừ khẩn cấp) |
| IdleCash | Tiền nhàn rỗi | Manual (tiền sẵn sàng đầu tư) |
| Gold | Vàng tích trữ | **Auto-calc** từ 24hmoney live price × quantity, hoặc manual fallback |

**Gold brands**: SJC, DOJI, PNJ, Other (bucket gom BTMC/BTMH/Ngọc Hải/Mi Hồng). **Gold types**: Miếng, Nhẫn. Vàng nữ trang/trang sức không support (không phải tài sản tích trữ).

### Health Score (0-100)

3 rules với điểm trừ tỷ lệ thuận với vi phạm so với target của rule:

| Rule | Default | Max deduct | Formula |
|------|---------|:----------:|---------|
| Quỹ dự phòng ≥ N tháng chi tiêu | 6 tháng | -40 | `(required-actual)/required × 40` |
| Đầu tư (CK + Vàng) ≤ N% tổng | 50% | -30 | `(actual-max)/max × 30` |
| Tiết kiệm ≥ N% tổng | 30% | -30 | `(required-actual)/required × 30` |

**Vàng** cộng dồn vào investment (cùng Securities) cho rule MaxInvestment — theo định nghĩa user "vàng cũng là mục đầu tư". Không cộng vào savings (chỉ bank savings tính).

### Gold Price Crawler (`HmoneyGoldPriceProvider`)

- **Source**: `24hmoney.vn/gia-vang` — **không có JSON API**, data render SSR trong `<table class="gold-table">`. Parse với AngleSharp 1.3.0.
- **Quirk**: giá trả về là **full VND** (VD: 167,200,000) mặc dù UI 24hmoney label "Đơn vị: triệu VNĐ/lượng" — không scale ×1000.
- **Filter**: chỉ parse `div.brand-region` = "vàng miếng" | "vàng nhẫn". Skip nữ trang + trang sức.
- **Cache 2-tier**: fresh 5 phút (default TTL) + stale 6h fallback. Khi 24hmoney down, serve stale + log warning thay vì 500.
- **Timeout**: 30s defensively qua linked CTS (không phụ thuộc HttpClient.Timeout DI).
- **Deploy env var**: `GoldPriceProvider__PageUrl=https://24hmoney.vn/gia-vang` bắt buộc set.

### Frontend

- **`/personal-finance` page**: standalone component ~620 lines inline template. Onboarding state + 5-card net worth + health bar color-coded + 3 rule checks + accounts grid + collapsible settings + account form modal với Gold auto-calc (dropdown brand/type + live price + Balance preview).
- **Dashboard widget**: clickable card với Total Assets + Health Score bar + per-type breakdown. Onboarding variant khi chưa có profile. Silent UI on fetch error + console log.
- **Header nav**: "💰 Tài chính cá nhân" dưới group "Quản lý".

### API (6 endpoints, JWT required)

| Method | Endpoint | Chức năng |
|--------|----------|-----------|
| GET | `/api/v1/personal-finance` | Profile (404 nếu chưa có) |
| GET | `/api/v1/personal-finance/summary` | Net worth + health score + rule checks + `hasProfile` flag (200 always) |
| GET | `/api/v1/personal-finance/gold-prices` | Live gold prices từ 24hmoney (cached 5 min) |
| PUT | `/api/v1/personal-finance` | Upsert profile (get-or-create với soft-delete restore) |
| PUT | `/api/v1/personal-finance/accounts` | Upsert account (Gold 3-field → auto-calc, else manual Balance) |
| DELETE | `/api/v1/personal-finance/accounts/{id}` | Remove (block last Securities) |

### Tests

| Layer | Test files | Tests mới |
|-------|-----------|:---------:|
| Domain | `FinancialProfileTests.cs` | 39 |
| Application | `UpsertFinancialProfile/Account/Remove`, `GetFinancialProfile/NetWorthSummary/GoldPrices` tests | 22 |
| Infrastructure | `HmoneyGoldPriceProviderTests.cs` + `LiveSmoke.cs` | 17 |
| Total Personal Finance | | **78 new tests** |

Full solution: **1013 tests pass** (Domain 658, Application 115, Infrastructure 235, Api 5). Không thêm FE unit tests (consistent với precedent project).

### 6 PR Shipping

Phase 1 Domain (#77) → Phase 2 Application (#78) → Phase 3 Gold Crawler (#79/#80) → Phase 4 API+DI (#81, backend cut line) → Phase 5 Frontend (#82) → Phase 6 Docs (this PR).

### V1.2 — So sánh hiệu suất với tiết kiệm (2026-04-24)

Tab mới "So sánh với tiết kiệm" trong `/analytics`. Trả lời câu hỏi kinh điển: **"Nếu tôi gửi tiết kiệm cùng số tiền đó, đã được bao nhiêu rồi?"** — opportunity cost analysis.

**3 preset lãi suất:**
- **Sổ của tôi** (default): weighted avg theo balance của Savings accounts có `InterestRate` (disclose "N/M sổ có nhập lãi suất").
- **Cao nhất thị trường**: scrape top 12T từ `24hmoney.vn/lai-suat-gui-ngan-hang` (kênh online). Tooltip "⚠ Chỉ tham khảo" vì user không thực sự nhận được lãi này nếu chưa chọn đúng NH đó.
- **Tự nhập**: slider 0-30%/năm. Clamp tự động.
- Fallback 5%/năm nếu user chưa có Savings hoặc chưa nhập lãi suất nào.

**Client-side recompute**: backend trả `flows[]` + rate đầu tiên 1 lần. Khi user đổi preset/slider, FE tự tính lại hypothetical curve qua `Math.pow(1 + r/12, months)` — **không round-trip server**. Đồng bộ math với backend (monthly compound, running balance iterative).

**Metrics**: Danh mục thực tế | Nếu gửi tiết kiệm | Chênh lệch (VND + %). Neutral gray khi |Δ| ≤ 2%, xanh/đỏ khi vượt. Chênh lệch hiệu suất năm chỉ hiện khi ≥ 365 ngày; dưới 1 năm chỉ hiện period diff. Disclaimer "Không phải lời khuyên đầu tư" ở footer.

**Backend math invariants (từ critical review)**:
1. **Running balance iterative** — KHÔNG compound từng flow độc lập (else withdrawal zeros out interest đã sinh trước rút).
2. **Filter Deposit/Withdraw only** — Dividend/Interest/Fee = return của đầu tư → tính vào hypothetical = double-count.
3. **Monthly compound** `(1 + r/12)^months` — gần thực tế VN hơn daily.
4. `asOf` normalize về `.Date` — tránh partial-day compound leak khi `asOf = UtcNow`.
5. `OpportunityCostPercent = null` khi `hypothetical ≤ 0` (withdraw-heavy portfolio → denominator undefined).

**Scraper `HmoneyBankRateProvider`**: mirror pattern `HmoneyGoldPriceProvider`. 2 tables trên trang (offline + online) — ta parse online (rate cao hơn 0.2-0.8%). Columns 1/3/6/9/12 tháng. Cells `-` (không công bố) → skip. Top across all banks per term. Fixture captured 2026-03-25: SHB online 12T = 7.6% (top).

**Env-var cần set trước deploy**: `BankRateProvider__PageUrl=https://24hmoney.vn/lai-suat-gui-ngan-hang`. Startup warn-log nếu placeholder chưa resolve.

**Tests**: +11 scraper + 7 hypothetical + 11 query handler + 6 FE spec = **35 test mới**. Full solution 1,163 backend pass.

Chi tiết: [`docs/plans/done/investment-vs-savings-comparison.md`](plans/done/investment-vs-savings-comparison.md).

### V1.1 — Sổ tiết kiệm có kỳ hạn (2026-04-24)

Bổ sung `DepositDate` + `MaturityDate` + `CreatedAt` cho `FinancialAccount` để hỗ trợ sổ có kỳ hạn (fixed-term deposit). Cả 2 field ngày optional; chỉ áp dụng khi `Type == Savings`. Khi cả 2 set, domain enforce `Maturity >= Deposit`. Handler normalize về UTC midnight giống pattern `Debt.MaturityDate`.

**Frontend UX:** form Savings có thêm 2 `<input type="date">` + hàng preset chips **[1T][3T][6T][12T][24T][Tùy chỉnh]** — user nhập ngày mở sổ rồi bấm chip, ngày đáo hạn tự tính. Card hiển thị "📅 dd/MM/yyyy → dd/MM/yyyy" khi có.

**Bonus fix** (pre-existing): `onTypeChange()` không null `formInterestRate` khi user đổi type → state rác leak vào payload. Giờ null cả 3 field Savings-only (interest rate + 2 date).

**Tests:** +11 Domain (`FinancialProfileTests`), +4 Application (`UpsertFinancialAccountCommandHandlerTests`), +7 Frontend (`personal-finance.component.spec.ts` — mới tạo). Full solution **1,140 tests pass**.

Chi tiết: [`docs/plans/done/savings-term-dates.md`](plans/done/savings-term-dates.md).

---

## Thesis-driven Plan Discipline (Vin-style) — 2026-04-23

**Branch:** `fix/post-trade-review-tradeid-wiring` (2 commits: d7a4bda domain/application/API/migration + 8fd0e8b discipline widget backend) | **Trạng thái:** ✅ V1 Backend done

Ép kỷ luật **thesis-driven** vào quy trình tạo Trade Plan, lấy cảm hứng từ case Vinpearl Air 2019-2020 — Vingroup dám rút khỏi dự án đã đầu tư sâu khi thesis gốc không còn đúng. App trước đây chỉ ép kỷ luật **giá** (SL, Risk Budget) mà bỏ trống kỷ luật **thesis**. Tham chiếu kế hoạch đầy đủ: [`docs/plans/plan-creation-vin-discipline.md`](plans/plan-creation-vin-discipline.md).

### 4 câu bắt buộc cho mỗi plan

1. **Tại sao mua** — thesis falsifiable (con số/điều kiện cụ thể, không "tốt", "tiềm năng").
2. **Sai ở đâu thì bán** — ≥ 1 `InvalidationRule` với trigger + detail mô tả điều kiện phá thesis.
3. **Lỗ bao nhiêu** — StopLoss hiện tại (đã có từ trước).
4. **Giữ bao lâu** — `ExpectedReviewDate` + (tùy chọn) `CheckDate` trên từng rule.

### Size-based gate (ép khi transition Draft → Ready/InProgress)

Logic ở `EnsureDisciplineGate()` fold vào `MarkReady()` và `MarkInProgress()`:

| Plan size | Thesis min | InvalidationCriteria | Rule Detail min |
|-----------|-----------:|:--------------------:|----------------:|
| `Quantity × EntryPrice ≥ 5% AccountBalance` | 30 ký tự | ≥ 1 rule bắt buộc | 20 ký tự |
| Plan size < 5% account (hoặc AccountBalance null) | 15 ký tự | Optional | — |

Object fact từ form, không cheatable. Throw `InvalidOperationException` → HTTP 400 code `DISCIPLINE_GATE_FAILED` + field name để FE highlight.

### Abort workflow (mid-flight thesis invalidation)

**Method mới:** `TradePlan.AbortWithThesisInvalidation(InvalidationTrigger trigger, string detail)` — áp cho state `Ready | InProgress | Executed` (multi-lot partial-executed vẫn abort được). Khác `Cancel()` — ép ghi trigger + detail tạo learning loop. Raise `TradePlanThesisInvalidatedEvent`. `Restore()` sau abort sẽ clear `IsTriggered` flags.

**5 trigger enum (`InvalidationTrigger`):**

| Trigger | Ví dụ ngữ cảnh TTCK VN |
|---------|-------------------------|
| `EarningsMiss` | BCTC Q1 EPS < 20% YoY, trích lập dự phòng > 2× Q trước, không chia cổ tức như nghị quyết ĐHCĐ |
| `TrendBreak` | Đóng cửa dưới MA200 kèm volume > 2× TB20, khối ngoại bán ròng > 10 phiên, tự doanh xả > 50 tỷ/phiên |
| `NewsShock` | CEO/Chủ tịch bị khởi tố (FLC, TNH, VTP), chậm thanh toán trái phiếu, UBCKNN xử phạt thao túng, kiểm toán từ chối xác nhận BCTC |
| `ThesisTimeout` | Giữ 90 ngày mà giá sideways ± 3% kèm thanh khoản < 50% TB năm, ngành chính bước vào downcycle |
| `Manual` | User tự nhận thấy đang "hy vọng" thay vì phân tích, quyết định dựa trên tin Zalo/Tele |

### Discipline Score widget (shape)

**Formula hybrid (rolling 90 ngày default):**

| Sub-metric | Weight | Công thức |
|------------|-------:|-----------|
| **SL-Integrity** | 50% | `max(0, StopHonorRate − SlWidenedRate) · 100`. Multi-lot matching per-lot theo `TradeIds`. Sell direction flip sign. |
| **Plan Quality** | 30% | `% plan Status=Ready|InProgress|Executed` pass gate tại thời điểm transition |
| **Review Timeliness** | 20% | `% plan Ready/InProgress` đã review thesis trong 3 ngày kể từ `CheckDate/ExpectedReviewDate` |

Null denominator → sub-metric null → weighted avg re-normalize weights (`M11` fix). Color-code: ≥ 80 xanh ("Kỷ luật Vin") / 60-79 vàng ("Cần cải thiện") / < 60 đỏ ("Trôi dạt") / null ("Chưa đủ dữ liệu").

**Primitive hiển thị trong widget:** **Stop-Honor Rate** = `trades lỗ đã đóng với exitPrice ≥ plannedSL / tổng trades lỗ đã đóng`, dạng "87% (13/15 lệnh)".

### API endpoints

| Method | Endpoint | Mô tả |
|--------|----------|-------|
| `POST` | `/api/v1/trade-plans/{id}/abort` | Body `{ trigger, detail }` → `AbortTradePlanCommand` → raise `TradePlanThesisInvalidatedEvent` |
| `GET` | `/api/v1/me/discipline-score?days=90` | Query `GetDisciplineScoreQuery` → 3 components + Stop-Honor Rate + sample size + trend. Cache 5 phút (IMemoryCache), invalidate on `TradeClosedEvent`/`PlanReviewedEvent`/`TradePlanThesisInvalidatedEvent` |

### Migration + Legacy plan strategy

**Migration-first deploy gate:** `scripts/migrations/2026-04-23-tradeplan-thesis-rename.mongo.js` phải chạy **trước** khi deploy code mới. Step 1: rename `reason → thesis`, init `invalidationCriteria: []`/`expectedReviewDate: null`/`legacyExempt: true` cho doc chưa migrated. Step 2 idempotent: fill placeholder `"(legacy — thesis không ghi khi tạo...)"` cho `thesis: ""`. **KHÔNG dùng BsonElement alias** — MongoDB driver 3.6.0 chỉ hỗ trợ 1 key per property.

**Graduated deprecation 4 mốc (T+0/T+1/T+3/T+6):**

| Mốc | Plan legacy (Draft/Ready/InProgress) | Banner |
|-----|--------------------------------------|--------|
| **T+0** (V1 ship) | Exempt khi edit Draft; gate khi transition | Banner vàng "Plan legacy — thesis chưa đầy đủ" |
| **T+1 tháng** | Như trên + soft warning "Còn 60 ngày" | Banner đỏ nhẹ |
| **T+3 tháng** (hard) | Gate áp cho edit plan-level field. **Whitelist**: `UpdateStopLossWithHistory`/`TriggerScenarioNode`/`TriggerExitTarget`/`ExecuteLot`/`AbortWithThesisInvalidation` KHÔNG bị chặn (M4 fix) | Modal cứng khi edit plan-level |
| **T+6 tháng** | Xoá cờ `LegacyExempt`. Plan chưa fill → mark `archived-no-thesis`, filter khỏi analytics mặc định | — |

### Tests

Tổng 1106 tests pass. V1 thêm:

| Layer | Test file | Tests mới |
|-------|-----------|:---------:|
| Domain | `TradePlanAbortTests.cs` + `TradePlanDisciplineGateTests.cs` + updates `TradePlanTests`/`TradePlanScenarioTests`/`TradePlanReviewTests` | **23** |
| Application | Discipline score calculator tests + `AbortTradePlanCommandHandler` + updates `GetScenarioHistoryQuery` | **6** |
| Infrastructure | `DisciplineScoreCalculator` integration + updates `CampaignReviewService`/`ScenarioAdvisoryService`/`ScenarioEvaluationService` tests | **14** |

### V2.1 — Pending reviews page + API + locale vi-VN (2026-04-23, done)

- **Query + endpoint:** `GetPendingThesisReviewsQuery` → `GET /api/v1/me/thesis-reviews/pending` trên `DisciplineController`. List plan Ready/InProgress có `InvalidationRule.CheckDate ≤ today + 2` (VN local) HOẶC `ExpectedReviewDate ≤ today` mà chưa triggered. Exclude: Draft, Cancelled/Reviewed (repo tier), LegacyExempt, rule đã triggered. Sort DESC theo `DaysOverdue` → urgent nhất lên đầu. Dùng `GetActiveByUserIdAsync` (DB filter) + `TimeZoneInfo` VN (UTC+7) cho day-granularity comparison.
- **Page FE:** `/pending-reviews` standalone component — card với urgency color (amber 0-2 ngày, red ≥ 3 ngày), badge reason (trigger type "KQKD lệch" / "Gãy trend kỹ thuật" / "Tin tức đột biến" / "Quá hạn" / "Tự nhận xét" + "Review định kỳ"), "Mở plan →" link `/trade-plan?loadPlan={id}`.
- **Dashboard widget link:** "🔔 [count] Plan cần review lý do đầu tư →" trong Discipline widget footer; widget ẩn khi `totalPlans === 0` hoặc lỗi.
- **Locale vi-VN:** `main.ts` đăng ký `localeVi`/`localeViExtra` + `LOCALE_ID = 'vi-VN'` provider → DatePipe/CurrencyPipe tự format kiểu VN; 1 chỗ `'yyyy-MM-dd'` legacy đổi sang `'dd/MM/yyyy'`. `<input type="date">` vẫn theo OS locale (không Angular-controllable).
- **Việt hóa:** "Thesis" → "Lý do đầu tư" xuyên suốt UI (widget, form, page, modal). Giữ TypeScript identifier (`thesis` property, `ThesisTimeout` enum, route) không đổi.
- **10 handler tests mới** (total 146 Application tests). **Timezone fix** đã xử bug VN UTC+7 off-by-one mà 3-agent review phát hiện (dùng `TimeZoneInfo.ConvertTimeFromUtc` + day granularity).

### V2.2+ Roadmap (deferred sau trial window 1-2 tuần)

- **V2.2:** `ThesisReviewService` hosted cron daily 07:00 Asia/Ho_Chi_Minh → tạo `AlertHistory` hoặc Notification cho plan due. User mở app thấy nudge mà không cần tự check `/pending-reviews`.
- **V2.3:** `TradePlanThesisInvalidatedEvent` handler → P7 BehavioralPattern (`DisciplinedAbort` pattern khi user abort đúng trigger EarningsMiss/TrendBreak, `SunkCostHold` khi plan lỗ sâu mà không abort).
- **V3 (drill-down):** `/discipline-report` với cost-of-violations (Tradervue-inspired: "Nới SL underwater làm mất -X triệu trong 30 ngày"), period-over-period compare.
- **V4:** Core/Satellite portfolio-level (`Portfolio.CoreTargetPercent` default 70%) + size-based gate extension.
- **V5:** Drawdown escalation ladder (5% / 15% / 30% → force modal review thesis).

### UX polish backlog (từ 3-agent review PR #94, user chưa chốt)

- Pending reviews card inline action "Vẫn giữ (reset review date)" / "Cắt ngay" (modal abort in-place) thay vì điều hướng `/trade-plan`
- Form "Kỷ luật mua" accordion trên mobile (3 section stack quá dày trên 360px)
- Empty state `/pending-reviews` thêm CTA "Tạo plan mới" / "Xem tất cả plan"
- Portfolio name badge trên card pending-review (khi user có > 1 portfolio)
- Terminology revisit: "Lý do đầu tư" vs "Luận điểm mua" vs "Cơ sở mua" — agent UX nghĩ "luận điểm" chuẩn hơn để nhắc falsifiable claim, nhưng user chốt "lý do đầu tư" nghe gần hơn retail VN

---

## Dashboard Decision Engine V1.1 — 2026-05-04

> Plan đầy đủ: [`docs/plans/done/dashboard-decision-engine.md`](plans/done/dashboard-decision-engine.md). Pivot Dashboard từ "display state" → "ép user xử lý quyết định kỷ luật". Roadmap 5 phase ship trong 3 PR (~2.5 tuần solo).

### PR-1 (P1+P2) — shipped 2026-05-04

- **Home PR2 (2026-11-28) — gộp hai widget tài chính:** thẻ "Tài chính cá nhân" nằm riêng bị bỏ; `app-networth-summary` ở vị trí #2 gộp Net Worth + Reality Gap + Tổng tài sản − Nợ + cảnh báo nợ lãi cao + sức khoẻ + chia tài sản (thu gọn mặc định); hero đầu tư đổi tên "Tổng quan đầu tư". Thay quyết định "giữ cả hai" của v1.1.
- **P1 — Reality Gap CAGR + NetWorth widget tách riêng:** `cagrTargetSet=true` default → user mở app lần đầu thấy ngay "đang lệch X điểm % so với mục tiêu CAGR 15%". Tách `<app-networth-summary>` thành widget compact 3-line ở vị trí #2 (sau Decision Queue), giữ Compound Growth Tracker đầy đủ ở giữa page.
- **P2 — AI rebrand "Bản tin" → "Phản biện danh mục":** đổi vai AI từ news-reader (passive) → adversarial coach. Use-case backend `portfolio-critique` (3 điểm phản biện, mệnh lệnh, KHÔNG khen, KHÔNG động viên). Button label `🥊 AI phản biện danh mục`.

### PR-2 (P3) — shipped 2026-05-04

- **Decision Queue mở rộng tại chỗ (2026-11-28, Home PR1):** nút "Xem thêm N ▾" (`<button>`, không còn link sang /risk-dashboard) mở đủ danh sách trong thẻ (`showAll`, `max-h-[70vh] overflow-y-auto`), "Thu gọn ▴" về 5 việc; không lưu qua tải lại, giữ qua `loadQueue()`/xử lý một việc.
- **Decision Queue + Empty state Positive:** gộp 3 nguồn alert rời (Risk Alert Banner + Advisory Widget + Pending Review section) thành 1 widget duy nhất ở vị trí #1 trên Home. Sort severity desc (Critical đầu tiên), dedupe theo (Symbol, PortfolioId), cap 5 items với overflow link `/risk-dashboard`.
- **Nhật ký tâm trạng `/mood-journal` (2026-11-28, item 10 PR2):** lịch 90 ngày VN (màu + biểu tượng ■▲▼✕□, tooltip/aria-label, chi tiết khi bấm), số ngày theo tâm trạng, danh sách ngày đặt lệnh khi cảm xúc (cờ do server tính), "Xem bảng"; hero Trang chủ có link "xem lịch sử" và nhãn "(từ agent)". Palette đã chạy `validate_palette.js` sáng/tối.
- **Lịch sử tâm trạng + MCP (2026-11-28, item 10 PR1):** `MoodCheckIn.Changes[]` (tối đa 20, có nguồn web/mcp), `GET /mood/history`, MCP `get_mood_history` / `set_today_mood`; ngày đặt lệnh khi đang cảm xúc (`emotionalTrade`); Bình tĩnh do agent ghi không mở khoá lớp phủ, agent không đụng được dấu "đã bấm qua lớp phủ". Màn xem lịch sử: xem dòng kế bên (item 10 PR2).
- **Tín hiệu phía vào lệnh (2026-08-09, ADR-0009):** queue thêm 2 loại. **Thiếu stop-loss** (Warning) — vị thế đang mở chưa đặt SL, trước đây bị bỏ qua im lặng nên rủi ro lớn nhất lại vô hình. **Cơ hội mua** (Info) — mã trong watchlist có giá về ≤ "Mục tiêu mua"; xếp dưới mọi cảnh báo rủi ro để dọn vị thế đang lỗ trước khi mua thêm. Cả hai không có `tradePlanId` nên nút BÁN tự ẩn.
- **Empty state positive (v1.1):** khi 0 alert → hiển thị `✅ Hôm nay đang kỷ luật + 🔥 X ngày` (streak = ngày liên tiếp gần nhất không có SL violation) thay vì widget biến mất. Streak ẩn khi user chưa có plan (`hasData = false`).
- **Backend:** `DecisionsController.GetQueue` aggregate 5 sources qua `Task.WhenAll` (StopLossHit / ScenarioTrigger / ThesisReviewDue / MissingStopLoss / BuyOpportunity). `DisciplineController.GetDisciplineStreak` reuse logic SL-violation từ `DisciplineScoreCalculator`. 28 xUnit handler tests.
- **Frontend:** `DecisionQueueComponent` + `DecisionService` + `DisciplineService.getStreak()`. XÓA HẲN 3 widget cũ trên Dashboard (~180 LOC). 10 Karma tests.

### PR-3 (P4 + P5) — shipped 2026-05-04

- **P4 — Inline action buttons:** mỗi DecisionItem có 2 button resolve in-place. **Qua MCP:** agent đọc hàng đợi bằng `get_decision_queue` và xử lý theo hướng GIỮ bằng `hold_decision` (lý do ≥ 20 ký tự, cùng validator với giao diện). **Không có đường BÁN qua MCP** — `action` không phải tham số của tool nên `ExecuteSell` không tới được; agent muốn bán thì dùng `create_trade` sau khi thống nhất khối lượng với người dùng. `JournalEntryType.Decision` cũng không đặt được từ `create_journal_entry`/`update_journal_entry` (400) vì đó là cờ dập cảnh báo.
- `🔪 BÁN THEO KẾ HOẠCH` chỉ enable khi item có `tradePlanId` — **điều hướng sang màn hình bán `/trades/create` với form điền sẵn** (`symbol`, `portfolioId`, `direction=Sell`, `planId`, `price`, `quantity` từ kế hoạch), người dùng sửa được số lượng rồi mới ghi lệnh. Không tạo lệnh và không resolve lúc bấm (đổi 2026-08-13). Đường `ExecuteSell` ở backend vẫn còn nhưng không còn caller từ FE. `✋ GIỮ + GHI LÝ DO` expand inline note textarea (≥ 20 ký tự sau Trim → enable submit), tạo `JournalEntry` với `EntryType=Decision` + Tags `["decision-hold", "trigger:{type}"]`. Optimistic remove khỏi list sau success. Per-item error map hiện error ở cả BÁN lẫn GIỮ flow. Defense-in-depth: validate cả `plan.UserId` và `portfolio.UserId` match request.UserId.
- **P5 — Remove 3 widget noise:** Market Index strip (~20 LOC) + Mini Equity Curve chart (~100 LOC method + ~20 LOC template + `@ViewChild` + chart instance + range buttons) + Quick Actions row (~52 LOC) khỏi Home. GIỮ Watchlist (UX agent flag mạnh: phá pre-trade routine entry discipline). GIỮ `equityCurveData` + `loadEquityCurve` vì period stats badge ở timeframe selector vẫn phụ thuộc.
- **Backend:** `ResolveDecisionCommand` + validator (Note ≥ 20 chars) + handler. Endpoint `POST /api/v1/decisions/{id}/resolve`. `JournalEntryType.Decision` enum value mới. 11 xUnit tests (single-lot, multi-lot, user isolation, portfolio ownership defense, plan-not-found, no-executed-lots, symbol fallback, validator).
- **Frontend:** `DecisionService.resolve()` + `DecisionQueueComponent` mở rộng với inline buttons + per-item error handling. 7 Karma tests mới (BÁN call API, cancel confirm, expand note, disabled short note, optimistic remove, hide BÁN no plan, show BÁN error).

---

## Sự kiện quyền (cổ tức & chia tách) — 2026-08-08

Ghi nhận cổ tức tiền mặt, cổ tức cổ phiếu và chia tách cổ phiếu; tính lại giá vốn và lãi/lỗ. Chi tiết quyết định kiến trúc: [ADR-0010](adr/0010-corporate-actions-position-projection.md). Hướng dẫn người dùng: `frontend/src/assets/docs/su-kien-quyen.md` (Help topic `su-kien-quyen`).

**Vấn đề đã sửa:** trước đây app không biết đến sự kiện quyền, nên từ ngày GDKHQ tới ngày cổ phiếu về tài khoản (1–2 tháng), danh mục hiển thị **lỗ giả 23%** và cảnh báo cắt lỗ **kích hoạt nhầm**.

| Thành phần | Vai trò |
|---|---|
| `CorporateAction` (Domain) | Bản ghi bất biến. Ba loại: `CashDividend`, `StockDividend`, `StockSplit` |
| `PositionBuilder` (Application/Common) | Hàm thuần dựng vị thế đã điều chỉnh — **nguồn duy nhất** cho giá vốn/số lượng |
| `CorporateActionAdjuster` (Application/Common) | Điều chỉnh giá ngưỡng (vào/cắt lỗ/mục tiêu) tại thời điểm đọc. `AdjustPrice` cho mức giá, `AdjustDelta` cho khoảng cách giá |
| `TradePlanPriceAdjuster` (Application/Common) | Quy giá trên `TradePlan` (giá nhập, ngưỡng node, giá kích hoạt, biên trượt) về mặt bằng hiện tại |
| `/corporate-actions` (Frontend) | Nhập, xem trước tác động, xác nhận đã về, xoá |

**Đã đấu nối — mọi đường ra quyết định:** `PnLService`, `GetActivePositionsQuery`, `PriceSnapshotJobService` (job cảnh báo), `GetStopLossTargetsQuery`, cả **bốn method** của `RiskCalculationService` (`GetPortfolioRiskSummaryAsync`, `GetTrailingStopAlertsAsync`, `CheckRiskBudgetAsync`, `CalculateStressTestAsync`), `ScenarioEvaluationService` và `ScenarioAdvisoryService`. `SnapshotService` tự đúng vì đã đi qua `IPnLService`.

**Chưa làm — thống kê, không ra quyết định:** `BacktestEngine`, `BehavioralAnalysisService`, `StrategyPerformanceService`, `CampaignReviewService`, `DisciplineScoreCalculator`, `GetSymbolTimelineQuery`, `GetAllPortfoliosQuery.TotalInvested`; tự động lấy sự kiện từ 24hmoney; quyền mua ưu đãi và sáp nhập.

**MCP kế hoạch, lãi/lỗ, cảnh báo (2026-11-24):** 10 tool chỉ đọc — `get_scenario_suggestion`, `list_scenario_templates`, `get_plan_scenario_history`, `preview_plan_review`, `list_plans_pending_review`, `get_portfolio_pnl`, `get_position_pnl`, `get_pnl_summary`, `list_alert_rules`, `get_alert_history`. Tổng 80 tool MCP.

**MCP tiện ích đọc (2026-12-05):** 16 tool tiện ích chỉ đọc (2026-12-05, FIFO #27 R3a), cùng query với REST: thị trường `get_batch_prices` (1–50 mã), `get_market_index`, `get_stock_detail`, `get_trading_history_summary`, `get_top_fluctuation` (`floor` mặc định 10), `get_market_events` (`from`/`to` YYYY-MM-DD); hồ sơ công ty `list_dossiers_needing_review`, `get_suggested_invalidation_rules`; routine `get_routine_history` (`days` mặc định 30, tối đa 365), `list_routine_templates`, `get_suggested_routine_template`; tài chính cá nhân `get_financial_profile`, `get_gold_prices`; tiền tệ `get_exchange_rates` (mặc định USD), `convert_currency`; rủi ro `get_stress_test` (chỉ tính, danh mục lạ bị từ chối). Dữ liệu cá nhân chỉ của người gọi (UserId từ `sub`); dữ liệu thị trường/tiền tệ công khai.
**MCP phí và hiệu suất hộ gia đình (2026-12-06):** 4 tool chỉ đọc (2026-12-06, FIFO #27 R3b), mỗi tool một query mỏng chuyển 1:1 sang đúng lời gọi dịch vụ mà controller REST đang gọi: `calculate_custody_fees` (phí gốc + VAT + tổng; `months` mặc định 1), `calculate_transfer_fees` (`transferAmount` > 0, `security` Stock/Bond/ETF/Derivative/Fund, VND), `get_household_performance` (TWR + CAGR gộp mọi danh mục của người gọi), `get_bank_rates` (lãi suất cao nhất theo kỳ hạn, công khai).
**MCP ảnh chụp danh mục, chiến lược, back-test (2026-12-05):** 11 tool chỉ đọc (2026-12-05, FIFO #27 R2): `get_snapshot_at_date`, `get_snapshot_range` (`from`/`to` mặc định 3 tháng, `lastN` mặc định 120, tối đa 366), `compare_snapshots`, `list_strategies`, `get_strategy`, `get_strategy_performance`, `compare_strategies` (1–10 id, một id lạ làm cả lời gọi bị từ chối), `list_backtests`, `get_backtest` (chỉ số + số điểm, không kèm đường cong/lệnh), `get_backtest_equity_curve` (`lastN` mặc định 250, tối đa 2000), `get_backtest_trades` (`limit` mặc định 200, tối đa 1000). Cùng query với REST, kiểm chủ trong handler; danh sách dài trả kèm `total`.

**MCP rủi ro mở rộng (2026-11-24):** 7 tool chỉ đọc — `get_risk_profile`, `get_drawdown`, `get_correlation`, `get_portfolio_optimization`, `get_sector_exposure`, `get_risk_budget`, `get_strategy_expectancy`. Tổng 70 tool MCP.

**Cấu trúc giá dài hạn: SMA, đỉnh đáy 52 tuần, kênh Donchian, Trend Template (2026-11-28):** `TechnicalSeriesResult` có Sma50/150/200 (trung bình đơn giản, không phải EMA) và Donchian20High/Low, Donchian55High/Low, ExitLow10 (đỉnh/đáy của các phiên TRƯỚC, không tính phiên hiện tại); `TechnicalAnalysisResult` có giá trị phiên cuối của chúng cùng Week52High/Low (250 phiên gần nhất, null khi chưa đủ), PctBelowWeek52High, PctAboveWeek52Low và `TrendTemplate` (các tiêu chí Minervini với giá trị và khoảng cách theo %, không có kết luận tổng). Tính trong `Application/MarketData/Trend/` (hàm thuần). Thiếu dữ liệu là null, không 0; chuỗi chưa điều chỉnh theo sự kiện quyền thì không tính gì (như bộ dò mô hình), các dòng Trend Template ghi "Giá chưa điều chỉnh". Đạt/không đạt quyết định trên số chưa làm tròn (làm tròn chỉ để hiển thị). FE: thẻ `app-trend-template-card` dưới biểu đồ nhóm Xu hướng, kênh Donchian và đỉnh/đáy 52 tuần trong nhóm Mốc giá. MCP `get_technical_analysis` và `get_technical_series` mang các trường mới (chỉ đọc).

**Ứng viên mô hình Cốc tay cầm (2026-11-28, PR A):** `GET market/stock/{symbol}/analysis` và MCP `get_technical_analysis` có thêm `patternCandidates` (rỗng hoặc 1 phần tử): số đo, `criteria[]` (rule, value, passed, required), `state` (forming, near-pivot, broke-out-unconfirmed, broke-out-with-volume), phần "nếu sai" (`stopPrice` ngay dưới đáy tay cầm, `riskPct`, `targetPrice` = pivot + độ sâu cốc, `rewardRisk` theo R), KHÔNG điểm số/xác suất. Thẻ "Ứng viên mô hình" và 3 đường ngang trên biểu đồ ở trang Thị trường và Dòng thời gian mã. Thống kê tỉ lệ thành công và cột ở trang Sàng lọc chưa làm (PR B và PR thống kê riêng).

**Mốc bẫy (2026-11-28, PR A1):** `GET market/stock/{symbol}/analysis` và MCP `get_technical_analysis` có thêm `trapEvents` (cũ trước, tối đa 12): `failed-breakout` hoặc `bear-trap`, `breakoutDate`/`returnDate`/`confirmedDate` (t+5), `levelPrice`, `stopPrice` + `riskPct` ("nếu sai"), `excursionPct`; KHÔNG có tần suất/tỉ lệ/xác suất. Mốc vẽ hồi tố trên biểu đồ ở trang Thị trường và Dòng thời gian mã. Thống kê kết quả (PR A2) chưa làm.

**Tần suất lịch sử của mẫu giá (2026-11-28, PR A2, v2.129.0):** `GET market/stock/{symbol}/analysis` và MCP `get_technical_analysis` có thêm `historicalStats` (KHÔNG phụ thuộc mã: thống kê của rổ VN30 từ một lần chạy back-test tĩnh, `runDate`/`windowStart`/`windowEnd`/`universe`, `isStale` khi quá 180 ngày). Mỗi `kinds[]` (`cup-with-handle`, `donchian-20`, `donchian-55`, `bear-trap`) có `episodes`, `clusters`; chỉ khi `ratesShown` (≥ 30 lần độc lập VÀ ≥ 30 cụm) mới có `outcomes` (đạt +2R trước / chạm cắt lỗ trước / hết hạn: `count`, `pct`, khoảng Wilson 95% `low95`/`high95` tính theo SỐ CỤM), `failedBreakout` (chỉ donchian), `adverseExcursion` (p50, p90; 2 phiên đầu và cả lệnh), `noClearEdge` khi hai khoảng đạt +2R và cắt lỗ chồng nhau; dưới ngưỡng chỉ có `countsText` (cốc tay cầm: 9 lần, không tỉ lệ). Danh sách trường cố định, có test phản chiếu và test khoá JSON MCP; không có điểm số, xác suất hay phán quyết. UI: thẻ thu gọn `app-pattern-stats-card` ("Khi giá vượt đỉnh 20 / 55 phiên") ở nhóm Xu hướng của trang Thị trường và Dòng thời gian mã; không thêm marker nào lên biểu đồ.

**Kịch bản hiện tại so với lịch sử (2026-11-29, FIFO #17, số liệu từ lần chạy back-test trực tiếp ngày 29/11/2026):** `GET market/stock/{symbol}/analysis` và MCP `get_technical_analysis` có thêm `currentScenario` (luôn có; không có kịch bản thì kèm `reason`: `insufficient-history` | `unadjusted` | `stale` | `no-scenario`). `states[]` (tối đa 2, mới nhất trước, không kết luận chung): `key` (`breakout-20`, `breakout-55`, `failed-breakout` = bẫy tăng, `breakdown-20`, `bear-trap` = bẫy giảm), `definition`, `signalDate`, `ageSessions`, `bucket` (`0` | `1-5`), `level`, `invalidationLevel` + `invalidationRule` (cũng là mức cắt lỗ của mô phỏng lịch sử), `sessionsLeftInWindow`, `historicalMatch` (số liệu lịch sử CÓ ĐIỀU KIỆN theo trạng thái và nhóm tuổi: kịch bản tăng có `outcomes`, kịch bản giảm có `forwardChanges` 5/10/20 phiên, `closedBelowEntryAt10`, `maxFurtherDrop`, `becameBearTrap`; % chỉ khi `ratesShown` = đủ 30 lần độc lập VÀ 30 cụm, Wilson theo số cụm; dưới ngưỡng chỉ `countsText`), `historicalMatchNote` khi chưa có số liệu, `ownEpisodes` (số lần và ngày các lần trước của CHÍNH mã, không tỉ lệ), cùng `caveats`, `isVn30`/`vn30Note`, `disclaimer`. Danh sách trường cố định, có test phản chiếu và test khoá JSON MCP; không có điểm số, xác suất, dự đoán hay phán quyết. UI: thẻ `app-current-scenario-card` ở nhóm Tổng hợp của trang Thị trường và Dòng thời gian mã (bấm ngày của một lần trước thì biểu đồ đưa tới đó qua `focusDate`).

**MCP dữ liệu thị trường (2026-11-24):** 6 tool chỉ đọc cho agent — `get_stock_price`, `get_price_history`, `get_market_overview`, `search_stocks`, `get_technical_analysis` (không có `ema200`), `get_technical_series` (`lastN` 5–120, mặc định 30). Tổng 63 tool MCP.

**Chưa làm — MCP:** chưa có `CorporateActionTools`, nên agent không nhập/xác nhận/xoá được sự kiện quyền. Ghi trong [backlog MCP](plans/mcp-p1-p4-tools-expansion.md#follow-up-ngoài-4-slice).

### Đợt 2 — hạn mức rủi ro & kịch bản thoát lệnh (2026-08-09)

| Đường | Sai ở đâu trước đây | Sửa |
|---|---|---|
| `CheckRiskBudgetAsync` | `buys.Average(b => b.Price)` — trung bình **không trọng số** trên trade thô, bỏ qua phí/thuế và cổ phiếu thưởng. Lệch tới mức đổi dấu lãi/lỗ → **khoá giao dịch** oan | Lãi/lỗ trong ngày = `RealizedPnL` tính đến hôm nay trừ đi tính đến hết hôm qua, cả hai qua `PositionBuilder` |
| `CalculateStressTestAsync` | Số lượng ròng từ trade thô → thiếu cổ phiếu từ sự kiện quyền | `PositionBuilder.Build(...).TotalQuantity` (gồm cả phần chưa về, vì giá đã điều chỉnh rồi) |
| `ScenarioEvaluationService` (job nền) | So giá kế hoạch chưa điều chỉnh với giá thị trường đã điều chỉnh → **tự kích hoạt bán/cắt lỗ sai** | `TradePlanPriceAdjuster` cho giá nhập, ngưỡng `PriceAbove`/`PriceBelow`, giá kích hoạt trượt, biên trượt `FixedAmount`, bước nhảy |
| `ScenarioAdvisoryService` | Như trên, thêm việc hiển thị ngưỡng gốc trong lời khuyên | Như trên; mô tả vùng giá cũng in ngưỡng đã quy đổi |

Ba mốc thời gian mới. Hai cái đầu chia đôi phạm vi điều chỉnh khi đọc, cái thứ ba thuộc loại khác hẳn:

- `TradePlan.PricesSetAt` — giá nhập / cắt lỗ / mục tiêu của kế hoạch.
- `TradePlan.ScenarioPricesSetAt` — ngưỡng trong cây kịch bản. Tách riêng vì sửa nhánh kịch bản không đặt lại giá nhập; dùng chung một mốc thì thao tác đó sẽ vô hiệu hoá việc điều chỉnh giá nhập.
- `TrailingStopConfig.PriceBasisAt` — mặt bằng giá của `HighestPrice`/`CurrentTrailingStop`. Hai giá trị này là quan sát thị trường **được ghi đè trở lại**, nên không điều chỉnh tại thời điểm đọc được (lần ghi kế tiếp lưu giá ở mặt bằng mới, lần đọc sau lại hạ thêm lần nữa). Chúng được quy đổi **đúng một lần** rồi đánh dấu bằng mốc này.

Không phải field số nào cũng là giá: `ConditionValue` là giá với `PriceAbove`/`PriceBelow` nhưng là phần trăm với `PricePercentChange` và số ngày với `TimeElapsed`; `TrailValue` chỉ là tiền khi `Method = FixedAmount`. Khoảng cách giá (biên trượt, bước nhảy) chỉ chia theo hệ số, **không** trừ cổ tức tiền mặt — cổ tức dịch cả mặt bằng chứ không làm khoảng cách hẹp lại.

Hai lỗi nữa tìm ra trong lúc review, cùng lớp vấn đề nên sửa luôn:

- **Sự kiện công bố trước chưa được áp.** `CorporateActionAdjuster` chỉ chặn dưới theo mốc giá, không chặn trên. Sự kiện nhập lúc công bố (thường trước ngày GDKHQ vài tuần) làm mọi ngưỡng bị chia 1,3 ngay lập tức trong khi giá thị trường chưa đổi. Nay chặn trên bằng `ExDate ≤ hôm nay`, giống `PositionBuilder` vốn đã làm.
- **Thứ tự trong ngày GDKHQ.** `PositionBuilder` xếp lệnh khớp trước sự kiện quyền cùng ngày. Sai: quyền chốt theo danh sách cổ đông cuối ngày liền trước, nên người bán trong ngày GDKHQ vẫn hưởng và người mua hôm đó thì không. Bán 500 CP đúng ngày GDKHQ bị tính giá vốn chưa điều chỉnh → lỗ giả gấp mấy chục lần.

---

## Hồ sơ công ty & điều kiện chặn lập kế hoạch — 2026-08-10 (hoàn tất 3 chặng)

**Trạng thái:** ✅ Chặng 1 (entity + gate + trang hồ sơ), ✅ chặng 2 (5 tool MCP + dịch lỗi cổng + số liệu doanh nghiệp cạnh ô viết), ✅ chặng 3 (đề xuất điều kiện từ hồ sơ + nhắc soát lại).

Không cho tạo Trade Plan mới cho một mã khi chưa có hồ sơ hiểu doanh nghiệp — kiếm tiền bằng gì, moat ở đâu, rủi ro nào và biết nó đang xảy ra bằng dấu hiệu gì — đã được chính người dùng ký và còn hiệu lực. Mục đích: gate "Lý do đầu tư" (Thesis) hiện có đếm được độ dài câu chữ, không đếm được hiểu biết; "HPG đầu ngành thép, triển vọng tốt" đủ 30 ký tự và không kiểm chứng được gì. Quyết định thiết kế + đánh đổi: [ADR-0011](adr/0011-company-dossier-gate-at-plan-creation.md). Spec đầy đủ Q1-Q15: [`docs/superpowers/specs/2026-08-09-company-dossier-design.md`](superpowers/specs/2026-08-09-company-dossier-design.md).

### Nội dung hồ sơ — sống theo mã, không theo lệnh

Viết một lần cho HPG, mọi plan HPG sau dùng lại — khác với "Lý do đầu tư" phải gõ lại mỗi lệnh.

| Khối | Gate? |
|---|:---:|
| Doanh nghiệp này kiếm tiền bằng gì (`BusinessModel`) | ✅ |
| Lợi thế bền (`Moats`, danh sách) | ✅ |
| Rủi ro xếp hạng 1..N + **dấu hiệu quan sát được bắt buộc** cho mỗi rủi ro + tối đa 1 đánh dấu "hủy diệt" (`RiskFactors`) | ✅ |
| Ghi chú tự do (`Notes`) | ❌ |

### Ngưỡng đủ theo size — cùng công thức 5% với gate "Lý do đầu tư"

| | Tầng nhỏ | Tầng lớn (`≥ 5% tài khoản`) |
|---|---|---|
| Doanh nghiệp kiếm tiền bằng gì | không rỗng | ≥ 30 ký tự |
| Moats | ≥ 1 | ≥ 1, có 1 cái ≥ 30 ký tự |
| Rủi ro | ≥ 1, có dấu hiệu | ≥ 3, mỗi dấu hiệu ≥ 20 ký tự |

### Hạn tươi — chỉ nút ký đẩy đồng hồ

`Unconfirmed` (chưa ký, gate coi như chưa có hồ sơ) → `Fresh` (< 90 ngày, đỗ) → `NeedsReview` (90-179 ngày, **vẫn đỗ**, chỉ nhắc soát lại) → `Expired` (≥ 180 ngày, **chặn**). Sửa nội dung — kể cả người dùng tự sửa — không đẩy đồng hồ; chỉ bấm nút ký mới đẩy. Vì vậy một hồ sơ `Expired` sửa xong vẫn `Expired` cho tới khi ký lại.

### Agent viết được, không ký được

Điểm tựa của toàn bộ thiết kế. Không có cách nào ngoài `POST /company-dossiers/{symbol}/confirm` (JWT) đặt được `ConfirmedAt`. Chặng 2 đã cho agent `upsert_company_dossier` để soạn hộ nội dung và `get_company_fundamentals` để lấy số liệu làm nguyên liệu — không tool nào trong số đó xác nhận được. Nếu agent sửa một hồ sơ đã ký, `ConfirmedAt` về `null` (`AgentDraftedAt` được ghi) — người dùng phải mở trang, đọc, ký lại; người dùng tự sửa qua UI thì không cần ký lại (đang đọc chính cái mình viết).

### Cảnh báo kiểm-trước trên form Trade Plan (không chặn)

Khi form đã có đủ mã + số lượng + giá vào + số dư, gọi `gate-status` (debounce 500ms) và hiện tình trạng gate ngay trên form, trước khi bấm lưu — không disable nút nào. Đây là phần làm guard bớt đau nhất ở chặng 1: người dùng biết trước sẽ bị chặn hay không, không phải bấm lưu rồi mới thấy 400.

### Luồng bị gãy: "Tạo Trade Plan từ gợi ý"

Nút này ở trang thị trường tạo plan trực tiếp cho mã gợi ý. Với mã chưa có hồ sơ đã ký, nút điều hướng sang `/company-dossier/{symbol}?returnTo=trade-plan` — entry/SL/TP đã auto-fill giữ qua `sessionStorage`, quay lại không mất gì.

### Đã biết, không phải bug

- **Lệnh đầu tiên sau khi deploy bị chặn với mọi mã**, kể cả mã đang giữ nhiều tháng — không có ngoại lệ chuyển tiếp (không giống `LegacyExempt` của gate "Lý do đầu tư").
- **Đường ghi trade plan của agent (ApiKey + MCP) đã mở lại từ chặng 2** — agent soạn được hồ sơ và đọc được lý do bị chặn, nhưng vẫn không ký được nên vẫn phải chờ người dùng. Trong khoảng chặng 1 đã live mà chặng 2 chưa có, đường này bị khoá cứng trên prod: gate sống trên `CreateTradePlanCommand` mà cả hai cửa agent đều dispatch vào đó.

### Số liệu doanh nghiệp cạnh ô viết (chặng 2)

Trang hồ sơ chia hai cột: ô viết bên trái, số liệu 24hmoney bên phải (xếp dọc trên mobile). Chỉ số cơ bản (P/E, P/B, ROE, ROA, EPS, vốn hóa, Beta, đỉnh/đáy 52 tuần, đơn vị kiểm toán + cờ Big4), thông tin công ty (sàn, ngành, cổ phiếu lưu hành, free float), cổ đông lớn, ban lãnh đạo, doanh thu/lợi nhuận theo quý, cổ phiếu cùng ngành, cổ tức, kế hoạch kinh doanh.

Số liệu là **nguyên liệu, không phải điều kiện** — panel ghi rõ điều đó. Cổng vẫn chỉ đọc những gì người dùng tự viết.

**Phần nào không lấy được thì nói là không lấy được, không hiện số 0.** Provider gộp ~9 lệnh gọi HTTP và phần nào hỏng thì trả rỗng chứ không báo lỗi, nên rỗng không phân biệt được với "bằng không" — một bảng doanh thu rỗng render thành 0 sẽ đọc thành doanh nghiệp không có doanh thu.

Agent dùng cùng dữ liệu qua MCP tool `get_company_fundamentals`.

### Đề xuất điều kiện "lý do sai" từ hồ sơ (chặng 3)

Hồ sơ đã buộc trả lời "rủi ro nào + biết nó đang xảy ra bằng dấu hiệu gì". Đó đúng là nguyên liệu của điều kiện "lý do sai" trên Trade Plan, nên bắt gõ lại lần thứ hai là chỗ tính năng lấy thời gian mà không trả lại gì.

Khi form có mã, khối **"Từ hồ sơ công ty {mã} — N rủi ro cao nhất"** hiện trong section "Điều kiện lý do sai": mỗi dòng là một rủi ro hạng cao nhất, đã ghép thành `<mô tả> — dấu hiệu: <dấu hiệu quan sát được>`, kèm kịch bản gợi ý (hoặc "Tự nhận định" nếu hồ sơ không chọn).

- **Đề xuất, không tự áp** — không tick sẵn, không tự thêm. Bấm "+ Thêm" mới vào plan, và bấm rồi thì nút đổi thành "Đã thêm".
- Đề xuất chưa đủ 20 ký tự vẫn thêm được, có badge vàng **"cần bổ sung cho đủ 20 ký tự"** — chặn ở tầng UI thì người dùng mất luôn nội dung gợi ý và phải gõ lại từ đầu.
- Ngày kiểm chứng để trống: hồ sơ không biết bạn định kiểm khi nào.

### Nhắc soát lại hồ sơ (chặng 3)

Cổng hồ sơ chỉ bắn lúc lập kế hoạch, nên nếu không nhắc trước thì một hồ sơ hết hạn chỉ lộ ra **đúng lúc đang muốn mua** — lúc tệ nhất để phải ngồi đọc lại.

Mục **"Hồ sơ công ty cần soát lại"** ở `/pending-reviews`: hết hạn (đỏ) → chưa ký (xám) → nên soát lại (vàng), trong mỗi nhóm xếp quá hạn nhiều trước. Hai trạng thái đầu ghi rõ **"đang chặn lập kế hoạch"** — thiếu dòng đó thì ba trạng thái trông như nhau và không ai biết cái nào đang khoá mình.

Dashboard có badge số lượng, **ẩn hoàn toàn khi bằng 0**: một dòng "0 hồ sơ" mỗi ngày dạy người ta bỏ qua chỗ đó, rồi hôm có số thật cũng bỏ qua luôn.

### API + Frontend

| Method | Endpoint | Ghi chú |
|--------|----------|---------|
| `GET` | `/api/v1/company-dossiers` | Danh sách hồ sơ của user |
| `GET` | `/api/v1/company-dossiers/{symbol}` | Chi tiết 1 hồ sơ |
| `GET` | `/api/v1/market/stock/{symbol}/fundamentals` | Số liệu doanh nghiệp làm nguyên liệu — kèm `unavailableSections[]`; cả `company` và `indicators` đều rỗng nội dung → 404 **`trend` (2026-11-28):** các so sánh kỳ tính sẵn ở server cho cả giao diện và MCP: từng quý so với cùng quý năm trước (+ biên lợi nhuận ròng), TTM so với TTM trước, cả năm CHỈ khi đủ 4 quý, chiều tăng/giảm với ngưỡng 1%, và vị trí giá trong vùng 52 tuần. Giá trị thiếu là null (không phải 0); lỗ → lãi cho `yoyPct = null`, `direction = up`, ghi chú "từ lỗ sang lãi". Số liệu doanh nghiệp theo quý, không có số liệu tháng. |
| `GET` | `/api/v1/company-dossiers/{symbol}/suggested-rules` | 3 rủi ro hạng cao nhất, ghép thành câu cho điều kiện "lý do sai" + cờ `meetsMinLength` |
| `GET` | `/api/v1/company-dossiers/needing-review` | Hồ sơ Expired/Unconfirmed/NeedsReview, xếp cái đang chặn lên trước |
| `PUT` | `/api/v1/company-dossiers/{symbol}` | Upsert nội dung (JWT → luôn `ByAgent=false`) |
| `POST` | `/api/v1/company-dossiers/{symbol}/confirm` | Ký — đường duy nhất đặt `ConfirmedAt` |
| `GET` | `/api/v1/company-dossiers/{symbol}/gate-status` | Pre-flight; `quantity`/`entryPrice`/`accountBalance` bắt buộc (thiếu → 400) |

- `frontend/src/app/features/company-dossier/company-dossier-list.component.ts` — route `/company-dossier`.
- `frontend/src/app/features/company-dossier/company-dossier-detail.component.ts` — route `/company-dossier/:symbol`.
- `frontend/src/app/core/services/company-dossier.service.ts`.

### Tests

Verify thật trên DB prod (tài khoản test, mã HPG): API 8/8 (chưa có hồ sơ → 400 `missing` → viết → 400 `unconfirmed` → ký → `Fresh` → tạo plan 201 → xóa plan) + browser 22 mục. 1596 backend test + 152 frontend test pass, không regression.

---

## Màn tĩnh tâm trên trang chủ (2026-08-11, ADR-0013)

Chèn một khoảng lặng vào đầu `/dashboard`, giữa lúc mở app và lúc bấm vào một hành động. Xuất phát từ ba nguyên tắc chủ sở hữu đặt ra: *đầu tư chứ không phải chơi*, *tiền là con số nhưng mất tiền là thật*, *khi cảm xúc vào thì không hành động*.

### Cảnh người đi câu

SVG vẽ tay, hoạt hoạ **thuần CSS, không có vòng lặp JavaScript** (trang này đã chạy Chart.js và hơn mười khối số liệu). Một số duy nhất `calm = min(daysSince, 14) / 14` điều khiển biên độ sóng, tốc độ trôi và độ ấm của bầu trời:

| Số ngày chưa đặt lệnh | Mặt nước | Trời |
|---|---|---|
| 0–1 | sóng gấp, biên độ lớn, đục | xám lạnh |
| 2–6 | dịu dần | hửng |
| 7–13 | gợn lăn tăn | ngả vàng ấm |
| ≥ 14 | gần phẳng, còn ~12% biên độ | hoàng hôn ấm |

Trần 14 ngày **chỉ dùng cho hình ảnh** — số ngày hiển thị luôn là số thật. Chưa có lệnh nào bao giờ thì ghi "Chưa có lệnh nào", không bịa số. Tôn trọng `prefers-reduced-motion`: tắt hết chuyển động, giữ ảnh tĩnh đúng mức đó.

Nguồn số ngày là `GET /api/v1/trades/last-activity`, **không** dùng lại dữ liệu vị thế đang mở: bán sạch một mã làm vị thế biến mất và lệnh đó tàng hình, khiến đồng hồ nhảy vọt đúng lúc người dùng vừa làm việc cảm tính nhất.

### Châm ngôn

22 câu chia theo bốn trạng thái. Câu của người thật ghi tên (Buffett, Munger, Graham, Livermore, Lynch); câu ẩn dụ người câu để trống tác giả — không gán tên cho câu không phải của họ. `pickQuote` gieo theo khoá ngày nên cùng một ngày luôn thấy cùng một câu. Chưa chấm tâm trạng thì dùng nhóm Bình tĩnh.

### Luật dừng

Hỏi **một lần mỗi ngày**: Bình tĩnh / FOMO (sợ bỏ lỡ) / Sợ / Cay cú.

Chọn khác Bình tĩnh → châm ngôn đổi nhóm, trời tối một bậc (**không** đụng vào sóng — sóng đang kể sự thật về số ngày, tâm trạng không được viết đè lên), và **Hàng đợi quyết định bị phủ mờ**. Bấm "Vẫn xem bây giờ" là mở tới hết ngày. Không cấm — chỉ bắt trả giá bằng một cú bấm có ý thức, và cú bấm đó đọng lại ở `OverrodeAt`.

Ba chỗ đã bịt để lớp phủ không thành hình thức:

- Chưa biết tâm trạng thì **không dựng** Hàng đợi, thay vì dựng sẵn rồi phủ sau (dựng sẵn là để lộ suốt vòng gọi API).
- Bấm "đổi" chỉ mở lại bảng chọn; tâm trạng và lớp phủ giữ nguyên.
- Đổi tâm trạng thật thì `OverrodeAt` bị xoá — đi vòng qua Bình tĩnh rồi quay lại FOMO không miễn được lần nữa.

Tâm trạng lưu ở server theo tài khoản (`mood_check_ins`, unique `(UserId, DateKey)`), không phải localStorage: mở máy khác vẫn thấy, xoá cache không mất. Ngày lịch VN do server tính; `DateKey` là **chuỗi** chứ không phải `DateTime` — xem ADR-0013.

### Gỡ widget Giao dịch nhanh

Ít dùng, và nó là lối đặt lệnh nhanh nhất trên trang chủ. Đường tới `/trade-plan` vẫn còn nguyên ở menu.

### Giới hạn đã biết

- Tự chấm thì tự lừa được. Không có cách phát hiện trực tiếp; chỉ suy gián tiếp qua tỷ lệ bấm "Vẫn xem bây giờ".
- Lớp phủ chỉ áp cho Hàng đợi quyết định. Vào thẳng `/trade-plan` hoặc `/trade-wizard` từ menu **không bị chặn** — có ý thức chấp nhận ở bản này.
- Chưa có màn đối chiếu "hôm FOMO tôi đã làm gì". Dữ liệu đủ để làm sau.

Backend 1846 test, frontend 316 test. Verify thật trên browser 15/15 kịch bản, gồm ca hoãn API 3,5 giây để chứng minh Hàng đợi không lộ ra trong lúc chờ.

---

## Trần khối lượng theo ngân sách biến động (2026-08-12, ADR-0014)

Ràng buộc đầu tiên trong app nhìn vào **quan hệ giữa các mã**, không chỉ quy mô từng mã. Ba ràng buộc trước đó — tỷ trọng vị thế, tỷ trọng ngành, tỷ lệ lãi/lỗ — đều tính trên một mã riêng lẻ, nên mua thêm mã chạy cùng nhịp với vị thế lớn nhất và mua mã chạy độc lập bị coi như nhau miễn tỷ trọng vốn bằng nhau.

**Panel trên form lập kế hoạch** (khóa thứ ba trong `forkJoin` kiểm-trước đã có, cùng debounce 500ms):

| Dòng | Ví dụ |
|---|---|
| Biến động danh mục trước → sau | 19,4% → 20,6%/năm |
| Ngân sách + nguồn suy ra | 21,1%/năm (từ ngưỡng sụt giảm 10% trong 1 tháng) |
| Gánh rủi ro vs chiếm vốn | Gánh 22% rủi ro · chiếm 14% vốn · tương quan 0,42 |
| Trần | 5.600 cổ, kèm nút **Dùng 5.600 cổ** khi vượt |

**Bốn trạng thái:** đủ dữ liệu trong trần (xám) · vượt trần (đỏ + nút áp trần) · thiếu một phần (có số, nêu mã thiếu/bị loại + số phiên) · không đủ dữ liệu (**không hiện con số nào**, chỉ nói chưa tính được — panel trống dễ bị đọc thành "không có vấn đề gì").

**Phần MPT được dùng và phần bị loại.** Chỉ dùng hiệp phương sai, không dùng lợi nhuận kỳ vọng, và **không nghịch đảo Σ** — σ_p = √(wᵀΣw) là phép nhân, còn toàn bộ tai tiếng "error maximizer" của Markowitz nằm ở Σ⁻¹. Trần cứng 65 quan sát (giới hạn của nguồn dữ liệu) khiến Σ đủ ổn định để nhân nhưng quá mỏng để nghịch đảo. Đường cong đường biên hiệu quả vì thế **không** có trong V1; hướng V2 dùng chính mục tiêu giá trong kế hoạch làm lợi nhuận kỳ vọng đã ghi trong spec.

**Bộ lọc sự kiện quyền.** Nguồn giá không điều chỉnh theo ngày GDKHQ: một phiên chia tách làm giá rơi một nửa và thổi σ của mã đó lên hơn hai lần. Lợi suất vượt 15% một phiên bị loại, và panel nêu tên mã đã bị loại.

**MCP `get_volatility_sizing`** — agent lập được kế hoạch qua `TradePlanTools` nên phải đọc được cùng lan can, nếu không luật chỉ tồn tại trên đường người bấm.

Chỉ áp cho lệnh MUA. Cảnh báo, không chặn. Backend 1923 test, frontend 354 test.

---

## Backlog (chưa implement)

| # | Tính năng | Độ ưu tiên | Kế hoạch |
|---|-----------|:---:|----------|
| ~~B1~~ | ~~Mobile responsive~~ | ✅ Done v2.11.0 | |
| B2 | Equity Curve vs Target CAGR overlay | Trung bình | |
| B3 | Export PDF/Excel | Trung bình | |
| B4 | Keyboard shortcuts | Thấp | |
| B5 | Dark mode | Thấp | |
| ~~B6~~ | ~~Multi-timeframe Dashboard~~ | ✅ Done v2.2.0 | |
| ~~B7~~ | ~~Tài chính cá nhân~~ | ✅ Done 2026-04-22 | Xem section "Tài chính cá nhân (Tier 3)" bên dưới; plan archived tại `docs/plans/done/personal-finance.md` |

---

## Tiền bán chờ về T+2 (2026-08-12)

Chứng khoán Việt Nam thanh toán **T+2**: bán hôm nay thì tiền về sau 2 phiên giao dịch. App trước đây cộng tiền bán vào "Tiền mặt khả dụng" ngay tại ngày khớp lệnh.

| Bề mặt | Hành vi |
|---|---|
| Hero card `/dashboard` + `/capital-flows` | Số lớn giữ nguyên là tổng; thêm dòng `trong đó X đ chờ về — dự kiến DD/MM` (ngày về xa nhất), ẩn khi không còn gì chờ |
| Cửa sổ ghi lệnh MUA | Cảnh báo vàng *"Vượt tiền đã về X đ — cần ứng trước tiền bán"*. **Nhắc, không chặn** — form ghi lệnh đã khớp |
| Bản tin AI / MCP digest | `<portfolio_cash_pending>` + `<market_closures_known_through>`; advisor trừ phần chưa về khi gợi ý khối lượng |
| Lịch nghỉ giao dịch | `GET/POST /api/v1/market-closures`, `DELETE /{date}` + sibling ApiKey + 3 tool MCP. Một bản ghi cho một ngày; T7/CN suy ra tự động, không lưu |

Lịch 2026 seed sẵn 12 phiên: 01/01; 16–20/02 (Tết Bính Ngọ); 27/04; 30/04–01/05; 31/08–02/09.

**Ngoài phạm vi:** cổ phiếu mua chờ về T+2; dịch vụ ứng trước tiền bán. Chi tiết: [ADR-0016](adr/0016-t2-settlement-pending-cash.md).

---

## Dòng tiền khối ngoại và tự doanh trên biểu đồ (FIFO #18 F2a, 2026-11-29)

- Nhóm **💰 Dòng tiền** (trang Thị trường và Dòng thời gian mã) có thêm ba tầng ở cuối khi kho có dữ liệu: **Khối ngoại ròng** và **Tự doanh ròng** (cột xanh = mua ròng, đỏ = bán ròng) và **Thoả thuận** (cột xám, không có hướng), đều bằng tỷ đồng; dòng ghi chú nói rõ đây là SỰ THẬT đã công bố, dữ liệu đến ngày nào, và chỉ cho biết ai đã giao dịch chứ không cho biết ai đúng.
- Mã chưa có dữ liệu hoặc nguồn tạm không có: một dòng ghi chú êm, biểu đồ vẫn vẽ bình thường. Có hơn 4 tầng thì mỗi tầng co tối thiểu 40px để khối dính vẫn vừa màn hình.
- MCP: `get_technical_series` thêm `foreignNetVal`, `propNetVal`, `putThroughVal`, `flowStatus` (ok | none | pending | unavailable), `flowAsOf`, `flowNote` (30 chuỗi).
- **Theo dõi theo mối quan tâm (2026-11-29)**: dòng tiền chỉ được lấy sẵn cho mã người dùng quan tâm, theo ba tầng: (1) vị thế đang mở, (2) mọi watchlist, (3) mã xem hoặc yêu cầu trong 14 ngày gần đây; không còn rổ VN30 mặc định (tối đa 60 mã). Mở một mã chưa có dữ liệu thì ghi yêu cầu (một lần mỗi ngày VN), biểu đồ ghi "Đang lấy dữ liệu dòng tiền…" (`flowStatus = pending`) và lượt làm mới kế tiếp lấy mã đó trước các mã khác, kể cả trước giờ đóng cửa (chỉ lấy ngược, bỏ hàng của hôm nay mới có nửa phiên; sau 15:30 làm mới thường thêm hàng hôm nay). Hai tầng đầu chừa tối đa 5 chỗ cho mã được yêu cầu để một người mới vẫn được lấy dù watchlist đã đầy; một mã lỗi nguồn chỉ bị bỏ qua tới hết ngày VN (không chặn các mã khác, hai mã lỗi liên tiếp mới dừng lượt). Chưa có phát hiện phân kỳ, thẻ hay tham chiếu (F2b, sau hiệu chỉnh).
- Hướng dẫn "Khối ngoại, tự doanh và thoả thuận" trong bảng hướng dẫn nhóm Dòng tiền và tệp Help Phân tích thị trường.

## Bài học: dạy cách dùng ứng dụng và khái niệm đầu tư (FIFO #29 PR-1, 2026-12-05, ADR-0030)

- **Backend (PR-1):** 10 bài khởi đầu trong danh mục JSON nhúng (`lessons.vi.json`): khái niệm (R và 1R; cắt lỗ đặt ở đâu; cỡ vị thế theo rủi ro; kỳ vọng EV; Kelly và một phần Kelly; kịch bản kết quả) và cách dùng ứng dụng (tạo kế hoạch giao dịch; đọc trang rủi ro; sàng lọc cổ phiếu; nhiệm vụ ngày). Mỗi bài có bước đọc, câu hỏi trắc nghiệm kèm lời giải và (bài ứng dụng) bước "Làm thử trên trang". Mọi con số và công thức trong bài khớp mã của ứng dụng.
- **Tiến độ theo tài khoản trên máy chủ:** `GET /api/v1/lessons` (danh mục + tiến độ + chuỗi ngày + bài tiếp theo), `POST /api/v1/lessons/{id}/complete`. Chuỗi ngày = số ngày lịch Việt Nam liên tiếp có ít nhất một bài xong, tính đến hôm nay hoặc hôm qua. **Không có lời nhắc** và không có điểm số hay bảng xếp hạng.
- **Trợ lý (MCP):** `get_learning_progress` (chỉ đọc) trả đã xong/tổng theo chủ đề, chuỗi ngày và bài tiếp theo. Không có công cụ ghi: hoàn thành bài cần người dùng tự trả lời trong giao diện.
- **Giao diện người học (PR-2):** mục **Bài học** ở đầu `/help` (đã xong/tổng, chuỗi ngày, nút "Học tiếp", danh sách bài; thẻ chủ đề ghi "Bài học x/y"; ẩn khi danh mục rỗng hoặc tải lỗi). Trình phát `/help/lessons/:lessonId` đi từng bước một màn hình, Tiếp/Quay lại; chọn sai hiện lời giải và cho chọn lại; bài chỉ ghi hoàn thành ở bước cuối, `firstTryCorrect` = không sai lần nào ở mọi câu. Bước "Thử trên trang thật": chuyển tới trang rồi mở tour (`TourService.start`, tour có `readyAnchor` (risk-dashboard: health, screener: results, daily-routine: history, symbol-timeline: chart) thì đợi mỏ neo đó hiện rồi lắng 0,3 giây, tối đa 8 giây; tour không có thì đợi đủ mỏ neo hoặc 0,5 giây không có mỏ neo mới, tối đa 3 giây); `tourId` không có trong `TOURS` thì chỉ hiện liên kết tới trang. Lỗi ghi tiến độ thì báo và có nút "Lưu lại", không báo "Đã xong" giả. Mục "Bài học" trong chủ đề trợ giúp `bat-dau-su-dung`.

## So sánh với VN-Index trên biểu đồ giá (FIFO #30, PR-B: thành phần biểu đồ, 2026-12-06)

- **Trang Dòng thời gian mã (`/symbol-timeline/:mã`, PR-B nối):** nút **So với VN-Index** trên khung biểu đồ (tắt mặc định, nhớ trong URL bằng `cmp=1`; không hiện khi đang xem chính VN-Index). Bật thì tầng giá chuyển sang thang % một trục, cả mã và VN-Index là % thay đổi từ phiên đầu khung nhìn, ẩn MA/EMA và vạch giá kế hoạch/giao dịch (vì sẽ bị đọc nhầm thành %), giữ marker thời gian; tầng "Sức mạnh tương đối" (giá mã ÷ VN-Index, chuẩn hoá 100) là tuỳ chọn. Không có trục kép; đây là bối cảnh, không phải khuyến nghị mua/bán. Không có dữ liệu VN-Index dùng được thì một dòng báo dưới nút và biểu đồ giữ nguyên giá của mã.
- **Thẻ "So với thị trường"** dưới biểu đồ (lấy từ `GET market/{mã}/vs-market`): trạng thái thị trường kèm số liệu tới phiên nào; lợi suất 20 và 60 phiên của mã, VN-Index và chênh điểm %; sức mạnh tương đối 20 phiên (mạnh hơn, tương đương, yếu hơn); beta (chỉ của nhà cung cấp dữ liệu, ghi nguồn, không phải tương quan); tương quan lợi suất ngày kèm n; hành vi các ngày VN-Index giảm hơn 1% kèm n; một câu "tình huống" theo luật cố định kèm "không phải khuyến nghị"; khối "Cách tính" liệt kê quy tắc. Số thiếu thì ẩn và ghi "chưa đủ dữ liệu" (không in 0); không điểm số, không xếp hạng, không lời mua/bán/chờ. Lỗi tải thì thẻ báo ngắn, phần còn lại của trang không đổi.

## Giao diện sáng/tối (2026-11-28)

Ứng dụng mở ở **chế độ tối** theo mặc định; nút ☀️/🌙 trên header đổi qua lại và nhớ lựa chọn trên trình duyệt (localStorage). Lớp giao diện toàn cục `dark-theme.css` ánh xạ các màu sáng của Tailwind; biểu đồ nến và Chart.js đổi màu theo. Chế độ sáng giữ nguyên. Xem `docs/architecture.md` (ThemeService) và CHANGELOG v2.111.0.

**Mục đích kế hoạch và ảnh chụp lúc khoá (2026-11-29, FIFO #23 P1a, ADR-0025):** form Kế hoạch GD có ô **Mục đích** (Core hoặc Experiment; Experiment cần giả thuyết ≥ 10 ký tự); `GET trade-plans` và MCP đọc kế hoạch có thêm `purpose`, `hypothesis`, `moodAtReady`, `kellyAtLock` (n, suggestionFraction, wilsonLowerBound) và `snapshotLockedAt`. Mood và Kelly chụp tự động (không hỏi thêm). Cả bốn khoá ở lần khớp đầu cùng ước lượng và 1R; lệnh thử nghiệm đã khoá trước khi khớp không tính vào gợi ý Half-Kelly. Chưa có báo cáo "R theo nguyên nhân" (bước sau).

**Thống kê R theo cổng kỳ vọng (2026-11-29, FIFO #23 P1b, v2.135.0):** khối "Kỳ vọng theo R" tách các chiến dịch đã đóng thành Qua cổng / Vượt cổng có lý do / Bỏ qua cổng (và Không có dữ liệu cổng cho kế hoạch cũ), mỗi nhóm có n, % thắng, thắng/thua/hoà, R trung bình, tổng R, kèm danh sách lý do vượt cổng. MCP `get_strategy_expectancy` có `evStatus` và `overrideReasons`. Chỉ là số mô tả, không kết luận.

**Cảnh báo giá thật sự chạy (2026-11-29, FIFO #25 PR-A, v2.136.3):** quy tắc cảnh báo của người dùng được kiểm tra mỗi lần job giá chạy (không theo thời gian thực), bằng giá phiên gần nhất đã kết thúc; giá cũ thì "chưa có giá mới" và không bắn; bắn một lần rồi "Theo dõi lại"; ngưỡng điều chỉnh theo sự kiện quyền; nội dung ghi "Giá cập nhật lúc job dd/MM HH:mm"; nhãn "Đang theo dõi — kiểm tra mỗi lần job giá chạy"; bỏ kênh Email. MCP `list_alert_rules` có `isArmed`, `lastCheckedAt`, `lastCheckNote`.

**Tính chất cổ phiếu trên dòng sàng lọc (2026-11-29, FIFO #21 lát C1a, ADR-0028, v2.140.0):** mỗi mã đạt của sàng lọc (REST và MCP `screen_stocks`) có `character`: các nhãn chu kỳ, phòng thủ, ngân hàng, beta cao (từ 1,8), beta thấp (trên 0, dưới 0,5), quy mô nhỏ/vừa/lớn và giá trị so ngành, mỗi nhãn kèm quy tắc và số căn cứ; tham số `characterTags` lọc theo nhãn (mã phải có mọi nhãn đã chọn). Là phân loại theo quy tắc, không phải khuyến nghị; chỉ dùng số liệu đã có trong kho sàng lọc (không gọi thêm nguồn). Beta ≤ 0 hoặc thanh khoản dưới 1 tỷ thì không gắn nhãn beta mà ghi chú lý do. Phần giao diện (chip, ô lọc, thẻ ở trang mã) và MCP theo từng mã là các lát sau.

## MCP đọc sổ lệnh và danh mục (FIFO #27 lát R1, 2026-12-05)

Ba công cụ chỉ đọc (94 tool): `get_portfolio` (vốn ban đầu, dòng tiền ròng, vốn hiện tại, lệnh; null nếu không thuộc chủ khóa), `list_trades` (lệnh của một danh mục, mới nhất trước, lọc `symbol`/`tradeType`, phân trang `page` từ 1 và `pageSize` 1–100, mặc định 20; danh mục lạ cho danh sách rỗng) và `get_last_trade_activity` (ngày lệnh gần nhất và số ngày lịch VN, vắng mặt khi chưa có lệnh). Dùng đúng truy vấn của REST, chủ khóa lấy từ khóa API, không nhận userId từ đối số. `GET /trades/{id}` của REST hiện chỉ trả `{id}` (chưa có truy vấn) nên chưa có công cụ tương ứng.

## Tour hướng dẫn theo trang (FIFO #28 PR-1, 2026-12-05, ADR-0029)

Nút **Hướng dẫn trang này** (khác liên kết "❓ Hướng dẫn" ở thanh đầu, mở /help; không xuống dòng ở 400px) (`<app-tour-button tourId="...">`, ≥ 44px) ở đầu trang mở tour driver.js của trang đó; chỉ mở khi bấm, không bao giờ tự bật. Tour khai ở `shared/tour/tour-config.ts` (`TOURS`), mỏ neo là hằng số `TOUR_ANCHORS` gắn bằng `[attr.data-tour]`. Bước mất mỏ neo hoặc đang ẩn bị bỏ qua; không còn bước nào thì báo "Trang chưa sẵn sàng". PR-1: trang Kế hoạch giao dịch (7 bước). PR-2: Quản lý rủi ro (6 bước), Sàng lọc cổ phiếu (6 bước, nhắc "không phải khuyến nghị" và chế độ Thị trường giảm), Nhiệm vụ hàng ngày (5 bước). FIFO #30 PR-D: Dòng thời gian của mã (5 bước: khoảng thời gian, nhóm chỉ báo, biểu đồ, nút So với VN-Index, thẻ So với thị trường; route có tham số `symbol-timeline/:symbol`, `readyAnchor` là biểu đồ; trang VN-Index không có nút so sánh và thẻ nên hai bước đó bị bỏ qua) và bài học khái niệm "Mã và thị trường: beta, tương quan, sức mạnh tương đối" (`ma-va-thi-truong`, bước "Làm thử" mở tour này ở `/symbol-timeline/FPT`; số trong bài khớp hằng số `SymbolVsMarketCalculator`, có test ghim). Khoá tour: `trade-plan`, `risk-dashboard`, `screener`, `daily-routine`, `symbol-timeline`. UI thuần: không có công cụ MCP (agent không bấm được hướng dẫn, chủ ý). Mục "Nút Hướng dẫn" trong chủ đề trợ giúp `bat-dau-su-dung`.

## So sánh mã với VN-Index, phần backend (FIFO #30 PR-A, 2026-12-06)

Chỉ backend; giao diện (lớp phủ % trên biểu đồ, thẻ "So với thị trường", VN-Index như một mã) là PR sau. Mọi chữ không có lời khuyên: chỉ bối cảnh kèm "không phải khuyến nghị".

- **Hệ số nến VN-Index một chỗ (`IndexBarScaling`):** nguồn trả điểm ×1000; một quy tắc chia + khoảng hợp lý [200, 5000] điểm (đóng khi lệch, trả rỗng chứ không in mức sai) dùng cho mọi đường phục vụ nến chỉ số: bối cảnh thị trường, so sánh mã, `GET /market/price/VNINDEX/history` và chuỗi/phân tích chỉ báo của VNINDEX (trước đây hai đường sau ra điểm ×1000). Cổ phiếu không bị chia.
- **`GET /market/{symbol}/vs-market`, MCP `get_symbol_vs_market`:** nến mã và VN-Index nối theo NGÀY (chỉ ngày cả hai có nến). Lợi suất 20 và 60 phiên (mã, chỉ số, chênh điểm %; cần 21 / 61 nến chung); beta CHỈ của nguồn (`Indicators.Beta`, ghi nguồn, không tự tính, không phải tương quan; beta ≤ 0 là "không có số" của nguồn nên ẩn kèm ghi chú như bộ sàng lọc); tương quan Pearson của lợi suất ngày trong tối đa 60 phiên (in n; chỉ có số khi ≥ 40 lợi suất chung); sức mạnh tương đối 20 phiên = đổi của tỷ lệ giá mã / điểm VN-Index (mạnh hơn / tương đương / yếu hơn, dải ±2%, biên tính là tương đương); hành vi ngày VN-Index giảm hơn 1% (in n; trung bình chỉ khi ≥ 5 phiên); một câu "tình huống" theo luật cố định (trạng thái thị trường × sức mạnh tương đối) kèm "Đây là bối cảnh, không phải khuyến nghị." (câu này nằm ngay trong chuỗi `situation`, và có thêm trường `disclaimer`). Thiếu dữ liệu thì vắng mặt kèm "chưa đủ dữ liệu", không phải 0; VN-Index không dùng được (`market-unavailable`), mã không có nến chung (`no-stock-data`) hoặc nến mã cũ hơn 4 ngày so với chỉ số (`stock-stale`) thì đóng. Không nhận chính VN-Index.
- **`GET /market/index-overview`, MCP `get_vnindex_overview`:** bối cảnh thị trường (như `marketContext` của sàng lọc) kèm tối đa 10 sự kiện 30 ngày qua ghi cho VNINDEX; trống thì `eventsNote` nói nguồn tin sự kiện (Vietstock) chỉ có theo mã cổ phiếu (kiểm bằng GET công khai: trang tin của VNINDEX trả 404, của FPT trả 200). Tên khác `get_market_overview` (vốn liệt kê điểm số các chỉ số).
- Nến chỉ số được đọc MỘT lần cho cả bối cảnh lẫn so sánh (`IMarketContextService.GetSnapshotAsync`); không có bộ đệm hay job mới.

## VN-Index như một mã và ô VN-Index ở Dữ liệu Thị trường (FIFO #30 PR-C, 2026-12-06)

Chỉ giao diện, dựa trên hai endpoint đã có ở PR-A (`GET /market/index-overview`, nến VNINDEX đã chia hệ số). Mọi chữ là bối cảnh, không có "mua/bán/chờ".

- **`/symbol-timeline/VNINDEX`:** biểu đồ nến và 6 nhóm chỉ báo như mọi mã (nến và chỉ báo đi qua đường phục vụ đã chia hệ số của PR-A). Không phải thứ để giao dịch nên **ẩn** nút "+ Ghi nhật ký", "AI Review", "Cập nhật tin tức", liên kết "Hồ sơ công ty", thẻ Luận điểm, thẻ Định giá và thẻ Kịch bản hiện tại; nút "+ Sự kiện" vẫn có để tự ghi sự kiện cho chỉ số. Nguồn tin sự kiện (Vietstock) chỉ có theo mã cổ phiếu nên trên trang có dòng ghi chú nói rõ điều đó (`INDEX_EVENTS_NOTE`). Nhận diện bằng `isIndexSymbol` (`shared/market/index-symbol.ts`: VNINDEX hoặc VN-INDEX, không phân biệt hoa thường).
- **Ô VN-Index ở đầu `/market-data` (`VnIndexPanelComponent`):** nhãn trạng thái (thuận / nghịch / đi ngang) kèm quy tắc cố định và dòng "số liệu tới phiên dd/mm" của bối cảnh thị trường, đường mini giá đóng cửa 60 phiên (SVG, `sparklinePoints`), và các số: đóng cửa, MA20, MA50, 20 phiên, cách đỉnh 50 phiên; số nào vắng in "—", không in 0. Thiếu dữ liệu thì đóng: nêu lý do, không số, không đường, không màu trạng thái. Đường dẫn "Xem chi tiết VN-Index" sang `/symbol-timeline/VNINDEX`.
- Không có route, bảng hay công cụ MCP mới (đã có `get_vnindex_overview` từ PR-A).

## Cây đầu tư, phần backend (FIFO #31 PR-1, 2026-12-06, ADR-0032)

Chỉ backend; tranh cây, trang `/investment-tree`, thẻ trên trang chủ, hướng dẫn và tour là PR-2. Thiết kế: `docs/superpowers/specs/2026-12-06-investment-tree-design.md`. Không có dữ liệu mới, không ghi DB, không job mới, không khuyên mua bán.

- **`GET /api/v1/me/investment-tree`, MCP `get_investment_tree`:** một DTO cho cả người dùng (mọi danh mục gộp lại). Kích thước theo **TWR 12 tháng tròn đến cuối tháng trước, đã loại nạp/rút** (danh mục vào muộn tính là dòng vốn vào, không phải lợi suất); `Young` khi snapshot chưa đủ 12 tháng (không có số kích thước), `Seedling` khi chưa có lệnh; dữ liệu cũ hơn 5 ngày thì `IsStale`. Cành rủ theo TWR tháng này; VN-Index tháng này chỉ để đối chiếu, null khi thiếu nến.
- **Lá, rễ, cành, trái:** điểm kỷ luật 90 ngày, số ngày thói quen hoàn thành trong 14 ngày (tối đa 14); rễ = bài học đã học + review kế hoạch + review lỗ; cành = kế hoạch Executed/Reviewed có lệnh MUA đầu tiên trong 12 tháng (theo ngày lệnh, không theo `ExecutedAt`); trái ngọt/trái rụng = lệnh bán lãi/lỗ đã chốt (đã gồm phí, thuế, không gồm cổ tức) theo tháng/quý/năm lịch VN; trái xanh = vị thế đang lãi.
- **Cắt lỗ bị bỏ qua:** mục `StopLossHit` mức Critical của hàng đợi quyết định → `BreachedSymbols`, dòng chữ thời tiết bị ẩn (bầu trời vẫn theo thị trường), gợi ý đầu tiên là xử lý cắt lỗ.
- **Một gợi ý duy nhất** theo thứ tự cố định: cắt lỗ → nhận xét lệnh đã đóng → review kế hoạch quá hạn → thói quen hôm nay → bài học tiếp theo → "Cây đang ổn".
- **Phần nền:** `PositionBuilder.BuildWithEvents` (sự kiện bán, ADR-0032) và `ICashFlowAdjustedReturnService.GetHouseholdReturnForWindowAsync` (TWR theo cửa sổ, dùng chung vòng lặp với TWR hộ gia đình toàn kỳ).
- **Cờ số bất thường:** `Twr12mSuspect`/`MtdSuspect` = true khi giá trị < −100% (người chỉ mua không thể lỗ quá 100%, nên dữ liệu nạp/rút/snapshot lệch). Số vẫn trả nguyên, không ẩn, không sửa; nơi hiển thị phải ghi chú và không rút ra kích thước/độ rủ từ số đó.
- Phần trăm theo đơn vị phần trăm (−8,0 = −8%). Một nguồn lỗi thì kênh đó null/0 và phần còn lại vẫn trả (không 500).

## Cây đầu tư, phần giao diện (FIFO #31 PR-2, 2026-12-06)

Dựa trên `GET /me/investment-tree` của PR-1. Không có endpoint, bảng hay công cụ MCP mới.

- **Tổng quan:** màn tĩnh tâm thay cảnh người câu bằng **cây** (bấm vào tranh sang `/investment-tree`), kèm một dòng trạng thái thật ("12 tháng +12,5% · Tháng này −8,0% (VN-Index −10,0%)"), huy hiệu "Dữ liệu cũ (dd/MM)" khi cũ, dòng thời tiết (ẩn khi có cắt lỗ bị bỏ qua) và đúng một gợi ý có liên kết. Châm ngôn, nút tâm trạng, số ngày chưa đặt lệnh giữ nguyên; cây lỗi tải thì chỉ còn một dòng báo ở khu cây. Số ngày chưa đặt lệnh làm gió (lặng ↔ giật), tâm trạng có cảm xúc chỉ tối trời một bậc, không đổi kênh sự thật.
- **Trang `/investment-tree`** (menu Hôm nay): tranh lớn, các khối Thân và tán, Rễ, Cành, Lá, Quả (chip Tháng/Quý/Năm đổi số và tranh cùng lúc), Thời tiết, Gợi ý; mỗi khối in con số chính xác và một câu nói điều gì quyết định nó. Có hướng dẫn trang (tour) và chủ đề trợ giúp "Cây đầu tư".
- **Quy tắc vẽ:** thân/tán theo TWR 12 tháng kẹp [0,55; 1,6] (Young: kích thước cơ sở; Seedling: cây con); cành rủ chỉ khi tháng này âm (tối đa 25°); màu lá theo điểm kỷ luật, nâu héo khi cắt lỗ bị bỏ qua; độ rậm = 0,35 + 0,65 × ngày chăm/14; cành 3–12; rễ = clamp(round(log2(1+bài học+review))×2, 2, 12), review lỗ vẽ rễ dày; trái ngọt ≤ 12, trái rụng ≤ 6, trái xanh ≤ 8 (số thật luôn in ở khối Quả). Chuyển động chỉ bằng CSS và tắt khi người dùng chọn giảm chuyển động.
- Mọi hình đều là hàm thuần của DTO (`treeGeometry`, `tree-text`), kiểm bằng spec riêng.
- **Sau QA (2026-12-06):** thẻ trang chủ dùng `preserveAspectRatio="xMidYMid meet"` (trời/đất kéo ra hai bên) nên thấy cả cây ở 400 và 1280 (trước là `slice`, màn rộng chỉ còn dải tán); lợi suất < −100% (cờ `twr12mSuspect`/`mtdSuspect`) in nguyên số kèm "(bất thường — kiểm tra dữ liệu nạp/rút)", kích thước về cơ sở và cành không rủ theo số đó; trái xanh chỉ đếm vị thế đang lãi, "Chưa chốt (tất cả vị thế)" là dòng riêng.
