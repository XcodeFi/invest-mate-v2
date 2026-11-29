namespace InvestmentApp.Application.Interfaces;

public interface ITechnicalIndicatorService
{
    Task<TechnicalAnalysisResult> AnalyzeAsync(string symbol, int months = 12, CancellationToken cancellationToken = default);

    /// <summary>
    /// Chuỗi chỉ báo theo từng phiên (cho biểu đồ). Phần tử cuối mỗi chuỗi bằng giá trị scalar tương ứng
    /// của <see cref="AnalyzeAsync"/>; điểm chưa đủ warm-up là null.
    /// </summary>
    Task<TechnicalSeriesResult> GetSeriesAsync(string symbol, int months = 12, CancellationToken cancellationToken = default);
}

public class TechnicalSeriesResult
{
    public string Symbol { get; set; } = null!;

    /// <summary>
    /// <c>true</c> khi giá đã điều chỉnh theo sự kiện quyền (cổ tức, thưởng, chia tách); <c>false</c> khi dùng
    /// nguồn dự phòng chưa điều chỉnh (chỉ có giá đóng cửa); <c>null</c> khi không có dữ liệu.
    /// </summary>
    public bool? Adjusted { get; set; }

    /// <summary>
    /// Ngày của nến cuối trong chuỗi ĐÃ điều chỉnh được phục vụ (null khi chuỗi chưa điều chỉnh). Khi nguồn đang bị chặn và
    /// phải dùng bản lưu cũ, ngày này lùi lại so với phiên mới nhất, nên người dùng và công cụ phía sau biết dữ liệu cũ tới đâu.
    /// </summary>
    public DateTime? AdjustedAsOf { get; set; }
    public List<DateTime> Dates { get; set; } = new();
    public List<decimal> Open { get; set; } = new();
    public List<decimal> High { get; set; } = new();
    public List<decimal> Low { get; set; } = new();
    public List<decimal> Close { get; set; } = new();
    public List<long> Volume { get; set; } = new();

    public List<decimal?> Ema20 { get; set; } = new();
    public List<decimal?> Ema50 { get; set; } = new();
    /// <summary>Chỉ có giá trị từ phiên thứ 200; trước đó và khi dưới 200 phiên là null.</summary>
    public List<decimal?> Ema200 { get; set; } = new();
    public List<decimal?> BollingerUpper { get; set; } = new();
    public List<decimal?> BollingerMiddle { get; set; } = new();
    public List<decimal?> BollingerLower { get; set; } = new();
    public List<decimal?> Rsi14 { get; set; } = new();
    public List<decimal?> StochK { get; set; } = new();
    public List<decimal?> StochD { get; set; } = new();
    public List<decimal?> MacdLine { get; set; } = new();
    public List<decimal?> MacdSignal { get; set; } = new();
    public List<decimal?> MacdHistogram { get; set; } = new();
    public List<decimal?> Adx { get; set; } = new();
    public List<decimal?> PlusDi { get; set; } = new();
    public List<decimal?> MinusDi { get; set; } = new();
    public List<decimal?> Atr14 { get; set; } = new();
    public List<decimal?> Obv { get; set; } = new();
    public List<decimal?> Mfi14 { get; set; } = new();
    public List<decimal?> VolumeSma20 { get; set; } = new();

    /// <summary>Trung bình ĐƠN GIẢN (SMA) của giá đóng cửa 50/150/200 phiên (khác EMA: Minervini dùng SMA); null cho tới khi đủ phiên.</summary>
    public List<decimal?> Sma50 { get; set; } = new();
    public List<decimal?> Sma150 { get; set; } = new();
    public List<decimal?> Sma200 { get; set; } = new();

    /// <summary>
    /// Kênh Donchian: đỉnh cao nhất / đáy thấp nhất của 20 và 55 phiên TRƯỚC phiên hiện tại (không tính phiên hiện tại), và đáy thấp nhất 10 phiên trước.
    /// Theo Turtle: vào khi giá phá đỉnh 20 (hoặc 55) phiên, thoát khi thủng đáy 10 (hoặc 20) phiên (Donchian20Low là mức thoát 20 phiên). Null cho tới khi đủ phiên.
    /// </summary>
    public List<decimal?> Donchian20High { get; set; } = new();
    public List<decimal?> Donchian20Low { get; set; } = new();
    public List<decimal?> Donchian55High { get; set; } = new();
    public List<decimal?> Donchian55Low { get; set; } = new();
    public List<decimal?> ExitLow10 { get; set; } = new();

