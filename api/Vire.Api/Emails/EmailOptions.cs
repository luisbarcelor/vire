using MailKit.Security;

namespace Vire.Api.Emails;

public class EmailOptions
{
    public const string Section = "Email";

    public string Host { get; set; } = "";

    public int Port { get; set; } = 465;

    /// <summary>Encrypted unless a setting says otherwise.</summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.SslOnConnect;

    /// <summary>Empty when the mail server doesn't ask for a password.</summary>
    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    /// <summary>The address that emails are sent from.</summary>
    public string From { get; set; } = "";

    /// <summary>Where the links in emails lead. A setting, because a request can claim any address.</summary>
    public Uri? SiteUrl { get; set; }

    public EmailLimits Limits { get; set; } = new();
}
