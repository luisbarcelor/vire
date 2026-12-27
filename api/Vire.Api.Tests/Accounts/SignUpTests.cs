using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vire.Api.Data;

namespace Vire.Api.Tests.Accounts;

public class SignUpTests(ApiFixture api)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Signs_in_the_new_account()
    {
        var client = api.NewClient();
        var email = AccountClient.NewEmail();

        var response = await client.SignUp(email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(email, await client.CurrentEmail());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task Rejects_invalid_email(string? email)
    {
        var response = await api.NewClient().SignUp(email);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"email\"", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    public async Task Rejects_used_email()
    {
        var (_, email) = await api.NewAccount();

        var response = await api.NewClient().SignUp(email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already exists", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    public async Task Rejects_simultaneous_duplicate()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IUserValidator<AppUser>>(new WaitForBoth())));
        var email = AccountClient.NewEmail();

        var responses = await Task.WhenAll(app.NewClient().SignUp(email), app.NewClient().SignUp(email));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.BadRequest],
            responses.Select(response => response.StatusCode).Order());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("only14letters!")]
    [InlineData("aaaaaaaaaaaaaaaaaaaa")]
    [InlineData("123456789012345")]
    [InlineData("Password1Password1")]
    [InlineData("qwertyuiopasdfghjkl")]
    [InlineData("vire-vire-vire-2026")]
    public async Task Rejects_weak_password(string? password)
    {
        var response = await api.NewClient().SignUp(AccountClient.NewEmail(), password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"password\"", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    public async Task Rejects_email_as_password()
    {
        var email = AccountClient.NewEmail();

        var response = await api.NewClient().SignUp(email, email + "1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Rejects_long_password()
    {
        var password = string.Concat(Enumerable.Repeat("correct horse ", 10));

        var response = await api.NewClient().SignUp(AccountClient.NewEmail(), password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Can_be_closed()
    {
        await using var closed = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:SignUpEnabled", "false"));

        var response = await closed.NewClient().SignUp(AccountClient.NewEmail());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(await closed.NewClient().IsSignUpOpen());
        Assert.True(await api.NewClient().IsSignUpOpen());
    }

    /// <summary>Runs after Identity's own duplicate check and holds the first sign-up until the second gets there.</summary>
    private sealed class WaitForBoth : IUserValidator<AppUser>
    {
        private readonly TaskCompletionSource both = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int arrived;

        public async Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user)
        {
            if (Interlocked.Increment(ref arrived) == 2)
            {
                both.SetResult();
            }

            await both.Task.WaitAsync(TimeSpan.FromSeconds(10));
            return IdentityResult.Success;
        }
    }
}
