using System.Threading.Channels;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Vire.Api.Data;
using Vire.Api.Emails;

namespace Vire.Api.Accounts;

/// <summary>
/// Emails password reset links in the background. Looking for the account during the request would let the
/// response time reveal which emails have one.
/// </summary>
public sealed class PasswordResetEmails(
    IServiceScopeFactory scopes,
    IEmailSender sender,
    IOptions<EmailOptions> options,
    ILogger<PasswordResetEmails> logger) : BackgroundService
{
    private const int MaximumWaiting = 100;
    private const int EmailsPerHour = 3;

    private readonly Channel<string> queue = Channel.CreateBounded<string>(MaximumWaiting);

    private readonly PartitionedRateLimiter<Guid> limit = PartitionedRateLimiter.Create<Guid, Guid>(userId =>
        RateLimitPartition.GetFixedWindowLimiter(userId, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = EmailsPerHour,
            Window = TimeSpan.FromHours(1),
        }));

    /// <summary>Returns straight away, whether or not the email has an account.</summary>
    public void Request(string email)
    {
        if (!queue.Writer.TryWrite(email))
        {
            logger.LogWarning("Too many password reset emails are waiting, so one was dropped.");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var email in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await SendAsync(email, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Only the type, because a mail server's message can include the address.
                logger.LogError("A password reset email was not sent: {Error}", exception.GetType().Name);
            }
        }
    }

    private async Task SendAsync(string email, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByEmailAsync(email);

        if (user is null)
        {
            return;
        }

        using var permit = limit.AttemptAcquire(user.Id);

        if (!permit.IsAcquired)
        {
            return;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        // Browsers don't send what follows the "#", so the token stays out of server logs.
        var link = new Uri(
            options.Value.SiteUrl!,
            $"#reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}");

        await sender.SendAsync(
            user.Email!,
            new Email(
                "Reset your Vire password",
                "Choose a new password",
                "Someone asked to reset the password of your Vire account. This link works once, for one hour.",
                "If it wasn't you, ignore this email. Your password hasn't changed.")
            {
                Link = new EmailLink("Choose a new password", link),
            },
            cancellationToken);
    }

    public override void Dispose()
    {
        limit.Dispose();
        base.Dispose();
    }
}
