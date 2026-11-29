using FluentAssertions;
using InvestmentApp.Domain.Entities;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace InvestmentApp.Domain.Tests.Entities;

/// <summary>FIFO #25 PR-A: bắn một lần rồi tắt đạn, đặt lại để theo dõi tiếp; ghi lần kiểm tra; Email coi là InApp; quy tắc cũ đọc ra lên đạn.</summary>
public class AlertRuleFireOnceTests
{
    private static AlertRule Rule(string channel = "InApp")
        => new("u1", "HHV vượt 12.5", "PriceAlert", "Above", 12_500m, channel, symbol: "HHV");

    [Fact]
    public void a_new_rule_is_armed_and_unchecked()
    {
        var r = Rule();

        r.IsArmed.Should().BeTrue();
        r.LastCheckedAt.Should().BeNull();
        r.LastCheckNote.Should().BeNull();
        r.LastTriggeredAt.Should().BeNull();
    }

    [Fact]
    public void firing_records_the_time_and_disarms_the_rule()
    {
        var r = Rule();

        r.MarkTriggered();

        r.LastTriggeredAt.Should().NotBeNull();
        r.IsArmed.Should().BeFalse("bắn một lần, không lặp");
        r.IsActive.Should().BeTrue("vẫn bật, chỉ hết đạn");
    }

    [Fact]
    public void rearm_loads_the_rule_again_and_clears_the_old_check_note()
    {
        var r = Rule();
        r.MarkTriggered();
        r.RecordCheck(DateTime.UtcNow, "stale");

        r.Rearm();

        r.IsArmed.Should().BeTrue();
        r.LastCheckNote.Should().BeNull();
        r.LastTriggeredAt.Should().NotBeNull("lịch sử lần bắn trước giữ nguyên");
        r.Version.Should().BeGreaterThan(0);
    }

    [Fact]
    public void record_check_stores_the_time_and_note_without_changing_the_fired_state()
    {
        var r = Rule();
        var at = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);

        r.RecordCheck(at, "stale");

        r.LastCheckedAt.Should().Be(at);
        r.LastCheckNote.Should().Be("stale");
        r.IsArmed.Should().BeTrue();
        r.LastTriggeredAt.Should().BeNull();
    }

    [Fact]
    public void changing_the_threshold_of_a_fired_rule_arms_it_again_and_resets_the_threshold_time()
    {
        var r = Rule();
        r.MarkTriggered();
        var before = r.EffectiveThresholdSetAt;
        Thread.Sleep(15);

        r.Update(threshold: 13_000m);

        r.IsArmed.Should().BeTrue("ngưỡng mới là quy tắc mới");
        r.ThresholdSetAt.Should().BeAfter(before);
    }

    [Fact]
    public void changing_the_condition_arms_it_again()
    {
        var r = Rule();
        r.MarkTriggered();

        r.Update(condition: "Below");

        r.IsArmed.Should().BeTrue();
    }

    [Fact]
    public void resending_the_same_threshold_or_renaming_or_toggling_does_not_arm_or_move_the_threshold_time()
    {
        var r = Rule();
        r.MarkTriggered();
        var setAt = r.ThresholdSetAt;

        r.Update(name: "Tên mới", threshold: 12_500m, condition: "Above", isActive: true);

        r.IsArmed.Should().BeFalse();
        r.ThresholdSetAt.Should().Be(setAt, "đổi tên hay gửi lại đúng ngưỡng không phải đặt ngưỡng mới (mốc điều chỉnh quyền không được trượt)");
    }

    [Fact]
    public void the_threshold_time_starts_at_creation()
    {
        var r = Rule();

        r.ThresholdSetAt.Should().Be(r.CreatedAt);
        r.EffectiveThresholdSetAt.Should().Be(r.CreatedAt);
    }

    [Theory]
    [InlineData("Email")]
    [InlineData("email")]
    [InlineData("EMAIL")]
    [InlineData(null)]
    [InlineData("")]
    public void email_or_blank_channel_is_stored_as_inapp(string? channel)
        => Rule(channel!).Channel.Should().Be("InApp");

    [Fact]
    public void updating_the_channel_to_email_keeps_inapp()
    {
        var r = Rule();

        r.Update(channel: "Email");

        r.Channel.Should().Be("InApp");
    }

    [Fact]
    public void a_legacy_document_with_email_reads_as_effective_inapp_and_armed_with_nulls()
    {
        var doc = new BsonDocument
        {
            { "_id", "r1" }, { "UserId", "u1" }, { "Name", "cũ" }, { "AlertType", "PriceAlert" }, { "Condition", "Above" },
            { "Threshold", "12500" }, { "Channel", "Email" }, { "IsActive", true }, { "IsDeleted", false },
            { "CreatedAt", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) }, { "UpdatedAt", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
        };

        var rule = BsonSerializer.Deserialize<AlertRule>(doc);

        rule.EffectiveChannel.Should().Be("InApp");
        rule.IsArmed.Should().BeTrue("quy tắc cũ chưa từng bắn nên còn lên đạn");
        rule.LastCheckedAt.Should().BeNull();
        rule.LastCheckNote.Should().BeNull();
        rule.ThresholdSetAt.Should().BeNull();
        rule.EffectiveThresholdSetAt.Should().Be(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "lùi về CreatedAt");
    }

    [Fact]
    public void the_computed_members_are_not_written_to_mongo()
    {
        var doc = Rule().ToBsonDocument();

        doc.Contains("EffectiveChannel").Should().BeFalse();
        doc.Contains("EffectiveThresholdSetAt").Should().BeFalse();
        doc["IsArmed"].AsBoolean.Should().BeTrue();
    }

    [Theory]
    [InlineData(" fpt", "FPT")]
    [InlineData("vnm ", "VNM")]
    [InlineData("  Hhv  ", "HHV")]
    [InlineData("FPT", "FPT")]
    public void the_symbol_is_trimmed_and_upper_cased_on_create(string typed, string stored)
    {
        var rule = new AlertRule("u1", "r", "PriceAlert", "Above", 100m, "InApp", symbol: typed);

        rule.Symbol.Should().Be(stored);
    }

    [Fact]
    public void the_symbol_is_trimmed_and_upper_cased_on_update_and_a_missing_one_stays_unchanged()
    {
        var rule = new AlertRule("u1", "r", "PriceAlert", "Above", 100m, "InApp", symbol: "FPT");

        rule.Update(symbol: " vnm ");
        rule.Symbol.Should().Be("VNM");

        rule.Update(name: "đổi tên");
        rule.Symbol.Should().Be("VNM", "không truyền mã thì giữ nguyên");
    }

    [Fact]
    public void a_rule_without_a_symbol_keeps_it_null()
        => new AlertRule("u1", "r", "DrawdownAlert", "Exceeds", 10m, "InApp", portfolioId: "p1").Symbol.Should().BeNull();
}
