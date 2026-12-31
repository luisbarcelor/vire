using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vire.Api.Accounts;
using Vire.Api.Data;
using Vire.Api.Emails;
using Vire.Api.Tests.Emails;

namespace Vire.Api.Tests.Accounts;

public sealed class SignUpTests(ApiFixture api) : IDisposable
{
    private readonly Inbox inbox = api.CreateInbox();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => inbox.Dispose();

    [Fact]
    public async Task Creates_the_account_with_the_emailed_link()
    {
        var client = api.NewClient();
        var email = AccountClient.NewEmail();

        var asked = await client.SignUp(email);
        var link = EmailedLink.In(await inbox.SingleAsync(email));

        Assert.Equal(HttpStatusCode.NoContent, asked.StatusCode);
        Assert.False(asked.Headers.Contains("Set-Cookie"));
        Assert.Equal($"{ApiFixture.SiteUrl}/#finish-sign-up", link.Page);
        Assert.Null(await FindAccount(email));

        var finished = await client.FinishSignUp(link.Email, link.Token);

        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        Assert.Equal(email, await client.CurrentEmail());
        Assert.True((await FindAccount(email))!.EmailConfirmed);
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().SignIn(email)).StatusCode);
    }

    [Fact]
    public async Task Mistyped_address_stays_free_for_its_owner()
    {
        var mistyped = AccountClient.NewEmail();
        var right = AccountClient.NewEmail();
        var client = api.NewClient();

        await client.SignUp(mistyped);
        await client.SignUp(right);
        var link = EmailedLink.In(await inbox.SingleAsync(right));
        Assert.Equal(HttpStatusCode.OK, (await client.FinishSignUp(link.Email, link.Token)).StatusCode);

        var owner = api.NewClient();
        await owner.SignUp(mistyped);
        var ownersLink = EmailedLink.In((await inbox.WaitForAsync(mistyped, 2))[0]);

        Assert.Equal(HttpStatusCode.OK, (await owner.FinishSignUp(ownersLink.Email, ownersLink.Token)).StatusCode);
        Assert.Equal(mistyped, await owner.CurrentEmail());
    }

    [Fact]
    public async Task Only_tells_the_inbox_owner_that_the_email_is_used()
    {
        var (_, used) = await api.NewAccount();
        var free = AccountClient.NewEmail();

        var forUsed = await api.NewClient().SignUp(used.ToUpperInvariant());
        var forFree = await api.NewClient().SignUp(free);

        Assert.Equal(HttpStatusCode.NoContent, forUsed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, forFree.StatusCode);

        var toUsed = await inbox.SingleAsync(used);
        var toFree = await inbox.SingleAsync(free);

        Assert.Equal("You already have a Vire account", toUsed.Subject);
        Assert.Equal(new EmailedLink($"{ApiFixture.SiteUrl}/#sign-in", "", ""), EmailedLink.In(toUsed));
        Assert.Equal("Finish creating your Vire account", toFree.Subject);
    }

    [Fact]
    public async Task Answers_without_waiting_for_the_email()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IEmailSender, StuckSender>()));

        var response = await app.NewClient().SignUp(AccountClient.NewEmail()).WaitAsync(TimeSpan.FromSeconds(5), Cancel);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("Ana <ana@example.com>")]
    [InlineData("ana(home)@example.com")]
    [InlineData("\"ana\"@example.com")]
    [InlineData("ana @example.com")]
    [InlineData("ana@example.com.")]
    [InlineData("ana@example.com,eva@example.com")]
    [InlineData("eva,ana@example.com")]
    public async Task Rejects_invalid_email(string? email)
    {
        var response = await api.NewClient().SignUp(email);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"email\"", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Theory]
    [InlineData("ana+vire@example.com")]
    [InlineData("o'neil.ana_1@mail.example.co.uk")]
    [InlineData("  ana@xn--espaa-rta.example  ")]
    public async Task Accepts_plain_addresses(string email)
    {
        var response = await api.NewClient().SignUp(email);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Link_works_once()
    {
        var (_, email) = await api.NewAccount();
        var client = api.NewClient();

        var response = await client.FinishSignUp(email, api.NewSignUpToken(email), "another staple entirely");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Null(await client.CurrentEmail());
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().SignIn(email)).StatusCode);
    }

    [Fact]
    public async Task Link_works_once_when_used_twice_at_the_same_time()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IUserValidator<AppUser>>(new WaitForBoth())));
        var email = AccountClient.NewEmail();
        var token = app.NewSignUpToken(email);

        var responses = await Task.WhenAll(
            app.NewClient().FinishSignUp(email, token), app.NewClient().FinishSignUp(email, token));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task Rejects_links_that_are_not_valid()
    {
        var email = AccountClient.NewEmail();
        var token = api.NewSignUpToken(email);
        var expired = api.Services.GetRequiredService<SignUpTokens>().Create(email, TimeSpan.FromMinutes(-1));

        await AssertDeadLink(email, null);
        await AssertDeadLink(email, "not-a-token");
        await AssertDeadLink(email, token[..^4] + "AAAA");
        await AssertDeadLink(email, expired);
        await AssertDeadLink(AccountClient.NewEmail(), token);
        await AssertDeadLink(null, token);
        Assert.Null(await FindAccount(email));

        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().FinishSignUp(email, token)).StatusCode);
    }

    [Fact]
    public async Task Rejects_a_password_reset_link()
    {
        var (_, email) = await api.NewAccount();
        await api.NewClient().ForgotPassword(email);
        var link = EmailedLink.In(await inbox.SingleAsync(email));

        await AssertDeadLink(link.Email, link.Token);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("only14letters!")]
    [InlineData("aaaaaaaaaaaaaaaaaaaa")]
    [InlineData("123456789012345")]
    [InlineData("Password1Password1")]
    [InlineData("qwertyuiopasdfghjkl")]
    [InlineData("vire-vire-vire-2026")]
    public Task Rejects_weak_password(string? password) => AssertRejected(AccountClient.NewEmail(), password);

    [Fact]
    public async Task Rejects_email_as_password()
    {
        var email = AccountClient.NewEmail();

        await AssertRejected(email, email + "1");
    }

    [Fact]
    public Task Rejects_long_password() =>
        AssertRejected(AccountClient.NewEmail(), string.Concat(Enumerable.Repeat("correct horse ", 10)));

    [Fact]
    public async Task Sends_three_emails_an_hour_to_each_address()
    {
        var email = AccountClient.NewEmail();
        var other = AccountClient.NewEmail();

        for (var i = 0; i < 3; i++)
        {
            await api.NewClient().SignUp(email);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await api.NewClient().SignUp(email.ToUpperInvariant())).StatusCode);

        // Emails are sent in order, so the fourth one was handled once this one arrives.
        await api.NewClient().SignUp(other);
        await inbox.SingleAsync(other);
        Assert.Equal(3, await inbox.CountAsync(email));
    }

    [Fact]
    public async Task Daily_limit_leaves_password_resets_alone()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseSetting("Email:Limits:SignUpEmailsPerDay", "1"));
        var (client, account) = await app.NewAccount();
        var first = AccountClient.NewEmail();
        var second = AccountClient.NewEmail();

        await client.SignUp(first);
        var overLimit = await client.SignUp(second);
        await client.ForgotPassword(account);

        Assert.Equal(HttpStatusCode.NoContent, overLimit.StatusCode);
        await inbox.SingleAsync(account);
        await inbox.SingleAsync(first);
        Assert.Equal(0, await inbox.CountAsync(second));
    }

    [Fact]
    public async Task Limits_attempts()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:AttemptsPerMinute", "2"));
        var client = app.NewClient();
        var email = AccountClient.NewEmail();

        await client.SignUp(email);
        await client.FinishSignUp(email, "not-a-token");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.SignUp(email)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.FinishSignUp(email, "not-a-token")).StatusCode);
    }

    [Fact]
    public async Task Can_be_closed()
    {
        await using var closed = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:SignUpEnabled", "false"));
        var email = AccountClient.NewEmail();

        var asked = await closed.NewClient().SignUp(email);
        var finished = await closed.NewClient().FinishSignUp(email, api.NewSignUpToken(email));

        Assert.Equal(HttpStatusCode.Forbidden, asked.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, finished.StatusCode);
        Assert.Null(await FindAccount(email));
        Assert.False(await closed.NewClient().IsSignUpOpen());
        Assert.True(await api.NewClient().IsSignUpOpen());
    }

    [Fact]
    public async Task Link_ignores_the_address_in_the_request()
    {
        var email = AccountClient.NewEmail();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/account/sign-up")
        {
            Content = JsonContent.Create(new SignUpRequest(email)),
            Headers = { Host = "attacker.example.com" },
        };

        Assert.Equal(HttpStatusCode.NoContent, (await api.NewClient().Send(request)).StatusCode);

        var received = await inbox.SingleAsync(email);
        Assert.StartsWith(ApiFixture.SiteUrl, EmailedLink.In(received).Page);
        Assert.DoesNotContain("attacker", received.Html + received.Text);
    }

    private async Task AssertDeadLink(string? email, string? token)
    {
        var response = await api.NewClient().FinishSignUp(email, token);

        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    /// <summary>Checks that the password is refused and that the same link then works with a good one.</summary>
    private async Task AssertRejected(string email, string? password)
    {
        var token = api.NewSignUpToken(email);

        var rejected = await api.NewClient().FinishSignUp(email, token, password);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Contains("\"password\"", await rejected.Content.ReadAsStringAsync(Cancel));
        Assert.Null(await FindAccount(email));
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().FinishSignUp(email, token)).StatusCode);
    }

    private async Task<AppUser?> FindAccount(string email)
    {
        await using var scope = api.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .SingleOrDefaultAsync(user => user.Email == email, Cancel);
    }

    private sealed class StuckSender : IEmailSender
    {
        public Task SendAsync(string recipient, Email email, CancellationToken cancellationToken = default) =>
            Task.Delay(Timeout.Infinite, cancellationToken);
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