    /// <summary>
    /// Dòng tiền đã CÔNG BỐ (sự thật, không phải suy luận) ghép theo ngày với <see cref="Dates"/> từ kho (FIFO #18 F2a). Ba mảng cùng độ dài với Dates,
    /// bằng ĐỒNG ĐẦY ĐỦ và CHƯA điều chỉnh: ngày thiếu ở một phía là null (không bao giờ là 0). Khối ngoại ròng và tự doanh ròng dương = mua ròng.
    /// </summary>
    public List<decimal?> ForeignNetVal { get; set; } = new();
    public List<decimal?> PropNetVal { get; set; } = new();
    /// <summary>Giá trị giao dịch thoả thuận (không chia hướng mua bán).</summary>
    public List<decimal?> PutThroughVal { get; set; } = new();

    /// <summary>"ok" = có dòng tiền ghép được; "none" = mã chưa có dữ liệu dòng tiền; "unavailable" = kho đọc lỗi (biểu đồ vẫn vẽ, ẩn êm phần này).</summary>
    public string FlowStatus { get; set; } = "none";

    /// <summary>Ngày cuối của dữ liệu dòng tiền đã lưu ("dữ liệu dòng tiền đến ngày X"); null khi FlowStatus khác "ok".</summary>
    public DateTime? FlowAsOf { get; set; }

    /// <summary>Lưu ý bắt buộc khi trích dẫn dòng tiền (chỉ có khi FlowStatus = "ok"): đây là ai đã giao dịch, không phải ai đúng.</summary>
    public string? FlowNote { get; set; }
}

public class TechnicalAnalysisResult
{
    public string Symbol { get; set; } = null!;

    /// <summary>
    /// Ứng viên mô hình giá (hiện có Cốc tay cầm): tối đa một phần tử, rỗng khi không thấy hoặc chuỗi chưa điều chỉnh. Có số đo, từng điều kiện đạt hay không,
    /// trạng thái và phần "nếu sai" (cắt lỗ, mục tiêu đo, lãi/rủi ro theo R); KHÔNG có điểm số hay xác suất. Không phải tín hiệu mua.
    /// </summary>
    public List<InvestmentApp.Application.MarketData.Patterns.PatternCandidate> PatternCandidates { get; set; } = new();

    /// <summary>
    /// Các mốc bẫy đã được xác nhận hồi tố (phá vỡ thất bại, bẫy giảm giá), cũ trước, tối đa 12 mốc gần nhất. Mỗi mốc có mức, "nếu sai" (cắt lỗ quy ước và % khoảng cách),
    /// ngày nến phá vỡ, ngày giá quay lại và ngày xác nhận (t+5). KHÔNG có tần suất, tỉ lệ hay xác suất; không có mốc cho 5 phiên gần nhất. Rỗng khi chuỗi chưa điều chỉnh.
    /// </summary>
    public List<InvestmentApp.Application.MarketData.Patterns.TrapEvent> TrapEvents { get; set; } = new();

    /// <summary>
    /// Thống kê lịch sử của mẫu giá (vượt đỉnh 20/55 phiên, bẫy giảm giá, cốc tay cầm) từ MỘT lần chạy back-test tĩnh trên rổ VN30 hiện tại, KHÔNG phụ thuộc mã đang xem.
    /// Tần suất chỉ có khi đủ mẫu (≥ 30 lần độc lập và ≥ 30 cụm), kèm khoảng Wilson 95% theo số cụm; cố ý không có điểm số, xác suất hay phán quyết.
    /// </summary>
    public InvestmentApp.Application.MarketData.Patterns.HistoricalStats? HistoricalStats { get; set; }

