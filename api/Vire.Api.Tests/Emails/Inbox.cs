using System.Diagnostics;
using System.Net.Http.Json;

namespace Vire.Api.Tests.Emails;

/// <summary>Reads the emails that the test mail server received.</summary>
public sealed class Inbox(Uri server) : IDisposable
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    private readonly HttpClient client = new() { BaseAddress = server };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>The only email sent to an address. Fails if none arrives or there are several.</summary>
    public async Task<ReceivedEmail> SingleAsync(string address) => Assert.Single(await WaitForAsync(address, 1));

    /// <summary>Every email sent to an address, once at least this many have arrived.</summary>
    public async Task<ReceivedEmail[]> WaitForAsync(string address, int count)
    {
        var waiting = Stopwatch.StartNew();
        var found = await FindAsync(address);

        while (found.Length < count)
        {
            Assert.True(waiting.Elapsed < TimeLimit, $"Expected {count} emails but {found.Length} arrived.");
            await Task.Delay(50, Cancel);
            found = await FindAsync(address);
        }

        return await Task.WhenAll(found.Select(async email =>
            (await client.GetFromJsonAsync<ReceivedEmail>($"/api/v1/message/{email.Id}", Cancel))!));
    }

    /// <summary>How many emails to an address have arrived until now.</summary>
    public async Task<int> CountAsync(string address) => (await FindAsync(address)).Length;

    public void Dispose() => client.Dispose();

    private async Task<FoundEmail[]> FindAsync(string address)
    {
        var query = Uri.EscapeDataString($"to:\"{address}\"");

        return (await client.GetFromJsonAsync<SearchResults>($"/api/v1/search?query={query}", Cancel))!.Messages;
    }

    private sealed record SearchResults(FoundEmail[] Messages);

    private sealed record FoundEmail(string Id);
}

public sealed record ReceivedEmail(EmailAddress From, string Subject, string Html, string Text);

public sealed record EmailAddress(string Name, string Address);
