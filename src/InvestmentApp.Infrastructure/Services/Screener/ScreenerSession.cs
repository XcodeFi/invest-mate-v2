namespace InvestmentApp.Infrastructure.Services.Screener;

/// <summary>
/// Độ tươi của kho sàng lọc theo phiên giao dịch, hàm thuần theo giờ Việt Nam. Việt Nam không có giờ mùa hè nên dùng
/// độ lệch cố định UTC+7 (không dùng <c>FindSystemTimeZoneById</c>: id khác nhau giữa Windows và Linux của Cloud Run).
/// Ngày giao dịch = thứ Hai đến thứ Sáu; ngày lễ không được mô hình hoá (ngày lễ chỉ làm lấy lại tối đa mỗi giờ).
/// </summary>
public static class ScreenerSession
{
    public static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    public static readonly TimeOnly SessionOpen = new(9, 0);

    /// <summary>
    /// Bản <paramref name="asOf"/> còn tươi tại <paramref name="now"/> không?
    /// Trong phiên (09:00 đến mốc chụp sau đóng cửa) tươi khi tuổi dưới TTL; từ mốc chụp sau đóng cửa tươi khi bản được lấy
    /// từ mốc đó trở đi; trước 09:00 hoặc cuối tuần tươi khi bản được lấy từ mốc chụp của ngày giao dịch trước.
    /// Khoảng 15:00 đến mốc chụp vẫn dùng TTL trong phiên (dữ liệu còn đang chốt).
    /// </summary>
    public static bool IsFresh(DateTimeOffset asOf, DateTimeOffset now, ScreenerOptions options)
    {
        var local = now.ToOffset(VietnamOffset).DateTime;
        var date = DateOnly.FromDateTime(local);
        var time = TimeOnly.FromDateTime(local);

        if (IsTradingDay(date))
        {
            if (time >= SessionOpen && time < options.CloseSnapshotTime)
                return now - asOf < TimeSpan.FromMinutes(options.InSessionTtlMinutes);
            if (time >= options.CloseSnapshotTime)
                return asOf >= At(date, options.CloseSnapshotTime);
        }
        return asOf >= At(PreviousTradingDay(date), options.CloseSnapshotTime);
    }

    /// <summary>
    /// Bản cũ nhất còn được phục vụ (đánh dấu cũ) khi làm mới lỗi: rộng hơn của "48 giờ trước" và "09:00 của ngày giao dịch trước"
    /// (thứ Hai vẫn dùng được bản thứ Sáu, Tết thì cận 48 giờ).
    /// </summary>
    public static DateTimeOffset StaleCutoff(DateTimeOffset now, ScreenerOptions options)
    {
        var date = DateOnly.FromDateTime(now.ToOffset(VietnamOffset).DateTime);
        var byAge = now - TimeSpan.FromHours(options.MaxStaleHours);
        var byPreviousOpen = At(PreviousTradingDay(date), SessionOpen);
        return byAge < byPreviousOpen ? byAge : byPreviousOpen;
    }

    /// <summary>Đang là ngày giao dịch và chưa tới <paramref name="close"/> (giờ Việt Nam). Dùng để chặn việc làm mới dữ liệu cuối ngày trước giờ chốt.</summary>
    public static bool IsTradingDayBeforeClose(DateTimeOffset now, TimeOnly close)
    {
        var local = now.ToOffset(VietnamOffset).DateTime;
        return IsTradingDay(DateOnly.FromDateTime(local)) && TimeOnly.FromDateTime(local) < close;
    }

    /// <summary>Mốc <paramref name="close"/> gần nhất không sau <paramref name="now"/> của một ngày giao dịch (hôm nay nếu đã qua mốc, nếu không thì ngày giao dịch trước).</summary>
    public static DateTimeOffset LastCloseAtOrBefore(DateTimeOffset now, TimeOnly close)
    {
        var local = now.ToOffset(VietnamOffset).DateTime;
        var date = DateOnly.FromDateTime(local);
        if (IsTradingDay(date) && TimeOnly.FromDateTime(local) >= close) return At(date, close);
        return At(PreviousTradingDay(date), close);
    }

    private static bool IsTradingDay(DateOnly d) => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    private static DateOnly PreviousTradingDay(DateOnly d)
    {
        do { d = d.AddDays(-1); } while (!IsTradingDay(d));
        return d;
    }

    private static DateTimeOffset At(DateOnly d, TimeOnly t) => new(d.ToDateTime(t), VietnamOffset);
}