    /// <summary>
    /// "Kịch bản hiện tại so với lịch sử": mã đang ở kịch bản nào (vượt đỉnh 20/55 phiên, bẫy tăng, thủng đáy 20 phiên, bẫy giảm), mức làm kịch bản sai, tần suất lịch sử CÓ ĐIỀU KIỆN
    /// theo trạng thái và nhóm tuổi trên rổ VN30, và các lần trước của chính mã (chỉ đếm). Luôn có (kể cả không có kịch bản: kèm lý do). KHÔNG có điểm số, xác suất, dự đoán hay phán quyết.
    /// </summary>
    public InvestmentApp.Application.MarketData.Scenarios.CurrentScenario? CurrentScenario { get; set; }

    /// <summary>
    /// <c>true</c> khi giá đã điều chỉnh theo sự kiện quyền (cổ tức, thưởng, chia tách); <c>false</c> khi dùng
    /// nguồn dự phòng chưa điều chỉnh (chỉ có giá đóng cửa); <c>null</c> khi không có dữ liệu.
    /// </summary>
    public bool? Adjusted { get; set; }

    /// <summary>
    /// Ngày của nến cuối trong chuỗi ĐÃ điều chỉnh được phục vụ (null khi chuỗi chưa điều chỉnh). Khi nguồn đang bị chặn và
    /// phải dùng bản lưu cũ, ngày này lùi lại so với phiên mới nhất, nên người dùng và công cụ phía sau biết dữ liệu cũ tới đâu.
    /// </summary>
    public DateTime? AdjustedAsOf { get; set; }
    public DateTime AnalyzedAt { get; set; }
    public int DataPoints { get; set; }

    // Current price
    public decimal CurrentPrice { get; set; }
    public decimal PriceChange { get; set; }
    public decimal PriceChangePercent { get; set; }
    public long CurrentVolume { get; set; }

    // Moving Averages
    public decimal? Ema20 { get; set; }
    public decimal? Ema50 { get; set; }
    public string EmaTrend { get; set; } = "neutral"; // "bullish" | "bearish" | "neutral"

    // RSI
    public decimal? Rsi14 { get; set; }
    public string RsiSignal { get; set; } = "neutral"; // "oversold" | "overbought" | "neutral"

    // MACD
    public decimal? MacdLine { get; set; }
    public decimal? SignalLine { get; set; }
    public decimal? MacdHistogram { get; set; }
    public string MacdSignal { get; set; } = "neutral"; // "buy" | "sell" | "neutral"

    // Volume
    public decimal? AvgVolume20 { get; set; }
    public decimal? VolumeRatio { get; set; } // current / avg20
    public string VolumeSignal { get; set; } = "normal"; // "spike" | "high" | "normal" | "low"

    // Support / Resistance (swing high/low based)
    public List<decimal> SupportLevels { get; set; } = new();
    public List<decimal> ResistanceLevels { get; set; } = new();

    // Overall Signal
    public string OverallSignal { get; set; } = "hold"; // "strong_buy" | "buy" | "hold" | "sell" | "strong_sell"
    public string OverallSignalVi { get; set; } = "Chờ"; // Vietnamese label
    public int BullishCount { get; set; }
    public int BearishCount { get; set; }
    public int NeutralCount { get; set; }

    // Bollinger Bands(20, 2)
    public decimal? BollingerUpper { get; set; }
    public decimal? BollingerMiddle { get; set; }
    public decimal? BollingerLower { get; set; }
    public decimal? BollingerBandwidth { get; set; }
    public decimal? BollingerPercentB { get; set; }
    public string? BollingerSignal { get; set; } // "squeeze" | "breakout_up" | "breakout_down" | "neutral"

    // ATR(14)
    public decimal? Atr14 { get; set; }
    public decimal? AtrPercent { get; set; } // ATR as % of current price

    // Stochastic Oscillator (14,3,3)
    public decimal? StochasticK { get; set; }
    public decimal? StochasticD { get; set; }
    public string StochasticSignal { get; set; } = "neutral"; // "oversold" | "overbought" | "neutral"

    // ADX (14) + Directional Indicators
    public decimal? Adx14 { get; set; }
    public decimal? PlusDi { get; set; }
    public decimal? MinusDi { get; set; }
    public string AdxSignal { get; set; } = "neutral"; // "trending" | "strong_trend" | "sideway" | "neutral"

    // OBV (On-Balance Volume)
    public decimal? Obv { get; set; }
    public string ObvSignal { get; set; } = "neutral"; // "rising" | "falling" | "neutral"

