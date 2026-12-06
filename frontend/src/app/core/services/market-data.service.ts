import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Observable, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { AuthService } from './auth.service';
import { environment } from '../../../environments/environment';

export interface StockPrice {
  symbol: string;
  date: string;
  open: number;
  high: number;
  low: number;
  close: number;
  volume: number;
  /** true: đã điều chỉnh theo sự kiện quyền; false: chưa (kho đã lưu hoặc nguồn dự phòng). */
  adjusted?: boolean | null;
  adjustedAsOf?: string | null;
}

export interface BatchPrice {
  symbol: string;
  date: string;
  close: number;
  volume: number;
}

export interface MarketIndex {
  indexSymbol: string;
  date: string;
  close: number;
  priorClose: number;
  high: number;
  low: number;
  average: number;
  change: number;
  changePercent: number;
  volume: number;
  value: number;
  advance: number;
  decline: number;
  noChange: number;
  ceiling: number;
  floor: number;
  foreignBuyValue: number;
  foreignSellValue: number;
  foreignWeekBuyValue: number;
  foreignWeekSellValue: number;
  foreignMonthBuyValue: number;
  foreignMonthSellValue: number;
}

export interface MarketOverview {
  symbol: string;
  price: number;
  change: number;
  changePercent: number;
  totalVolume: number;
  totalValue: number;
  tradingStatus: number | null;
  foreignBuyValue: number;
  foreignSellValue: number;
}

export interface StockDetail {
  symbol: string;
  companyName: string;
  companyNameEng: string;
  shortName: string;
  exchange: string;
  floorCode: string;
  price: number;
  change: number;
  changePercent: number;
  referencePrice: number;
  openPrice: number;
  closePrice: number;
  highPrice: number;
  lowPrice: number;
  averagePrice: number;
  ceilingPrice: number;
  floorPrice: number;
  volume: number;
  value: number;
  foreignBuyVolume: number;
  foreignSellVolume: number;
  foreignRoom: number;
  logoUrl: string | null;
  bids: OrderBookLevel[];
  asks: OrderBookLevel[];
}

export interface OrderBookLevel {
  price: number;
  volume: number;
}

export interface StockSearchResult {
  symbol: string;
  companyName: string;
  shortName: string | null;
  exchange: string;
  logoUrl: string | null;
}

export interface TopFluctuation {
  symbol: string;
  companyName: string | null;
  shortName: string | null;
  price: number;
  change: number;
  changePercent: number;
  volume: number;
  ceilingPrice: number;
  floorPrice: number;
  referencePrice: number;
}

/** Tín hiệu đang kích hoạt của một setup. status: "moi" (chưa vào lệnh, vào lệnh ước tính) | "dang-mo" (đã vào, chưa thoát). */
export interface SignalActivePlan {
  signalDate: string;
  entry: number;
  entryIsEstimate: boolean;
  stop: number;
  target: number;
  status: string;
  dayInTrade?: number | null;
}

/** Một setup trên một mã. Dưới 30 lệnh đã đóng: mọi trường tỉ lệ vắng mặt (không phải 0). Không có danh sách từng lệnh. */
export interface SignalSetup {
  key: string;
  name: string;
  description: string;
  signals: number;
  completed: number;
  open: number;
  skipped: number;
  n: number;
  minSample: number;
  sampleSufficient: boolean;
  winRate?: number | null;
  winRateLow?: number | null;
  winRateHigh?: number | null;
  evR?: number | null;
  evRLow?: number | null;
  evRHigh?: number | null;
  avgWinR?: number | null;
  avgLossR?: number | null;
  activeSince?: string | null;
  activePlan?: SignalActivePlan | null;
  /** Tỉ lệ nền của setup trên rổ VN30 (chỉ mã thuộc VN30, và chỉ khi rổ đủ dữ liệu). KHÔNG phải bằng chứng riêng của mã. Vắng khi không có. */
  baseRate?: SignalBaseRate | null;
  /** Có khi baseRate vắng: mã ngoài VN30 hoặc rổ chưa đủ mã/lệnh/tháng. */
  baseRateReason?: string | null;
}

/** Tỉ lệ nền gộp trên rổ VN30; khoảng 95% là XẤP XỈ (bootstrap theo khối tháng). */
export interface SignalBaseRate {
  label: string;
  k: number;
  n: number;
  effectiveMonths: number;
  winRate: number;
  winRateLow: number;
  winRateHigh: number;
  evR: number;
  evRLow: number;
  evRHigh: number;
  asOf: string;
  notes: string[];
}

