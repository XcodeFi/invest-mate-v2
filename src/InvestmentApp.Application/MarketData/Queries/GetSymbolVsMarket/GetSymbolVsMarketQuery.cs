using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Index;
using InvestmentApp.Application.MarketData.Queries.GetCompanyFundamentals;
using MediatR;

namespace InvestmentApp.Application.MarketData.Queries.GetSymbolVsMarket;

/// <summary>"So với thị trường" của một mã (trang symbol-timeline và MCP <c>get_symbol_vs_market</c>). Dữ liệu công khai, không gắn người dùng.</summary>
public class GetSymbolVsMarketQuery : IRequest<SymbolVsMarket>
{
    public string Symbol { get; set; } = null!;
}

public class GetSymbolVsMarketQueryHandler : IRequestHandler<GetSymbolVsMarketQuery, SymbolVsMarket>
{
    private const int WindowDays = 400;

    private readonly IMarketContextService _market;
    private readonly IMarketDataProvider _prices;
    private readonly IMediator _mediator;
    private readonly TimeProvider _time;

    public GetSymbolVsMarketQueryHandler(IMarketContextService market, IMarketDataProvider prices, IMediator mediator, TimeProvider time)
    {
        _market = market;
        _prices = prices;
        _mediator = mediator;
        _time = time;
    }

    public async Task<SymbolVsMarket> Handle(GetSymbolVsMarketQuery request, CancellationToken ct)
    {
        var symbol = (request.Symbol ?? string.Empty).Trim().ToUpperInvariant();
        if (symbol.Length == 0)
            throw new ArgumentException("Cần nhập mã chứng khoán (symbol), ví dụ FPT.", nameof(request));
        if (IndexBarScaling.IsIndexSymbol(symbol))
            throw new ArgumentException("Không so sánh VN-Index với chính nó: hãy nhập một mã cổ phiếu, ví dụ FPT.", nameof(request));

        // Nến chỉ số: dùng đúng lần đọc mà bối cảnh thị trường đã làm (không đọc nguồn lần hai).
        var snapshot = await _market.GetSnapshotAsync(ct);

        var stockBars = new List<StockPriceData>();
        if (snapshot.Bars.Count > 0)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            try
            {
                stockBars = await _prices.GetHistoricalPricesAsync(symbol, now.AddDays(-WindowDays), now, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* nguồn giá lỗi: không có nến của mã, kết quả đóng ("no-stock-data") thay vì ném lỗi */ }
        }

        return SymbolVsMarketCalculator.Compute(symbol, stockBars, snapshot, await ProviderBetaAsync(symbol, ct));
    }

    /// <summary>Beta của nguồn (<c>Indicators.Beta</c>, cùng nguồn với nhãn tính chất cổ phiếu). Lấy qua truy vấn hồ sơ để dùng chung bộ đệm 15 phút; không lấy được thì null.</summary>
    private async Task<decimal?> ProviderBetaAsync(string symbol, CancellationToken ct)
    {
        try
        {
            var dto = await _mediator.Send(new GetCompanyFundamentalsQuery { Symbol = symbol }, ct);
            return dto.Indicators?.Beta;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; }
    }
}
