using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vire.Api.Accounts;
using Vire.Api.Data;

namespace Vire.Api.Tests;

public class AccountTests(ApiFixture api)
{
    private const string Password = "correct horse battery";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Can_sign_up_sign_out_and_sign_in()
    {
        var client = api.CreateClient();
        var email = NewEmail();

        Assert.Equal(HttpStatusCode.OK, (await SignUp(client, email)).StatusCode);
        Assert.Equal(email, await CurrentEmail(client));

        Assert.Equal(HttpStatusCode.NoContent, (await SignOut(client)).StatusCode);
        Assert.Null(await CurrentEmail(client));

        Assert.Equal(HttpStatusCode.OK, (await SignIn(client, email.ToUpperInvariant())).StatusCode);
        Assert.Equal(email, await CurrentEmail(client));
    }

    [Fact]
    public async Task Each_account_sees_only_itself()
    {
        var (first, second) = (api.CreateClient(), api.CreateClient());
        var (firstEmail, secondEmail) = (NewEmail(), NewEmail());

        await SignUp(first, firstEmail);
        await SignUp(second, secondEmail);

        Assert.Equal(firstEmail, await CurrentEmail(first));
        Assert.Equal(secondEmail, await CurrentEmail(second));

        await SignOut(first);

        Assert.Null(await CurrentEmail(first));
        Assert.Equal(secondEmail, await CurrentEmail(second));
    }

