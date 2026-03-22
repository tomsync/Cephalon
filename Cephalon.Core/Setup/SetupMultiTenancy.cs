using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Core.Setup;

public static class SetupMultiTenancy
{
    public static void AddMultiTenancy(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<MultiTenancySettings>(builder.Configuration.GetSection(MultiTenancySettings.SectionName));
        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton<ITenantContextAccessor, TenantContextAccessor>();
        builder.Services.AddScoped<ITenantDataPorter, TenantDataPorter>();
        builder.Services.AddScoped<ITenantIdentityManagementService, TenantIdentityManagementService>();
        builder.Services.AddScoped<ITenantManagementService, TenantManagementService>();
    }

    public static void UseMultiTenancy(this WebApplication app)
    {
        var settings = app.Configuration.GetSection(MultiTenancySettings.SectionName).Get<MultiTenancySettings>()
            ?? new MultiTenancySettings();

        if (!settings.Enabled)
            return;

        app.UseMiddleware<TenantResolutionMiddleware>();
    }
}
