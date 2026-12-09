using Microsoft.Extensions.DependencyInjection;
using PatiIz.Application.Cases;
using PatiIz.Application.Media;
using PatiIz.Application.Sightings;

namespace PatiIz.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<MediaUploadCoordinator>();
        services.AddScoped<CaseService>();
        services.AddScoped<SightingService>();
        return services;
    }
}
