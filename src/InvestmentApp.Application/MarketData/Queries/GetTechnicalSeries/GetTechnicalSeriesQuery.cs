using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.MarketData.Flow;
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

    /// <summary>Mã chưa có dữ liệu dòng tiền: đã ghi yêu cầu, lượt làm mới kế tiếp (không phải request này) sẽ lấy. KHÔNG bao giờ lấy trong request: Cloud Run hạn chế CPU sau khi trả lời.</summary>
    public const string PendingNote = "Đang lấy dữ liệu dòng tiền, có sau lượt làm mới kế tiếp (tối đa ~15 phút trong giờ làm việc).";

    private readonly ITechnicalIndicatorService _technicalService;
    private readonly IDailyFlowStore? _flowStore;
    private readonly IFlowSymbolInterest? _interest;
    private readonly TimeProvider _time;

    public GetTechnicalSeriesQueryHandler(ITechnicalIndicatorService technicalService, IDailyFlowStore? flowStore = null,
        IFlowSymbolInterest? interest = null, TimeProvider? time = null)
    {
        _technicalService = technicalService;
        _flowStore = flowStore;
        _interest = interest;
        _time = time ?? TimeProvider.System;
    }

    public async Task<TechnicalSeriesResult> Handle(GetTechnicalSeriesQuery request, CancellationToken ct)
    {
        var symbol = request.Symbol.ToUpperInvariant().Trim();
        var result = await _technicalService.GetSeriesAsync(symbol, Math.Clamp(request.Months, 3, 60), ct);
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

        // Mối quan tâm: chỉ ghi cho mã có chuỗi giá và có dạng mã hợp lệ; lỗi ghi không bao giờ làm hỏng chuỗi.
        var record = _interest is not null && FlowInterestPolicy.IsValidSymbol(symbol);
        var nowUtc = _time.GetUtcNow().UtcDateTime;
        if (record) await SafelyAsync(() => _interest!.TouchViewedAsync(symbol, nowUtc, ct), ct);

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
        if (stored is null)
        {
            // Chưa có dữ liệu cho mã này: ghi yêu cầu (một lần mỗi ngày VN) rồi báo "pending". Không ghi nhận được thì không được nói là đang lấy.
            if (record && await SafelyAsync(async () => result.FlowStatus = await _interest!.RequestAsync(symbol, nowUtc, ct) ? "pending" : "none", ct))
            {
                if (result.FlowStatus == "pending") result.FlowNote = PendingNote;
            }
            return;
        }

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

    /// <summary>Chạy một việc phụ không được làm hỏng request: nuốt lỗi (trả false), nhưng huỷ của người gọi thì ném lại.</summary>
    private static async Task<bool> SafelyAsync(Func<Task> work, CancellationToken ct)
    {
        try
        {
            await work();
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return false; }
    }
}
