using MemberService.Domain;

namespace MemberService.Repositories;

public interface IMemberRepository
{
    Task<List<Member>> GetAllAsync();

    Task<Member?> GetByIdAsync(string id);

    Task<Member?> GetByEmailAsync(string email);

    Task CreateAsync(Member member);

    Task UpdateAsync(Member member);

    Task DeleteAsync(string id);
}