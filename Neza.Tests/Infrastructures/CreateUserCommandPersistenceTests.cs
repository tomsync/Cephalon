using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Setup;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Neza.Contracts.Users;
using Neza.Entity.Users;
using Neza.Features.Users;
using Neza.Infrastructure.Users;
using Snowfake.ix;
using Wolverine;

namespace Neza.Tests.Infrastructures;

public sealed class CreateUserCommandPersistenceTests
{
    [Fact]
    public async Task InvokeAsync_ShouldPersistUserAndProfile_ForTransactionalCreateUserCommand()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var host = await CreateHostAsync(connection);

        UserResponse response;
        await using (var executionScope = host.Services.CreateAsyncScope())
        {
            var executor = executionScope.ServiceProvider.GetRequiredService<IMessageExecutor>();
            response = await executor.InvokeAsync<UserResponse>(
                new CreateUserCommand("persisted@example.com", "Persisted User", "Persisted bio"));
        }

        await using var verificationScope = host.Services.CreateAsyncScope();
        var writeDb = verificationScope.ServiceProvider.GetRequiredService<WriteDbContext>();
        var user = await writeDb.Set<User>().SingleAsync();
        var profile = await writeDb.Set<UserProfile>().SingleAsync();

        response.id.Should().Be(user.id.Value);
        response.email.Should().Be("persisted@example.com");
        response.display_name.Should().Be("Persisted User");
        response.bio.Should().Be("Persisted bio");

        user.email.Should().Be("persisted@example.com");
        user.display_name.Should().Be("Persisted User");
        profile.user_id.Should().Be(user.id);
        profile.bio.Should().Be("Persisted bio");
    }

    private static async Task<IHost> CreateHostAsync(SqliteConnection connection)
    {
        var builder = Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                services.AddLogging();
                services.AddHttpContextAccessor();
                services.AddOptions();
                services.Configure<OutboxOptions>(options => options.Enabled = false);
                services.AddSnowfake(options =>
                {
                    options.DatacenterId = 1;
                    options.WorkerId = 1;
                });
                services.AddDbContext<WriteDbContext>(options => options.UseSqlite(connection));
                services.AddScoped<IUserWriteRepository, UserWriteRepository>();
                services.AddScoped<IUserProfileWriteRepository, UserProfileWriteRepository>();
                services.AddScoped<IOutboxCollector, OutboxCollector>();
                services.AddScoped<IMessageTransactionSettingsResolver, MessageTransactionSettingsResolver>();
                services.AddScoped<IMessageExecutor, WolverineMessageExecutor>();
            })
            .UseWolverine(options =>
            {
                options.Discovery.IncludeAssembly(typeof(CreateUserHandler).Assembly);
                options.UseCephalonTransactions();
            }, ExtensionDiscovery.ManualOnly);

        var host = builder.Build();

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var writeDb = scope.ServiceProvider.GetRequiredService<WriteDbContext>();
            await writeDb.Database.EnsureCreatedAsync();
        }

        await host.StartAsync();
        return host;
    }
}
