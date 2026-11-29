using FluentAssertions;
using InvestmentApp.Application.MarketData.Screener;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Screener;

/// <summary>Tên ngành theo mã `icb_group` của 24hmoney: chỉ những mã đã đối chiếu với nguồn thật; mã lạ không có tên (không đoán theo chuẩn ICB).</summary>
public class IcbNamesTests
{
    [Theory]
    [InlineData("1000", "Nguyên vật liệu")]
    [InlineData("2000", "Công nghiệp")]
    [InlineData("2700", "Hàng & Dịch vụ Công nghiệp")]
    [InlineData("2770", "Vận tải")]
    [InlineData("2777", "Kho bãi, hậu cần và bảo dưỡng")]
    [InlineData("3000", "Hàng Tiêu dùng")]
    [InlineData("4000", "Dược phẩm và Y tế")]
    [InlineData("5000", "Dịch vụ Tiêu dùng")]
    [InlineData("6000", "Viễn thông")]
    [InlineData("7000", "Tiện ích Cộng đồng")]
    [InlineData("8000", "Tài chính")]
    [InlineData("8301", "Ngân hàng")]
    [InlineData("9000", "Công nghệ Thông tin")]
    public void a_verified_code_has_its_exact_name(string code, string name)
    {
        IcbNames.NameOf(code).Should().Be(name);
    }

    [Theory]
    [InlineData("0001")]   // BSR: nguồn ghi mã cấp một là "1" (Dầu khí), không bằng "0001" nên theo luật đối chiếu KHÔNG đặt tên
    [InlineData("8355")]   // mã lá của VCB, không phải mã ngành trong phân cấp của nguồn
    [InlineData("0000")]
    [InlineData("abc")]
    public void an_unknown_code_has_no_name_rather_than_a_guess(string code)
    {
        IcbNames.NameOf(code).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void a_missing_code_has_no_name(string? code)
    {
        IcbNames.NameOf(code).Should().BeNull();
    }

    [Fact]
    public void surrounding_whitespace_in_the_code_is_ignored()
    {
        IcbNames.NameOf(" 2770 ").Should().Be("Vận tải");
    }

    [Fact]
    public void every_entry_records_what_it_was_verified_with_and_codes_are_unique()
    {
        IcbNames.Verification.Should().HaveCount(13);
        IcbNames.Verification.Select(v => v.Code).Should().OnlyHaveUniqueItems();
        IcbNames.Verification.Should().OnlyContain(v => !string.IsNullOrWhiteSpace(v.VerifiedWith));
        IcbNames.All.Should().HaveCount(13);
    }

    [Fact]
    public void every_entry_is_a_four_digit_code_with_a_non_blank_name()
    {
        IcbNames.All.Should().OnlyContain(kv => kv.Key.Length == 4 && kv.Key.All(char.IsDigit) && !string.IsNullOrWhiteSpace(kv.Value) && kv.Value == kv.Value.Trim());
    }
}
