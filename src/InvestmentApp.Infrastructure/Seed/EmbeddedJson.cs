using System.Reflection;
using System.Text.Json;

namespace InvestmentApp.Infrastructure.Seed;

/// <summary>Đọc một tệp JSON nhúng trong assembly (tìm theo đuôi tên tài nguyên). Dùng chung cho dữ liệu mẫu và danh mục bài học.</summary>
internal static class EmbeddedJson
{
    public static T? Load<T>(Assembly assembly, string fileName, JsonSerializerOptions options)
    {
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));

        if (resourceName == null)
            throw new FileNotFoundException($"Embedded resource '{fileName}' not found.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        return JsonSerializer.Deserialize<T>(stream, options);
    }
}
