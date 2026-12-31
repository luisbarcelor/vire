using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vire.Api.Accounts;
using Vire.Api.Emails;
using Vire.Api.Tests.Emails;

namespace Vire.Api.Tests.Accounts;

public sealed class PasswordResetTests(ApiFixture api) : IDisposable
{
    private const string NewPassword = "another staple entirely";

    private readonly Inbox inbox = api.CreateInbox();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => inbox.Dispose();

    [Fact]
    public async Task Changes_the_password()
    {
        var (_, email) = await api.NewAccount();
        var link = await RequestLink(email);

        var response = await api.NewClient().ResetPassword(link.Email, link.Token, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().SignIn(email, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewClient().SignIn(email)).StatusCode);
    }

    [Fact]
    public async Task Confirms_the_email_of_an_older_account()
    {
        var email = AccountClient.NewEmail();
        await api.AddUnconfirmedAccount(email);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.NewClient().SignIn(email)).StatusCode);
        var link = await RequestLink(email);

        await api.NewClient().ResetPassword(email, "not-a-token", NewPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.NewClient().SignIn(email)).StatusCode);

        await api.NewClient().ResetPassword(email, link.Token, NewPassword);
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().SignIn(email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Ends_every_session_of_that_account_only()
    {
        var (phone, email) = await api.NewAccount();
        var computer = api.NewClient();
        await computer.SignIn(email);
        var (other, otherEmail) = await api.NewAccount();
        var link = await RequestLink(email);
        Assert.Equal(email, await phone.CurrentEmail());

        await phone.ResetPassword(link.Email, link.Token, NewPassword);

        Assert.Null(await phone.CurrentEmail());
        Assert.Null(await computer.CurrentEmail());
        Assert.Equal(otherEmail, await other.CurrentEmail());
    }

    [Fact]
    public async Task Hides_which_emails_exist()
    {
        var (_, email) = await api.NewAccount();
        var unknown = AccountClient.NewEmail();

        // The unknown one goes first: emails are sent in order, so it was handled once the second one arrives.
        var forUnknown = await api.NewClient().ForgotPassword(unknown);
        var forKnown = await api.NewClient().ForgotPassword(email);

        Assert.Equal(HttpStatusCode.NoContent, forUnknown.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, forKnown.StatusCode);
        await inbox.SingleAsync(email);
        Assert.Equal(0, await inbox.CountAsync(unknown));

        var unknownLink = await api.NewClient().ResetPassword(unknown, "not-a-token", NewPassword);
        var knownLink = await api.NewClient().ResetPassword(email, "not-a-token", NewPassword);

        Assert.Equal(HttpStatusCode.Gone, unknownLink.StatusCode);
        Assert.Equal(HttpStatusCode.Gone, knownLink.StatusCode);
        Assert.Equal(await Detail(unknownLink), await Detail(knownLink));
    }

    [Fact]
    public async Task Answers_without_waiting_for_the_email()
    {
        var sender = new StuckSender();
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IEmailSender>(sender)));
        var (client, email) = await app.NewAccount();

        var response = await client.ForgotPassword(email).WaitAsync(TimeSpan.FromSeconds(5), Cancel);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await sender.Reached.WaitAsync(TimeSpan.FromSeconds(5), Cancel);
    }

    [Fact]
    public async Task Link_works_once()
    {
        var (_, email) = await api.NewAccount();
        await api.NewClient().ForgotPassword(email);
        await api.NewClient().ForgotPassword(email);
        var links = (await inbox.WaitForAsync(email, 2)).Select(EmailedLink.In).ToArray();

        await api.NewClient().ResetPassword(email, links[0].Token, NewPassword);
        var again = await api.NewClient().ResetPassword(email, links[0].Token, AccountClient.Password);
        var other = await api.NewClient().ResetPassword(email, links[1].Token, AccountClient.Password);

        Assert.Equal(HttpStatusCode.Gone, again.StatusCode);
        Assert.Equal(HttpStatusCode.Gone, other.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().SignIn(email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Link_works_once_when_used_twice_at_the_same_time()
    {
        var (_, email) = await api.NewAccount();
        var link = await RequestLink(email);

        var responses = await Task.WhenAll(
            api.NewClient().ResetPassword(email, link.Token, NewPassword),
            api.NewClient().ResetPassword(email, link.Token, NewPassword));

        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.Gone],
            responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task Link_expires()
    {
        // The token provider reads the real time, so a test clock can't move it forward.
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<DataProtectionTokenProviderOptions>(options =>
                options.TokenLifespan = TimeSpan.FromMinutes(-1))));
        var (_, email) = await app.NewAccount();
        await app.NewClient().ForgotPassword(email);
        var link = EmailedLink.In(await inbox.SingleAsync(email));

        var expired = await app.NewClient().ResetPassword(email, link.Token, NewPassword);
        var inTime = await api.NewClient().ResetPassword(email, link.Token, NewPassword);

        Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, inTime.StatusCode);
    }

    [Fact]
    public async Task Link_only_works_for_its_own_account()
    {
        var (_, email) = await api.NewAccount();
        var (_, otherEmail) = await api.NewAccount();
        var link = await RequestLink(email);

        var response = await api.NewClient().ResetPassword(otherEmail, link.Token, NewPassword);

        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().SignIn(otherEmail)).StatusCode);
    }

    [Fact]
    public async Task Rejected_password_keeps_the_link()
    {
        var (_, email) = await api.NewAccount();
        var link = await RequestLink(email);

        foreach (var password in new[] { null, "only14letters!", "Password1Password1", new string('x', 129) })
        {
            var rejected = await api.NewClient().ResetPassword(email, link.Token, password);

            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.Contains("\"password\"", await rejected.Content.ReadAsStringAsync(Cancel));
        }

        var accepted = await api.NewClient().ResetPassword(email, link.Token, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
    }

    [Fact]
    public async Task Unlocks_the_account()
    {
        var (_, email) = await api.NewAccount();

        for (var i = 0; i < 5; i++)
        {
            await api.NewClient().SignIn(email, "something else entirely");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewClient().SignIn(email)).StatusCode);
        var link = await RequestLink(email);

        await api.NewClient().ResetPassword(email, "not-a-token", NewPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewClient().SignIn(email)).StatusCode);

        await api.NewClient().ResetPassword(email, link.Token, NewPassword);
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().SignIn(email, NewPassword)).StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task Rejects_invalid_email(string? email)
    {
        var response = await api.NewClient().ForgotPassword(email);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"email\"", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    public async Task Sends_three_emails_an_hour_to_each_account()
    {
        var (client, email) = await api.NewAccount();
        var (_, otherEmail) = await api.NewAccount();

        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.ForgotPassword(email)).StatusCode);
        }

        await RequestLink(otherEmail);

        Assert.Equal(3, await inbox.CountAsync(email));
    }

    [Fact]
    public async Task Limits_attempts()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:AttemptsPerMinute", "2"));
        var client = app.NewClient();

        await client.ForgotPassword(AccountClient.NewEmail());
        await client.ResetPassword(AccountClient.NewEmail(), "not-a-token", NewPassword);

        Assert.Equal(
            HttpStatusCode.TooManyRequests, (await client.ForgotPassword(AccountClient.NewEmail())).StatusCode);
        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            (await client.ResetPassword(AccountClient.NewEmail(), "not-a-token", NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Keeps_sending_after_a_failure()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<SmtpEmailSender>();
            services.AddSingleton<IEmailSender, FailsOnceSender>();
        }));
        var (client, failed) = await app.NewAccount();
        var (_, email) = await app.NewAccount();

        await client.ForgotPassword(failed);
        await client.ForgotPassword(email);

        await inbox.SingleAsync(email);
        Assert.Equal(0, await inbox.CountAsync(failed));
    }

    [Fact]
    public async Task Link_ignores_the_address_in_the_request()
    {
        var (client, email) = await api.NewAccount();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/account/forgot-password")
        {
            Content = JsonContent.Create(new ForgottenPassword(email)),
            Headers = { Host = "attacker.example.com" },
        };

        Assert.Equal(HttpStatusCode.NoContent, (await client.Send(request)).StatusCode);

        var received = await inbox.SingleAsync(email);
        Assert.Equal($"{ApiFixture.SiteUrl}/#reset-password", EmailedLink.In(received).Page);
        Assert.DoesNotContain("attacker", received.Html + received.Text);
    }

    private async Task<EmailedLink> RequestLink(string email)
    {
        (await api.NewClient().ForgotPassword(email)).EnsureSuccessStatusCode();

        return EmailedLink.In(await inbox.SingleAsync(email));
    }

    private static async Task<string?> Detail(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<Problem>(Cancel))!.Detail;

    private sealed record Problem(string Detail);

    private sealed class StuckSender : IEmailSender
    {
        private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Reached => reached.Task;

        public Task SendAsync(string recipient, Email email, CancellationToken cancellationToken = default)
        {
            reached.TrySetResult();
            return Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }

    private sealed class FailsOnceSender(SmtpEmailSender sender) : IEmailSender
    {
        private bool failed;

        public Task SendAsync(string recipient, Email email, CancellationToken cancellationToken = default)
        {
            if (!failed)
            {
                failed = true;
                throw new InvalidOperationException("The mail server is down.");
            }

            return sender.SendAsync(recipient, email, cancellationToken);
        }
    }
}
