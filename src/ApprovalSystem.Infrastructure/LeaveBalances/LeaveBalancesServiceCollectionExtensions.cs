using ApprovalSystem.Application.LeaveBalances.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.LeaveBalances;

public static class LeaveBalancesServiceCollectionExtensions
{
    public static IServiceCollection AddLeaveBalances(this IServiceCollection services)
    {
        services.AddScoped<ILeaveBalanceService, LeaveBalanceService>();
        return services;
    }
}
