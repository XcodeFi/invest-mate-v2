using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Index;
using InvestmentApp.Application.MarketData.Trend;
using InvestmentApp.Application.MarketData.Patterns;
using InvestmentApp.Application.MarketData.Scenarios;
using InvestmentApp.Infrastructure.Services.Signals;

using static InvestmentApp.Infrastructure.Services.IndicatorMath;

namespace InvestmentApp.Infrastructure.Services;

public class TechnicalIndicatorService : ITechnicalIndicatorService
{
    private readonly IMarketDataProvider _marketData;
    private readonly TimeProvider _time;

    public TechnicalIndicatorService(IMarketDataProvider marketData, TimeProvider? timeProvider = null)
    {
        _marketData = marketData;
        _time = timeProvider ?? TimeProvider.System;   // đồng hồ có thể thay trong test: quy tắc "bỏ nến đang hình thành" phụ thuộc giờ Việt Nam
    }

    /// <summary>
    /// Lịch sử (tháng) TỐI THIỂU dùng để tính chỉ báo: <c>months</c> nhỏ hơn thì vẫn tính trên chừng này, lớn hơn (tới 60, khoảng 5N của trang Dòng thời gian) thì tính trên <c>months</c>, nên giá trị đệ quy phiên cuối có thể lệch rất nhỏ (EMA200 khoảng 0,4%) giữa nơi xin 60 và nơi xin ≤ 36. EMA 200, RSI, ADX, ATR, OBV, MACD... đệ quy nên giá trị phiên cuối
    /// phụ thuộc điểm bắt đầu; nếu mỗi nơi xin một khoảng khác nhau thì cùng một mã cho các số khác nhau. Provider đã giữ sẵn chuỗi (mặc định 5 năm)
    /// trong bộ nhớ đệm nên không tốn thêm lần gọi nguồn.
    /// </summary>
    internal const int IndicatorHistoryMonths = 36;

    /// <summary>Thẻ kịch bản hiện tại trên các phiên ĐÃ đóng (bỏ nến đang hình thành); chuỗi chưa điều chỉnh hoặc quá ngắn thì thẻ ghi lý do. Không gọi thêm nguồn dữ liệu nào.</summary>
    private CurrentScenario ScenarioCard(string symbol, IReadOnlyList<StockPriceData> prices)
    {
        var closed = FormingBar.DropIfForming(prices.OrderBy(p => p.Date).ToList(), p => p.Date, _time.GetUtcNow());
        return CurrentScenarioBuilder.Build(symbol, closed, _time.GetUtcNow(), ScenarioStatsBuilder.Snapshot);
    }

    /// <summary>Nến của một mã. VN-Index đi qua quy tắc chia hệ số chung (<see cref="IndexBarScaling"/>): ra điểm chỉ số, lệch hệ số thì không có nến (đóng, không đoán).</summary>
    private async Task<List<StockPriceData>> LoadPricesAsync(string symbol, DateTime from, DateTime to, CancellationToken ct)
    {
        var prices = await _marketData.GetHistoricalPricesAsync(symbol, from, to, ct);
        return IndexBarScaling.IsIndexSymbol(symbol) ? IndexBarScaling.ToPoints(prices) ?? new List<StockPriceData>() : prices;
    }

