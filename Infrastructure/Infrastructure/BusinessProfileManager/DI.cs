using Application.Common.Services.BusinessProfile;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.BusinessProfileManager;

public static class DI
{
    public static IServiceCollection RegisterBusinessProfileManager(this IServiceCollection services, IConfiguration configuration)
    {
        // Scoped so the resolved business type is cached for the duration of the request.
        services.AddScoped<IBusinessProfileService, BusinessProfileService>();

        return services;
    }
}
