using FirebaseAdmin;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ToeicSpace.BuildingBlocks.Messaging.MassTransit;
using ToeicSpace.Notification.Application.Interfaces;
using ToeicSpace.Notification.Infrastructure.Consumers;
using ToeicSpace.Notification.Infrastructure.Persistence;
using ToeicSpace.Notification.Infrastructure.Persistence.Repositories;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.Notification.Infrastructure.Persistence.Interceptors;
using ToeicSpace.Notification.Infrastructure.Services.Push;

namespace ToeicSpace.Notification.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration config)
    {
        var connection = config.GetConnectionString("NotificationDatabase");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("NotificationDatabase connection string is required.");

        services.AddSingleton<AdminAuditProfile, NotificationAuditProfile>();
        services.AddDbContext<NotificationDbContext>(options => NotificationDbContext.Configure(options, connection));
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IDeviceTokenRepository, DeviceTokenRepository>();
        services.AddScoped<IPushQueue, MassTransitPushQueue>();
        AddPushSender(services, config);
        services.AddMessagingBus(config, messaging =>
        {
            messaging.AddConsumer<LmsActivityConsumer>(typeof(LmsActivityConsumerDefinition));
            messaging.AddConsumer<LearningActivityConsumer>(typeof(LearningActivityConsumerDefinition));
            messaging.AddConsumer<ExamAttemptSubmittedConsumer>(typeof(ExamAttemptSubmittedConsumerDefinition));
            messaging.AddConsumer<ActiveAccountCreatedConsumer>(typeof(ActiveAccountCreatedConsumerDefinition));
            messaging.AddConsumer<PushNotificationsRequestedConsumer>(typeof(PushNotificationsRequestedConsumerDefinition));
            messaging.AddConsumer<UserSessionsRevokedConsumer>(typeof(UserSessionsRevokedConsumerDefinition));
        });
        return services;
    }

    private static void AddPushSender(IServiceCollection services, IConfiguration config)
    {
        var serviceAccount = config[FirebaseServiceAccount.ConfigurationKey];
        if (string.IsNullOrWhiteSpace(serviceAccount))
        {
            services.AddSingleton<IPushSender, DisabledPushSender>();
            return;
        }

        // Parsed here so that a malformed key stops the startup instead of failing on the first event.
        var credential = FirebaseServiceAccount.Parse(serviceAccount);
        services.AddSingleton<IPushSender>(provider => new FcmPushSender(
            new AppOptions { Credential = credential }, provider.GetRequiredService<ILogger<FcmPushSender>>()));
    }
}