    /// <summary>
    /// <c>months</c> chỉ quyết định phạm vi của các mốc "trong N tháng gần nhất" (hỗ trợ, kháng cự, Fibonacci) và số nến trả về của chuỗi;
    /// chỉ báo được tính trên toàn bộ lịch sử cố định (<see cref="IndicatorHistoryMonths"/>), nên không đổi theo <c>months</c>.
    /// </summary>
    public async Task<TechnicalAnalysisResult> AnalyzeAsync(string symbol, int months = 12, CancellationToken ct = default)
    {
        var to = DateTime.UtcNow;
        var windowFrom = to.AddMonths(-months).Date;
        var prices = await LoadPricesAsync(symbol, to.AddMonths(-Math.Max(months, IndicatorHistoryMonths)), to, ct);
        var windowStart = WindowStart(prices, windowFrom);

        if (prices.Count < 20)
        {
            return new TechnicalAnalysisResult
            {
                Symbol = symbol,
                AnalyzedAt = DateTime.UtcNow,
                DataPoints = prices.Count,
                Adjusted = AdjustedFlag(prices),
                AdjustedAsOf = AdjustedAsOf(prices),
                HistoricalStats = HistoricalStatsBuilder.Current(_time.GetUtcNow()),
                CurrentScenario = ScenarioCard(symbol, prices),
                OverallSignal = "hold",
                OverallSignalVi = "Không đủ dữ liệu"
            };
        }

        var closes = prices.Select(p => p.Close).ToList();
        var volumes = prices.Select(p => (decimal)p.Volume).ToList();
        var current = prices.Last();

        var result = new TechnicalAnalysisResult
        {
            Symbol = symbol,
            AnalyzedAt = DateTime.UtcNow,
            DataPoints = prices.Count,
            Adjusted = AdjustedFlag(prices),
            AdjustedAsOf = AdjustedAsOf(prices),
            HistoricalStats = HistoricalStatsBuilder.Current(_time.GetUtcNow()),
            CurrentScenario = ScenarioCard(symbol, prices),
            CurrentPrice = current.Close,
            CurrentVolume = current.Volume
        };

        // Ứng viên mô hình (Cốc tay cầm): chỉ trên chuỗi ĐÃ điều chỉnh (chia tách/thưởng chưa điều chỉnh sẽ vẽ ra một "cốc" giả), và chỉ trên các phiên đã đóng.
        if (result.Adjusted == true)
        {
            var closed = FormingBar.DropIfForming(prices.OrderBy(p => p.Date).ToList(), p => p.Date, _time.GetUtcNow());
            var cup = CupWithHandleDetector.Detect(closed);
            if (cup != null) result.PatternCandidates.Add(cup);
            result.TrapEvents.AddRange(TrapDetector.Detect(closed));
        }

        // Price change (vs previous day)
        if (prices.Count >= 2)
        {
            var prev = prices[prices.Count - 2].Close;
            result.PriceChange = current.Close - prev;
            result.PriceChangePercent = prev != 0 ? (result.PriceChange / prev) * 100 : 0;
        }

        // --- EMA ---
        result.Ema20 = CalculateEma(closes, 20);
        result.Ema50 = CalculateEma(closes, 50);
        result.Ema200 = CalculateEma(closes, 200);

        // --- SMA, đỉnh/đáy 52 tuần, kênh Donchian, Trend Template: cùng hàm với chuỗi nên phần tử cuối của chuỗi bằng giá trị này.
        // Chỉ trên chuỗi ĐÃ điều chỉnh (như bộ dò mô hình): ngày chia tách/thưởng chưa điều chỉnh là một cú tụt giả làm sai mọi mức này. ---
        if (result.Adjusted == true)
        {
            var highsAll = prices.Select(p => p.High).ToList();
            var lowsAll = prices.Select(p => p.Low).ToList();
            result.Sma50 = PriceStructure.Sma(closes, 50).LastOrDefault();
            result.Sma150 = PriceStructure.Sma(closes, 150).LastOrDefault();
            result.Sma200 = PriceStructure.Sma(closes, 200).LastOrDefault();
            (result.Week52High, result.Week52Low) = PriceStructure.Week52(highsAll, lowsAll);
            if (result.Week52High is > 0) result.PctBelowWeek52High = Math.Round((result.Week52High.Value - current.Close) / result.Week52High.Value * 100, 2);
            if (result.Week52Low is > 0) result.PctAboveWeek52Low = Math.Round((current.Close / result.Week52Low.Value - 1) * 100, 2);
            result.Donchian20High = PriceStructure.PriorHighest(highsAll, 20).LastOrDefault();
            result.Donchian20Low = PriceStructure.PriorLowest(lowsAll, 20).LastOrDefault();
            result.Donchian55High = PriceStructure.PriorHighest(highsAll, 55).LastOrDefault();
            result.Donchian55Low = PriceStructure.PriorLowest(lowsAll, 55).LastOrDefault();
            result.ExitLow10 = PriceStructure.PriorLowest(lowsAll, 10).LastOrDefault();
            result.TrendTemplate = TrendTemplateBuilder.Build(closes, highsAll, lowsAll);
        }
        else
        {
            result.TrendTemplate = TrendTemplateBuilder.Unadjusted(closes.Count);
        }

        if (result.Ema20.HasValue && result.Ema50.HasValue)
        {
            result.EmaTrend = result.Ema20 > result.Ema50 ? "bullish" : "bearish";
        }

        // --- RSI(14) ---
        result.Rsi14 = CalculateRsi(closes, 14);
        if (result.Rsi14.HasValue)
        {
            result.RsiSignal = result.Rsi14 switch
            {
                <= 30 => "oversold",
                >= 70 => "overbought",
                _ => "neutral"
            };
        }

        // --- MACD(12, 26, 9) ---
        var (macdLine, signalLine, histogram) = CalculateMacd(closes, 12, 26, 9);
        result.MacdLine = macdLine;
        result.SignalLine = signalLine;
        result.MacdHistogram = histogram;

        if (macdLine.HasValue && signalLine.HasValue)
        {
            // Check for crossover
            var prevMacd = CalculateMacdAt(closes.Take(closes.Count - 1).ToList(), 12, 26, 9);
            if (prevMacd.macd.HasValue && prevMacd.signal.HasValue)
            {
                bool wasBelowSignal = prevMacd.macd < prevMacd.signal;
                bool isAboveSignal = macdLine > signalLine;

                if (wasBelowSignal && isAboveSignal)
                    result.MacdSignal = "buy";
                else if (!wasBelowSignal && !isAboveSignal)
                    result.MacdSignal = "sell";
                else
                    result.MacdSignal = macdLine > signalLine ? "buy" : "sell";
            }
        }

        // --- Volume ---
        if (volumes.Count >= 20)
        {
            result.AvgVolume20 = VolumeSmaSeries(volumes, 20).Last();

            if (result.AvgVolume20 > 0)
            {
                result.VolumeRatio = (decimal)current.Volume / result.AvgVolume20.Value;
                result.VolumeSignal = result.VolumeRatio switch
                {
                    >= 2.0m => "spike",
                    >= 1.3m => "high",
                    >= 0.7m => "normal",
                    _ => "low"
                };
            }
        }

        // --- Support / Resistance (swing high/low) ---
        // Chỉ trong khoảng `months` được xin (phần cuối của lịch sử), không phải toàn bộ lịch sử dùng cho chỉ báo
        var (supports, resistances) = CalculateSwingLevels(closes.Skip(windowStart).ToList());
        result.SupportLevels = supports.Where(s => s < current.Close).OrderByDescending(s => s).Take(3).ToList();
        result.ResistanceLevels = resistances.Where(r => r > current.Close).OrderBy(r => r).Take(3).ToList();

        // --- Fibonacci Retracement / Extension ---
        result.Fibonacci = CalculateFibonacciLevels(supports, resistances);

        // --- Bollinger Bands(20, 2) ---
        var (bbMiddle, bbUpper, bbLower) = CalculateBollingerBands(closes, 20, 2m);
        result.BollingerMiddle = bbMiddle;
        result.BollingerUpper = bbUpper;
        result.BollingerLower = bbLower;

        if (bbMiddle.HasValue && bbUpper.HasValue && bbLower.HasValue)
        {
            var bandwidth = bbMiddle.Value > 0
                ? (bbUpper.Value - bbLower.Value) / bbMiddle.Value * 100
                : 0;
            result.BollingerBandwidth = Math.Round(bandwidth, 2);

            var range = bbUpper.Value - bbLower.Value;
            result.BollingerPercentB = range > 0
                ? Math.Round((current.Close - bbLower.Value) / range, 3)
                : 0.5m;

            // Signal: squeeze when bandwidth < 4%, breakout when price outside bands
            if (bandwidth < 4m)
                result.BollingerSignal = "squeeze";
            else if (current.Close > bbUpper.Value)
                result.BollingerSignal = "breakout_up";
            else if (current.Close < bbLower.Value)
                result.BollingerSignal = "breakout_down";
            else
                result.BollingerSignal = "neutral";
        }

        // --- ATR(14) ---
        var highs = prices.Select(p => p.High).ToList();
        var lows = prices.Select(p => p.Low).ToList();
        var atr = CalculateAtr(highs, lows, closes, 14);
        result.Atr14 = atr;

        if (atr.HasValue && current.Close > 0)
            result.AtrPercent = Math.Round(atr.Value / current.Close * 100, 2);

        // --- EMA(21) for MA Trailing Stop ---
        result.Ema21 = CalculateEma(closes, 21);

        // --- Highest High / Lowest Low (22-period, for Chandelier Exit) ---
        if (highs.Count >= 22)
        {
            var last22Highs = highs.TakeLast(22);
            var last22Lows = lows.TakeLast(22);
            result.HighestHigh22 = last22Highs.Max();
            result.LowestLow22 = last22Lows.Min();
        }

        // --- Stochastic Oscillator (14, 3, 3) ---
        var (stochK, stochD) = CalculateStochastic(highs, lows, closes, 14, 3);
        result.StochasticK = stochK;
        result.StochasticD = stochD;

        if (stochK.HasValue)
        {
            result.StochasticSignal = stochK.Value switch
            {
                <= 20 => "oversold",
                >= 80 => "overbought",
                _ => "neutral"
            };
        }

        // --- ADX (14) + DI ---
        var (adx, plusDi, minusDi) = CalculateAdx(highs, lows, closes, 14);
        result.Adx14 = adx;
        result.PlusDi = plusDi;
        result.MinusDi = minusDi;

        if (adx.HasValue)
        {
            result.AdxSignal = adx.Value switch
            {
                >= 40 => "strong_trend",
                >= 25 => "trending",
                < 20 => "sideway",
                _ => "neutral"
            };
        }

        // --- OBV (On-Balance Volume) ---
        var (obv, obvTrend) = CalculateObv(closes, volumes);
        result.Obv = obv;
        result.ObvSignal = obvTrend ?? "neutral";

        // --- MFI (14) ---
        result.Mfi14 = CalculateMfi(highs, lows, closes, volumes, 14);
        if (result.Mfi14.HasValue)
        {
            result.MfiSignal = result.Mfi14.Value switch
            {
                <= 20 => "oversold",
                >= 80 => "overbought",
                _ => "neutral"
            };
        }

        // --- Market Condition Classifier (ADX-based) ---
        var (marketCond, marketCondVi, suggestedStrategy) = ClassifyMarketCondition(result.Adx14, result.AdxSignal);
        result.MarketCondition = marketCond;
        result.MarketConditionVi = marketCondVi;
        result.SuggestedStrategy = suggestedStrategy;

        // --- Divergence Detection (RSI & MACD vs Price) ---
        var (rsiDiv, macdDiv) = DetectDivergence(closes, highs, lows, volumes, 50);
        result.RsiDivergence = rsiDiv;
        result.MacdDivergence = macdDiv;

        // Composite divergence signal: RSI takes priority, then MACD
        var primaryDiv = rsiDiv ?? macdDiv;
        if (primaryDiv != null)
        {
            result.DivergenceSignal = primaryDiv == "bullish" ? "bullish_divergence" : "bearish_divergence";
            result.DivergenceSignalVi = primaryDiv == "bullish" ? "Phân kỳ tăng" : "Phân kỳ giảm";
        }

        // --- Overall Signal (10 indicators) ---
        int bullish = 0, bearish = 0, neutral = 0;

        // 1. EMA trend
        if (result.EmaTrend == "bullish") bullish++; else if (result.EmaTrend == "bearish") bearish++; else neutral++;

        // 2. RSI
        if (result.RsiSignal == "oversold") bullish++; else if (result.RsiSignal == "overbought") bearish++; else neutral++;

        // 3. MACD
        if (result.MacdSignal == "buy") bullish++; else if (result.MacdSignal == "sell") bearish++; else neutral++;

        // 4. Volume (high volume confirms trend direction)
        if (result.VolumeSignal is "spike" or "high")
        {
            if (result.PriceChangePercent > 0) bullish++; else bearish++;
        }
        else neutral++;

        // 5. Bollinger Bands
        if (result.BollingerSignal == "breakout_up") bullish++;
        else if (result.BollingerSignal == "breakout_down") bearish++;
        else neutral++;

        // 6. ATR — high volatility (ATR% > 3%) is bearish (risky), low is neutral
        if (result.AtrPercent.HasValue && result.AtrPercent > 3m) bearish++;
        else neutral++;

        // 7. Stochastic
        if (result.StochasticSignal == "oversold") bullish++;
        else if (result.StochasticSignal == "overbought") bearish++;
        else neutral++;

        // 8. ADX + DI direction (ADX measures strength, DI determines direction)
        if (result.AdxSignal is "trending" or "strong_trend" && result.PlusDi.HasValue && result.MinusDi.HasValue)
        {
            if (result.PlusDi > result.MinusDi) bullish++; else bearish++;
        }
        else neutral++;

        // 9. OBV
        if (result.ObvSignal == "rising") bullish++;
        else if (result.ObvSignal == "falling") bearish++;
        else neutral++;

        // 10. MFI
        if (result.MfiSignal == "oversold") bullish++;
        else if (result.MfiSignal == "overbought") bearish++;
        else neutral++;

        result.BullishCount = bullish;
        result.BearishCount = bearish;
        result.NeutralCount = neutral;

        (result.OverallSignal, result.OverallSignalVi) = (bullish, bearish) switch
        {
            ( >= 6, _) => ("strong_buy", "Mua mạnh"),
            ( >= 4, _) when bearish <= 3 => ("buy", "Mua"),
            (_, >= 6) => ("strong_sell", "Bán mạnh"),
            (_, >= 4) when bullish <= 3 => ("sell", "Bán"),
            _ => ("hold", "Chờ")
        };

        // --- Confluence Score (weighted multi-indicator) ---
        result.ConfluenceScore = CalculateConfluenceScore(result);

        // --- Trade Suggestion ---
        // Cắt lỗ = max(hỗ trợ thứ 2, vào − 2 × ATR14); không hợp lệ thì không gợi ý (xem TradeSuggestionCalculator)
        var suggestion = TradeSuggestionCalculator.Build(result.SupportLevels, result.ResistanceLevels, result.Atr14);
        if (suggestion != null)
        {
            result.SuggestedEntry = suggestion.Entry;
            result.SuggestedStopLoss = suggestion.StopLoss;
            result.SuggestedTarget = suggestion.Target;
            result.RiskRewardRatio = suggestion.RiskReward;
            result.SuggestedStopLossMethod = suggestion.StopLossMethod;
        }

        return result;
    }

