using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Extensions.Services;

public static class ServiceRegistration
{

    public static void AddLocalizations(this IServiceCollection services)
    {
        services.AddLocalization();
        services.AddSingleton<ILocalizationService, LocalizationService>();
    }
}
