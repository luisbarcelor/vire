using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Vire.Api.Accounts;

namespace Vire.Api.Tests.Accounts;

public class SignInTests(ApiFixture api)
{
    private const string WrongPassword = "something else entirely";

    [Fact]
    public async Task Ignores_email_case()
    {
        var (_, email) = await api.NewAccount();
        var client = api.NewClient();

        var response = await client.SignIn(email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(email, await client.CurrentEmail());
    }

    [Fact]
    public async Task Works_when_sign_up_is_closed()
    {
        await using var closed = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:SignUpEnabled", "false"));
        var (_, email) = await api.NewAccount();

        var response = await closed.NewClient().SignIn(email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Hides_which_emails_exist()
    {
        var (_, email) = await api.NewAccount();

        var wrongPassword = await api.NewClient().SignIn(email, WrongPassword);
        var unknownEmail = await api.NewClient().SignIn(AccountClient.NewEmail());

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await Detail(wrongPassword), await Detail(unknownEmail));
    }

    [Fact]
    public async Task Asks_only_the_owner_to_confirm_the_email()
    {
        var email = AccountClient.NewEmail();
        await api.AddUnconfirmedAccount(email);
        var client = api.NewClient();

        var wrongPassword = await client.SignIn(email, WrongPassword);
        var unknownEmail = await client.SignIn(AccountClient.NewEmail());
        var owner = await client.SignIn(email);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(await Detail(unknownEmail), await Detail(wrongPassword));
        Assert.Equal(HttpStatusCode.Forbidden, owner.StatusCode);
        Assert.Contains("Confirm your email", await Detail(owner));
        Assert.Null(await client.CurrentEmail());
    }

    [Fact]
    public async Task Rejects_long_password()
    {
        var password = string.Concat(Enumerable.Repeat("correct horse ", 10));

        var response = await api.NewClient().SignIn(AccountClient.NewEmail(), password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Locks_for_five_minutes_after_five_failures()
    {
        var clock = new TestClock();
        await using var app = api.WithClock(clock);
        var (_, email) = await app.NewAccount();

        for (var i = 0; i < 5; i++)
        {
            await app.NewClient().SignIn(email, WrongPassword);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await app.NewClient().SignIn(email)).StatusCode);

        clock.Offset = TimeSpan.FromMinutes(5.1);

        Assert.Equal(HttpStatusCode.OK, (await app.NewClient().SignIn(email)).StatusCode);
    }

    [Fact]
    public async Task Limits_attempts()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:AttemptsPerMinute", "2"));
        var client = app.NewClient();

        await client.SignIn(AccountClient.NewEmail());
        await client.SignIn(AccountClient.NewEmail());
        var third = await client.SignIn(AccountClient.NewEmail());

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7", true)]
    [InlineData("203.0.113.7", "::ffff:203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    public void Limit_is_per_connection(string first, string second, bool shared)
    {
        var firstKey = AccountServices.ClientKey(IPAddress.Parse(first));
        var secondKey = AccountServices.ClientKey(IPAddress.Parse(second));

        Assert.Equal(shared, firstKey == secondKey);
    }

    private static async Task<string?> Detail(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<Problem>(TestContext.Current.CancellationToken))!.Detail;

    private record Problem(string Detail);
}
