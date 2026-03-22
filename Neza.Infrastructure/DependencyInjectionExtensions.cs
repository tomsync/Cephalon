using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Neza.Infrastructure.Identity;
using Neza.Infrastructure.Persistence;
using Neza.Infrastructure.Users;

namespace Neza.Infrastructure;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddNezaInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string migrationsAssemblyName)
    {
        services.AddNezaPersistence(configuration, migrationsAssemblyName);
        return services.AddNezaInfrastructure();
    }

    public static IServiceCollection AddNezaInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IUserWriteRepository, UserWriteRepository>();
        services.AddScoped<IUserProfileWriteRepository, UserProfileWriteRepository>();
        services.AddScoped<IUserReadRepository, UserReadRepository>();
        services.AddScoped<IUserEmailUniquenessChecker, UserEmailUniquenessChecker>();
        services.AddNezaIdentity();
        return services;
    }

    private static IServiceCollection AddNezaIdentity(this IServiceCollection services)
    {
        services.AddDataProtection();
        services.AddSingleton(TimeProvider.System);

        services.AddIdentityCore<User>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredLength = 12;
                options.Password.RequiredUniqueChars = 1;
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedAccount = false;
                options.SignIn.RequireConfirmedEmail = false;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<Role>()
            .AddSignInManager()
            .AddUserStore<IdentityUserStore>()
            .AddRoleStore<IdentityRoleStore>()
            .AddDefaultTokenProviders();

        services.AddScoped<IIdentityAccessTokenFactory, IdentityAccessTokenFactory>();
        services.AddScoped<IIdentityRefreshTokenService, IdentityRefreshTokenService>();
        return services;
    }
}
