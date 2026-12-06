using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using InvestmentApp.Application.MarketData.Queries.GetMarketOverview;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Queries.GetSignalSetups;
using InvestmentApp.Application.MarketData.Index;
using InvestmentApp.Application.MarketData.Queries.GetSymbolVsMarket;
using InvestmentApp.Application.MarketData.Queries.GetVnIndexOverview;
using InvestmentApp.Application.MarketData.Queries.GetValuationPicture;
using InvestmentApp.Application.MarketData.Valuation;
using InvestmentApp.Application.MarketData.Queries.GetStockPrice;
using InvestmentApp.Application.MarketData.Queries.GetStockPriceHistory;
using InvestmentApp.Application.MarketData.Queries.GetTechnicalAnalysis;
using InvestmentApp.Application.MarketData.Queries.GetTechnicalSeries;
using InvestmentApp.Application.MarketData.Queries.ScreenStocks;
using InvestmentApp.Application.MarketData.Queries.SearchStocks;
using InvestmentApp.Application.MarketData.Screener;
using MediatR;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol;
using InvestmentApp.Application.MarketData.Queries.GetBatchPrices;
using InvestmentApp.Application.MarketData.Queries.GetMarketIndex;
using InvestmentApp.Application.MarketData.Queries.GetStockDetail;
using InvestmentApp.Application.MarketData.Queries.GetTopFluctuation;
using InvestmentApp.Application.MarketData.Queries.GetTradingHistorySummary;
using InvestmentApp.Application.MarketEvents.Queries.GetMarketEvents;
using ModelContextProtocol.Server;

namespace InvestmentApp.Api.Mcp;

/// <summary>
/// Dữ liệu thị trường công khai và phân tích kỹ thuật cho agent. Mỗi tool bọc đúng query mà
/// <c>MarketDataController</c> đang dùng, không thêm nghiệp vụ. Dữ liệu không gắn với người dùng
/// nên không cần <c>UserId</c>; vẫn đi sau ApiKey scheme của <c>/mcp</c>.
/// </summary>
[McpServerToolType]
public static class MarketDataTools
{
    private const string DateFormat = "yyyy-MM-dd";
    private const int DefaultSeriesLength = 30;
    private const int MinSeriesLength = 5;
    private const int MaxSeriesLength = 120;

    [McpServerTool(Name = "get_stock_price", ReadOnly = true)]
    [Description("Giá hiện tại của một mã chứng khoán (giá, thay đổi, khối lượng, trần/sàn/tham chiếu).")]
    public static async Task<StockPriceDto> GetStockPrice(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct)
        => await mediator.Send(new GetStockPriceQuery { Symbol = NormalizeSymbol(symbol) }, ct);

    [McpServerTool(Name = "get_price_history", ReadOnly = true)]
    [Description("Lịch sử giá theo ngày (mở, cao, thấp, đóng, khối lượng) của một mã. Bỏ trống from/to thì lấy 3 tháng gần nhất. Mỗi dòng có adjusted: true là giá đã điều chỉnh theo sự kiện quyền (cổ tức, thưởng, chia tách), false là chưa.")]
    public static async Task<List<StockPriceHistoryDto>> GetPriceHistory(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct,
        // from/to phải nằm SAU ct và có `= null`: nullable một mình không đủ để schema đánh dấu optional.
        [Description("Từ ngày, dạng YYYY-MM-DD (tùy chọn, mặc định 3 tháng trước).")] string? from = null,
        [Description("Đến ngày, dạng YYYY-MM-DD (tùy chọn, mặc định hôm nay).")] string? to = null)
    {
        var toDate = to is null ? DateTime.UtcNow : ParseDate(to, nameof(to));
        var fromDate = from is null ? toDate.AddMonths(-3) : ParseDate(from, nameof(from));
        return await mediator.Send(new GetStockPriceHistoryQuery
        {
            Symbol = NormalizeSymbol(symbol), From = fromDate, To = toDate
        }, ct);
    }

    [McpServerTool(Name = "get_market_overview", ReadOnly = true)]
    [Description("Tổng quan thị trường: các chỉ số chính (VN-INDEX, HNX-INDEX, UPCOM-INDEX) với điểm số, thay đổi và thanh khoản.")]
    public static async Task<List<MarketOverviewDto>> GetMarketOverview(
        IMediator mediator, CancellationToken ct)
        => await mediator.Send(new GetMarketOverviewQuery(), ct);

    [McpServerTool(Name = "get_vnindex_overview", ReadOnly = true)]
    [Description("Trạng thái VN-Index (khác get_market_overview, vốn liệt kê điểm số các chỉ số): bối cảnh thị trường tính từ nến ngày VN-Index theo quy tắc cố định, kèm sự kiện gần đây ghi cho chỉ số. context: available, state (thuan | nghich | sideways), stateLabel, rule (quy tắc kèm số), banner, asOf (phiên của nến cuối), close (điểm), sma20, sma50, sma20Prev5, vsSma50Pct, return20Pct, drawdownFrom50HighPct, sessions. Quy tắc: thuận = đóng cửa trên MA50 hơn 1% và MA20 dốc lên so với 5 phiên trước, nghịch = dưới MA50 hơn 1% và MA20 dốc xuống, còn lại (kể cả đúng biên) là đi ngang / chưa rõ. available = false (unavailableReason 'Chưa có dữ liệu VN-Index', unavailableCode no-data | stale | short-history | scale-out-of-range | error) nghĩa là KHÔNG có bối cảnh: đừng suy ra trạng thái. events: tối đa 10 sự kiện 30 ngày qua ghi cho VNINDEX (mới trước); vắng thì eventsNote nói chưa có nguồn tin riêng cho chỉ số (nguồn tin hiện chỉ có theo mã cổ phiếu). Đây là bối cảnh quan sát, không phải khuyến nghị, không phải dự báo.")]
    public static async Task<VnIndexOverview> GetVnIndexOverview(IMediator mediator, CancellationToken ct)
        => await mediator.Send(new GetVnIndexOverviewQuery(), ct);

