using Hms.Application.Hospitals;
using Hms.Application.Platform;
using Hms.Application.SystemStatus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hms.Application;

/// <summary>Registers the Application layer's services.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // The real clock. Tests swap in a fake TimeProvider.
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ISystemInfoService, SystemInfoService>();
        services.AddScoped<IPlatformHospitalService, PlatformHospitalService>();
        services.AddScoped<IHospitalProfileService, HospitalProfileService>();
        return services;
    }
}
