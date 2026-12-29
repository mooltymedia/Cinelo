using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using MooltyMovie.Core.Sync;

namespace MooltyMovie.Tests.Sync;

public sealed class MooltyMovieServerTests
{
    private static readonly byte[] Payload = Encoding.UTF8.GetBytes("un paquet chiffré");

    [Fact]
    public async Task Root_SaysMooltyMovie()
    {
        await using var server = await LocalServer.StartAsync();

        var text = await server.CreateHttpClient().GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.StartsWith("MooltyMovie", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateGroup_Twice_IsRefused()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var group = TestAccount.New();

        await client.CreateGroupAsync(group.Id, group.Hash, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SyncServerException>(
            () => client.CreateGroupAsync(group.Id, group.Hash, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Push_ThenPull_GivesTheOtherDeviceItsChanges()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var phone = SyncCrypto.NewId();
        var desktop = SyncCrypto.NewId();

        await client.PushAsync(group.Id, group.Token, phone, [Payload, [1, 2, 3]], cancellationToken);
        await client.PushAsync(group.Id, group.Token, desktop, [[4, 5, 6]], cancellationToken);

        var forDesktop = await client.PullAsync(group.Id, group.Token, desktop, 0, 0, cancellationToken);
        var forPhone = await client.PullAsync(group.Id, group.Token, phone, 0, 0, cancellationToken);
        var later = await client.PullAsync(group.Id, group.Token, desktop, forDesktop.Cursor, 0, cancellationToken);

        Assert.Equal([Payload, [1, 2, 3]], forDesktop.Payloads);
        Assert.Equal([[4, 5, 6]], forPhone.Payloads);
        Assert.Equal(forDesktop.Cursor, forPhone.Cursor);
        Assert.False(forDesktop.HasMore);
        Assert.Empty(later.Payloads);
        Assert.Equal(forDesktop.Cursor, later.Cursor);
    }

    [Fact]
    public async Task Pull_InPages_ReachesTheEnd()
    {
        await using var server = await LocalServer.StartAsync(("PageSize", "2"));
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);

        await client.PushAsync(group.Id, group.Token, SyncCrypto.NewId(), [[1], [2], [3], [4], [5]], cancellationToken);

        var received = new List<byte[]>();
        var reader = SyncCrypto.NewId();
        long cursor = 0;
        SyncPage page;
        do
        {
            page = await client.PullAsync(group.Id, group.Token, reader, cursor, 0, cancellationToken);
            received.AddRange(page.Payloads);
            cursor = page.Cursor;
        }
        while (page.HasMore);

        Assert.Equal([[1], [2], [3], [4], [5]], received);
    }

    [Fact]
    public async Task Pull_WithAWait_ReturnsAsSoonAsSomethingArrives()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var watch = Stopwatch.StartNew();

        var pull = client.PullAsync(group.Id, group.Token, SyncCrypto.NewId(), 0, 20, cancellationToken);
        await Task.Delay(300, cancellationToken);
        Assert.False(pull.IsCompleted);

        await client.PushAsync(group.Id, group.Token, SyncCrypto.NewId(), [Payload], cancellationToken);
        var page = await pull;

        Assert.Equal([Payload], page.Payloads);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"La requête a mis {watch.Elapsed}.");
    }

    [Fact]
    public async Task Pull_WithAWait_GivesUpQuietly()
    {
        await using var server = await LocalServer.StartAsync(("MaxWaitSeconds", "1"));
        var client = server.CreateClient();
        var group = await TestAccount.CreateAsync(client);

        var page = await client.PullAsync(group.Id, group.Token, SyncCrypto.NewId(), 0, 25, TestContext.Current.CancellationToken);

        Assert.Empty(page.Payloads);
        Assert.Equal(0, page.Cursor);
    }

    [Fact]
    public async Task EveryGroupCall_NeedsItsOwnToken()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var other = await TestAccount.CreateAsync(client);
        var device = SyncCrypto.NewId();
        var codeHash = InviteCode.Hash("K7PM2XQ9");

        await client.PushAsync(group.Id, group.Token, device, [Payload], cancellationToken);

        await AssertRefusedAsync(() => client.PushAsync(group.Id, other.Token, device, [Payload], cancellationToken));
        await AssertRefusedAsync(() => client.PullAsync(group.Id, other.Token, device, 0, 0, cancellationToken));
        await AssertRefusedAsync(() => client.PullAsync(group.Id, "n'importe quoi", device, 0, 0, cancellationToken));
        await AssertRefusedAsync(() => client.PullAsync(SyncCrypto.NewId(), group.Token, device, 0, 0, cancellationToken));
        await AssertRefusedAsync(() => client.CreateInviteAsync(group.Id, other.Token, codeHash, [1, 2, 3], cancellationToken));
        await AssertRefusedAsync(() => client.WaitForGuestAsync(group.Id, other.Token, codeHash, 0, cancellationToken));
        await AssertRefusedAsync(() => client.AnswerInviteAsync(group.Id, other.Token, codeHash, [1, 2, 3], cancellationToken));

        using var anonymous = await server.CreateHttpClient().GetAsync(
            new Uri($"v1/groups/{group.Id}/changes", UriKind.Relative), cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        Assert.Empty((await client.PullAsync(other.Id, other.Token, device, 0, 0, cancellationToken)).Payloads);
    }

    [Fact]
    public async Task Push_RefusesWhatIsTooBig()
    {
        await using var server = await LocalServer.StartAsync(("MaxPayloadBytes", "16"), ("MaxBatch", "2"));
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var device = SyncCrypto.NewId();

        await client.PushAsync(group.Id, group.Token, device, [new byte[16], [1]], cancellationToken);

        await Assert.ThrowsAsync<SyncServerException>(
            () => client.PushAsync(group.Id, group.Token, device, [new byte[17]], cancellationToken));
        await Assert.ThrowsAsync<SyncServerException>(
            () => client.PushAsync(group.Id, group.Token, device, [[1], [2], [3]], cancellationToken));
        await Assert.ThrowsAsync<SyncServerException>(
            () => client.PushAsync(group.Id, group.Token, "appareil", [[1]], cancellationToken));

        Assert.Equal(2, (await client.PullAsync(group.Id, group.Token, SyncCrypto.NewId(), 0, 0, cancellationToken)).Payloads.Count);
    }

    [Fact]
    public async Task Push_WhenTheGroupIsFull_IsRefusedAndKeepsTheRest()
    {
        await using var server = await LocalServer.StartAsync(("MaxGroupBytes", "20"));
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var other = await TestAccount.CreateAsync(client);
        var device = SyncCrypto.NewId();
        await client.PushAsync(group.Id, group.Token, device, [new byte[8], new byte[8]], cancellationToken);

        var full = await Assert.ThrowsAsync<SyncServerException>(
            () => client.PushAsync(group.Id, group.Token, device, [new byte[4], [1]], cancellationToken));
        await client.PushAsync(group.Id, group.Token, device, [new byte[4]], cancellationToken);
        await client.PushAsync(other.Id, other.Token, device, [new byte[20]], cancellationToken);

        Assert.Equal(SyncFailure.Full, full.Failure);
        Assert.Equal(3, (await client.PullAsync(group.Id, group.Token, SyncCrypto.NewId(), 0, 0, cancellationToken)).Payloads.Count);
    }

    [Fact]
    public async Task TwoDevices_ExchangeTheirDuelsWithoutTheServerReadingThem()
    {
        using var computer = new SyncDevice(1);
        using var phone = new SyncDevice(2);
        await using var server = await LocalServer.StartAsync(("PageSize", "50"));
        var cancellationToken = TestContext.Current.CancellationToken;
        await computer.UseCatalogAsync();
        await phone.UseCatalogAsync();
        await phone.JoinAsync(computer);
        await computer.PlayAsync(40);
        await phone.PlayAsync(25);

        var client = server.CreateClient();
        var key = SyncCrypto.NewKey();
        var token = SyncCrypto.AccessToken(key);
        var groupId = SyncCrypto.NewId();
        await client.CreateGroupAsync(groupId, SyncCrypto.AccessHash(token), cancellationToken);
        await SendAsync(computer, "11111111111111111111111111111111");
        await ReceiveAsync(phone, "22222222222222222222222222222222");
        await SendAsync(phone, "22222222222222222222222222222222");
        await ReceiveAsync(computer, "11111111111111111111111111111111");

        Assert.Equal(65, (await computer.ReadDuelsAsync()).Count);
        Assert.Equal(await phone.ReadEverythingAsync(), await computer.ReadEverythingAsync());
        await computer.AssertScoresFollowEveryDuelAsync();

        var stored = await server.ReadStoredBytesAsync();
        Assert.Contains(groupId, stored, StringComparison.Ordinal);
        Assert.DoesNotContain("\"entity\"", stored, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("position", stored, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(token, stored, StringComparison.Ordinal);
        Assert.DoesNotContain(await computer.GetSyncIdAsync(), stored, StringComparison.Ordinal);

        async Task SendAsync(SyncDevice device, string deviceId)
        {
            var payloads = (await device.Store.ReadAllAsync(cancellationToken))
                .Select(record => SyncCrypto.Encrypt(SyncCrypto.DataKey(key), record.ToJson(), Encoding.UTF8.GetBytes(groupId)));
            foreach (var batch in payloads.Chunk(200))
            {
                await client.PushAsync(groupId, token, deviceId, batch, cancellationToken);
            }
        }

        async Task ReceiveAsync(SyncDevice device, string deviceId)
        {
            var records = new List<SyncRecord>();
            SyncPage page = new([], 0, true);
            while (page.HasMore)
            {
                page = await client.PullAsync(groupId, token, deviceId, page.Cursor, 0, cancellationToken);
                records.AddRange(page.Payloads.Select(payload =>
                    SyncRecord.FromJson(SyncCrypto.Decrypt(SyncCrypto.DataKey(key), payload, Encoding.UTF8.GetBytes(groupId)))!));
            }

            Assert.Empty((await device.Store.MergeAsync(records, cancellationToken)).Deferred);
        }
    }

    [Fact]
    public async Task CreateGroup_RefusesBadIdentifiers()
    {
        await using var server = await LocalServer.StartAsync();
        var http = server.CreateHttpClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var good = TestAccount.New();

        using var badId = await http.PostAsJsonAsync(
            new Uri("v1/groups", UriKind.Relative), new { groupId = "court", accessHash = good.Hash }, cancellationToken);
        using var badHash = await http.PostAsJsonAsync(
            new Uri("v1/groups", UriKind.Relative), new { groupId = good.Id, accessHash = "court" }, cancellationToken);
        using var empty = await http.PostAsJsonAsync(new Uri("v1/groups", UriKind.Relative), new { }, cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, badId.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badHash.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task Invite_PassesBothKeysAndTheAnswerOnce()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var codeHash = InviteCode.Hash("K7PM2XQ9");
        byte[] hostKey = [1, 1, 1];
        byte[] guestKey = [2, 2, 2];
        byte[] answer = [3, 3, 3];

        var lifetime = await client.CreateInviteAsync(group.Id, group.Token, codeHash, hostKey, cancellationToken);
        Assert.Equal(TimeSpan.FromMinutes(15), lifetime);
        Assert.Null(await client.WaitForGuestAsync(group.Id, group.Token, codeHash, 0, cancellationToken));

        var waiting = client.WaitForGuestAsync(group.Id, group.Token, codeHash, 20, cancellationToken);
        Assert.Equal(hostKey, await client.JoinInviteAsync(codeHash, guestKey, cancellationToken));
        Assert.Equal(guestKey, await waiting);

        Assert.Null(await client.JoinInviteAsync(codeHash, [9, 9, 9], cancellationToken));
        Assert.Null(await client.WaitForAnswerAsync(codeHash, 0, cancellationToken));

        var waitingAnswer = client.WaitForAnswerAsync(codeHash, 20, cancellationToken);
        await client.AnswerInviteAsync(group.Id, group.Token, codeHash, answer, cancellationToken);
        Assert.Equal(answer, await waitingAnswer);

        var gone = await Assert.ThrowsAsync<SyncServerException>(() => client.WaitForAnswerAsync(codeHash, 0, cancellationToken));
        Assert.Equal(SyncFailure.NotFound, gone.Failure);
    }

    [Fact]
    public async Task Invite_UnknownOrExpired_IsNotFound()
    {
        await using var server = await LocalServer.StartAsync(("InviteMinutes", "0"));
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var expired = InviteCode.Hash("K7PM2XQ9");

        Assert.Null(await client.JoinInviteAsync(InviteCode.Hash("AAAAAAAA"), [1, 2, 3], cancellationToken));

        var refused = await Assert.ThrowsAsync<SyncServerException>(
            () => client.CreateInviteAsync(group.Id, group.Token, expired, [1, 2, 3], cancellationToken));
        Assert.Equal(SyncFailure.Conflict, refused.Failure);
        Assert.Null(await client.JoinInviteAsync(expired, [1, 2, 3], cancellationToken));
    }

    [Fact]
    public async Task Invite_OnceExpired_LeavesTheServerByItself()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var valid = InviteCode.Hash("K7PM2XQ9");
        var expired = InviteCode.Hash("AAAAAAAA");
        await client.CreateInviteAsync(group.Id, group.Token, valid, [1, 2, 3], cancellationToken);
        await server.StopAsync();
        await server.RestartAsync(("InviteMinutes", "0"), ("InviteCleanupSeconds", "2"));
        await Assert.ThrowsAsync<SyncServerException>(
            () => client.CreateInviteAsync(group.Id, group.Token, expired, [1, 2, 3], cancellationToken));
        Assert.Equal(2, (await server.ReadInvitesAsync()).Count);

        var watch = Stopwatch.StartNew();
        while ((await server.ReadInvitesAsync()).Count > 1 && watch.Elapsed < TimeSpan.FromSeconds(15))
        {
            await Task.Delay(100, cancellationToken);
        }

        Assert.Equal([valid], await server.ReadInvitesAsync());
    }

    [Fact]
    public async Task Invite_AnswerBeforeAGuest_IsRefused()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        var codeHash = InviteCode.Hash("K7PM2XQ9");
        await client.CreateInviteAsync(group.Id, group.Token, codeHash, [1, 2, 3], cancellationToken);

        var refused = await Assert.ThrowsAsync<SyncServerException>(
            () => client.AnswerInviteAsync(group.Id, group.Token, codeHash, [1, 2, 3], cancellationToken));

        Assert.Equal(SyncFailure.NotFound, refused.Failure);
    }

    [Fact]
    public async Task Join_TooOften_IsSlowedDown()
    {
        await using var server = await LocalServer.StartAsync(("JoinsPerMinute", "3"));
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Null(await client.JoinInviteAsync(InviteCode.Hash(InviteCode.Generate()), [1, 2, 3], cancellationToken));
        }

        var slowed = await Assert.ThrowsAsync<SyncServerException>(
            () => client.JoinInviteAsync(InviteCode.Hash(InviteCode.Generate()), [1, 2, 3], cancellationToken));

        Assert.Equal(SyncFailure.Busy, slowed.Failure);
    }

    [Fact]
    public async Task DeleteGroup_RemovesItsChanges()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var http = server.CreateHttpClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        await client.PushAsync(group.Id, group.Token, SyncCrypto.NewId(), [Payload], cancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Delete, new Uri($"v1/groups/{group.Id}", UriKind.Relative));
        request.Headers.Authorization = new("Bearer", group.Token);
        using var response = await http.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await AssertRefusedAsync(() => client.PullAsync(group.Id, group.Token, SyncCrypto.NewId(), 0, 0, cancellationToken));
    }