    [McpServerTool(Name = "get_symbol_vs_market", ReadOnly = true)]
    [Description("So MỘT mã với VN-Index trên nến ngày căn theo ngày (chỉ ngày cả hai cùng có nến). Gồm: market (trạng thái VN-Index hiện tại: state thuan | nghich | sideways, stateLabel, banner, asOf); return20 và return60 (stockPct, indexPct, differencePoints = mã trừ chỉ số, điểm %; cần 21 hoặc 61 nến chung); beta (value là beta do nhà cung cấp dữ liệu công bố, source nói rõ, KHÔNG tự tính và KHÔNG phải tương quan); correlation (Pearson của lợi suất ngày trong tối đa 60 phiên gần nhất, sessions = n luôn có, CHỈ có value khi từ 40 lợi suất chung; shown = false thì chưa đủ dữ liệu); relativeStrength20 (changePct = đổi của tỷ lệ giá mã / điểm VN-Index qua 20 phiên; trend manh-hon | tuong-duong | yeu-hon, dải tương đương ±2%); downDays (sessions = số phiên VN-Index giảm hơn 1%; averages chỉ có khi từ 5 phiên: avgStockReturnPct, avgIndexReturnPct); situation = một câu bối cảnh theo luật cố định (trạng thái thị trường × sức mạnh tương đối 20 phiên) kèm disclaimer; rules = quy tắc cố định. Trường vắng mặt nghĩa là chưa đủ dữ liệu, KHÔNG phải 0. available = false kèm unavailableCode: market-unavailable (VN-Index không dùng được: đừng tự suy ra), no-stock-data, stock-stale. Dữ liệu nguồn chỉ khoảng 67 ngày, do đó một số mốc có thể chưa đủ. Đây là bối cảnh so sánh, không phải khuyến nghị và không phải dự báo.")]
    public static async Task<SymbolVsMarket> GetSymbolVsMarket(
        [Description("Mã chứng khoán, ví dụ FPT. Không nhận VN-Index (không so với chính nó).")] string symbol,
        IMediator mediator, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            throw new ArgumentException("Cần nhập mã chứng khoán (symbol), ví dụ FPT.", nameof(symbol));
        return await mediator.Send(new GetSymbolVsMarketQuery { Symbol = NormalizeSymbol(symbol) }, ct);
    }

    [McpServerTool(Name = "search_stocks", ReadOnly = true)]
    [Description("Tìm mã chứng khoán theo mã hoặc tên công ty.")]
    public static async Task<List<StockSearchDto>> SearchStocks(
        [Description("Từ khoá: một phần mã hoặc tên công ty, ví dụ \"fpt\" hoặc \"sữa\".")] string keyword,
        IMediator mediator, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            throw new ArgumentException(
                "Cần nhập từ khoá tìm kiếm (một phần mã hoặc tên công ty), ví dụ \"fpt\".", nameof(keyword));
        return await mediator.Send(new SearchStocksQuery { Keyword = keyword.Trim() }, ct);
    }

