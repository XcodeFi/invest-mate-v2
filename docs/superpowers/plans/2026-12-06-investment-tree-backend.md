# Cây đầu tư — PR-1 Backend Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (owner rule: lane executes inline, no sub-agents). Steps use checkbox (`- [ ]`) syntax.

**Goal:** Serve one `InvestmentTreeDto` per user (REST + MCP) holding every number the tree picture and its panels print.

**Architecture:** Pure helpers (calendar, fruit periods, VN-Index month change, suggestion picker, branch/root counts) feed one MediatR handler that fans out over existing sources. Two existing services grow additively: `PositionBuilder` emits per-sell realized events; `ICashFlowAdjustedReturnService` gains a windowed household TWR. A failing source nulls its own channel, never the response.

**Tech Stack:** .NET 9, MediatR, MongoDB repos (interfaces only), xUnit + FluentAssertions + Moq, ModelContextProtocol server tools.

**Spec:** `docs/superpowers/specs/2026-12-06-investment-tree-design.md` (PR-2 frontend is a separate plan).

## Global Constraints

- Household = all portfolios of the JWT user; every read by `UserId`/user's portfolio ids; no caller-supplied ids. Query has `[JsonIgnore] UserId`.
- No DB writes, no new collection, no scheduler job. Cache 5 min per user (`IMemoryCache`, key `investment-tree:{userId}`), same TTL as discipline score.
- Window = 12 full months ending the last day of last month (VN calendar, UTC+7). Stale = latest snapshot older than 5 calendar days.
- `RealizedPnL` of an event INCLUDES fee and tax (same expression as `PositionBuilder` line `sellable * (price - avg) - Fee - Tax`), EXCLUDES dividends, uses clamped sellable qty. Σ events per symbol == `AdjustedPosition.RealizedPnL`.
- Branches/window use the first linked BUY trade date (via `TradeOwnership.CollectOwnedLinkedTradesAsync`), not `plan.ExecutedAt`. Reviewed losing plans = current `ReviewData.PnLAmount < 0`.
- Weather text is suppressed when a Critical `StopLossHit` exists; the `Weather` state itself is still returned.
- Percent fields are percent units (−8.0 = −8%). Vietnamese with full diacritics in all user-facing strings.
- Commits: Vietnamese, conventional prefix, no attribution trailers. Stage explicit paths only.

## Review Focus

1. Deposit/withdraw in the window must not change `Twr12m`/`MtdReturn` (flow-adjusted) — Task 2 test.
2. A portfolio that has no snapshot ≤ `from` enters as a synthetic inflow, not as return — Task 2 test.
3. Oversold sell, split/bonus, fee+tax: events must reconcile with `RealizedPnL` — Task 1 tests.
4. One source throws (market context, decision queue, lessons…): response still 200 with that channel null — Task 4 test.
5. Month/quarter/year boundaries at VN midnight (a sell at 17:30Z on the last day of the month is already next month in VN) — Task 3 test.
6. No trades → `Seedling`; < 12 months → `Young` with no size number; stale → `IsStale` and frozen — Task 4 tests.

## File Structure

- Modify `Application/Common/PositionBuilder.cs`: add `RealizedEvent`, `PositionBuildResult`, `BuildWithEvents`; `Build` delegates (same output).
- Modify `Application/Common/Interfaces/ICashFlowAdjustedReturnService.cs` + `Infrastructure/Services/CashFlowAdjustedReturnService.cs`: `WindowedReturn`, `GetHouseholdReturnForWindowAsync`; extract the shared TWR loop.
- Create `Application/InvestmentTree/` : `InvestmentTreeDto.cs`, `TreeCalendar.cs`, `TreeFruit.cs`, `VnIndexMonth.cs`, `TreeSuggestionPicker.cs`, `GetInvestmentTreeQuery.cs`.
- Create `Api/Controllers/InvestmentTreeController.cs`, `Api/Mcp/InvestmentTreeTools.cs`; register nothing new in DI (MediatR + tool scan are automatic).
- Tests under `tests/InvestmentApp.{Application,Infrastructure,Api}.Tests/`.
- Docs: `docs/adr/0031-position-builder-realized-events.md`, `docs/business-domain.md`, `docs/features.md`, `docs/architecture.md`, `AI-Agent` doc only if drift test demands, `frontend/src/assets/CHANGELOG.md`.

---

### Task 1: Realized events from `PositionBuilder`

