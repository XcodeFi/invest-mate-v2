using InvestmentApp.Domain.Entities;

namespace InvestmentApp.Application.TradePlans.Services;

/// <summary>
/// MỘT chuỗi ghi lệnh khớp vào kế hoạch (FIFO #35 E1), dùng chung cho mọi đường: đổi trạng thái "executed", ExecuteLot,
/// LinkTradeToPlan và CreateTrade(PlanId). Cùng một cổng (chụp ảnh Kelly/tâm trạng, luận điểm, kỷ luật) ở mọi đường.
/// Chạy hoàn toàn trên entity trong bộ nhớ: gọi trước mọi lần ghi để lỗi không để lại trạng thái dở.
/// </summary>
public class PlanFillChain
{
    private readonly PlanSnapshotCapture? _capture;

    public PlanFillChain(PlanSnapshotCapture? capture = null) => _capture = capture;

    /// <summary>Lệnh có được ghi vào kế hoạch này không: cùng danh mục, cùng mã, cùng hướng, lô tồn tại. Lỗi → ArgumentException (400).</summary>
    public static void EnsureMatches(TradePlan plan, string portfolioId, string symbol, TradeType tradeType, int? lotNumber, bool allowExit = false)
    {
        if (plan.PortfolioId != null && plan.PortfolioId != portfolioId)
            throw new ArgumentException("Kế hoạch thuộc danh mục khác với lệnh này.");
        if (!string.Equals(plan.Symbol?.Trim(), symbol?.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Mã của lệnh ({symbol}) khác mã của kế hoạch ({plan.Symbol}).");

        EnsureDirection(plan, tradeType, allowExit);

        if (lotNumber is { } lot && (plan.Lots == null || plan.Lots.All(l => l.LotNumber != lot)))
            throw new ArgumentException($"Kế hoạch không có lô {lot}.");
    }

    /// <summary>
    /// Lệnh bán vào kế hoạch Mua là THOÁT chứ không phải khớp: chỉ CreateTrade(PlanId) ghi nhận (allowExit); các đường khớp
    /// (Link/ExecuteLot) từ chối rõ ràng thay vì chạy Execute trên kế hoạch Mua (sai nghĩa).
    /// </summary>
    private static void EnsureDirection(TradePlan plan, TradeType tradeType, bool allowExit)
    {
        var planIsSell = string.Equals(plan.Direction, "Sell", StringComparison.OrdinalIgnoreCase);
        if (tradeType == TradeType.SELL && !planIsSell && !allowExit)
            throw new ArgumentException("Lệnh bán gắn vào kế hoạch Mua là lần thoát của kế hoạch: hãy ghi bằng thao tác tạo lệnh kèm kế hoạch.");
        if (tradeType == TradeType.BUY && planIsSell)
            throw new ArgumentException("Kế hoạch Bán không ghi nhận lệnh mua.");
    }

    /// <summary>Chuỗi ghi nhận: chụp bối cảnh → Nháp→Sẵn sàng→Đang chạy → Executed (hoặc ExecuteLot). Domain ném InvalidOperationException khi chuyển không hợp lệ.</summary>
    public async Task ApplyAsync(TradePlan plan, string tradeId, int? lotNumber, decimal price, CancellationToken ct)
    {
        if (_capture != null) await _capture.BeforeFillAsync(plan, ct);   // không làm gì khi đã khoá

        if (lotNumber is { } lot)
        {
            plan.ExecuteLot(lot, tradeId, price);
            return;
        }

        if (plan.Status == TradePlanStatus.Draft) plan.MarkReady();
        if (plan.Status == TradePlanStatus.Ready) plan.MarkInProgress();
        plan.Execute(tradeId);
    }
}