    [McpServerTool(Name = "get_technical_analysis", ReadOnly = true)]
    [Description("Phân tích kỹ thuật một mã: EMA, RSI, MACD, Bollinger, ADX, khối lượng, hỗ trợ/kháng cự, Fibonacci, tín hiệu tổng hợp và gợi ý giao dịch (vào lệnh, cắt lỗ, mục tiêu, riskRewardRatio; suggestedStopLossMethod cho biết cắt lỗ (luôn cách giá vào 1–2×ATR khi có ATR) tính theo support2 = hỗ trợ thứ 2, atr2x = vào lệnh − 2×ATR14, atr1x = hỗ trợ thứ 2 sát giá vào hơn 1 ATR nên cắt lỗ bị kéo ra vào lệnh − 1×ATR14, hoặc percent5 = −5% dưới hỗ trợ khi thiếu ATR; không có gợi ý nếu cắt lỗ không hợp lệ; riskRewardRatio dưới 1 là không đủ hấp dẫn). Có EMA200 khi nguồn đủ 200 phiên. Trường adjusted cho biết giá đã điều chỉnh theo sự kiện quyền (true) hay đang dùng nguồn dự phòng chưa điều chỉnh (false). Trường patternCandidates liệt kê ứng viên mô hình giá (hiện có cup-with-handle: cốc tay cầm, tối đa một; rỗng khi không thấy hoặc giá chưa điều chỉnh): ngày đỉnh trái/đáy/vành phải, độ dài và độ sâu cốc, độ dài và độ sâu tay cầm, pivotPrice, distanceToPivotPct (dương = còn dưới pivot), volumeVsAvg50, từng điều kiện (criteria: rule, value, passed, required) và state (forming, near-pivot, broke-out-unconfirmed, broke-out-with-volume); kèm phần nếu sai: stopPrice (ngay dưới đáy tay cầm), riskPct (% mất từ pivot tới cắt lỗ), targetPrice (pivot cộng độ sâu cốc) và rewardRisk (theo R). Chỉ là ứng viên theo ngưỡng mặc định có thể chỉnh, KHÔNG có điểm số hay xác suất, không phải tín hiệu mua; chưa vượt pivot kèm khối lượng thì chưa xác nhận. Trường trapEvents liệt kê các mốc bẫy đã được xác nhận hồi tố (tối đa 12 mốc gần nhất, cũ trước; không có mốc cho 5 phiên gần nhất; rỗng khi giá chưa điều chỉnh): type failed-breakout (đóng cửa vượt đỉnh 20 phiên rồi đóng cửa trở lại dưới pivot trong 5 phiên) hoặc bear-trap (đóng cửa thủng đáy 20 phiên rồi đóng cửa trở lại trên hỗ trợ trong 5 phiên), breakoutDate (nến vượt hoặc thủng), returnDate, confirmedDate (t+5), levelPrice, phần nếu sai gồm stopPrice (cắt lỗ quy ước) và riskPct (% từ mức tới cắt lỗ), và excursionPct (% giá đi xuyên qua mức, đo được). Mốc là xác nhận sau khi đã xảy ra, không phải dự báo; KHÔNG có tần suất, tỉ lệ hay xác suất. Cấu trúc giá dài hạn: sma50/sma150/sma200 (trung bình ĐƠN GIẢN, khác EMA), week52High/week52Low (đỉnh/đáy của 250 phiên gần nhất; vắng khi chưa đủ 250 phiên), pctBelowWeek52High (giá thấp hơn đỉnh 52 tuần bao nhiêu %) và pctAboveWeek52Low (cao hơn đáy bao nhiêu %), kênh Donchian donchian20High/donchian20Low/donchian55High/donchian55Low (đỉnh/đáy 20 và 55 phiên TRƯỚC phiên hiện tại; giá phá đỉnh là phá vỡ, thủng donchian20Low hoặc exitLow10 là mức thoát theo Turtle). Trường nào chưa đủ dữ liệu thì VẮNG MẶT, không phải 0. Các trường cấu trúc giá này CHỈ tính trên giá đã điều chỉnh (adjusted = true); giá chưa điều chỉnh thì vắng mặt và các dòng trendTemplate ghi lý do. trendTemplate liệt kê các tiêu chí Trend Template của Mark Minervini (criteria: key, rule, value = khoảng cách %, threshold, met, detail khi thiếu dữ liệu; tiêu chí rs_rating luôn không tính vì app chưa có xếp hạng RS theo chuẩn IBD): từng dòng đứng riêng, KHÔNG có kết luận tổng đạt/không đạt và không phải tín hiệu mua; SMA200 dốc lên cần khoảng 221 phiên. Trường historicalStats là tần suất lịch sử của mẫu giá trên CẢ rổ VN30 hiện tại (kinds: cup-with-handle, donchian-20 và donchian-55 = giá đóng cửa vượt đỉnh 20 hoặc 55 phiên, bear-trap = giá lấy lại hỗ trợ sau khi thủng), từ MỘT lần chạy back-test tĩnh (runDate, windowStart, windowEnd; isStale = true khi đã quá 180 ngày), KHÔNG phải bằng chứng riêng của mã đang hỏi và không phụ thuộc mã đó. Quy ước (method): vào ở giá mở cửa phiên sau, cắt lỗ = đáy 10 phiên × 0,99, mục tiêu +2R, nến chạm cả hai tính là chạm cắt lỗ, hết hạn sau 20 phiên. Chỉ khi ratesShown = true (đủ 30 lần độc lập VÀ 30 cụm ngày) mới có outcomes (đạt +2R trước, chạm cắt lỗ trước, hết hạn; count, pct, khoảng Wilson 95% low95/high95 tính theo số cụm chứ không theo số sự kiện), failedBreakout (đóng cửa quay lại dưới đỉnh cũ trong 5 phiên, chỉ với donchian) và adverseExcursion (p50, p90 mức giảm so với giá vào, 2 phiên đầu và cả lệnh); noClearEdge = true khi khoảng của đạt +2R và chạm cắt lỗ chồng nhau, nghĩa là không có lợi thế rõ ràng. Dưới ngưỡng thì chỉ có countsText và các trường kia VẮNG MẶT: hãy nói là chưa đủ mẫu, đừng suy ra tỉ lệ từ vài lần. Đây là tần suất lịch sử, không phải xác suất, không phải dự báo. Hãy nói rõ khi trình bày: chỉ một chu kỳ thị trường (2023–2026, phần lớn tăng giá), rổ VN30 hiện tại nên có thiên lệch sống sót, sự kiện dồn cụm, biên độ ±7%. Trường currentScenario là kịch bản mã đang ở NGAY BÂY GIỜ so với lịch sử, để bạn có căn cứ nêu nhận định kỹ thuật: states[] (tối đa 2, mới nhất trước; không có kết luận chung) mỗi mục có key (breakout-20, breakout-55 = vừa đóng cửa vượt đỉnh 20 hoặc 55 phiên; failed-breakout = bẫy tăng giá; breakdown-20 = vừa thủng đáy 20 phiên; bear-trap = bẫy giảm giá), definition (luật chính xác), signalDate, ageSessions và bucket (0 hoặc 1-5), level, invalidationLevel kèm invalidationRule (HÃY TRÍCH mức làm kịch bản sai khi nhận định), sessionsLeftInWindow. historicalMatch là tần suất lịch sử CÓ ĐIỀU KIỆN của những lần cùng key và cùng bucket trên rổ VN30 (outcomes với kịch bản tăng, tính từ giá mở cửa phiên sau; forwardChanges, closedBelowEntryAt10, maxFurtherDrop, becameBearTrap với kịch bản giảm; low95/high95 là khoảng Wilson 95% theo số cụm; cùng ngưỡng ratesShown 30 lần độc lập và 30 cụm, dưới ngưỡng chỉ có countsText), vắng thì historicalMatchNote giải thích. ownEpisodes là số lần và ngày các lần trước của CHÍNH mã ở cùng kịch bản: quá ít để tính tỉ lệ, chỉ nêu số lần. Tần suất lịch sử KHÔNG phải xác suất và KHÔNG phải dự đoán: đừng nói 'khả năng X%'; nêu rõ chỉ một chu kỳ thị trường, thiên lệch sống sót của rổ VN30 hiện tại và dồn cụm. isVn30 = false thì số liệu vẫn là của rổ VN30. reason (no-scenario, insufficient-history, unadjusted, stale) giải thích khi states rỗng: đừng tự suy ra kịch bản. Nhận định tăng giảm theo kỹ thuật nói chung vẫn lấy từ overallSignal; currentScenario không thay thế nó.")]
    public static async Task<JsonNode> GetTechnicalAnalysis(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct)
    {
        var result = await mediator.Send(new GetTechnicalAnalysisQuery { Symbol = NormalizeSymbol(symbol) }, ct);
        // Trường null (ví dụ ema200 khi chưa đủ 200 phiên) bị bỏ do tuỳ chọn JSON của MCP, không cần lọc riêng.
        return JsonSerializer.SerializeToNode(result, McpJsonUtilities.DefaultOptions)!.AsObject();
    }