    /// <summary>
    /// Chuỗi chỉ báo theo từng phiên cho biểu đồ. Dùng CÙNG khoảng giá và CÙNG các hàm tính với
    /// <see cref="AnalyzeAsync"/> (scalar là phần tử cuối của chuỗi), nên đường vẽ khớp thẻ.
    /// Dưới 20 phiên: trả đủ nến, mọi chuỗi chỉ báo toàn null.
    /// </summary>
    public async Task<TechnicalSeriesResult> GetSeriesAsync(string symbol, int months = 12, CancellationToken ct = default)
    {
        var to = DateTime.UtcNow;
        var windowFrom = to.AddMonths(-months).Date;
        var prices = await LoadPricesAsync(symbol, to.AddMonths(-Math.Max(months, IndicatorHistoryMonths)), to, ct);
        var n = prices.Count;

        var closes = prices.Select(p => p.Close).ToList();
        var highs = prices.Select(p => p.High).ToList();
        var lows = prices.Select(p => p.Low).ToList();
        var volumes = prices.Select(p => (decimal)p.Volume).ToList();

        var result = new TechnicalSeriesResult
        {
            Symbol = symbol,
            Adjusted = AdjustedFlag(prices),
            AdjustedAsOf = AdjustedAsOf(prices),
            Dates = prices.Select(p => p.Date).ToList(),
            Open = prices.Select(p => p.Open).ToList(),
            High = highs,
            Low = lows,
            Close = closes,
            Volume = prices.Select(p => p.Volume).ToList(),
        };

        if (n < 20)
        {
            result.Ema20 = NullSeries(n); result.Ema50 = NullSeries(n); result.Ema200 = NullSeries(n);
            result.BollingerUpper = NullSeries(n); result.BollingerMiddle = NullSeries(n); result.BollingerLower = NullSeries(n);
            result.Rsi14 = NullSeries(n); result.StochK = NullSeries(n); result.StochD = NullSeries(n);
            result.MacdLine = NullSeries(n); result.MacdSignal = NullSeries(n); result.MacdHistogram = NullSeries(n);
            result.Adx = NullSeries(n); result.PlusDi = NullSeries(n); result.MinusDi = NullSeries(n);
            result.Atr14 = NullSeries(n); result.Obv = NullSeries(n); result.Mfi14 = NullSeries(n);
            result.VolumeSma20 = NullSeries(n);
            result.Sma50 = NullSeries(n); result.Sma150 = NullSeries(n); result.Sma200 = NullSeries(n);
            result.Donchian20High = NullSeries(n); result.Donchian20Low = NullSeries(n);
            result.Donchian55High = NullSeries(n); result.Donchian55Low = NullSeries(n); result.ExitLow10 = NullSeries(n);
            return SliceSeries(result, WindowStart(prices, windowFrom));
        }

        result.Ema20 = EmaSeries(closes, 20);
        result.Ema50 = EmaSeries(closes, 50);
        result.Ema200 = EmaSeries(closes, 200);
        (result.BollingerMiddle, result.BollingerUpper, result.BollingerLower) = BollingerSeries(closes, 20, 2m);
        result.Rsi14 = RsiSeriesFull(closes, 14);
        (result.StochK, result.StochD) = StochasticSeries(highs, lows, closes, 14, 3);
        (result.MacdLine, result.MacdSignal, result.MacdHistogram) = MacdSeries(closes, 12, 26, 9);
        (result.Adx, result.PlusDi, result.MinusDi) = AdxSeries(highs, lows, closes, 14);
        result.Atr14 = AtrSeries(highs, lows, closes, 14);
        result.Obv = ObvSeries(closes, volumes);
        result.Mfi14 = MfiSeries(highs, lows, closes, volumes, 14);
        result.VolumeSma20 = VolumeSmaSeries(volumes, 20);
        if (result.Adjusted == true)   // như bộ dò mô hình: chuỗi chưa điều chỉnh có cú tụt giả ở ngày không hưởng quyền nên không tính các mức dài hạn
        {
            result.Sma50 = PriceStructure.Sma(closes, 50);
            result.Sma150 = PriceStructure.Sma(closes, 150);
            result.Sma200 = PriceStructure.Sma(closes, 200);
            result.Donchian20High = PriceStructure.PriorHighest(highs, 20);
            result.Donchian20Low = PriceStructure.PriorLowest(lows, 20);
            result.Donchian55High = PriceStructure.PriorHighest(highs, 55);
            result.Donchian55Low = PriceStructure.PriorLowest(lows, 55);
            result.ExitLow10 = PriceStructure.PriorLowest(lows, 10);
        }
        else
        {
            result.Sma50 = NullSeries(n); result.Sma150 = NullSeries(n); result.Sma200 = NullSeries(n);
            result.Donchian20High = NullSeries(n); result.Donchian20Low = NullSeries(n);
            result.Donchian55High = NullSeries(n); result.Donchian55Low = NullSeries(n); result.ExitLow10 = NullSeries(n);
        }

        // Chỉ trả phần cuối theo khoảng được xin: giá trị đã được tính trên toàn bộ lịch sử nên đầu khoảng không bị trống
        return SliceSeries(result, WindowStart(prices, windowFrom));
    }

