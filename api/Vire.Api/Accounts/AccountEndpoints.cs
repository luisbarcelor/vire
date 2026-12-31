using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Vire.Api.Data;

namespace Vire.Api.Accounts;

public record Credentials(string? Email, string? Password);

public record AccountResponse(string Email);

public static partial class AccountEndpoints
{
    private const int MaximumEmailLength = 254;

    public static void MapAccounts(this IEndpointRouteBuilder api)
    {
        var account = api.MapGroup("/account");

        account.MapGet("/", GetAccount).RequireAuthorization();
        account.MapPost("/sign-in", SignIn).RequireRateLimiting(AccountServices.AttemptsPolicy);
        account.MapPost("/sign-out", SignOut);
        account.MapSignUp();
        account.MapPasswordReset();
        account.MapAccountDeletion();
    }

    private static async Task<Results<Ok<AccountResponse>, UnauthorizedHttpResult>> GetAccount(
        ClaimsPrincipal principal, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(principal);

        return user is null ? TypedResults.Unauthorized() : TypedResults.Ok(new AccountResponse(user.Email!));
    }

    private static async Task<Results<Ok<AccountResponse>, ProblemHttpResult>> SignIn(
        Credentials credentials, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var password = credentials.Password ?? "";

        if (password.Length <= AccountServices.MaximumPasswordLength)
        {
            var user = await users.FindByEmailAsync(credentials.Email?.Trim() ?? "");

            if (user is null || await users.IsLockedOutAsync(user))
            {
                // Takes as long as a real check, so the response time doesn't reveal which emails have accounts.
                users.PasswordHasher.HashPassword(new AppUser(), password);
            }
            else if ((await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true)).Succeeded)
            {
                // Only after the password, so that nobody else learns that the account exists.
                if (!user.EmailConfirmed)
                {
                    return TypedResults.Problem(
                        "Confirm your email address first. Use \"Forgot your password?\" to get a link.",
                        statusCode: StatusCodes.Status403Forbidden);
                }

                await signIn.SignInAsync(user, isPersistent: true);

                return TypedResults.Ok(new AccountResponse(user.Email!));
            }
        }

        return TypedResults.Problem(
            "Wrong email or password. After several failed attempts, wait 5 minutes and try again.",
            statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async Task<NoContent> SignOut(SignInManager<AppUser> signIn)
    {
        await signIn.SignOutAsync();

        return TypedResults.NoContent();
    }

    internal static bool IsEmail(string email) =>
        email.Length <= MaximumEmailLength && PlainAddress().IsMatch(email);

    // The HTML standard's rule for email fields, so the API and browsers agree. It leaves out forms such as
    // "Ana <ana@example.com>", which would give one inbox several accounts.
    [GeneratedRegex(
        @"\A[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*\z")]
    private static partial Regex PlainAddress();

    internal static ValidationProblem Invalid(string field, params string[] messages) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = messages });
}
