using ApprovalSystem.Application.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.Auth;

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddApprovalAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IAuthProvider, LocalDbAuthProvider>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddSingleton<IRevokedTokenStore, RevokedTokenStore>();
        return services;
    }
}