    /// <summary>Chỉ số nến đầu tiên có ngày từ <paramref name="windowFrom"/> trở đi; bằng số nến nếu không có nến nào.</summary>
    private static int WindowStart(List<StockPriceData> prices, DateTime windowFrom)
    {
        var i = prices.FindIndex(p => p.Date.Date >= windowFrom);
        return i < 0 ? prices.Count : i;
    }

    /// <summary>Cắt mọi mảng cùng độ dài của chuỗi từ chỉ số <paramref name="start"/> trở đi (các thuộc tính vô hướng giữ nguyên).</summary>
    private static TechnicalSeriesResult SliceSeries(TechnicalSeriesResult r, int start)
    {
        if (start <= 0) return r;
        List<T> Cut<T>(List<T> list) => list.Skip(start).ToList();
        r.Dates = Cut(r.Dates); r.Open = Cut(r.Open); r.High = Cut(r.High); r.Low = Cut(r.Low); r.Close = Cut(r.Close); r.Volume = Cut(r.Volume);
        r.Ema20 = Cut(r.Ema20); r.Ema50 = Cut(r.Ema50); r.Ema200 = Cut(r.Ema200);
        r.BollingerUpper = Cut(r.BollingerUpper); r.BollingerMiddle = Cut(r.BollingerMiddle); r.BollingerLower = Cut(r.BollingerLower);
        r.Rsi14 = Cut(r.Rsi14); r.StochK = Cut(r.StochK); r.StochD = Cut(r.StochD);
        r.MacdLine = Cut(r.MacdLine); r.MacdSignal = Cut(r.MacdSignal); r.MacdHistogram = Cut(r.MacdHistogram);
        r.Adx = Cut(r.Adx); r.PlusDi = Cut(r.PlusDi); r.MinusDi = Cut(r.MinusDi);
        r.Atr14 = Cut(r.Atr14); r.Obv = Cut(r.Obv); r.Mfi14 = Cut(r.Mfi14); r.VolumeSma20 = Cut(r.VolumeSma20);
        r.Sma50 = Cut(r.Sma50); r.Sma150 = Cut(r.Sma150); r.Sma200 = Cut(r.Sma200);
        r.Donchian20High = Cut(r.Donchian20High); r.Donchian20Low = Cut(r.Donchian20Low);
        r.Donchian55High = Cut(r.Donchian55High); r.Donchian55Low = Cut(r.Donchian55Low); r.ExitLow10 = Cut(r.ExitLow10);
        return r;
    }

