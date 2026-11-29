using System.Globalization;
using InvestmentApp.Application.MarketData.Character;
using InvestmentApp.Application.MarketData.Valuation;

namespace InvestmentApp.Application.MarketData.Screener;

/// <summary>
/// Bộ luật sàng lọc, thuần hàm: áp ngưỡng LÊN kho dữ liệu đã lấy (không bao giờ quyết định việc gọi nguồn).
/// Tầng 1 loại (diện đặc biệt/hủy niêm yết HOSE, thanh khoản, giá, vốn hoá), tầng 2 chất lượng, tầng 3 xu hướng.
/// Cờ đầu cơ chỉ gắn nhãn, không loại. Cố ý không có điểm số hay thứ hạng (ADR-0020).
/// </summary>
public static class ScreenerRules
{
    private const string HnxNote = "chưa kiểm được danh sách cảnh báo HNX";
    private const string UpcomNote = "chưa kiểm được danh sách cảnh báo UPCOM";
    private const decimal SmallCapBn = 5_000m;
    private const int Rs1mHotRank = 95;
    private const int Rs52wHotRank = 90;
    private const int FadedRs1mRank = 20;

    private const int AgainstSectorRank = 70;
    private const decimal AgainstSectorGap = 10m;
    private const int HoldingUpRank = 70;

    private enum Category { Exclusion, Quality, Trend, Value, Character }

    private const string NotEnoughKey = "Chưa đủ mã để so P/E";
    private const string InvalidPeKey = "P/E không hợp lệ để so ngành";
    private const string NotBelowKey = "P/E không thấp hơn trung vị ngành";
    private const string PresetTradeoffNote = "Chế độ này bỏ tầng xu hướng nên không tính số mã \"loại vì định giá/chất lượng nhưng xu hướng tốt\".";

    private sealed record Failure(Category Category, string Key, string Detail);

