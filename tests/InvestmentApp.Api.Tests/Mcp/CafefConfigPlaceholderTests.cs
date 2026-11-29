using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace InvestmentApp.Api.Tests.Mcp;

public class CafefConfigPlaceholderTests
{
    [Fact]
    public void Cafef_base_url_in_appsettings_is_the_env_placeholder_never_a_real_url()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        File.Exists(path).Should().BeTrue("appsettings.json phải được sao chép sang thư mục test");
        var config = new ConfigurationBuilder().AddJsonFile(path).Build();

        config["ExternalApis:Cafef:BaseUrl"].Should().Be("{ExternalApis__Cafef__BaseUrl}");
        config.GetValue<int>("ExternalApis:Cafef:TimeoutSeconds").Should().Be(15);
    }
}
