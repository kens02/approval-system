using ApprovalSystem.Application.Notifications;
using ApprovalSystem.Application.Notifications.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalSystem.Infrastructure.Notifications;

public static class NotificationsServiceCollectionExtensions
{
    public static IServiceCollection AddNotifications(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MailOptions>(configuration.GetSection(MailOptions.SectionName));

        services.AddSingleton<ChannelEmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<ChannelEmailQueue>());

        services.AddSingleton<ScribanTemplateRenderer>();
        services.AddScoped<IEmailRenderer, EmailRenderer>();
        services.AddScoped<IEmailLogService, EmailLogService>();

        // Mail.Host が設定されていれば SMTP、なければ Dev sender
        var host = configuration[$"{MailOptions.SectionName}:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            services.AddScoped<IEmailSender, DevEmailSender>();
        }
        else
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }

        services.AddScoped<INotificationDispatcher, EmailNotificationDispatcher>();
        services.AddHostedService<EmailQueueProcessor>();

        return services;
    }
}