    [McpServerTool(Name = "get_signal_setups", ReadOnly = true)]
    [Description("Lịch sử setup Pullback (xu hướng tăng, giá hồi về sát EMA20, RSI 40–55) trên MỘT mã trong tối đa 4 năm giá đã điều chỉnh: số lần xuất hiện, số lệnh mô phỏng đã đóng/đang mở/bị bỏ qua (theo luật thị trường Việt Nam: vào ở giá mở phiên sau, T+2,5, biên độ, khoá sàn, phí và thuế), và tín hiệu đang kích hoạt (activePlan: vào lệnh, cắt lỗ, mục tiêu; entryIsEstimate = true là vào lệnh ước tính theo đóng cửa vì chưa tới phiên vào). Các mức này theo luật của setup (vào giá mở cửa phiên sau, cắt lỗ 2×ATR, mục tiêu 2R), KHÁC với gợi ý giao dịch của get_technical_analysis vốn dựa trên hỗ trợ/kháng cự: hai phương pháp, đừng trình bày như mâu thuẫn. CHỈ khi đủ 30 lệnh đã đóng (sampleSufficient = true) mới có winRate, evR (kèm khoảng tin cậy 95%); dưới 30 thì các trường đó VẮNG MẶT, không phải 0 — hãy nói với người dùng là chưa đủ mẫu thay vì suy ra tỉ lệ thắng từ vài lệnh. reasonUnavailable có giá trị nghĩa là chuỗi giá chưa đủ tốt (chưa điều chỉnh, dưới 250 phiên hoặc đã cũ) nên không có số liệu. Với mã thuộc VN30, mỗi setup có thể kèm baseRate (\"Tỉ lệ nền VN30\": k mã, n lệnh gộp, effectiveMonths, winRate và evR kèm khoảng 95% XẤP XỈ theo bootstrap khối tháng). Đó là tỉ lệ nền của CẢ RỔ VN30 hiện tại, KHÔNG phải bằng chứng riêng của mã đang hỏi; số liệu mô tả quá khứ (trong mẫu) và rổ dùng thành viên hiện tại nên có thiên lệch người sống sót; hãy nói rõ điều này khi trình bày, đừng dùng nó như tỉ lệ thắng của mã. baseRate vắng thì baseRateReason nêu lý do (mã ngoài VN30, hoặc rổ chưa đủ dữ liệu): đừng tự suy ra con số. Luôn kèm disclaimer và notes. Không có danh sách từng lệnh, không xếp hạng, không phải khuyến nghị.")]
    public static async Task<SignalSetupsDto> GetSignalSetups(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            throw new ArgumentException("Cần nhập mã chứng khoán (symbol), ví dụ FPT.", nameof(symbol));
        return await mediator.Send(new GetSignalSetupsQuery { Symbol = NormalizeSymbol(symbol) }, ct);
    }

