using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vire.Api.Accounts;
using Vire.Api.Data;

namespace Vire.Api.Tests.Accounts;

/// <summary>One browser that uses the account endpoints and keeps its own session.</summary>
public sealed class AccountClient(HttpClient http)
{
    public const string Password = "correct horse battery";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    public Task<HttpResponseMessage> SignUp(string? email) =>
        http.PostAsJsonAsync("/api/account/sign-up", new SignUpRequest(email), Cancel);

    public Task<HttpResponseMessage> FinishSignUp(string? email, string? token, string? password = Password) =>
        http.PostAsJsonAsync("/api/account/finish-sign-up", new NewAccount(email, token, password), Cancel);

    public Task<HttpResponseMessage> SignIn(string email, string password = Password) =>
        http.PostAsJsonAsync("/api/account/sign-in", new Credentials(email, password), Cancel);

    public Task<HttpResponseMessage> ForgotPassword(string? email) =>
        http.PostAsJsonAsync("/api/account/forgot-password", new ForgottenPassword(email), Cancel);

    public Task<HttpResponseMessage> ResetPassword(string? email, string? token, string? password) =>
        http.PostAsJsonAsync("/api/account/reset-password", new NewPassword(email, token, password), Cancel);

    public Task<HttpResponseMessage> Delete(string? password = Password) =>
        http.PostAsJsonAsync("/api/account/delete", new AccountDeletion(password), Cancel);

    public Task<HttpResponseMessage> SignOut() => http.PostAsync("/api/account/sign-out", null, Cancel);

    public Task<HttpResponseMessage> Send(HttpRequestMessage request) => http.SendAsync(request, Cancel);

    public async Task<bool> IsSignUpOpen() =>
        (await http.GetFromJsonAsync<SignUpStatus>("/api/account/sign-up", Cancel))!.Open;

    /// <summary>The signed-in email, or null when the API answers 401.</summary>
    public async Task<string?> CurrentEmail()
    {
        var response = await http.GetAsync("/api/account", Cancel);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccountResponse>(Cancel))!.Email;
    }
}

public static class AccountClientExtensions
{
    public static AccountClient NewClient(this WebApplicationFactory<Program> app) => new(app.CreateClient());

    /// <summary>The token that the sign-up email would contain.</summary>
    public static string NewSignUpToken(this WebApplicationFactory<Program> app, string email) =>
        app.Services.GetRequiredService<SignUpTokens>().Create(email);

    /// <summary>Creates an account and returns its email with the client that is signed in to it. No email is sent.</summary>
    public static async Task<(AccountClient Client, string Email)> NewAccount(this WebApplicationFactory<Program> app)
    {
        var client = app.NewClient();
        var email = AccountClient.NewEmail();
        (await client.FinishSignUp(email, app.NewSignUpToken(email))).EnsureSuccessStatusCode();

        return (client, email);
    }

    /// <summary>Creates an account like the ones from before sign-up checked the email address.</summary>
    public static async Task AddUnconfirmedAccount(this WebApplicationFactory<Program> app, string email)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { Id = Guid.CreateVersion7(), UserName = email, Email = email };

        Assert.True((await users.CreateAsync(user, AccountClient.Password)).Succeeded);
    }
}
