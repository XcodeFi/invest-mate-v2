namespace InvestmentApp.Domain.ValueObjects;

/// <summary>Tập khoá tự xác nhận khép kín. Đợt này chỉ có tâm trạng (ngày tâm trạng là ngày lịch VN); nhật ký và giao dịch hoãn vì cần đổi UTC sang khoảng ngày VN.</summary>
public static class RoutineAutoCheck
{
    public const string MoodLoggedToday = "MoodLoggedToday";

    public static bool IsKnown(string? key) => key == MoodLoggedToday;
}
