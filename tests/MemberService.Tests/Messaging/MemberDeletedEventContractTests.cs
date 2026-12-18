using MemberService.Messaging;
using System.Text.Json;

namespace MemberService.Tests.Messaging;

// Contract tests: AuthService and BookingService read this JSON, so the
// field names and nesting of MemberDeleted must not change unnoticed.
[TestClass]
public class MemberDeletedEventContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static MemberDeletedEvent Sample() => new(
        Guid.Parse("11111111-1111-1111-1111-111111111111"), "MemberDeleted", "1.0.0",
        new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc), "MemberService", "trace-1",
        new MemberDeletedData("507f1f77bcf86cd799439011", "admin-user"));

    [TestMethod]
    public void Serialized_ShouldContainAllTopLevelFields()
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(Sample(), Web));
        var root = doc.RootElement;

        foreach (var name in new[] { "eventId", "eventType", "eventVersion", "occurredAt", "source", "correlationId", "data" })
            Assert.IsTrue(root.TryGetProperty(name, out _), $"missing {name}");
    }

    [TestMethod]
    public void Serialized_DataShouldContainMemberIdAndDeletedBy()
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(Sample(), Web));
        var data = doc.RootElement.GetProperty("data");

        Assert.AreEqual("507f1f77bcf86cd799439011", data.GetProperty("memberId").GetString());
        Assert.AreEqual("admin-user", data.GetProperty("deletedBy").GetString());
    }

    [TestMethod]
    public void RoundTrip_ShouldPreserveValues()
    {
        var original = Sample();

        var copy = JsonSerializer.Deserialize<MemberDeletedEvent>(JsonSerializer.Serialize(original, Web), Web);

        Assert.AreEqual(original, copy);
    }

    [TestMethod]
    public void Event_WithoutDeletedBy_ShouldSerializeNull()
    {
        var evt = Sample() with { Data = new MemberDeletedData("507f1f77bcf86cd799439011", null) };

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(evt, Web));

        Assert.AreEqual(JsonValueKind.Null, doc.RootElement.GetProperty("data").GetProperty("deletedBy").ValueKind);
    }

    [TestMethod]
    public void Records_WithSameValues_ShouldBeEqual()
    {
        Assert.AreEqual(Sample(), Sample());
    }
}
