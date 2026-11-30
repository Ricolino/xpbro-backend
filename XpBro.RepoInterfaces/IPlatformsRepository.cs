using XpBro.Models.Platforms;

namespace XpBro.RepoInterfaces;

public interface IPlatformsRepository
{
    Task<List<Platform>> GetAllPlatforms();

    Task<Platform> GetPlatformBySlug(string slug);

    Task<Guid> GetPlatformIdBySlug(string slug);

    Task<string> GetExternalUserName(Guid userId, Guid platformId);

    Task SaveExternalUserName(Guid userId, Guid platformId, string externalUserName);

    Task<string> GetExternalUserId(Guid userId, Guid platformId);

    Task SaveExternalAccount(
        Guid userId,
        Guid platformId,
        string externalUserId,
        string externalUserName);

    Task<Guid?> GetUserIdByExternalUserId(Guid platformId, string externalUserId);
}