    [McpServerTool(Name = "get_valuation_picture", ReadOnly = true)]
    [Description("Bức tranh \"đắt hay rẻ\" của MỘT mã, chỉ gồm số đo và sự kiện, KHÔNG có điểm số, kết luận hay khuyến nghị mua bán. (1) industry: vị trí so với NHÓM NGÀNH CẤP 1 (so sánh thô; chưa có ngành chi tiết) cho P/E 4 quý, P/B, ROE, vốn hoá: median/p25/p75, percentile 0–100 (20 nghĩa là thấp hơn khoảng 80% mã cùng nhóm), vsMedianPct, peerCount (n); comparable = false kèm reason (not_applicable_loss = lỗ hoặc vốn chủ âm, no_value = nguồn chưa có số (0 từ nguồn), out_of_range = P/E trên 100, too_few_peers = nhóm dưới 5 mã dùng được). Nhóm tài chính (isFinance) dẫn bằng P/B; ngân hàng (mã 8301) chỉ so trong nhóm ngân hàng. (2) growth: LNST và doanh thu của quý gần nhất so với cùng quý năm trước, và 4 quý so với 4 quý trước (tỷ đồng; status ok | base_not_positive | base_tiny | unavailable; cơ sở âm hoặc gần 0 thì KHÔNG có changePct, chỉ có absChange; huge = true là biến động trên 300%). latestQuarter là quý mới nhất nguồn có (nguồn có thể chậm một quý: hãy nói rõ \"đến quý …\"). (3) summary và facts: các câu sự kiện đã ghép từ số đo, không từ nguyên nhân. Vắng mặt/null nghĩa là chưa có dữ liệu, không phải 0. Luôn đọc notes (độ thô của so sánh ngành). revenueLabel là tên dòng doanh thu đúng như nguồn gọi: ngân hàng là \"Tổng doanh thu\", chứng khoán là \"Doanh thu thuần về hoạt động kinh doanh\" (KHÔNG gọi chúng là doanh thu thuần của doanh nghiệp thường); hãy trích đúng nhãn đó. Không có P/E hay vốn hoá của một năm trước (không có nguồn).")]
    public static async Task<ValuationPicture> GetValuationPicture(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            throw new ArgumentException("Cần nhập mã chứng khoán (symbol), ví dụ FPT.", nameof(symbol));
        return await mediator.Send(new GetValuationPictureQuery { Symbol = NormalizeSymbol(symbol) }, ct);
    }

