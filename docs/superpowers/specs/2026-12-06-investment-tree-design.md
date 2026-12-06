# Cây đầu tư — design (FIFO #31)

Status: root design, owner said "cứ lên bản prod đi, rồi tôi sẽ phản hồi" (2026-12-06 15:4x): no more questions; ship v1 to prod, owner reacts there.

## Intent
Owner's why: keep discipline and stay calm — building wealth is like growing a tree, it cannot be rushed. The tree makes slow progress visible (size), shows when results are dragged down (wilting/drooping → needs more care), shows fruit (results by month/quarter/year), roots (knowledge, experience, failures), branches (decisions), leaves (daily care vs passivity), and what to do next (one suggestion).

## Goals
- Home: one tree picture + one status line + one suggestion, inside the existing patience hero ("Hôm nay" zone, first card).
- Own page `/investment-tree`: bigger tree + explanation panels: Rễ, Cành, Lá, Quả (tháng / quý / năm), Thời tiết, Gợi ý.
- Every visual channel is driven by an exact number that the page also prints. No hidden losses, no weather excuse.

## Non-goals
- No buy/sell advice. Suggestions link only to existing app actions.
- No new data collection, no DB writes, no new collection, no scheduler job.
- No per-portfolio tree in v1 (one tree per user, all portfolios = household).
- No gamification points, no sharing, no animation loop in JS.

## Anti-goals (failure even if it works)
- Deposits make the tree grow. (Size must be flow-adjusted.)
- A loss is hidden behind "market was bad" or behind a visual floor.
- Manual ticks can farm a healthy tree.
- The picture claims something the data cannot support (short history, stale snapshots).

## Approaches considered
1. **Server computes a TreeState DTO; Angular draws an SVG from parameters** (chosen). One query gathers existing numbers; a pure FE function maps numbers → geometry. Testable at both ends, continuous growth, theme-aware, same pattern as `fishing-scene.component.ts`.
2. Pre-drawn stage images (sapling / young / mature / wilted). Cheap art but jumps between stages — cannot show "a bit bigger this month"; many combinations (weather × leaves × droop × fruit) explode.
3. Canvas/WebGL procedural tree. Richer, but no theme via CSS, harder to test, heavier on the home page that already runs Chart.js.

## Art style (root call)
Original flat vector, same family as the fishing scene: gradient sky band, simple trunk with 3–12 branches, leaf clusters as rounded blobs, round fruit, ground line with visible root strands below ground (cut-away soil band). CSS-only motion (gentle sway, rain/cloud drift), disabled under `prefers-reduced-motion`. Colours from Tailwind-mapped tokens or a `html.dark` rule in `dark-theme.css` (WCAG AA for any text). Must read well at 400px and in both themes. No copied art.

## Data → channel mapping (all existing sources unless marked NEW)
Household = all portfolios of the user.

| Channel | Source | Rule |
|---|---|---|
| Size (trunk + canopy scale) | NEW windowed household TWR: `ICashFlowAdjustedReturnService` gains `GetHouseholdReturnForWindowAsync(userId, from, to)` reusing the household algorithm (late joiners = synthetic flow, CapitalFlow netted) | Window = 12 full months ending at the end of last month (so size changes monthly). scale = 1 + TWR12/100, rendered clamped to [0.55, 1.6]; text always prints the exact TWR. |
| Short history | household FirstSnapshotDate | < 12 months of snapshots → state `Young`: base size, line "Cây non — chưa đủ 12 tháng dữ liệu"; size uses nothing. No trades ever → `Seedling`: "Chưa có kết quả". |
| Stale | latest snapshot date across portfolios (`GetLatestByPortfolioIdAsync`) | older than 5 calendar days → badge "Dữ liệu cũ (dd/MM)", size and droop frozen at last data, no extrapolation. |
| Branch droop (result channel, daily) | NEW same windowed TWR for month-to-date (from = last snapshot of previous month, to = latest) | droop angle ∝ max(0, −MTD) capped visually; text always "Tháng này −8,0% (VN-Index −10,0%)". |
| VN-Index month change | NEW: from `IMarketContextService.GetSnapshotAsync().Bars` (VNINDEX daily bars): last close vs last close of previous month | null → omit the bracket. |
| Weather / sky | `MarketContext.State`: thuan → sunny, sideways → cloudy, nghich → storm clouds + rain; unavailable → plain sky | Weather line suppressed when stop-loss breach exists (no excuse). |
| Leaf colour | Discipline score `Overall` (90 days) | ≥ 70 green, 40–69 yellow-green, < 40 yellow, null → neutral green + "chưa đủ dữ liệu kỷ luật". |
| Leaf density (care) | DailyRoutine history: days with `IsFullyCompleted` in last 14 days, capped 14 (cannot exceed) | density = 0.35 + 0.65 × days/14. Text "Tưới 9/14 ngày". |
| Wilt override | Decision queue items `Type == StopLossHit && Severity == Critical` | any → leaves brown/wilted, status line "Cắt lỗ bị bỏ qua: HPG, FPT", suggestion = open decision queue. |
| Branches (decisions) | trade plans with status Executed or Reviewed and ExecutedAt in the 12-month window | branch count = clamp(n, 3, 12) drawn; text exact count. |
| Roots | LessonProgress completed count + plans Reviewed count + reviewed losing plans (`ReviewData.PnLAmount < 0`) | root strands = clamp(round(log2(1 + total)) × 2, 2, 12); losing reviews drawn as thicker strands ("thất bại đã học"). Text lists the three counts. |
| Sweet fruit | NEW per-sell realized events: extend `PositionBuilder` (or a sibling) to emit `RealizedEvent(TradeId, Date, PortfolioId, Symbol, RealizedPnL)` with the same cost basis/corporate-action handling; one result list, no second formula | count of sells with RealizedPnL > 0 in period + sum. Periods: this month, this quarter, this year (VN calendar). Drawn max 12, text exact. |
| Fallen fruit | same events, RealizedPnL < 0 in period | drawn on the ground (max 6), text exact count + sum. |
| Green fruit | `/pnl/summary` positions (open) | count with UnrealizedPnL > 0, plus total unrealized; drawn max 8. |
| Wind (merged patience signal) | existing `calm` from patience hero (days since last trade) | calm 1 = still, 0 = gusty sway. Mood `dim` darkens the sky one step (same rule as fishing scene: mood never rewrites a fact channel). |

