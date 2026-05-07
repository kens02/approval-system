using ApprovalSystem.Application.Statistics.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.Statistics;

public static class StatisticsServiceCollectionExtensions
{
    public static IServiceCollection AddStatistics(this IServiceCollection services)
    {
        services.AddScoped<IStatisticsService, StatisticsService>();
        return services;
    }
}