/** GET market/{symbol}/signal-setups. reasonUnavailable có giá trị thì setups rỗng và không có số liệu. */
export interface SignalSetups {
  symbol: string;
  adjusted: boolean;
  adjustedAsOf?: string | null;
  reasonUnavailable?: string | null;
  setups: SignalSetup[];
  disclaimer: string;
  notes: string[];
}

/** Một mã đạt bộ lọc (GET market/screener). Không có điểm số hay thứ hạng; flags là cờ biến động dựa trên xếp hạng tương đối. */
export interface ScreenerPassedRow {
  symbol: string;
  floor: string;
  /** Mã ICB của 24hmoney (4 chữ số). */
  sector?: string | null;
  /** Tên ngành của mã, chỉ khi mã đã được đối chiếu với nguồn; vắng thì chưa có tên (đừng đoán). */
  sectorName?: string | null;
  adtvBn?: number | null;
  marketCapBn: number;
  priceVnd: number;
  roe?: number | null;
  pe?: number | null;
  /** Xếp hạng sức mạnh 3 tháng P1–P99 trong toàn bộ mã niêm yết (không phải tỉ suất sinh lời). */
  rs3m?: number | null;
  /** Trung vị P/E 4 quý của ngành (tập cố định, chỉ P/E dương); chỉ có ở chế độ "P/E thấp hơn trung vị ngành". */
  sectorMedianPe?: number | null;
  /** Số mã có P/E dương trong ngành (mẫu số của trung vị P/E). */
  sectorPeN?: number | null;
  /** Trung vị RS3T của ngành của mã (tập cố định); vắng khi ngành ít mã hoặc chưa có bối cảnh. */
  sectorMedianRs3m?: number | null;
  /** Số mã có RS3T trong ngành của mã; vắng khi chưa có bối cảnh (backend cũ). */
  sectorN?: number | null;
  reasons: string[];
  flags: string[];
  notes: string[];
  /** Mã đã nằm trong một watchlist của chính người dùng (server điền theo xác thực). */
  inWatchlist?: boolean;
  /** So với nhóm ngành cấp 1 của mã (từ kho sàng lọc, không thêm lệnh gọi). Vắng ở bản máy chủ cũ. */
  industry?: IndustryComparison | null;
}

/** Một chỉ số của mã so với nhóm ngành cấp 1: số đo và vị trí, KHÔNG có điểm hay kết luận. key = pe4q | pb4q | roe | marketCap. */
export interface IndustryMetric {
  key: 'pe4q' | 'pb4q' | 'roe' | 'marketCap' | string;
  value?: number | null;
  /** Số mã dùng được trong nhóm cho chỉ số này (n). */
  peerCount: number;
  comparable: boolean;
  /** not_applicable_loss | no_value | out_of_range | too_few_peers */
  reason?: string | null;
  median?: number | null;
  p25?: number | null;
  p75?: number | null;
  /** Vị trí trong nhóm 0–100 (20 = thấp hơn khoảng 80% mã cùng nhóm). */
  percentile?: number | null;
  vsMedianPct?: number | null;
}

export interface IndustryComparison {
  group?: string | null;
  groupSize: number;
  isFinance: boolean;
  hasGroup: boolean;
  metrics: IndustryMetric[];
  capRank?: number | null;
}

/** Thay đổi của LNST/doanh thu so với kỳ cơ sở (tỷ đồng). Cơ sở âm hoặc gần 0 thì KHÔNG có changePct, chỉ có absChange. */
export interface GrowthChange {
  current?: number | null;
  base?: number | null;
  changePct?: number | null;
  absChange?: number | null;
  /** ok | base_not_positive | base_tiny | unavailable */
  status: string;
  huge: boolean;
}

export interface IncomeGrowth {
  latestQuarter?: string | null;
  netProfitQuarterYoY: GrowthChange;
  netProfitFourQuarters: GrowthChange;
  revenueQuarterYoY: GrowthChange;
  revenueFourQuarters: GrowthChange;
}

/** GET market/{symbol}/valuation. Chỉ số đo và sự kiện: không điểm số, kết luận hay khuyến nghị. */
export interface ValuationPicture {
  symbol: string;
  industry: IndustryComparison;
  growth: IncomeGrowth;
  facts: string[];
  summary: string;
  incomeDataThrough?: string | null;
  /** Tên dòng doanh thu đúng như nguồn gọi (ngân hàng: "Tổng doanh thu"; chứng khoán: "Doanh thu thuần về hoạt động kinh doanh"). */
  revenueLabel?: string | null;
  incomeFetchedAtUtc?: string | null;
  notes: string[];
}

export interface ScreenerLookup {
  symbol: string;
  /** passed | unverified_hose | excluded | not_in_universe */
  state: string;
  reason?: string | null;
}

