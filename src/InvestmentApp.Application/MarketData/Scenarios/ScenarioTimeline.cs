using InvestmentApp.Application.Interfaces;

namespace InvestmentApp.Application.MarketData.Scenarios;

/// <summary>Một tình tiết kịch bản: tín hiệu ở phiên <see cref="SignalIndex"/> (vượt đỉnh, quay lại dưới pivot, thủng đáy hoặc lấy lại), còn hiệu lực tới <see cref="ActiveThrough"/>.</summary>
public sealed record ScenarioInstance(string Key, int SignalIndex, int OriginIndex, int ActiveThrough, decimal Level, decimal InvalidationLevel);

/// <summary>
/// Mọi tình tiết kịch bản của một chuỗi giá ngày đã điều chỉnh, dựng MỘT lần. <see cref="ActiveAt"/> cho biết tại phiên t kịch bản nào đang còn hiệu lực
/// và chỉ phụ thuộc dữ liệu tới hết phiên t (không nhìn trước): bộ dò sản phẩm và bộ back-test cùng gọi đoạn mã này.
/// <list type="bullet">
/// <item>Vượt đỉnh N phiên (N = 20, 55): phiên đóng cửa trên đỉnh cao nhất của N phiên trước (nến vượt ĐẦU TIÊN), cách lần trước ít nhất 20 phiên. Còn hiệu lực 5 phiên và tới khi có phiên đóng cửa dưới pivot.</item>
/// <item>Bẫy tăng: một lần vượt đỉnh 20 phiên mà trong 5 phiên sau có phiên đóng cửa lại dưới pivot; phiên quay lại là tín hiệu. Hết hiệu lực khi đóng cửa lại trên pivot hoặc sau 5 phiên.</item>
/// <item>Thủng đáy 20 phiên: đối xứng. Còn hiệu lực 5 phiên và tới khi có phiên đóng cửa lại trên đáy.</item>
/// <item>Bẫy giảm: một lần thủng đáy mà trong 5 phiên sau có phiên đóng cửa lại trên đáy; phiên lấy lại là tín hiệu, cắt lỗ = đáy thấp nhất của đợt thủng × 0,99. Hết hiệu lực khi giá chạm cắt lỗ hoặc sau 5 phiên.</item>
/// </list>
/// Khác bộ dò mốc trên biểu đồ ở một điểm: thời gian nghỉ 20 phiên tính từ MỌI lần vượt (thủng) đầu tiên chứ không chỉ lần thành bẫy, vì tại phiên t chưa biết lần trước có thành bẫy hay không.
/// </summary>
public sealed class ScenarioTimeline
{
    public const int Window = 5;
    public const int Cooldown = 20;
    public const int ShortLookback = 20;
    public const int LongLookback = 55;
    public const decimal StopFactor = 0.99m;

    private readonly List<ScenarioInstance> _instances;

    public IReadOnlyList<StockPriceData> Bars { get; }
    public IReadOnlyList<ScenarioInstance> Instances => _instances;

    private ScenarioTimeline(IReadOnlyList<StockPriceData> bars, List<ScenarioInstance> instances)
    {
        Bars = bars;
        _instances = instances;
    }

    public static ScenarioTimeline Build(IReadOnlyList<StockPriceData> input)
    {
        var bars = input.OrderBy(b => b.Date).ToList();
        var n = bars.Count;
        var list = new List<ScenarioInstance>();

        var up55 = UpSignals(bars, LongLookback);
        var up20 = UpSignals(bars, ShortLookback);
        var down20 = DownSignals(bars, ShortLookback);

        foreach (var (s, pivot) in up55)
            list.Add(Breakout(ScenarioKeys.Breakout55, bars, s, pivot));

        foreach (var (s, pivot) in up20)
        {
            // cùng một phiên vượt cả đỉnh 55 phiên thì chỉ gọi là vượt đỉnh 55 phiên
            if (!up55.Any(x => x.Index == s)) list.Add(Breakout(ScenarioKeys.Breakout20, bars, s, pivot));
            var f = FirstIndex(bars, s + 1, Math.Min(n - 1, s + Window), b => b.Close < pivot);
            if (f >= 0)
            {
                var back = FirstIndex(bars, f + 1, n - 1, b => b.Close > pivot);
                list.Add(new ScenarioInstance(ScenarioKeys.FailedBreakout, f, s, EndOf(f, back, n), pivot, pivot));
            }
        }

        foreach (var (d, support) in down20)
        {
            var r = FirstIndex(bars, d + 1, Math.Min(n - 1, d + Window), b => b.Close > support);
            var breakdownEnd = r >= 0 ? r - 1 : Math.Min(n - 1, d + Window);
            list.Add(new ScenarioInstance(ScenarioKeys.Breakdown20, d, d, breakdownEnd, support, support));
            if (r < 0) continue;
            var stop = MinLow(bars, d, r) * StopFactor;
            var hit = FirstIndex(bars, r + 1, n - 1, b => b.Low <= stop);
            list.Add(new ScenarioInstance(ScenarioKeys.BearTrap, r, d, EndOf(r, hit, n), support, stop));
        }

        return new ScenarioTimeline(bars, list.OrderBy(i => i.SignalIndex).ThenBy(i => i.Key, StringComparer.Ordinal).ToList());
    }

