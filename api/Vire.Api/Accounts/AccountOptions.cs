namespace Vire.Api.Accounts;

public class AccountOptions
{
    public const string Section = "Accounts";

    public bool SignUpEnabled { get; set; }

    /// <summary>Sign-up, sign-in and password reset attempts allowed per minute from one IP address.</summary>
    public int AttemptsPerMinute { get; set; } = 10;
}
