using InvestmentApp.Application.Interfaces;
using InvestmentApp.Domain.Constants;
using InvestmentApp.Infrastructure.Repositories;

namespace InvestmentApp.Infrastructure.Tests.Backtest;

/// <summary>
/// Chạy back-test v2 của kịch bản trên chuỗi giá đã điều chỉnh đã lưu của VN30. CHỈ ĐỌC: dùng đúng <see cref="AdjustedPriceSeriesStore.GetAsync"/>, không ghi cơ sở dữ liệu, không gọi nguồn ngoài; việc ghi duy nhất là hai tệp
/// (báo cáo chữ và đoạn mã hằng số). Cùng cách kết nối tường minh với <see cref="PatternBacktestLive"/> (PATTERN_BACKTEST_MONGO_CONN và PATTERN_BACKTEST_MONGO_DB, không có đường dự phòng, không in chuỗi kết nối).
/// Cách chạy: <c>PATTERN_BACKTEST=1 PATTERN_BACKTEST_MONGO_CONN=... PATTERN_BACKTEST_MONGO_DB=... PATTERN_BACKTEST_OUT=... dotnet test tests/InvestmentApp.Infrastructure.Tests --filter ScenarioBacktestLive</c>;
/// đoạn mã ghi ra PATTERN_BACKTEST_OUT + ".snapshot.txt".
/// </summary>
public class ScenarioBacktestLive
{
    [LiveBacktestFact]
    public async Task run_scenarios_on_vn30_adjusted_series_read_only()
    {
        var (conn, dbName) = PatternBacktestLive.ResolveConnection(Environment.GetEnvironmentVariable);
        var store = new AdjustedPriceSeriesStore(PatternBacktestLive.OpenReadOnly(conn, dbName));
        Console.WriteLine($"Back-test kịch bản CHỈ ĐỌC, cơ sở dữ liệu: {dbName}");

        var series = new List<(string, IReadOnlyList<StockPriceData>)>();
        var failed = new List<string>();
        DateTime? from = null, to = null;
        foreach (var symbol in Vn30Basket.Symbols)
        {
            try
            {
                var snap = await store.GetAsync(symbol);
                if (snap == null || snap.Bars.Count < ScenarioBacktestPrerequisites.MinBars) continue;
                var bars = snap.Bars.OrderBy(b => b.Date).ToList();
                from = from == null || bars[0].Date < from ? bars[0].Date : from;
                to = to == null || bars[^1].Date > to ? bars[^1].Date : to;
                series.Add((symbol, bars));
            }
            catch (Exception ex)
            {
                failed.Add($"{symbol}:{ex.GetType().Name}");   // chỉ tên kiểu: thông báo lỗi có thể lộ máy chủ
            }
        }

        var rows = ScenarioBacktestCore.Run(series);
        var report = $"Cơ sở dữ liệu: {dbName} (chỉ đọc)\n" + ScenarioBacktestCore.Format(rows, series.Count, from ?? DateTime.MinValue, to ?? DateTime.MinValue);
        if (failed.Count > 0) report += $"\nMã lỗi khi đọc ({failed.Count}): {string.Join(", ", failed)}\n";
        var code = ScenarioBacktestCore.ToSnapshotCode(rows, DateTime.UtcNow.Date, from ?? DateTime.MinValue, to ?? DateTime.MinValue, $"{series.Count} mã VN30 hiện tại");

        var path = Environment.GetEnvironmentVariable("PATTERN_BACKTEST_OUT") ?? Path.Combine(Path.GetTempPath(), "scenario-backtest-report.txt");
        await File.WriteAllTextAsync(path, report);
        await File.WriteAllTextAsync(path + ".snapshot.txt", code);
        Console.WriteLine(report);
        Console.WriteLine($"Báo cáo đã ghi: {path}");
    }
}

/// <summary>Số phiên tối thiểu để một mã vào back-test (đủ 56 phiên cho bộ dò, cộng khoảng quan sát).</summary>
internal static class ScenarioBacktestPrerequisites
{
    public const int MinBars = 120;
}
