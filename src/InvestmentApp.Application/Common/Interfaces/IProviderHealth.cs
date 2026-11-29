namespace InvestmentApp.Application.Interfaces;

/// <summary>
/// Sổ sức khoẻ của provider số liệu (ADR-0027). Chỉ query hồ sơ doanh nghiệp ghi vào đây. Một khối hỏng ở MỘT mã là mã đó thiếu dữ liệu (im lặng);
/// cùng khối hỏng kiểu <see cref="SectionFailure.ContractDrift"/> ở NHIỀU mã khác nhau trong một cửa sổ là hợp đồng đã đổi (cảnh báo). Không bao giờ ném ngoại lệ.
/// </summary>
public interface IProviderHealthTracker
{
    void Record(string section, SectionFailure failure, string symbol, string? detail);
}

/// <summary>Kênh cảnh báo cho NGƯỜI VẬN HÀNH (khác hẳn cảnh báo giá cho người dùng). Bản mặc định ghi log mức Error; Telegram là một bản cài khác.</summary>
public interface IOpsAlertChannel
{
    Task SendAsync(OpsAlert alert, CancellationToken ct = default);
}

/// <param name="Title">Ví dụ "Lệch hợp đồng 24hmoney".</param>
/// <param name="Section">Tên khối, ví dụ "businessPlan".</param>
/// <param name="Detail">Một câu ngắn cho người đọc cảnh báo, không phải stack trace.</param>
/// <param name="Symbols">Các mã đã quan sát thấy hỏng trong cửa sổ.</param>
/// <param name="FirstSeenUtc">Lần đầu thấy trong cửa sổ hiện tại.</param>
public sealed record OpsAlert(string Title, string Section, string Detail, IReadOnlyList<string> Symbols, DateTimeOffset FirstSeenUtc);
