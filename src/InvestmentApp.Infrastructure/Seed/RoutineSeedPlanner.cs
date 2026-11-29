using InvestmentApp.Domain.Entities;
using MongoDB.Bson;

namespace InvestmentApp.Infrastructure.Seed;

public enum RoutineSeedAction { Insert, Replace, Unchanged, SkipUserOwned }

public sealed record RoutineSeedStep(RoutineSeedAction Action, RoutineTemplate Template);

/// <summary>
/// Quyết định cho từng mẫu có sẵn khi khởi động: thêm nếu chưa có, ghi đè nếu nội dung đổi, bỏ qua nếu giống hệt. CHỈ chạm mẫu có sẵn (UserId null) theo Id của chính nó:
/// mẫu tuỳ chỉnh của người dùng không bao giờ bị đụng, kể cả khi trùng Id (bỏ qua và báo), và các ngày đã tạo (DailyRoutine) không liên quan vì chúng đã sao chép mục lúc tạo.
/// Hàm thuần để test được mà không cần Mongo; lớp keo ghi xuống Mongo ở SeedDataService.
/// </summary>
public static class RoutineSeedPlanner
{
    public static IReadOnlyList<RoutineSeedStep> Plan(IEnumerable<RoutineTemplate> seed, IReadOnlyCollection<RoutineTemplate> existing)
    {
        var byId = existing.ToDictionary(t => t.Id);
        var steps = new List<RoutineSeedStep>();
        foreach (var t in seed)
        {
            if (t.UserId != null) continue;   // tệp seed chỉ chứa mẫu có sẵn; một dòng có UserId là lỗi dữ liệu, không bao giờ ghi
            if (!byId.TryGetValue(t.Id, out var current))
            {
                steps.Add(new RoutineSeedStep(RoutineSeedAction.Insert, t));
                continue;
            }
            if (current.UserId != null)
            {
                steps.Add(new RoutineSeedStep(RoutineSeedAction.SkipUserOwned, t));
                continue;
            }
            // Giữ CreatedAt đã lưu để so sánh nội dung không bị lệch vì mốc tạo.
            t.CreatedAt = current.CreatedAt;
            steps.Add(new RoutineSeedStep(Same(current, t) ? RoutineSeedAction.Unchanged : RoutineSeedAction.Replace, t));
        }
        return steps;
    }

    private static bool Same(RoutineTemplate a, RoutineTemplate b)
        => a.ToBsonDocument().Equals(b.ToBsonDocument());
}
