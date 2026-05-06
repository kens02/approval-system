using ApprovalSystem.Application.Applications.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.Applications;

public static class ApplicationsServiceCollectionExtensions
{
    public static IServiceCollection AddApprovalApplications(this IServiceCollection services)
    {
        services.AddScoped<IApplicationNumberGenerator, ApplicationNumberGenerator>();
        services.AddScoped<IApprovalRouteResolver, ApprovalRouteResolver>();
        services.AddScoped<IApplicationService, ApplicationService>();
        services.AddScoped<ISubmitService, SubmitService>();
        services.AddScoped<IWorkflowService, WorkflowService>();
        return services;
    }
}