**Files:** Modify `src/InvestmentApp.Application/Common/PositionBuilder.cs`; Test `tests/InvestmentApp.Application.Tests/Common/PositionBuilderRealizedEventsTests.cs`; Create ADR 0031.

**Interfaces:**
- Produces: `public sealed record RealizedEvent(string TradeId, string PortfolioId, string Symbol, DateTime Date, decimal RealizedPnL);`
  `public sealed record PositionBuildResult(IReadOnlyList<AdjustedPosition> Positions, IReadOnlyList<RealizedEvent> Events);`
  `public static PositionBuildResult PositionBuilder.BuildWithEvents(IEnumerable<Trade> trades, IEnumerable<CorporateAction> actions, DateTime asOf)`.
  `Build` keeps its signature and returns `BuildWithEvents(...).Positions`.

- [ ] **Step 1: Failing tests** (class `PositionBuilderRealizedEventsTests`): `BuyThenPartialSell_EmitsOneEvent_IncludingFeeAndTax` (buy 100@10, sell 40@12, fee 5, tax 3 → event 40×2−8 = 72, Date = trade date, TradeId/PortfolioId/Symbol copied); `SumOfEvents_EqualsRealizedPnL_PerSymbol` over two symbols and three sells; `AfterBonusShare_UsesReducedAverageCost` (bonus multiplier 1.1, sell after ex-date, Σ equals position RealizedPnL); `Oversold_UsesClampedQty_AndFullyOversoldSellEmitsNoEvent` (hold 50, sell 80 → event on 50, no event for a later sell with zero holding; Σ still equals RealizedPnL); `Build_And_BuildWithEvents_ReturnSamePositions`.
- [ ] **Step 2:** `dotnet test tests/InvestmentApp.Application.Tests --filter PositionBuilderRealizedEventsTests` → compile FAIL (types missing).
- [ ] **Step 3:** Implement: move the body into `BuildWithEvents`, append `new RealizedEvent(trade.Id, trade.PortfolioId, trade.Symbol upper? (keep trade.Symbol as the state key does), e.Date, delta)` where `delta` is the exact value added to `s.RealizedPnL` in the sell branch (compute once, add to both).
- [ ] **Step 4:** Run the new tests plus all `PositionBuilder*` and `PnL*` tests in Application + Infrastructure → PASS.
- [ ] **Step 5:** Write ADR 0031 (short: contract gains events, `Build` unchanged, one cost-basis code path). Commit `feat(cây đầu tư): PositionBuilder phát sự kiện lãi/lỗ đã chốt theo từng lệnh bán`.

### Task 2: Windowed household TWR

**Files:** Modify `ICashFlowAdjustedReturnService.cs`, `CashFlowAdjustedReturnService.cs`; Test `tests/InvestmentApp.Infrastructure.Tests/Services/CashFlowAdjustedReturnServiceWindowTests.cs`.

**Interfaces:**
- Produces: `public sealed record WindowedReturn(decimal? ReturnPercent, DateTime? FirstPoint, DateTime? LastPoint);`
  `Task<WindowedReturn> GetHouseholdReturnForWindowAsync(string userId, DateTime from, DateTime to, CancellationToken cancellationToken = default);`
  Semantics: per portfolio value at d = last snapshot ≤ d (carry-forward). Series = baseline point at `from` (only if ≥ 1 portfolio has a snapshot ≤ `from`) + every distinct snapshot date in (from, to]. Portfolio with no snapshot ≤ `from` contributes a synthetic inflow equal to its first in-window snapshot value on that date. Flows = non-seed `CapitalFlow` with date in (from, to]. Same `MinSnapshotValue` / `MaxAbsPeriodReturn` guards. No baseline → series starts at the first in-window snapshot date. Fewer than 2 points → `ReturnPercent` null. Percent rounded to 4 dp.

