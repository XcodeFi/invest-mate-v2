using InvestmentApp.Application.Common;
using InvestmentApp.Application.Interfaces;
using InvestmentApp.Application.TradePlans.Queries.GetKellyFromHistory;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Domain.Services;
using MediatR;

namespace InvestmentApp.Application.TradePlans.Services;

/// <summary>
/// Chụp bối cảnh của kế hoạch trước khi domain khoá ảnh chụp ở lần khớp đầu (FIFO #23, P1a):
/// <c>MoodAtReady</c> = tâm trạng đã chấm của ngày (không hỏi thêm, null nếu hôm đó chưa chấm);
/// <c>KellyAtLock</c> = gợi ý Half-Kelly của chính người dùng lúc này, null khi dưới 20 lệnh (không bao giờ tính lại theo hậu kiến).
/// Lỗi đọc nguồn bối cảnh KHÔNG được chặn việc ghi lại lệnh đã khớp: ảnh chụp để null.
/// </summary>
public class PlanSnapshotCapture
{
    private readonly IMoodCheckInRepository _mood;
    private readonly IMediator _mediator;
    private readonly TimeProvider _time;

    public PlanSnapshotCapture(IMoodCheckInRepository mood, IMediator mediator, TimeProvider? time = null)
    {
        _mood = mood;
        _mediator = mediator;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Tâm trạng của hôm nay (ngày lịch Việt Nam) theo MoodCheckIn; chỉ chụp khi chưa khoá.</summary>
    public async Task CaptureMoodAsync(TradePlan plan, CancellationToken ct)
    {
        if (plan.SnapshotLockedAt != null) return;
        MoodState? mood = null;
        try
        {
            var key = VietnamDate.ToDateKey(_time.GetUtcNow().UtcDateTime);
            mood = (await _mood.GetByUserAndDateAsync(plan.UserId, key, ct))?.Mood;
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested)) { /* để null */ }
        plan.CaptureMoodAtReady(mood);
    }

    /// <summary>Gợi ý Half-Kelly theo lịch sử của người dùng (theo chiến lược của kế hoạch nếu có); chỉ chụp khi chưa khoá.</summary>
    public async Task CaptureKellyAsync(TradePlan plan, CancellationToken ct)
    {
        if (plan.SnapshotLockedAt != null) return;
        KellyAtLockSnapshot? snapshot = null;
        try
        {
            var k = await _mediator.Send(new GetKellyFromHistoryQuery { UserId = plan.UserId, StrategyId = plan.StrategyId }, ct);
            if (k.N >= KellyFromHistory.MinDecisiveTrades && k.WinRateLower95 is { } lower)
                snapshot = new KellyAtLockSnapshot { N = k.N, SuggestionFraction = k.HalfKellyCapped, WilsonLowerBound = lower };
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested)) { /* để null */ }
        plan.CaptureKellyAtLock(snapshot);
    }

    /// <summary>
    /// Gọi ngay trước mọi đường có thể khớp lệnh đầu tiên. CHỈ làm việc với kế hoạch Nháp hoặc Sẵn sàng: kế hoạch đã chạy (InProgress trở đi)
    /// mà chưa có ảnh chụp là kế hoạch cũ, và đóng dấu Kelly/tâm trạng của hôm nay lên nó là hậu kiến nên để null mãi mãi.
    /// Đã khoá thì không làm gì (không tốn truy vấn). Kế hoạch chưa từng qua Sẵn sàng thì chụp cả tâm trạng; kế hoạch đã Sẵn sàng
    /// giữ tâm trạng đã chụp lúc chốt, không bị ghi đè bằng tâm trạng lúc khớp.
    /// </summary>
    public async Task BeforeFillAsync(TradePlan plan, CancellationToken ct)
    {
        if (plan.SnapshotLockedAt != null) return;
        if (plan.Status != TradePlanStatus.Draft && plan.Status != TradePlanStatus.Ready) return;
        if (plan.Status == TradePlanStatus.Draft) await CaptureMoodAsync(plan, ct);
        await CaptureKellyAsync(plan, ct);
    }
}