    /// <summary>Cả chuỗi cùng một nguồn nên cờ chung; không có nến thì chưa biết (null), không phải "chưa điều chỉnh".</summary>
    private static bool? AdjustedFlag(List<StockPriceData> prices) =>
        prices.Count == 0 ? null : prices.All(p => p.IsAdjusted);

    /// <summary>Ngày nến cuối của chuỗi đã điều chỉnh đang được phục vụ; null khi chưa điều chỉnh hoặc không có nến.</summary>
    private static DateTime? AdjustedAsOf(List<StockPriceData> prices) =>
        prices.Count > 0 && prices.All(p => p.IsAdjusted) ? prices.Max(p => p.AdjustedAsOf) : null;

    private static List<decimal?> VolumeSmaSeries(List<decimal> volumes, int period)
    {
        var result = NullSeries(volumes.Count);
        for (int i = period - 1; i < volumes.Count; i++)
            result[i] = volumes.GetRange(i - period + 1, period).Average();
        return result;
    }

    // --- Indicator Calculations ---



    private static decimal? CalculateEma(List<decimal> data, int period)
    {
        return EmaSeries(data, period).LastOrDefault();
    }



    private static decimal? CalculateRsi(List<decimal> data, int period)
    {
        return RsiSeriesFull(data, period).LastOrDefault();
    }

    private static (decimal? macd, decimal? signal, decimal? histogram) CalculateMacd(
        List<decimal> data, int fastPeriod, int slowPeriod, int signalPeriod)
    {
        return CalculateMacdAt(data, fastPeriod, slowPeriod, signalPeriod);
    }

    private static (decimal? macd, decimal? signal, decimal? histogram) CalculateMacdAt(
        List<decimal> data, int fastPeriod, int slowPeriod, int signalPeriod)
    {
        var (macd, signal, histogram) = MacdSeries(data, fastPeriod, slowPeriod, signalPeriod);
        return (macd.LastOrDefault(), signal.LastOrDefault(), histogram.LastOrDefault());
    }

    /// <summary>
    /// MACD từng phiên. Đường MACD là hiệu hai EMA đã làm tròn, signal là EMA của chuỗi đó — đúng như
    /// scalar. Chỉ có giá trị từ phiên thứ `slow + signal` (cùng ngưỡng với scalar).
    /// </summary>
    private static (List<decimal?> macd, List<decimal?> signal, List<decimal?> histogram) MacdSeries(
        List<decimal> data, int fastPeriod, int slowPeriod, int signalPeriod)
    {
        var macd = NullSeries(data.Count);
        var signal = NullSeries(data.Count);
        var histogram = NullSeries(data.Count);
        if (data.Count < slowPeriod + signalPeriod) return (macd, signal, histogram);

        var fast = EmaSeries(data, fastPeriod);
        var slow = EmaSeries(data, slowPeriod);

        // macdValues[k] ứng với phiên (slowPeriod - 1 + k)
        var macdValues = new List<decimal>();
        for (int i = slowPeriod - 1; i < data.Count; i++)
            macdValues.Add(fast[i]!.Value - slow[i]!.Value);

        var signalEma = EmaSeries(macdValues, signalPeriod);
        for (int k = 0; k < macdValues.Count; k++)
        {
            var index = slowPeriod - 1 + k;
            if (index < slowPeriod + signalPeriod - 1 || !signalEma[k].HasValue) continue;

            macd[index] = Math.Round(macdValues[k], 0);
            signal[index] = signalEma[k];
            histogram[index] = Math.Round(macdValues[k] - signalEma[k]!.Value, 0);
        }

        return (macd, signal, histogram);
    }

    private static (decimal? middle, decimal? upper, decimal? lower) CalculateBollingerBands(
        List<decimal> data, int period, decimal multiplier)
    {
        var (middle, upper, lower) = BollingerSeries(data, period, multiplier);
        return (middle.LastOrDefault(), upper.LastOrDefault(), lower.LastOrDefault());
    }

    private static (List<decimal?> middle, List<decimal?> upper, List<decimal?> lower) BollingerSeries(
        List<decimal> data, int period, decimal multiplier)
    {
        var middle = NullSeries(data.Count);
        var upper = NullSeries(data.Count);
        var lower = NullSeries(data.Count);

        for (int i = period - 1; i < data.Count; i++)
        {
            var window = data.GetRange(i - period + 1, period);
            var mean = window.Average();
            var sma = Math.Round(mean, 0);

            var variance = window.Average(p => (p - mean) * (p - mean));
            var stddev = (decimal)Math.Sqrt((double)variance);

            middle[i] = sma;
            upper[i] = Math.Round(sma + multiplier * stddev, 0);
            lower[i] = Math.Round(sma - multiplier * stddev, 0);
        }

        return (middle, upper, lower);
    }

