using Microsoft.AspNetCore.Identity;
using Vire.Api.Data;

namespace Vire.Api.Accounts;

/// <summary>Rejects passwords that are little more than common words, sequences or the user's own email.</summary>
public class GuessablePasswordValidator : IPasswordValidator<AppUser>
{
    private const int MinimumOtherCharacters = 6;

    // Longer entries come first so that "1234567890" is removed whole.
    private static readonly string[] CommonParts =
    [
        "abcdefghijklmnopqrstuvwxyz", "1qaz2wsx3edc4rfv", "abcdefghijklmno", "1q2w3e4r5t6y", "1234567890",
        "0987654321", "qwertyuiop", "administrator", "asdfghjkl", "123456789", "987654321", "contraseña",
        "contrasena", "password", "passw0rd", "iloveyou", "football", "baseball", "sunshine", "princess",
        "12345678", "zxcvbnm", "welcome", "letmein", "1234567", "qwerty", "azerty", "monkey", "dragon", "master",
        "secret", "123456", "654321", "abcdef", "admin", "12345", "vire",
    ];

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
    {
        var rest = (password ?? "").ToLowerInvariant();
        var email = (user.Email ?? "").ToLowerInvariant();

        foreach (var part in new[] { email, email.Split('@')[0] }.Concat(CommonParts))
        {
            if (part.Length >= 4)
            {
                rest = rest.Replace(part, "");
            }
        }

        return Task.FromResult(rest.Distinct().Count() >= MinimumOtherCharacters
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError
            {
                Code = "PasswordTooGuessable",
                Description = "This password is too easy to guess. Try a few unrelated words.",
            }));
    }
}