    [McpServerTool(Name = "screen_stocks", ReadOnly = true)]
    [Description("Sàng lọc cổ phiếu toàn thị trường theo tiêu chí (không phải khuyến nghị mua, không có điểm số hay thứ hạng; danh sách xếp theo bảng chữ cái). Ba tầng: (1) loại mã thuộc diện đặc biệt/hủy niêm yết của HOSE, thanh khoản thấp (GTGD bình quân 10 phiên dưới minAdtv tỷ), giá dưới minPrice đồng, vốn hoá dưới minCap tỷ; (2) chất lượng: lãi ròng dương và ROE từ minRoe (maxPe tuỳ chọn, mặc định TẮT; skipQualityLayer bỏ tầng này); (3) xu hướng: xếp hạng sức mạnh 3 tháng từ P(minRs3m) trong toàn bộ mã niêm yết. LƯU Ý: rs1m/rs3m/rs52w là xếp hạng phân vị 1–99, KHÔNG phải tỉ suất sinh lời. Mặc định HOSE+HNX; UPCOM chỉ khi includeUpcom (UPCOM và HNX chưa có danh sách cảnh báo chính thức nên mỗi dòng có ghi chú). Kết quả: passed[] (kèm lý do đạt, flags = cờ biến động dựa trên xếp hạng tương đối, notes), unverifiedHose[] (mã HOSE qua mọi tầng nhưng chưa kiểm được danh sách diện đặc biệt: KHÔNG coi là đạt), excludedCounts{lý do:số mã} và sectorCounts (mỗi mã ngành kèm name = tên ngành), tradeoffCount (loại vì chất lượng/P/E nhưng xu hướng và thanh khoản đạt). Trường máy đọc: status = ok | stale | unavailable, stale (dữ liệu cũ vì làm mới lỗi, tối đa 48 giờ), asOf, reason khi unavailable ('Dữ liệu sàng lọc quá cũ' nghĩa là không có kết quả, đừng tự suy ra). lookupSymbol trả lý do một mã đạt hoặc bị loại; includeExcluded thêm excluded[] (phân trang excludedSkip/excludedTake, tối đa 200). Mỗi dòng passed[] có industry: so với NHÓM NGÀNH CẤP 1 (mã ngành nguồn trả, chỉ 11 nhóm nên so sánh thô; chưa có ngành chi tiết) gồm P/E 4 quý (chỉ P/E từ 0 đến 100; 0 từ nguồn là chưa có dữ liệu, âm là lỗ), P/B, ROE, vốn hoá: median, p25, p75, percentile (0–100, vị trí trong nhóm), vsMedianPct, peerCount (n), comparable/reason; nhóm dưới 5 mã dùng được thì comparable = false, reason = too_few_peers. Nhóm tài chính (mã bắt đầu 8) dẫn bằng P/B. Vị trí trong ngành là số đo, KHÔNG phải điểm hay kết luận rẻ/đắt. Luôn kèm disclaimer. Mỗi mã đạt có sector (mã ICB của 24hmoney, mã 4 chữ số, KHÔNG trùng chuẩn ICB 2019) và sectorName (tên ngành, chỉ khi mã đã được đối chiếu với nguồn của 24hmoney); sectorName vắng mặt nghĩa là mã đó chưa có tên: hãy chỉ nêu mã, đừng tự đoán tên theo chuẩn ICB. Bối cảnh (chỉ để hiển thị, KHÔNG loại mã và không phải dự báo): marketContext = VN-Index từ nến ngày: available, state (thuan | nghich | sideways), stateLabel, rule (quy tắc cố định kèm số), banner, asOf (phiên của nến cuối), close (điểm), sma20, sma50, sma20Prev5, vsSma50Pct, return20Pct, drawdownFrom50HighPct; quy tắc: thuận = đóng cửa trên MA50 hơn 1% và MA20 dốc lên so với 5 phiên trước, nghịch = dưới MA50 hơn 1% và MA20 dốc xuống, còn lại (kể cả đúng biên) là đi ngang. available = false (unavailableReason 'Chưa có dữ liệu VN-Index', unavailableCode) nghĩa là KHÔNG có bối cảnh: đừng suy ra thị trường thuận. sectors = sức mạnh nhóm ngành trên tập mã cố định (mọi sàn, chỉ áp thanh khoản/giá/vốn hoá mặc định, không đổi theo tiêu chí bạn đặt): populationMedianRs3m và sectors[] gồm code, name, n, missingTrend, medianRs3m (vắng và conclusive = false khi ngành dưới 15 mã: ít mã, không kết luận), sắp theo mã ngành, KHÔNG xếp hạng ngành. Là so sánh tương đối với mặt bằng toàn thị trường, không phải tăng hay giảm tuyệt đối. Mỗi mã đạt có thể có sectorMedianRs3m, sectorN và hai cờ bối cảnh trong flags: 'Ngược ngành' (RS3T của mã từ 70 và trung vị ngành thấp hơn trung vị toàn thị trường từ 10 điểm, ngành đủ 15 mã) và 'Mạnh khi thị trường nghịch' (RS3T từ 70 khi state = nghich); cờ chỉ gắn nhãn kèm số, không loại mã. Mỗi mã đạt có character: tính chất theo QUY TẮC (tags[] mỗi nhãn có key, label, rule và numbers là căn cứ; notes; basis): chu kỳ và phòng thủ chỉ theo NHÓM NGÀNH CẤP 1 (siêu ngành Morningstar; nhóm lẫn như 2000, 3000, 5000, 8000 không có nhãn này), ngân hàng, beta cao từ 1,8 và beta thấp trên 0 dưới 0,5 (không dùng khi thanh khoản dưới 1 tỷ hoặc beta không dương), quy mô vốn hoá (ngưỡng cố định của ứng dụng) và giá trị so ngành. Đây là phân loại theo quy tắc từ số liệu đã công bố, KHÔNG phải khuyến nghị, không phải dự báo hay chiến lược nên dùng; characterTags lọc danh sách theo nhãn. Tham số preset = default | downturn-value (giá trị khác bị từ chối trước khi đọc dữ liệu). downturn-value là chế độ \"Thị trường giảm: săn hàng chất lượng giá rẻ\": giữ tầng thanh khoản, giá, vốn hoá (kể cả HOSE đóng khi thiếu danh sách) và tầng chất lượng, bỏ tầng xu hướng (minRs3m bị bỏ qua), và thêm điều kiện P/E thấp hơn trung vị ngành (trung vị P/E 4 quý trên tập mã cố định, chỉ tính mã có P/E dương, ngành từ 15 mã; ngành ít hơn thì mọi mã của ngành bị loại với lý do chưa đủ mã để so P/E và không coi là rẻ; P/E âm, bằng 0 hoặc thiếu cũng không coi là rẻ; P/E phải THẤP HƠN trung vị, bằng trung vị là không đạt). Kết quả có preset và presetNote, mỗi mã đạt có sectorMedianPe và sectorPeN; tradeoffCount vắng mặt ở chế độ này. Đây là danh sách theo dõi, KHÔNG phải tín hiệu mua: rẻ có thể rẻ hơn nữa.")]
    public static async Task<ScreenerResult> ScreenStocks(
        IMediator mediator, IHttpContextAccessor http, CancellationToken ct,
        // Mọi tham số phải nằm SAU ct và có `= null`: nullable một mình không đủ để schema đánh dấu optional.
        [Description("Các sàn, cách nhau bởi dấu phẩy, chỉ nhận HOSE, HNX, UPCOM (tuỳ chọn, mặc định HOSE,HNX).")] string? floors = null,
        [Description("Bật UPCOM (tuỳ chọn, mặc định false).")] bool? includeUpcom = null,
        [Description("GTGD bình quân 10 phiên tối thiểu, tỷ đồng (tuỳ chọn, mặc định 5).")] decimal? minAdtv = null,
        [Description("Giá tối thiểu, đồng (tuỳ chọn, mặc định 5000).")] decimal? minPrice = null,
        [Description("Vốn hoá tối thiểu, tỷ đồng (tuỳ chọn, mặc định 1000).")] decimal? minCap = null,
        [Description("ROE tối thiểu, % (tuỳ chọn, mặc định 12).")] decimal? minRoe = null,
        [Description("Trần P/E (tuỳ chọn, mặc định TẮT: không đặt thì không loại theo P/E).")] decimal? maxPe = null,
        [Description("Xếp hạng sức mạnh 3 tháng tối thiểu, 1–99 (tuỳ chọn, mặc định 50 = trung vị).")] int? minRs3m = null,
        [Description("Bỏ qua tầng chất lượng (tuỳ chọn, mặc định false).")] bool? skipQualityLayer = null,
        [Description("Trả thêm danh sách mã bị loại kèm lý do (tuỳ chọn, mặc định false).")] bool? includeExcluded = null,
        [Description("Bỏ qua bấy nhiêu mã bị loại đầu tiên (tuỳ chọn, mặc định 0).")] int? excludedSkip = null,
        [Description("Số mã bị loại tối đa mỗi trang, 1–200 (tuỳ chọn, mặc định 100).")] int? excludedTake = null,
        [Description("Tra lý do một mã có hoặc không có trong danh sách, ví dụ FPT (tuỳ chọn).")] string? lookupSymbol = null,
        [Description("Lọc theo tính chất, nhãn cách nhau bởi dấu phẩy, mã phải có MỌI nhãn đã chọn (tuỳ chọn): cyclical, defensive, bank, beta-high, beta-low, size-small, size-mid, size-large, value-vs-industry. Chỉ nhãn tính từ chính kho sàng lọc.")] string? characterTags = null,
        [Description("Chế độ tiêu chí: default hoặc downturn-value (tuỳ chọn, mặc định default). downturn-value bỏ tầng xu hướng và thêm P/E thấp hơn trung vị ngành.")] string? preset = null)
        => await mediator.Send(new ScreenStocksQuery
        {
            Floors = floors, IncludeUpcom = includeUpcom, MinAdtv = minAdtv, MinPrice = minPrice, MinCap = minCap, MinRoe = minRoe,
            MaxPe = maxPe, MinRs3m = minRs3m, SkipQualityLayer = skipQualityLayer, IncludeExcluded = includeExcluded,
            ExcludedSkip = excludedSkip, ExcludedTake = excludedTake, LookupSymbol = lookupSymbol, CharacterTags = characterTags, Preset = preset,
            UserId = http.GetUserId()   // chủ khoá API, để mỗi dòng có cờ inWatchlist; không nhận từ đối số
        }, ct);