    /// <summary>Các tình tiết còn hiệu lực tại phiên t (chưa sắp thứ tự, chưa cắt số lượng).</summary>
    public List<ScenarioState> ActiveAt(int t)
        => _instances.Where(i => i.SignalIndex <= t && t <= i.ActiveThrough).Select(i => ScenarioTexts.ToState(i, Bars, t)).ToList();

    /// <summary>Mọi tình tiết của một loại, cũ trước.</summary>
    public List<ScenarioInstance> EpisodesOf(string key) => _instances.Where(i => i.Key == key).OrderBy(i => i.SignalIndex).ToList();

    /// <summary>Lần thủng đáy này có thành bẫy giảm (lấy lại đáy trong 5 phiên) không.</summary>
    public bool BecameBearTrap(ScenarioInstance breakdown)
        => breakdown.Key == ScenarioKeys.Breakdown20 && _instances.Any(i => i.Key == ScenarioKeys.BearTrap && i.OriginIndex == breakdown.OriginIndex);

    private static ScenarioInstance Breakout(string key, List<StockPriceData> bars, int s, decimal pivot)
    {
        var n = bars.Count;
        var f = FirstIndex(bars, s + 1, Math.Min(n - 1, s + Window), b => b.Close < pivot);
        return new ScenarioInstance(key, s, s, f >= 0 ? f - 1 : Math.Min(n - 1, s + Window), pivot, pivot);
    }

    /// <summary>Hiệu lực tới hết 5 phiên sau tín hiệu, hoặc tới ngay trước phiên làm hết hiệu lực (nếu có), không quá phiên cuối.</summary>
    private static int EndOf(int signal, int invalidatedAt, int n)
        => Math.Min(Math.Min(n - 1, signal + Window), invalidatedAt >= 0 ? invalidatedAt - 1 : int.MaxValue);

    private static List<(int Index, decimal Level)> UpSignals(List<StockPriceData> bars, int lookback)
    {
        var list = new List<(int, decimal)>();
        var last = int.MinValue / 2;
        for (var t = lookback + 1; t < bars.Count; t++)
        {
            var pivot = MaxHigh(bars, t - lookback, t - 1);
            var prev = MaxHigh(bars, t - 1 - lookback, t - 2);
            if (!(bars[t].Close > pivot) || bars[t - 1].Close > prev || t - last < Cooldown) continue;
            list.Add((t, pivot));
            last = t;
        }
        return list;
    }

    private static List<(int Index, decimal Level)> DownSignals(List<StockPriceData> bars, int lookback)
    {
        var list = new List<(int, decimal)>();
        var last = int.MinValue / 2;
        for (var t = lookback + 1; t < bars.Count; t++)
        {
            var support = MinLow(bars, t - lookback, t - 1);
            var prev = MinLow(bars, t - 1 - lookback, t - 2);
            if (!(bars[t].Close < support) || bars[t - 1].Close < prev || t - last < Cooldown) continue;
            list.Add((t, support));
            last = t;
        }
        return list;
    }

    private static decimal MaxHigh(List<StockPriceData> bars, int from, int to)
    {
        var max = decimal.MinValue;
        for (var k = Math.Max(0, from); k <= to; k++) max = Math.Max(max, bars[k].High);
        return max;
    }

    private static decimal MinLow(List<StockPriceData> bars, int from, int to)
    {
        var min = decimal.MaxValue;
        for (var k = Math.Max(0, from); k <= to; k++) min = Math.Min(min, bars[k].Low);
        return min;
    }

    private static int FirstIndex(List<StockPriceData> bars, int from, int to, Func<StockPriceData, bool> match)
    {
        for (var k = from; k <= to; k++)
            if (match(bars[k])) return k;
        return -1;
    }
}
