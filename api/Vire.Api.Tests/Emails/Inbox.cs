using System.Net.Http.Json;

namespace Vire.Api.Tests.Emails;

/// <summary>Reads the emails that the test mail server received.</summary>
public sealed class Inbox(Uri server) : IDisposable
{
    private readonly HttpClient client = new() { BaseAddress = server };

    /// <summary>The only email sent to an address. Fails if there are none or several.</summary>
    public async Task<ReceivedEmail> SingleAsync(string address)
    {
        var token = TestContext.Current.CancellationToken;
        var query = Uri.EscapeDataString($"to:\"{address}\"");
        var results = await client.GetFromJsonAsync<SearchResults>($"/api/v1/search?query={query}", token);
        var found = Assert.Single(results!.Messages);

        return (await client.GetFromJsonAsync<ReceivedEmail>($"/api/v1/message/{found.Id}", token))!;
    }

    public void Dispose() => client.Dispose();

    private sealed record SearchResults(FoundEmail[] Messages);

    private sealed record FoundEmail(string Id);
}

public sealed record ReceivedEmail(EmailAddress From, string Subject, string Html, string Text);

public sealed record EmailAddress(string Name, string Address);
