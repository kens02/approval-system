using ApprovalSystem.Application.Tenants.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.Tenants;

public static class TenantsServiceCollectionExtensions
{
    public static IServiceCollection AddTenants(this IServiceCollection services)
    {
        services.AddScoped<ITenantAdminService, TenantAdminService>();
        return services;
    }
}
