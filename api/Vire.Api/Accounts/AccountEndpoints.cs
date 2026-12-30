using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Vire.Api.Data;

namespace Vire.Api.Accounts;

public record Credentials(string? Email, string? Password);

public record AccountResponse(string Email);

public record SignUpStatus(bool Open);

public static class AccountEndpoints
{
    private const int MaximumEmailLength = 254;

    public static void MapAccounts(this IEndpointRouteBuilder api)
    {
        var account = api.MapGroup("/account");

        account.MapGet("/", GetAccount).RequireAuthorization();
        account.MapGet("/sign-up", (IOptions<AccountOptions> options) =>
            TypedResults.Ok(new SignUpStatus(options.Value.SignUpEnabled)));
        account.MapPost("/sign-up", SignUp).RequireRateLimiting(AccountServices.AttemptsPolicy);
        account.MapPost("/sign-in", SignIn).RequireRateLimiting(AccountServices.AttemptsPolicy);
        account.MapPost("/sign-out", SignOut);
        account.MapPasswordReset();
    }

    private static async Task<Results<Ok<AccountResponse>, UnauthorizedHttpResult>> GetAccount(
        ClaimsPrincipal principal, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(principal);

        return user is null ? TypedResults.Unauthorized() : TypedResults.Ok(new AccountResponse(user.Email!));
    }

    private static async Task<Results<Ok<AccountResponse>, ValidationProblem, ProblemHttpResult>> SignUp(
        Credentials credentials,
        IOptions<AccountOptions> options,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn)
    {
        if (!options.Value.SignUpEnabled)
        {
            return TypedResults.Problem("Sign-up is closed for now.", statusCode: StatusCodes.Status403Forbidden);
        }

        var email = credentials.Email?.Trim() ?? "";
        var password = credentials.Password ?? "";

        if (!IsEmail(email))
        {
            return Invalid("email", "Enter a valid email address.");
        }

        if (password.Length > AccountServices.MaximumPasswordLength)
        {
            return Invalid("password", $"Use at most {AccountServices.MaximumPasswordLength} characters.");
        }

        var user = new AppUser { Id = Guid.CreateVersion7(), UserName = email, Email = email };
        IdentityResult result;

        try
        {
            result = await users.CreateAsync(user, password);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two sign-ups with the same email at the same moment both pass Identity's own check.
            result = IdentityResult.Failed(users.ErrorDescriber.DuplicateEmail(email));
        }

        if (!result.Succeeded)
        {
            return result.Errors.Any(error => error.Code.StartsWith("Duplicate"))
                ? Invalid("email", "An account with this email already exists.")
                : Invalid("password", [.. result.Errors.Select(error => error.Description)]);
        }

        await signIn.SignInAsync(user, isPersistent: true);

        return TypedResults.Ok(new AccountResponse(email));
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
            else if ((await signIn.PasswordSignInAsync(user, password, isPersistent: true, lockoutOnFailure: true)).Succeeded)
            {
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
        email.Length <= MaximumEmailLength && new EmailAddressAttribute().IsValid(email);

    internal static ValidationProblem Invalid(string field, params string[] messages) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = messages });
}
