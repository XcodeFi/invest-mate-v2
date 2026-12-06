# Architecture — Investment Mate v2

## Directory Structure

```
project/
├── src/
│   ├── InvestmentApp.Domain/           # Entities, Value Objects, Events (zero dependencies)
│   │   ├── Entities/                   # 24 aggregate roots + nested classes (incl. FinancialProfile, ApiKey)
│   │   ├── ValueObjects/               # Money, StockSymbol, Position, WatchlistItem, RoutineItem, ScenarioNode, TrailingStopConfig
│   │   └── Events/                     # 14 domain event types
│   │
│   ├── InvestmentApp.Application/      # CQRS handlers, interfaces, DTOs (depends on Domain)
│   │   ├── {Feature}/Commands/         # Write operations (MediatR IRequestHandler)
│   │   ├── {Feature}/Queries/          # Read operations
│   │   ├── Common/                     # Hàm thuần dùng chung: VietnamDate (quy mốc UTC sang ngày lịch VN, cộng cứng +07:00 vì tên múi giờ khác nhau giữa Windows và Linux — xem ADR-0013), PortfolioCashCalculator, SettlementCalculator (chu kỳ thanh toán T+2 — ngày về = ngày khớp + 2 phiên giao dịch, tập ngày nghỉ do caller nạp từ IMarketClosureRepository nên hàm vẫn thuần; xem ADR-0016), PositionBuilder (nguồn DUY NHẤT dựng vị thế — mọi service cần giá vốn/số lượng phải gọi vào đây, không tự GroupBy trên Trade thô), CorporateActionAdjuster (điều chỉnh giá ngưỡng tại thời điểm đọc), TradePlanPriceAdjuster (quy giá trên TradePlan về mặt bằng hiện tại). Xem ADR-0010
│   │   ├── Common/Interfaces/          # Service interfaces (AI, Risk, Performance, Market, ComprehensiveStockData, ScenarioEvaluation, IApiKeyTokenService)
│   │   ├── Common/Behaviors/           # MediatR pipeline behaviors (ValidationBehavior<,>)
│   │   ├── RepositoryInterfaces.cs     # All repository interfaces (~23, incl. IApiKeyRepository)
│   │   └── Services/                   # FeeCalculationService (app-level)
│   │
│   ├── InvestmentApp.Infrastructure/   # Implementations (depends on Application + Domain)
│   │   ├── Services/                   # 20+ service implementations
│   │   │   ├── Hmoney/                 # 24hmoney market data, comprehensive stock data + gold price crawler
│   │   │   │   ├── HmoneyComprehensiveDataProvider.cs  # Comprehensive stock analysis data
│   │   │   │   ├── HmoneyComprehensiveApiModels.cs     # API response models
│   │   │   │   └── HmoneyGoldPriceProvider.cs          # Vàng Miếng/Nhẫn scrape (AngleSharp HTML parse)
│   │   │   └── Tcbs/                   # TCBS fundamental data provider
│   │   └── Repositories/              # 25 MongoDB repositories (incl. FinancialProfileRepository, ApiKeyRepository)
│   │
│   └── InvestmentApp.Api/              # Controllers, DI, middleware (depends on all)
│       ├── Controllers/               # 39 API controllers (incl. LessonsController, PersonalFinanceController, InternalJobsController, ApiKeysController, AiDigestController, AiAgentController + 7 AiAgent* expose controllers on AiAgentControllerBase: Positions, Watchlists, JournalEntries, Journals, Symbols, Portfolios, Fees)
│       ├── Mcp/                        # MCP server: 29 [McpServerToolType] classes = 130 tools (mapped at /mcp, ApiKey scheme)
│       ├── Auth/                      # SchedulerEmailAllowlist, GcpOidcExtensions (Cloud Scheduler OIDC), ApiKeyAuthExtensions (per-user PAT scheme)
│       ├── Authorization/             # RequireAdminAttribute
│       ├── Middleware/                # ImpersonationValidationMiddleware, CorrelationId, Exception
│       ├── Services/                  # BacktestQueueService (in-process queue, replaces Worker poll)
│       └── Program.cs                 # DI registration, middleware pipeline
│
├── frontend/                           # Angular 18 SPA
│   └── src/app/
│       ├── core/services/              # 26 Angular services (HTTP clients, incl. api-keys.service.ts)
│       ├── features/                   # 28 page components (standalone, inline templates; `/advanced-analytics`, `/position-sizing` và `/risk` chỉ còn là route chuyển hướng, mã trang đã gỡ 2026-12-06; `/risk` gộp vào `/risk-dashboard`)
│       │   ├── dashboard/              # Investor Cockpit (main page + Personal Finance widget)
│       │   │   └── widgets/            # decision-queue, discipline-score, networth-summary + màn tĩnh tâm (ADR-0013): patience-hero (ghép + gọi API), tranh Cây đầu tư (`shared/investment-tree/tree-scene.component.ts`, SVG/CSS thuần, nhận DTO + calm 0..1 + dim, KHÔNG vòng lặp JS; thay cảnh câu cá 2026-12-06), patience-quotes (dữ liệu thuần + pickQuote gieo theo khoá ngày)
│       │   ├── trade-wizard/           # 5-step disciplined trading flow
│       │   ├── trade-plan/             # Entry/SL/TP planning with checklist
│       │   ├── market-data/            # Stock detail + technical analysis
│       │   ├── analytics/              # Performance metrics, equity curve
│       │   ├── campaign-analytics/     # Cross-plan campaign review analytics (P0.7)
│       │   ├── risk-dashboard/         # Trang Rủi ro 4 tab (?tab=): Tổng quan / Vị thế & SL-TP / Danh mục (drawdown, tương quan) / Hồ sơ & mô phỏng; panels/ chứa 5 panel con, risk-tabs.ts parse tab
│       │   ├── personal-finance/       # Net worth + Gold/Savings tracking + health score (Tier 3)
│       │   ├── api-keys/               # Personal Access Tokens management (route /api-keys)
│       │   ├── company-dossier/        # Hồ sơ công ty — gate chặn tạo trade plan (routes /company-dossier, /company-dossier/:symbol)
│       │   └── ...                     # (19 more feature pages)
│       └── shared/
│           ├── components/             # AiChatPanel, Header, PwaInstallBanner, etc.
│           ├── directives/             # UppercaseDirective, NumMaskDirective, SymbolLinkDirective
│           └── pipes/                  # VndCurrencyPipe
│
├── tests/
│   ├── InvestmentApp.Domain.Tests/     # 661 tests (xUnit + FluentAssertions)
│   ├── InvestmentApp.Application.Tests/# 115 tests (+ Moq)
│   └── InvestmentApp.Infrastructure.Tests/ # 235 tests
│
└── docs/
    ├── architecture.md                 # This file
    ├── business-domain.md              # Entity map, business rules, API endpoints
    ├── features.md                     # Feature list by phase
    ├── project-context.md              # Project goals, decisions, improvement plan
    ├── adr/
    │   └── 0003-per-user-api-keys.md       # Per-user Personal Access Tokens (PAT) cho non-interactive API access
    ├── plans/
    │   └── technical-analysis-features.md  # Lộ trình mở rộng TA & chiến lược (6 phases)
    └── references/                     # Tài liệu tham chiếu kiến thức giao dịch
        ├── README.md                   # Index + hướng dẫn sử dụng
        ├── Phan-Loai-Chi-Bao-Muc-Dich-Cach-Dung.md      # 10 nhóm chỉ báo kỹ thuật
        ├── Chien-Luoc-Giao-Dich-Va-Quan-Ly-Rui-Ro.md    # 7 chiến lược + quản lý rủi ro
        └── Phan-Tich-Ky-Thuat-Giao-Dich-Ngan-Han.md     # Công thức chi tiết + hệ thống hoàn chỉnh
```

## Layer Dependencies

```
Domain (zero deps) ← Application ← Infrastructure ← Api
```

Background jobs that used to live in a separate `InvestmentApp.Worker` Cloud Run service
are now **in-process** in the API:

- **Snapshot / prices / exchange-rate / scenario-eval** → triggered externally by Cloud
  Scheduler hitting `/internal/jobs/*` (OIDC-authenticated, see ADR-0001).
- **BacktestQueueService** → singleton `BackgroundService` that drains an in-memory
  `Channel<string>` queue. `RunBacktestCommandHandler` enqueues the id after persist;
  the loop runs `BacktestEngine` in a fresh DI scope. Recovers `Pending` backtests on
  startup so a Cloud Run scale-down doesn't lose work.

## Key Entities (Domain Layer)

| Entity | Key Business Logic |
|--------|-------------------|
| Portfolio | Trade management, domain events |
| Trade | Symbol normalization (ToUpper), fee/tax tracking |
| TradePlan | State machine (Draft→Ready→InProgress→Executed→Reviewed), multi-lot entry, exit targets, SL history, scenario playbook (Simple/Advanced mode, ScenarioNodes decision tree), **thesis-driven discipline (Vin-discipline, 2026-04-23)**: `Thesis` (rename từ `Reason`) + `InvalidationCriteria` (List<InvalidationRule>) + `ExpectedReviewDate` + `LegacyExempt`, size-based gate fold vào `MarkReady`/`MarkInProgress`, `AbortWithThesisInvalidation` raise `TradePlanThesisInvalidatedEvent` |
| InvalidationRule (VO) | Value object trên TradePlan — `Trigger` (enum `InvalidationTrigger`: EarningsMiss/TrendBreak/NewsShock/ThesisTimeout/Manual) + `Detail` + `CheckDate` + `IsTriggered` + `TriggeredAt`. Falsifiable điều kiện phá thesis (§D2 plan Vin-discipline) |
| CapitalFlow | SignedAmount (Deposit/Dividend=+, Withdraw/Fee=-) |
| Watchlist | Duplicate detection, bulk import, target prices |
| DailyRoutine | Streak tracking, completion management (ngày đủ khi xong mọi mục bắt buộc), template-based creation, ghi chú từng mục; `Hint`/`AutoCheck` đi theo mục từ mẫu. `RoutineDtoMapper` dựng DTO và suy ra tự xác nhận tâm trạng lúc đọc (không ghi); `RoutineSeedPlanner` quyết định upsert mẫu có sẵn; MCP `get_daily_routine` (`RoutineTools`, chỉ đọc, chưa có ngày thì xem trước mẫu gợi ý) |
| StopLossTarget | R:R ratio calculation, trailing stop. **Không còn là nguồn SL duy nhất** — `RiskCalculationService` lùi về `TradePlan.StopLoss` khi vị thế không có bản ghi (ADR-0017). Chỉ được ghi từ trade-wizard + form tab "Hồ sơ & mô phỏng" của `/risk-dashboard` |
| AiSettings | Multi-provider (Claude/Gemini), encrypted API keys, token usage tracking |
| RiskProfile | Position size limits, drawdown alerts, sector exposure |
| JournalEntry | Standalone journal (không cần Trade), 5 loại entry, cảm xúc, snapshot giá |
| MarketEvent | Sự kiện thị trường (7 loại: Earnings/Dividend/News/Macro...) |
| FinancialProfile | Per-user 1:1. 5 loại account (Securities/Savings/Emergency/IdleCash/Gold) + **Debts[]** (6 loại: CreditCard/PersonalLoan/Mortgage/Auto/Installment/Other) + FinancialRules (emergency months, max investment %, min savings %). Health score 0-100 với **4 rules** (rule 4: `-20` cứng khi có consumer debt lãi > 20%/năm). **Net Worth = Assets − Debt**. Gold account: brand + type + quantity → auto-calc Balance qua provider. Savings account có thêm `DepositDate` + `MaturityDate` optional cho sổ có kỳ hạn (2026-04-24); cả 2 set → enforce `Maturity >= Deposit`. `FinancialAccount.CreatedAt` immutable sau Create. Debts không xóa được khi Principal > 0 |
| MoodCheckIn | **(2026-11-28) `Changes[]` = nhật ký đổi trong ngày `{At, Mood, Source web/mcp}`, tối đa 20, tuỳ chọn (không migration); nguồn `mcp` không bao giờ đặt/xoá `OverrodeAt`; Bình tĩnh từ `mcp` không mở khoá lớp phủ (xem phụ lục ADR-0013).** **Tâm trạng tự chấm cho màn tĩnh tâm trên trang chủ (2026-08-11, ADR-0013).** Một bản ghi cho mỗi `(UserId, DateKey)` — collection `mood_check_ins`, unique index đặt tên `ux_user_datekey`. `DateKey` là **chuỗi** `"YYYY-MM-DD"` theo lịch VN, **không phải `DateTime`**: lưu nửa đêm giờ VN xuống Mongo thì đọc lên thành 17:00 hôm trước và mọi so sánh mốc ngày lệch một ngày trong khi unit test vẫn xanh vì không đi vòng qua database. `Mood` là enum `Calm`/`Fomo`/`Fear`/`Revenge`. `SetMood` **xoá `OverrodeAt` khi tâm trạng đổi** (giữ lại thì chấm Bình tĩnh rồi chấm lại FOMO là mở khoá vĩnh viễn mà chưa lần nào bấm qua lớp phủ); chấm lại đúng trạng thái cũ không phải là "đổi" nên giữ dấu. `MarkOverridden` chỉ đóng dấu lần đầu. `OverrodeAt` là thước đo duy nhất trả lời được "luật dừng có tác dụng thật không". |
| MarketClosure | **Ngày sàn đóng cửa vì nghỉ lễ — nền tính T+2 (2026-08-12, ADR-0016).** Bất biến, một bản ghi cho mỗi `(UserId, Date)` — collection `market_closures`, unique index đặt tên `ux_user_date`. T7/CN **không lưu**, suy ra từ `DayOfWeek` (104 bản ghi cuối tuần mỗi năm không mang thêm thông tin). `Date` có `[BsonDateTimeOptions(Kind = DateTimeKind.Utc)]` và ctor ném nếu nhận ngày cuối tuần (lớp chặn cuối; handler bỏ qua và đếm `SkippedWeekend` để dán cả năm không vỡ cả lô). |
| ApiKey | Per-user Personal Access Token. Lưu `KeyHash` (SHA-256 of plaintext token — plaintext chỉ trả về 1 lần lúc tạo), `UserId`, `Name`, `CreatedAt`, `LastUsedAt`, `IsRevoked`. Ownership-checked trên revoke. |
| CompanyDossier | **Hồ sơ công ty — gate chặn tạo trade plan (2026-08-10, ADR-0011).** Khóa `(UserId, Symbol)`, sống độc lập với `TradePlan` — viết một lần cho một mã, mọi plan sau cho mã đó dùng lại. 4 khối: `BusinessModel` (string), `Moats` (`List<MoatItem>`), `RiskFactors` (`List<RiskFactor>`, rank dense 1..N, mỗi cái bắt buộc `ObservableSignal`, tối đa 1 `IsDealBreaker`), `Notes` (tự do, không gate). Hai phương thức sửa riêng biệt `UpdateByOwner`/`UpdateByAgent` (không dùng cờ `isAgent`) — chỉ `UpdateByAgent` xóa `ConfirmedAt`. `Confirm()` là **phương thức duy nhất** đẩy đồng hồ hạn tươi (`ReviewedAt`) — sửa nội dung, kể cả qua UI, không chạm nó. `GetFreshness()` trả enum `Unconfirmed`/`Fresh` (<90 ngày)/`NeedsReview` (90-179)/`Expired` (≥180), tính theo ngày lịch VN offset cố định `+07:00` (không dùng `TimeZoneInfo` — xem ADR-0011 D7). |

## Key Services (Infrastructure Layer)

