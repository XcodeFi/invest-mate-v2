using InvestmentApp.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace InvestmentApp.Infrastructure.Services.ProviderHealth;

/// <summary>Kênh cảnh báo vận hành mặc định: chỉ ghi log mức Error. Telegram sẽ là một bản cài khác của <see cref="IOpsAlertChannel"/> (Phần B), không đụng provider.</summary>
public sealed class LogOpsAlertChannel : IOpsAlertChannel
{
    private readonly ILogger<LogOpsAlertChannel> _logger;

    public LogOpsAlertChannel(ILogger<LogOpsAlertChannel> logger) => _logger = logger;

    public Task SendAsync(OpsAlert alert, CancellationToken ct = default)
    {
        _logger.LogError("{Title}: khối {Section}, {Count} mã phân biệt ({Symbols}) từ {FirstSeenUtc:O}. {Detail}",
            alert.Title, alert.Section, alert.Symbols.Count, string.Join(", ", alert.Symbols), alert.FirstSeenUtc, alert.Detail);
        return Task.CompletedTask;
    }
}
