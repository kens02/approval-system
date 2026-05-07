using ApprovalSystem.Application.Printing.Services;
using Microsoft.Extensions.DependencyInjection;
using QuestPDF.Infrastructure;

namespace ApprovalSystem.Infrastructure.Printing;

public static class PrintingServiceCollectionExtensions
{
    public static IServiceCollection AddPrinting(this IServiceCollection services)
    {
        // QuestPDF Community ライセンス（オープンソース）を有効化
        QuestPDF.Settings.License = LicenseType.Community;

        services.AddScoped<IPrintService, PrintService>();
        return services;
    }
}
