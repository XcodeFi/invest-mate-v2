namespace InvestmentApp.Application.Interfaces;

/// <summary>Vì sao một khối dữ liệu của provider không lấy được. Mức nghiêm trọng khác hẳn nhau nên không được gộp chung thành null.</summary>
public enum SectionFailure
{
    /// <summary>Lấy được.</summary>
    None,

    /// <summary>Nguồn trả 200 nhưng không có dữ liệu cho mã này: bình thường.</summary>
    NoData,

    /// <summary>Nguồn đổi cấu trúc (JSON lệch hợp đồng) hoặc parse được mà rỗng ruột: nặng, mọi mã đều mất khối này.</summary>
    ContractDrift,

    /// <summary>HTTP lỗi, hết hạn, DNS: nhất thời, tự khỏi.</summary>
    Upstream
}

/// <summary>Kết quả của một khối dữ liệu: giá trị (nếu có), loại lỗi và một câu ngắn cho người đọc cảnh báo (không phải stack trace).</summary>
public sealed record SectionOutcome<T>(T? Value, SectionFailure Failure, string? Detail) where T : class
{
    /// <summary>Có giá trị thì thành công; null thì là "không có dữ liệu".</summary>
    public static SectionOutcome<T> From(T? value) => value != null ? new(value, SectionFailure.None, null) : NoData();

    public static SectionOutcome<T> NoData(string? detail = null) => new(null, SectionFailure.NoData, detail);

    public static SectionOutcome<T> Drift(string? detail = null) => new(null, SectionFailure.ContractDrift, detail);

    public static SectionOutcome<T> Upstream(string? detail = null) => new(null, SectionFailure.Upstream, detail);
}