## Suggestion (exactly one, first match wins; links only)
1. Stop-loss breached → "Xử lý cắt lỗ đang bị vượt" → decision queue.
2. Trades pending post-trade review (`GetTradesPendingReview`) → "Viết nhận xét cho N lệnh đã đóng" → its page.
3. Executed plan past ExpectedReviewDate → "Review kế hoạch X" → plan.
4. Today's routine not completed → "Hoàn thành thói quen hôm nay" → routine page.
5. Next uncompleted lesson → "Học bài tiếp theo" → lessons.
6. Else → "Cây đang ổn — cứ chăm đều" (no link).

## Backend
- `GetInvestmentTreeQuery { UserId [JsonIgnore] }` → `InvestmentTreeDto` (all numbers above + `GrowthState: Seedling|Young|Growing`, `IsStale`, `LatestSnapshotDate`, `Suggestion {Code, Text, Route}`, `Periods {Month, Quarter, Year}` each `{SweetCount, SweetSum, FallenCount, FallenSum}`, `GreenCount`, `UnrealizedSum`, `Twr12m?`, `MtdReturn?`, `VnIndexMtd?`, `Weather`, `Discipline?`, `CareDays`, `BreachedSymbols[]`, `Branches`, `Roots {Lessons, Reviews, LossReviews}`).
- REST `GET /api/v1/me/investment-tree` (user from JWT). Cache 5 min like discipline score.
- MCP `get_investment_tree` (ReadOnly) → McpParityTests Covered + McpToolDiscoveryTests ReadTools + count bump + tool test.
- Fan-out reads in parallel where independent; one failing source → that channel null + the rest still returned (never 500 the home page).
- Ownership: every repository read by UserId; no caller-supplied ids.

## Frontend
- `core/services/investment-tree.service.ts` (attaches auth header itself — no global interceptor).
- `shared/.../tree-scene.component.ts`: pure presentation, inputs = DTO + `calm` + `dim`; geometry from a pure function `treeGeometry(dto, calm)` in its own file with specs (size clamp, droop only when MTD < 0, wilt override, fruit caps, Young/Seedling/Stale).
- Patience hero: replace `<app-fishing-scene>` with `<app-tree-scene>`; keep quote, mood buttons, days-since text; add status line + one suggestion link; whole picture links to `/investment-tree`. Delete fishing-scene + its spec only if no other user (grep).
- Page `features/investment-tree/`: large scene + panels (Rễ, Cành, Lá, Quả with Tháng/Quý/Năm chips, Thời tiết, Gợi ý), each panel prints the exact numbers and one sentence on what drives that part.
- Route → `NAV_GROUPS`; help md `frontend/src/assets/docs/cay-dau-tu.md` registered as Help topic; driver.js tour.
- Vietnamese with full diacritics; dark default + light; 400px no horizontal scroll; aria-label on the SVG summarising the state in words.

## Docs
features.md, business-domain.md (DTO + endpoint), architecture.md (new query/service/page/component), CHANGELOG feat → next minor, ADR only if the builder changes `PositionBuilder`'s contract (adds events) — short ADR then.

## Left to the builder
Exact geometry and palette; file names inside the stated folders; whether RealizedEvent lives in PositionBuilder or a sibling (must share the cost basis code); cache key.

## Ship
Two PRs is acceptable if the diff is large: PR-1 backend (query, windowed TWR, realized events, REST, MCP, tests), PR-2 frontend (scene, hero, page, nav, help, tour). Normal gates: review clean, CI, QA on final sha (dark+light, 400/1280, test account), CHANGELOG.

## Builder-check answers (root calls, 2026-12-06 ~16:0x; check found no false claims)
1. Branches / window use the TRADE date, not plan.ExecutedAt (UtcNow at marking, can be nulled): a plan counts when status Executed|Reviewed and its first linked BUY trade (TradeOwnership linked trades) is inside the 12-month window. Reviewed losing plans = CURRENT ReviewData.PnLAmount < 0 (after any RecomputeReview).
2. RealizedEvent: RealizedPnL INCLUDES fee and tax (same expression as PositionBuilder.cs:84), EXCLUDES dividends, uses the clamped (sellable) qty when Oversold clamps. Test pins Σ events per symbol == existing AdjustedPosition.RealizedPnL for the same trades (incl. a split/bonus case and an oversold case).
3. Windowed TWR: per portfolio, value at date d = last snapshot ≤ d (carry forward). Baseline at `from` = carry-forward value; a portfolio with no snapshot ≤ from enters as a synthetic inflow at its first snapshot in the window (same as late joiners). MTD baseline = carry-forward value at end of previous month; none → from the first snapshot of this month; < 2 points → MtdReturn null, line "Chưa đủ dữ liệu tháng này", no droop.
4. Breach: sky is still drawn from market state (fact); only the weather TEXT line is suppressed; wilt dominates the picture and the status line names the symbols.
Unverified by the check — builder verifies first: latest-snapshot repo method name (fallback: range query), LessonProgress completed count via repository (CompletedAt != null), snapshot cadence (stale = > 5 calendar days stays).
