using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vire.Api.Data;

namespace Vire.Api.Accounts;

public record AccountDeletion(string? Password);

public static class AccountDeletionEndpoints
{
    public static void MapAccountDeletion(this IEndpointRouteBuilder account)
    {
        account.MapPost("/delete", Delete)
            .RequireAuthorization()
            .RequireRateLimiting(AccountServices.AttemptsPolicy);
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem>> Delete(
        AccountDeletion request,
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn,
        AppDbContext database,
        AccountEmails emails)
    {
        var user = await users.GetUserAsync(principal);

        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var password = request.Password ?? "";

        // Failures count towards the lockout, so an open session can't be used to guess the password.
        if (password.Length > AccountServices.MaximumPasswordLength
            || !(await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true)).Succeeded)
        {
            return AccountEndpoints.Invalid(
                "password", "Wrong password. After several failed attempts, wait 5 minutes and try again.");
        }

        // The database deletes the rows that belong to the account, through their cascading foreign keys. Closing the
        // browser doesn't cancel it, because the account could then be deleted without its email.
        var deleted = await database.Users.Where(u => u.Id == user.Id).ExecuteDeleteAsync(CancellationToken.None);

        // Zero when the same request arrives twice at once.
        if (deleted > 0)
        {
            emails.ConfirmDeletion(user.Email!);
        }

        await signIn.SignOutAsync();

        return TypedResults.NoContent();
    }
}
