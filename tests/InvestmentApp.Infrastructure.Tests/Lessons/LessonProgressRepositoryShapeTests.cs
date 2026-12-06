using FluentAssertions;
using InvestmentApp.Domain.Entities;
using InvestmentApp.Infrastructure.Repositories;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Xunit;

namespace InvestmentApp.Infrastructure.Tests.Lessons;

/// <summary>
/// Lệnh Mongo thật không dựng được trong test đơn vị (glue chấp nhận không phủ), nên khoá HÌNH DẠNG: bộ lọc luôn kèm UserId
/// và upsert ghi lần đầu bằng $setOnInsert, chỉ $inc số lần — hoàn thành lại không bao giờ ghi đè CompletedAt/FirstTryCorrect.
/// </summary>
public class LessonProgressRepositoryShapeTests
{
    private static readonly DateTime At = new(2026, 12, 5, 3, 0, 0, DateTimeKind.Utc);

    private static BsonDocument Render<T>(FilterDefinition<T> f)
    {
        var r = BsonSerializer.SerializerRegistry;
        return f.Render(new RenderArgs<T>(r.GetSerializer<T>(), r));
    }

    private static BsonDocument Render<T>(UpdateDefinition<T> u)
    {
        var r = BsonSerializer.SerializerRegistry;
        return u.Render(new RenderArgs<T>(r.GetSerializer<T>(), r)).AsBsonDocument;
    }

    [Fact]
    public void Filter_pins_both_user_and_lesson()
    {
        var doc = Render(LessonProgressRepository.KeyFilter("u1", "r-va-1r"));
        doc["UserId"].AsString.Should().Be("u1");
        doc["LessonId"].AsString.Should().Be("r-va-1r");
    }

    [Fact]
    public void User_filter_is_only_the_callers_user_id()
    {
        var doc = Render(LessonProgressRepository.UserFilter("u1"));
        doc.ElementCount.Should().Be(1);
        doc["UserId"].AsString.Should().Be("u1");
    }

    [Fact]
    public void Upsert_sets_first_time_fields_only_on_insert_and_increments_attempts_always()
    {
        var doc = Render(LessonProgressRepository.CompletionUpdate("id-1", "u1", "r-va-1r", At, 2, 3));

        doc.Names.Should().BeEquivalentTo(new[] { "$setOnInsert", "$inc" }, "không có $set: hoàn thành lại không ghi đè lần đầu");
        var insert = doc["$setOnInsert"].AsBsonDocument;
        insert.Names.Should().BeEquivalentTo(new[] { "_id", "UserId", "LessonId", "CompletedAt", "FirstTryCorrect", "QuizCount" });
        insert["_id"].AsString.Should().Be("id-1");
        insert["UserId"].AsString.Should().Be("u1");
        insert["LessonId"].AsString.Should().Be("r-va-1r");
        insert["FirstTryCorrect"].AsInt32.Should().Be(2);
        insert["QuizCount"].AsInt32.Should().Be(3);
        insert["CompletedAt"].ToUniversalTime().Should().Be(At);
        doc["$inc"].AsBsonDocument["Attempts"].AsInt32.Should().Be(1);
        doc["$inc"].AsBsonDocument.ElementCount.Should().Be(1);
    }

    [Fact]
    public void Document_maps_back_to_the_application_record()
    {
        var bson = new BsonDocument
        {
            { "_id", "id-1" }, { "UserId", "u1" }, { "LessonId", "a" }, { "CompletedAt", At },
            { "FirstTryCorrect", 2 }, { "QuizCount", 3 }, { "Attempts", 4 },
        };
        var entity = BsonSerializer.Deserialize<LessonProgress>(bson);
        var rec = LessonProgressRepository.ToRecord(entity);
        rec.LessonId.Should().Be("a");
        rec.FirstTryCorrect.Should().Be(2);
        rec.QuizCount.Should().Be(3);
        rec.Attempts.Should().Be(4);
        rec.CompletedAt.Should().Be(At);
    }

    [Fact]
    public void Index_is_unique_on_user_then_lesson_and_named()
    {
        var m = LessonProgressRepository.UniqueIndexModel();
        var r = BsonSerializer.SerializerRegistry;
        var keys = m.Keys.Render(new RenderArgs<LessonProgress>(r.GetSerializer<LessonProgress>(), r));
        keys.Names.Should().Equal("UserId", "LessonId");
        keys["UserId"].AsInt32.Should().Be(1);
        keys["LessonId"].AsInt32.Should().Be(1);
        m.Options.Unique.Should().BeTrue("hai POST đồng thời không được tạo hai bản ghi cho cùng (user, bài)");
        m.Options.Name.Should().Be("ux_user_lesson");
    }

    [Fact]
    public void Completion_upsert_creates_when_missing_and_returns_the_document_after_the_update()
    {
        var o = LessonProgressRepository.CompletionOptions();
        o.IsUpsert.Should().BeTrue("lần đầu chưa có bản ghi thì phải tạo");
        o.ReturnDocument.Should().Be(ReturnDocument.After, "Attempts trả về phải là số SAU khi cộng");
    }
}