    public static ScreenerResult Evaluate(ScreenerSnapshot snapshot, ScreenerCriteria criteria, ScreenerContext? context = null)
    {
        if (snapshot.UnavailableReason != null)
        {
            return new ScreenerResult
            {
                Status = "unavailable",
                Reason = snapshot.UnavailableReason,
                Notes = snapshot.Notes.ToList(),
                Lookup = criteria.LookupSymbol == null ? null
                    : new ScreenerLookup { Symbol = criteria.LookupSymbol, State = "not_in_universe", Reason = snapshot.UnavailableReason }
            };
        }

        var floors = criteria.Floors.ToHashSet(StringComparer.Ordinal);
        if (criteria.IncludeUpcom) floors.Add("UPCOM");

        var statusBySymbol = snapshot.Hose?.Statuses
            .GroupBy(s => s.Symbol, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var delisted = snapshot.Hose?.Delistings.Select(d => d.Symbol).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // So ngành tính MỘT lần trên toàn kho (bộ nhớ, không gọi nguồn); mỗi dòng đạt nhận phần của mình.
        var industry = IndustryComparer.CompareAll(snapshot.Rows);
        // Trung vị P/E ngành chỉ tính khi cần (chế độ "P/E thấp hơn trung vị ngành"), trên tập cố định.
        var sectorPe = criteria.BelowSectorPe ? SectorPeCalculator.Compute(snapshot.Rows) : null;
        var passed = new List<ScreenerPassedRow>();
        var unverified = new List<ScreenerPassedRow>();
        var excluded = new List<ScreenerExcludedRow>();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var sectors = new Dictionary<string, ScreenerSectorCount>(StringComparer.Ordinal);
        var tradeoff = 0;
        ScreenerLookup? lookup = null;

        foreach (var row in snapshot.Rows)
        {
            var hoseUnverified = false;
            var failures = Evaluate(row, criteria, floors, statusBySymbol, delisted, snapshot.Hose == null, sectorPe, ref hoseUnverified);
            ScreenerPassedRow? candidate = null;
            if (failures.Count == 0)
            {
                candidate = ToPassed(row, criteria, context, industry, sectorPe);
                var missing = criteria.CharacterTags.Where(t => !candidate.Character!.Tags.Any(x => x.Key == t)).ToList();
                if (missing.Count > 0)
                    failures.Add(new Failure(Category.Character, "character_filter",
                        $"Không có đủ tính chất đã chọn: thiếu {string.Join(", ", missing.Select(LabelOf))}"));
            }
            var sector = string.IsNullOrWhiteSpace(row.IcbGroup) ? "n/a" : row.IcbGroup!;
            if (!sectors.TryGetValue(sector, out var sectorCount)) sectors[sector] = sectorCount = new ScreenerSectorCount { Name = IcbNames.NameOf(row.IcbGroup) };

            string state;
            string? reason = null;
            if (failures.Count > 0)
            {
                var first = failures[0];
                excluded.Add(new ScreenerExcludedRow { Symbol = row.Symbol, Floor = row.Floor, Reason = first.Detail });
                counts[first.Key] = counts.GetValueOrDefault(first.Key) + 1;
                sectorCount.Excluded++;
                if (failures.All(f => f.Category == Category.Quality)) tradeoff++;
                state = "excluded";
                reason = first.Detail;
            }
            else if (hoseUnverified)
            {
                unverified.Add(candidate!);
                state = "unverified_hose";
            }
            else
            {
                passed.Add(candidate!);
                sectorCount.Passed++;
                state = "passed";
            }

            if (criteria.LookupSymbol != null && string.Equals(row.Symbol, criteria.LookupSymbol, StringComparison.OrdinalIgnoreCase))
                lookup = new ScreenerLookup { Symbol = row.Symbol, State = state, Reason = reason };
        }

        if (criteria.LookupSymbol != null && lookup == null)
            lookup = new ScreenerLookup
            {
                Symbol = criteria.LookupSymbol,
                State = "not_in_universe",
                Reason = "Mã không có trong dữ liệu sàng lọc (không niêm yết, hoặc thiếu giá/vốn hoá ở nguồn)."
            };

        var notes = snapshot.Notes.ToList();
        if (criteria.SkipTrendLayer) notes.Add(PresetTradeoffNote);
        if (snapshot.Hose == null)
            notes.Add("Chưa kiểm được trạng thái (HOSE): không lấy được danh sách diện đặc biệt/hủy niêm yết của HOSE, nên các mã HOSE đạt tiêu chí được tách riêng, chưa xếp vào danh sách đạt.");
        else if (snapshot.HoseStale)
            notes.Add("Danh sách diện đặc biệt/hủy niêm yết của HOSE là dữ liệu cũ (lần làm mới gần nhất bị lỗi).");

        var result = new ScreenerResult
        {
            Status = snapshot.Stale ? "stale" : "ok",
            Stale = snapshot.Stale,
            AsOf = snapshot.AsOf,
            HoseListsAsOf = snapshot.HoseAsOf,
            HoseListsStale = snapshot.HoseStale,
            UniverseCount = snapshot.Rows.Count,
            Passed = passed.OrderBy(r => r.Symbol, StringComparer.Ordinal).ToList(),
            UnverifiedHose = unverified.OrderBy(r => r.Symbol, StringComparer.Ordinal).ToList(),
            ExcludedCounts = counts.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToDictionary(kv => kv.Key, kv => kv.Value),
            SectorCounts = sectors.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToDictionary(kv => kv.Key, kv => kv.Value),
            TradeoffCount = criteria.SkipTrendLayer ? null : tradeoff,
            Preset = criteria.Preset,
            PresetNote = criteria.Preset == ScreenerCriteria.PresetDownturnValue ? ScreenerResult.DownturnValueNote : null,
            Lookup = lookup,
            Notes = notes,
            MarketContext = context?.Market,
            Sectors = context?.Sectors
        };

        if (!criteria.IncludeExcluded) return result;

        var ordered = excluded.OrderBy(e => e.Symbol, StringComparer.Ordinal).ToList();
        return new ScreenerResult
        {
            Status = result.Status, Stale = result.Stale, AsOf = result.AsOf, HoseListsAsOf = result.HoseListsAsOf,
            HoseListsStale = result.HoseListsStale, UniverseCount = result.UniverseCount, Passed = result.Passed,
            UnverifiedHose = result.UnverifiedHose, ExcludedCounts = result.ExcludedCounts, SectorCounts = result.SectorCounts,
            TradeoffCount = result.TradeoffCount, Preset = result.Preset, PresetNote = result.PresetNote, Lookup = result.Lookup, Notes = result.Notes,
            MarketContext = result.MarketContext, Sectors = result.Sectors,
            ExcludedTotal = ordered.Count,
            Excluded = ordered.Skip(criteria.ExcludedSkip).Take(criteria.ExcludedTake).ToList()
        };
    }

    private static List<Failure> Evaluate(
        ScreenerRow row, ScreenerCriteria c, HashSet<string> floors,
        Dictionary<string, HoseStatusEntry>? statusBySymbol, HashSet<string>? delisted, bool hoseListsMissing,
        Dictionary<string, SectorPe>? sectorPe, ref bool hoseUnverified)
    {
        var failures = new List<Failure>();

        if (!floors.Contains(row.Floor))
        {
            failures.Add(row.Floor == "UPCOM"
                ? new Failure(Category.Exclusion, "UPCOM chưa bật", "UPCOM chưa được bật (thanh khoản thấp, nhiều mã đầu cơ, chưa có danh sách cảnh báo)")
                : new Failure(Category.Exclusion, "Ngoài sàn đã chọn", $"Sàn {row.Floor} không nằm trong phạm vi đã chọn"));
            return failures;
        }

        if (row.Floor == "HOSE")
        {
            if (hoseListsMissing) hoseUnverified = true;
            else
            {
                if (statusBySymbol!.TryGetValue(row.Symbol, out var status))
                    failures.Add(new Failure(Category.Exclusion, $"HOSE: {status.ListName}", $"{status.ListName}: {status.Reason}"));
                else if (delisted!.Contains(row.Symbol))
                    failures.Add(new Failure(Category.Exclusion, "HOSE: sắp hủy niêm yết", "HOSE đã công bố hủy niêm yết"));
            }
        }

        // Tầng 1: thanh khoản, giá, vốn hoá. Thiếu dữ liệu thì loại (không coi là đạt).
        var adtv = row.AdtvBn;
        if (adtv is null || adtv < c.MinAdtvBn)
            failures.Add(new Failure(Category.Exclusion, "Thanh khoản thấp",
                adtv is null ? "Thanh khoản: thiếu dữ liệu khối lượng giao dịch"
                    : $"Thanh khoản thấp: giá trị giao dịch bình quân 10 phiên {Fmt(adtv.Value)} tỷ, dưới {Fmt(c.MinAdtvBn)} tỷ"));
        if (row.PriceVnd < c.MinPriceVnd)
            failures.Add(new Failure(Category.Exclusion, "Giá thấp", $"Giá {Fmt(row.PriceVnd)} đ, dưới {Fmt(c.MinPriceVnd)} đ"));
        if (row.MarketCapBn < c.MinMarketCapBn)
            failures.Add(new Failure(Category.Exclusion, "Vốn hoá nhỏ", $"Vốn hoá {Fmt(row.MarketCapBn)} tỷ, dưới {Fmt(c.MinMarketCapBn)} tỷ"));

        // Tầng 2: chất lượng.
        if (!c.SkipQualityLayer)
        {
            if (row.ProfitAfterTaxBn is null || row.Roe is null)
                failures.Add(new Failure(Category.Quality, "Thiếu dữ liệu chất lượng", "Thiếu dữ liệu lợi nhuận hoặc ROE"));
            else
            {
                if (row.ProfitAfterTaxBn <= 0)
                    failures.Add(new Failure(Category.Quality, "Lợi nhuận sau thuế không dương", "Lợi nhuận sau thuế không dương"));
                if (row.Roe < c.MinRoe)
                    failures.Add(new Failure(Category.Quality, "ROE thấp", $"ROE {Fmt(row.Roe.Value)}%, dưới {Fmt(c.MinRoe)}%"));
            }
        }
        if (c.MaxPe is { } maxPe && !(row.Pe4Q is > 0 && row.Pe4Q <= maxPe))
            failures.Add(new Failure(Category.Quality, "P/E ngoài trần",
                row.Pe4Q is > 0 ? $"P/E {Fmt(row.Pe4Q.Value)}, trên trần {Fmt(maxPe)}" : "P/E không hợp lệ (âm hoặc thiếu) khi đang đặt trần P/E"));

        // Chế độ "P/E thấp hơn trung vị ngành" (loại riêng, không thuộc tầng chất lượng): P/E dương, ngành đủ 15 mã có P/E dương, và P/E CHẶT thấp hơn trung vị.
        if (c.BelowSectorPe)
        {
            if (row.Pe4Q is not > 0)
                failures.Add(new Failure(Category.Value, InvalidPeKey, "P/E không hợp lệ để so ngành (âm, bằng 0 hoặc thiếu): không coi là rẻ"));
            else
            {
                var pe = !string.IsNullOrWhiteSpace(row.IcbGroup) && sectorPe!.TryGetValue(row.IcbGroup!, out var s) ? s : null;
                if (pe is not { Conclusive: true })
                    failures.Add(new Failure(Category.Value, NotEnoughKey,
                        $"Chưa đủ mã để so P/E: ngành có {pe?.N ?? 0} mã có P/E dương, cần ít nhất {SectorStrengthCalculator.MinSectorN}; không coi là rẻ"));
                else if (!(row.Pe4Q < pe.Median))
                    failures.Add(new Failure(Category.Value, NotBelowKey, $"P/E {Fmt(row.Pe4Q.Value)}, không thấp hơn trung vị ngành {Fmt(pe.Median!.Value)} ({pe.N} mã)"));
            }
        }

        // Tầng 3: xu hướng. RS là xếp hạng phân vị 1–99, nên "mạnh hơn thị trường" nghĩa là xếp hạng đạt ngưỡng (mặc định 50 = trung vị). Bị bỏ bằng cờ tường minh ở chế độ giảm.
        if (c.SkipTrendLayer) { }
        else if (row.Rs3m is null)
            failures.Add(new Failure(Category.Trend, "Thiếu dữ liệu xu hướng", "Thiếu dữ liệu xu hướng: nguồn không có xếp hạng sức mạnh 3 tháng của mã này"));
        else if (row.Rs3m < c.MinRs3m)
            failures.Add(new Failure(Category.Trend, "Sức mạnh giá 3 tháng yếu", $"Xếp hạng sức mạnh 3 tháng {row.Rs3m}/99, dưới ngưỡng P{c.MinRs3m} (trong toàn bộ mã niêm yết)"));

        return failures;
    }

    private static ScreenerPassedRow ToPassed(ScreenerRow row, ScreenerCriteria c, ScreenerContext? context, IReadOnlyDictionary<string, IndustryComparison> industry,
        Dictionary<string, SectorPe>? sectorPe)
    {
        var reasons = new List<string>
        {
            $"Thanh khoản đạt (giá trị giao dịch bình quân 10 phiên {Fmt(row.AdtvBn ?? 0)} tỷ)",
            $"Giá {Fmt(row.PriceVnd)} đ, vốn hoá {Fmt(row.MarketCapBn)} tỷ"
        };
        if (!c.SkipQualityLayer) reasons.Add($"Chất lượng: lãi ròng dương, ROE {Fmt(row.Roe ?? 0)}%");
        if (c.SkipTrendLayer) reasons.Add($"Xu hướng: bỏ qua theo chế độ (xếp hạng sức mạnh 3 tháng {(row.Rs3m is { } r3 ? r3 + "/99" : "không có")})");
        else reasons.Add($"Xu hướng: xếp hạng sức mạnh 3 tháng {row.Rs3m}/99, từ P{c.MinRs3m} trở lên (trong toàn bộ mã niêm yết)");
        SectorPe? pe = c.BelowSectorPe && !string.IsNullOrWhiteSpace(row.IcbGroup) && sectorPe!.TryGetValue(row.IcbGroup!, out var found) ? found : null;
        if (pe is { Conclusive: true } && row.Pe4Q is { } ownPe)
            reasons.Add($"P/E {Fmt(ownPe)} thấp hơn trung vị ngành {Fmt(pe.Median!.Value)} ({pe.N} mã có P/E dương)");

        // Cờ biến động: dựa trên xếp hạng tương đối, chỉ để người dùng cân nhắc, không loại mã. Mỗi cờ ghi kèm giá trị.
        var flags = new List<string>();
        if (row.Rs1m >= Rs1mHotRank && row.MarketCapBn < SmallCapBn)
            flags.Add($"RS1T {row.Rs1m}/99, vốn hoá nhỏ");
        if (row.Beta >= StockCharacterRules.HighBeta)
            flags.Add($"beta cao ({Fmt(row.Beta.Value)})");
        if (row.Rs52w >= Rs52wHotRank && row.MarketCapBn < SmallCapBn)
            flags.Add($"RS52T {row.Rs52w}/99, vốn hoá nhỏ");
        if (row.Rs52w >= Rs52wHotRank && row.Rs1m <= FadedRs1mRank)
            flags.Add($"tăng nóng rồi gãy (RS52T {row.Rs52w}/99, RS1T {row.Rs1m}/99)");

        // Cờ lệch bối cảnh (chỉ gắn nhãn, không loại): so với CÙNG tập cố định của bảng ngành, ghi kèm số. Chưa có bối cảnh hoặc ngành ít mã thì không gắn.
        var sector = context?.Sectors?.Find(row.IcbGroup);
        var popMedian = context?.Sectors?.PopulationMedianRs3m;
        if (row.Rs3m is { } rs && rs >= AgainstSectorRank && sector is { Conclusive: true, MedianRs3m: { } secMedian } && popMedian is { } pop && secMedian <= pop - AgainstSectorGap)
            flags.Add($"Ngược ngành: RS3T {rs}/99, trung vị ngành {Fmt(secMedian)}, trung vị toàn thị trường {Fmt(pop)}");
        if (context?.Market is { Available: true, State: MarketContext.StateAdverse } && row.Rs3m is { } rsAdverse && rsAdverse >= HoldingUpRank)
            flags.Add($"Mạnh khi thị trường nghịch: RS3T {rsAdverse}/99");

        var notes = new List<string>();
        if (row.Floor == "HNX") notes.Add(HnxNote);
        if (row.Floor == "UPCOM") notes.Add(UpcomNote);

        return new ScreenerPassedRow
        {
            Symbol = row.Symbol, Floor = row.Floor, Sector = row.IcbGroup, SectorName = IcbNames.NameOf(row.IcbGroup), AdtvBn = row.AdtvBn, MarketCapBn = row.MarketCapBn,
            PriceVnd = row.PriceVnd, Roe = row.Roe, Pe = row.Pe4Q, Rs3m = row.Rs3m,
            SectorMedianRs3m = sector?.MedianRs3m, SectorN = sector?.N,
            SectorMedianPe = pe?.Median, SectorPeN = pe?.N,
            Reasons = reasons, Flags = flags, Notes = notes,
            Industry = industry.GetValueOrDefault(row.Symbol),
            Character = StockCharacterRules.ForSnapshot(row, industry.GetValueOrDefault(row.Symbol))
        };
    }

    private static string LabelOf(string key) => key switch
    {
        "cyclical" => "Chu kỳ", "defensive" => "Phòng thủ", "bank" => "Ngân hàng", "beta-high" => "Beta cao", "beta-low" => "Beta thấp",
        "size-small" => "Quy mô nhỏ", "size-mid" => "Quy mô vừa", "size-large" => "Quy mô lớn", "value-vs-industry" => "Giá trị so ngành", _ => key
    };

    private static string Fmt(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