    [Fact]
    public async Task Rejects_an_email_that_is_already_used()
    {
        var email = NewEmail();
        await SignUp(api.CreateClient(), email);

        var response = await SignUp(api.CreateClient(), email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("already exists", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    public async Task Two_simultaneous_sign_ups_create_one_account()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IUserValidator<AppUser>>(new WaitForBoth())));
        var email = NewEmail();

        var responses = await Task.WhenAll(SignUp(app.CreateClient(), email), SignUp(app.CreateClient(), email));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.BadRequest],
            responses.Select(response => response.StatusCode).Order());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task Rejects_an_invalid_email(string? email)
    {
        var response = await SignUp(api.CreateClient(), email);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"email\"", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("only14letters!")]
    [InlineData("aaaaaaaaaaaaaaaaaaaa")]
    [InlineData("123456789012345")]
    [InlineData("Password1Password1")]
    [InlineData("qwertyuiopasdfghjkl")]
    [InlineData("vire-vire-vire-2026")]
    public async Task Rejects_a_weak_password(string? password)
    {
        var response = await SignUp(api.CreateClient(), NewEmail(), password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"password\"", await response.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    public async Task Rejects_a_password_based_on_the_email()
    {
        var email = NewEmail();

        Assert.Equal(HttpStatusCode.BadRequest, (await SignUp(api.CreateClient(), email, email + "1")).StatusCode);
    }

    [Fact]
    public async Task Rejects_a_password_over_the_limit()
    {
        var password = string.Concat(Enumerable.Repeat("correct horse ", 10));

        Assert.Equal(HttpStatusCode.BadRequest, (await SignUp(api.CreateClient(), NewEmail(), password)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn(api.CreateClient(), NewEmail(), password)).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_look_the_same()
    {
        var email = NewEmail();
        await SignUp(api.CreateClient(), email);

        var wrongPassword = await SignIn(api.CreateClient(), email, "something else entirely");
        var unknownEmail = await SignIn(api.CreateClient(), NewEmail());

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await Detail(wrongPassword), await Detail(unknownEmail));
    }

    [Fact]
    public async Task Five_failures_lock_the_account_for_five_minutes()
    {
        var clock = new TestClock();
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock))));
        var email = NewEmail();
        await SignUp(app.CreateClient(), email);

        for (var i = 0; i < 5; i++)
        {
            await SignIn(app.CreateClient(), email, "something else entirely");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await SignIn(app.CreateClient(), email)).StatusCode);

        clock.Offset = TimeSpan.FromMinutes(5.1);

        Assert.Equal(HttpStatusCode.OK, (await SignIn(app.CreateClient(), email)).StatusCode);
    }

    [Fact]
    public async Task Session_is_renewed_by_use_and_ends_after_thirty_unused_days()
    {
        var clock = new TestClock();
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock))));
        var client = app.CreateClient();
        var email = NewEmail();
        await SignUp(client, email);

        clock.Offset = TimeSpan.FromDays(20);
        Assert.Equal(email, await CurrentEmail(client));

        clock.Offset = TimeSpan.FromDays(45);
        Assert.Equal(email, await CurrentEmail(client));

        clock.Offset = TimeSpan.FromDays(76);
        Assert.Null(await CurrentEmail(client));
    }

    [Fact]
    public async Task Too_many_attempts_are_rejected()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:AttemptsPerMinute", "2"));
        var client = app.CreateClient();

        await SignIn(client, NewEmail());
        await SignIn(client, NewEmail());

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SignIn(client, NewEmail())).StatusCode);
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7", true)]
    [InlineData("203.0.113.7", "::ffff:203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    public void Attempts_are_counted_per_connection(string first, string second, bool shared)
    {
        Assert.Equal(shared, AccountServices.ClientKey(IPAddress.Parse(first)) == AccountServices.ClientKey(IPAddress.Parse(second)));
    }

    [Fact]
    public async Task Sign_up_can_be_closed_without_blocking_sign_in()
    {
        await using var closed = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:SignUpEnabled", "false"));
        var client = closed.CreateClient();
        var existing = NewEmail();
        await SignUp(api.CreateClient(), existing);

        Assert.Equal(HttpStatusCode.Forbidden, (await SignUp(client, NewEmail())).StatusCode);
        Assert.False((await client.GetFromJsonAsync<SignUpStatus>("/api/account/sign-up", Cancel))!.Open);
        Assert.True((await api.CreateClient().GetFromJsonAsync<SignUpStatus>("/api/account/sign-up", Cancel))!.Open);
        Assert.Equal(HttpStatusCode.OK, (await SignIn(client, existing)).StatusCode);
    }

    [Theory]
    [InlineData("/api/account/sign-up")]
    [InlineData("/api/account/sign-in")]
    [InlineData("/api/account/sign-out")]
    public async Task Rejects_cross_site_requests(string path)
    {
        var client = api.CreateClient();
        var email = NewEmail();
        await SignUp(client, email);
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new Credentials(NewEmail(), Password)),
            Headers = { { "Sec-Fetch-Site", "cross-site" }, { "Origin", "https://example.com" } },
        };

        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(request, Cancel)).StatusCode);
        Assert.Equal(email, await CurrentEmail(client));
    }

    [Fact]
    public async Task Production_cookie_is_protected_and_persistent()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

        var response = await SignUp(app.CreateClient(), NewEmail());
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));

        Assert.StartsWith("__Host-vire=", cookie);
        Assert.Contains("; expires=", cookie);
        Assert.Contains("; path=/", cookie);
        Assert.Contains("; secure", cookie);
        Assert.Contains("; samesite=lax", cookie);
        Assert.Contains("; httponly", cookie);
        Assert.DoesNotContain("domain=", cookie);
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static Task<HttpResponseMessage> SignUp(HttpClient client, string? email, string? password = Password) =>
        client.PostAsJsonAsync("/api/account/sign-up", new Credentials(email, password), Cancel);

    private static Task<HttpResponseMessage> SignIn(HttpClient client, string email, string password = Password) =>
        client.PostAsJsonAsync("/api/account/sign-in", new Credentials(email, password), Cancel);

    private static Task<HttpResponseMessage> SignOut(HttpClient client) =>
        client.PostAsync("/api/account/sign-out", null, Cancel);

    /// <summary>The signed-in email, or null when the API answers 401.</summary>
    private static async Task<string?> CurrentEmail(HttpClient client)
    {
        var response = await client.GetAsync("/api/account", Cancel);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccountResponse>(Cancel))!.Email;
    }

    private static async Task<string?> Detail(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<Problem>(Cancel))!.Detail;

    private record Problem(string Detail);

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

    private sealed class TestClock : TimeProvider
    {
        public TimeSpan Offset { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
    }
}
