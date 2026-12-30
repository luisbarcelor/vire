namespace Vire.Api.Emails;

/// <summary>Sends one email from the command line, to check that the email settings work.</summary>
public static class TestEmailCommand
{
    public const string Name = "send-test-email";

    /// <returns>The exit code: 0 if sent, 1 if it failed, 2 if the arguments are wrong.</returns>
    public static async Task<int> RunAsync(IEmailSender sender, string[] arguments)
    {
        if (arguments is not [var recipient])
        {
            Console.Error.WriteLine($"Usage: {Name} <address>");
            return 2;
        }

        var email = new Email(
            "Test email from Vire",
            "Your emails are working",
            "This is a test email from Vire, sent to check that emails arrive and are easy to read.",
            "You don't need to do anything.");

        try
        {
            await sender.SendAsync(recipient, email);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"The email was not sent: {exception.Message}");
            return 1;
        }

        Console.WriteLine("The mail server accepted the email.");
        return 0;
    }
}
