using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Vire.Api.Data;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(Vire.Api.Tests.ApiFixture))]
// Test classes share one ApiFixture, and creating clients from it at the same time isn't safe.
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace Vire.Api.Tests;

/// <summary>The API with a real, migrated database, shared by all tests. Each test uses its own accounts.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:19").Build();

    public ApiFixture()
    {
        // HTTPS, so that clients send back cookies marked as secure.
        ClientOptions.BaseAddress = new Uri("https://localhost");
        ClientOptions.AllowAutoRedirect = false;
    }

    public async ValueTask InitializeAsync()
    {
        await database.StartAsync();

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Vire", database.GetConnectionString());
        builder.UseSetting("Accounts:SignUpEnabled", "true");
        // Test requests have no IP address, so they would all share one limit.
        builder.UseSetting("Accounts:AttemptsPerMinute", "10000");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await database.DisposeAsync();
    }
}