/** Bối cảnh VN-Index (chỉ hiển thị, không loại mã). available = false thì mọi số đo vắng và KHÔNG được hiểu là thuận. */
export interface MarketContext {
  available: boolean;
  unavailableReason?: string | null;
  unavailableCode?: string | null;
  /** thuan | nghich | sideways */
  state?: 'thuan' | 'nghich' | 'sideways' | null;
  stateLabel?: string | null;
  rule?: string | null;
  banner?: string | null;
  asOf?: string | null;
  close?: number | null;
  sma20?: number | null;
  sma50?: number | null;
  sma20Prev5?: number | null;
  vsSma50Pct?: number | null;
  return20Pct?: number | null;
  drawdownFrom50HighPct?: number | null;
  sessions?: number | null;
}

/** Sự kiện ghi cho VN-Index (nguồn tin chỉ có theo mã cổ phiếu nên thường trống). */
export interface VnIndexEvent {
  eventDate: string;
  eventType: string;
  title: string;
  description?: string | null;
  source?: string | null;
}

/** GET market/index-overview: bối cảnh VN-Index kèm sự kiện gần đây; eventsNote giải thích vì sao danh sách trống. */
export interface VnIndexOverview {
  context: MarketContext;
  events: VnIndexEvent[];
  eventsNote?: string | null;
}

export interface SectorStrengthRow {
  code: string;
  name?: string | null;
  n: number;
  missingTrend: number;
  /** Vắng khi conclusive = false (ngành dưới 15 mã: ít mã, không kết luận). */
  medianRs3m?: number | null;
  conclusive: boolean;
}

export interface SectorStrength {
  populationN: number;
  populationMissingTrend: number;
  populationMedianRs3m?: number | null;
  sectors: SectorStrengthRow[];
  minSectorN: number;
  note: string;
}

export interface ScreenerResult {
  /** ok | stale (dữ liệu cũ vì làm mới lỗi, tối đa 48 giờ) | unavailable (không có kết quả, xem reason) */
  status: 'ok' | 'stale' | 'unavailable';
  stale: boolean;
  asOf?: string | null;
  hoseListsAsOf?: string | null;
  hoseListsStale: boolean;
  reason?: string | null;
  universeCount: number;
  passed: ScreenerPassedRow[];
  /** Mã HOSE qua mọi tầng nhưng chưa kiểm được danh sách diện đặc biệt: KHÔNG phải mã đạt. */
  unverifiedHose: ScreenerPassedRow[];
  /** Ghi chú cố định về độ thô của so sánh ngành. */
  industryNote?: string;
  excludedCounts: Record<string, number>;
  sectorCounts: Record<string, { name?: string | null; passed: number; excluded: number }>;
  /** Vắng mặt ở chế độ bỏ tầng xu hướng (không có nghĩa); đừng coi vắng mặt là 0. */
  tradeoffCount?: number | null;
  /** Chế độ đã áp dụng ('downturn-value'); vắng với tiêu chí mặc định. */
  preset?: string | null;
  /** Lời nhắc cố định của chế độ: danh sách theo dõi, không phải tín hiệu mua. */
  presetNote?: string | null;
  excludedTotal?: number | null;
  excluded?: { symbol: string; floor: string; reason: string }[] | null;
  lookup?: ScreenerLookup | null;
  /** Vắng ở backend cũ hoặc khi kho dữ liệu không dùng được. */
  marketContext?: MarketContext | null;
  sectors?: SectorStrength | null;
  notes: string[];
  disclaimer: string;
}

/** Tiêu chí gửi lên GET market/screener; trường nào bỏ trống (undefined, null, '') thì không gửi và server dùng mặc định. */
export interface ScreenerQuery {
  floors?: string;
  includeUpcom?: boolean;
  minAdtv?: number;
  minPrice?: number;
  minCap?: number;
  minRoe?: number;
  maxPe?: number;
  minRs3m?: number;
  skipQualityLayer?: boolean;
  includeExcluded?: boolean;
  excludedSkip?: number;
  excludedTake?: number;
  lookupSymbol?: string;
  /** Chế độ tiêu chí: bỏ trống = mặc định. 'downturn-value' bỏ tầng xu hướng và thêm P/E thấp hơn trung vị ngành (máy chủ tự áp, không đổi minRs3m). */
  preset?: 'downturn-value';
}

