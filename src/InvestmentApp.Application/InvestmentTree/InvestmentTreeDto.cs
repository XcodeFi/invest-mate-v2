namespace InvestmentApp.Application.InvestmentTree;

public static class TreeGrowthState
{
    /// <summary>Chưa có lệnh nào: "Chưa có kết quả".</summary>
    public const string Seedling = "Seedling";
    /// <summary>Có lệnh nhưng dữ liệu snapshot chưa đủ 12 tháng: không tính kích thước.</summary>
    public const string Young = "Young";
    public const string Growing = "Growing";
}

public static class TreeWeather
{
    public const string Sunny = "sunny";
    public const string Cloudy = "cloudy";
    public const string Storm = "storm";
    public const string None = "none";
}

public class PeriodFruit
{
    public int SweetCount { get; set; }
    public decimal SweetSum { get; set; }
    public int FallenCount { get; set; }
    /// <summary>Tổng lỗ của các lệnh bán lỗ, số âm.</summary>
    public decimal FallenSum { get; set; }
}

public class TreePeriods
{
    public PeriodFruit Month { get; set; } = new();
    public PeriodFruit Quarter { get; set; } = new();
    public PeriodFruit Year { get; set; } = new();
}

public class TreeRoots
{
    public int Lessons { get; set; }
    public int Reviews { get; set; }
    public int LossReviews { get; set; }
}

public class TreeSuggestionDto
{
    public string Code { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string? Route { get; set; }
}

/// <summary>
/// Mọi con số cây đầu tư vẽ và in ra. Phần trăm theo đơn vị phần trăm (−8,0 = −8%). Kênh nào nguồn lỗi thì null/0 và phần còn lại vẫn trả.
/// </summary>
public class InvestmentTreeDto
{
    public string GrowthState { get; set; } = TreeGrowthState.Seedling;
    public bool IsStale { get; set; }
    public DateTime? LatestSnapshotDate { get; set; }
    public DateTime? FirstSnapshotDate { get; set; }

    /// <summary>TWR 12 tháng tròn đến cuối tháng trước (đã loại nạp/rút). Null khi Seedling/Young hoặc không tính được.</summary>
    public decimal? Twr12m { get; set; }
    public decimal? MtdReturn { get; set; }
    /// <summary>True khi <see cref="Twr12m"/> &lt; −100: người chỉ mua không thể lỗ quá 100%, nên số này đến từ dữ liệu nạp/rút/snapshot lệch. Vẫn trả nguyên giá trị, không ẩn, không sửa.</summary>
    public bool Twr12mSuspect { get; set; }
    /// <summary>Như <see cref="Twr12mSuspect"/> nhưng cho <see cref="MtdReturn"/>.</summary>
    public bool MtdSuspect { get; set; }
    public decimal? VnIndexMtd { get; set; }

    public string Weather { get; set; } = TreeWeather.None;
    /// <summary>True khi có lệnh cắt lỗ bị bỏ qua: chỉ ẩn DÒNG chữ thời tiết, bầu trời vẫn vẽ theo thị trường.</summary>
    public bool WeatherTextSuppressed { get; set; }

    public int? Discipline { get; set; }
    public int CareDays { get; set; }
    public IReadOnlyList<string> BreachedSymbols { get; set; } = Array.Empty<string>();

    public int Branches { get; set; }
    public TreeRoots Roots { get; set; } = new();
    public TreePeriods Periods { get; set; } = new();
    public int GreenCount { get; set; }
    public decimal UnrealizedSum { get; set; }

    public TreeSuggestionDto Suggestion { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
}
