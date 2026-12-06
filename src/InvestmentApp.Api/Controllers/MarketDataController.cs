using InvestmentApp.Application.MarketData.Queries.GetCompanyFundamentals;
using InvestmentApp.Application.MarketData.Queries.GetStockPrice;
using InvestmentApp.Application.MarketData.Queries.GetStockPriceHistory;
using InvestmentApp.Application.MarketData.Queries.GetBatchPrices;
using InvestmentApp.Application.MarketData.Queries.GetMarketIndex;
using InvestmentApp.Application.MarketData.Queries.GetStockDetail;
using InvestmentApp.Application.MarketData.Queries.GetMarketOverview;
using InvestmentApp.Application.MarketData.Queries.SearchStocks;
using InvestmentApp.Application.MarketData.Queries.GetTopFluctuation;
using InvestmentApp.Application.MarketData.Queries.GetTradingHistorySummary;
using InvestmentApp.Application.MarketData.Queries.GetSignalSetups;
using InvestmentApp.Application.MarketData.Queries.GetValuationPicture;
using InvestmentApp.Application.MarketData.Valuation;
using InvestmentApp.Application.MarketData.Queries.ScreenStocks;
using InvestmentApp.Application.MarketData.Screener;
using InvestmentApp.Application.MarketData.Queries.GetTechnicalAnalysis;
using InvestmentApp.Application.MarketData.Queries.GetTechnicalSeries;
using InvestmentApp.Application.MarketData.Index;
using InvestmentApp.Application.MarketData.Queries.GetSymbolVsMarket;
using InvestmentApp.Application.MarketData.Queries.GetVnIndexOverview;
using InvestmentApp.Application.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentApp.Api.Controllers;

