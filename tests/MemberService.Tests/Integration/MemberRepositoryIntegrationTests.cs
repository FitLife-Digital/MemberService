using MemberService.Domain;
using MemberService.Repositories;
using MongoDB.Driver;
using Testcontainers.MongoDb;

namespace MemberService.Tests.Integration;

// Integration tests: MemberRepository against a real MongoDB started in
// Docker by Testcontainers. Marked Inconclusive when Docker is unavailable.
[TestClass]
[TestCategory("Integration")]
public class MemberRepositoryIntegrationTests
{
    private static MongoDbContainer? _container;
    private static string? _skipReason;
    private MemberRepository _repository = null!;
    private IMongoDatabase _database = null!;

    [ClassInitialize]
    public static async Task StartMongo(TestContext _)
    {
        try
        {
            _container = new MongoDbBuilder("mongo:7").Build();
            await _container.StartAsync();
        }
        catch (Exception ex)
        {
            _skipReason = "Docker is not available: " + ex.Message;
        }
    }

    [ClassCleanup]
    public static async Task StopMongo()
    {
        if (_container != null) await _container.DisposeAsync();
    }

    [TestInitialize]
    public void Setup()
    {
        if (_skipReason != null) Assert.Inconclusive(_skipReason);

        _database = new MongoClient(_container!.GetConnectionString()).GetDatabase("MemberDb_" + Guid.NewGuid().ToString("N"));
        _repository = new MemberRepository(_database);
    }

    private static Member NewMember(string id, string email) => new(id, "Anna", "Jensen", email, "12345678", "Aarhus C");

    [TestMethod]
    public async Task Create_ThenGetById_ShouldRoundTripAllFields()
    {
        var member = NewMember("507f1f77bcf86cd799439011", "anna@example.com");
        member.Membership.ChangeStatus(MembershipStatus.Cancelled);

        await _repository.CreateAsync(member);
        var loaded = await _repository.GetByIdAsync(member.Id);

        Assert.IsNotNull(loaded);
        Assert.AreEqual("Anna", loaded.FirstName);
        Assert.AreEqual("anna@example.com", loaded.Email);
        Assert.AreEqual("Aarhus C", loaded.HomeCenter);
        Assert.AreEqual(MembershipStatus.Cancelled, loaded.Membership.Status);
        Assert.AreEqual(member.Membership.EndDate, loaded.Membership.EndDate);
        Assert.AreEqual(member.Membership.StartDate, loaded.Membership.StartDate);
    }

    [TestMethod]
    public async Task GetById_Unknown_ShouldReturnNull()
    {
        Assert.IsNull(await _repository.GetByIdAsync("507f1f77bcf86cd799439099"));
    }

    [TestMethod]
    public async Task GetAll_ShouldReturnEveryMember()
    {
        await _repository.CreateAsync(NewMember("507f1f77bcf86cd799439011", "a@example.com"));
        await _repository.CreateAsync(NewMember("507f1f77bcf86cd799439012", "b@example.com"));

        Assert.HasCount(2, (await _repository.GetAllAsync()));
    }

    [TestMethod]
    public async Task GetByEmail_ShouldIgnoreCase()
    {
        await _repository.CreateAsync(NewMember("507f1f77bcf86cd799439011", "anna@example.com"));

        var loaded = await _repository.GetByEmailAsync("ANNA@Example.com");

        Assert.IsNotNull(loaded);
    }

    [TestMethod]
    public async Task Create_DuplicateEmailDifferentCase_ShouldBeRejectedByIndex()
    {
        await _repository.CreateAsync(NewMember("507f1f77bcf86cd799439011", "anna@example.com"));

        await Assert.ThrowsExactlyAsync<MongoWriteException>(() =>
            _repository.CreateAsync(NewMember("507f1f77bcf86cd799439012", "Anna@Example.com")));
    }

    [TestMethod]
    public async Task Update_ShouldPersistChanges()
    {
        var member = NewMember("507f1f77bcf86cd799439011", "anna@example.com");
        await _repository.CreateAsync(member);

        member.UpdateDetails("Bo", "Hansen", "bo@example.com", null, "Aalborg");
        member.Membership.ChangeStatus(MembershipStatus.Paused);
        await _repository.UpdateAsync(member);
        var loaded = await _repository.GetByIdAsync(member.Id);

        Assert.AreEqual("Bo", loaded!.FirstName);
        Assert.AreEqual("Aalborg", loaded.HomeCenter);
        Assert.AreEqual(MembershipStatus.Paused, loaded.Membership.Status);
    }

    [TestMethod]
    public async Task Delete_ShouldRemoveMember()
    {
        var member = NewMember("507f1f77bcf86cd799439011", "anna@example.com");
        await _repository.CreateAsync(member);

        await _repository.DeleteAsync(member.Id);

        Assert.IsNull(await _repository.GetByIdAsync(member.Id));
    }
}
