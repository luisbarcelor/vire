using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Vire.Api.Data;

namespace Vire.Api.Accounts;

public record ForgottenPassword(string? Email);

public record NewPassword(string? Email, string? Token, string? Password);

public static class PasswordResetEndpoints
{
    public static void MapPasswordReset(this IEndpointRouteBuilder account)
    {
        account.MapPost("/forgot-password", ForgotPassword).RequireRateLimiting(AccountServices.AttemptsPolicy);
        account.MapPost("/reset-password", ResetPassword).RequireRateLimiting(AccountServices.AttemptsPolicy);
    }

    private static Results<NoContent, ValidationProblem> ForgotPassword(
        ForgottenPassword request, AccountEmails emails)
    {
        var email = request.Email?.Trim() ?? "";

        if (!AccountEndpoints.IsEmail(email))
        {
            return AccountEndpoints.Invalid("email", "Enter a valid email address.");
        }

        emails.RequestPasswordReset(email);

        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> ResetPassword(
        NewPassword request, UserManager<AppUser> users)
    {
        var password = request.Password ?? "";

        if (password.Length > AccountServices.MaximumPasswordLength)
        {
            return AccountEndpoints.Invalid(
                "password", $"Use at most {AccountServices.MaximumPasswordLength} characters.");
        }

        var user = await users.FindByEmailAsync(request.Email?.Trim() ?? "");

        if (user is null)
        {
            return DeadLink();
        }

        // Saved together with the new password, which would otherwise be refused while the account is locked.
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        // The link reached the inbox. Accounts from before sign-up asked for that are confirmed this way.
        user.EmailConfirmed = true;

        var result = await users.ResetPasswordAsync(user, request.Token ?? "", password);

        if (result.Succeeded)
        {
            return TypedResults.NoContent();
        }

        // A concurrency failure means that the same link was being used twice at once.
        return result.Errors.Any(error => error.Code
            is nameof(IdentityErrorDescriber.InvalidToken)
            or nameof(IdentityErrorDescriber.ConcurrencyFailure))
            ? DeadLink()
            : AccountEndpoints.Invalid("password", [.. result.Errors.Select(error => error.Description)]);
    }

    private static ProblemHttpResult DeadLink() =>
        TypedResults.Problem("This link no longer works. Ask for a new one.", statusCode: StatusCodes.Status410Gone);
}
