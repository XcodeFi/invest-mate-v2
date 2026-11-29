using FluentAssertions;
using InvestmentApp.Infrastructure.Services.Flow;

namespace InvestmentApp.Infrastructure.Tests.Services.Flow;

/// <summary>Đơn vị được khoá bằng bản chụp thật của CafeF (FPT, 3 dòng mỗi nguồn): đồng đầy đủ, cổ phiếu, %, tỷ đồng đổi sang đồng.</summary>
public class CafefFlowParserTests
{
    private static string Fx(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Cafef", name));

    [Fact]
    public void Foreign_values_are_full_vnd_and_shares_and_the_date_is_day_first()
    {
        var page = CafefFlowParser.ParseForeign(Fx("GDKhoiNgoai-FPT-p1.json"));

        page.TotalCount.Should().Be(246);
        page.Rows.Should().HaveCount(3);
        var r = page.Rows[0];
        r.Date.Should().Be(new DateTime(2026, 11, 27));
        r.BuyQty.Should().Be(5_976_900m);
        r.BuyVal.Should().Be(268_395_940_000m);
        r.SellQty.Should().Be(1_929_500m);
        r.SellVal.Should().Be(86_495_355_000m);
        r.NetQty.Should().Be(4_047_400m);
        r.NetVal.Should().Be(181_900_585_000m, "GTDGRong đã là đồng đầy đủ: 268,4 tỷ − 86,5 tỷ");
        r.RoomLeftQty.Should().Be(461_731_009m);
        r.OwnPct.Should().Be(24.51m);
    }

    [Fact]
    public void Foreign_net_value_equals_buy_minus_sell_on_every_fixture_row()
    {
        foreach (var r in CafefFlowParser.ParseForeign(Fx("GDKhoiNgoai-FPT-p1.json")).Rows)
            (r.BuyVal - r.SellVal).Should().BeApproximately(r.NetVal, 10_000m, r.Date.ToString("d"));
    }

    [Fact]
    public void Foreign_negative_net_is_kept_negative()
    {
        CafefFlowParser.ParseForeign(Fx("GDKhoiNgoai-FPT-p1.json")).Rows[2].NetVal.Should().Be(-7_495_000m);
    }

    [Fact]
    public void Proprietary_values_are_full_vnd_and_the_nested_list_is_read()
    {
        var page = CafefFlowParser.ParseProprietary(Fx("GDTuDoanh-FPT-p1.json"));

        page.TotalCount.Should().Be(246);
        page.Rows.Should().HaveCount(3);
        var r = page.Rows[0];
        r.Date.Should().Be(new DateTime(2026, 11, 27));
        r.BuyQty.Should().Be(542_200m);
        r.SellQty.Should().Be(1_169_000m, "trường tên KlcpBan (viết thường chữ l)");
        r.BuyVal.Should().Be(24_324_855_000m);
        r.SellVal.Should().Be(51_774_335_000m);
    }

    [Fact]
    public void MarketDay_put_through_value_is_converted_from_billions_to_full_vnd_and_matched_value_too()
    {
        var page = CafefFlowParser.ParseMarketDay(Fx("PriceHistory-FPT-p1.json"));

        page.TotalCount.Should().Be(244, "TotalCount của PriceHistory khác hai nguồn kia: không giả định bằng nhau");
        var r = page.Rows[0];
        r.Date.Should().Be(new DateTime(2026, 11, 27));
        r.PutThroughQty.Should().Be(2_560_000m);
        r.PutThroughVal.Should().Be(112_760_000_000m, "GtThoaThuan = 112,76 TỶ đồng");
        r.MatchedQty.Should().Be(12_431_700m);
        r.MatchedVal.Should().Be(557_950_000_000m, "GiaTriKhopLenh = 557,95 TỶ đồng");
    }

    [Fact]
    public void MarketDay_a_zero_put_through_day_is_zero_not_missing()
    {
        var r = CafefFlowParser.ParseMarketDay(Fx("PriceHistory-FPT-p1.json")).Rows[2];

        r.PutThroughQty.Should().Be(0m);
        r.PutThroughVal.Should().Be(0m);
    }

    [Fact]
    public void MarketDay_put_through_value_is_cross_checked_against_price_times_quantity()
    {
        // 2.560.000 cp × 44,6 nghìn đồng ≈ 114 tỷ: cùng bậc với 112,76 tỷ, tức đơn vị tỷ là đúng (không phải triệu hay đồng).
        var r = CafefFlowParser.ParseMarketDay(Fx("PriceHistory-FPT-p1.json")).Rows[0];
        (r.PutThroughVal / (r.PutThroughQty * 44_600m)).Should().BeInRange(0.9m, 1.1m);
    }

    [Theory]
    [InlineData("\"RoomConLai\":461731009,", "")]                       // vắng
    [InlineData("\"RoomConLai\":461731009,", "\"RoomConLai\":null,")]    // null
    [InlineData("\"RoomConLai\":461731009,", "\"RoomConLai\":\"\",")]    // rỗng
    public void Foreign_room_left_missing_null_or_empty_is_null_never_zero(string from, string to)
    {
        var body = Fx("GDKhoiNgoai-FPT-p1.json").Replace(from, to);

        CafefFlowParser.ParseForeign(body).Rows[0].RoomLeftQty.Should().BeNull();
    }

    [Theory]
    [InlineData(",\"DangSoHuu\":24.51}", "}")]
    [InlineData("\"DangSoHuu\":24.51}", "\"DangSoHuu\":null}")]
    [InlineData("\"DangSoHuu\":24.51}", "\"DangSoHuu\":\"\"}")]
    public void Foreign_ownership_missing_null_or_empty_is_null_never_zero(string from, string to)
    {
        var body = Fx("GDKhoiNgoai-FPT-p1.json").Replace(from, to);

        CafefFlowParser.ParseForeign(body).Rows[0].OwnPct.Should().BeNull();
    }

    [Fact]
    public void A_real_zero_ownership_stays_zero()
    {
        var body = Fx("GDKhoiNgoai-FPT-p1.json").Replace("\"DangSoHuu\":24.51}", "\"DangSoHuu\":0}");

        CafefFlowParser.ParseForeign(body).Rows[0].OwnPct.Should().Be(0m);
    }

    [Theory]
    [InlineData("GDKhoiNgoai-FPT-p1.json")]
    [InlineData("GDTuDoanh-FPT-p1.json")]
    [InlineData("PriceHistory-FPT-p1.json")]
    public void Success_false_with_a_valid_data_body_is_rejected_on_every_endpoint(string file)
    {
        var body = Fx(file).Replace("\"Success\":true", "\"Success\":false");
        body.Should().Contain("\"Success\":false");

        Action parse = file.StartsWith("GDKhoi") ? () => CafefFlowParser.ParseForeign(body)
            : file.StartsWith("GDTu") ? () => CafefFlowParser.ParseProprietary(body)
            : () => CafefFlowParser.ParseMarketDay(body);

        parse.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("GDKhoiNgoai-FPT-p1.json")]
    [InlineData("GDTuDoanh-FPT-p1.json")]
    [InlineData("PriceHistory-FPT-p1.json")]
    public void A_missing_success_flag_is_rejected_too(string file)
    {
        var body = Fx(file).Replace(",\"Success\":true", "");
        body.Should().NotContain("Success");

        Action parse = file.StartsWith("GDKhoi") ? () => CafefFlowParser.ParseForeign(body)
            : file.StartsWith("GDTu") ? () => CafefFlowParser.ParseProprietary(body)
            : () => CafefFlowParser.ParseMarketDay(body);

        parse.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("""{"Data":null,"Message":"lỗi","Success":false}""")]
    [InlineData("""{"Success":true}""")]
    [InlineData("không phải JSON")]
    [InlineData("")]
    public void A_failed_or_malformed_body_throws_instead_of_returning_a_partial_page(string body)
    {
        FluentActions.Invoking(() => CafefFlowParser.ParseForeign(body)).Should().Throw<Exception>().Which.Should().Match(e => e is FormatException || e is System.Text.Json.JsonException);
        FluentActions.Invoking(() => CafefFlowParser.ParseProprietary(body)).Should().Throw<Exception>();
        FluentActions.Invoking(() => CafefFlowParser.ParseMarketDay(body)).Should().Throw<Exception>();
    }

    [Fact]
    public void A_row_with_an_unreadable_date_fails_the_whole_page()
    {
        var bad = Fx("GDKhoiNgoai-FPT-p1.json").Replace("26/11/2026", "2026-11-26");

        FluentActions.Invoking(() => CafefFlowParser.ParseForeign(bad)).Should().Throw<FormatException>();
    }

    [Fact]
    public void A_row_missing_a_required_number_fails_the_whole_page()
    {
        var bad = Fx("GDKhoiNgoai-FPT-p1.json").Replace("\"GtMua\":138844810000,", "");

        FluentActions.Invoking(() => CafefFlowParser.ParseForeign(bad)).Should().Throw<FormatException>();
    }
}
