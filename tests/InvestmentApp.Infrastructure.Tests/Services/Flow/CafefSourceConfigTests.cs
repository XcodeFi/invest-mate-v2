using FluentAssertions;
using InvestmentApp.Infrastructure.Services.Flow;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Services.Flow;

/// <summary>Địa chỉ gốc CafeF đọc từ cấu hình: thiếu hay hỏng định dạng thì nguồn tắt, và lý do phải đọc được trong log (không bao giờ ghi giá trị thô).</summary>
public class CafefSourceConfigTests
{
    [Theory]
    [InlineData(null, "missing")]
    [InlineData("", "missing")]
    [InlineData("   ", "missing")]
    [InlineData("\"\"", "missing")]
    [InlineData("{ExternalApis__Cafef__BaseUrl}", "placeholder")]
    [InlineData(" {ExternalApis__Cafef__BaseUrl} ", "placeholder")]
    [InlineData("{abc", "not-absolute")]      // chỉ MỘT đầu ngoặc nhọn không phải placeholder
    [InlineData("abc}", "not-absolute")]
    [InlineData("cafef.vn", "not-absolute")]
    [InlineData("/du-lieu", "not-absolute")]
    [InlineData("ftp://cafef.vn", "not-absolute")]
    public void an_unusable_value_is_rejected_with_a_reason(string? raw, string reason)
    {
        CafefSourceConfig.TryResolveBaseAddress(raw, out var uri, out var why).Should().BeFalse();

        uri.Should().BeNull();
        why.Should().Be(reason);
    }

    // Ký tự ẩn hay dính vào giá trị khi dán từ trình soạn thảo hoặc trang web: BOM, khoảng trắng độ rộng không, nháy cong, dấu huyền.
    [Theory]
    [InlineData("\uFEFFhttps://cafef.vn")]                 // BOM đứng đầu
    [InlineData("\u200Bhttps://cafef.vn")]                 // ZWSP đứng đầu
    [InlineData("https://cafef.vn\u200B")]                 // ZWSP đứng cuối
    [InlineData("\u200Chttps://cafef.vn\u200D\u2060")]     // ZWNJ, ZWJ, word joiner
    [InlineData("\u201Chttps://cafef.vn\u201D")]           // nháy kép cong
    [InlineData("\u2018https://cafef.vn\u2019")]           // nháy đơn cong
    [InlineData("\"\uFEFFhttps://cafef.vn\"")]            // nháy rồi BOM
    [InlineData("\uFEFF\"https://cafef.vn\"")]            // BOM rồi nháy
    [InlineData("\u0060https://cafef.vn\u0060")]           // dấu huyền
    [InlineData("\u0000https://cafef.vn\r\n")]            // ký tự điều khiển và xuống dòng
    [InlineData("HTTPS://CAFEF.VN")]                        // hoa thường
    public void hidden_characters_and_exotic_quotes_around_the_value_are_stripped(string raw)
    {
        CafefSourceConfig.TryResolveBaseAddress(raw, out var uri, out var why).Should().BeTrue();

        why.Should().Be("ok");
        uri!.Host.Should().Be("cafef.vn");
        uri.Host.Should().MatchRegex("^[a-z0-9.-]+$", "không bao giờ có ký tự ẩn nằm trong host");
    }

    [Theory]
    [InlineData("https://caf\u200Bef.vn")]    // ZWSP nằm GIỮA host: không được âm thầm vá
    [InlineData("https://cafef.vn\u200B.com")]
    [InlineData("https://café.vn")]          // chữ không ASCII
    [InlineData("http://127.0.0.1")]         // không phải tên DNS
    public void a_host_that_is_not_a_clean_dns_name_is_rejected_as_invalid_host(string raw)
    {
        CafefSourceConfig.TryResolveBaseAddress(raw, out var uri, out var why).Should().BeFalse();

        uri.Should().BeNull();
        why.Should().Be("invalid-host");
    }

    [Theory]
    [InlineData("https://cafef.vn")]
    [InlineData(" https://cafef.vn ")]
    [InlineData("\"https://cafef.vn\"")]
    [InlineData("'https://cafef.vn'")]
    [InlineData(" \"https://cafef.vn\" ")]
    [InlineData("https://cafef.vn/")]
    public void a_usable_value_is_trimmed_and_unquoted(string raw)
    {
        CafefSourceConfig.TryResolveBaseAddress(raw, out var uri, out var why).Should().BeTrue();

        why.Should().Be("ok");
        uri!.Host.Should().Be("cafef.vn");
        uri.Scheme.Should().Be("https");
    }

    [Fact]
    public void http_is_accepted_too()
    {
        CafefSourceConfig.TryResolveBaseAddress("http://cafef.vn", out var uri, out _).Should().BeTrue();
        uri!.Scheme.Should().Be("http");
    }

    [Fact]
    public void the_startup_message_names_only_the_host_or_the_reason_and_the_raw_length_never_the_raw_value()
    {
        CafefSourceConfig.Describe("\"https://cafef.vn/secret-path?k=1\"").Should().Be("CafeF flow source: configured host=cafef.vn");

        var bad = CafefSourceConfig.Describe("cafef.vn/secret");
        bad.Should().Be("CafeF flow source: NOT configured (not-absolute, raw length 15, non-ascii 0)");
        bad.Should().NotContain("secret");

        CafefSourceConfig.Describe(null).Should().Be("CafeF flow source: NOT configured (missing, raw length 0, non-ascii 0)");
    }

    [Fact]
    public void the_not_configured_line_counts_the_non_ascii_characters_without_printing_them()
    {
        var line = CafefSourceConfig.Describe("https://caf\u200Bef.vn");

        line.Should().Be("CafeF flow source: NOT configured (invalid-host, raw length 17, non-ascii 1)");
        line.Should().NotContain("\u200B");
    }

    [Fact]
    public void a_latin_1_character_counts_as_non_ascii()
    {
        // U+00E9 nằm trong 128..255: ngưỡng đếm phải là > 127, không phải > 255.
        CafefSourceConfig.Describe("https://café.vn").Should().Be("CafeF flow source: NOT configured (invalid-host, raw length 15, non-ascii 1)");
    }

    [Fact]
    public void an_accepted_but_cleaned_value_says_how_many_hidden_characters_were_stripped()
    {
        CafefSourceConfig.Describe("\uFEFF\"https://cafef.vn\"\u200B").Should().Be("CafeF flow source: configured host=cafef.vn (cleaned 2 hidden chars)");
        CafefSourceConfig.Describe(" \"https://cafef.vn\" ").Should().Be("CafeF flow source: configured host=cafef.vn");
    }
}