| Service | Responsibility | Key Dependencies |
|---------|---------------|-----------------|
| PnLService | P&L realized + unrealized. **Từ 2026-08-08 (ADR-0010) tính qua `PositionBuilder`** — không còn tự gộp `Trade` thô, không còn hard-code `"USD"`, có tính phí/thuế. Trả thêm `SettledQuantity`/`PendingQuantity`/`DividendNet`/`PendingDividend`/`TotalPnLWithDividend` | ITradeRepository, IStockPriceService, **ICorporateActionRepository** |
| RiskCalculationService | VaR(95%), max drawdown, position sizing, correlation matrix, portfolio optimization (concentration/sector/correlation), trailing stop alerts, hạn mức rủi ro ngày, stress test. **Giá vào/cắt lỗ/mục tiêu điều chỉnh qua `CorporateActionAdjuster` tại thời điểm đọc**; số lượng và giá vốn lấy từ `PositionBuilder` — cả 4 method đã đấu nối (ADR-0010). **Ngưỡng SL: `stop_loss_targets` thắng khi có, còn lại lùi về `TradePlan` (ADR-0017)** — trả kèm `StopLossSource` + `TradePlanId` | IPnLService, ISnapshotRepo, IRiskProfileRepo, IFundamentalDataProvider, **ICorporateActionRepository**, **ITradePlanRepository** |
| VolatilityBudgetService | Trần khối lượng theo ngân sách biến động cho một lệnh mua dự kiến (ADR-0014). Lấy lịch sử giá (kho cục bộ → bổ khuyết qua provider `type=3`), lọc lợi suất bất thường, dựng chuỗi lợi suất danh mục qua `PositionBuilder`, gọi `VolatilityBudgetCalculator`. Đệm chuỗi lợi suất 15 phút, **chỉ đệm khi đủ dữ liệu**. Không thêm vào `IRiskCalculationService` (đã 929 dòng, 9 trách nhiệm) | ITradeRepo, ICorporateActionRepo, IStockPriceRepo, IRiskProfileRepo, IMarketDataProvider, IMemoryCache |
| PerformanceMetricsService | CAGR, Sharpe, Sortino, win rate, profit factor, equity curve | ISnapshotRepo, ITradeRepo |
| PositionSizingService | 5 position sizing models: Fixed Risk, ATR-Based, Kelly Criterion (Half-Kelly, 25% cap), Turtle (1-unit entry), Volatility-Adjusted (ATR% scaling). Pure calculation, no DB dependencies | None (stateless) |
| TechnicalIndicatorService | **`GetSeriesAsync` (2026-11-24): 18 chuỗi chỉ báo theo từng phiên cho biểu đồ; mỗi hàm tính trả cả chuỗi, scalar của `AnalyzeAsync` là phần tử cuối nên đường vẽ khớp thẻ.** 10 indicators: EMA(20/21/50/200), RSI(14), MACD(12,26,9), Stochastic(14,3,3), ADX(14)+DI, OBV, MFI(14), Bollinger(20,2), ATR(14), Volume ratio. S/R, Fibonacci, 10-indicator voting signal, Confluence Score (0-100 weighted), Market Condition Classifier (ADX-based), Divergence Detection (RSI/MACD vs Price) | IMarketDataProvider |
| IndicatorMath / Services/Signals (S1, 2026-11-28) | `IndicatorMath` (internal): các hàm chỉ báo theo từng phiên (EMA, RSI Wilder, ATR Wilder, ADX) dùng CHUNG cho `TechnicalIndicatorService` (biểu đồ, thẻ) và bộ máy tín hiệu, nên cùng giá trị và cùng làm tròn. `Services/Signals/`: `MarketRules` (biên độ HOSE 7%/HNX 10%/UPCOM 15%, bước giá, dung sai `max(0,001; bước giá ÷ giá)` cho chuỗi đã điều chỉnh), `PullbackSetup` (phát hiện tín hiệu Pullback, phiên đầu tiên, khởi động 100 phiên), `SetupBacktester` (mô phỏng lệnh: vào mở cửa d0, cắt lỗ vào − 2×ATR, mục tiêu +2R, T+2,5, gap, khoá sàn, hết hạn 20 phiên, không chồng lệnh, chi phí) và `PullbackBacktest` (đường duy nhất nến → chỉ báo → tín hiệu → lệnh). Hàm thuần, không phụ thuộc dữ liệu tương lai (test cắt chuỗi tại t). `SetupStatistics` (n ≥ 30 mới có tỉ lệ thắng Wilson 95% và EV theo R với khoảng t 95%; thắng = R > 0), `ActiveSignal` (tín hiệu "đang kích hoạt" trong 3 phiên cuối) và `SignalSetupService : ISignalSetupService` (kiểm chất lượng dữ liệu: đã điều chỉnh, ≥ 250 nến, nến cuối không cũ quá 10 ngày lịch giờ Việt Nam; tra sàn qua `IStockInfoProvider.GetStockDetailAsync` một lần mỗi mã mỗi ngày; cache theo (mã, ngày)). Truy vấn `GetSignalSetupsQuery`, API `GET /api/v1/market/{symbol}/signal-setups`, MCP `get_signal_setups` (chỉ đọc), khung giao diện `signal-setups-panel` dưới khối phân tích trang Thị trường; DTO không có danh sách từng lệnh. Công cụ đếm cỡ mẫu chỉ đọc: `tests/.../Tools/SignalSetupCountTool.cs` (chế độ `pooled` in k, n, số tháng, bootstrap). `FormingBar` (bỏ nến hôm nay còn hình thành trước 15:00 giờ VN, dùng chung). ADR-0018 | IMarketDataProvider, IStockInfoProvider |
| Tỉ lệ nền VN30 + warm-up (S3, 2026-11-28) | `Domain/Constants/Vn30Basket` (rổ VN30 một nguồn). `BaseRateStatistics` (hàm thuần: cổng k ≥ 15, n ≥ 30, ≥ 24 tháng; bootstrap theo khối tháng, ước lượng tỉ số, B = 2000, hạt giống cố định) và `SignalBaseRateService : ISignalBaseRateService` (chạy engine S1 trên chuỗi đã lưu của 30 mã, gộp lệnh đã đóng, cache tới 15:10/hết ngày; không gọi nguồn giá) gắn vào `SignalSetupService` cho mã VN30. **Warm-up:** `SignalSeriesWarmup : ISignalSeriesWarmup` được `PriceSnapshotJobService` gọi SAU việc chính (kể cả khi 0 mã, hạn 20 giây, lỗi chỉ ghi log): chọn tối đa `SignalWarmup:SymbolsPerRun` mã (chưa có chuỗi trước, rồi cũ nhất, bỏ mã nguồn coi là tươi); mọi giới hạn gọi nằm ở `HmoneyMarketDataProvider.WarmAsync` (`IAdjustedSeriesWarmer`): không dùng graph, bỏ qua không gọi khi nguồn trục trặc, cooldown riêng không đụng `tv:fail-streak`, tối đa `MarketDataProvider:WarmupMaxCallsPerDay` (30) lần gọi mỗi ngày VN qua `IWarmupCallBudget` (`WarmupCallBudgetStore`, collection `job_state`, `$inc` nguyên tử). Tắt: `SignalWarmup__Enabled=false`. ADR-0019 | IAdjustedPriceSeriesStore, IMarketDataProvider |
| Services/Screener + Application/MarketData/Screener (2026-11-28, ADR-0020; chế độ giảm FIFO #26 PR-B: `SectorPeCalculator` trung vị P/E ngành trên tập cố định, cờ `SkipTrendLayer`/`BelowSectorPe`, tham số `preset`) | `HmoneyScreenerDataSource` (technical-filter 24hmoney + JSON công khai của HOSE, `TechnicalFilterParser`, `HoseStatusParser`; không thêm header), `MarketScreenerService` (đệm theo phiên giao dịch qua `ScreenerSession` (hàm thuần, UTC+7), một lần làm mới tại một thời điểm, cổng chất lượng, bản tốt gần nhất phục vụ khi làm mới lỗi trong cận rộng hơn của 48 giờ và 09:00 ngày giao dịch trước, trạng thái dùng chung trong `ScreenerStateStore` singleton, bản lưu bền `ScreenerSnapshotStore` (`IScreenerSnapshotStore`, collection `screener_snapshots`, ADR-0022). Cấu hình: `Screener:InSessionTtlMinutes` (60), `Screener:CloseSnapshotTime` (15:30)), `ScreenerRules` (hàm thuần: 3 tầng, cờ biến động, đếm theo lý do và ngành), `ScreenStocksQuery`; **bối cảnh (FIFO #26 PR-A, 2026-11-29):** `MarketContextEvaluator` (hàm thuần trên nến ngày VN-Index: quy tắc thuận/nghịch/đi ngang với dải ±1% quanh MA50, chia hệ số 1000 của nguồn bằng hằng số `ProviderPriceScale` và đóng khi đóng cửa lệch [200, 5000] điểm), `MarketContextService` (`IMarketContextService`, đọc `IMarketDataProvider.GetHistoricalPricesAsync("VNINDEX")`, không đệm thêm vì provider đã đệm chuỗi ngày, không ném lỗi nguồn), `SectorStrengthCalculator` (trung vị RS3T từng ngành trên tập cố định, ngưỡng 15 mã), `ScreenerContext` đưa vào `ScreenerRules.Evaluate` để gắn hai cờ lệch bối cảnh; `GET /market/screener` và MCP `screen_stocks`; trang `features/screener` (`/screener`: biểu ngữ bối cảnh, bảng sức mạnh ngành, tiêu chí, bảng đạt sắp theo cột, nhóm HOSE chưa kiểm được, số mã loại theo lý do và ngành, tra cứu "vì sao mã X không có", tick mã gửi sang Bảng giá nhanh qua `quick-board-storage`). Cấu hình: `MarketDataProvider:BaseUrl` (technical-filter), `Screener:HsxBaseUrl` (HOSE). |
| Application/TradePlans/Services (2026-11-29, FIFO #23 P1a, ADR-0025) | `PlanSnapshotCapture` (chụp `MoodAtReady` từ `MoodCheckIn` theo ngày VN và `KellyAtLock` từ `GetKellyFromHistory` TRƯỚC lần khớp đầu; lỗi nguồn thì để null, không chặn việc ghi lại lệnh), `PlanPurposeInput` (áp `purpose`/`hypothesis` từ yêu cầu; gửi lại đúng giá trị cũ là no-op); domain `TradePlan.SetPurpose`/`CaptureMoodAtReady`/`CaptureKellyAtLock`/`SnapshotLockedAt`/`IsExcludedFromKellyInput`; các handler `CreateTradePlan`, `UpdateTradePlan`, `UpdateTradePlanStatus`, `ExecuteLot` nhận `PlanSnapshotCapture` tuỳ chọn. UI: ô Mục đích và Giả thuyết ở form kế hoạch (khoá sau lần khớp đầu). |
| Application/MarketData/Valuation + Services/Valuation (2026-11-29, ADR-0024) | `IndustryComparer` (hàm thuần: từ kho sàng lọc trong bộ nhớ, theo mã nhóm ngành cấp 1 như nguồn trả, ≥ 5 mã dùng được SAU khi loại; P/E 4 quý chỉ trong (0, 100], 0 từ nguồn là chưa có dữ liệu; trung vị, P25, P75, vị trí 0–100 kiểu hạng giữa, thứ hạng vốn hoá; nhóm 8xxx dẫn bằng P/B), `IncomeGrowth` (LNST và doanh thu: quý gần nhất so cùng quý năm trước, 4 quý so 4 quý trước; ghép theo (năm, quý); cơ sở ≤ 0 hoặc ≈ 0 thì không tính %), `ValuationSummary`/`ValuationPicture` (câu sự kiện, không điểm số/kết luận, có test cấm từ), `IncomeRefreshPolicy` (chỉ lấy khi bản lưu thiếu quý đến hạn công bố +45 ngày, kiểm tối đa mỗi 7 ngày; bộ nhớ âm bền: lỗi/khác 200 chờ 1 giờ, trả rỗng chờ 24 giờ; mã ngoài kho sàng lọc không bao giờ gọi nguồn), `HmoneyIncomeHistorySource` + `IncomeReportParser` (financial-report view=2, khoá isa3/isa20, tỷ đồng), `SymbolIncomeStore` (collection `symbol_income_quarters`), `ValuationPictureService`; `GET /market/{symbol}/valuation` và MCP `get_valuation_picture`; `screen_stocks` / `GET screener` có thêm `passed[].industry` và `industryNote`; FE `valuation-card` (thẻ, tải khi bấm) và thẻ chữ dưới P/E, ROE, vốn hoá ở trang `/screener`. |
| Application/MarketData/Index (FIFO #30 PR-A, 2026-12-06) | `IndexBarScaling` (một quy tắc chia hệ số ×1000 của nguồn + khoảng hợp lý [200, 5000] điểm, đóng khi lệch; dùng cho `MarketContextEvaluator`, `GetStockPriceHistoryQueryHandler` và `TechnicalIndicatorService` khi mã là VNINDEX), `SymbolVsMarketCalculator` (hàm thuần: nối nến theo ngày, lợi suất 20/60, tương quan ≥ 40 lợi suất, sức mạnh tương đối 20 phiên dải ±2%, ngày chỉ số giảm > 1% với n ≥ 5, câu tình huống; không có từ khuyến nghị, có test cấm từ). `IMarketContextService.GetSnapshotAsync` trả bối cảnh + nến từ cùng một lần đọc nguồn. Truy vấn `GetSymbolVsMarketQuery` (beta của nguồn lấy qua `GetCompanyFundamentalsQuery`, dùng chung bộ đệm 15 phút) và `GetVnIndexOverviewQuery` (bối cảnh + `IMarketEventRepository` cho VNINDEX); API `GET /market/{symbol}/vs-market`, `GET /market/index-overview`; MCP `get_symbol_vs_market`, `get_vnindex_overview` (chỉ đọc). | IMarketDataProvider, IMarketContextService, IMarketEventRepository |
| Services/Flow + Application/MarketData/Flow (2026-11-29, ADR-0023; F1 kho dữ liệu; F2a: `GetTechnicalSeriesQueryHandler` ghép `foreignNetVal`/`propNetVal`/`putThroughVal` + `flowStatus`/`flowAsOf`/`flowNote` vào chuỗi kỹ thuật theo ngày, chỉ đọc kho; FE `ta-group-layers` thêm 3 tầng vào nhóm Dòng tiền, `computeHeights` co tầng xuống 40px khi có hơn 4 tầng) | `IDailyFlowSource` + `CafefDailyFlowSource` (ba GET trơn tới ajax không tài liệu của CafeF: GDKhoiNgoai, GDTuDoanh, PriceHistory; `CafefFlowParser` khoá đơn vị bằng bản chụp thật; địa chỉ gốc `ExternalApis:Cafef:BaseUrl`), `DailyFlowMerger` (gộp ba nguồn theo ngày, thiếu thì null không bao giờ 0; gộp vào chuỗi đã lưu), `DailyFlowStore` (`IDailyFlowStore`, collection `daily_flow_series`, mỗi mã một bản ghi, tối đa 600 phiên), `FlowCallBudgetStore` (`IFlowCallBudget`, trần 200 GET/ngày VN trong `job_state`), `FlowTrackedSymbols` (ba tầng: vị thế mở, watchlist, mã xem/yêu cầu 14 ngày qua; không còn VN30; tối đa 60; chừa tối đa 5 chỗ cho mã được yêu cầu khi hai tầng đầu đã đầy), `FlowFailureMarkStore` (dấu `daily-flow-fail:{ngày VN}:{mã}` trong `job_state`: mã lỗi nguồn bị bỏ qua tới hết ngày VN, hai mã lỗi liên tiếp mới dừng lượt), `FlowSymbolInterestStore` (collection `flow_symbol_interest`: `lastViewedAt` ghi tối đa mỗi ngày một lần, `requestedAt` mỗi ngày VN một lần; luật ghi ở `FlowInterestPolicy`; `GetTechnicalSeriesQueryHandler` ghi khi phục vụ một mã hợp lệ và trả `flowStatus = pending` cho mã chưa có dữ liệu), `CafefSourceConfig` (đọc `ExternalApis:Cafef:BaseUrl`, log lý do khi chưa cấu hình; nguồn không có địa chỉ gốc thì warmup trả `not-configured`), `DailyFlowWarmup` (chạy ở job riêng `POST /internal/jobs/daily-flow` sau 15:30 giờ Việt Nam, hạn 120s; lượt gọi ở cuối `PriceSnapshotJobService` còn nhưng luôn bị cổng chặn; qua `ScreenerSession`, một lần mỗi mã mỗi ngày giao dịch, lần đầu ≤ 2 trang × 3 nguồn, sau đó 1 trang nhỏ × 3 nguồn; nguồn lỗi thì dừng lượt, không ném). Cấu hình: `DailyFlow:*` (`Enabled`, `SymbolsPerRun`, `DailyCallCap`, `MaxTrackedSymbols`, `RefreshAfter`), `ExternalApis:Cafef:BaseUrl`. |
| Services/Screener + Application/MarketData/Screener (2026-11-28, ADR-0020) | `HmoneyScreenerDataSource` (technical-filter 24hmoney + JSON công khai của HOSE, `TechnicalFilterParser`, `HoseStatusParser`; không thêm header), `MarketScreenerService` (đệm theo phiên giao dịch qua `ScreenerSession` (hàm thuần, UTC+7), một lần làm mới tại một thời điểm, cổng chất lượng, bản tốt gần nhất phục vụ khi làm mới lỗi trong cận rộng hơn của 48 giờ và 09:00 ngày giao dịch trước, trạng thái dùng chung trong `ScreenerStateStore` singleton, bản lưu bền `ScreenerSnapshotStore` (`IScreenerSnapshotStore`, collection `screener_snapshots`, ADR-0022). Cấu hình: `Screener:InSessionTtlMinutes` (60), `Screener:CloseSnapshotTime` (15:30)), `ScreenerRules` (hàm thuần: 3 tầng, cờ biến động, đếm theo lý do và ngành), `ScreenStocksQuery`; `GET /market/screener` và MCP `screen_stocks`. Cấu hình: `MarketDataProvider:BaseUrl` (technical-filter), `Screener:HsxBaseUrl` (HOSE). |
| Application/MarketData/Character (2026-11-29, ADR-0028, FIFO #21 C1a) | `StockCharacterRules.ForSnapshot(ScreenerRow, IndustryComparison?)` (hàm thuần): `CharacterProfile` = `CharacterTag[]` (khoá, nhãn, quy tắc, số căn cứ) + ghi chú + `Basis`; chu kỳ/phòng thủ theo nhóm ngành cấp 1, ngân hàng 8301, beta cao ≥ 1,8 / thấp 0 < beta < 0,5 (bỏ khi thanh khoản < 1 tỷ hoặc beta ≤ 0, kèm ghi chú), quy mô, giá trị so ngành. `ScreenerPassedRow.Character`, `ScreenerCriteria.CharacterTags` (VÀ, chín nhãn tính từ kho, `character_filter`), REST `characterTags`, MCP `screen_stocks`. Hằng `HighBeta` dùng chung với cờ "beta cao" của `ScreenerRules`. |
| Cấu trúc giá dài hạn (SMA50/150/200, đỉnh đáy 52 tuần, kênh Donchian, Trend Template, 2026-11-28) | `Application/MarketData/Trend/` — `PriceStructure` (SMA, Donchian trên các phiên trước, 52 tuần = 250 phiên), `TrendTemplateBuilder`, `TrendTemplateInfo`/`TrendTemplateCriterion` (không có trường kết luận tổng); gọi từ `TechnicalIndicatorService.AnalyzeAsync/GetSeriesAsync`. FE: `shared/components/trend-template-card/`. |
| Ứng viên mô hình giá (Cốc tay cầm, 2026-11-28, ADR-0021) | `Application/MarketData/Patterns/` — `CupWithHandleDetector.Detect` là hàm THUẦN trên nến ngày đã điều chỉnh (`PatternModels.cs`: `CupWithHandleOptions` = ngưỡng mặc định có thể chỉnh, `PatternCandidate`, `PatternCriterion`); KHÔNG điểm số/xác suất. `TechnicalIndicatorService.AnalyzeAsync` gọi nó (chỉ khi chuỗi đã điều chỉnh, bỏ nến đang hình thành) và đặt kết quả vào `TechnicalAnalysisResult.PatternCandidates` (REST và MCP `get_technical_analysis`, không thêm tool). Frontend: `shared/patterns/` — `pattern-layers.ts` (đoạn cốc/tay cầm + 3 đường ngang pivot/cắt lỗ/mục tiêu gộp vào lớp của nhóm đang chọn), `PatternCardComponent` (thẻ số đo, điều kiện ✓/✗, "Nếu sai", lời nhắc); gắn ở trang Thị trường và trang Dòng thời gian mã. |
| Mốc bẫy (PR A1, 2026-11-28, ADR-0021) | `Application/MarketData/Patterns/TrapDetector.cs`: hàm THUẦN `TrapDetector.Detect` (`TrapOptions` = mặc định có thể chỉnh, `TrapEvent`): phá vỡ thất bại (đóng cửa trên đỉnh 20 phiên rồi đóng cửa lại dưới pivot trong 5 phiên) và bẫy giảm giá (thủng đáy 20 phiên rồi đóng lại trên hỗ trợ trong 5 phiên), xác nhận HỒI TỐ ở t+5, mỗi mốc có `StopPrice`/`RiskPct` ("nếu sai") và `ExcursionPct`; KHÔNG tần suất/tỉ lệ/xác suất. `TechnicalIndicatorService.AnalyzeAsync` đặt vào `TechnicalAnalysisResult.TrapEvents` (chỉ chuỗi đã điều chỉnh; REST và MCP `get_technical_analysis`). Frontend: `shared/patterns/trap-markers.ts` dựng marker cho `app-indicator-chart` (trang Thị trường và Dòng thời gian mã) kèm chú giải. |
| Tần suất lịch sử của mẫu giá (PR A2, 2026-11-28) | `Application/MarketData/Patterns/HistoricalStats.cs`: `BacktestSnapshot` tĩnh (kết quả MỘT lần chạy back-test VN30, ghim từng số trong `HistoricalStatsTests`), `HistoricalStatsBuilder.Build` (hiện % chỉ khi ≥ 30 lần độc lập VÀ ≥ 30 cụm; khoảng Wilson 95% theo SỐ CỤM qua `ExpectancyCalculator.WilsonInterval(p, nEff)`; `isStale` sau 180 ngày theo `TimeProvider`), `HistoricalStats` gắn vào `TechnicalAnalysisResult.HistoricalStats` ở mọi lần phân tích (không phụ thuộc mã). Cập nhật số: chạy lại bộ back-test (`tests/.../Backtest/`) rồi sửa `Snapshot` cùng test ghim. FE: `shared/patterns/pattern-stats-card.component.ts` (chỉ hiển thị số server tính), gắn ở nhóm Xu hướng của `market-data` và `symbol-timeline`. MCP: trường `historicalStats` của `get_technical_analysis`. |
| Kịch bản hiện tại so với lịch sử (FIFO #17, 2026-11-29) | `Application/MarketData/Scenarios/`: `ScenarioTimeline` (dựng MỘT lần mọi tình tiết vượt đỉnh 20/55, bẫy tăng, thủng đáy 20, bẫy giảm; `ActiveAt(t)` chỉ dùng dữ liệu tới t, có test không nhìn trước), `ScenarioStateDetector` (hàm thuần, tối đa 2 trạng thái, lý do khi không có), `ScenarioStatsBuilder` (dòng số liệu lịch sử có điều kiện theo trạng thái và nhóm tuổi, cùng cổng 30 lần và 30 cụm, Wilson theo cụm; `Snapshot` là hằng số tĩnh, null cho tới lần chạy trực tiếp), `CurrentScenarioBuilder` (ghép trạng thái, dòng số liệu và các lần trước của chính mã) → `TechnicalAnalysisResult.CurrentScenario` (không gọi thêm nguồn dữ liệu; nến đang hình thành bị bỏ). Back-test v2: `tests/.../Backtest/ScenarioBacktestCore.cs` đi từng ngày bằng CHÍNH `ScenarioTimeline`, `ScenarioBacktestLive` chạy chỉ đọc, `ToSnapshotCode` ra đoạn mã dán vào `Snapshot`. FE: `shared/patterns/current-scenario-card.component.ts`, `IndicatorChartComponent.focusDate`. MCP: trường `currentScenario` của `get_technical_analysis`. |
| Bảng lệnh Ctrl+K (2026-11-28) | `shared/components/command-palette/` (`CommandPaletteComponent` gắn ở `app.component`, `CommandPaletteService` giữ trạng thái mở, `command-palette.logic.ts` tìm trang từ `NAV_GROUPS` bỏ dấu + mã `^[A-Z][A-Z0-9]{1,9}$` → `/symbol-timeline/:symbol`); phím Ctrl/Cmd+K bắt ở `document:keydown`, chỉ khi đã đăng nhập; nút 🔍 ở `HeaderComponent`. |
| Menu trái (2026-11-28) | `shared/nav/nav-config.ts` là cấu hình MỘT NƠI của menu (nhóm theo thời điểm làm việc, danh sách trang chart mặc định thu gọn, route loại trừ); `shared/components/sidebar` (`SidebarComponent` + `SidebarService`, khoá `imv2.sidebar.collapsed`) vẽ menu trái từ 1024px; `HeaderComponent` chỉ còn logo, tiện ích, người dùng và menu điện thoại (đọc cùng cấu hình). Test `nav-config.spec.ts` đối chiếu cấu hình với `app.routes.ts`. |
| AiAssistantService | AI prompt building for 13 use cases (incl. **portfolio-critique** 2026-05-04 — adversarial HLV phản biện coach role, replace daily-briefing trên Dashboard, ép 3 điểm phản biện + động từ mệnh lệnh, KHÔNG khen). Streaming responses + non-streaming `BuildContextAsync`. `BuildPortfolioCritiqueSystemPrompt` public static để test lock content. **`BuildDailyDigestAsync` (2026-07-15, ADR-0003)** cho endpoint ApiKey `daily-digest`; `BuildDailyBriefingContext` được bổ sung section `<cash_and_net_worth>` (từ `FinancialProfile` domain methods + portfolio value làm securities) + position-sizing cho pending plans (`IPositionSizingService`, chỉ khi entry/SL/vốn hợp lệ). Helpers public static `ShouldComputeSizing` / `BuildPlanSizingRequest` / `FormatCashNetWorthSection` để test. **Bản tin mở rộng (2026-07-26, ADR-0007):** `<cash_and_net_worth>` nay tách `<portfolio_cash>` (tiền trong TK chứng khoán, tính bằng `PortfolioCashCalculator`) khỏi `<idle_cash>` (hồ sơ tài chính) và **luôn in** kể cả khi chưa có hồ sơ — trước đây cả block bị bọc trong `if (profile != null)` nên tiền bán vô hình, khiến position sizing tính trên nền vốn thiếu. Thêm `<portfolio_overview>` bóc theo từng danh mục + `<realized_pnl>`, `<positions>` (danh mục/KL/giá vốn/%DM/khoảng cách SL), `<recent_trades>` (14 ngày), `<decision_queue>` (qua `IMediator`), `<risk_alerts>` theo luật rủi ro (xuyên SL / sát SL ≤3% / tập trung ≥30% / chưa đặt SL / lỗ ≤−15%), `<drill_down>`. Hai chỉ số lợi nhuận tách mẫu số: `<unrealized_return>` trên giá vốn phần đang nắm, `<total_return>` trên tổng tiền đã mua. Luật cứng: giá trị chưa fetch được in `n/a`, không bao giờ in `0`. Formatter đều là static thuần → unit-test trực tiếp; thêm `AiAssistantServiceDigestWiringTests` dựng service thật với repo mock (endpoint thật dùng ApiKey scheme nên không verify được bằng JWT). | 12+ repos and services (+ IFinancialProfileRepository, IPositionSizingService, **ICapitalFlowRepository**, **IMediator** — chỗ đầu tiên Infrastructure dùng MediatR, chọn có ý thức để MCP tool và REST endpoint không thể lệch số liệu) |
| HmoneyComprehensiveDataProvider | Comprehensive stock data from 24hmoney (financials, reports, dividends, foreign trading, recommendations). **Hợp đồng bắt lại 2026-08-11** — xem "Lệch hợp đồng 24hmoney" bên dưới | HttpClient, IMemoryCache |
| HmoneyMarketDataProvider | Real-time prices from 24hmoney.vn (prices ×1000 scaling). **Lịch sử ngày (2026-11-28):** nến thật đã điều chỉnh từ UDF `24hmoney.vn/tradingview/history` (mặc định 5 năm, `TradingViewHistoryYears`; khoá bộ nhớ đệm và bản lưu không chứa số năm nên đổi cấu hình có hiệu lực từ lần lấy lại kế tiếp; qua `TradingViewHistoryParser`), lỗi thì dự phòng sang `graph?type=3` (chỉ giá đóng cửa, chưa điều chỉnh, `StockPriceData.IsAdjusted=false`); gọi tối đa 2 lần/mã/ngày Việt Nam (lần thứ hai chỉ khi lần đầu trước 15:10, lấy lại sau giờ đóng cửa; `no_data` chỉ nghỉ riêng mã), lỗi (kể cả HTML với HTTP 200) thì mã nghỉ 30 phút và 3 lần lỗi liên tiếp CỦA CẢ NGUỒN (HTML/chặn, 403, 429, 408, 5xx, hết giờ, lỗi mạng; không tính 404/400, JSON báo lỗi, `no_data`) thì nghỉ chung 15 phút, mã không khớp `^[A-Z0-9]{1,10}$` bị từ chối trước khi tạo cổng theo mã, chuỗi tốt gần nhất lưu bền qua `IAdjustedPriceSeriesStore` (collection `adjusted_price_series`, riêng với `stock_prices`) và được dùng khi nguồn chặn; chuỗi graph dự phòng đệm 60 giây, không ghi đè chuỗi tốt, chuỗi rỗng không đệm | HttpClient, IMemoryCache |
| HmoneyGoldPriceProvider | Vàng Miếng + Nhẫn từ `24hmoney.vn/gia-vang` (HTML scrape với AngleSharp, không có JSON API). Filter 4 brand × 2 type, values là full VND (không scale). Two-tier cache: fresh 5 phút + stale 6h fallback khi 24hmoney down | HttpClient, IMemoryCache |
| HmoneyBankRateProvider | **So sánh với tiết kiệm (2026-04-24)** — top lãi suất theo kỳ hạn (1/3/6/9/12 tháng) từ `24hmoney.vn/lai-suat-gui-ngan-hang` (SSR HTML, AngleSharp). Ưu tiên table online (cao hơn quầy 0.2-0.8%). Two-tier cache: fresh 6h + stale 24h. Env var `BankRateProvider__PageUrl` bắt buộc set trước deploy. Startup warning nếu placeholder chưa resolve | HttpClient, IMemoryCache |
| HypotheticalSavingsReturnService | Pure math — "nếu cash flows của portfolio đã gửi tiết kiệm @ r, số dư cuối là?". Running-balance iterative, monthly compound `(1+r/12)^months`. Caller filter Deposit/Withdraw (loại Dividend/Interest/Fee tránh double-count). No DI dependencies | None (stateless) |
| TcbsFundamentalDataProvider | P/E, EPS, ROE from TCBS API | HttpClient, IMemoryCache |
| SnapshotService | Daily portfolio snapshots with position weights | IPnLService |
| AlertEvaluationService | Price/drawdown/portfolio value alerts (price: chỉ giá của phiên gần nhất đã kết thúc, ngưỡng điều chỉnh theo quyền của danh mục chính chủ; chỉ quy tắc còn lên đạn của đúng người dùng) | ISnapshotRepo, IStockPriceRepo, ICorporateActionRepo |
| AlertRuleRunner (2026-11-29, ADR-0026) | Chạy quy tắc của mọi người dùng sau mỗi lần job giá: ghi AlertHistory đúng chủ, tắt đạn (bắn một lần), ghi lần kiểm tra; gọi từ `PriceSnapshotJobService` (giá lấy thêm cho mã của quy tắc và kế hoạch đang chạy) | IAlertRuleRepo, IAlertEvaluationService, IAlertHistoryRepo |
| ScenarioEvaluationService | Auto-evaluate scenario playbooks every 15 min, trigger actions, create AlertHistory. **Giá trên kế hoạch quy về mặt bằng hiện tại qua `TradePlanPriceAdjuster`** (mốc `TradePlan.PricesSetAt`); trạng thái trượt `HighestPrice`/`CurrentTrailingStop` được rebase một lần và đánh dấu bằng `TrailingStopConfig.PriceBasisAt` | ITradePlanRepo, IStockPriceService, **ICorporateActionRepository** |
| BehavioralAnalysisService | Detect FOMO, panic sell, revenge trading, overtrading patterns | JournalEntry, Trade data |
| ExpectedValue (Domain/Services) + `PlanFees` (Application) | **Đợt 2 (2026-11-24):** EV theo R ròng từ bảng kịch bản, % thắng ngầm định, ba dòng mặc định; `PlanFees` dựng hàm phí khứ hồi từ `IFeeCalculationService`. FE `features/trade-plan/plan-expectation` (bảng + tỉ lệ nền) và `estimate-vs-actual` (review) | — |
| Calibration / KellyFromHistory (Domain/Services) | **Đợt 3 kỳ vọng (2026-11-24):** hàm thuần độ khớp ước lượng (4 mức, Brier, lệch lạc quan) và Kelly thận trọng (cận dưới Wilson, half-Kelly, trần 25%); dùng bởi `GetEstimateCalibrationQuery`, `GetKellyFromHistoryQuery`, `GET /trade-plans/calibration`, `POST /risk/position-sizing?useHistory=true`, MCP `get_estimate_calibration` |
| RMath / ExpectancyCalculator (Domain/Services) | **Nền R (2026-11-24):** hàm thuần — R:R, giá thoát bình quân, R thực tế, phân loại thắng/thua/hoà (±0,1R), thống kê kỳ vọng + khoảng Wilson 95%. `TradePlan.InitialRisk` (1R cố định). Query `GetStrategyExpectancyQuery` → `GET /trade-plans/expectancy`; FE `shared/components/expectancy-r-block`. **E1b (2026-12-06):** `GetOpenExitPlansQuery` → `GET /trade-plans/open-for-exit` (kế hoạch Mua đang giữ vị thế, số đang giữ qua `ReviewMetricsLoader`); FE trade-create chọn kế hoạch/mốc cho lệnh BÁN | — |
| CampaignReviewService | Auto-calculate P&L metrics for campaign review (amount, %, VND/ngày, annualized return, target achievement) | ITradeRepository, IPnLService |
| VietstockEventProvider | Crawl news + corporate events from Vietstock API (CSRF token flow) | HttpClient |
| DisciplineScoreCalculator | **Vin-discipline widget backend (2026-04-23)** — tính điểm kỷ luật thesis hybrid: SL-Integrity 50% + Plan Quality 30% + Review Timeliness 20%. Stop-Honor Rate primitive (trades lỗ đã đóng với exitPrice ≥ plannedSL / tổng lỗ). Null-safe re-normalize khi sub-metric thiếu denominator. Multi-lot per-lot matching theo `TradeIds`. Cache 5 phút, invalidate on `TradeClosedEvent`/`PlanReviewedEvent`/`TradePlanThesisInvalidatedEvent` | ITradePlanRepository, ITradeRepository, IMemoryCache |
| ApiKeyTokenService | Implements `IApiKeyTokenService`. Generate cryptographically random plaintext token, hash via SHA-256, return both (plaintext returned to caller once, only hash persisted). Verify incoming token by hash lookup. | IApiKeyRepository |

## API Endpoints (31 Controllers)

| Controller | Base Route | Key Operations |
|-----------|-----------|----------------|
| Auth | `/api/v1/auth` | Google OAuth, JWT token |
| Portfolios | `/api/v1/portfolios` | CRUD, list by user |
| Trades | `/api/v1/trades` | CRUD, bulk create, link to plan/strategy, **`GET /last-activity` (ADR-0013)** — ngày lệnh gần nhất + `daysSince` theo lịch VN; route chữ đứng trước `{id}` nên không đụng nhau |
| MarketClosures | `/api/v1/market-closures` | **Lịch nghỉ giao dịch (2026-08-12, ADR-0016)** — JWT. `GET ?year=`, trả **nhóm theo tháng** với ghi chú ở cấp NGÀY (tháng 4/2026 có hai đợt lễ khác nhau); `POST` nhận mảng ngày (1 ngày / 1 đợt / cả năm, idempotent); `DELETE /{date}` → 204 hoặc 404. Sibling `AiAgentMarketClosuresController` ở `/api/v1/ai/agent/market-closures` (scheme ApiKey), thân hàm sao y. |
| Mood | `/api/v1/mood` | **(2026-11-28) `GET /history?from&to` — lịch sử theo ngày VN (mặc định 90 ngày, tối đa 366; from > to là 400): `dateKey, mood, changes[], overrode, tradeCount, emotionalTrade`; `GET /today` thêm `fromAgent`.** **Tâm trạng tự chấm (2026-08-11, ADR-0013)** — JWT. `GET /today`, `POST /` (upsert bản hôm nay), `POST /override` (404 khi hôm nay chưa chấm). Ngày lịch VN tính ở server qua `VietnamDate`, client không gửi ngày. |
| TradePlans | `/api/v1/trade-plans` | CRUD, status transitions, lot execution, scenario node trigger, scenario templates, **campaign review (P0.7)**: close with auto-metrics, preview, update lessons, pending-review list, cross-plan analytics, **abort với thesis invalidation (Vin-discipline, 2026-04-23)**: `POST /{id}/abort { trigger, detail }` → `AbortTradePlanCommand` → raise `TradePlanThesisInvalidatedEvent` |
| Discipline | `/api/v1/me/discipline-score` | **Vin-discipline widget (2026-04-23)** — `GET ?days=7|30|90|365` (default 90). Query `GetDisciplineScoreQuery` → `IDisciplineScoreCalculator`. Cache 5 min. |
| InvestmentTree | `/api/v1/me/investment-tree` | **Cây đầu tư (FIFO #31 PR-1, 2026-12-06)** — `GET`, chỉ đọc. Query `GetInvestmentTreeQuery` gom số liệu hộ gia đình từ các nguồn có sẵn (TWR cửa sổ, sự kiện bán `PositionBuilder.BuildWithEvents`, kỷ luật, hàng đợi quyết định, thói quen, bài học, kế hoạch, bối cảnh VN-Index); nguồn lỗi thì kênh đó trống. Cache 5 phút theo người dùng. MCP `get_investment_tree`. Hàm thuần ở `Application/InvestmentTree/` (`TreeCalendar`, `TreeFruit`, `VnIndexMonth`, `TreeSuggestionPicker`). |
| MarketData | `/api/v1/market` | Price, batch prices, search, overview, top fluctuation |
| PnL | `/api/v1/pnl` | Portfolio/position P&L |
| Risk | `/api/v1/risk` | Summary, drawdown, VaR, correlation, stop-loss targets, **stress-test (P2)**, **budget (P4)**, **sector-exposure (ADR-0012)**, **volatility-sizing (ADR-0014)** |
| Analytics | `/api/v1/analytics` | Performance, equity curve, monthly returns, **vs-savings comparison (2026-04-24)** — `GET /portfolio/{id}/vs-savings?savingsRate=&asOf=` + `GET /bank-rates` (top 12T từ 24hmoney), **household CAGR (2026-05-03)** — `GET /household/performance` returns aggregated TWR + CAGR across all of caller's portfolios with `isStable` flag (true ⇔ snapshot window ≥ 365 ngày) |
| Ai | `/api/v1/ai` | Build context, stream responses, daily briefing, comprehensive analysis |
| AiSettings | `/api/v1/ai-settings` | Provider/key management |
| Alerts | `/api/v1/alerts` | Rules CRUD, history, unread count |
| Watchlists | `/api/v1/watchlists` | CRUD, items, VN30 import |
| Strategies | `/api/v1/strategies` | CRUD, performance, templates |
| Journals | `/api/v1/journals` | CRUD, link to trade |
| CapitalFlows | `/api/v1/capital-flows` | Record, history, adjusted returns (TWR/MWR) |
| CorporateActions | `/api/v1/corporate-actions` | Sự kiện quyền: list theo danh mục, tạo, xác nhận đã về (`/{id}/settle`), xoá. Ownership check theo chuỗi portfolio → action (ADR-0010) |
| Positions | `/api/v1/positions` | Active positions with P&L |
| DailyRoutines | `/api/v1/daily-routines` | Today routine, complete item, item note, templates |
| Snapshots | `/api/v1/snapshots` | Take, range query, compare |
| Fees | `/api/v1/fees` | Fee calculation, summary |
| Currency | `/api/v1/currency` | Exchange rates, conversion |
| Backtests | `/api/v1/backtests` | Run, list, results |
| Templates | `/api/v1/templates` | Strategy templates, risk profile templates |
| JournalEntries | `/api/v1/journal-entries` | CRUD standalone journal entries, **pending-review (P1)** |
| SymbolTimeline | `/api/v1/symbols/{symbol}/timeline` | Unified timeline (journals + trades + events + alerts) |
| MarketEvents | `/api/v1/market-events` | CRUD market events per symbol, crawl from Vietstock |
| Admin | `/api/v1/admin` | **Impersonation (debug tooling)**: start/stop user impersonation. Restricted via `[RequireAdmin]` (role=Admin + no `amr=impersonate`). Mutation blocked during impersonation unless `Admin:AllowImpersonateMutations=true`. |
| PersonalFinance | `/api/v1/personal-finance` | **Net worth tracking (Tier 3)**: GET `/` (profile, 404 if absent) + GET `/summary` (net worth + health score 0-100 + 4 rule checks + debts + `HasHighInterestConsumerDebt` flag) + GET `/gold-prices` (live from 24hmoney, cached 5 min) + PUT `/` (upsert profile) + PUT `/accounts` + DELETE `/accounts/{id}` (bảo vệ last Securities) + **PUT `/debts` (upsert debt)** + **DELETE `/debts/{id}` (reject nếu Principal > 0)** |
| ApiKeys | `/api/v1/api-keys` | **Personal Access Tokens (ADR-0003)** — JWT-authed. `POST /` create (201, returns plaintext token once only); `GET /` list caller's keys; `DELETE /{id}` revoke (204, ownership-checked). |
| AiDigest | `/api/v1/ai/daily-digest` | **First ApiKey-scheme opt-in endpoint (ADR-0003, 2026-07-15)** — `[Authorize(Scheme=ApiKey)]` (header `X-Api-Key`, KHÔNG JWT). `POST` → `{ systemPrompt, userMessage }` = daily-briefing context + cash/net-worth + position-sizing + market-context (VN-Index/breadth/foreign, qua `IMarketDataProvider`) + watchlist (giá + distance-to-target). Controller riêng `AiDigestController` vì gộp vào `AiController` (JWT class-level) sẽ khiến 2 `[Authorize]` khác scheme cộng dồn (AND). Scope theo `sub` = owner của khóa. |
| AiAgent | `/api/v1/ai/agent` | **ApiKey-scheme write-surface (ADR-0004, 2026-07-21)** — `[Authorize(Scheme=ApiKey)]`. Re-dispatches existing MediatR commands để NPU/Claude có thể lập/sửa/chuyển-trạng-thái/thực-hiện trade plans + ghi trade programmatically. Endpoints: `GET trade-plans`, `GET trade-plans/{id}`, `POST trade-plans` (forces Draft), `PUT trade-plans/{id}`, `PATCH trade-plans/{id}/status` (blocks `restore` → 400), `POST trades`, `GET doc` (embedded API reference, ETag=docVersion). Audit marker `Source=AI_AGENT` trong `Metadata`. Controller riêng (`AiAgentController`) — same pattern as `AiDigestController`. IDOR fix: `CreateTradeCommand` + `BulkCreateTradesCommand` handlers now assert `portfolio.UserId == sub` (ownership check, not just existence). Docs: `src/InvestmentApp.Api/Docs/AI-Agent-TradePlan-API.md`. |
| AiAgent (expose) | `/api/v1/ai/agent/{positions,watchlists,journal-entries,journals,symbols}` | **ApiKey-scheme read/write expansion (extends ADR-0004, 2026-07-23)** — 5 sibling controllers (`AiAgentPositionsController`, `AiAgentWatchlistsController`, `AiAgentJournalEntriesController`, `AiAgentJournalsController`, `AiAgentSymbolsController`) sharing `AiAgentControllerBase` (`IMediator` + `GetUserId()`). 21 routes mirroring the JWT `PositionsController`/`WatchlistsController`/`JournalEntriesController`/`JournalsController`/`SymbolTimelineController` — re-dispatch existing MediatR, `UserId` from `sub`, zero new business logic. Response codes mirror source; POST `Created` Location → agent surface. Watchlist/journal writes are low-stakes (no "chốt" gate). Doc: same embedded `AI-Agent-TradePlan-API.md` (+5 sections). |
| MCP | `/mcp` | **Model Context Protocol server (2026-07-24)** — co-hosted in `InvestmentApp.Api` via `ModelContextProtocol.AspNetCore` (`AddMcpServer().WithHttpTransport(Stateless).WithToolsFromAssembly()` + `app.MapMcp("/mcp").RequireAuthorization(ApiKey)`). Streamable HTTP, **stateless** (survives Cloud Run multi-instance). Exposes **85 schema-typed tools** (19 `[McpServerToolType]` classes in `Mcp/`: TradePlan, Trade, Portfolio, Symbol, Watchlist, Journal, JournalEntry, Decision, Risk, Digest, Analytics, CompanyDossier, MarketClosure, MarketData, PlanInsight, PlanReview, PnL, Alert, CorporateAction) — each `[McpServerTool]` re-dispatches the same MediatR command/query; `UserId` from `sub` via `IHttpContextAccessor`. 29 tools mirror the `AiAgent*Controller` surface; **8 P0 read-only decision/risk tools (2026-07-25)** expose queries with no REST agent equivalent: `get_decision_queue`, `get_discipline_score`, `get_discipline_streak`, `get_pending_thesis_reviews` (`DecisionTools`) + `get_portfolio_risk`, `get_stop_loss_targets`, `get_trailing_stop_alerts`, `get_scenario_advisories` (`RiskTools`); **`get_daily_digest` (`DigestTools`, 2026-07-26)** — thin wrapper trên `IAiAssistantService.BuildDailyDigestAsync` (cùng payload REST `POST /ai/daily-digest`), `ErrorMessage` → `McpException`; bước Phase B để NPU `/stock` agent bỏ curl; **8 P1 read-only analytics tools (2026-07-26, `AnalyticsTools`)**: `get_performance`, `get_equity_curve`, `get_monthly_returns`, `get_savings_comparison`, `get_campaign_analytics`, `get_net_worth_summary`, `get_flow_history`, `get_adjusted_return` (TWR/MWR) — 6/8 per-portfolio (required `portfolioId`, ownership in handlers). Read tools carry `ReadOnly`, writes carry `Destructive` (host prompts confirm). **6 tool dữ liệu thị trường (chỉ đọc, 2026-11-24, `MarketDataTools`)**: `get_stock_price`, `get_price_history` (`from`/`to` dạng YYYY-MM-DD, mặc định 3 tháng như REST), `get_market_overview`, `search_stocks`, `get_technical_analysis` (bỏ khoá `ema200` vì nguồn chỉ có ~60 phiên; REST không đổi), `get_technical_series` (`lastN` mặc định 30, kẹp 5–120, cắt mọi mảng cùng độ dài) — dữ liệu công khai nên không cần `UserId`; mỗi tool bọc đúng query của `MarketDataController`. **7 tool rủi ro mở rộng (chỉ đọc, 2026-11-24, `RiskTools`)**: `get_risk_profile`, `get_drawdown`, `get_correlation`, `get_portfolio_optimization`, `get_sector_exposure` (`symbol` + `addValue` bắt buộc), `get_risk_budget`, `get_strategy_expectancy` — `UserId` chỉ từ `http.GetUserId()`, test chung cấm tham số `userId`; handler kiểm chủ danh mục trước khi đọc (`RiskQueriesOwnershipTests`). **`get_estimate_calibration` (chỉ đọc, 2026-11-24, `RiskTools`)**: độ khớp ước lượng của người gọi, `strategyId` tuỳ chọn. **10 tool kế hoạch / lãi-lỗ / cảnh báo (chỉ đọc, 2026-11-24, `PlansPnlAlertsTools.cs`)**: `get_scenario_suggestion` (kiểm symbol ≤ 10, entryPrice > 0, timeHorizon theo tên), `list_scenario_templates`, `get_plan_scenario_history`, `preview_plan_review`, `list_plans_pending_review`, `get_portfolio_pnl`, `get_position_pnl`, `get_pnl_summary`, `list_alert_rules`, `get_alert_history`. PnL đi qua 3 query Application (`Portfolios/Queries/GetPnL`) kiểm chủ trong handler vì `IPnLService` không tự kiểm; `PnLController` cũng gửi đúng các query này (404 thân rỗng giữ ở controller, JSON giữ nguyên, ghim bằng `PnLControllerCharacterizationTests`). **Tool params phải FLAT (2026-07-28, ADR-0008)** — không nhận trực tiếp MediatR command làm tham số, vì SDK sẽ sinh schema bọc `{"command":{…}}` và caller gửi args phẳng bị `ArgumentException: missing … required parameter 'command'`. Optional params đặt sau `ct` với default `= null` để không lọt vào `required`. Guard: `McpToolDiscoveryTests.No_Tool_Wraps_Its_Args_In_A_Command_Object` + `McpToolArgumentBindingTests` (invoke qua SDK binder, không gọi trực tiếp static method). **3 tool song hành tính năng (2026-11-28)**: `recompute_plan_review` (`PlanReviewTools`, GHI + `Destructive = true`, dùng chung `RecomputeReviewCommand` với nút web; kế hoạch không có và của người khác cùng `KeyNotFoundException`, chưa review → lỗi tham số), `calculate_position_size` (`RiskTools`, chỉ đọc; REST `POST /risk/position-sizing` và tool cùng gọi `CalculatePositionSizingQuery`, tool tự chạy lại bộ luật `Range` của request vì không đi qua `[ApiController]`; `useHistory`/`strategyId` tuỳ chọn) và `list_corporate_actions` (`CorporateActionTools`, chỉ đọc, `ListMyCorporateActionsQuery`: chỉ danh mục của người gọi, `portfolioId` lạ hoặc của người khác cho cùng một lỗi không tìm thấy). `reviewData.realizedR` không tính được thì VẮNG MẶT (MCP bỏ null), không bao giờ là 0 (`ReviewDataSerializationTests`). **11 tool đọc ảnh chụp / chiến lược / back-test (chỉ đọc, 2026-12-05, FIFO #27 R2: `SnapshotTools`, `StrategyTools`, `BacktestTools`)**: bọc đúng query của `SnapshotsController`/`StrategiesController`/`BacktestsController`; `compare_strategies` đi qua query mới `CompareStrategiesQuery` (kiểm chủ từng id trong `IStrategyPerformanceService`); danh sách dài có trần (`lastN`/`limit`) và trả `total`. **16 tool tiện ích chỉ đọc (2026-12-05, FIFO #27 R3a), cùng query với REST: thị trường `get_batch_prices` (1–50 mã), `get_market_index`, `get_stock_detail`, `get_trading_history_summary`, `get_top_fluctuation` (`floor` mặc định 10), `get_market_events` (`from`/`to` YYYY-MM-DD); hồ sơ công ty `list_dossiers_needing_review`, `get_suggested_invalidation_rules`; routine `get_routine_history` (`days` mặc định 30, tối đa 365), `list_routine_templates`, `get_suggested_routine_template`; tài chính cá nhân `get_financial_profile`, `get_gold_prices`; tiền tệ `get_exchange_rates` (mặc định USD), `convert_currency`; rủi ro `get_stress_test` (chỉ tính, danh mục lạ bị từ chối). Dữ liệu cá nhân chỉ của người gọi (UserId từ `sub`); dữ liệu thị trường/tiền tệ công khai.** **4 tool chỉ đọc (2026-12-06, FIFO #27 R3b), mỗi tool một query mỏng chuyển 1:1 sang đúng lời gọi dịch vụ mà controller REST đang gọi: `calculate_custody_fees` (phí gốc + VAT + tổng; `months` mặc định 1), `calculate_transfer_fees` (`transferAmount` > 0, `security` Stock/Bond/ETF/Derivative/Fund, VND), `get_household_performance` (TWR + CAGR gộp mọi danh mục của người gọi), `get_bank_rates` (lãi suất cao nhất theo kỳ hạn, công khai).** Additive — REST `/ai/agent/*` unchanged; MCP replaces the markdown `/doc` with `tools/list` discovery. |
| CompanyDossiers | `/api/v1/company-dossiers` | **Hồ sơ công ty (2026-08-10, ADR-0011)** — JWT. `GET` list, `GET /{symbol}`, `PUT /{symbol}` upsert (luôn `ByAgent=false`), `POST /{symbol}/confirm` (chỉ đường duy nhất đặt `ConfirmedAt`), `GET /{symbol}/gate-status` (pre-flight check trước khi tạo plan; `quantity`/`entryPrice`/`accountBalance` **bắt buộc**, thiếu → 400 — thiếu 1 trong 3 mà đoán bằng 0 sẽ chấm nhầm bậc so với `POST /trade-plans` thật). |
| InternalJobs | `/internal/jobs` | **Cloud Scheduler triggers (ADR-0001, 2026-04-26)**: POST `/snapshot` (TakeAllSnapshotsAsync) + POST `/prices` (PriceSnapshotJobService — fetch prices, refresh indices, check stop-loss/target) + POST `/exchange-rate` (RefreshRatesAsync) + POST `/scenario-eval` (EvaluateAllAsync) + POST `/daily-flow` (`IDailyFlowWarmup.RunAsync`, làm mới kho dòng tiền, ADR-0023; chạy sau 15:30 giờ Việt Nam, hạn 120s, quá hạn trả 200 với ghi chú `timed-out`; không có job lịch riêng (free tier 3 job), job giá chạy tới 17:45 giờ Việt Nam). Auth: `[Authorize(Scheme=GcpOidc, Policy=GcpScheduler)]` — Google-issued OIDC ID token, email_verified=true, email ∈ `Jobs:AllowedSchedulerSAs` allowlist. Idempotent. |

## Health Endpoints (Minimal API, unauthenticated)

| Route | Checks | Response fields |
|-------|--------|-----------------|
| `/health` | Mongo ping | `status`, `db`, `version`, `timestamp` (503 on db failure) |
| `/health/live` | Process alive only | `status`, `version`, `timestamp` |
| `/health/ready` | Mongo ping | `status`, `version`, `timestamp` (503 on db failure) |

`version` is read from `APP_VERSION` env (fallback `"dev"` when unset or empty). CI/CD bakes the short git SHA into the image via `APP_VERSION` build-arg → `curl /health` after deploy confirms which commit is running.

## External Integrations

| Provider | Base URL | Purpose | Cache TTL |
|----------|---------|---------|-----------|
| 24hmoney | `api-finance-t19.24hmoney.vn` | Real-time prices, history, company list, comprehensive stock data | 15s prices, 30min companies |
| 24hmoney gold | `24hmoney.vn/gia-vang` (HTML page) | Gold prices (Miếng + Nhẫn, 4 brand) — no JSON API, SSR HTML scrape with AngleSharp. Env var: `GoldPriceProvider__PageUrl` | 5min fresh + 6h stale fallback |
| 24hmoney bank rates | `24hmoney.vn/lai-suat-gui-ngan-hang` (HTML page) | Top VN bank savings rates by term. Env var: `BankRateProvider__PageUrl` | 6h fresh + 24h stale fallback |
| TCBS | `apipubaws.tcbs.com.vn` | Fundamentals (P/E, ROE, EPS) | 5min |
| Anthropic | `api.anthropic.com` | Claude AI streaming | None |
| Google | `generativelanguage.googleapis.com` | Gemini AI streaming | None |

## Frontend Architecture

- **Standalone components** with inline templates (`template: \`...\``)
- **Template-driven forms** with ngModel (not reactive forms)
- **Tailwind CSS** for styling
- **Services** in `core/services/` call backend API via HttpClient
- **AiChatPanel** shared component used on multiple pages with different use cases
- **PwaInstallBannerComponent** — install prompt + update notification banner
- **PwaService** (`core/services/pwa.service.ts`) — install prompt management, SW update detection
- **Key directives:** `appUppercase` (symbol input), `appNumMask` (number formatting)
- **Key pipes:** `VndCurrencyPipe` (format tiền VND)
- **Header nav "Quản lý" group** includes: ..., "Khóa API" → `/api-keys`

## PWA

- **Service Worker:** `@angular/service-worker` (ngsw), enabled in production + staging builds
- **Manifest:** `frontend/src/manifest.webmanifest` — display: standalone, theme: #2563eb
- **Icons:** `frontend/src/assets/icons/` — SVG icons 72→512px
- **Caching strategy:** App shell prefetch; API data groups with freshness/performance strategies
- **ngsw-config:** `frontend/ngsw-config.json`

## Database

- **MongoDB** (Atlas cloud in production)
- Repositories use generic `IRepository<T>` base with entity-specific extensions
- **Indexes:** Compound indexes on (portfolioId + symbol), (userId + date), unique constraints on snapshots; `api_keys` collection: unique index on `KeyHash` + index on `UserId`; `market_closures`: unique index đặt tên `ux_user_date` trên `(UserId, Date)` — tên index là thứ `TryAddAsync` dùng để phân biệt trùng, không chỉ dựa vào category DuplicateKey
- **Soft delete** pattern: `IsDeleted` flag, filtered in queries

## Testing

- **Backend:** xUnit + FluentAssertions + Moq (1846 tests: Domain 800, Application 438, Infrastructure 389, Api 219)
- **Frontend:** Karma + Jasmine (316 tests)
- Run `dotnet test` before commit

### MintStableJwt — AI verify-before-merge tool

`tests/InvestmentApp.Infrastructure.Tests/Tools/MintStableJwtTests.cs` is a self-executing xUnit test that mints a 30-day JWT for a hardcoded allowlisted test email (`investmate.support@gmail.com`). Used by AI to verify user-data-dependent flows on dev + prod when Google login blocks the AI browser.

- Allowlist is hardcoded in `StableJwtMint.ALLOWED_EMAILS` — adding emails requires a PR.
- Test 3 silently passes if `MINT_*` env vars are unset → CI-safe.
- Run: `MINT_EMAIL=... MINT_MONGO_CONN=... MINT_MONGO_DB=... MINT_JWT_KEY=... MINT_JWT_ISSUER=... MINT_JWT_AUDIENCE=... dotnet test --filter "FullyQualifiedName~MintStableJwt" --logger "console;verbosity=detailed"`
- One-time prereq: login Google with the test email once on each environment to seed the user record.

## Admin Area (Debug Tooling)

Feature B1 (2026-04-21) + Phase 2 users overview (2026-04-22) — cho phép admin debug data của user cụ thể bằng cách xem UI như user đó, và xem toàn bộ user + activity stats.

### Layout

`/admin` → `AdminLayoutComponent` với left sidebar + `<router-outlet>`. Menu mục hiện có:
- **Tổng quan user** (`users/overview`, default) — bảng paginated toàn bộ user + stats.
- **Tìm & Impersonate** (`users/search`) — search email để impersonate (Phase 1 flow).

Mở rộng: thêm feature admin mới = thêm 1 entry vào `menu[]` + thêm child route. Guard `AdminGuard` áp ở level parent route.

### Users Overview

- Endpoint: `GET /api/v1/admin/users/overview?page=&pageSize=` (default page=1, pageSize=20, max 200).
- Handler: `GetUsersOverviewQueryHandler` verify role=Admin → `IUserRepository.GetPagedAsync` sort CreatedAt desc → batch lookup portfolios theo userIds → batch stats trades theo portfolioIds → per-user lookup `ImpersonationAudit.GetLatestStartedAtByTargetAsync`.
- DTO trả về: `{ id, email, name, role, createdAt, lastLoginAt, portfolioCount, tradeCount, lastTradeAt, lastImpersonatedAt }`.
- `User.LastLoginAt` được cập nhật trong `AuthController.GoogleCallback` (cả new user + existing) qua `User.RecordLogin()`. Không cập nhật khi refresh token hay impersonate.

### Impersonation flow

Feature B1 (2026-04-21) — cho phép admin debug data của user cụ thể bằng cách xem UI như user đó.

**Flow:**
1. Admin đăng nhập bình thường (Google OAuth → JWT chứa `role=Admin`, set qua `Admin:AllowEmails` config).
2. Gọi `POST /api/v1/admin/impersonate { targetUserId, reason }` → nhận JWT impersonate (TTL 1h) với claims: `sub=targetId`, `actor=adminId`, `impersonation_id`, `amr=impersonate`.
3. FE lưu admin token ở `localStorage.admin_auth_token`, set impersonate token vào `auth_token`, reload. Banner đỏ hiển thị.
4. Mọi request qua `ImpersonationValidationMiddleware`:
   - Validate `impersonation_id` chưa bị revoke (Mongo lookup). Nếu revoked → 401 + header `X-Impersonation-Revoked: true`.
   - Block POST/PUT/DELETE/PATCH (403 + `MUTATION_BLOCKED_DURING_IMPERSONATION`) trừ khi `Admin:AllowImpersonateMutations=true` hoặc path là `/admin/impersonate/stop`.
   - Set header `X-Impersonating: true`.
5. Stop: `POST /api/v1/admin/impersonate/stop` (gọi bằng impersonate token) → set `IsRevoked=true` trên `ImpersonationAudit`.
6. FE interceptor `impersonation-revoked.interceptor.ts` tự động catch 401 + revoked header → khôi phục admin token.

**Key files:**
- `Authorization/RequireAdminAttribute.cs` — chặn non-admin + chặn token impersonate start impersonation lồng
- `Middleware/ImpersonationValidationMiddleware.cs` — validate + mutation-block, đặt giữa `UseAuthentication` và `UseAuthorization`
- `Infrastructure/Services/AdminBootstrapHostedService.cs` — promote user từ `Admin:AllowEmails` khi startup (idempotent)
- `frontend/src/app/core/services/impersonation.service.ts` — start/stop, backup `auth_token` sang `admin_auth_token`
- `frontend/src/app/features/mood-journal/` (2026-11-28, item 10 PR2): route lazy `/mood-journal` (menu ĐÁNH GIÁ), `MoodJournalComponent` + `mood-journal-model.ts` (hàm thuần: ô theo ngày, đếm, danh sách ngày cảm xúc, nhãn); `MoodService.getHistory`; `PatienceHeroComponent` có link "xem lịch sử" và nhãn "(từ agent)".
- `Api/Mcp/MoodTools.cs` + `Application/Mood/Queries/GetMoodHistory` (2026-11-28, item 10 PR1, phụ lục ADR-0013): `get_mood_history` (chỉ đọc) và `set_today_mood` (ghi, `Destructive = false` tường minh, nguồn `mcp`); `GET /api/v1/mood/history`; `ITradeRepository.GetByPortfolioIdsAndDateRangeAsync` (lệnh của nhiều danh mục trong một truy vấn), `IMoodCheckInRepository.GetByUserAndDateRangeAsync`; `MoodCheckIn.Changes[]`.
- `Application/Lessons/*` + `Infrastructure/Lessons/LessonCatalog.cs` + `Infrastructure/Lessons/lessons.vi.json` + `Infrastructure/Repositories/LessonProgressRepository.cs` + `Api/Controllers/LessonsController.cs` + `Api/Mcp/LessonTools.cs` (2026-12-05, FIFO #29 PR-1, ADR-0030): bài học (danh mục JSON nhúng, singleton `ILessonCatalog`, không seed vào Mongo), `GET /api/v1/lessons`, `POST /api/v1/lessons/{id}/complete`, MCP `get_learning_progress` (chỉ đọc); collection `lesson_progress` (upsert `$setOnInsert` + `$inc`), chuỗi ngày `LessonStreak` theo ngày VN tính khi đọc; `Seed/EmbeddedJson.cs` (bộ đọc tài nguyên nhúng dùng chung với `SeedDataService`).
- `core/services/lesson.service.ts` + `features/help/lesson-player.component.ts` + mục "Bài học" trong `features/help/help.component.ts` + route `help/lessons/:lessonId` (2026-12-06, FIFO #29 PR-2): giao diện người học; `LessonService` gọi hai endpoint trên; bước "try" dùng `TourService`/`TOURS` (không có thì chỉ hiện liên kết).
- `frontend/src/app/features/dashboard/dashboard.component.ts` (2026-11-28, Home PR3): template chia ba `<section data-test="zone-today|zone-assets|zone-watch">`; bộ chọn khung thời gian nằm trong `investment-hero`; `assets-row` = hero + `app-networth-summary` (`min-[1280px]:grid-cols-2`); thẻ Lãi kép gập bằng `showCompound` (mặc định false). Spec `dashboard.zones.spec.ts` dựng cả component với widget con giả.
- `frontend/src/app/shared/components/move-stop-loss-modal/` — modal dời SL dùng chung cho trang Kế hoạch, Decision Queue và trang Quản lý rủi ro; gate "nới SL bắt buộc lý do" nằm ở đây nên cả ba mặt cùng một luật (ADR-0017)
- `frontend/src/app/shared/components/indicator-chart/` — biểu đồ nến + các tầng chỉ báo xếp dọc (lightweight-charts v4, mỗi tầng một chart; đồng bộ trục thời gian và crosshair). Nhận `dates`, `candles`, `GroupLayers`; trang Tra cứu giá dùng qua `shared/indicators/ta-group-layers.ts` (hàm thuần ánh xạ nhóm sang lớp vẽ). **Chú giải (2026-11-24):** mỗi tầng có dòng chú giải dựng bằng DOM (ô màu, tên kèm tham số, giá trị tô màu đường, hàng OHLC ở tầng giá, danh sách đường ngang dưới biểu đồ, vạch tham chiếu `guides: { value, label }[]`); chú giải xuống dòng thì canvas co lại để tổng ≤ 500px. `shared/indicators/indicator-guides.ts` (mới): `INDICATOR_GUIDES` (hướng dẫn từng chỉ báo của 6 nhóm) và `readNow` (đọc phiên cuối thành câu), hiển thị ở khối "Cách đọc" dưới khối biểu đồ dính. `features/help` đọc query `?topic=` để mở thẳng một chủ đề
- **Toàn màn hình (2026-12-06, FIFO #33):** `shared/components/chart-fullscreen/` — vỏ chiếu nội dung (khe `[chartToolbar]` + mặc định) đổi lớp CSS thành lớp phủ z-[60], không di chuyển DOM; `chartHeight()` (signal) nối vào `[totalHeight]` của `indicator-chart`; `TourService.isActive` để Esc nhường cho tour. Trang Thị trường bỏ lớp `ta-chart-sticky` khi đang mở (khối dính z-40 sẽ nhốt lớp phủ dưới header z-50).
- **Đường so sánh trên biểu đồ chỉ báo (2026-12-06, FIFO #30 PR-B):** `app-indicator-chart` có input `compareLine` (`{ label, stockLabel?, points: {time, value}[] }`, giá trị gốc, không phải %). Có điểm khớp ngày thì tầng giá đổi sang `PriceScaleMode.Percentage` (một trục, mã và đường so sánh cùng là % từ phiên đầu khung nhìn), thêm đường màu trung tính `compare` (`indicator-chart.theme.ts`, AA hai giao diện), ẩn MA/EMA và vạch giá kế hoạch/giao dịch, giữ marker thời gian, chú giải ghi % cho cả hai (mốc = phiên đầu khung nhìn, cập nhật khi kéo/zoom). `compare-line.ts`: `alignCompare` (xếp điểm theo ngày, không khớp thì coi như không so sánh), `relativeStrength` (giá mã ÷ đường so sánh, chuẩn hoá 100 ở phiên đầu có cả hai; tầng "Sức mạnh tương đối" dựng qua `layers.panes`), `formatPercent`. Đã nối vào trang Dòng thời gian mã (PR-B nối): nút "So với VN-Index" (khoá URL `cmp=1`, `timeline-url-state.ts`), `features/symbol-timeline/market-compare.ts` (`buildCompareLine` cắt chuỗi `GET market/stock/VNINDEX/analysis/series` đã quy đổi điểm ở backend theo khung nhìn, `withRelativeStrengthPane` thêm tầng "Sức mạnh tương đối"), thẻ `market-compare-card.component.ts` ("So với thị trường", dữ liệu từ `core/services/vs-market.service.ts` gọi `GET market/{symbol}/vs-market`; đứng ngoài `MarketDataService` để các spec cũ của trang không phải đổi). Chuỗi VN-Index chỉ tải khi bật so sánh, một lần mỗi lần mở trang; không có nút và thẻ khi mã đang xem là chính VN-Index.
- **Chỉ báo theo nhóm dùng chung hai trang (2026-11-28, WS3):** `shared/components/indicator-group-bar/` (thanh chip 6 nhóm, `TA_GROUPS`), mỗi chip có nút sao riêng (`shared/indicators/ta-group-stars.ts`, khoá `ta-group-stars`), `shared/components/indicator-guide/` (khối "📖 Cách đọc", nhớ mở/thu gọn bằng localStorage `ta-guide-open`), `shared/components/series-adjusted-notes/` (ghi chú chưa điều chỉnh và dữ liệu điều chỉnh cũ), `shared/indicators/` (`ta-group-layers`, `indicator-guides`, `adjusted-age`, `slice-series`: cắt chuỗi theo khoảng sau khi tính trên chuỗi dài hơn). `app-indicator-chart` nhận thêm `markers` (`IndicatorChartMarker`: mốc đặt lên chuỗi giá, ngày không có phiên thì gắn vào phiên trước, tooltip bằng textContent; logic ở `chart-markers.ts`) và cột có màu riêng từng điểm (`LineLayer.colors`). Trang Dòng thời gian mã (`features/symbol-timeline`) dùng chính biểu đồ này, không còn tự vẽ bằng `createChart`: nến thật, 6 nhóm chỉ báo, mốc T/J/E/A/H dựng ở `timeline-markers.ts`, tầng cảm xúc nhật ký. Endpoint `analysis` và `analysis/series` nhận `months` (3 đến 36, mặc định 12): backend luôn tính chỉ báo trên lịch sử cố định 36 tháng (`IndicatorHistoryMonths`) nên EMA 200 phiên cuối giống nhau ở mọi khoảng và mọi trang; `months` chỉ giới hạn mốc S/R/Fibonacci và số nến của chuỗi. Trang xin chuỗi 36 tháng một lần cho mỗi mã rồi cắt theo khoảng, phân tích dùng cửa sổ mặc định. Ngày của mốc tính theo giờ Việt Nam (`shared/indicators/vn-date.ts`).
- `frontend/src/app/features/symbol-timeline/thesis-card.component.ts` — **Thẻ Luận điểm (2026-11-28, item 3 PR3):** standalone, input `symbol`; thu gọn mặc định, gọi `CompanyDossierService.get` một lần ở lần mở đầu (404 = chưa có hồ sơ); đặt cạnh `timeline-chart-card` trong `timeline-chart-row` (`min-[1025px]:flex-row`).
- `frontend/src/app/features/market-data/vn-index-panel/vn-index-panel.component.ts` + `shared/market/index-symbol.ts` + `shared/charts/sparkline.ts` — **VN-Index như một mã (2026-12-06, FIFO #30 PR-C):** `VnIndexPanelComponent` (standalone, tự gọi `MarketDataService.getVnIndexOverview()` và `getTechnicalSeries('VNINDEX', 4)`, gắn ở đầu `market-data`); `isIndexSymbol`/`INDEX_SYMBOL`/`INDEX_EVENTS_NOTE` dùng ở `SymbolTimelineComponent` (getter `isIndex` ẩn nhật ký, hồ sơ, luận điểm, định giá, kịch bản cho VNINDEX); `sparklinePoints` là hàm thuần dựng toạ độ `<polyline>`.
- `frontend/src/app/features/symbol-timeline/timeline-url-state.ts` — **Trạng thái Dòng thời gian trên URL (2026-11-28, item 3 PR1):** `parseTimelineQuery`/`buildTimelineQuery` (hàm thuần) cho ba khoá `range`, `grp`, `focus`; `SymbolTimelineComponent` đọc qua `queryParamMap` (lần phát đầu áp dụng trạng thái ban đầu + tải dữ liệu, các lần sau chỉ áp dụng khoá đổi; lần phát lại do chính trang ghi là no-op), ghi bằng `queryParamsHandling: 'merge'` + `replaceUrl: true`, không đụng `symbol`/`tradeId`. Trang `company-dossier-detail` có nút sang `/symbol-timeline/:symbol`.
- **Biểu đồ cơ bản của công ty (2026-11-28, item 6 PR2):** `frontend/src/app/shared/charts/` — SVG/HTML tự vẽ, KHÔNG thêm thư viện: `chart-frame` (tiêu đề, nút "Xem bảng", câu "Chưa có dữ liệu", khung cuộn ngang riêng), `chart-tip` (tooltip dùng chung, hover + bàn phím, chuỗi chỉ hiển thị dạng văn bản), `chart-format` (số VN gọn: "1.234 tỷ", "12,3 nghìn tỷ", %), `trend-arrow` (▲/▼/▬ + % do server tính), `quarter-bars` (cột ghép quý này / cùng quý năm trước + biên ròng + chế độ Năm), `plan-bars`, `dividend-timeline`, `peer-bars`, `share-bar` (thanh 100%), `range-bar`. Màu qua biến `--viz-*` trong `src/styles/charts.css` (sáng/tối, kiểm bằng validate_palette.js), nên đổi chế độ là đổi màu ngay. `FundamentalsPanelComponent` chỉ HIỂN THỊ khối `trend` của server, không tự tính so sánh.
- `frontend/src/app/core/services/tour.service.ts` + `shared/tour/` (`tour-config.ts` `TOURS`, `tour-anchors.ts` `TOUR_ANCHORS`, `tour-button.component.ts`) + `src/styles/tour.css` — **Tour hướng dẫn từng trang (FIFO #28, 2026-12-05, ADR-0029):** driver.js 1.14.0 ghim đúng phiên bản, chỉ `TourService` (token `TOUR_DRIVER`) import nó; CSS thư viện trong `angular.json` `styles`, luật tối ở cuối `dark-theme.css`. Mỏ neo gắn bằng `[attr.data-tour]` từ hằng số; `tour-config.spec` đọc mã nguồn trang (glob `assets` của target `test` phục vụ ở `/tour-sources`, không có trong build) và đỏ khi mỏ neo mất. Mở CHỈ từ nút `<app-tour-button>`. Tour thứ năm `symbol-timeline` (FIFO #30 PR-D) ở route có tham số `symbol-timeline/:symbol`; bài học `ma-va-thi-truong` trong `lessons.vi.json` trỏ vào nó, và `LessonCatalogTests` khớp route của bước "try" với route có tham số.
- `frontend/src/app/core/services/theme.service.ts` + `shared/components/theme-toggle/` + `src/styles/dark-theme.css` — **Chế độ tối mặc định (2026-11-28, v2.111.0):** `ThemeService` (signal `theme`, localStorage `imv2.theme`, mặc định tối khi thiếu/hỏng/bị chặn storage) đặt class `dark` trên `<html>`; script trong `index.html` đặt class trước khi Angular chạy (không nháy sáng). `dark-theme.css` là lớp giao diện toàn cục dưới `html.dark` (biến `--dm-*`, ánh xạ tiện ích Tailwind sáng, ô nhập, lớp `@apply`, trang Hướng dẫn; class trơn dùng `:where()` để `hover:`/`focus:` vẫn thắng). Test: `theme.service.spec`, `theme-preboot.spec` (chạy script thật trong `index.html`), `dark-theme-contrast.spec` (đọc CSS, WCAG AA), `dark-theme-applied.spec` (màu tính toán thật). Biểu đồ: `indicator-chart.theme.ts` (lightweight-charts, dựng lại khi đổi chế độ, đường quá tối được làm sáng bằng `ensureContrastOnDark`) và `shared/theme/chartjs-theme.ts` (Chart.js ở Phân tích và Replay).
- `Domain/Entities/CompanyDossier.DescribeAtTrade` + `DossierAtTrade` (2026-11-28, item 3 PR2): huy hiệu "hồ sơ lúc đó" của một giao dịch từ `ConfirmedAt`/`ReviewedAt` hiện tại (không lưu lịch sử ký); `GetSymbolTimelineQueryHandler` gắn vào mỗi mục `trade` (`dossierAtTrade`), `frontend/.../symbol-timeline/dossier-at-trade.ts` chỉ hiển thị.
- `frontend/src/app/shared/components/impersonation-banner/` — sticky red banner top

**Config (`appsettings.json`):**
```json
"Admin": {
  "AllowEmails": "admin@example.com,other-admin@example.com",
  "AllowImpersonateMutations": false
}
```
CSV string (not array) — 1 env var đủ: `Admin__AllowEmails="a@x.com,b@x.com"`, `Admin__AllowImpersonateMutations=true`.

## Personal Finance (Tier 3)

Feature cross-cutting tổng quan tài sản + nguyên tắc tài chính + crawler giá vàng. Shipped 2026-04-22 qua 6 PR (77, 78, 79/80, 81, 82, this).

**Flow:**
1. User thiết lập profile với `MonthlyExpense` → backend tạo `FinancialProfile` với 4 default accounts (Securities/Savings/Emergency/IdleCash) + `FinancialRules` defaults (6 tháng dự phòng / cap đầu tư 50% / sàn tiết kiệm 30%).
2. User thêm Gold account qua form FE: chọn brand + type + quantity (lượng) → FE fetch `GET /personal-finance/gold-prices` → hiển thị live price + Balance auto-calc preview.
3. Backend `UpsertFinancialAccountCommand` detect 3 Gold fields set → gọi `IGoldPriceProvider.GetPriceAsync(brand, type)` → `Balance = quantity × BuyPrice` (giá tiệm mua vào = giá user bán được). Provider null → throw 400 (không silent fallback).
4. `GET /summary` aggregate securities value từ tất cả portfolios của user qua `IPnLService` → tính health score 0-100 với 3 rules:
   - **Emergency**: `emergencyTotal ≥ monthlyExpense × EmergencyFundMonths` (trừ tối đa 40)
   - **Investment cap**: `(securitiesValue + goldTotal) ≤ totalAssets × MaxInvestmentPercent%` (trừ tối đa 30)
   - **Savings floor**: `savingsTotal ≥ totalAssets × MinSavingsPercent%` (trừ tối đa 30)
   - **High-interest consumer debt**: `-20` cứng (binary) nếu có `CreditCard`/`PersonalLoan` với `InterestRate > 20%/năm` (strict)
   - Rules 1-3 tỷ lệ thuận với vi phạm so với **target của rule**. Rule 4 binary.
5. FE dashboard widget + trang `/personal-finance` hiển thị breakdown + **Net Worth card** + health bar + rule checks pass/fail + **high-interest debt banner** + debts section.

**Key files:**
- `src/InvestmentApp.Domain/Entities/FinancialProfile.cs` — aggregate, + `FinancialAccount` + `Debt` + `FinancialRules` + 4 enums (`FinancialAccountType`, `GoldBrand`, `GoldType`, `DebtType`)
- `src/InvestmentApp.Application/PersonalFinance/` — 5 commands (UpsertProfile, Upsert/RemoveAccount, **Upsert/RemoveDebt**), 3 queries, DTOs, `PersonalFinanceMapper`
- `src/InvestmentApp.Application/Common/Interfaces/IGoldPriceProvider.cs` — provider contract
- `src/InvestmentApp.Infrastructure/Services/Hmoney/HmoneyGoldPriceProvider.cs` — HTML scrape impl
- `src/InvestmentApp.Infrastructure/Repositories/FinancialProfileRepository.cs` — Mongo repo, unique index UserId
- `src/InvestmentApp.Api/Controllers/PersonalFinanceController.cs` — **8 endpoints** (2 debts + 6 existing)
- `frontend/src/app/core/services/personal-finance.service.ts` — HTTP client + TS DTOs + label helpers (incl. `DebtType`)
- `frontend/src/app/features/personal-finance/personal-finance.component.ts` — standalone page với Gold form + **Debts section với click-to-edit + ESC close + Net Worth card**

**Config (`appsettings.json`):**
```json
"GoldPriceProvider": {
  "PageUrl": "{GoldPriceProvider__PageUrl}",
  "TimeoutSeconds": 30,
  "CacheTtlMinutes": 5
}
```
Placeholder `{GoldPriceProvider__PageUrl}` — env var bắt buộc set trước deploy: `GoldPriceProvider__PageUrl=https://24hmoney.vn/gia-vang`. Nếu không set, provider sẽ DNS-fail khi serve request đầu tiên (`appsettings.Development.json` có URL thật, gitignored).

**Key quirks (documented for future maintenance):**
- 24hmoney page label nói "Đơn vị: triệu VNĐ/lượng" nhưng HTML values là **full VND** (167,200,000) — không scale ×1000 như giá CP. Fixture test `PricesAreFullVND_NotScaledBy1000` lock behavior.
- `AngleSharp.Configuration` bị shadow bởi project's `InvestmentApp.Infrastructure.Configuration` namespace → phải fully qualify `AngleSharp.Configuration.Default`.
- Mongo index creation trong repository constructor catch narrow 2 codes (85/86) only — các exception khác (permissions, network) re-throw để không silent mask bug.

## Thesis-driven Plan Discipline (Vin-discipline)

Feature shipped 2026-04-23 (2 commits trên `fix/post-trade-review-tradeid-wiring`: d7a4bda domain/application/API/migration + 8fd0e8b discipline widget backend). Triết lý Vinpearl Air 2020 — dám dừng khi thesis bị phá vỡ. Chi tiết kế hoạch: [`docs/plans/plan-creation-vin-discipline.md`](plans/plan-creation-vin-discipline.md).

**Key files:**

- `src/InvestmentApp.Domain/Entities/TradePlan.cs` — rename `Reason` → `Thesis`; thêm `InvalidationCriteria`/`ExpectedReviewDate`/`LegacyExempt`; methods `SetThesis`/`SetInvalidationCriteria`/`SetExpectedReviewDate`/`AbortWithThesisInvalidation`; private `EnsureDisciplineGate()` fold vào `MarkReady()` + `MarkInProgress()`; `Restore()` clear `IsTriggered` flags.
- `src/InvestmentApp.Domain/Entities/InvalidationRule.cs` — value object + enum `InvalidationTrigger` (5 loại).
- `src/InvestmentApp.Domain/Events/TradePlanThesisInvalidatedEvent.cs` — domain event.
- `src/InvestmentApp.Application/TradePlans/Commands/AbortTradePlan/AbortTradePlanCommand.cs` — command + handler + `AbortTradePlanResult`.
- `src/InvestmentApp.Application/TradePlans/Commands/CreateTradePlan/*` + `UpdateTradePlan/*` — thêm `Thesis`/`InvalidationCriteria`/`ExpectedReviewDate`; giữ `Reason` deprecation shim 1 release.
- `src/InvestmentApp.Application/Discipline/Queries/GetDisciplineScoreQuery.cs` + DTOs (`DisciplineScoreDto`, `DisciplineComponents`, `DisciplinePrimitives`, `StopHonorRateDto`, `DisciplineSampleSize`).
- `src/InvestmentApp.Application/Discipline/Services/IDisciplineScoreCalculator.cs` — interface.
- `src/InvestmentApp.Infrastructure/Services/DisciplineScoreCalculator.cs` — implementation (hybrid formula + cache).
- `src/InvestmentApp.Api/Controllers/TradePlansController.cs` — endpoint `POST /api/v1/trade-plans/{id}/abort`.
- `src/InvestmentApp.Api/Controllers/DisciplineController.cs` — `GET /api/v1/me/discipline-score?days=90`.
- `src/InvestmentApp.Api/Program.cs` — DI registration (`IDisciplineScoreCalculator` + `IMemoryCache`).

**Migration:**

- `scripts/migrations/2026-04-23-tradeplan-thesis-rename.mongo.js` — **migration-first deploy gate**. Step 1: `$rename reason → thesis` + init `invalidationCriteria: []` + `expectedReviewDate: null` + `legacyExempt: true` cho mọi doc chưa migrated (filter `legacyExempt: { $exists: false }`). Step 2 idempotent: fill placeholder text cho `thesis: ""` rỗng. **Không dùng BsonElement alias** (MongoDB driver 3.6.0 chỉ hỗ trợ 1 key per property) — code mới deploy sau migration, nếu deploy trước sẽ silent data loss.

**Size-based discipline gate:** `Quantity × EntryPrice ≥ 5% AccountBalance` → bắt buộc `Thesis ≥ 30 chars` + ≥ 1 invalidation rule với `Detail ≥ 20 chars`; else `Thesis ≥ 15 chars`, rule optional. Object fact (không cheatable self-attestation như AllocationBucket).

**Tập trung ngành — chỉ hiển thị, không chặn (ADR-0012, 2026-08-10):** `RiskProfile.MaxSectorExposurePercent` (mặc định 40%) trước đây là **luật chết**: `RiskCalculationService` tra ngành qua `IFundamentalDataProvider`, mà interface đó được đăng ký là `NoOpFundamentalDataProvider` (`Program.cs` — dòng TCBS thật bị comment) nên luôn trả `null`; mọi vị thế rơi vào rổ "Không xác định" và rổ đó hardcode `IsOverweight = false`. Nay ngành đọc qua `IComprehensiveStockDataProvider` (`.Company.Industry`, 24hmoney `GroupName`, cache 5 phút) — provider này **đã** được đăng ký và **đã** được inject sẵn vào service, nên không cần chạm DI. Rổ "Không xác định" cũng được so hạn mức.

- `GET /api/v1/risk/portfolio/{portfolioId}/sector-exposure?symbol=&addValue=` → `SectorExposureForPlan { Symbol, Sector?, CurrentPercent?, ProjectedPercent?, LimitPercent, SameSectorSymbols[] }`. `symbol` và `addValue` **bắt buộc**. Query handler kiểm quyền sở hữu portfolio rồi gọi `IRiskCalculationService.GetSectorExposureForPlanAsync` — phép tính đặt ở service, **không** ở handler, để công thức `totalValue` chỉ tồn tại một chỗ.
- **Hai bất biến dễ phá:** (1) `ProjectedPercent = (sectorValue + addValue) / totalValue` — mẫu số **không** cộng `addValue`, vì `totalValue = Math.Max(giá trị vị thế + tiền mặt, giá trị vị thế)` đã gồm tiền mặt nên mua bằng tiền trong danh mục không làm tổng đổi. (2) Không tra được ngành hoặc `totalValue ≤ 0` ⇒ trả **`null`**, UI hiện "n/a" — không trả `0`, vì `0%` nghĩa là "chưa giữ gì ngành này".
- Dùng chung một chỗ: `ComputeTotalValue(...)` và `ResolveIndustryAsync(...)` trong `RiskCalculationService`, cả đường optimization lẫn đường sector-for-plan đều gọi.
- FE: `RiskService.getSectorExposureForPlan`, hiện một dòng trong **đúng** khối cảnh báo kiểm-trước của `trade-plan.component.ts` (cùng `forkJoin` với `gate-status`, cùng debounce 500ms). Khung màu trung tính có chủ đích — khối vàng/đỏ ở trên là cảnh báo chặn, khối này không phải và **không disable nút nào**.
- `IFundamentalDataProvider` sau thay đổi này không còn được `RiskCalculationService` dùng tới nhưng vẫn nằm trong constructor (bỏ ra là sửa chữ ký + 5 harness test, cố ý để lại).

**Trần khối lượng theo ngân sách biến động (ADR-0014, 2026-08-12):** ràng buộc đầu tiên nhìn vào **quan hệ** giữa mã sắp mua và vị thế đang giữ, không chỉ quy mô từng mã.

- `GET /api/v1/risk/portfolio/{portfolioId}/volatility-sizing?symbol=&entryPrice=&quantity=` → `VolatilitySizingResult`. Cả ba tham số **bắt buộc** và đều nullable ở chữ ký: kiểu không-nullable bind giá trị thiếu thành 0 trong im lặng, mà `quantity = 0` cho "biến động sau lệnh" bằng đúng biến động hiện tại.
- MCP tool `get_volatility_sizing` (ReadOnly) — agent lập được kế hoạch qua `TradePlanTools` nên phải đọc được cùng lan can, nếu không luật chỉ tồn tại trên đường người bấm.
- `VolatilityBudgetCalculator` (`Application/Common/`) — tĩnh, thuần, không I/O. Toàn bộ toán, kiểm thử bằng mảng số không cần Moq.
- **Chỉ nhân, không nghịch đảo Σ.** σ_p = √(wᵀΣw) là phép nhân; toàn bộ tai tiếng "error maximizer" của Markowitz nằm ở Σ⁻¹. Với trần cứng 65 quan sát, Σ đủ ổn định để nhân nhưng quá mỏng để nghịch đảo. Danh mục hiện tại được gộp thành **một tài sản tổng hợp** (chuỗi lợi suất có trọng số), nên bài toán trần rút về hai tài sản và có nghiệm đóng.
- **Bốn bất biến dễ phá:**
  1. Mọi chuỗi lợi suất mang theo **ngày** và ghép theo ngày (`AlignByDate`), không theo vị trí. Ghép theo đuôi cùng độ dài là sai ngay ở ca thường gặp nhất — chính bộ lọc lợi suất bất thường bỏ quan sát ở GIỮA chuỗi, nên mọi cặp trước điểm đó lệch một phiên.
  2. `ObservationCount` là số cặp ghép được thật (`AlignedObservationCount`), không phải `Math.Min` hai độ dài — hai chuỗi cùng số phiên vẫn có thể lệch tập ngày.
  3. `MarginalRiskContributionPercent` nhận hiệp phương sai và phương sai **cùng đơn vị lợi suất phiên bình phương**, không nhận con số %/năm.
  4. `MaxQuantityWithinBudget = null` + `IsUnconstrainedByVolatility = true` nghĩa là *không bị ràng buộc*; `null` + `false` nghĩa là *không tính được*. Gộp hai ca là biến "không biết" thành "thoải mái".
- **Lấy vị thế qua `PositionBuilder`** (ADR-0010), không qua `GetPortfolioRiskSummaryAsync` — đường đó tra beta từng mã, mỗi lần 9 request HTTP, không dùng được ở nhịp debounce 500ms. Trọng số dùng giá đóng cửa cuối của chính chuỗi vừa lấy, không thêm lần gọi giá nào.
- **Lịch sử ngày của `GetHistoricalPricesAsync` (2026-11-28)** đi qua UDF TradingView (nến thật, đã điều chỉnh) với dự phòng graph; cờ `adjusted` và ngày `adjustedAsOf` (nến cuối của chuỗi đã điều chỉnh đang phục vụ, đóng dấu lên mọi nến ở provider) đi tới `TechnicalAnalysisResult`, `TechnicalSeriesResult`, `StockPriceHistoryDto`, MCP và FE. `GetStockPriceHistoryQuery` ưu tiên nguồn đã điều chỉnh, rồi kho `stock_prices` (nến thật, chưa điều chỉnh), rồi chuỗi dự phòng.
- **`IMarketDataProvider.GetDailyHistoryAsync`** là đường riêng gọi thẳng `type=3` (**vẫn nguồn cũ**: nó ghi lịch sử vào kho `stock_prices` qua `VolatilityBudgetService.BackfillAsync`, nên đổi sang chuỗi đã điều chỉnh sẽ trộn giá điều chỉnh vào kho giá thô — cần quyết định riêng). Ánh xạ `days → type` của `GetHistoricalPricesAsync` sai một bậc (yêu cầu 90 ngày nhận về thanh 3 ngày); **không sửa** trong phạm vi này vì nó phục vụ biểu đồ hiển thị — nợ kỹ thuật ghi riêng trong ADR-0014.
- **`create_trade_plan` (MCP) tự gọi truy vấn trần và nối cảnh báo vào chuỗi trả về** (`McpVolatilityNotice`). Lý do: trên form web panel tự hiện nên không tránh được, nhưng qua agent thì `get_volatility_sizing` là tool RIÊNG và lời dặn "gọi trước khi create_trade_plan" lại nằm trên chính tool đó — agent đi thẳng vào tạo kế hoạch sẽ không thấy gì. Lời dặn không phải cơ chế. Vẫn **không chặn** (ADR-0014 Đ4): kế hoạch tạo bình thường, cảnh báo chỉ đi kèm. Chỉ chạy cho lệnh **Buy có gắn danh mục**; truy vấn hỏng thì nuốt ngoại lệ và trả "chưa kiểm được" — ném ở đó khiến agent tưởng tạo thất bại rồi tạo lại, sinh kế hoạch trùng. Có `CreateTradePlanVolatilityWiringTests` ghim việc đấu nối tách khỏi test câu chữ.
- **Cổng đối chiếu REST ↔ MCP (FIFO #27, 2026-12-05):** mọi action `[Http*]` của controller người dùng phải thuộc ĐÚNG MỘT trong ba danh sách của `tests/InvestmentApp.Api.Tests/Mcp/McpParityTests.cs`: `Covered` (đã có tool MCP, tên tool phải được đăng ký thật), `Excluded` (cố ý không có tool, kèm lý do) hoặc `Pending` (sẽ có tool, kèm lát cắt PR R1..R3 đọc, W1..W6 ghi; số lượng được ghim bằng một hằng nên đóng một khoảng trống phải hạ hằng đó). Test dò action và tool bằng reflection (khoá `TênController.TênPhươngThức`, không phân tích route), đỏ khi có action chưa khai, khoá thừa, tool mới không là đích của dòng `Covered`, hoặc controller mới chưa khai. Controller bỏ qua có lý do: Admin, Auth, ApiKeys, InternalJobs, ClientLogs, AiSettings, Ai và các `AiAgent*` (bản REST song hành của tool). Phán quyết chủ sở hữu: hành vi tự xác nhận của người dùng (tick và ghi chú routine, ghi đè tâm trạng, ký hồ sơ, chốt review và ghi bài học kế hoạch) và mọi xoá không hoàn tác (danh mục, lệnh, kế hoạch, dòng vốn, sự kiện quyền, luật cảnh báo, chiến lược, mẫu kịch bản) luôn `Excluded` (các tool xoá nhật ký, watchlist, ngày nghỉ đã có từ trước); tài chính cá nhân chỉ đọc. Tool mới: thêm vào `ReadTools`/`WriteTools` của `McpToolDiscoveryTests` VÀ đổi dòng tương ứng sang `Covered`.
- **`GetDailyHistoryAsync` KHÔNG bọc `try/catch` nuốt lỗi**, khác 8 hàm còn lại trong cùng file. Ngoại lệ được để nổi lên `VolatilityBudgetService.BackfillAsync` — nơi duy nhất gọi nó — và nơi đó phân biệt hai ca: nguồn hỏng ⇒ `FetchFailedSymbols`, nguồn trả rỗng đúng cấu trúc ⇒ `MissingSymbols`. Gộp hai ca là panel nói "FPT chưa đủ lịch sử giá" trong khi FPT có thừa, và người dùng kết luận sai rằng mã đó mới hoặc thanh khoản kém. Cùng cơ chế đã khiến lệch hợp đồng sống nhiều tháng ở `HmoneyComprehensiveDataProvider` (PR #158) và đang được xử lý diện rộng bởi `docs/plans/p1-provider-fail-loudly.md` — lớp này nằm ngoài phạm vi plan đó nên xử lý tại chỗ.
- **`SolveMaxAllocation` tính biệt thức bằng `double`, không phải `decimal`.** `b` tỷ lệ với giá trị danh mục nên `b²` tỷ lệ với bình phương của nó: danh mục 10 tỷ gặp một mã trần/sàn liên tục đã vượt `decimal.MaxValue` (7,9×10²⁸) và ném `OverflowException` — tức panel "cảnh báo, không bao giờ chặn" lại trả 500. Bài toán thuần nhất bậc một theo giá trị danh mục nên có test ghim tỷ lệ (nhân đôi vốn ⇒ nhân đôi trần) để việc dùng `double` không lặng lẽ làm hỏng độ chính xác.
- FE: `RiskService.getVolatilitySizingForPlan`, khóa thứ ba trong **đúng** `forkJoin` kiểm-trước của `trade-plan.component.ts` (cùng debounce 500ms với `gate-status` và `sector-exposure`). Chỉ lệnh MUA, cùng lý do ADR-0012.

**Discipline Score formula (hybrid):** SL-Integrity 50% (stop-honor rate − sl-widened-rate) + Plan Quality 30% (% plan pass gate) + Review Timeliness 20% (% plan review đúng hạn). Null sub-metric → re-normalize weights. Primitive: Stop-Honor Rate = trades lỗ đã đóng với `exitPrice ≥ plannedSL / tổng trades lỗ`. Rolling 90 ngày default.

**Tests (1106 total pass):** 23 Domain (TradePlanAbortTests + TradePlanDisciplineGateTests + TradePlanTests/TradePlanScenarioTests/TradePlanReviewTests updates) + 6 Application (DisciplineScoreCalculator + Abort handler) + 14 Infrastructure (DisciplineScoreCalculator integration + CampaignReview/Scenario service tests updates).

### V2.1 — Pending reviews page + locale vi-VN (merged PR #94 squash `304421dc`)

- `src/InvestmentApp.Application/TradePlans/Queries/GetPendingThesisReviews/GetPendingThesisReviewsQuery.cs` — query handler + DTOs (`PendingThesisReviewDto`, `PendingReviewReason`). Logic: iterate `GetActiveByUserIdAsync` results, filter Ready/InProgress, skip LegacyExempt, detect `InvalidationRule.CheckDate ≤ today+2` (VN local) OR `ExpectedReviewDate ≤ today`. Sort DESC theo `DaysOverdue`. `TimeZoneInfo` VN fallback chain: `SE Asia Standard Time` → `Asia/Ho_Chi_Minh` → UTC.
- `src/InvestmentApp.Api/Controllers/DisciplineController.cs` — thêm `GET /api/v1/me/thesis-reviews/pending`.
- `frontend/src/app/features/pending-reviews/pending-reviews.component.ts` — standalone component inline template, urgency color card (amber 0-2 ngày / red ≥ 3 ngày), `triggerTypeLabel()` helper map enum → Việt.
- `frontend/src/app/core/services/discipline.service.ts` — thêm `getPendingReviews()` + `PendingThesisReviewDto` type.
- `frontend/src/app/features/dashboard/widgets/discipline-score-widget.component.ts` — `shouldShow()` ẩn widget khi `totalPlans === 0`, reset score = null on period change (fix flash), load pending count → badge `🔔 [N] Plan cần review lý do đầu tư →`.
- `frontend/src/app/app.routes.ts` — route `/pending-reviews`.
- `frontend/src/main.ts` — register locale `vi-VN` (`registerLocaleData(localeVi, 'vi-VN', localeViExtra)`) + `{ provide: LOCALE_ID, useValue: 'vi-VN' }` — DatePipe/CurrencyPipe format kiểu VN default.
- Việt hóa 4 files UI: "Thesis" → "Lý do đầu tư" (widget + pending-reviews + trade-plan form + trade-replay). TypeScript identifiers giữ nguyên (`thesis` property, `ThesisTimeout` enum, route).

**Post-review fixes** (3-agent review trước merge): timezone VN day-granularity (tránh off-by-one UTC+7), `GetActiveByUserIdAsync` thay `GetByUserIdAsync` (DB-level filter), widget flash reset, skip `LegacyExempt`, badge hiển thị trigger type cụ thể (thay `reasonLabel` sinh "Điều kiện sắp tới hạn" chung chung).

**Tests:** 10 handler tests mới (`GetPendingThesisReviewsQueryHandlerTests`). 146/146 Application + 718/718 Domain + 249/249 Infrastructure pass.

## Dashboard Decision Engine (V1.1 — 2026-05-04, in-progress)

Plan: [`docs/plans/done/dashboard-decision-engine.md`](plans/done/dashboard-decision-engine.md). Hybrid sau review 2 sub-agent (UX + Architect), adopt 3 / bác 5 đề xuất từ layout V2 brainstorm. Roadmap 5 phase ship trong 3 PR (~2.5 tuần solo).

**Tín hiệu phía vào lệnh (2026-08-09, [ADR-0009](adr/0009-decision-queue-entry-side-signals.md)):** `GetDecisionQueueQuery` từ **3 → 5 nguồn**. Handler nhận thêm `IWatchlistRepository` + `IStockPriceService` (cả hai `AddScoped`, `Program.cs:125,137`), task cơ hội chạy song song trong `Task.WhenAll` sẵn có.

- `MissingStopLoss` (Warning) — tái dùng `PortfolioRiskSummary` đã fetch, không tốn thêm I/O. Guard `CurrentPrice <= 0` **dời lên trước** nhánh null-SL để giá fail-fetch không bị đọc thành "thiếu SL".
- `BuyOpportunity` (Info, `PortfolioId` rỗng → thoát dedupe) — chỉ fetch giá cho mã có `TargetBuyPrice > 0`; `IStockPriceService.GetCurrentPricesAsync` **không nhận `CancellationToken`** nên bọc `WaitAsync(5s, ct)` thủ công; lỗi/timeout → trả rỗng theo idiom `catch { skip }` của `AiAssistantService`, không làm hỏng queue. Dictionary giá bọc lại `StringComparer.OrdinalIgnoreCase` vì provider có thể trả key khác hoa/thường.
- **Suppression vá bug có sẵn:** `LoadResolvedTodayAsync` trả thêm tập thứ ba `(Symbol, Type)` dựng từ tag `trigger:{Type}`, chỉ nhận journal có **cả** `PortfolioId` lẫn `TradePlanId` null. Trước đó `HandleHoldWithJournalAsync` nhánh symbol-only để `portfolioId` null còn `LoadResolvedTodayAsync` lại lọc bỏ đúng entry đó → resolve `StopLossHit` xong card hiện lại ngay. Hai tập cũ giữ nguyên nên toàn bộ test suppression cũ vẫn xanh không sửa dòng nào.
- Frontend: `typeLabel`/`getActionRoute` chuyển từ chuỗi `if` fallthrough sang `Record<DecisionType, …>` — thêm type mới mà quên nhãn là **lỗi biên dịch**, kèm fallback runtime (`?? 'Khác'` / `/symbol-timeline`) cho trường hợp FE cache cũ gặp API mới.

**PR-3 (P4 + P5) shipped 2026-05-04:**

- `src/InvestmentApp.Domain/Entities/JournalEntry.cs` — thêm `JournalEntryType.Decision` enum value (additive, no migration). Dùng cho `HoldWithJournal` flow trong P4.
- `src/InvestmentApp.Application/Decisions/Commands/ResolveDecision/ResolveDecisionCommand.cs` — command + validator + handler. Hai action:
  - `ExecuteSell`: load `TradePlan` (validate UserId match), load `Portfolio` (defense-in-depth: validate UserId match), tính quantity (single-lot = `plan.Quantity`, multi-lot = sum `lot.PlannedQuantity` của Executed lots), lấy giá hiện tại qua `IStockPriceService.GetCurrentPriceAsync`, tạo Trade SELL + `LinkTradePlan(planId)` + `portfolio.AddTrade(trade)` + `_portfolioRepository.UpdateAsync`. Throw nếu position đã đóng (qty ≤ 0) hoặc giá fail-fetch.
  - `HoldWithJournal`: validate note ≥ 20 chars (Trim), tạo `JournalEntry` với `EntryType=Decision`, `Title="Quyết định giữ — {symbol}"`, `Content=note`, `Tags=["decision-hold", "trigger:{decisionType}"]`, link plan nếu có. Fallback dùng `request.Symbol` khi không có plan (StopLossHit).
- `src/InvestmentApp.Api/Controllers/DecisionsController.cs` — thêm `POST /api/v1/decisions/{id}/resolve` với body `ResolveDecisionRequest { Action, TradePlanId, Symbol, Note }` (PascalCase JSON keys). UserId từ JWT claim.
- `frontend/src/app/core/services/decision.service.ts` — thêm `resolve(decisionId, request)` method gọi POST endpoint. Body PascalCase keys (per `learning_toolquirk_api_pascalcase_required.md`). Types `DecisionAction`, `ResolveDecisionRequest`, `ResolveDecisionResult`.
- `frontend/src/app/features/dashboard/widgets/decision-queue.component.ts` — thêm inline action UI:
  - `🔪 BÁN THEO KẾ HOẠCH` button: chỉ hiện khi `item.tradePlanId` non-empty (StopLossHit từ DTO không carry tradePlanId, dùng "Xử lý →" link điều hướng `/risk-dashboard` thay). **Điều hướng sang `/trades/create` với query params `symbol`/`portfolioId`/`direction=Sell`/`planId`/`price`/`quantity` — KHÔNG resolve và KHÔNG tạo lệnh lúc bấm** (đổi 2026-08-13; xem `docs/project-context.md` về cờ dập cảnh báo không hoàn nguyên). `quantity` lấy từ `TradePlanService.getById`; lấy fail thì vẫn điều hướng, chỉ thiếu ô số lượng. Cùng khuôn params mà trang Vị thế đã dùng cho nút "Ghi nhận bán". Optimistic remove chỉ còn ở đường GIỮ.
  - `✋ GIỮ + GHI LÝ DO` button: expand inline note textarea (≥ 20 chars để enable submit). Counter hiển thị real-time `{{n}}/20 ký tự`. Hủy clear draft.
  - Per-item error map (`resolveErrors: Record<string, string>`) — hiện error cho cả BÁN lẫn GIỮ flow tại item-level.
- `frontend/src/app/features/dashboard/dashboard.component.ts` — XÓA 3 widget noise (P5):
  - **Market Index strip** (~20 dòng template + `marketOverview` field + `loadMarketOverview` method). Đã có ở `/market-data`.
  - **Mini Equity Curve chart** (~20 dòng template + `@ViewChild('miniEquityCanvas')` + `miniEquityChart` Chart instance + `selectedRange` + `equityRanges` array + `setEquityRange` method + `renderMiniEquityChart` method ~100 LOC). Full version ở `/analytics`. **GIỮ `equityCurveData` + `loadEquityCurve`** vì period stats badge ở timeframe selector vẫn phụ thuộc.
  - **Quick Actions row** (~52 dòng template với 4 link Wizard/Market/Journals/Risk). Trùng với header menu + bottom-nav.
  - Bỏ orphan imports `MarketOverview`, `ViewChild`, `ElementRef`. Net delete ~237 LOC.

**Tests PR-3:** 11 xUnit (`ResolveDecisionCommandHandlerTests` — single-lot/multi-lot/short-note/link-plan/user-isolation/portfolio-ownership/plan-not-found/no-executed-lots/symbol-fallback/validator) + 7 Karma (BÁN call API + cancel confirm + expand note form + disabled short note + optimistic remove + hide BÁN no plan + show BÁN error). 191/191 Application + 729/729 Domain + 30/30 dashboard widget Karma pass.

**Plan deviations từ spec gốc:**

- Domain field naming khác plan: `Trade.Price` (không phải `EntryPrice`), `Trade.TradePlanId` set qua `LinkTradePlan()` method (không qua constructor), `JournalEntry.EntryType`+`Title`+`Content` (không phải `Type`+`Body`), `TradeType.BUY/SELL` uppercase, `PlanLotStatus` (không phải `LotStatus`), `PlanLot.PlannedQuantity` (multi-lot sum này thay vì `Quantity`).
- Single-lot quantity dùng `plan.Quantity` (không phải `plan.PlannedQuantity` — plan dùng property tên khác).
- `ExecuteSell` chỉ enable khi item có `tradePlanId` — StopLossHit không carry tradePlanId trong DTO hiện tại nên chỉ có "Xử lý →" + GIỮ. Spec cũ giả định mọi action đều available; deviation align với "BÁN THEO KẾ HOẠCH" yêu cầu plan thật sự.
- `equityCurveData` + `loadEquityCurve` GIỮ trên dashboard (plan §7 nói xóa) vì period stats badge ở timeframe selector (lines ~280-310) phụ thuộc data này. Chỉ chart visualization được xóa.
- Defense-in-depth: thêm portfolio ownership check sau khi load plan (sub-agent review surface — plan owner và portfolio owner không nhất thiết cùng user).

**PR-2 (P3 — Decision Queue read-only) shipped 2026-05-04:**

- `src/InvestmentApp.Application/Decisions/DTOs/DecisionItemDto.cs` — `DecisionItemDto`, `DecisionQueueDto`, enums `DecisionType` (StopLossHit / ScenarioTrigger / ThesisReviewDue), `DecisionSeverity` (Critical / Warning / Info). View-model thuần — không persist; Id là composite `{type}:{sourceId}`.
- `src/InvestmentApp.Application/Decisions/Queries/GetDecisionQueue/GetDecisionQueueQuery.cs` — handler aggregate 3 nguồn: (1) per-portfolio `IRiskCalculationService.GetPortfolioRiskSummaryAsync` filter `DistanceToStopLossPercent ≤ 2%` (≤ 0 = Critical, ≤ 2 = Warning), (2) `IScenarioAdvisoryService.GetAdvisoriesAsync` (Warning), (3) `GetPendingThesisReviewsQuery` qua MediatR (DaysOverdue ≥ 3 = Critical, else Warning). Dedupe theo (Symbol, PortfolioId) giữ severity cao nhất, tie-break ưu tiên StopLossHit. Sort severity desc → DueAt asc. 3 source query song song qua `Task.WhenAll`.
- `src/InvestmentApp.Application/Discipline/Queries/GetDisciplineStreakQuery.cs` — handler tính `daysWithoutViolation` cho empty state positive. Logic: số ngày kể từ exit gần nhất của closed loss trade KHÔNG tôn trọng plan SL (Buy: avgExit < SL; Sell: avgExit > SL — mirror logic của `DisciplineScoreCalculator.ComputeSlIntegrityAndStopHonor`). Nếu chưa có violation → days kể từ plan đầu tiên. `HasData = false` khi user chưa có plan nào — UI ẩn streak badge nhưng vẫn show empty state.
- `src/InvestmentApp.Api/Controllers/DecisionsController.cs` — `GET /api/v1/decisions/queue` → `DecisionQueueDto`. JWT-authorized.
- `src/InvestmentApp.Api/Controllers/DisciplineController.cs` — thêm `GET /api/v1/me/discipline-score/streak` → `DisciplineStreakDto`.
- `frontend/src/app/core/services/decision.service.ts` — `getQueue()` gọi `/decisions/queue`. Interface `DecisionItemDto` + `DecisionQueueDto` + types `DecisionType` / `DecisionSeverity`.
- `frontend/src/app/core/services/discipline.service.ts` — thêm `getStreak()` + interface `DisciplineStreakDto`.
- `frontend/src/app/features/dashboard/widgets/decision-queue.component.ts` — standalone widget vị trí #1 trên Home. Empty state positive (v1.1): khi 0 alert hiển thị `✅ Hôm nay đang kỷ luật + 🔥 X ngày` thay vì biến mất. Active queue cap 5 items với overflow link `/risk-dashboard`. Severity badge tiếng Việt (Khẩn cấp / Lưu ý / Thông tin), type label (Stop-loss / Kịch bản / Review thesis). Inline action route theo type (StopLossHit → `/risk-dashboard`, ScenarioTrigger → `/trade-plan?loadPlan=...`, ThesisReviewDue → `/symbol-timeline`). Inline BÁN/GIỮ buttons để PR-3 (P4).
- `frontend/src/app/features/dashboard/dashboard.component.ts` — XÓA HẲN 3 widget cũ: Risk Alert Banner (~29 dòng template + `RiskAlert` interface + `riskAlerts` field + `bannerDismissed` field + `hasDangerAlert` getter + `loadRiskAlerts` method 65 LOC), Advisory Widget (~33 dòng template + `advisories` field + `loadAdvisories` method), Pending Review section (~26 dòng template + `pendingReviewTrades` field + `loadPendingReview` method). Bỏ orphan imports `JournalEntryService`, `TradePlanService`, `PendingReviewTrade`, `ScenarioAdvisoryDto`, `PortfolioRiskSummary`, `PositionRiskItem`. Mount `<app-decision-queue>` ở vị trí #1 (top of main content). Tổng net delete ~180 LOC.

**Tests:** 10 xUnit handler tests mới (8 GetDecisionQueueQueryHandlerTests + 6 GetDisciplineStreakQueryHandlerTests = 14 total) + 10 Karma DecisionQueueComponent (empty state with/without streak, hides streak khi hasData=false, sort critical-first, cap 5 + overflow link, Vietnamese labels, action route helpers). 178/178 Application + 24/24 Karma dashboard pass.

**Plan deviations từ spec gốc:**

- Plan giả định `IRiskService.GetStopLossAlertsAsync` — thực tế là `IRiskCalculationService.GetPortfolioRiskSummaryAsync` per-portfolio (mirror logic dashboard frontend trước đó). User-level aggregation = iterate tất cả portfolios.
- Plan tên `GetActiveAdvisoriesQuery` — thực tế là `GetScenarioAdvisoriesQuery` đã tồn tại. Reuse trực tiếp.
- DTO dùng class (không record) để match convention codebase hiện có.
- Empty state streak chuyển từ stored snapshot lịch sử sang derived-on-demand (chưa có collection snapshot daily). Future PR có thể migrate sang stored daily nếu performance trở thành vấn đề (hiện N+1 trade query per closed plan, chấp nhận cho solo-user 1-3 plan/tháng).

**PR-1 (P1+P2) shipped 2026-05-04:**

- `src/InvestmentApp.Infrastructure/Services/AiAssistantService.cs` — thêm use-case `portfolio-critique` (adversarial coach role thay daily-briefing trên Dashboard). `BuildPortfolioCritiqueSystemPrompt` public static để test lock content (3 điểm phản biện, mệnh lệnh, KHÔNG khen, KHÔNG động viên). `BuildPortfolioCritiqueContext` reuse data aggregation từ `BuildDailyBriefingContext`. Use-case `daily-briefing` giữ nguyên cho backend reuse, không expose trên Dashboard nữa.
- `frontend/src/app/features/dashboard/widgets/networth-summary.component.ts` — standalone widget compact 3-line ở vị trí #2 trên Home, hiển thị Net Worth + Reality Gap CAGR (điểm % so với target 15%). **Home PR2 (2026-11-28):** widget này là MỘT thẻ "Tài chính cá nhân" duy nhất (gốc `<div>`, chỉ một link "Xem chi tiết →"): Net Worth + Reality Gap, "Tổng tài sản − Nợ", cảnh báo nợ tiêu dùng lãi cao, thanh sức khoẻ, chia tài sản CK/Vàng/TK/DP/NR thu gọn mặc định và thẻ mời thiết lập khi chưa có hồ sơ. Thẻ "Tài chính cá nhân" nằm riêng trong `dashboard.component.ts` đã bỏ (quyết định "giữ cả hai" của v1.1 bị thay thế: cả hai đọc cùng `netWorthSummary`, chỉ gây thừa); tiêu đề hero đầu tư đổi từ "Tổng tài sản" thành "Tổng quan đầu tư" để "Tổng tài sản" chỉ còn một nghĩa.
- `frontend/src/app/features/dashboard/dashboard.component.ts` — `cagrTargetSet=true` default (Reality Gap luôn hiển thị từ first load, không cần click "Đặt mục tiêu"). Reality Gap label đổi sang "điểm %" thay vì tỉ lệ. AI button rebrand "🥊 AI phản biện danh mục" + use-case `portfolio-critique`.
- `frontend/src/app/core/services/ai.service.ts` — thêm method `streamPortfolioCritique(question?)`.
- `frontend/src/app/shared/components/ai-chat-panel/ai-chat-panel.component.ts` — thêm route case `'portfolio-critique'`.

**Tests:** 6 xUnit (AiAssistantServicePortfolioCritiqueTests — lock prompt content adversarial, không drift sang supportive) + 9 Karma (NetWorthSummaryComponent — render/hide/gap label/boundary cases incl. negative CAGR). 295/295 Infrastructure + 14/14 Karma pass.

## Hồ sơ công ty — gate chặn tạo trade plan (chặng 1, 2026-08-10)

Không cho tạo trade plan mới cho một mã khi chưa có hồ sơ hiểu doanh nghiệp đã ký và còn hiệu lực. Quyết định thiết kế đầy đủ: [ADR-0011](adr/0011-company-dossier-gate-at-plan-creation.md). Spec Q1-Q15: [`docs/superpowers/specs/2026-08-09-company-dossier-design.md`](superpowers/specs/2026-08-09-company-dossier-design.md). Plan 3 chặng: [`docs/superpowers/plans/done/2026-08-09-company-dossier-guard.md`](superpowers/plans/done/2026-08-09-company-dossier-guard.md) — **cả ba chặng done**: chặng 1 (entity + gate + trang hồ sơ), chặng 2 (5 tool MCP + dịch lỗi cổng + endpoint fundamentals + panel số liệu), chặng 3 (đề xuất InvalidationRule từ Top-3 rủi ro + mục "Hồ sơ cần soát lại" + badge dashboard).

**Gate — vị trí bắn (Application layer, đọc `ICompanyDossierRepository` nên không đặt trong entity `TradePlan`):**

| Điểm bắn | Điều kiện |
|---|---|
| `CreateTradePlanCommandHandler` — đầu `Handle`, trước mọi lookup khác | Luôn chạy, kể cả `Status="Executed"` (auto-transition nằm sau điểm bắn) |
| `UpdateTradePlanCommandHandler` — trước khi áp field mới lên plan | Chỉ khi **tỷ lệ cũ < 5% và tỷ lệ mới ≥ 5%**, hoặc khi `Symbol` đổi (bất kể size) |

Ngưỡng phản chiếu đúng `TradePlan.LargeTierThreshold` (`= 0.05m`, một nguồn duy nhất cho cả 2 gate) và guard `AccountBalance > 0` của `EnsureDisciplineGate`. `AccountBalance` null hoặc ≤ 0 ở **cả hai** thời điểm so sánh ⇒ tầng nhỏ (không có ngưỡng nào để vượt).

| | Tầng nhỏ (`size < 5%` hoặc không biết số dư) | Tầng lớn (`size ≥ 5%`) |
|---|---|---|
| `BusinessModel` | không rỗng | ≥ 30 ký tự |
| `Moats` | ≥ 1 | ≥ 1, có ít nhất 1 `Description` ≥ 30 ký tự |
| `RiskFactors` | ≥ 1, có `ObservableSignal` | ≥ 3, mỗi `ObservableSignal` ≥ 20 ký tự |
| Trạng thái hồ sơ | đã ký (`ConfirmedAt` set), chưa `Expired` | như trên |

**Key files:**

- `src/InvestmentApp.Domain/Entities/CompanyDossier.cs` — aggregate + `MoatItem`, `RiskFactor` (value object), enum `DossierFreshness`.
- `src/InvestmentApp.Application/Common/Interfaces/ICompanyDossierRepository.cs` — file rời (không thừa kế `IRepository<T>`, khóa `(UserId, Symbol)` chứ không phải `Id`).
- `src/InvestmentApp.Infrastructure/Repositories/CompanyDossierRepository.cs` — collection `company_dossiers`, index unique `ux_user_symbol` trên `(UserId, Symbol)`.
- `src/InvestmentApp.Application/CompanyDossiers/Gate/{ICompanyDossierGate,CompanyDossierGate}.cs` — `EvaluateAsync`/`EnsureAsync`, trả/throw `DossierGateResult`/`DossierGateException`.
- `src/InvestmentApp.Application/CompanyDossiers/{Commands,Queries,DTOs}/*` — `UpsertCompanyDossierCommand` (cờ `ByAgent` chọn `UpdateByAgent` vs `UpdateByOwner`), `ConfirmCompanyDossierCommand`, `GetCompanyDossierQuery`, `ListCompanyDossiersQuery`, `GetDossierGateStatusQuery`, `CompanyDossierDto`/`DossierGateStatusDto`.
- `src/InvestmentApp.Api/Controllers/CompanyDossiersController.cs` — JWT-only, 5 route (xem bảng API Endpoints).
- `src/InvestmentApp.Api/Middleware/ExceptionMiddleware.cs` — nhánh `DossierGateException → 400` (`{code, symbol, reason, missing[]}`) đặt **trước** switch chung, vì switch map `InvalidOperationException → 409` (mà `DossierGateException` kế thừa, để nhánh bị xóa vẫn thoái về 409 chứ không 500).
- `frontend/src/app/core/services/company-dossier.service.ts` — `list/get/upsert/confirm/gateStatus`; hằng số Việt hóa một chỗ duy nhất: `GATE_REASON_TEXT` (câu cho `missing`/`unconfirmed`/`expired` — `insufficient` hiển thị theo `missing[]` backend trả), `INVALIDATION_TRIGGER_LABELS`, `dossierFreshnessLabel`/`dossierFreshnessBadgeClass`.
- `frontend/src/app/features/company-dossier/{company-dossier-list,company-dossier-detail}.component.ts` — route `/company-dossier` (danh sách + trạng thái tươi) và `/company-dossier/:symbol` (chi tiết: ô business model với đếm ký tự + chỉ báo tầng, danh sách moat, danh sách risk factor với nút ▲▼ + dropdown `SuggestedTrigger` + checkbox deal-breaker duy nhất, nút ký ở cuối trang).
- `dossier-view.component.ts` — bản ĐỌC của hồ sơ (2026-08-11). `CompanyDossierDetailComponent` giữ `mode: 'view' | 'edit'`: `view` khi `GET` 200, `edit` khi 404 hoặc có `?edit=1`/`returnTo=trade-plan` (bị cổng đá sang đây là để viết, không phải để đọc). `canSign()` chặn khi `isDirty()` — `confirm()` đóng dấu vào bản đang nằm trên server, nên ký lúc màn hình hiện nội dung khác là ký một thứ mình không đọc.
- `dossier-clipboard.ts` — cầu nối với AI **không** nối MCP: `buildAiPrompt()` gói hồ sơ + số liệu + schema JSON; `parseAiPayload()` đọc khối ```json cuối cùng. Shape trùng đúng tham số `upsert_company_dossier` — cố ý không đẻ format thứ hai. Dán chỉ đổ vào form, **không tự Lưu và không tự Ký** (ADR-0011 D2 giữ nguyên); `symbol` lệch mã đang mở thì **chặn cứng**.

**Chia sẻ hồ sơ với tài khoản khác (2026-08-11):** thuần clipboard, **không có đường server nào** — mục §1 của `multi-user-access-plan.md` (chia sẻ nhiều người dùng) vẫn chưa làm.

- `buildSharePayload()` dùng lại đúng shape trên, thêm `sharedBy`/`sharedAt`. Khác `buildAiPrompt` ở chỗ **không** kèm schema, **không** kèm câu yêu cầu soát lại, và **không** kèm số liệu 24hmoney — người nhận là người, và máy bên kia tự lấy số liệu được.
- `maskSharerName()` che tên đăng nhập của email, giữ `@domain` (`minh.tran@gmail.com` → `min***@gmail.com`). Giữ domain vì giữa người quen thế là đủ nhận ra ai mà không đủ để gửi thư tới. Chuỗi không có `@` trả nguyên văn.
- Ô "Ghi tên bạn là" điền sẵn từ **`User.email`**, không phải `User.name`: `auth.service.ts` đặt `name = payload.name || payload.email`, nên với tài khoản Google có tên thật thì `name` là **họ tên đầy đủ** — mà che một chuỗi không có `@` sẽ trả nguyên văn, tức là mặc định lộ họ tên thật. Giá trị người dùng sửa được nhớ ở `localStorage.dossierSharerName` và thắng giá trị che mặc định.
- `prependSourceLine()` chèn `Nhận từ {tên} ngày {DD/MM/YYYY}.` lên **đầu** ô Ghi chú khi payload có `sharedBy`. Hồ sơ không lưu trường nguồn nào nên đây là **vệt duy nhất** còn lại sau khi dán — phải nằm ở chỗ người ký chắc chắn đọc phải. Xoá được, vì đó là ghi chú của người dùng. Dán lại đúng nội dung đó không đẻ dòng thứ hai.
- `sharedBy` rỗng ⇒ **bỏ hẳn khoá** khỏi JSON, không gửi chuỗi rỗng: khoá vắng thì rõ nghĩa, chuỗi rỗng bắt bên nhận tự đoán.
- Modified: `TradePlan.cs` (`LargeTierThreshold` hợp nhất), `CreateTradePlanCommand.cs`, `UpdateTradePlanCommand.cs`, `trade-plan.component.ts` (banner chặn 400 + cảnh báo kiểm-trước gọi `gate-status` debounce 500ms, không disable nút), `market-data.component.ts` (điều hướng sang trang hồ sơ khi chưa có hồ sơ đã ký, giữ entry/SL/TP qua `sessionStorage` với `returnTo=trade-plan`), `app.routes.ts`, `Program.cs` (DI `ICompanyDossierRepository` + `ICompanyDossierGate`).

**Hợp đồng `gate-status` (pre-flight, không phải chỗ để đoán):** `DossierGateStatusDto { Symbol, Passed, Reason, Missing[], Freshness }`. `quantity`/`entryPrice`/`accountBalance` là query param **bắt buộc** — thiếu bất kỳ cái nào trả 400, vì thay thiếu bằng 0 sẽ chấm ở bậc nhỏ trong khi `POST /trade-plans` (nhận `AccountBalance` trong body) chấm ở bậc lớn, khiến bước kiểm-trước nói đỗ rồi lệnh tạo thật vẫn 400. `Freshness` bắt buộc có vì `NeedsReview` (90-179 ngày) **đỗ** gate — không có field này thì hồ sơ 4 tháng trả `passed=true` mà UI không có gì để nhắc soát lại (nhắc là việc của UI, không phải của gate).

**Bất biến khi sửa hai handler (ADR-0011 D9) — năm cửa hậu đã phải vá đều vi phạm đúng chỗ này:** giá trị gate chấm phải bằng giá trị plan **thực sự lưu xuống**. Cụ thể: `willApplyLots` là **một biến duy nhất** tính một lần trong handler, dùng cho cả điểm bắn gate lẫn lệnh `plan.SetLots` (không viết lại điều kiện ở chỗ thứ hai — điều kiện hai đường khác nhau: đường tạo có `Count > 0`, đường sửa không); `ResolveEffectiveGateInputs` trả thẳng `PlanSize` để không caller nào nhân lại theo cách riêng; và khi có lots thì size lấy **mức lớn hơn** giữa `tổng(lô × giá lô)` và `tổng lô × giá header`. Thêm bất kỳ mutator nào chạy sau điểm bắn mà chạm `Quantity`/`EntryPrice`/`Symbol` là phải soi lại danh sách này — kể cả mutator nằm trong file entity không đổi, ngoài diff (đó là lý do cửa hậu thứ tư và thứ năm sống sót qua nhiều vòng review).

**MCP — hồ sơ công ty (5 tool, `src/InvestmentApp.Api/Mcp/CompanyDossierTools.cs`):** `list_company_dossiers`, `get_company_dossier`, `get_company_fundamentals` (số liệu 24hmoney làm nguyên liệu — không nhận `UserId` vì là dữ liệu thị trường chung), `get_dossier_gate_status` (3 tham số bắt buộc, cùng hợp đồng với endpoint REST) và `upsert_company_dossier` (`ByAgent = true` → kéo theo phải ký lại theo Q10). **Cố ý KHÔNG có tool ký/xác nhận** — `ConfirmedAt` chỉ đặt được qua endpoint JWT, tức chỉ con người (ADR-0011 D2). Guard `No_Mcp_Tool_Can_Sign_A_Company_Dossier` trong `McpToolDiscoveryTests` đỏ nếu ai đó thêm tool tên chứa `confirm`/`sign` hoặc phơi `ConfirmedAt` ra schema. Đây là bản vá cho hệ quả D6: trước đó agent bị cổng chặn ở mọi mã mà không có tool nào để tự soạn hồ sơ.

**`McpErrorTranslator` (`src/InvestmentApp.Api/Mcp/McpErrorTranslator.cs`) — filter cấp server, phủ MỌI tool.** Qua MCP, exception bị che thành `"An error occurred invoking '<tên tool>'."`; chỉ `McpException` giữ được nguyên văn (`ExceptionMiddleware` chỉ phục vụ đường REST). Đăng ký bằng `AddMcpServer(McpErrorTranslator.Configure)` → `Filters.Request.CallToolFilters`. **Điểm móc phải là filter, không phải bọc thân từng tool**: giá trị enum sai vỡ ở bước SDK marshal tham số (`AIFunctionFactory.GetParameterMarshaller`), tức trước khi thân tool chạy — helper bọc-thân không nằm trên đường đi của đúng ca lỗi cần đỡ nhất. Với `JsonException`, translator đọc tên enum từ message của STJ rồi nối tập giá trị hợp lệ vào, để agent tự sửa trong một lượt. `McpErrorTranslator.RunAsync` vẫn giữ cho lỗi phát sinh trong thân tool. Guard: `McpErrorSurfaceTests` + `McpBadEnumValueEndToEndTests` (test riêng khẳng định filter **được cắm vào** — filter đúng mà không đăng ký thì vô nghĩa, và test đi qua filter thủ công không phát hiện ra).

**`McpDossierGate` (`src/InvestmentApp.Api/Mcp/McpDossierGate.cs`) — chỉ còn lo phần mô tả.** `Describe` dịch `DossierGateException` thành câu chỉ dẫn theo từng `reason`, nhắc rõ **agent không ký được**; việc bắt và dịch sang `McpException` do `McpErrorTranslator` lo.

**`move_stop_loss` (`TradePlanTools.cs`) — cửa duy nhất để agent dời SL của kế hoạch đã khớp (ADR-0017).** `update_trade_plan` đi qua `TradePlan.Update()`, vốn throw với plan `Executed`/`Reviewed`, nên trước khi có tool này agent bị chặn đúng ở những kế hoạch đang giữ vị thế — tường chỉ còn dựng cho agent sau khi giao diện đã mở. Tool dispatch sang `UpdateStopLossCommand` → `TradePlan.UpdateStopLossWithHistory`, nơi **gate "nới SL bắt buộc lý do" thực sự nằm** (chiều nới đọc từ `plan.Direction` ở server; gate trong modal frontend chỉ là lớp UX). `reason` đặt sau `ct` với `= null` nên không lọt vào `required` — bắt buộc hay không do entity quyết theo chiều dời, không phải schema. Entity cũng chặn plan `Reviewed`/`Cancelled`: giao diện chỉ hiện nút với `InProgress`/`Executed` nên trước khi có tool này điều kiện đó chưa cần ở tầng dưới, nhưng agent không đi qua giao diện. Mỗi lần nới bị `DisciplineScoreCalculator` đếm, nên `[Description]` của tool tự nói ra điều đó (ADR-0015: hướng dẫn nằm trong schema).

**`hold_decision` (`DecisionTools.cs`) — agent xử lý được Hàng đợi quyết định, nhưng chỉ theo hướng GIỮ.** Dispatch `ResolveDecisionCommand` với `Action` **cố định** `HoldWithJournal`; `action` **không** là tham số của tool, nên `ExecuteSell` không tới được từ MCP. Cố ý: `ExecuteSell` tạo lệnh SELL với khối lượng lấy cứng từ kế hoạch — đường đó vừa bị bỏ khỏi Decision Queue vì không cho sửa số lượng, mở lại cho agent là dựng lại đúng cái vừa tháo. Agent muốn bán thì dùng `create_trade` sau khi thống nhất khối lượng với người dùng. Luật `Note` ≥ 20 ký tự nằm ở `ResolveDecisionCommandValidator` nên tool đi qua đúng cổng đó. `portfolioId`/`tradePlanId` phải truyền lại từ `get_decision_queue`: thiếu thì cờ dập rơi về phạm vi (mã, loại) và giấu luôn cảnh báo cùng mã ở danh mục khác. Guard: `McpToolArgumentBindingTests` khẳng định `Action` luôn là `HoldWithJournal` và `PortfolioId` tới được command.

**`JournalEntryType.Decision` không đặt được từ đường tạo/sửa nhật ký (`JournalEntryTypeRule`).** Loại này là **cờ dập cảnh báo** — `GetDecisionQueueQuery.LoadResolvedTodayAsync` gom mọi mục `Decision` trong ngày VN rồi lọc thẻ tương ứng ra khỏi Hàng đợi. Trước 2026-08-13 tập giá trị hợp lệ chỉ tồn tại trong `[Description]` của tool MCP và một comment cạnh property, còn handler thì `Enum.Parse<JournalEntryType>(ignoreCase: true)` thẳng — nên `entryType: "Decision"` đi qua và tắt được cảnh báo **không cần lý do**, đi vòng qua luật `Note` ≥ 20 ký tự của đường resolve. `Docs/AI-Agent-TradePlan-API.md` còn liệt kê `Decision` là giá trị hợp lệ, tức là đang mời agent làm việc đó. Nay `CreateJournalEntryCommandValidator`/`UpdateJournalEntryCommandValidator` chặn bằng **allowlist theo tên**, không phải "khác Decision là được": `Enum.Parse` nhận cả chuỗi số (`"5"` ra `Decision`) và bỏ khoảng trắng hai đầu. Vị từ đặt một chỗ dùng cho cả create lẫn update. Test có ca đối chứng quét toàn bộ enum, nên thêm loại mới mà không quyết định nó thuộc phía nào thì đỏ ngay.

**Tập giá trị hữu hạn nằm trong `inputSchema` (ADR-0015).** Agent chỉ giao tiếp qua MCP — nó không đọc `Docs/AI-Agent-TradePlan-API.md`. Mọi field có tập giá trị hữu hạn khai **enum miền thật** (SDK sinh `"enum":[…]`) kèm `[Description]` mang ngữ nghĩa: `ScenarioNodeDto.ConditionType/ActionType/Status`, `TrailingStopConfigDto.Method`, `ExitTargetDto.ActionType`, `PlanLotDto.Status`, `InvalidationRuleDto.Trigger`, và tham số phẳng `timeHorizon`/`entryMode`/`exitStrategyMode`. Field không có enum miền (`direction`, `marketCondition`, `status` của `set_trade_plan_status` — `string` thuần trên `TradePlan`) liệt kê giá trị trong `[Description]`; `[AllowedValues]` kèm theo chỉ phục vụ `completion/complete`, **không** sinh ràng buộc `enum` nên không tới được agent đọc `tools/list`. `ActionType`/`ConditionType` nullable + validator `NotNull` (quyết định không được có mặc định ngầm); `Method` nullable → `Percentage` (đơn vị đo thì được). Guard: `McpSchemaContractTests` + `McpFiniteValueSweepTests`.

**Số liệu doanh nghiệp làm nguyên liệu (chặng 2, 2026-08-10):**

- `GetCompanyFundamentalsQuery` (`src/InvestmentApp.Application/MarketData/Queries/GetCompanyFundamentals/`) gói `IComprehensiveStockDataProvider` — nằm ở `MarketData/Queries/` theo đúng convention sẵn có, không phải `Market/Queries/` như plan viết.
- `GET /api/v1/market/stock/{symbol}/fundamentals` (JWT) trong `MarketDataController`.
- **`FundamentalsTrendDto` (2026-11-28)** (`.../GetCompanyFundamentals/FundamentalsTrend.cs`): `FundamentalsTrendCalculator.Compute` (hàm thuần) tính `quarters[]` (cùng quý năm trước, YoY, chiều, biên ròng), `ttm` (4 quý gần nhất so với 4 quý liền trước), `annual[]` (cả năm chỉ khi `complete4Quarters`), `range52W` (vị trí giá trong vùng 52 tuần, giá lấy từ `IMarketDataProvider` và đổi sang nghìn đồng cho cùng đơn vị với đáy/đỉnh) và ghi chú không có số liệu tháng. Gắn vào `CompanyFundamentalsDto.Trend` (cache chung 15 phút); `get_company_fundamentals` trả cùng khối này. Không tính được thì `Trend = null` và `trend` nằm trong `unavailableSections`.
- **`unavailableSections[]` là điểm sống còn.** Provider gộp ~9 lệnh gọi HTTP 24hmoney và phần nào hỏng thì trả rỗng chứ không báo lỗi, nên rỗng không phân biệt được với "bằng không". Query liệt kê tên từng phần không lấy được; cả `Company` và `Indicators` đều **rỗng nội dung** thì trả **404** thay vì 200 rỗng — 200 rỗng khiến agent viết hồ sơ từ khoảng trống rồi qua cổng bằng nội dung bịa. Chấm theo **nội dung, không theo null-ness**: provider trả về đủ hai object với mọi field null cho mã sai, nên `== null` biến cửa 404 thành code chết (`HasAnyValue` dùng reflection để một chỉ số mới thêm vào không làm danh sách kiểm mục ruỗng).
- `FundamentalsPanelComponent` (`frontend/src/app/features/company-dossier/fundamentals-panel.component.ts`) đứng cạnh ô viết trong grid `lg:grid-cols-5` (form `col-span-3`, panel `col-span-2` — chia đôi thì ô nhập rủi ro chỉ còn ~480px, ngắn hơn một câu tả dấu hiệu quan sát); bốn khối dài gập được, mặc định chỉ mở khối doanh thu, và khối **không lấy được dữ liệu thì không gập** để câu báo thiếu luôn nhìn thấy. Điều kiện render mỗi khối là `hasSection()` — vừa không bị đánh dấu thiếu **vừa thật sự có payload**; chỉ tin `unavailableSections` là để một lần lệch giữa danh sách và body deref null, và một deref null làm sập cả vòng change detection nên các khối khác biến mất im lặng.
- Cache `IMemoryCache` **15 phút** theo mã (`fundamentals:{symbol}`), chỉ cache ca lấy được. Ngắn hơn nhiều so với 6 giờ của nhãn ngành ở `RiskCalculationService` vì P/E và vốn hóa đổi trong ngày, còn nhãn ngành gần như không đổi. Một lần gọi provider là ~9 request HTTP, và cả panel lẫn tool MCP đều vào cùng endpoint này.
- Giới hạn đã biết của `HasAnyValue`: với property KHÔNG nullable (`Shareholder.Percentage`, `Shareholder.Quantity`) thì 0 và "không có" là cùng một bit, nên giá trị **mặc định** được coi là "không có thông tin". Chọn phía này vì một số 0 thật bị báo "không lấy được" chỉ mất một dòng, còn một vỏ rỗng được coi là dữ liệu thì bịa ra cả một khối cổ đông.
- Số liệu **không** tính vào điều kiện chặn của cổng; panel nói rõ điều đó bằng một dòng chữ nhỏ.

**Lệch hợp đồng 24hmoney (2026-08-11):** nguồn đổi cấu trúc, 6/8 section hỏng âm thầm — mỗi hàm fetch `catch → LogWarning → return null` nên lệch hợp đồng trông y hệt "mã này không có dữ liệu". Test vẫn xanh vì fixture **tự bịa** ghim đúng cấu trúc mà nguồn đã bỏ. Nay fixture là response **thật** bắt được, để trong `tests/InvestmentApp.Infrastructure.Tests/Fixtures/Hmoney/`; bắt lại bằng `curl` khi nguồn đổi tiếp.

**Provider hỏng ra tiếng, Phần A (ADR-0027, 2026-11-29):** 10 hàm fetch của `HmoneyComprehensiveDataProvider` trả `SectionOutcome<T>` (`Application/Common/Interfaces/SectionOutcome.cs`: `SectionFailure` None / NoData / ContractDrift / Upstream) thay cho `null`: `JsonException` là ContractDrift, HTTP lỗi và hết hạn của HttpClient là Upstream, 200 mà không có dữ liệu là NoData; người dùng huỷ (ct đã huỷ) được ném lại, không log, không đếm. Provider điền `ComprehensiveStockData.SectionFailures` (khoá = tên khối của provider; carrier này KHÔNG được ra DTO REST hay MCP nào, có test). **Chỉ query `GetCompanyFundamentals` nuôi sổ** `IProviderHealthTracker` (singleton, `Infrastructure/Services/ProviderHealth/`): nó thấy cả lỗi provider báo lẫn vỏ rỗng (`HasAnyValue`, nâng lên ContractDrift; hai phần lõi cùng rỗng là mã sai nên bỏ; `foreignTrading` không coi là vỏ rỗng vì mọi giá trị 0 là số thật). `AiAssistantService` và `RiskCalculationService` cũng dùng provider nhưng KHÔNG nuôi sổ (chấp nhận: panel và MCP đều đi qua query). Bắn `IOpsAlertChannel` (mặc định `LogOpsAlertChannel` ghi log Error) khi cùng một khối ContractDrift ở ít nhất `ProviderHealth:DriftDistinctSymbols` mã phân biệt (mặc định 3, kẹp 2 đến 50) trong `ProviderHealth:WindowHours` giờ (mặc định 6, kẹp 1 đến 48); đúng một lần mỗi cửa sổ, dấu đã-bắn ghi trước khi gửi; Upstream không bao giờ bắn; lỗi của kênh bị nuốt và ghi log Error riêng. Khi CẢ HAI phần lõi (indicators và company) cùng hỏng, `GetComprehensiveDataAsync` vẫn trả null như cũ (404 cho người dùng), nhưng query đọc `GetComprehensiveFetchAsync` (`ComprehensiveFetch`: dữ liệu null kèm lỗi từng khối) nên lệch hợp đồng toàn phần vẫn tới sổ và ra tiếng. Phần B (Telegram) chỉ là một bản cài `IOpsAlertChannel` khác, thuộc FIFO #25 PR-C.

| Section | Đổi gì |
|---|---|
| `businessPlan` | `data` từ mảng thành object; nay là danh sách chỉ tiêu **có nhãn** kèm tiến độ (`CompanyPlanTarget`). Không còn kế hoạch cổ tức |
| `foreignTrading` | Không còn chuỗi theo ngày — chỉ còn diễn biến trong phiên + 6 mức tổng hợp. Đổi sang `ForeignTradingSummary` theo **giá trị** (tỷ VND), **không phải khối lượng** |
| `incomeStatements` | `header`/`data` → `headers`/`rows`; header là object `{year, quarter}`. `period=1` trả theo **năm**, phải dùng `period=2` mới theo quý |
| `peers` | Lồng thêm một tầng: `data.data` → `data.all.data` (chia theo sàn) |
| `company` | `/company/detail` bỏ `company_name`/`floor`, đổi sang `ownership[]`/`leadership[]`. Tên + sàn nay lấy từ `/stock/detail` |
| `dividendEvents` | Đổi hết tên khoá; ngày về dạng **epoch giây neo nửa đêm giờ VN** — format theo UTC là lùi một ngày |

Hai bẫy không nằm ở cấu trúc: tên dòng báo cáo viết hoa không nhất quán (`"LỢI NHUẬN SAU THUẾ TNDN"`) nên `Contains` phân biệt hoa thường trả null im lặng — dùng `OrdinalIgnoreCase`; và fixture chứa dữ liệu cá nhân của lãnh đạo (ngày sinh, địa chỉ) nên các trường code không đọc đã được **xoá trắng** trước khi commit.

Còn nợ: `catch → return null` vẫn khiến lệch hợp đồng không phân biệt được với "không có dữ liệu".

**Chặng 3 — trả lại thời gian và nhắc trước (2026-08-10):**

- `GetSuggestedInvalidationRulesQuery` → `GET /company-dossiers/{symbol}/suggested-rules`. Lấy 3 `RiskFactor` hạng cao nhất, ghép `Description — dấu hiệu: ObservableSignal`, `Trigger = SuggestedTrigger ?? Manual`. `MeetsMinLength` chấm theo ngưỡng 20 ký tự của gate kỷ luật; đề xuất **không đạt vẫn trả về** kèm cờ, vì lặng lẽ bỏ đi thì người dùng không biết là có gợi ý.
- `GetDossiersNeedingReviewQuery` → `GET /company-dossiers/needing-review`. Lọc bỏ `Fresh`, xếp `Expired` → `Unconfirmed` → `NeedsReview` rồi `DaysOverdue` giảm dần. Route literal khai báo **trước** `{symbol}` — literal thắng tham số nên "needing-review" không bị hiểu thành một mã (đã kiểm bằng curl: trả `[]` 200 thay vì 404 của đường `Get`).
- `DaysOverdue` đếm từ mốc **90 ngày** theo ngày lịch VN, không đếm từ ngày soát. Hồ sơ `Unconfirmed` = **0** — đồng hồ hạn tươi chưa chạy, hiện một con số quá hạn ở đó là bịa.
- FE: khối "Từ hồ sơ công ty" trong section "Điều kiện lý do sai" của `trade-plan.component.ts` (stream riêng, chỉ cần symbol nên không đi cùng pipeline cổng vốn đòi đủ 4 số); section "Hồ sơ công ty cần soát lại" ở `/pending-reviews`; badge ở `discipline-score-widget`, **ẩn hoàn toàn khi bằng 0**.
- **Đề xuất, không tự áp.** Không tick sẵn, không tự thêm khi tải — người dùng bấm mới vào plan. Một plan tự đầy điều kiện mà chưa ai đọc lại chúng thì gate kỷ luật đo được chữ, không đo được ý.

**Đã biết, không phải bug:**

- Lệnh trade plan **đầu tiên sau khi deploy** bị chặn với mọi mã, kể cả mã đang giữ — không có grandfathering (ADR-0011 D5).
- Đường ghi trade plan của agent (ApiKey `AiAgentController` + MCP) **đã mở lại**: `upsert_company_dossier` cho agent soạn nội dung, `get_dossier_gate_status` cho nó biết còn thiếu gì trước khi thử tạo plan, và `McpDossierGate` giữ nguyên `reason` + `missing[]` trong thông báo lỗi (`ExceptionMiddleware` chỉ phục vụ đường REST). Agent vẫn **không ký được** — hệ quả D6 của ADR-0011 chỉ còn đúng ở phần đó. Trong khoảng thời gian chặng 1 đã live mà chặng 2 chưa có, đường này bị khoá cứng trên prod; xem mục "Đã biết" bên dưới.

**Tests:** verify thật trên DB prod (tài khoản test, mã HPG) 2 lượt — API 8/8 (chưa có hồ sơ → 400 `missing` → viết → 400 `unconfirmed` → ký → `Fresh` → tạo plan 201 → xóa plan) và browser 22 mục. Báo cáo browser ở `scratch/qa-reports/` (gitignored).

## Per-User API Keys (Personal Access Tokens)

Feature cho phép non-interactive API access (e.g., local NPU assistant pulling daily digest). ADR: [`docs/adr/0003-per-user-api-keys.md`](adr/0003-per-user-api-keys.md).

**Key files:**

- `src/InvestmentApp.Domain/Entities/ApiKey.cs` — aggregate entity (`KeyHash`, `UserId`, `Name`, `CreatedAt`, `LastUsedAt`, `IsRevoked`)
- `src/InvestmentApp.Application/ApiKeys/Commands/CreateApiKeyCommand.cs` — tạo token; handler gọi `IApiKeyTokenService.GenerateAsync`, persist hash, trả về plaintext token (một lần duy nhất)
- `src/InvestmentApp.Application/ApiKeys/Commands/RevokeApiKeyCommand.cs` — revoke theo id; handler ownership-check `UserId` trước khi set `IsRevoked=true`
- `src/InvestmentApp.Application/ApiKeys/Queries/GetApiKeysQuery.cs` — list keys của caller (không expose hash)
- `src/InvestmentApp.Application/Common/Interfaces/IApiKeyTokenService.cs` — contract (generate + verify)
- `src/InvestmentApp.Application/RepositoryInterfaces.cs` — `IApiKeyRepository` (thêm vào file chung ~23 interfaces)
- `src/InvestmentApp.Application/Common/Behaviors/ValidationBehavior.cs` — MediatR pipeline behavior; `AddValidatorsFromAssembly` + remove `AddFluentValidationAutoValidation()` (validators run after controller sets server-side fields like `UserId`)
- `src/InvestmentApp.Infrastructure/Repositories/ApiKeyRepository.cs` — Mongo collection `api_keys`; unique index `KeyHash`, index `UserId`
- `src/InvestmentApp.Infrastructure/Services/ApiKeyTokenService.cs` — implements `IApiKeyTokenService`; cryptographic random token, SHA-256 hash
- `src/InvestmentApp.Api/Controllers/ApiKeysController.cs` — JWT-authed; `POST /api/v1/api-keys` (201) + `GET /api/v1/api-keys` + `DELETE /api/v1/api-keys/{id}` (204)
- `src/InvestmentApp.Api/Auth/ApiKeyAuthExtensions.cs` — `ApiKey` authentication scheme (`X-Api-Key` header → SHA-256 hash → `GetByHashAsync` → `IsActive` check → principal with `sub`=UserId; persists `LastUsedAt`, tolerating write failures). Opt-in only via `[Authorize(AuthenticationSchemes="ApiKey")]`; registered in `Program.cs` but never a default scheme
- `frontend/src/app/core/services/api-keys.service.ts` — HTTP client + TS DTOs
- `frontend/src/app/features/api-keys/api-keys.component.ts` — standalone page, route `/api-keys`; tạo / revoke token, hiển thị plaintext token inline một lần sau create

**ApiKey-scheme opt-in endpoints (ADR-0003 → ADR-0004):**

| Controller | Route | Scope |
|-----------|-------|-------|
| `AiDigestController` | `/api/v1/ai/daily-digest` | Read-only — daily digest context |
| `AiAgentController` | `/api/v1/ai/agent` | **Curated write** — lập/sửa/thực-hiện trade plans + ghi trade; IDOR-safe (ownership assert trên mọi command). `POST trades` auto-resolve `portfolioId` (auto-pick khi 1 danh mục) + `fee`/`tax` (tự tính khi bỏ trống) — ADR-0005 |
| `AiAgentPortfoliosController` / `AiAgentFeesController` | `/api/v1/ai/agent/{portfolios,fees/calculate}` | **Agent self-service (ADR-0005)** — `GET portfolios` (mirror GetAllPortfoliosQuery) + `POST fees/calculate` (mirror FeesController, inject IFeeCalculationService). Giúp agent lấy portfolioId + tính phí/thuế trước khi ghi trade |

## Tiền bán chờ về T+2 (2026-08-12)

Chứng khoán Việt Nam thanh toán **T+2**: bán hôm nay thì tiền về sau 2 phiên giao dịch. App trước đây cộng tiền bán vào tiền mặt ngay tại ngày khớp, nên "Tiền mặt khả dụng" cao hơn thực tế tới 2 phiên — chính con số dùng để quyết định vào lệnh mới. Xem [ADR-0016](adr/0016-t2-settlement-pending-cash.md).

**Cách tính** — `SettlementCalculator` (`Application/Common`, hàm thuần, không I/O):

- `SettlementDateOf(tradeDate, closedDates)` → ngày khớp + 2 phiên. Phiên = không T7/CN và không nằm trong `market_closures`.
- `PendingSellProceeds(trades, asOfVnDate, closedDates)` → `(Amount, LastArrivalDate)`. Chỉ lệnh SELL; số tiền là `Quantity × Price − Fee − Tax`, trùng khít định nghĩa `TotalSold` nên bất biến **`đã về + chờ về = TotalSold`** luôn giữ.
- `asOf` **phải** là ngày lịch VN (`VietnamDate.Today`), không phải `UtcNow.Date`: từ 00:00–07:00 giờ VN ngày UTC vẫn là hôm trước, dùng nó là giữ tiền ở trạng thái chờ thêm một ngày.
- Tập ngày nghỉ do **caller** nạp từ `IMarketClosureRepository` rồi truyền vào — nhờ vậy hàm vẫn thuần và test được không cần DB.

**Không sửa `PortfolioCashCalculator`.** Công thức đó bị [ADR-0007](adr/0007-portfolio-cash-formula-divergence.md) ghim và dùng chung với `CashFlowAdjustedReturnService`; đổi nó là lệch TWR. `PendingSettlementCash` là đại lượng **thêm vào**, số tổng giữ nguyên.

**Ba bề mặt tiêu thụ:**

| Bề mặt | Nguồn | Hiển thị |
|---|---|---|
| Hero card `/dashboard` + `/capital-flows` | `PortfolioSummaryDto.PendingSettlementCash` + `PendingSettlementArrivalDate` | Số lớn giữ nguyên là **tổng**; dòng nhỏ `trong đó X chờ về — dự kiến DD/MM` (ngày về **xa nhất**), ẩn khi = 0 |
| Bản tin AI / MCP digest | `AiAssistantService` + `PortfolioDigestRow.PendingCash` | `<portfolio_cash_pending>` (null → `n/a`, 0 → không in tag) + `<market_closures_known_through>` |
| Cửa sổ ghi lệnh MUA | `trade-create.component.ts` | Field **riêng** `settlementWarning` — cảnh báo mềm, KHÔNG chặn lưu. Không dùng lại `quantityError` vì chuỗi đó khoá nút submit, mà form này ghi lệnh **đã khớp** (có thể đã ứng trước tiền bán) |

**Không liên quan:** `RiskCalculationService` / `SnapshotService` dùng `− TotalInvested`, vốn dĩ không cộng tiền bán.

**Rủi ro còn lại:** quên nhập lịch nghỉ thì T+2 tính thiếu ngày nghỉ và tiền chờ về nhỏ hơn thực tế — sai theo hướng lạc quan. Không tự phát hiện được vì "chưa nhập" và "không nghỉ" trông giống nhau. Giảm thiểu bằng hai chỗ phơi giả định: ngày về dự kiến trên hero card, và `<market_closures_known_through>` trong bản tin.

**Ngoài phạm vi:** cổ phiếu mua chờ về T+2 (vẫn cho ghi lệnh bán trong ngày mua); dịch vụ ứng trước tiền bán.

## Bắn lỗi về Telegram (2026-08-12)

Lỗi mức `Error`/`Fatal` của backend và lỗi chưa bắt được của frontend đi về **một** kênh Telegram riêng tư trong ~15 giây. Thuận theo `p12-slice-1-2-telegram-error-logging.md` của dự án co-356, đã sửa cho khớp dự án này — bảng đối chiếu 7 điểm lệch nằm trong [`docs/plans/done/p1-telegram-error-logging.md`](plans/done/p1-telegram-error-logging.md).

| Thành phần | Vai trò |
|---|---|
| `Api/Logging/LogContextEnrichers.cs` | `UserIdEnricher` (claim `sub`, KHÔNG lấy email) + `RequestPathEnricher` (method + path, **không** query string, **không** body). Cả hai bọc try/catch — đường ghi log không bao giờ được ném |
| `Program.cs` → `ConfigureTelegramSink` | Chỉ đăng ký sink khi token **đã resolve**. `Serilog.Debugging.SelfLog` bật ra stderr |
| `Api/Controllers/ClientLogsController.cs` | `POST /api/v1/client-logs`, `[Authorize]`. `UserId` gán từ JWT, không nhận từ body |
| `Application/ClientLogs/Commands/RecordClientLog/` | Command + validator (blocklist tên trường) + handler (cắt stack ≤ 1000, chỉ dùng placeholder có tên) |
| `frontend/.../core/services/error-logger.service.ts` | Dựng payload, **tự gắn `Authorization`** (dự án không có global auth interceptor), POST bắn-và-quên nuốt lỗi |
| `frontend/.../core/error/global-error-handler.ts` | Luôn `console.error`; chỉ gửi khi `environment.production` |

**Bốn quyết định đáng nhớ:**

- **Frontend không gọi Telegram trực tiếp.** Bot token sẽ nằm trong bundle JS mà ai cũng đọc được. Nó POST về backend, Serilog mới chuyển tiếp.
- **Guard cấu hình phải kiểm cả placeholder chưa thay.** `appsettings.json` giữ `{Telegram__BotToken}` theo quy ước dự án, mà chuỗi đó **không rỗng** — chỉ kiểm `IsNullOrWhiteSpace` là sink vẫn đăng ký rồi gọi Telegram bằng chính chuỗi placeholder làm token, hỏng mọi lần và không ai biết. Dùng `IsConfigured()`: rỗng **hoặc** bắt đầu bằng `{` đều coi là chưa cấu hình.
- **4xx ghi mức `Warning`, chỉ 5xx mới `Error`** (`ExceptionMiddleware`). Trước bản này mọi exception đều `LogError`, nên một người dùng gõ sai form cũng đẩy một tin nhắn kèm stack trace vào kênh cảnh báo. Mức log bám theo **lớp mã trạng thái** — dùng lại đúng phép ánh xạ đã trả lời client, nên hai chỗ không thể lệch nhau.
- **Mốc thời gian theo giờ máy, không tự quy đổi trong code.** Cloud Run chạy UTC nên `cloudbuild.yaml` đặt `TZ=Asia/Ho_Chi_Minh`. Tự quy đổi riêng cho Telegram sẽ khiến Telegram một giờ, console và file một giờ khác — lúc đối chiếu sự cố mới là thứ tốn thời gian nhất.

**Giới hạn phải biết:** blocklist tên trường chỉ bảo vệ đường relay từ trình duyệt. Exception backend đi thẳng ra Telegram **nguyên văn `Message` + stack**, và nhiều exception trong dự án nội suy định danh vào message. Đây là đánh đổi có ý thức — lọc chúng đi là vứt bỏ đúng thứ kênh này sinh ra để bắt. Hệ quả: quy ước **chỉ log ID mờ, không log giá trị tiền hay khối lượng** áp cho toàn bộ codebase.

**Còn nợ:** `SuppressModelStateInvalidFilter = true` nghĩa là body hỏng bind ra `null` chứ không tự thành 400. `ClientLogsController` đã chặn, nhưng còn ~30 controller khác cùng phơi — mỗi cái là một đường để request méo thành 500 và bắn tin nhắn. Nên xử lý bằng một action filter dùng chung thay vì vá từng nơi.
- `core/services/investment-tree.service.ts` + `shared/investment-tree/` (`tree-geometry.ts` hàm thuần DTO→hình, `tree-text.ts` hàm thuần DTO→chữ, `tree-scene.component.ts`, `tree-test-data.ts` DTO mẫu cho spec) + `features/investment-tree/investment-tree.component.ts` + route `investment-tree` + mục menu "Cây đầu tư" (nhóm Hôm nay) + tour `investment-tree` + chủ đề trợ giúp `cay-dau-tu` (2026-12-06, FIFO #31 PR-2): giao diện cho `GET /me/investment-tree`; thẻ màn tĩnh tâm ở Tổng quan dùng cùng service và hàm chữ.