    [McpServerTool(Name = "get_technical_series", ReadOnly = true)]
    [Description("Chuỗi chỉ báo kỹ thuật theo từng phiên (ngày, mở/cao/thấp/đóng/khối lượng và 30 chuỗi: EMA20/50/200, Bollinger, RSI, Stochastic, MACD, ADX, +DI/-DI, ATR, OBV, MFI, SMA20 khối lượng, SMA50/150/200 (trung bình ĐƠN GIẢN của giá đóng cửa, khác EMA) và kênh Donchian: donchian20High/donchian20Low/donchian55High/donchian55Low = đỉnh cao nhất/đáy thấp nhất của 20 và 55 phiên TRƯỚC phiên hiện tại (không tính phiên hiện tại), exitLow10 = đáy thấp nhất 10 phiên trước; ba chuỗi cuối là dòng tiền đã công bố: foreignNetVal = khối ngoại ròng, propNetVal = tự doanh ròng, putThroughVal = giá trị thoả thuận). Dòng tiền là SỰ THẬT đã công bố, bằng đồng đầy đủ và chưa điều chỉnh (dương = mua ròng; thoả thuận không chia hướng); ngày không có dòng tiền là null (không phải 0). Đây là AI đã giao dịch, không phải ai đúng: không phải bằng chứng về ý định, không phải tín hiệu mua. Khối ngoại ròng thường lẫn tạo lập/hoàn trả chứng chỉ quỹ ETF và cơ cấu chỉ số (cơ học); tự doanh có thể là tạo lập thị trường hoặc phòng hộ. flowStatus = ok | none (mã chưa có dữ liệu dòng tiền, đừng suy ra) | unavailable (kho lỗi) | pending (mã chưa có dữ liệu, đã ghi yêu cầu: dữ liệu có sau lượt làm mới kế tiếp, tối đa khoảng 15 phút trong giờ làm việc; hỏi lại sau, đừng suy ra gì); flowAsOf = dữ liệu dòng tiền đến ngày nào; flowNote = lưu ý bắt buộc khi trích dẫn. Mọi mảng cùng độ dài; phiên chưa đủ dữ liệu khởi động là null. Chỉ trả lastN phiên cuối.")]
    public static async Task<JsonNode> GetTechnicalSeries(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct,
        [Description("Số phiên gần nhất cần lấy (tùy chọn, mặc định 30, nằm trong 5–120).")] int? lastN = null)
    {
        var count = Math.Clamp(lastN ?? DefaultSeriesLength, MinSeriesLength, MaxSeriesLength);
        var result = await mediator.Send(new GetTechnicalSeriesQuery { Symbol = NormalizeSymbol(symbol) }, ct);
        var node = JsonSerializer.SerializeToNode(result, McpJsonUtilities.DefaultOptions)!.AsObject();
        foreach (var key in node.Where(kv => kv.Value is JsonArray).Select(kv => kv.Key).ToList())
        {
            var source = node[key]!.AsArray();
            var skip = Math.Max(0, source.Count - count);
            var trimmed = new JsonArray();
            // Nhân bản từng phần tử: một JsonNode chỉ có một cha nên không thể gắn trực tiếp sang mảng mới.
            foreach (var item in source.Skip(skip)) trimmed.Add(item?.DeepClone());
            node[key] = trimmed;
        }
        return node;
    }

