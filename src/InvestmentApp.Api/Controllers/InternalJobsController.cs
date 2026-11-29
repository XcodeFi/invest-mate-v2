using InvestmentApp.Api.Auth;
using InvestmentApp.Application.Common.Interfaces;
using InvestmentApp.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InvestmentApp.Api.Controllers;

/// <summary>
/// Endpoints invoked by Cloud Scheduler on a cron schedule. All endpoints require an OIDC
/// ID token from a Google service account in the <c>Jobs:AllowedSchedulerSAs</c> allowlist.
///
/// Idempotent — calling any endpoint twice in quick succession just re-runs the underlying
/// job (snapshots dedupe by date, prices upsert by symbol+date).
/// </summary>
[ApiController]
[Route("internal/jobs")]
[Authorize(AuthenticationSchemes = GcpOidcExtensions.SchemeName, Policy = GcpOidcExtensions.PolicyName)]
public class InternalJobsController : ControllerBase
{
    private readonly IPriceSnapshotJobService _priceJob;
    private readonly ISnapshotService _snapshotService;
    private readonly ICurrencyService _currencyService;
    private readonly IScenarioEvaluationService _scenarioService;
    private readonly IDailyFlowWarmup _flowWarmup;
    private readonly ILogger<InternalJobsController> _logger;
    private readonly TimeSpan _flowTimeout;

    /// <summary>Hạn của một lượt dòng tiền: cùng hạn với lượt gọi trong job giá, thấp hơn hạn 180s của Cloud Scheduler và 300s của Cloud Run.</summary>
    public static readonly TimeSpan FlowTimeout = InvestmentApp.Infrastructure.Services.PriceSnapshotJobService.DefaultFlowTimeout;

    public InternalJobsController(
        IPriceSnapshotJobService priceJob,
        ISnapshotService snapshotService,
        ICurrencyService currencyService,
        IScenarioEvaluationService scenarioService,
        IDailyFlowWarmup flowWarmup,
        ILogger<InternalJobsController> logger,
        TimeSpan? flowTimeout = null)
    {
        _priceJob = priceJob;
        _snapshotService = snapshotService;
        _currencyService = currencyService;
        _scenarioService = scenarioService;
        _flowWarmup = flowWarmup;
        _logger = logger;
        _flowTimeout = flowTimeout ?? FlowTimeout;
    }

    [HttpPost("prices")]
    public async Task<IActionResult> RunPrices(CancellationToken cancellationToken)
    {
        _logger.LogInformation("InternalJobs.prices triggered");
        var result = await _priceJob.RunAsync(cancellationToken);
        return Ok(result);
    }

    [HttpPost("snapshot")]
    public async Task<IActionResult> RunSnapshot(CancellationToken cancellationToken)
    {
        _logger.LogInformation("InternalJobs.snapshot triggered");
        await _snapshotService.TakeAllSnapshotsAsync(cancellationToken);
        return Ok(new { Status = "ok" });
    }

    [HttpPost("exchange-rate")]
    public async Task<IActionResult> RunExchangeRate(CancellationToken cancellationToken)
    {
        _logger.LogInformation("InternalJobs.exchange-rate triggered");
        await _currencyService.RefreshRatesAsync(cancellationToken);
        return Ok(new { Status = "ok" });
    }

    [HttpPost("scenario-eval")]
    public async Task<IActionResult> RunScenarioEval(CancellationToken cancellationToken)
    {
        _logger.LogInformation("InternalJobs.scenario-eval triggered");
        var triggered = await _scenarioService.EvaluateAllAsync(cancellationToken);
        return Ok(new { TriggeredCount = triggered.Count });
    }

    /// <summary>
    /// Làm mới kho dòng tiền (ADR-0023). Có job riêng vì lượt gọi cuối job giá chạy lúc 09:00-14:45 giờ Việt Nam,
    /// trong khi warmup chỉ làm việc sau 15:30: chạy sau giờ đóng cửa, ngoài khung của job giá.
    /// </summary>
    [HttpPost("daily-flow")]
    public async Task<IActionResult> RunDailyFlow(CancellationToken cancellationToken)
    {
        _logger.LogInformation("InternalJobs.daily-flow triggered");
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_flowTimeout);
        try
        {
            var outcome = await _flowWarmup.RunAsync(cts.Token);
            return Ok(outcome);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (OperationCanceledException)
        {
            // Hạn nội bộ: trả 200 để Cloud Scheduler không thử lại dồn dập; mã nào đã ghi thì giữ, lượt sau làm tiếp.
            _logger.LogWarning("InternalJobs.daily-flow exceeded {Seconds}s and was cut off", _flowTimeout.TotalSeconds);
            return Ok(new DailyFlowWarmupOutcome(0, 0, "timed-out"));
        }
    }
}
