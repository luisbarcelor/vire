using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Vire.Api.Data;
using Vire.Api.Tests.Emails;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(Vire.Api.Tests.ApiFixture))]
// Test classes share one ApiFixture, and creating clients from it at the same time isn't safe.
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace Vire.Api.Tests;

/// <summary>The API with a real, migrated database and a mail server that keeps every email, shared by all tests.
/// Each test uses its own accounts and addresses.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SiteUrl = "https://vire.example.com";

    private const ushort SmtpPort = 1025;
    private const ushort InboxPort = 8025;

    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:19").Build();

    private readonly IContainer mail = new ContainerBuilder("axllent/mailpit:v1.35")
        .WithPortBinding(SmtpPort, assignRandomHostPort: true)
        .WithPortBinding(InboxPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer()
            .UntilHttpRequestIsSucceeded(request => request.ForPort(InboxPort).ForPath("/readyz")))
        .Build();

    public ApiFixture()
    {
        // HTTPS, so that clients send back cookies marked as secure.
        ClientOptions.BaseAddress = new Uri("https://localhost");
        ClientOptions.AllowAutoRedirect = false;
    }

    public Inbox CreateInbox() =>
        new(new Uri($"http://{mail.Hostname}:{mail.GetMappedPublicPort(InboxPort)}"));

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(database.StartAsync(), mail.StartAsync());

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Vire", database.GetConnectionString());
        builder.UseSetting("Accounts:SignUpEnabled", "true");
        // Test requests have no IP address, so they would all share one limit.
        builder.UseSetting("Accounts:AttemptsPerMinute", "10000");
        builder.UseSetting("Email:Host", mail.Hostname);
        builder.UseSetting("Email:Port", mail.GetMappedPublicPort(SmtpPort).ToString());
        builder.UseSetting("Email:SiteUrl", SiteUrl);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await database.DisposeAsync();
        await mail.DisposeAsync();
    }
}
