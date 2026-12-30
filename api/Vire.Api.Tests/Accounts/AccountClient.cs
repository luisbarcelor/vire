using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Vire.Api.Accounts;

namespace Vire.Api.Tests.Accounts;

/// <summary>One browser that uses the account endpoints and keeps its own session.</summary>
public sealed class AccountClient(HttpClient http)
{
    public const string Password = "correct horse battery";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    public Task<HttpResponseMessage> SignUp(string? email, string? password = Password) =>
        http.PostAsJsonAsync("/api/account/sign-up", new Credentials(email, password), Cancel);

    public Task<HttpResponseMessage> SignIn(string email, string password = Password) =>
        http.PostAsJsonAsync("/api/account/sign-in", new Credentials(email, password), Cancel);

    public Task<HttpResponseMessage> ForgotPassword(string? email) =>
        http.PostAsJsonAsync("/api/account/forgot-password", new ForgottenPassword(email), Cancel);

    public Task<HttpResponseMessage> ResetPassword(string? email, string? token, string? password) =>
        http.PostAsJsonAsync("/api/account/reset-password", new NewPassword(email, token, password), Cancel);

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

    /// <summary>Creates an account and returns its email with the client that is signed in to it.</summary>
    public static async Task<(AccountClient Client, string Email)> NewAccount(this WebApplicationFactory<Program> app)
    {
        var client = app.NewClient();
        var email = AccountClient.NewEmail();
        (await client.SignUp(email)).EnsureSuccessStatusCode();

        return (client, email);
    }
}
