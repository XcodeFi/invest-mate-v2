using System.Text.RegularExpressions;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Valuation;
using MediatR;

namespace InvestmentApp.Application.MarketData.Queries.GetValuationPicture;

/// <summary>Bức tranh đắt/rẻ của MỘT mã (so nhóm ngành cấp 1 + tăng trưởng LNST, doanh thu so cùng kỳ). Chỉ đọc; không điểm số, không khuyến nghị.</summary>
public class GetValuationPictureQuery : IRequest<ValuationPicture>
{
    public string Symbol { get; set; } = null!;
}

public class GetValuationPictureQueryHandler : IRequestHandler<GetValuationPictureQuery, ValuationPicture>
{
    private static readonly Regex ValidSymbol = new(@"^[A-Z0-9]{3,10}\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly IValuationPictureService _service;

    public GetValuationPictureQueryHandler(IValuationPictureService service) => _service = service;

    public async Task<ValuationPicture> Handle(GetValuationPictureQuery request, CancellationToken ct)
    {
        var symbol = (request.Symbol ?? "").Trim().ToUpperInvariant();
        if (!ValidSymbol.IsMatch(symbol))
            throw new ArgumentException("Mã chứng khoán không hợp lệ: 3 đến 10 chữ hoặc số, ví dụ FPT.", nameof(request));

        return await _service.GetAsync(symbol, ct)
            ?? throw new KeyNotFoundException($"Mã {symbol} không có trong dữ liệu sàng lọc.");
    }
}