/** Chuỗi chỉ báo theo từng phiên (GET analysis/series). Mọi mảng dài bằng dates; null = chưa đủ warm-up. */
export interface TechnicalSeries {
  symbol: string;
  /** true: giá đã điều chỉnh theo sự kiện quyền; false: nguồn dự phòng chưa điều chỉnh; null/thiếu: không rõ. */
  adjusted?: boolean | null;
  /** Ngày nến cuối của chuỗi đã điều chỉnh đang phục vụ (ISO); lùi lại khi nguồn bị chặn và dùng bản lưu cũ. */
  adjustedAsOf?: string | null;
  dates: string[];
  open: number[];
  high: number[];
  low: number[];
  close: number[];
  volume: number[];
  ema20: (number | null)[];
  ema50: (number | null)[];
  /** Chỉ có giá trị từ phiên thứ 200; backend cũ không gửi trường này. */
  ema200?: (number | null)[];
  bollingerUpper: (number | null)[];
  bollingerMiddle: (number | null)[];
  bollingerLower: (number | null)[];
  rsi14: (number | null)[];
  stochK: (number | null)[];
  stochD: (number | null)[];
  macdLine: (number | null)[];
  macdSignal: (number | null)[];
  macdHistogram: (number | null)[];
  adx: (number | null)[];
  plusDi: (number | null)[];
  minusDi: (number | null)[];
  atr14: (number | null)[];
  obv: (number | null)[];
  mfi14: (number | null)[];
  volumeSma20: (number | null)[];
  /** Trung bình ĐƠN GIẢN (SMA) 50/150/200 phiên; backend cũ không gửi các trường này. */
  sma50?: (number | null)[];
  sma150?: (number | null)[];
  sma200?: (number | null)[];
  /** Kênh Donchian: đỉnh/đáy của 20 và 55 phiên TRƯỚC phiên hiện tại, và đáy 10 phiên trước (mức thoát của Turtle). */
  donchian20High?: (number | null)[];
  donchian20Low?: (number | null)[];
  donchian55High?: (number | null)[];
  donchian55Low?: (number | null)[];
  exitLow10?: (number | null)[];
  /**
   * Dòng tiền đã công bố (SỰ THẬT, không phải suy luận), ĐỒNG ĐẦY ĐỦ và chưa điều chỉnh, cùng độ dài với dates; null = ngày không có dữ liệu (không phải 0).
   * Dương = mua ròng. Vắng ở backend cũ.
   */
  foreignNetVal?: (number | null)[];
  propNetVal?: (number | null)[];
  putThroughVal?: (number | null)[];
  /** ok | none (mã chưa có dữ liệu dòng tiền) | pending (đã ghi yêu cầu lấy, có sau lượt làm mới kế tiếp) | unavailable (kho lỗi). Vắng ở backend cũ. */
  flowStatus?: 'ok' | 'none' | 'pending' | 'unavailable';
  /** Ngày cuối của dữ liệu dòng tiền đã lưu (ISO). */
  flowAsOf?: string | null;
  flowNote?: string | null;
}

/** Một dòng của thẻ Trend Template: giá trị là khoảng cách theo %, vắng khi chưa đủ dữ liệu (không phải 0). */
export interface TrendTemplateCriterion {
  key: string;
  rule: string;
  value?: number | null;
  unit?: string | null;
  threshold?: number | null;
  /** Thoả hay không; vắng khi chưa đủ dữ liệu hoặc không tính được. */
  met?: boolean | null;
  detail?: string | null;
}

/** Không có kết luận tổng "đạt": mỗi dòng đứng riêng. */
export interface TrendTemplate {
  sessions: number;
  criteria: TrendTemplateCriterion[];
  note: string;
}

/** Một điều kiện của mô hình: luật, giá trị đo, đạt hay không (`required` = bắt buộc để mô hình được báo). */
export interface PatternCriterion {
  key: string;
  rule: string;
  value?: number | null;
  unit: string;
  passed: boolean;
  required: boolean;
}

/** Ứng viên mô hình giá do server dò (hiện có Cốc tay cầm). Cố ý KHÔNG có điểm số hay xác suất. */
export interface PatternCandidate {
  type: string;
  typeVi: string;
  /** forming | near-pivot | broke-out-unconfirmed | broke-out-with-volume. */
  state: string;
  stateVi: string;
  startDate: string;
  bottomDate: string;
  rightLipDate: string;
  cupLengthWeeks: number;
  cupDepthPct: number;
  handleLengthSessions: number;
  handleDepthPct: number;
  pivotPrice: number;
  /** Dương = còn dưới pivot, âm = đã trên pivot. */
  distanceToPivotPct: number;
  volumeVsAvg50?: number | null;
  stopPrice: number;
  /** Nếu sai: % mất từ pivot tới điểm cắt lỗ (số dương). */
  riskPct: number;
  targetPrice: number;
  rewardPct: number;
  rewardRisk: number;
  criteria: PatternCriterion[];
  disclaimer: string;
}

