using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.Persistence;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApprovalDbContext(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["DatabaseProvider"] ?? "InMemory";

        services.AddDbContext<ApprovalDbContext>(options =>
        {
            switch (provider.ToLowerInvariant())
            {
                case "mysql":
                    var connectionString = configuration.GetConnectionString("MySql")
                        ?? throw new InvalidOperationException("ConnectionStrings:MySql is not configured.");
                    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));
                    break;
                case "inmemory":
                default:
                    options.UseInMemoryDatabase("ApprovalSystem");
                    break;
            }
        });

        return services;
    }
}