    private static string NormalizeSymbol(string symbol) => symbol.ToUpperInvariant().Trim();

    // Lỗi phải nói rõ phải gửi gì cho đúng, không chỉ nói là sai.
    private static DateTime ParseDate(string value, string paramName)
        => DateTime.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed.Date
            : throw new ArgumentException(
                $"Ngày \"{value}\" không đúng định dạng. Cần dạng YYYY-MM-DD, ví dụ 2026-01-31.", paramName);

    // ---- FIFO #27 R3a: tiện ích đọc công khai, cùng query với MarketDataController ----

    private const int MaxBatchSymbols = 50;

    [McpServerTool(Name = "get_batch_prices", ReadOnly = true)]
    [Description("Giá hiện tại của nhiều mã một lần (tối đa 50 mã), nhanh hơn gọi get_stock_price từng mã. Mã trùng hoặc trống bị bỏ.")]
    public static async Task<List<BatchPriceDto>> GetBatchPrices(
        [Description("Danh sách mã chứng khoán, ví dụ [\"FPT\",\"VNM\"].")] List<string> symbols,
        IMediator mediator, CancellationToken ct)
    {
        var list = (symbols ?? new List<string>()).Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(NormalizeSymbol).Distinct().ToList();
        if (list.Count == 0 || list.Count > MaxBatchSymbols)
            throw new ArgumentException($"symbols cần từ 1 đến {MaxBatchSymbols} mã chứng khoán khác nhau.");
        return await mediator.Send(new GetBatchPricesQuery { Symbols = list }, ct);
    }

    [McpServerTool(Name = "get_market_index", ReadOnly = true)]
    [Description("Chỉ số thị trường theo tên (VNINDEX, VN30, HNX, UPCOM...): điểm hiện tại, thay đổi, thanh khoản. Tên không có dữ liệu thì báo lỗi.")]
    public static async Task<MarketIndexDto> GetMarketIndex(
        [Description("Mã chỉ số, ví dụ VNINDEX.")] string indexSymbol,
        IMediator mediator, CancellationToken ct)
        => await mediator.Send(new GetMarketIndexQuery { IndexSymbol = NormalizeSymbol(indexSymbol) }, ct);

    [McpServerTool(Name = "get_stock_detail", ReadOnly = true)]
    [Description("Thông tin mở rộng của một mã từ 24hmoney: giá, khối lượng, vốn hoá, P/E, EPS... Mã không có dữ liệu thì báo lỗi.")]
    public static async Task<StockDetailDto> GetStockDetail(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct)
        => await mediator.Send(new GetStockDetailQuery { Symbol = NormalizeSymbol(symbol) }, ct);

    [McpServerTool(Name = "get_trading_history_summary", ReadOnly = true)]
    [Description("Tóm tắt lịch sử giao dịch của một mã trên thị trường (khối lượng, biến động các kỳ gần đây). Mã không có dữ liệu thì báo lỗi.")]
    public static async Task<TradingHistorySummaryDto> GetTradingHistorySummary(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct)
        => await mediator.Send(new GetTradingHistorySummaryQuery { Symbol = NormalizeSymbol(symbol) }, ct);

    [McpServerTool(Name = "get_top_fluctuation", ReadOnly = true)]
    [Description("Các mã biến động mạnh nhất trong phiên theo sàn. Bỏ trống floor = 10 (HOSE) như màn hình web.")]
    public static async Task<List<TopFluctuationDto>> GetTopFluctuation(
        IMediator mediator, CancellationToken ct,
        [Description("Mã sàn của 24hmoney (tuỳ chọn, mặc định \"10\").")] string? floor = null)
        => await mediator.Send(new GetTopFluctuationQuery { Floor = string.IsNullOrWhiteSpace(floor) ? "10" : floor.Trim() }, ct);

    [McpServerTool(Name = "get_market_events", ReadOnly = true)]
    [Description("Sự kiện thị trường của một mã (tin, sự kiện doanh nghiệp) trong một khoảng ngày. Bỏ trống from/to thì lấy mặc định của hệ thống.")]
    public static async Task<List<MarketEventDto>> GetMarketEvents(
        [Description("Mã chứng khoán, ví dụ FPT.")] string symbol,
        IMediator mediator, CancellationToken ct,
        [Description("Từ ngày, dạng YYYY-MM-DD (tuỳ chọn).")] string? from = null,
        [Description("Đến ngày, dạng YYYY-MM-DD (tuỳ chọn).")] string? to = null)
    {
        if (string.IsNullOrWhiteSpace(symbol)) throw new ArgumentException("symbol là bắt buộc.", nameof(symbol));
        return await mediator.Send(new GetMarketEventsQuery
        {
            Symbol = NormalizeSymbol(symbol),
            From = from is null ? null : ParseDate(from, nameof(from)),
            To = to is null ? null : ParseDate(to, nameof(to))
        }, ct);
    }
}