/** Mốc bẫy xác nhận hồi tố (t+5): phá vỡ thất bại hoặc bẫy giảm giá. Không có tần suất, tỉ lệ hay xác suất. */
export interface TrapEvent {
  /** failed-breakout | bear-trap. */
  type: string;
  typeVi: string;
  breakoutDate: string;
  returnDate: string;
  confirmedDate: string;
  levelPrice: number;
  stopPrice: number;
  /** Nếu sai: % từ mức tới cắt lỗ quy ước (số dương). */
  riskPct: number;
  /** % giá đi xuyên qua mức trong cửa sổ xác nhận (đo được). */
  excursionPct: number;
  description: string;
  disclaimer: string;
}

/** Một kết cục: số lần và (chỉ khi đủ mẫu) tần suất kèm khoảng Wilson 95% tính theo số cụm. */
export interface OutcomeStat {
  key: string;
  labelVi: string;
  count: number;
  pct?: number | null;
  low95?: number | null;
  high95?: number | null;
}

export interface ExcursionPair { p50: number; p90: number; }

export interface HistoricalKindStats {
  /** cup-with-handle | donchian-20 | donchian-55 | bear-trap. */
  key: string;
  titleVi: string;
  episodes: number;
  clusters: number;
  skipped: number;
  censored: number;
  /** Chỉ true khi đủ 30 lần độc lập VÀ 30 cụm; không thì chỉ có countsText. */
  ratesShown: boolean;
  countsText?: string | null;
  outcomes: OutcomeStat[];
  noClearEdge: boolean;
  noClearEdgeText?: string | null;
  failedBreakout?: OutcomeStat | null;
  adverseExcursion?: { labelVi: string; twoSessions: ExcursionPair; wholeTrade: ExcursionPair } | null;
}

/** Tần suất lịch sử của mẫu giá trên rổ VN30 (một lần chạy back-test tĩnh). Không phải xác suất; không điểm số hay phán quyết. */
export interface HistoricalStats {
  label: string;
  runDate: string;
  windowStart: string;
  windowEnd: string;
  universe: string;
  method: string;
  caveats: string[];
  isStale: boolean;
  staleWarning?: string | null;
  kinds: HistoricalKindStats[];
}

/** Đổi giá đóng cửa (phần trăm) sau một số phiên kể từ phiên vào lệnh: p10, p50, p90. */
export interface ForwardChangeStat { sessions: number; labelVi: string; p10: number; p50: number; p90: number; }

/** Số liệu lịch sử CÓ ĐIỀU KIỆN của một kịch bản ở một nhóm tuổi (rổ VN30, một lần chạy tĩnh). Không phải xác suất. */
export interface ScenarioHistoricalMatch {
  label: string;
  bucket: string;
  universe: string;
  runDate: string;
  windowStart: string;
  windowEnd: string;
  isStale: boolean;
  staleWarning?: string | null;
  episodes: number;
  clusters: number;
  ratesShown: boolean;
  countsText?: string | null;
  outcomes: OutcomeStat[];
  noClearEdge: boolean;
  noClearEdgeText?: string | null;
  adverseExcursion?: { labelVi: string; twoSessions: ExcursionPair; wholeTrade: ExcursionPair } | null;
  forwardChanges: ForwardChangeStat[];
  closedBelowEntryAt10?: OutcomeStat | null;
  maxFurtherDrop?: ExcursionPair | null;
  becameBearTrap?: OutcomeStat | null;
}

export interface OwnEpisodes { count: number; dates: string[]; note: string; }

export interface CurrentScenarioState {
  /** breakout-20 | breakout-55 | failed-breakout | breakdown-20 | bear-trap. */
  key: string;
  titleVi: string;
  definition: string;
  signalDate: string;
  ageSessions: number;
  bucket: string;
  level: number;
  invalidationLevel: number;
  invalidationRule: string;
  sessionsLeftInWindow?: number | null;
  historicalMatch?: ScenarioHistoricalMatch | null;
  historicalMatchNote?: string | null;
  ownEpisodes: OwnEpisodes;
}

/** "Kịch bản hiện tại so với lịch sử". Không có điểm số, xác suất, dự đoán hay phán quyết. */
export interface CurrentScenario {
  label: string;
  asOfDate?: string | null;
  isVn30: boolean;
  vn30Note?: string | null;
  /** insufficient-history | unadjusted | stale | no-scenario khi không có kịch bản nào. */
  reason?: string | null;
  reasonText?: string | null;
  states: CurrentScenarioState[];
  caveats: string[];
  disclaimer: string;
}

