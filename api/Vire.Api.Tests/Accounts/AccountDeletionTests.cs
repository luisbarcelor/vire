using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Vire.Api.Data;
using Vire.Api.Tests.Emails;

namespace Vire.Api.Tests.Accounts;

public sealed class AccountDeletionTests(ApiFixture api) : IDisposable
{
    private const string WrongPassword = "something else entirely";

    private readonly Inbox inbox = api.CreateInbox();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => inbox.Dispose();

    [Fact]
    public async Task Ends_every_session_of_that_account_only()
    {
        var (phone, email) = await api.NewAccount();
        var computer = api.NewClient();
        await computer.SignIn(email);
        var (other, otherEmail) = await api.NewAccount();
        Assert.Equal(email, await computer.CurrentEmail());

        var response = await phone.Delete();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await phone.CurrentEmail());
        Assert.Null(await computer.CurrentEmail());
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewClient().SignIn(email)).StatusCode);
        Assert.Equal(otherEmail, await other.CurrentEmail());
        Assert.Equal(HttpStatusCode.OK, (await api.NewClient().SignIn(otherEmail)).StatusCode);
    }

    [Fact]
    public async Task Removes_all_the_data_of_that_account_only()
    {
        var (client, email) = await api.NewAccount();
        var (_, otherEmail) = await api.NewAccount();
        var id = await AddData(email);
        var otherId = await AddData(otherEmail);
        Assert.Equal(4, await CountRows(id));

        await client.Delete();

        Assert.Equal(0, await CountRows(id));
        Assert.Equal(4, await CountRows(otherId));
    }

    [Fact]
    public async Task Reaches_every_table()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var model = scope.ServiceProvider.GetRequiredService<AppDbContext>().Model;

        // Holds no data of any account.
        var shared = new[] { typeof(DataProtectionKey) };

        Assert.Empty(model.GetEntityTypes()
            .Where(type => !shared.Contains(type.ClrType) && !BelongsToAnAccount(type))
            .Select(type => type.Name));
    }

    [Fact]
    public async Task Allows_signing_up_again_and_starting_empty()
    {
        var (client, email) = await api.NewAccount();
        var oldId = await AddData(email);
        var oldDevice = api.NewClient();
        await oldDevice.SignIn(email);
        await client.Delete();

        var response = await client.FinishSignUp(email, api.NewSignUpToken(email));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(email, await client.CurrentEmail());
        Assert.Null(await oldDevice.CurrentEmail());
        var newId = await FindId(email);
        Assert.NotEqual(oldId, newId);
        Assert.Equal(1, await CountRows(newId));
    }

    [Fact]
    public async Task Is_confirmed_by_email()
    {
        var (client, email) = await api.NewAccount();
        var (other, otherEmail) = await api.NewAccount();

        // The rejected one goes first: emails are sent in order, so it would have arrived before the other.
        await other.Delete(WrongPassword);
        await client.Delete();

        var received = await inbox.SingleAsync(email);
        Assert.Equal("Your Vire account was deleted", received.Subject);
        Assert.Contains("can't be undone", received.Text);
        Assert.Equal(0, await inbox.CountAsync(otherEmail));
    }

    [Fact]
    public async Task Sends_one_email_when_requested_twice_at_the_same_time()
    {
        var (phone, email) = await api.NewAccount();
        var computer = api.NewClient();
        await computer.SignIn(email);
        var (last, lastEmail) = await api.NewAccount();

        await Task.WhenAll(phone.Delete(), computer.Delete());
        await last.Delete();

        await inbox.SingleAsync(lastEmail);
        Assert.Equal(1, await inbox.CountAsync(email));
    }

    [Fact]
    public async Task Needs_the_password()
    {
        var (client, email) = await api.NewAccount();

        foreach (var password in new[] { null, "", WrongPassword, new string('x', 129) })
        {
            var response = await client.Delete(password);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("\"password\"", await response.Content.ReadAsStringAsync(Cancel));
        }

        Assert.Equal(email, await client.CurrentEmail());
    }

    [Fact]
    public async Task Needs_a_session()
    {
        var response = await api.NewClient().Delete();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Locks_after_five_failures()
    {
        var (client, email) = await api.NewAccount();

        for (var i = 0; i < 5; i++)
        {
            await client.Delete(WrongPassword);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await client.Delete()).StatusCode);
        Assert.Equal(email, await client.CurrentEmail());
    }

    [Fact]
    public async Task Limits_attempts()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseSetting("Accounts:AttemptsPerMinute", "2"));
        var (client, _) = await app.NewAccount();

        await client.Delete(WrongPassword);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.Delete()).StatusCode);
    }

    /// <summary>Whether deleting an account also deletes its rows in this table, directly or through another one.</summary>
    private static bool BelongsToAnAccount(IEntityType type) =>
        type.ClrType == typeof(AppUser)
        || type.GetForeignKeys().Any(key =>
            key is { IsRequired: true, DeleteBehavior: DeleteBehavior.Cascade }
            && key.PrincipalEntityType != type
            && BelongsToAnAccount(key.PrincipalEntityType));

    private async Task<Guid> FindId(string email)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        return (await users.FindByEmailAsync(email))!.Id;
    }

    /// <summary>Adds one row to each table that can hold data of an account, and returns the account's id.</summary>
    private async Task<Guid> AddData(string email)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByEmailAsync(email))!;

        Assert.True((await users.AddClaimAsync(user, new Claim("test", "value"))).Succeeded);
        Assert.True((await users.AddLoginAsync(user, new UserLoginInfo("test", $"{user.Id}", "Test"))).Succeeded);
        Assert.True((await users.SetAuthenticationTokenAsync(user, "test", "name", "value")).Succeeded);

        return user.Id;
    }

    private async Task<int> CountRows(Guid id)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await database.Users.CountAsync(row => row.Id == id, Cancel)
            + await database.UserClaims.CountAsync(row => row.UserId == id, Cancel)
            + await database.UserLogins.CountAsync(row => row.UserId == id, Cancel)
            + await database.UserTokens.CountAsync(row => row.UserId == id, Cancel);
    }
}
