using MailKit.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vire.Api.Emails;

namespace Vire.Api.Tests.Emails;

public sealed class EmailTests(ApiFixture api) : IDisposable
{
    private readonly IEmailSender sender = api.Services.GetRequiredService<IEmailSender>();
    private readonly Inbox inbox = api.CreateInbox();
    private readonly string recipient = $"{Guid.NewGuid():N}@example.com";

    public void Dispose() => inbox.Dispose();

    [Fact]
    public async Task Email_arrives_from_Vire()
    {
        await SendAsync(new Email("A subject", "A title", "First paragraph.", "Second paragraph."));

        var received = await inbox.SingleAsync(recipient);
        Assert.Equal(new EmailAddress("Vire", "hello@vire.example.com"), received.From);
        Assert.Equal("A subject", received.Subject);
        Assert.All([received.Html, received.Text], body =>
        {
            Assert.Contains("A title", body);
            Assert.Contains("First paragraph.", body);
            Assert.Contains("Second paragraph.", body);
        });
    }

    [Fact]
    public async Task Html_in_the_content_is_shown_as_text()
    {
        const string content = "<b>5 > 4 & 3</b>";
        const string escaped = "&lt;b&gt;5 &gt; 4 &amp; 3&lt;/b&gt;";

        await SendAsync(new Email(content, content, content));

        var received = await inbox.SingleAsync(recipient);
        Assert.DoesNotContain("<b>", received.Html);
        Assert.Equal(3, received.Html.Split(escaped).Length - 1);
        Assert.Contains(content, received.Text);
    }

    [Fact]
    public async Task Link_is_a_button_and_a_readable_address()
    {
        var address = new Uri("https://vire.example.com/#page?a=1&b=2%2B3");

        await SendAsync(new Email("A subject", "A title", "A paragraph.") { Link = new EmailLink("Open <it>", address) });

        var received = await inbox.SingleAsync(recipient);
        Assert.Contains("href=\"https://vire.example.com/#page?a=1&amp;b=2%2B3\"", received.Html);
        Assert.Contains(">Open &lt;it&gt;</a>", received.Html);
        Assert.Contains("Open <it>:\nhttps://vire.example.com/#page?a=1&b=2%2B3\n", received.Text.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Sending_fails_without_a_mail_server()
    {
        await Assert.ThrowsAnyAsync<Exception>(() =>
            Unreachable().SendAsync(recipient, new Email("A subject", "A title"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Test_command_reports_the_result()
    {
        Assert.Equal(0, await TestEmailCommand.RunAsync(sender, [recipient]));
        Assert.Equal("Test email from Vire", (await inbox.SingleAsync(recipient)).Subject);

        Assert.Equal(1, await TestEmailCommand.RunAsync(Unreachable(), [recipient]));
        Assert.Equal(2, await TestEmailCommand.RunAsync(sender, []));
    }

    private Task SendAsync(Email email) =>
        sender.SendAsync(recipient, email, TestContext.Current.CancellationToken);

    private static SmtpEmailSender Unreachable() => new(Options.Create(new EmailOptions
    {
        Host = "localhost",
        // Nothing listens on this port.
        Port = 1,
        Security = SecureSocketOptions.None,
        From = "hello@vire.example.com",
    }));
}