export interface TechnicalAnalysis {
  symbol: string;
  /** Tần suất lịch sử của mẫu giá (vắng khi backend cũ). */
  historicalStats?: HistoricalStats | null;
  /** Kịch bản hiện tại so với lịch sử (vắng khi backend cũ). */
  currentScenario?: CurrentScenario | null;
  /** Các mốc bẫy đã xác nhận, cũ trước (rỗng/vắng khi không có hoặc backend cũ). */
  trapEvents?: TrapEvent[];
  /** Ứng viên mô hình giá (rỗng/vắng khi không thấy hoặc backend cũ). */
  patternCandidates?: PatternCandidate[];
  /** Xem TechnicalSeries.adjusted. */
  adjusted?: boolean | null;
  adjustedAsOf?: string | null;
  analyzedAt: string;
  dataPoints: number;
  currentPrice: number;
  priceChange: number;
  priceChangePercent: number;
  currentVolume: number;
  ema20?: number;
  ema50?: number;
  emaTrend: string;
  rsi14?: number;
  rsiSignal: string;
  macdLine?: number;
  signalLine?: number;
  macdHistogram?: number;
  macdSignal: string;
  avgVolume20?: number;
  volumeRatio?: number;
  volumeSignal: string;
  supportLevels: number[];
  resistanceLevels: number[];
  overallSignal: string;
  overallSignalVi: string;
  bullishCount: number;
  bearishCount: number;
  neutralCount: number;
  bollingerUpper?: number;
  bollingerMiddle?: number;
  bollingerLower?: number;
  bollingerBandwidth?: number;
  bollingerPercentB?: number;
  bollingerSignal?: string;
  ema200?: number;
  /** Cấu trúc giá dài hạn của phiên cuối; vắng khi chưa đủ phiên (hoặc backend cũ). */
  sma50?: number;
  sma150?: number;
  sma200?: number;
  week52High?: number;
  week52Low?: number;
  /** Giá thấp hơn đỉnh 52 tuần bao nhiêu %. */
  pctBelowWeek52High?: number;
  /** Giá cao hơn đáy 52 tuần bao nhiêu %. */
  pctAboveWeek52Low?: number;
  donchian20High?: number;
  donchian20Low?: number;
  donchian55High?: number;
  donchian55Low?: number;
  exitLow10?: number;
  trendTemplate?: TrendTemplate | null;
  ema21?: number;
  highestHigh22?: number;
  lowestLow22?: number;
  fibonacci?: {
    swingHigh: number;
    swingLow: number;
    retracement236: number;
    retracement382: number;
    retracement500: number;
    retracement618: number;
    retracement786: number;
    extension1272: number;
    extension1618: number;
  };
  atr14?: number;
  atrPercent?: number;
  // Stochastic Oscillator (14,3,3)
  stochasticK?: number;
  stochasticD?: number;
  stochasticSignal?: string;
  // ADX (14) + Directional Indicators
  adx14?: number;
  plusDi?: number;
  minusDi?: number;
  adxSignal?: string;
  // OBV (On-Balance Volume)
  obv?: number;
  obvSignal?: string;
  // MFI (Money Flow Index, 14)
  mfi14?: number;
  mfiSignal?: string;
  // Confluence Score (0-100, weighted multi-indicator)
  confluenceScore?: number;
  // Market Condition Classifier
  marketCondition: string;
  marketConditionVi: string;
  suggestedStrategy: string;
  // Divergence Detection
  rsiDivergence?: string;
  macdDivergence?: string;
  divergenceSignal?: string;
  divergenceSignalVi?: string;
  suggestedEntry?: number;
  suggestedStopLoss?: number;
  /** support2 | atr2x | atr1x | percent5: cách tính cắt lỗ của gợi ý (không có ở kết quả cũ). */
  suggestedStopLossMethod?: string;
  suggestedTarget?: number;
  riskRewardRatio?: number;
}

// --- Số liệu doanh nghiệp (nguyên liệu viết hồ sơ công ty) ---

export interface CompanyOverviewInfo {
  companyName: string | null;
  shortName: string | null;
  exchange: string | null;
  industry: string | null;
  majorShareholders: { name: string | null; quantity: number; percentage: number }[];
  leaders: { name: string | null; position: string | null }[];
  listedShares: number | null;
  outstandingShares: number | null;
  freeFloatRate: number | null;
}

export interface FinanceIndicatorsInfo {
  pe: number | null;
  pb: number | null;
  eps: number | null;
  roe: number | null;
  roa: number | null;
  marketCap: number | null;
  bookValue: number | null;
  beta: number | null;
  min52W: number | null;
  max52W: number | null;
  industryGroup: string | null;
  auditFirmName: string | null;
  auditIsBig4: boolean | null;
}

