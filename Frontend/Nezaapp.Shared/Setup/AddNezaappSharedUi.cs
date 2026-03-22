using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using Nezaapp.Shared.Authorization;
using Nezaapp.Shared.Interfaces;
using Nezaapp.Shared.Models;
using Nezaapp.Shared.Services;

namespace Nezaapp.Shared.Setup;

public static class AddNezaappSharedUi
{
    public static IServiceCollection AddNezaappSharedUiServices(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<NezaappSiteOptions>? configure = null)
    {
        var siteOptions = new NezaappSiteOptions();
        var apiClientOptions = new NezaappApiClientOptions();
        var authenticationOptions = new NezaappAuthenticationOptions();

        configuration.GetSection("site").Bind(siteOptions);
        configuration.GetSection("apis").Bind(apiClientOptions);
        configuration.GetSection("authentication").Bind(authenticationOptions);
        configure?.Invoke(siteOptions);

        services.AddMudServices(mudServicesConfiguration =>
        {
            mudServicesConfiguration.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
            mudServicesConfiguration.SnackbarConfiguration.PreventDuplicates = true;
            mudServicesConfiguration.SnackbarConfiguration.NewestOnTop = true;
            mudServicesConfiguration.SnackbarConfiguration.ShowCloseIcon = true;
            mudServicesConfiguration.SnackbarConfiguration.VisibleStateDuration = 4000;
        });

        services.AddAuthorizationCore(options =>
        {
            options.AddPolicy(NezaappAuthPolicies.AuthenticatedUser, policy => policy.RequireAuthenticatedUser());
            options.AddPolicy(NezaappAuthPolicies.Admin, policy => policy.RequireRole("admin"));
            options.AddPolicy(
                NezaappAuthPolicies.TenantBoundUser,
                policy => policy
                    .RequireAuthenticatedUser()
                    .RequireAttribute("tenant-id"));
        });

        services.AddScoped<IAuthorizationHandler, NezaappAttributeAuthorizationHandler>();
        services.AddScoped<BrowserStorageService>();
        services.AddScoped<BrowserActivityMonitor>();
        services.AddScoped<NezaappAuthenticationStateProvider>();
        services.AddScoped<INezaappAuthenticationService>(sp => sp.GetRequiredService<NezaappAuthenticationStateProvider>());
        services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<NezaappAuthenticationStateProvider>());
        services.AddScoped<ApiNezaService>(sp =>
            new ApiNezaService(
                CreateHttpClient(sp, sp.GetRequiredService<NezaappApiClientOptions>().Neza.BaseAddress),
                sp));
        services.AddScoped<ApiSystemBService>(sp =>
            new ApiSystemBService(
                CreateHttpClient(sp, sp.GetRequiredService<NezaappApiClientOptions>().SystemB.BaseAddress),
                sp));
        services.AddScoped<SeoMetadataService>();
        services.AddSingleton(siteOptions);
        services.AddSingleton(apiClientOptions);
        services.AddSingleton(authenticationOptions);
        services.AddSingleton<SideBarService>();
        return services;
    }

    private static HttpClient CreateHttpClient(IServiceProvider serviceProvider, string? configuredBaseAddress)
    {
        var navigationManager = serviceProvider.GetRequiredService<NavigationManager>();
        var baseAddress = Uri.TryCreate(configuredBaseAddress, UriKind.Absolute, out var absoluteUri)
            ? absoluteUri
            : new Uri(new Uri(navigationManager.BaseUri), configuredBaseAddress ?? "/");

        return new HttpClient
        {
            BaseAddress = baseAddress
        };
    }
}