    private static decimal? CalculateAtr(List<decimal> highs, List<decimal> lows, List<decimal> closes, int period)
    {
        return AtrSeries(highs, lows, closes, period).LastOrDefault();
    }


    private static (List<decimal> supports, List<decimal> resistances) CalculateSwingLevels(List<decimal> closes)
    {
        var supports = new List<decimal>();
        var resistances = new List<decimal>();

        if (closes.Count < 5) return (supports, resistances);

        // Use window of 5 to find local min/max
        for (int i = 2; i < closes.Count - 2; i++)
        {
            var center = closes[i];
            var left1 = closes[i - 1];
            var left2 = closes[i - 2];
            var right1 = closes[i + 1];
            var right2 = closes[i + 2];

            // Swing low (support)
            if (center <= left1 && center <= left2 && center <= right1 && center <= right2)
                supports.Add(center);

            // Swing high (resistance)
            if (center >= left1 && center >= left2 && center >= right1 && center >= right2)
                resistances.Add(center);
        }

        // Deduplicate (cluster nearby levels within 2%)
        supports = ClusterLevels(supports);
        resistances = ClusterLevels(resistances);

        return (supports, resistances);
    }

    private static List<decimal> ClusterLevels(List<decimal> levels)
    {
        if (levels.Count == 0) return levels;

        var sorted = levels.OrderBy(l => l).ToList();
        var clustered = new List<decimal> { sorted[0] };

        for (int i = 1; i < sorted.Count; i++)
        {
            var last = clustered.Last();
            // If within 2%, merge (take average)
            if (last > 0 && Math.Abs(sorted[i] - last) / last < 0.02m)
            {
                clustered[clustered.Count - 1] = (last + sorted[i]) / 2;
            }
            else
            {
                clustered.Add(sorted[i]);
            }
        }

        return clustered;
    }

    // --- Stochastic Oscillator (%K, %D) — Slow Stochastic ---
    private static (decimal? k, decimal? d) CalculateStochastic(
        List<decimal> highs, List<decimal> lows, List<decimal> closes, int kPeriod, int dPeriod)
    {
        var (k, d) = StochasticSeries(highs, lows, closes, kPeriod, dPeriod);
        return (k.LastOrDefault(), d.LastOrDefault());
    }

    private static (List<decimal?> k, List<decimal?> d) StochasticSeries(
        List<decimal> highs, List<decimal> lows, List<decimal> closes, int kPeriod, int dPeriod)
    {
        var kResult = NullSeries(closes.Count);
        var dResult = NullSeries(closes.Count);

        // Need kPeriod + 2*(dPeriod-1) data points: kPeriod for first raw%K, dPeriod-1 for slow%K, dPeriod-1 for %D
        int minRequired = kPeriod + 2 * dPeriod - 1;
        if (closes.Count < minRequired) return (kResult, dResult);

        // Raw %K từng phiên từ phiên (kPeriod - 1)
        var rawKs = new decimal[closes.Count];
        for (int i = kPeriod - 1; i < closes.Count; i++)
        {
            var highestHigh = decimal.MinValue;
            var lowestLow = decimal.MaxValue;
            for (int j = i - kPeriod + 1; j <= i; j++)
            {
                if (highs[j] > highestHigh) highestHigh = highs[j];
                if (lows[j] < lowestLow) lowestLow = lows[j];
            }

            var range = highestHigh - lowestLow;
            rawKs[i] = range > 0 ? (closes[i] - lowestLow) / range * 100 : 50m;
        }

        // Slow %K = SMA(dPeriod) của raw %K
        var slowKs = new decimal[closes.Count];
        for (int i = kPeriod + dPeriod - 2; i < closes.Count; i++)
        {
            decimal sum = 0;
            for (int j = i - dPeriod + 1; j <= i; j++) sum += rawKs[j];
            slowKs[i] = sum / dPeriod;
        }

        // %K = slow %K; %D = SMA(dPeriod) của slow %K
        for (int i = minRequired - 1; i < closes.Count; i++)
        {
            kResult[i] = Math.Round(slowKs[i], 1);
            decimal sum = 0;
            for (int j = i - dPeriod + 1; j <= i; j++) sum += slowKs[j];
            dResult[i] = Math.Round(sum / dPeriod, 1);
        }

        return (kResult, dResult);
    }

    // --- ADX (Average Directional Index) + DI ---
    private static (decimal? adx, decimal? plusDi, decimal? minusDi) CalculateAdx(
        List<decimal> highs, List<decimal> lows, List<decimal> closes, int period)
    {
        var (adx, plusDi, minusDi) = AdxSeries(highs, lows, closes, period);
        return (adx.LastOrDefault(), plusDi.LastOrDefault(), minusDi.LastOrDefault());
    }


    // --- OBV (On-Balance Volume) ---
    private static List<decimal?> ObvSeries(List<decimal> closes, List<decimal> volumes)
    {
        var result = NullSeries(closes.Count);
        decimal obv = 0;
        for (int i = 1; i < closes.Count; i++)
        {
            if (closes[i] > closes[i - 1])
                obv += volumes[i];
            else if (closes[i] < closes[i - 1])
                obv -= volumes[i];

            if (i >= 19) result[i] = obv;
        }
        return result;
    }

    private static (decimal? obv, string? signal) CalculateObv(List<decimal> closes, List<decimal> volumes)
    {
        if (closes.Count < 20) return (null, null);

        var obv = ObvSeries(closes, volumes).Last();

        // Determine recent trend: net OBV change over last 10 periods
        decimal obvRecent = 0;
        int startIdx = closes.Count - 10;
        for (int i = startIdx + 1; i < closes.Count; i++)
        {
            if (closes[i] > closes[i - 1])
                obvRecent += volumes[i];
            else if (closes[i] < closes[i - 1])
                obvRecent -= volumes[i];
        }

        string signal = obvRecent > 0 ? "rising" : obvRecent < 0 ? "falling" : "neutral";

        return (obv, signal);
    }

    // --- MFI (Money Flow Index) ---
    private static decimal? CalculateMfi(
        List<decimal> highs, List<decimal> lows, List<decimal> closes, List<decimal> volumes, int period)
    {
        return MfiSeries(highs, lows, closes, volumes, period).LastOrDefault();
    }