export interface IncomeStatementRow {
  period: string | null;
  revenue: number | null;
  netProfit: number | null;
  grossProfit: number | null;
}

export interface PeerRow {
  symbol: string | null;
  companyName: string | null;
  price: number | null;
  pe: number | null;
  pb: number | null;
  marketCap: number | null;
  changePercent: number | null;
}

export interface DividendEventRow {
  eventType: string | null;
  description: string | null;
  exDate: string | null;
  payDate: string | null;
  value: number | null;
}

export interface BusinessPlanTarget {
  /** Nhãn do nguồn đặt, VD "Doanh thu" — không phải danh sách cố định. */
  label: string | null;
  planned: number | null;
  actual: number | null;
  percentComplete: number | null;
}

export interface BusinessPlanInfo {
  year: number | null;
  /** Kỳ luỹ kế của cột "thực hiện". */
  quarter: number | null;
  targets: BusinessPlanTarget[];
}

/** Một quý với các so sánh kỳ do SERVER tính (FundamentalsTrendDto): giao diện chỉ hiển thị, không tự tính lại. Null = không có kỳ so sánh, không phải 0. */
export interface QuarterTrend {
  period: string;
  year: number;
  quarter: number;
  revenue?: number | null;
  revenueSameQuarterLastYear?: number | null;
  revenueYoyPct?: number | null;
  revenueDirection?: TrendDirection | null;
  revenueNote?: string | null;
  netProfit?: number | null;
  netProfitSameQuarterLastYear?: number | null;
  netProfitYoyPct?: number | null;
  netProfitDirection?: TrendDirection | null;
  netProfitNote?: string | null;
  netMargin?: number | null;
  netMarginSameQuarterLastYear?: number | null;
  netMarginChangePp?: number | null;
}

export type TrendDirection = 'up' | 'down' | 'flat';

export interface TtmTrend {
  period: string;
  revenue?: number | null;
  prevRevenue?: number | null;
  revenueYoyPct?: number | null;
  revenueDirection?: TrendDirection | null;
  revenueNote?: string | null;
  netProfit?: number | null;
  prevNetProfit?: number | null;
  netProfitYoyPct?: number | null;
  netProfitDirection?: TrendDirection | null;
  netProfitNote?: string | null;
  netMargin?: number | null;
  prevNetMargin?: number | null;
}

export interface AnnualTrend {
  year: number;
  quartersPresent: number;
  complete4Quarters: boolean;
  revenue?: number | null;
  prevYearRevenue?: number | null;
  revenueYoyPct?: number | null;
  revenueDirection?: TrendDirection | null;
  revenueNote?: string | null;
  netProfit?: number | null;
  prevYearNetProfit?: number | null;
  netProfitYoyPct?: number | null;
  netProfitDirection?: TrendDirection | null;
  netProfitNote?: string | null;
}

export interface Range52W {
  low?: number | null;
  high?: number | null;
  /** Giá hiện tại, nghìn đồng (cùng đơn vị với đáy/đỉnh). */
  price?: number | null;
  positionPct?: number | null;
  outsideRange: boolean;
  unit: string;
}

export interface FundamentalsTrend {
  quarters: QuarterTrend[];
  ttm?: TtmTrend | null;
  annual: AnnualTrend[];
  range52W?: Range52W | null;
  note: string;
}

export interface CompanyFundamentals {
  symbol: string;
  company: CompanyOverviewInfo | null;
  indicators: FinanceIndicatorsInfo | null;
  incomeStatements: IncomeStatementRow[];
  peers: PeerRow[];
  dividendEvents: DividendEventRow[];
  businessPlan: BusinessPlanInfo | null;
  /** Phần nào có tên trong đây là KHÔNG lấy được dữ liệu — không được render thành 0. */
  unavailableSections: string[];
  /** So sánh kỳ tính sẵn ở server; vắng mặt khi backend cũ hoặc không tính được ("trend" nằm trong unavailableSections). */
  trend?: FundamentalsTrend | null;
}

export interface TradingHistorySummary {
  symbol: string;
  changeDay: number | null;
  changeWeek: number | null;
  changeMonth: number | null;
  change3Month: number | null;
  change6Month: number | null;
}

@Injectable({
  providedIn: 'root'
})
export class MarketDataService {
  private readonly API_URL = `${environment.apiUrl}/market`;

  constructor(
    private http: HttpClient,
    private authService: AuthService
  ) {}

  private getHeaders(): HttpHeaders {
    const token = this.authService.getToken();
    return new HttpHeaders({
      'Content-Type': 'application/json',
      'Authorization': `Bearer ${token}`
    });
  }

  // --- Price endpoints ---

