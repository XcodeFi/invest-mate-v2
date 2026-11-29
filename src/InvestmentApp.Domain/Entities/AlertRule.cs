using MongoDB.Bson.Serialization.Attributes;

namespace InvestmentApp.Domain.Entities;

/// <summary>
/// Alert rule entity - defines conditions for triggering alerts.
/// </summary>
public class AlertRule : AggregateRoot
{
    public string UserId { get; private set; }
    public string? PortfolioId { get; private set; }
    public string Name { get; private set; }
    public string AlertType { get; private set; }        // PriceAlert, DrawdownAlert, StopLossNear, etc.
    public string Condition { get; private set; }         // Above, Below, Exceeds
    public decimal Threshold { get; private set; }
    public string? Symbol { get; private set; }           // For price alerts
    public string Channel { get; private set; }           // InApp, Email
    public bool IsActive { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? LastTriggeredAt { get; private set; }

    /// <summary>
    /// Còn "lên đạn" không: cảnh báo bắn MỘT lần rồi tắt đạn (<see cref="MarkTriggered"/>), phải đặt lại (<see cref="Rearm"/>) mới bắn tiếp.
    /// Tài liệu cũ không có trường này đọc ra true (lên đạn), như hành vi mong đợi của quy tắc chưa từng bắn.
    /// </summary>
    public bool IsArmed { get; private set; } = true;

    /// <summary>
    /// Lúc người dùng đặt ngưỡng hiện tại (tạo hoặc đổi ngưỡng/điều kiện): mốc để điều chỉnh ngưỡng theo sự kiện quyền xảy ra SAU đó
    /// (<c>UpdatedAt</c> không dùng được vì đổi tên hay bật/tắt cũng làm nó nhảy). Null với quy tắc cũ: lùi về <see cref="CreatedAt"/>.
    /// </summary>
    public DateTime? ThresholdSetAt { get; private set; }

    [BsonIgnore]
    public DateTime EffectiveThresholdSetAt => ThresholdSetAt ?? CreatedAt;

    /// <summary>Lần kiểm tra gần nhất của job giá (UTC); null = chưa kiểm tra lần nào.</summary>
    public DateTime? LastCheckedAt { get; private set; }

    /// <summary>Kết quả lần kiểm tra gần nhất: <c>ok</c>, <c>stale</c> (chưa có giá mới), <c>no_price</c> (chưa có giá) hoặc <c>not_applicable</c>; null = chưa kiểm tra.</summary>
    public string? LastCheckNote { get; private set; }

    /// <summary>Kênh hiệu lực: Email không có bộ gửi nên luôn coi là InApp (quy tắc cũ chọn Email vẫn chạy).</summary>
    [BsonIgnore]
    public string EffectiveChannel => string.Equals(Channel, "Email", StringComparison.OrdinalIgnoreCase) ? "InApp" : Channel;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    [BsonConstructor]
    public AlertRule() { } // MongoDB

    public AlertRule(string userId, string name, string alertType,
        string condition, decimal threshold, string channel,
        string? portfolioId = null, string? symbol = null)
    {
        Id = Guid.NewGuid().ToString();
        UserId = userId ?? throw new ArgumentNullException(nameof(userId));
        Name = name ?? throw new ArgumentNullException(nameof(name));
        AlertType = alertType ?? throw new ArgumentNullException(nameof(alertType));
        Condition = condition ?? "Exceeds";
        Threshold = threshold;
        Channel = NormalizeChannel(channel);
        PortfolioId = portfolioId;
        Symbol = NormalizeSymbol(symbol);
        IsActive = true;
        IsDeleted = false;
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
        ThresholdSetAt = CreatedAt;
    }

    /// <summary>Mã cổ phiếu luôn lưu dạng cắt khoảng trắng và viết hoa (" fpt" và "FPT" là cùng một mã khi gom giá và so khớp).</summary>
    private static string? NormalizeSymbol(string? symbol) => symbol?.Trim().ToUpperInvariant();

    /// <summary>Email không có bộ gửi: chọn Email vẫn lưu và chạy như InApp.</summary>
    private static string NormalizeChannel(string? channel)
        => string.IsNullOrWhiteSpace(channel) || string.Equals(channel, "Email", StringComparison.OrdinalIgnoreCase) ? "InApp" : channel;

    public void Update(string? name = null, string? alertType = null,
        string? condition = null, decimal? threshold = null,
        string? channel = null, bool? isActive = null,
        string? symbol = null, string? portfolioId = null)
    {
        // Đổi điều kiện hay ngưỡng (khác giá trị hiện có) là một quy tắc mới: lên đạn lại và đặt lại mốc điều chỉnh quyền. So sánh TRƯỚC khi gán.
        var newCondition = condition != null && condition != Condition;
        var newThreshold = threshold.HasValue && threshold.Value != Threshold;

        if (name != null) Name = name;
        if (alertType != null) AlertType = alertType;
        if (condition != null) Condition = condition;
        if (newCondition || newThreshold)
        {
            IsArmed = true;
            ThresholdSetAt = DateTime.UtcNow;
        }
        if (threshold.HasValue) Threshold = threshold.Value;
        if (channel != null) Channel = NormalizeChannel(channel);
        if (isActive.HasValue) IsActive = isActive.Value;
        if (symbol != null) Symbol = NormalizeSymbol(symbol);
        if (portfolioId != null) PortfolioId = portfolioId;
        UpdatedAt = DateTime.UtcNow;
        IncrementVersion();
    }

    /// <summary>Đã bắn: ghi mốc và tắt đạn (bắn một lần, không lặp). Gọi <see cref="Rearm"/> để theo dõi lại.</summary>
    public void MarkTriggered()
    {
        LastTriggeredAt = DateTime.UtcNow;
        IsArmed = false;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Lên đạn lại sau khi đã bắn: lần kiểm tra kế tiếp có thể bắn lại.</summary>
    public void Rearm()
    {
        IsArmed = true;
        LastCheckNote = null;
        UpdatedAt = DateTime.UtcNow;
        IncrementVersion();
    }

    /// <summary>Ghi lại một lần job giá đã kiểm tra quy tắc này (không đổi trạng thái bắn).</summary>
    public void RecordCheck(DateTime checkedAtUtc, string note)
    {
        LastCheckedAt = checkedAtUtc;
        LastCheckNote = note;
    }

    public void SoftDelete()
    {
        IsDeleted = true;
        UpdatedAt = DateTime.UtcNow;
        IncrementVersion();
    }
}