    private static List<decimal?> MfiSeries(
        List<decimal> highs, List<decimal> lows, List<decimal> closes, List<decimal> volumes, int period)
    {
        var result = NullSeries(closes.Count);

        // Typical Price = (H + L + C) / 3; Raw Money Flow = TP * Volume
        // Positive MF = tổng raw MF khi TP > TP trước; Negative MF = khi TP < TP trước
        // MFI = 100 - (100 / (1 + MF Ratio)) trên cửa sổ `period` phiên
        for (int end = period; end < closes.Count; end++)
        {
            decimal posFlow = 0, negFlow = 0;

            for (int i = end - period + 1; i <= end; i++)
            {
                var tp = (highs[i] + lows[i] + closes[i]) / 3;
                var prevTp = (highs[i - 1] + lows[i - 1] + closes[i - 1]) / 3;
                var rawMf = tp * volumes[i];

                if (tp > prevTp)
                    posFlow += rawMf;
                else if (tp < prevTp)
                    negFlow += rawMf;
            }

            if (negFlow == 0) { result[end] = 100; continue; }
            var mfRatio = posFlow / negFlow;
            result[end] = Math.Round(100 - (100 / (1 + mfRatio)), 1);
        }

        return result;
    }

    // --- Confluence Score (0-100, weighted across 5 categories) ---
    private static decimal? CalculateConfluenceScore(TechnicalAnalysisResult r)
    {
        // Need at least EMA + RSI to compute a meaningful score
        if (!r.Ema20.HasValue || !r.Rsi14.HasValue) return null;

        // Trend (30%): EMA trend + ADX direction
        decimal trendScore = 50;
        if (r.EmaTrend == "bullish") trendScore += 15;
        else if (r.EmaTrend == "bearish") trendScore -= 15;

        if (r.AdxSignal is "trending" or "strong_trend" && r.PlusDi.HasValue && r.MinusDi.HasValue)
        {
            if (r.PlusDi > r.MinusDi) trendScore += 20;
            else trendScore -= 20;
        }
        trendScore = Math.Clamp(trendScore, 0, 100);

        // Momentum (25%): RSI + MACD + Stochastic — use raw values for directional strength
        var momentumScores = new List<decimal>();

        if (r.Rsi14.HasValue)
            momentumScores.Add(r.Rsi14.Value); // RSI 0-100 directly maps to bearish-bullish

        if (r.MacdSignal != null)
        {
            momentumScores.Add(r.MacdSignal switch
            {
                "buy" => 75,
                "sell" => 25,
                _ => 50
            });
        }
        if (r.StochasticK.HasValue)
            momentumScores.Add(r.StochasticK.Value); // %K 0-100 directly maps

        decimal momentumScore = momentumScores.Count > 0 ? momentumScores.Average() : 50;

        // Volume (20%): OBV + MFI + Volume ratio
        var volumeScores = new List<decimal>();

        if (r.ObvSignal != null)
        {
            volumeScores.Add(r.ObvSignal switch
            {
                "rising" => 80,
                "falling" => 20,
                _ => 50
            });
        }
        if (r.Mfi14.HasValue)
            volumeScores.Add(r.Mfi14.Value); // MFI 0-100 directly maps to bearish-bullish
        if (r.VolumeSignal != null)
        {
            if (r.VolumeSignal is "spike" or "high")
                volumeScores.Add(r.PriceChangePercent > 0 ? 75 : 25);
            else if (r.VolumeSignal == "low")
                volumeScores.Add(40);
            else
                volumeScores.Add(50);
        }
        decimal volumeScore = volumeScores.Count > 0 ? volumeScores.Average() : 50;

        // Volatility (15%): Bollinger + ATR
        var volatilityScores = new List<decimal>();

        if (r.BollingerSignal != null)
        {
            volatilityScores.Add(r.BollingerSignal switch
            {
                "breakout_up" => 75,
                "breakout_down" => 25,
                _ => 50
            });
        }
        if (r.AtrPercent.HasValue)
        {
            volatilityScores.Add(r.AtrPercent.Value switch
            {
                > 3m => 30, // high volatility = risky
                > 2m => 50,
                _ => 60    // low volatility = favorable
            });
        }
        decimal volatilityScore = volatilityScores.Count > 0 ? volatilityScores.Average() : 50;

        // Price Position (10%): Bollinger %B — high = bullish (near upper band), low = bearish
        decimal positionScore = 50;
        if (r.BollingerPercentB.HasValue)
        {
            // Map %B (0-1) to score (0-100): direct correlation with bullish strength
            positionScore = Math.Clamp(r.BollingerPercentB.Value * 100, 0, 100);
        }

        // Weighted total
        var score = trendScore * 0.30m
                  + momentumScore * 0.25m
                  + volumeScore * 0.20m
                  + volatilityScore * 0.15m
                  + positionScore * 0.10m;

        return Math.Round(Math.Clamp(score, 0, 100), 1);
    }

    // --- Market Condition Classifier ---
    private static (string condition, string conditionVi, string strategy) ClassifyMarketCondition(
        decimal? adx, string? adxSignal)
    {
        if (!adx.HasValue)
            return ("unknown", "Chưa xác định", "");

        return adx.Value switch
        {
            >= 40 => ("strong_trend", "Xu hướng rất mạnh", "Trend Following (mạnh)"),
            >= 25 => ("trending", "Có xu hướng", "Trend Following"),
            _ => ("sideway", "Đi ngang", "Mean Reversion")
        };
    }