- [ ] **Step 1: Failing tests** (reuse the existing test file's mock setup helpers): `FlatValueWithDepositInsideWindow_ReturnsZero` (value 100M → 150M with 50M deposit mid-window → 0); `GrowthWithoutFlows_ReturnsPercent` (100M → 108M → 8.0); `PortfolioWithoutBaseline_EntersAsSyntheticInflow` (P2 first snapshot inside window at 50M while P1 flat → 0, not +50%); `NoSnapshotBeforeFrom_StartsAtFirstWindowSnapshot`; `FewerThanTwoPoints_ReturnsNull`; `CarryForward_PortfolioMissingADay_DoesNotDropAggregate`; `FullRangeWindow_MatchesGetHouseholdReturnSummary_TimeWeightedReturn` (equivalence guard for the extracted loop).
- [ ] **Step 2:** run `--filter CashFlowAdjustedReturnServiceWindowTests` → FAIL (compile).
- [ ] **Step 3:** Extract the TWR product loop from `GetHouseholdReturnSummaryAsync` into `private decimal? RunTwrLoop(string userId, IReadOnlyList<DateTime> dates, IReadOnlyDictionary<DateTime, decimal> aggregate, IReadOnlyList<(DateTime FlowDate, decimal SignedAmount)> flows)` (returns the twr fraction; the summary method rounds as before). Implement the new method on top of it. Existing household tests must stay green untouched.
- [ ] **Step 4:** run Infrastructure.Tests `CashFlowAdjustedReturnService*` + Application tests that mock the interface → PASS.
- [ ] **Step 5:** Commit `feat(cây đầu tư): lợi suất TWR hộ gia đình theo cửa sổ thời gian`.

### Task 3: Pure helpers (calendar, fruit, VN-Index month, suggestion)

**Files:** Create `Application/InvestmentTree/TreeCalendar.cs`, `TreeFruit.cs`, `VnIndexMonth.cs`, `TreeSuggestionPicker.cs`, `InvestmentTreeDto.cs`; Tests `tests/InvestmentApp.Application.Tests/InvestmentTree/*Tests.cs`.

**Interfaces:**
- `InvestmentTreeDto` (all fields from spec §Backend): `GrowthState` (`"Seedling"|"Young"|"Growing"` string consts in `TreeGrowthState`), `IsStale`, `LatestSnapshotDate?`, `FirstSnapshotDate?`, `Twr12m?`, `MtdReturn?`, `VnIndexMtd?`, `Weather` (`"sunny"|"cloudy"|"storm"|"none"`), `WeatherTextSuppressed`, `Discipline?` (int), `CareDays` (0–14), `BreachedSymbols` (string[]), `Branches` (int exact count), `Roots {Lessons, Reviews, LossReviews}`, `Periods {Month, Quarter, Year}` each `PeriodFruit {SweetCount, SweetSum, FallenCount, FallenSum}`, `GreenCount`, `UnrealizedSum`, `Suggestion {Code, Text, Route?}`, `GeneratedAt`.
- `TreeCalendar`: `static DateTime VnNow(DateTime utc)` (+7h); `static (DateTime From, DateTime To) Window12(DateTime vnToday)` → From = last day of month 13 months back, To = last day of previous month; `static DateTime StartOfMonth/Quarter/Year(DateTime vnDate)`.
- `TreeFruit.Summarize(IEnumerable<RealizedEvent> events, DateTime vnToday)` → `(PeriodFruit Month, Quarter, Year)`; event date converted with `VnNow`-style: events carry `TradeDate` (VN business date already, midnight) — treat `Date.Date` as the VN day. Zero-PnL sells count in neither bucket.
- `VnIndexMonth.Change(IReadOnlyList<StockPriceData> bars, DateTime vnToday)` → `decimal?`: last close vs last close dated before the first of this month; null when bars empty or no previous-month bar.
- `TreeSuggestionPicker.Pick(TreeSuggestionInputs)` → `TreeSuggestion` per the spec's 6-step order. Inputs: `BreachedSymbols`, `PendingReviewTradeCount`, `OverduePlan (Id,Symbol)?`, `TodayRoutineDone`, `NextLessonId?`, routes `/dashboard`, `/pending-reviews`, `/trade-plan`, `/daily-routine`, `/help/lessons/{id}`, none.

- [ ] **Step 1: Failing tests:** `TreeCalendarTests` (window for 2026-12-06 = from 2025-11-30 to 2026-11-30; quarter start for 2026-11-15 = 2026-10-01); `TreeFruitTests` (month/quarter/year split; sell on 2026-11-30 not in December month; zero PnL ignored; sums exact); `VnIndexMonthTests` (+/−/null cases, previous-month bar missing → null); `TreeSuggestionPickerTests` (each of 6 priorities wins over the lower ones; breach text names symbols; default has null route).
- [ ] **Step 2:** run the four test classes → FAIL (compile).
- [ ] **Step 3:** Implement the helpers exactly per Interfaces. VN conversion for "now" only; trade dates are used as dates.
- [ ] **Step 4:** run → PASS.
- [ ] **Step 5:** Commit `feat(cây đầu tư): DTO và các hàm thuần cho lịch, trái, VN-Index tháng, gợi ý`.

### Task 4: `GetInvestmentTreeQuery` handler

**Files:** Create `Application/InvestmentTree/GetInvestmentTreeQuery.cs`; Test `tests/InvestmentApp.Application.Tests/InvestmentTree/GetInvestmentTreeQueryHandlerTests.cs`.

**Interfaces:**
- Consumes: `IPortfolioRepository.GetByUserIdAsync`, `ITradeRepository` (`GetByPortfolioIdAsync`, `GetStatsByPortfolioIdsAsync`), `ICorporateActionRepository.GetByPortfolioIdAsync`, `IPortfolioSnapshotRepository.GetLatestByPortfolioIdAsync`, `ICashFlowAdjustedReturnService` (`GetHouseholdReturnSummaryAsync`, `GetHouseholdReturnForWindowAsync`), `IMarketContextService.GetSnapshotAsync`, `IPnLService.CalculatePortfolioPnLAsync`, `ITradePlanRepository.GetByUserIdAsync`, `IDailyRoutineRepository` (`GetByUserIdRangeAsync`), `ILessonProgressRepository.GetByUserAsync`, `ILessonCatalog`, `IMediator` (sends `GetDisciplineScoreQuery`, `GetDecisionQueueQuery`, `GetTradesPendingReviewQuery`), `TradeOwnership.CollectOwnedLinkedTradesAsync` (internal, same assembly), `IMemoryCache`, `TimeProvider`.
- Produces: `GetInvestmentTreeQuery : IRequest<InvestmentTreeDto>` with `[JsonIgnore] string UserId`.

Rules to implement (decide nothing else): run independent reads with `Task.WhenAll` over a local `Safe<T>(Func<Task<T>>)` that returns `default` and logs a warning on exception (cancellation still propagates). Cache the result 5 min by user id.
- Growth state: no trades across user portfolios → `Seedling` (all result channels null/zero, suggestion still computed); else `FirstSnapshotDate` null or > window `From` → `Young` (`Twr12m` null); else `Growing` with `Twr12m` from `GetHouseholdReturnForWindowAsync(from, to)`.
- `MtdReturn`: window from = last day of previous month, to = VN today; null when `ReturnPercent` null.
- Stale: max of per-portfolio latest `SnapshotDate`; `IsStale` when `vnToday − latest > 5` days or none. When stale, `MtdReturn` stays as computed from existing data (no extrapolation) — the DTO just carries the flag.
- Weather from `MarketContext.State` (`thuan`→sunny, `sideways`→cloudy, `nghich`→storm, else none). `WeatherTextSuppressed = BreachedSymbols.Any()`.
- Breached = distinct symbols of decision items `Type == StopLossHit && Severity == Critical`.
- Fruit via `PositionBuilder.BuildWithEvents` per portfolio (trades + that portfolio's corporate actions, `asOf` = utc now); green fruit/unrealized from `CalculatePortfolioPnLAsync` positions.
- Branches: user plans with status Executed/Reviewed whose first linked BUY trade date (by `TradeDate`) falls in (Window.From, Window.To]; exact count in DTO (FE clamps drawing).
- Roots: completed lessons whose id is in the catalog; Reviewed plans count; Reviewed plans with `ReviewData.PnLAmount < 0`.
- CareDays: distinct dates with `IsFullyCompleted` in the last 14 VN days, capped 14. `TodayRoutineDone` = a fully completed routine dated VN today.
- Overdue plan: status Executed, `ExpectedReviewDate` < VN today, earliest first.
- Discipline = `Overall` of the score query (null stays null).

- [ ] **Step 1: Failing tests** (Moq everything; fixed `FakeTimeProvider`/`TimeProvider` at 2026-12-06 10:00Z): `NoTrades_Seedling_NoSizeNumbers`; `ShortHistory_Young_Twr12mNull`; `LongHistory_Growing_PassesWindowToService` (verify exact from/to args and MTD args); `StaleSnapshot_FlagsIsStale_AndCarriesDate`; `CriticalStopLoss_ListsSymbols_SuppressesWeatherText_KeepsWeather`; `WarningStopLoss_DoesNotBreach`; `MarketContextThrows_WeatherNone_VnIndexNull_RestStillReturned`; `DecisionQueueThrows_BreachedEmpty_NotFatal`; `FruitPeriods_FromEventsInVnCalendar`; `BranchesUseTradeDateNotExecutedAt` (plan with ExecutedAt null but BUY trade in window counts; plan with BUY trade before window does not); `Roots_CountsLossReviewsFromCurrentReviewData`; `CareDays_CappedAt14`; `OnlyUserPortfolios_AreRead` (verify no repository call with another user's portfolio id); `SecondCall_UsesCache`.
- [ ] **Step 2:** run the class → FAIL (compile).
- [ ] **Step 3:** Implement handler + query class per rules above.
- [ ] **Step 4:** run → PASS; run whole Application.Tests.
- [ ] **Step 5:** Commit `feat(cây đầu tư): truy vấn GetInvestmentTree gom số liệu cho cây`.

### Task 5: REST + MCP

**Files:** Create `Api/Controllers/InvestmentTreeController.cs`, `Api/Mcp/InvestmentTreeTools.cs`; Modify `tests/InvestmentApp.Api.Tests/Mcp/McpParityTests.cs`, `McpToolDiscoveryTests.cs`; Create `tests/InvestmentApp.Api.Tests/Mcp/InvestmentTreeToolsTests.cs`, `.../Controllers/InvestmentTreeControllerTests.cs` (follow the existing controller test style).

**Interfaces:**
- REST `GET /api/v1/me/investment-tree` (class route `api/v1/me`, JWT scheme as `DisciplineController`) → `Ok(InvestmentTreeDto)`.
- MCP `[McpServerTool(Name = "get_investment_tree", ReadOnly = true)] static Task<InvestmentTreeDto> GetInvestmentTree(IMediator, IHttpContextAccessor, CancellationToken ct)`; no optional params. Description (Vietnamese): what the tree numbers mean, no trading advice.

- [ ] **Step 1: Failing tests:** tool test captures `GetInvestmentTreeQuery` and asserts `UserId`; controller test asserts user id from `sub` claim and 200; parity: `["InvestmentTreeController.GetInvestmentTree"] = new[] { "get_investment_tree" }` moved to Covered; discovery: add `get_investment_tree` to `ReadTools`, bump total 128 → 129, add `Required(schema["get_investment_tree"]).Should().BeEmpty()` next to discipline score.
- [ ] **Step 2:** run Api.Tests filters `InvestmentTree|McpParity|McpToolDiscovery` → FAIL.
- [ ] **Step 3:** implement controller and tool.
- [ ] **Step 4:** run full `dotnet test tests/InvestmentApp.Api.Tests` → PASS.
- [ ] **Step 5:** Commit `feat(cây đầu tư): REST /me/investment-tree và công cụ MCP get_investment_tree`.

### Task 6: Docs, secret scan, ship PR-1

- [ ] `docs/business-domain.md` (DTO fields + endpoint + percent units), `docs/features.md` (Cây đầu tư, backend slice, frontend pending), `docs/architecture.md` (query, helpers, service additions), CHANGELOG `feat` entry above v2.157.0 (next minor; root renumbers at merge; note UI follows in PR-2).
- [ ] Run `dotnet test` for Domain, Application, Infrastructure, Api test projects → all PASS (record counts).
- [ ] Secret scan by grep over `git diff origin/master` (keys, tokens, JWTs, prod URLs) → no match.
- [ ] Stage explicit paths (never the 3 non-mine untracked files), commit `docs(cây đầu tư): ...`, `git fetch` + `git merge origin/master` if behind, push `feat/investment-tree`, report sha to root. Do not open the PR without the owner's typed approval in this session.

## Self-Review

- Spec coverage: size/Young/Seedling/stale (T2, T4), droop MTD (T2, T4), VN-Index (T3), weather + suppression (T4), discipline (T4), care days (T4), wilt/breach (T4), branches by trade date (T4), roots incl. loss reviews (T4), sweet/fallen fruit (T1, T3, T4), green fruit (T4), suggestion (T3), REST/MCP/cache/ownership/fault tolerance (T4, T5), docs/ADR (T1, T6). Wind (`calm`) and all drawing are FE (PR-2).
- Names consistent: `RealizedEvent`, `PositionBuildResult`, `WindowedReturn`, `TreeCalendar.Window12`, `TreeFruit.Summarize`, `VnIndexMonth.Change`, `TreeSuggestionPicker.Pick`.
- Risk noted: `Safe<T>` must not swallow `OperationCanceledException`.