[ApiController]
[Route("api/v1/market")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class MarketDataController : ControllerBase
{
    private readonly IMediator _mediator;

    public MarketDataController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get current price for a stock symbol
    /// </summary>
    [HttpGet("price/{symbol}")]
    [ProducesResponseType(typeof(StockPriceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentPrice(string symbol)
    {
        try
        {
            var query = new GetStockPriceQuery { Symbol = symbol };
            var result = await _mediator.Send(query);
            return Ok(result);
        }
        catch (ArgumentException)
        {
            return NotFound(new { message = $"No price data found for symbol {symbol}" });
        }
    }

    /// <summary>
    /// Get historical prices for a stock symbol
    /// </summary>
    [HttpGet("price/{symbol}/history")]
    [ProducesResponseType(typeof(List<StockPriceHistoryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPriceHistory(
        string symbol,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    {
        var query = new GetStockPriceHistoryQuery
        {
            Symbol = symbol,
            From = from ?? DateTime.UtcNow.AddMonths(-3),
            To = to ?? DateTime.UtcNow
        };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// Get current prices for multiple symbols
    /// </summary>
    [HttpGet("prices")]
    [ProducesResponseType(typeof(List<BatchPriceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBatchPrices([FromQuery] string symbols)
    {
        if (string.IsNullOrWhiteSpace(symbols))
            return BadRequest(new { message = "Symbols parameter is required" });

        var symbolList = symbols.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var query = new GetBatchPricesQuery { Symbols = symbolList };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// Get market index data (VNINDEX, VN30, HNX)
    /// </summary>
    [HttpGet("index/{symbol}")]
    [ProducesResponseType(typeof(MarketIndexDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMarketIndex(string symbol)
    {
        try
        {
            var query = new GetMarketIndexQuery { IndexSymbol = symbol };
            var result = await _mediator.Send(query);
            return Ok(result);
        }
        catch (ArgumentException)
        {
            return NotFound(new { message = $"No data found for index {symbol}" });
        }
    }

    // =============================================
    // Extended Stock Info Endpoints (24hmoney.vn)
    // =============================================

    /// <summary>
    /// Get comprehensive stock detail including company info, order book, and foreign trading
    /// </summary>
    [HttpGet("stock/{symbol}/detail")]
    [ProducesResponseType(typeof(StockDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStockDetail(string symbol)
    {
        try
        {
            var query = new GetStockDetailQuery { Symbol = symbol };
            var result = await _mediator.Send(query);
            return Ok(result);
        }
        catch (ArgumentException)
        {
            return NotFound(new { message = $"Không tìm thấy thông tin cho mã {symbol}" });
        }
    }

    /// <summary>
    /// Get company fundamentals (indicators, income statements, peers, dividends, plan, shareholders)
    /// — nguyên liệu để viết hồ sơ công ty. Phần nào provider không lấy được thì có tên trong
    /// unavailableSections, KHÔNG trả 0.
    /// </summary>
    [HttpGet("stock/{symbol}/fundamentals")]
    [ProducesResponseType(typeof(CompanyFundamentalsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFundamentals(string symbol, CancellationToken ct)
        => Ok(await _mediator.Send(new GetCompanyFundamentalsQuery { Symbol = symbol }, ct));

    /// <summary>
    /// Get market overview - all major indices (VN-INDEX, HNX-INDEX, UPCOM-INDEX)
    /// </summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(List<MarketOverviewDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMarketOverview()
    {
        var query = new GetMarketOverviewQuery();
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// Trạng thái VN-Index (bối cảnh thị trường theo quy tắc cố định) kèm sự kiện gần đây ghi cho chỉ số (FIFO #30). Bối cảnh quan sát, không phải khuyến nghị.
    /// </summary>
    [HttpGet("index-overview")]
    [ProducesResponseType(typeof(VnIndexOverview), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetVnIndexOverview(CancellationToken ct)
        => Ok(await _mediator.Send(new GetVnIndexOverviewQuery(), ct));

    /// <summary>
    /// So một mã với VN-Index trên nến ngày căn theo ngày: lợi suất 20 và 60 phiên, beta của nguồn, tương quan, sức mạnh tương đối, hành vi ngày chỉ số giảm mạnh, một câu bối cảnh (FIFO #30).
    /// Mỗi số kèm quy tắc cố định; thiếu dữ liệu thì ẩn số. Không phải khuyến nghị.
    /// </summary>
    [HttpGet("{symbol}/vs-market")]
    [ProducesResponseType(typeof(SymbolVsMarket), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetSymbolVsMarket(string symbol, CancellationToken ct)
    {
        try
        {
            return Ok(await _mediator.Send(new GetSymbolVsMarketQuery { Symbol = symbol }, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Search stocks by symbol or company name
    /// </summary>
    [HttpGet("search")]
    [ProducesResponseType(typeof(List<StockSearchDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchStocks([FromQuery] string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return BadRequest(new { message = "Keyword parameter is required" });

        var query = new SearchStocksQuery { Keyword = keyword };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// Get top fluctuating stocks (gainers/losers)
    /// </summary>
    /// <param name="floor">Floor code: "10" = HOSE, "02" = HNX, "03" = UPCOM</param>
    [HttpGet("top-fluctuation")]
    [ProducesResponseType(typeof(List<TopFluctuationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTopFluctuation([FromQuery] string floor = "10")
    {
        var query = new GetTopFluctuationQuery { Floor = floor };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// Get trading history summary (change % by day, week, month, 3m, 6m)
    /// </summary>
    [HttpGet("stock/{symbol}/summary")]
    [ProducesResponseType(typeof(TradingHistorySummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTradingHistorySummary(string symbol)
    {
        try
        {
            var query = new GetTradingHistorySummaryQuery { Symbol = symbol };
            var result = await _mediator.Send(query);
            return Ok(result);
        }
        catch (ArgumentException)
        {
            return NotFound(new { message = $"Không tìm thấy thông tin giao dịch cho mã {symbol}" });
        }
    }

    /// <summary>
    /// Get technical analysis (EMA, RSI, MACD, Volume, Support/Resistance, Signal)
    /// </summary>
    [HttpGet("stock/{symbol}/analysis")]
    [ProducesResponseType(typeof(TechnicalAnalysisResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTechnicalAnalysis(string symbol, [FromQuery] int? months = null)
    {
        var query = new GetTechnicalAnalysisQuery { Symbol = symbol };
        if (months.HasValue) query.Months = months.Value;
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// Chuỗi chỉ báo kỹ thuật theo từng phiên (vẽ biểu đồ); phần tử cuối khớp giá trị của analysis
    /// </summary>
    [HttpGet("stock/{symbol}/analysis/series")]
    [ProducesResponseType(typeof(TechnicalSeriesResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTechnicalSeries(string symbol, [FromQuery] int? months = null)
    {
        var query = new GetTechnicalSeriesQuery { Symbol = symbol };
        if (months.HasValue) query.Months = months.Value;
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    /// <summary>
    /// Lịch sử setup Pullback trên một mã: số lần xuất hiện trong tối đa 4 năm, lệnh mô phỏng theo luật thị trường Việt Nam, tín hiệu đang kích hoạt.
    /// Dưới 30 lệnh đã đóng thì không có tỉ lệ thắng và EV. Không có danh sách từng lệnh.
    /// </summary>
    [HttpGet("{symbol}/signal-setups")]
    [ProducesResponseType(typeof(SignalSetupsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSignalSetups(string symbol)
    {
        var result = await _mediator.Send(new GetSignalSetupsQuery { Symbol = symbol });
        return Ok(result);
    }

    /// <summary>
    /// Bức tranh đắt/rẻ của một mã (ADR-0024): vị trí so với nhóm ngành cấp 1 (P/E 4 quý, P/B, ROE, vốn hoá) và tăng trưởng LNST, doanh thu so cùng kỳ.
    /// So sánh thô theo nhóm ngành cấp 1. Chỉ sự kiện đo được, không điểm số, không khuyến nghị.
    /// </summary>
    [HttpGet("{symbol}/valuation")]
    [ProducesResponseType(typeof(ValuationPicture), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetValuationPicture(string symbol)
    {
        var result = await _mediator.Send(new GetValuationPictureQuery { Symbol = symbol });
        return Ok(result);
    }

    /// <summary>
    /// Sàng lọc cổ phiếu toàn thị trường theo tiêu chí (ADR-0020). Danh sách theo tiêu chí, không phải khuyến nghị, không điểm số, xếp theo bảng chữ cái.
    /// Dữ liệu đệm theo phiên (ADR-0022); làm mới lỗi thì dùng bản tốt gần nhất (status = stale) cho đến khi quá cũ, sau đó status = unavailable.
    /// </summary>
    [HttpGet("screener")]
    [ProducesResponseType(typeof(ScreenerResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Screener(
        [FromQuery] string? floors = null, [FromQuery] bool? includeUpcom = null,
        [FromQuery] decimal? minAdtv = null, [FromQuery] decimal? minPrice = null, [FromQuery] decimal? minCap = null,
        [FromQuery] decimal? minRoe = null, [FromQuery] decimal? maxPe = null, [FromQuery] int? minRs3m = null,
        [FromQuery] bool? skipQualityLayer = null, [FromQuery] bool? includeExcluded = null,
        [FromQuery] int? excludedSkip = null, [FromQuery] int? excludedTake = null, [FromQuery] string? lookupSymbol = null,
        [FromQuery] string? characterTags = null,
        [FromQuery] string? preset = null)
    {
        var result = await _mediator.Send(new ScreenStocksQuery
        {
            Floors = floors, IncludeUpcom = includeUpcom, MinAdtv = minAdtv, MinPrice = minPrice, MinCap = minCap, MinRoe = minRoe,
            MaxPe = maxPe, MinRs3m = minRs3m, SkipQualityLayer = skipQualityLayer, IncludeExcluded = includeExcluded,
            ExcludedSkip = excludedSkip, ExcludedTake = excludedTake, LookupSymbol = lookupSymbol, CharacterTags = characterTags, Preset = preset,
            UserId = User?.FindFirst("sub")?.Value
        });
        return Ok(result);
    }
}
