using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Vire.Api.Accounts;

namespace Vire.Api.Tests.Accounts;

public class SessionTests(ApiFixture api)
{
    [Fact]
    public async Task Ends_on_sign_out()
    {
        var (client, _) = await api.NewAccount();

        var response = await client.SignOut();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await client.CurrentEmail());
    }

    [Fact]
    public async Task Is_separate_for_each_account()
    {
        var (first, firstEmail) = await api.NewAccount();
        var (second, secondEmail) = await api.NewAccount();

        Assert.Equal(firstEmail, await first.CurrentEmail());
        Assert.Equal(secondEmail, await second.CurrentEmail());

        await first.SignOut();

        Assert.Null(await first.CurrentEmail());
        Assert.Equal(secondEmail, await second.CurrentEmail());
    }

    [Fact]
    public async Task Ends_after_thirty_unused_days()
    {
        var clock = new TestClock();
        await using var app = api.WithClock(clock);
        var (client, email) = await app.NewAccount();

        clock.Offset = TimeSpan.FromDays(20);
        Assert.Equal(email, await client.CurrentEmail());

        clock.Offset = TimeSpan.FromDays(45);
        Assert.Equal(email, await client.CurrentEmail());

        clock.Offset = TimeSpan.FromDays(76);
        Assert.Null(await client.CurrentEmail());
    }

    [Theory]
    [InlineData("/api/account/sign-up")]
    [InlineData("/api/account/finish-sign-up")]
    [InlineData("/api/account/sign-in")]
    [InlineData("/api/account/sign-out")]
    [InlineData("/api/account/forgot-password")]
    [InlineData("/api/account/reset-password")]
    [InlineData("/api/account/delete")]
    public async Task Ignores_cross_site_requests(string path)
    {
        var (client, email) = await api.NewAccount();
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new Credentials(AccountClient.NewEmail(), AccountClient.Password)),
            Headers = { { "Sec-Fetch-Site", "cross-site" }, { "Origin", "https://example.com" } },
        };

        var response = await client.Send(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(email, await client.CurrentEmail());
    }

    [Fact]
    public async Task Cookie_is_protected_in_production()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        var email = AccountClient.NewEmail();

        var response = await app.NewClient().FinishSignUp(email, app.NewSignUpToken(email));
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));

        Assert.StartsWith("__Host-vire=", cookie);
        Assert.Contains("; expires=", cookie);
        Assert.Contains("; path=/", cookie);
        Assert.Contains("; secure", cookie);
        Assert.Contains("; samesite=lax", cookie);
        Assert.Contains("; httponly", cookie);
        Assert.DoesNotContain("domain=", cookie);
    }
}
