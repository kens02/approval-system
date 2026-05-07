using ApprovalSystem.Application.Masters.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.Masters;

public static class MastersServiceCollectionExtensions
{
    public static IServiceCollection AddMasters(this IServiceCollection services)
    {
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<ISystemSettingsService, SystemSettingsService>();
        services.AddScoped<IApprovalRouteAdminService, ApprovalRouteAdminService>();
        services.AddScoped<IEmailTemplateAdminService, EmailTemplateAdminService>();
        return services;
    }
}
