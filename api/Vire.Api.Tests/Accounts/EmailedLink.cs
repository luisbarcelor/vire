using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Vire.Api.Tests.Emails;

namespace Vire.Api.Tests.Accounts;

/// <summary>The link in an account email: the page it opens and the values it carries.</summary>
public sealed partial record EmailedLink(string Page, string Email, string Token)
{
    public static EmailedLink In(ReceivedEmail email)
    {
        var address = Address().Match(email.Text).Value.Split('?', 2);
        var values = QueryHelpers.ParseQuery(address.ElementAtOrDefault(1));

        return new EmailedLink(address[0], values.GetValueOrDefault("email").ToString(), values.GetValueOrDefault("token").ToString());
    }

    [GeneratedRegex(@"https://\S+")]
    private static partial Regex Address();
}