  getCurrentPrice(symbol: string): Observable<StockPrice> {
    return this.http.get<StockPrice>(`${this.API_URL}/price/${symbol}`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  getPriceHistory(symbol: string, from?: string, to?: string): Observable<StockPrice[]> {
    let params = new HttpParams();
    if (from) params = params.set('from', from);
    if (to) params = params.set('to', to);

    return this.http.get<StockPrice[]>(`${this.API_URL}/price/${symbol}/history`, {
      headers: this.getHeaders(),
      params
    }).pipe(catchError(this.handleError));
  }

  getBatchPrices(symbols: string[]): Observable<BatchPrice[]> {
    const params = new HttpParams().set('symbols', symbols.join(','));
    return this.http.get<BatchPrice[]>(`${this.API_URL}/prices`, {
      headers: this.getHeaders(),
      params
    }).pipe(catchError(this.handleError));
  }

  // --- Index endpoints ---

  getMarketIndex(symbol: string): Observable<MarketIndex> {
    return this.http.get<MarketIndex>(`${this.API_URL}/index/${symbol}`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  getVnIndexOverview(): Observable<VnIndexOverview> {
    return this.http.get<VnIndexOverview>(`${this.API_URL}/index-overview`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  getMarketOverview(): Observable<MarketOverview[]> {
    return this.http.get<MarketOverview[]>(`${this.API_URL}/overview`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  // --- Stock info endpoints ---

  getStockDetail(symbol: string): Observable<StockDetail> {
    return this.http.get<StockDetail>(`${this.API_URL}/stock/${symbol}/detail`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  getFundamentals(symbol: string): Observable<CompanyFundamentals> {
    return this.http.get<CompanyFundamentals>(`${this.API_URL}/stock/${symbol}/fundamentals`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  searchStocks(keyword: string): Observable<StockSearchResult[]> {
    const params = new HttpParams().set('keyword', keyword);
    return this.http.get<StockSearchResult[]>(`${this.API_URL}/search`, {
      headers: this.getHeaders(),
      params
    }).pipe(catchError(this.handleError));
  }

  getTopFluctuation(floor: string = '10'): Observable<TopFluctuation[]> {
    const params = new HttpParams().set('floor', floor);
    return this.http.get<TopFluctuation[]>(`${this.API_URL}/top-fluctuation`, {
      headers: this.getHeaders(),
      params
    }).pipe(catchError(this.handleError));
  }

  /** `months` (3 đến 36) là số tháng lịch sử dùng để tính; bỏ trống thì backend dùng 12. */
  getTechnicalAnalysis(symbol: string, months?: number): Observable<TechnicalAnalysis> {
    return this.http.get<TechnicalAnalysis>(`${this.API_URL}/stock/${symbol}/analysis`, { headers: this.getHeaders(), params: this.monthsParams(months) })
      .pipe(catchError(this.handleError));
  }

  /** Bức tranh đắt/rẻ của một mã: so nhóm ngành cấp 1 và tăng trưởng LNST/doanh thu so cùng kỳ. */
  getValuationPicture(symbol: string): Observable<ValuationPicture> {
    return this.http.get<ValuationPicture>(`${this.API_URL}/${encodeURIComponent(symbol)}/valuation`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  getSignalSetups(symbol: string): Observable<SignalSetups> {
    return this.http.get<SignalSetups>(`${this.API_URL}/${symbol}/signal-setups`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  getScreener(query: ScreenerQuery): Observable<ScreenerResult> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value === undefined || value === null || value === '') continue;
      params = params.set(key, String(value));
    }
    return this.http.get<ScreenerResult>(`${this.API_URL}/screener`, { headers: this.getHeaders(), params })
      .pipe(catchError(this.handleError));
  }

  /** Xin `months` dài hơn khoảng hiển thị để chỉ báo có đủ dữ liệu khởi động rồi cắt theo khoảng. */
  getTechnicalSeries(symbol: string, months?: number): Observable<TechnicalSeries> {
    return this.http.get<TechnicalSeries>(`${this.API_URL}/stock/${symbol}/analysis/series`, { headers: this.getHeaders(), params: this.monthsParams(months) })
      .pipe(catchError(this.handleError));
  }

  private monthsParams(months?: number): HttpParams {
    return months ? new HttpParams().set('months', String(months)) : new HttpParams();
  }

  getTradingSummary(symbol: string): Observable<TradingHistorySummary> {
    return this.http.get<TradingHistorySummary>(`${this.API_URL}/stock/${symbol}/summary`, { headers: this.getHeaders() })
      .pipe(catchError(this.handleError));
  }

  private handleError(error: any): Observable<never> {
    console.error('MarketData API error:', error);
    return throwError(() => error);
  }
}
