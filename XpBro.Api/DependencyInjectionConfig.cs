using XpBro.Api.Seeders;
using XpBro.Api.Services;
using XpBro.Api.News;
using XpBro.Api.Options;
using XpBro.RepoInterfaces;
using XpBro.SupabaseRepo.Games;
using XpBro.SupabaseRepo.Platforms;
using XpBro.SupabaseRepo.Repos;
using XpBro.SupabaseRepo.News;

namespace XpBro.Api;

public static class DependencyInjectionConfig

{

    public static IServiceCollection AddProjectServices(this IServiceCollection services, IConfiguration configuration)
    {
        //
        // SERVICES
        //
        services.AddScoped<IPasswordService, PasswordService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IXboxOAuthService, XboxOAuthService>();
        services.AddScoped<ISteamOpenIdService, SteamOpenIdService>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.Configure<NewsOptions>(configuration.GetSection(NewsOptions.SectionName));

        //
        // REPOSITORIES
        //
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<ITokenRepository, TokenRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IGamesRepository, GamesRepository>();
        services.AddScoped<IPlatformsRepository, PlatformsRepository>();
        services.AddScoped<INewsRepository, NewsRepository>();
        services.AddScoped<INewsService, NewsService>();

        //
        // ADMIN SEEDER
        //
        services.AddScoped<IAdminSeederService, AdminSeederService>();

        return services;
    }
}