    // MFI (Money Flow Index, 14)
    public decimal? Mfi14 { get; set; }
    public string MfiSignal { get; set; } = "neutral"; // "oversold" | "overbought" | "neutral"

    // Cấu trúc giá dài hạn (SMA, đỉnh/đáy 52 tuần, kênh Donchian): giá trị của phiên cuối, bằng phần tử cuối của chuỗi tương ứng. Thiếu phiên thì null (không 0).
    public decimal? Sma50 { get; set; }
    public decimal? Sma150 { get; set; }
    public decimal? Sma200 { get; set; }
    /// <summary>Đỉnh cao nhất / đáy thấp nhất của 250 phiên gần nhất (khoảng 52 tuần); null khi chưa đủ 250 phiên.</summary>
    public decimal? Week52High { get; set; }
    public decimal? Week52Low { get; set; }
    /// <summary>Giá hiện tại thấp hơn đỉnh 52 tuần bao nhiêu % (dương = còn dưới đỉnh).</summary>
    public decimal? PctBelowWeek52High { get; set; }
    /// <summary>Giá hiện tại cao hơn đáy 52 tuần bao nhiêu %.</summary>
    public decimal? PctAboveWeek52Low { get; set; }
    public decimal? Donchian20High { get; set; }
    public decimal? Donchian20Low { get; set; }
    public decimal? Donchian55High { get; set; }
    public decimal? Donchian55Low { get; set; }
    public decimal? ExitLow10 { get; set; }
    /// <summary>Các tiêu chí Trend Template (Minervini) với giá trị và khoảng cách; KHÔNG có kết luận tổng, không phải tín hiệu mua. Null khi dưới 20 phiên.</summary>
    public InvestmentApp.Application.MarketData.Trend.TrendTemplateInfo? TrendTemplate { get; set; }

    // Confluence Score (0-100, weighted multi-indicator)
    public decimal? ConfluenceScore { get; set; }

    // Market Condition Classifier
    public string MarketCondition { get; set; } = "unknown"; // "trending" | "strong_trend" | "sideway" | "unknown"
    public string MarketConditionVi { get; set; } = "Chưa xác định";
    public string SuggestedStrategy { get; set; } = "";

    // Divergence Detection
    public string? RsiDivergence { get; set; } // "bullish" | "bearish" | null
    public string? MacdDivergence { get; set; } // "bullish" | "bearish" | null
    public string? DivergenceSignal { get; set; } // "bullish_divergence" | "bearish_divergence" | null
    public string? DivergenceSignalVi { get; set; } // "Phân kỳ tăng" | "Phân kỳ giảm" | null

    // EMA200
    public decimal? Ema200 { get; set; }

    // EMA21 (for MA Trailing Stop)
    public decimal? Ema21 { get; set; }

    // Highest High / Lowest Low (22-period, for Chandelier Exit)
    public decimal? HighestHigh22 { get; set; }
    public decimal? LowestLow22 { get; set; }

    // Fibonacci Retracement / Extension
    public FibonacciLevels? Fibonacci { get; set; }

    // Trade suggestion
    public decimal? SuggestedEntry { get; set; }
    public decimal? SuggestedStopLoss { get; set; }
    /// <summary>Cách tính cắt lỗ: "support2" (hỗ trợ thứ 2) | "atr2x" (vào − 2×ATR14) | "atr1x" (hỗ trợ 2 sát hơn 1 ATR nên kéo ra vào − 1×ATR14) | "percent5" (−5% dưới hỗ trợ gần nhất, khi không có ATR và hỗ trợ 2). Null khi không có gợi ý.</summary>
    public string? SuggestedStopLossMethod { get; set; }
    public decimal? SuggestedTarget { get; set; }
    public decimal? RiskRewardRatio { get; set; }
}

public class FibonacciLevels
{
    public decimal SwingHigh { get; set; }
    public decimal SwingLow { get; set; }
    public decimal Retracement236 { get; set; }
    public decimal Retracement382 { get; set; }
    public decimal Retracement500 { get; set; }
    public decimal Retracement618 { get; set; }
    public decimal Retracement786 { get; set; }
    public decimal Extension1272 { get; set; }
    public decimal Extension1618 { get; set; }
}
