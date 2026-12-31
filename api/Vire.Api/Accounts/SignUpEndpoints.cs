using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Vire.Api.Data;

namespace Vire.Api.Accounts;

public record SignUpStatus(bool Open);

public record SignUpRequest(string? Email);

public record NewAccount(string? Email, string? Token, string? Password);

/// <summary>
/// Signing up takes two steps, and the account is only created in the second one. An unconfirmed account would take an
/// address that may belong to someone else.
/// </summary>
public static class SignUpEndpoints
{
    public static void MapSignUp(this IEndpointRouteBuilder account)
    {
        account.MapGet("/sign-up", (IOptions<AccountOptions> options) =>
            TypedResults.Ok(new SignUpStatus(options.Value.SignUpEnabled)));
        account.MapPost("/sign-up", SignUp).RequireRateLimiting(AccountServices.AttemptsPolicy);
        account.MapPost("/finish-sign-up", FinishSignUp).RequireRateLimiting(AccountServices.AttemptsPolicy);
    }

    private static Results<NoContent, ValidationProblem, ProblemHttpResult> SignUp(
        SignUpRequest request, IOptions<AccountOptions> options, AccountEmails emails)
    {
        if (!options.Value.SignUpEnabled)
        {
            return Closed();
        }

        var email = request.Email?.Trim() ?? "";

        if (!AccountEndpoints.IsEmail(email))
        {
            return AccountEndpoints.Invalid("email", "Enter a valid email address.");
        }

        emails.RequestSignUp(email);

        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<AccountResponse>, ValidationProblem, ProblemHttpResult>> FinishSignUp(
        NewAccount request,
        IOptions<AccountOptions> options,
        SignUpTokens tokens,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn)
    {
        if (!options.Value.SignUpEnabled)
        {
            return Closed();
        }

        var email = tokens.ReadEmail(request.Token);

        // The page shows the email in the link, so the account must not be created for a different one.
        if (email is null || !string.Equals(email, request.Email?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return TypedResults.Problem(
                "This link no longer works. Ask for a new one.", statusCode: StatusCodes.Status410Gone);
        }

        var password = request.Password ?? "";

        if (password.Length > AccountServices.MaximumPasswordLength)
        {
            return AccountEndpoints.Invalid(
                "password", $"Use at most {AccountServices.MaximumPasswordLength} characters.");
        }

        var user = new AppUser { Id = Guid.CreateVersion7(), UserName = email, Email = email, EmailConfirmed = true };
        IdentityResult result;

        try
        {
            result = await users.CreateAsync(user, password);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A link used twice at the same moment passes Identity's own check both times.
            result = IdentityResult.Failed(users.ErrorDescriber.DuplicateEmail(email));
        }

        if (!result.Succeeded)
        {
            // Safe to say, because only the owner of the inbox has the link.
            return result.Errors.Any(error => error.Code.StartsWith("Duplicate"))
                ? TypedResults.Problem(
                    "You already have an account. Sign in instead.", statusCode: StatusCodes.Status409Conflict)
                : AccountEndpoints.Invalid("password", [.. result.Errors.Select(error => error.Description)]);
        }

        await signIn.SignInAsync(user, isPersistent: true);

        return TypedResults.Ok(new AccountResponse(email));
    }

    private static ProblemHttpResult Closed() =>
        TypedResults.Problem("Sign-up is closed for now.", statusCode: StatusCodes.Status403Forbidden);
}
