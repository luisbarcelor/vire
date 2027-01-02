using System.Threading.Channels;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Vire.Api.Data;
using Vire.Api.Emails;

namespace Vire.Api.Accounts;

/// <summary>
/// Sends the emails about accounts in the background. For sign-up and password reset, looking for the account during the
/// request would let the response time reveal which emails have one.
/// </summary>
public sealed class AccountEmails(
    IServiceScopeFactory scopes,
    IEmailSender sender,
    SignUpTokens signUpTokens,
    IOptions<EmailOptions> options,
    ILogger<AccountEmails> logger) : BackgroundService
{
    private const int MaximumWaiting = 100;

    private readonly Channel<Request> queue = Channel.CreateBounded<Request>(MaximumWaiting);

    private readonly PartitionedRateLimiter<Request> hourlyLimit =
        PartitionedRateLimiter.Create<Request, Request>(request =>
            RateLimitPartition.GetFixedWindowLimiter(request, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.Value.Limits.EmailsPerAddressPerHour,
                Window = TimeSpan.FromHours(1),
            }));

    private readonly FixedWindowRateLimiter dailySignUpLimit = new(new FixedWindowRateLimiterOptions
    {
        PermitLimit = options.Value.Limits.SignUpEmailsPerDay,
        Window = TimeSpan.FromDays(1),
    });

    private enum Kind
    {
        SignUp,
        PasswordReset,
        Deletion,
    }

    /// <summary>Returns straight away, whether or not the email has an account.</summary>
    public void RequestSignUp(string email) => Add(new Request(Kind.SignUp, email));

    /// <summary>Returns straight away, whether or not the email has an account.</summary>
    public void RequestPasswordReset(string email) => Add(new Request(Kind.PasswordReset, email));

    /// <summary>For an account that was just deleted.</summary>
    public void ConfirmDeletion(string email) => Add(new Request(Kind.Deletion, email));

    private void Add(Request request)
    {
        if (!queue.Writer.TryWrite(request))
        {
            logger.LogWarning("Too many account emails are waiting, so one was dropped.");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await SendAsync(request, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Only the type, because a mail server's message can include the address.
                logger.LogError("An account email was not sent: {Error}", exception.GetType().Name);
            }
        }
    }

    private async Task SendAsync(Request request, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByEmailAsync(request.Email);

        if (user is null && request.Kind == Kind.PasswordReset)
        {
            return;
        }

        // Normalized, so that writing an address in capitals doesn't get around the limit.
        using var hourly = hourlyLimit.AttemptAcquire(request with { Email = users.NormalizeEmail(request.Email)! });

        if (!hourly.IsAcquired)
        {
            return;
        }

        if (request.Kind == Kind.PasswordReset)
        {
            await sender.SendAsync(
                user!.Email!, PasswordReset(user, await users.GeneratePasswordResetTokenAsync(user)), cancellationToken);
            return;
        }

        if (request.Kind == Kind.Deletion)
        {
            await sender.SendAsync(request.Email, Deleted(), cancellationToken);
            return;
        }

        using var daily = dailySignUpLimit.AttemptAcquire();

        if (!daily.IsAcquired)
        {
            logger.LogWarning("The daily limit of sign-up emails was reached, so one was not sent.");
            return;
        }

        await sender.SendAsync(
            user?.Email ?? request.Email, user is null ? SignUp(request.Email) : AlreadyHasAccount(), cancellationToken);
    }

    private Email SignUp(string email) =>
        new(
            "Finish creating your Vire account",
            "Finish creating your account",
            "Choose a password to confirm this email address and create your Vire account. This link works for 24 hours.",
            "If it wasn't you, ignore this email. No account has been created.")
        {
            Link = new EmailLink("Choose a password", Page("finish-sign-up", email, signUpTokens.Create(email))),
        };

    private Email AlreadyHasAccount() =>
        new(
            "You already have a Vire account",
            "You already have an account",
            "Someone asked to create a Vire account with this email address, but it already has one.",
            "If it was you, sign in. If you don't remember your password, you can choose a new one from there.",
            "If it wasn't you, ignore this email. Your account hasn't changed.")
        {
            Link = new EmailLink("Sign in", new Uri(options.Value.SiteUrl!, "#sign-in")),
        };

    private Email PasswordReset(AppUser user, string token) =>
        new(
            "Reset your Vire password",
            "Choose a new password",
            "Someone asked to reset the password of your Vire account. This link works once, for one hour.",
            "If it wasn't you, ignore this email. Your password hasn't changed.")
        {
            Link = new EmailLink("Choose a new password", Page("reset-password", user.Email!, token)),
        };

    private static Email Deleted() =>
        new(
            "Your Vire account was deleted",
            "Your account is deleted",
            "Your Vire account and all its data have been deleted, and you're signed out on every device. This can't be undone.",
            "If it wasn't you, someone else knows your password. Change it anywhere else you use it.");

    // Browsers don't send what follows the "#", so the token stays out of server logs.
    private Uri Page(string name, string email, string token) =>
        new(
            options.Value.SiteUrl!,
            $"#{name}?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}");

    public override void Dispose()
    {
        hourlyLimit.Dispose();
        dailySignUpLimit.Dispose();
        base.Dispose();
    }

    private sealed record Request(Kind Kind, string Email);
}
