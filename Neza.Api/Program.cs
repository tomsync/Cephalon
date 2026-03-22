using Cephalon.Core.Configures;
using Cephalon.Core.Persistence;
using Cephalon.Core.Setup;
using Cephalon.Core.Multitenancy;
using Neza.Features;
using Wolverine;
using Wolverine.FluentValidation;

var environmentName = ConfigurationFileLoader.ResolveHostEnvironmentName(args, fallbackEnvironmentName: "Development");
DevInstanceGuard.TryTerminatePreviousInstances(environmentName);

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    EnvironmentName = environmentName
});

builder.AddCoreSystem(args);
builder.Services.AddNezaFeatures(builder.Configuration, typeof(Program).Assembly.GetName().Name!);

builder.Host.UseWolverine(options =>
{
    options.Discovery.IncludeAssembly(typeof(Neza.Features.Users.CreateUserHandler).Assembly);
    // Keep transaction middleware inside validation so validator queries do not run inside a user transaction.
    options.UseCephalonTransactions();
    options.UseFluentValidation();
}, ExtensionDiscovery.ManualOnly);

var app = builder.Build();

if (await app.ApplyDatabaseMigrationsAsync(args))
{
    return;
}

await app.ApplyDedicatedTenantDatabaseMigrationsAsync();

app.UseCoreSystem();
app.MapNezaApi(app.Configuration);

if (string.Equals(app.Configuration["DISABLE_APP_RUN"], "true", StringComparison.OrdinalIgnoreCase))
{
    return;
}

await app.RunAsync();


public partial class Program { }
