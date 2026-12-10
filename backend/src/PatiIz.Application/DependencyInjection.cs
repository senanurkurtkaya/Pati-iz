using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PatiIz.Application.Accounts;
using PatiIz.Application.Cases;
using PatiIz.Application.Media;
using PatiIz.Application.Matching;
using PatiIz.Application.Moderation;
using PatiIz.Application.Notifications;
using PatiIz.Application.Outbox;
using PatiIz.Application.Retention;
using PatiIz.Application.Sightings;

namespace PatiIz.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<MediaUploadCoordinator>();
        services.AddScoped<CaseService>();
        services.AddScoped<PublicCaseDirectory>();
        services.AddScoped<SightingService>();
        services.AddScoped<AccountDeletionService>();
        services.AddScoped<OwnerProfileService>();
        services.AddScoped<RetentionService>();
        services.AddScoped<CandidateCaseService>();
        services.AddScoped<StaleCaseService>();
        services.AddScoped<ModerationService>();

        services.Configure<NotificationOptions>(configuration.GetSection(NotificationOptions.SectionName));
        services.Configure<AppLinkOptions>(configuration.GetSection(AppLinkOptions.SectionName));
        services.Configure<RetentionOptions>(configuration.GetSection(RetentionOptions.SectionName));
        services.Configure<StaleCaseOptions>(configuration.GetSection(StaleCaseOptions.SectionName));
        services.AddSingleton<SightingEmailComposer>();
        services.AddSingleton<CaseLifecycleEmailComposer>();

        // Outbox işleyicileri (worker'da çalışır; API yalnız mesaj yazar).
        services.AddScoped<IOutboxHandler, SightingSubmittedHandler>();
        services.AddScoped<IOutboxHandler, SightingDigestHandler>();
        services.AddScoped<IOutboxHandler, MediaObjectDeletionHandler>();
        services.AddScoped<IOutboxHandler, IdentityAccountDeletionHandler>();
        services.AddScoped<IOutboxHandler, StaleCaseReminderHandler>();
        services.AddScoped<IOutboxHandler, CaseArchivedHandler>();
        services.AddScoped<IOutboxHandler, CaseRemovedHandler>();
        return services;
    }
}