    [Fact]
    public async Task Changes_SurviveARestart()
    {
        await using var server = await LocalServer.StartAsync();
        var client = server.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var group = await TestAccount.CreateAsync(client);
        await client.PushAsync(group.Id, group.Token, SyncCrypto.NewId(), [Payload], cancellationToken);

        await server.StopAsync();
        var offline = await Assert.ThrowsAsync<SyncServerException>(
            () => client.PullAsync(group.Id, group.Token, SyncCrypto.NewId(), 0, 0, cancellationToken));
        await server.RestartAsync();

        Assert.Equal(SyncFailure.Offline, offline.Failure);
        Assert.Equal([Payload], (await client.PullAsync(group.Id, group.Token, SyncCrypto.NewId(), 0, 0, cancellationToken)).Payloads);
    }

    [Theory]
    [InlineData("https://mooltymovie.example.org", "https://mooltymovie.example.org/")]
    [InlineData("https://example.org/mooltymovie", "https://example.org/mooltymovie/")]
    [InlineData(" http://localhost:5081 ", "http://localhost:5081/")]
    [InlineData("http://127.0.0.1:5081/", "http://127.0.0.1:5081/")]
    public void ParseAddress_AcceptsHttpsAndLocalHttp(string input, string expected) =>
        Assert.Equal(expected, HttpSyncServer.ParseAddress(input)?.AbsoluteUri);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("mooltymovie")]
    [InlineData("http://example.org")]
    [InlineData("ftp://example.org")]
    public void ParseAddress_RefusesTheRest(string? input) =>
        Assert.Null(HttpSyncServer.ParseAddress(input));

    private static async Task AssertRefusedAsync(Func<Task> call)
    {
        var exception = await Assert.ThrowsAsync<SyncServerException>(call);
        Assert.Equal(SyncFailure.Refused, exception.Failure);
    }
}

internal sealed record TestAccount(string Id, string Token, string Hash)
{
    public static TestAccount New()
    {
        var token = SyncCrypto.AccessToken(SyncCrypto.NewKey());
        return new TestAccount(SyncCrypto.NewId(), token, SyncCrypto.AccessHash(token));
    }

    public static async Task<TestAccount> CreateAsync(ISyncServer server)
    {
        var account = New();
        await server.CreateGroupAsync(account.Id, account.Hash, TestContext.Current.CancellationToken);
        return account;
    }
}
