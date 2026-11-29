namespace InvestmentApp.Application.Common;

/// <summary>
/// Nguồn dữ liệu nội bộ (ví dụ kho sàng lọc) tạm thời chưa có: người dùng nên thử lại sau. Khác với "không tìm thấy" (mã thật sự ngoài dữ liệu),
/// nên API trả 503 chứ không phải 404.
/// </summary>
public class DataSourceUnavailableException : Exception
{
    public DataSourceUnavailableException(string message) : base(message) { }
}
