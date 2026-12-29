using System.Text;
using MooltyMovie.Core.Sync;

namespace MooltyMovie.Tests.Sync;

public sealed class SyncCryptoTests
{
    private static readonly byte[] Group = Encoding.UTF8.GetBytes("groupe");

    [Fact]
    public void Encrypt_ThenDecrypt_GivesTheSameBytes()
    {
        var key = SyncCrypto.NewKey();
        var plaintext = Encoding.UTF8.GetBytes("{\"entity\":\"duel\"}");

        var payload = SyncCrypto.Encrypt(key, plaintext, Group);

        Assert.Equal(plaintext, SyncCrypto.Decrypt(key, payload, Group));
        Assert.DoesNotContain("duel", Encoding.Latin1.GetString(payload), StringComparison.Ordinal);
    }

    [Fact]
    public void Encrypt_Twice_GivesDifferentPayloads()
    {
        var key = SyncCrypto.NewKey();
        var plaintext = Encoding.UTF8.GetBytes("abc");

        Assert.NotEqual(SyncCrypto.Encrypt(key, plaintext, Group), SyncCrypto.Encrypt(key, plaintext, Group));
    }

    [Fact]
    public void Decrypt_WithAnotherKeyOrGroup_GivesNothing()
    {
        var key = SyncCrypto.NewKey();
        var payload = SyncCrypto.Encrypt(key, Encoding.UTF8.GetBytes("abc"), Group);

        Assert.Null(SyncCrypto.Decrypt(SyncCrypto.NewKey(), payload, Group));
        Assert.Null(SyncCrypto.Decrypt(key, payload, Encoding.UTF8.GetBytes("autre")));
    }

    [Fact]
    public void Decrypt_OfADamagedPayload_GivesNothing()
    {
        var key = SyncCrypto.NewKey();
        var payload = SyncCrypto.Encrypt(key, Encoding.UTF8.GetBytes("abc"), Group);

        var flipped = (byte[])payload.Clone();
        flipped[^1] ^= 1;
        var unknownVersion = (byte[])payload.Clone();
        unknownVersion[0] = 9;

        Assert.Null(SyncCrypto.Decrypt(key, flipped, Group));
        Assert.Null(SyncCrypto.Decrypt(key, unknownVersion, Group));
        Assert.Null(SyncCrypto.Decrypt(key, payload.AsSpan(0, 10), Group));
        Assert.Null(SyncCrypto.Decrypt([1, 2, 3], payload, Group));
    }

    [Fact]
    public void AccessToken_IsStableAndDoesNotRevealTheDataKey()
    {
        var key = SyncCrypto.NewKey();

        var token = SyncCrypto.AccessToken(key);

        Assert.Equal(token, SyncCrypto.AccessToken(key));
        Assert.NotEqual(token, SyncCrypto.AccessToken(SyncCrypto.NewKey()));
        Assert.NotEqual(Convert.ToBase64String(SyncCrypto.DataKey(key)), Convert.ToBase64String(key));
        Assert.Equal(43, SyncCrypto.AccessHash(token).Length);
        Assert.NotEqual(token, SyncCrypto.AccessHash(token));
    }

    [Fact]
    public void NewId_Is32LowercaseHexCharacters()
    {
        var id = SyncCrypto.NewId();

        Assert.Equal(32, id.Length);
        Assert.All(id, character => Assert.True("0123456789abcdef".Contains(character, StringComparison.Ordinal)));
        Assert.NotEqual(id, SyncCrypto.NewId());
    }

    [Fact]
    public void InviteCode_Generate_UsesOnlyUnambiguousCharacters()
    {
        for (var index = 0; index < 200; index++)
        {
            var code = InviteCode.Generate();

            Assert.Equal(InviteCode.Length, code.Length);
            Assert.All(code, character => Assert.True(InviteCode.Alphabet.Contains(character, StringComparison.Ordinal)));
        }

        Assert.DoesNotContain('0', InviteCode.Alphabet);
        Assert.DoesNotContain('O', InviteCode.Alphabet);
        Assert.DoesNotContain('1', InviteCode.Alphabet);
        Assert.DoesNotContain('I', InviteCode.Alphabet);
        Assert.DoesNotContain('L', InviteCode.Alphabet);
    }

    [Theory]
    [InlineData("ABCD-EFGH", "ABCDEFGH")]
    [InlineData("abcd efgh", "ABCDEFGH")]
    [InlineData("  ab cd-ef.gh ", "ABCDEFGH")]
    [InlineData("K7PM2XQ9", "K7PM2XQ9")]
    public void InviteCode_Normalize_AcceptsWhatSomeoneTypes(string input, string expected) =>
        Assert.Equal(expected, InviteCode.Normalize(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCD-EFG")]
    [InlineData("ABCD-EFGHJ")]
    [InlineData("ABCD-EFG0")]
    [InlineData("ABCD-EFGO")]
    [InlineData("ABCD-EFG!")]
    public void InviteCode_Normalize_RefusesTheRest(string? input) =>
        Assert.Null(InviteCode.Normalize(input));

    [Fact]
    public void InviteCode_Format_CutsInTwoGroups() =>
        Assert.Equal("K7PM-2XQ9", InviteCode.Format("K7PM2XQ9"));

    [Fact]
    public void InviteCode_Hash_HidesTheCode()
    {
        var hash = InviteCode.Hash("K7PM2XQ9");

        Assert.Equal(43, hash.Length);
        Assert.Equal(hash, InviteCode.Hash("K7PM2XQ9"));
        Assert.NotEqual(hash, InviteCode.Hash("K7PM2XQ8"));
        Assert.DoesNotContain("K7PM", hash, StringComparison.Ordinal);
    }

    [Fact]
    public void InviteExchange_BothSidesFindTheSameKey()
    {
        using var host = new InviteExchange();
        using var guest = new InviteExchange();

        var hostKey = host.DeriveKey(guest.PublicKey, "K7PM2XQ9");
        var guestKey = guest.DeriveKey(host.PublicKey, "K7PM2XQ9");

        Assert.NotNull(hostKey);
        Assert.Equal(hostKey, guestKey);
        Assert.Equal(SyncCrypto.KeySize, hostKey.Length);
    }

    [Fact]
    public void InviteExchange_AnotherCodeOrAnotherPartyGivesAnotherKey()
    {
        using var host = new InviteExchange();
        using var guest = new InviteExchange();
        using var stranger = new InviteExchange();

        var key = host.DeriveKey(guest.PublicKey, "K7PM2XQ9");

        Assert.NotEqual(key, guest.DeriveKey(host.PublicKey, "K7PM2XQ8"));
        Assert.NotEqual(key, stranger.DeriveKey(host.PublicKey, "K7PM2XQ9"));
        Assert.Null(host.DeriveKey([1, 2, 3], "K7PM2XQ9"));
    }
}
