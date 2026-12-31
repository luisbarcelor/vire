using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Vire.Api.Accounts;

/// <summary>
/// Creates the tokens in sign-up links. A token holds the email address it was sent to, so whoever has it can read that
/// inbox. Nothing is stored until the account is created.
/// </summary>
public class SignUpTokens(IDataProtectionProvider protection)
{
    public static readonly TimeSpan Lifespan = TimeSpan.FromHours(24);

    private readonly ITimeLimitedDataProtector protector =
        protection.CreateProtector("Vire.SignUp").ToTimeLimitedDataProtector();

    public string Create(string email) => Create(email, Lifespan);

    public string Create(string email, TimeSpan lifespan) => protector.Protect(email, lifespan);

    /// <summary>The email address in a token, or null if the token was altered or has expired.</summary>
    public string? ReadEmail(string? token)
    {
        try
        {
            return protector.Unprotect(token ?? "");
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
