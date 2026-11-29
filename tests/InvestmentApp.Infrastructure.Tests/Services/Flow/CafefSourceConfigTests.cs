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
    [InlineData("cafef.vn", "not-absolute")]
    [InlineData("/du-lieu", "not-absolute")]
    [InlineData("ftp://cafef.vn", "not-absolute")]
    public void an_unusable_value_is_rejected_with_a_reason(string? raw, string reason)
    {
        CafefSourceConfig.TryResolveBaseAddress(raw, out var uri, out var why).Should().BeFalse();

        uri.Should().BeNull();
        why.Should().Be(reason);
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
        bad.Should().Be("CafeF flow source: NOT configured (not-absolute, raw length 15)");
        bad.Should().NotContain("secret");

        CafefSourceConfig.Describe(null).Should().Be("CafeF flow source: NOT configured (missing, raw length 0)");
    }
}