    // --- Divergence Detection (RSI & MACD vs Price) ---
    private static (string? rsiDivergence, string? macdDivergence) DetectDivergence(
        List<decimal> closes, List<decimal> highs, List<decimal> lows, List<decimal> volumes, int lookback)
    {
        if (closes.Count < lookback + 14) return (null, null); // Need enough data for RSI/MACD + lookback

        // Calculate RSI series for the lookback window
        var rsiSeries = CalculateRsiSeries(closes, 14, lookback);

        // Calculate MACD histogram series for the lookback window
        var macdHistSeries = CalculateMacdHistogramSeries(closes, 12, 26, 9, lookback);

        // Find swing lows and swing highs in the lookback window
        var recentCloses = closes.TakeLast(lookback).ToList();
        var swingLows = FindSwingPoints(recentCloses, isLow: true);
        var swingHighs = FindSwingPoints(recentCloses, isLow: false);

        // Filter: swing points must be at least 5 bars apart and have meaningful price difference (>= 0.5%)
        swingLows = FilterSwingPoints(swingLows, recentCloses);
        swingHighs = FilterSwingPoints(swingHighs, recentCloses);

        string? rsiDiv = null;
        string? macdDiv = null;

        // RSI Divergence
        if (rsiSeries.Count >= lookback && swingLows.Count >= 2)
        {
            var (lo1Idx, lo1Price) = swingLows[swingLows.Count - 2];
            var (lo2Idx, lo2Price) = swingLows[swingLows.Count - 1];

            // Bullish: price lower low, RSI higher low
            if (lo2Price < lo1Price && rsiSeries[lo2Idx] > rsiSeries[lo1Idx])
                rsiDiv = "bullish";
        }

        if (rsiDiv == null && rsiSeries.Count >= lookback && swingHighs.Count >= 2)
        {
            var (hi1Idx, hi1Price) = swingHighs[swingHighs.Count - 2];
            var (hi2Idx, hi2Price) = swingHighs[swingHighs.Count - 1];

            // Bearish: price higher high, RSI lower high
            if (hi2Price > hi1Price && rsiSeries[hi2Idx] < rsiSeries[hi1Idx])
                rsiDiv = "bearish";
        }

        // MACD Divergence
        if (macdHistSeries.Count >= lookback && swingLows.Count >= 2)
        {
            var (lo1Idx, lo1Price) = swingLows[swingLows.Count - 2];
            var (lo2Idx, lo2Price) = swingLows[swingLows.Count - 1];

            if (lo2Price < lo1Price && macdHistSeries[lo2Idx] > macdHistSeries[lo1Idx])
                macdDiv = "bullish";
        }

        if (macdDiv == null && macdHistSeries.Count >= lookback && swingHighs.Count >= 2)
        {
            var (hi1Idx, hi1Price) = swingHighs[swingHighs.Count - 2];
            var (hi2Idx, hi2Price) = swingHighs[swingHighs.Count - 1];

            if (hi2Price > hi1Price && macdHistSeries[hi2Idx] < macdHistSeries[hi1Idx])
                macdDiv = "bearish";
        }

        return (rsiDiv, macdDiv);
    }

    /// <summary>Filter swing points: min 5 bars apart and min 0.5% price difference from neighbors.</summary>
    private static List<(int index, decimal price)> FilterSwingPoints(
        List<(int index, decimal price)> points, List<decimal> data)
    {
        if (points.Count < 2) return points;

        var filtered = new List<(int index, decimal price)> { points[0] };
        for (int i = 1; i < points.Count; i++)
        {
            var prev = filtered.Last();
            // Min 5 bars apart
            if (points[i].index - prev.index < 5) continue;
            // Min 0.5% price difference from average price
            var avgPrice = (prev.price + points[i].price) / 2;
            if (avgPrice > 0 && Math.Abs(points[i].price - prev.price) / avgPrice < 0.005m) continue;
            filtered.Add(points[i]);
        }

        return filtered;
    }

    /// <summary>Calculate RSI values for the last N bars of close data.</summary>
    private static List<decimal> CalculateRsiSeries(List<decimal> closes, int period, int lookback)
    {
        var result = new List<decimal>();
        int startFrom = closes.Count - lookback;
        if (startFrom < period + 1) return result;

        for (int end = startFrom; end < closes.Count; end++)
        {
            var subset = closes.Take(end + 1).ToList();
            var rsi = CalculateRsi(subset, period);
            result.Add(rsi ?? 50m);
        }

        return result;
    }

    /// <summary>Calculate MACD histogram values for the last N bars.</summary>
    private static List<decimal> CalculateMacdHistogramSeries(
        List<decimal> closes, int fast, int slow, int signal, int lookback)
    {
        var result = new List<decimal>();
        int startFrom = closes.Count - lookback;
        if (startFrom < slow + signal) return result;

        for (int end = startFrom; end < closes.Count; end++)
        {
            var subset = closes.Take(end + 1).ToList();
            var (_, _, hist) = CalculateMacdAt(subset, fast, slow, signal);
            result.Add(hist ?? 0m);
        }

        return result;
    }

    /// <summary>Find swing low/high points in a price series using 5-bar window.</summary>
    private static List<(int index, decimal price)> FindSwingPoints(List<decimal> data, bool isLow)
    {
        var points = new List<(int index, decimal price)>();
        if (data.Count < 5) return points;

        for (int i = 2; i < data.Count - 2; i++)
        {
            var center = data[i];
            bool isSwing = isLow
                ? center <= data[i - 1] && center <= data[i - 2] && center <= data[i + 1] && center <= data[i + 2]
                : center >= data[i - 1] && center >= data[i - 2] && center >= data[i + 1] && center >= data[i + 2];

            if (isSwing)
                points.Add((i, center));
        }

        return points;
    }

    private static FibonacciLevels? CalculateFibonacciLevels(
        List<decimal> supports, List<decimal> resistances)
    {
        // Need at least one swing low and one swing high
        if (supports.Count == 0 || resistances.Count == 0)
            return null;

        var swingLow = supports.Min();
        var swingHigh = resistances.Max();

        // Swing high must be meaningfully greater than swing low (at least 1% range)
        if (swingHigh <= swingLow)
            return null;

        var rangePercent = (swingHigh - swingLow) / swingHigh * 100;
        if (rangePercent < 1m)
            return null;

        var range = swingHigh - swingLow;

        return new FibonacciLevels
        {
            SwingHigh = Math.Round(swingHigh, 0),
            SwingLow = Math.Round(swingLow, 0),
            Retracement236 = Math.Round(swingLow + range * 0.236m, 0),
            Retracement382 = Math.Round(swingLow + range * 0.382m, 0),
            Retracement500 = Math.Round(swingLow + range * 0.500m, 0),
            Retracement618 = Math.Round(swingLow + range * 0.618m, 0),
            Retracement786 = Math.Round(swingLow + range * 0.786m, 0),
            Extension1272 = Math.Round(swingHigh + range * 0.272m, 0),
            Extension1618 = Math.Round(swingHigh + range * 0.618m, 0)
        };
    }
}
