using MongoDB.Driver;
using MemberService.Domain;

namespace MemberService.Repositories;

public class MemberRepository : IMemberRepository
{
    private readonly IMongoCollection<Member> _members;

    private readonly Collation _emailCollation =
        new Collation("en", strength: CollationStrength.Secondary);

    public MemberRepository(IMongoDatabase database)
    {
        _members = database.GetCollection<Member>("members");

        var indexKeys = Builders<Member>.IndexKeys
            .Ascending(m => m.Email);

        var indexOptions = new CreateIndexOptions
        {
            Name = "unique_email",
            Unique = true,
            Collation = _emailCollation
        };

        _members.Indexes.CreateOne(
            new CreateIndexModel<Member>(
                indexKeys, indexOptions));
    }

    public async Task<List<Member>> GetAllAsync()
    {
        return await _members.Find(_ => true).ToListAsync();
    }

    public async Task<Member?> GetByIdAsync(string id)
    {
        return await _members
            .Find(m => m.Id == id)
            .FirstOrDefaultAsync();
    }

    public async Task<Member?> GetByEmailAsync(string email)
    {
        var options = new FindOptions
        {
            Collation = _emailCollation
        };

        return await _members
            .Find(m => m.Email == email, options)
            .FirstOrDefaultAsync();
    }

    public async Task CreateAsync(Member member)
    {
        await _members.InsertOneAsync(member);
    }

    public async Task UpdateAsync(Member member)
    {
        await _members.ReplaceOneAsync(
            m => m.Id == member.Id, member);
    }

    public async Task DeleteAsync(string id)
    {
        await _members.DeleteOneAsync(m => m.Id == id);
    }
}