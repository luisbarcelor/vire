namespace Vire.Api.Emails;

public interface IEmailSender
{
    /// <summary>Returns once the mail server has accepted the email. Throws if it can't be sent.</summary>
    Task SendAsync(string recipient, Email email, CancellationToken cancellationToken = default);
}
