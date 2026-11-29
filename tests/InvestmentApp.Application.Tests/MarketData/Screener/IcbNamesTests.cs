using FluentAssertions;
using InvestmentApp.Application.MarketData.Screener;
using Xunit;

namespace InvestmentApp.Application.Tests.MarketData.Screener;

/// <summary>Tên ngành theo mã `icb_group` của 24hmoney: chỉ những mã đã đối chiếu với nguồn thật; mã lạ không có tên (không đoán theo chuẩn ICB).</summary>
public class IcbNamesTests
{
    [Theory]
    [InlineData("0001", "Dầu khí")]   // BSR: icb_group 0001 = icb_code 1 của nguồn (đệm 4 chữ số)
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

    [Theory]
    [InlineData("0001", "1", true)]      // đệm 4 chữ số của cùng một mã
    [InlineData("1", "0001", true)]
    [InlineData("8301", "8301", true)]
    [InlineData(" 0001 ", "1", true)]
    [InlineData("0001", "1000", false)]  // 1 và 1000 là hai ngành khác nhau (Dầu khí và Nguyên vật liệu)
    [InlineData("1000", "1", false)]
    [InlineData("8301", "8300", false)]
    [InlineData("+1", "1", false)]       // dấu không phải một phần của mã
    [InlineData("-1", "-1", false)]
    [InlineData("abc", "abc", false)]    // không phải số thì không bao giờ coi là cùng mã
    [InlineData("", "", false)]
    public void the_verification_gate_compares_codes_numerically_not_as_strings(string a, string b, bool same)
    {
        IcbNames.SameCode(a, b).Should().Be(same);
    }

    [Fact]
    public void the_zero_padded_oil_and_gas_code_is_named_from_the_source_row_icb_code_1()
    {
        // dòng thật của nguồn cho BSR: group_industry = [("1","Dầu khí"), ("530",…), ("533",…)], icb_group của BSR ở technical-filter = "0001"
        IcbNames.SameCode("0001", "1").Should().BeTrue();
        IcbNames.NameOf("0001").Should().Be("Dầu khí");
        IcbNames.Verification.Single(v => v.Code == "0001").VerifiedWith.Should().Be("BSR: icb_group 0001 = icb_code 1 (đệm 4 chữ số)");
    }

    [Fact]
    public void surrounding_whitespace_in_the_code_is_ignored()
    {
        IcbNames.NameOf(" 2770 ").Should().Be("Vận tải");
    }

    [Fact]
    public void every_entry_records_what_it_was_verified_with_and_codes_are_unique()
    {
        IcbNames.Verification.Should().HaveCount(14);
        IcbNames.Verification.Select(v => v.Code).Should().OnlyHaveUniqueItems();
        IcbNames.Verification.Should().OnlyContain(v => !string.IsNullOrWhiteSpace(v.VerifiedWith));
        IcbNames.All.Should().HaveCount(14);
    }

    [Fact]
    public void every_entry_is_a_four_digit_code_with_a_non_blank_name()
    {
        IcbNames.All.Should().OnlyContain(kv => kv.Key.Length == 4 && kv.Key.All(char.IsDigit) && !string.IsNullOrWhiteSpace(kv.Value) && kv.Value == kv.Value.Trim());
    }
}
