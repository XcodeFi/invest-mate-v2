using InvestmentApp.Application.Interfaces;
using MediatR;

namespace InvestmentApp.Application.MarketData.Queries.GetTechnicalSeries;

public class GetTechnicalSeriesQuery : IRequest<TechnicalSeriesResult>
{
    public string Symbol { get; set; } = null!;

    /// <summary>
    /// Số tháng lịch sử dùng để tính chỉ báo (mặc định 12, kẹp trong 3 đến 36). Trang xem khoảng ngắn xin dài hơn khoảng hiển thị
    /// để chỉ báo có đủ dữ liệu khởi động rồi mới cắt theo khoảng.
    /// </summary>
    public int Months { get; set; } = 12;
}

public class GetTechnicalSeriesQueryHandler : IRequestHandler<GetTechnicalSeriesQuery, TechnicalSeriesResult>
{
    /// <summary>Phải đi kèm mọi nơi trích dẫn dòng tiền: một dòng tiền chỉ cho biết ai đã giao dịch, không cho biết họ đúng.</summary>
    public const string FlowCaveat =
        "Sự thật đã công bố (đồng đầy đủ, chưa điều chỉnh): khối ngoại ròng và tự doanh ròng, dương = mua ròng; thoả thuận không chia hướng mua bán. " +
        "Đây là AI đã giao dịch, không phải ai đúng, và không phải bằng chứng về ý định hay tín hiệu mua. " +
        "Khối ngoại ròng thường lẫn việc tạo lập/hoàn trả chứng chỉ quỹ ETF và cơ cấu lại chỉ số (cơ học, không phải quan điểm); " +
        "tự doanh có thể là tạo lập thị trường hoặc phòng hộ cho ETF và chứng quyền có bảo đảm.";

    private readonly ITechnicalIndicatorService _technicalService;
    private readonly IDailyFlowStore? _flowStore;

    public GetTechnicalSeriesQueryHandler(ITechnicalIndicatorService technicalService, IDailyFlowStore? flowStore = null)
    {
        _technicalService = technicalService;
        _flowStore = flowStore;
    }

    public async Task<TechnicalSeriesResult> Handle(GetTechnicalSeriesQuery request, CancellationToken ct)
    {
        var symbol = request.Symbol.ToUpperInvariant().Trim();
        var result = await _technicalService.GetSeriesAsync(symbol, Math.Clamp(request.Months, 3, 36), ct);
        await AttachFlowAsync(result, symbol, ct);
        return result;
    }

    /// <summary>Chỉ đọc từ kho (không bao giờ gọi nguồn). Kho chết hay chưa có mã thì chuỗi giá vẫn nguyên, phần dòng tiền chỉ là null có nhãn trạng thái.</summary>
    private async Task AttachFlowAsync(TechnicalSeriesResult result, string symbol, CancellationToken ct)
    {
        int n = result.Dates.Count;
        result.ForeignNetVal = new List<decimal?>(new decimal?[n]);
        result.PropNetVal = new List<decimal?>(new decimal?[n]);
        result.PutThroughVal = new List<decimal?>(new decimal?[n]);
        result.FlowStatus = "none";
        if (n == 0 || _flowStore is null) return;

        DailyFlowSeries? stored;
        try
        {
            stored = await _flowStore.GetAsync(symbol, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            result.FlowStatus = "unavailable";
            return;
        }
        if (stored is null) return;

        var byDate = new Dictionary<DateTime, DailyFlowBar>();
        foreach (var bar in stored.Bars) byDate[bar.Date.Date] = bar;

        bool joined = false;
        for (int i = 0; i < n; i++)
        {
            if (!byDate.TryGetValue(result.Dates[i].Date, out var bar)) continue;   // ngày thiếu ở một phía: null, không điền 0
            result.ForeignNetVal[i] = bar.ForeignNetVal;
            result.PropNetVal[i] = bar.PropNetVal;
            result.PutThroughVal[i] = bar.PutThroughVal;
            joined = true;
        }
        if (!joined) return;

        result.FlowStatus = "ok";
        result.FlowAsOf = stored.DataAsOf;
        result.FlowNote = FlowCaveat;
    }
}
