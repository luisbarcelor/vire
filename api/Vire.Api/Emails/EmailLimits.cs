namespace Vire.Api.Emails;

/// <summary>How many emails Vire agrees to send. Review them once it has its own mail server (VIRE-30).</summary>
public class EmailLimits
{
    /// <summary>
    /// For all addresses together. Only there because of the daily limit of Resend's free plan, so that sign-ups leave
    /// room for password resets.
    /// </summary>
    public int SignUpEmailsPerDay { get; set; } = 50;

    /// <summary>
    /// Counted separately for sign-up, password reset and account deletion. It saves emails on Resend's free plan, but it
    /// also keeps people's inboxes from being flooded, so some limit must stay.
    /// </summary>
    public int EmailsPerAddressPerHour { get; set; } = 3;
}
