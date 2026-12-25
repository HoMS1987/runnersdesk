using System.Buffers.Binary;
using System.Security.Cryptography;
using RunnersDesk.Server.Encryption;

namespace RunnersDesk.Server.Tests.Encryption;

/// <summary>Wrapping the data key for passwords, the recovery key and invitations (ADR 0036).</summary>
public sealed class KeyEnvelopesTests : IDisposable
{
    // Cheap on purpose, so the tests stay fast. One test below uses the real cost.
    private static readonly PasswordCost Cheap = new(64, 1, 1);

    private static readonly EnvelopeOwner Owner =
        new(Guid.Parse("11111111-1111-7111-8111-111111111111"), Guid.Parse("33333333-3333-7333-8333-333333333333"));

    private readonly PasswordKeyDerivation _passwords = new();
    private readonly DataKey _key = DataKey.Create(7);
    private readonly KeyEnvelopes _envelopes;

    public KeyEnvelopesTests() => _envelopes = new KeyEnvelopes(_passwords);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _key.Dispose();
        _passwords.Dispose();
    }

    [Fact]
    public async Task Open_RightPassword_ReturnsKeyAndNumber()
    {
        byte[] envelope = await _envelopes.SealAsync(_key, Owner, "fünf blaue Schuhe", PasswordCost.Default, Token);

        using DataKey? opened = await _envelopes.OpenAsync(envelope, Owner, "fünf blaue Schuhe", Token);

        opened!.CopyBytes().Should().Equal(_key.CopyBytes());
        opened.Number.Should().Be(7);
    }

    [Theory]
    [InlineData("fünf blaue schuhe")]
    [InlineData("fünf blaue Schuhe ")]
    [InlineData("")]
    public async Task Open_WrongPassword_ReturnsNull(string password)
    {
        byte[] envelope = await _envelopes.SealAsync(_key, Owner, "fünf blaue Schuhe", Cheap, Token);

        (await _envelopes.OpenAsync(envelope, Owner, password, Token)).Should().BeNull();
    }

    [Fact]
    public async Task Open_UmlautTypedAsTwoCharacters_ReturnsKey()
    {
        byte[] envelope = await _envelopes.SealAsync(_key, Owner, "f\u00fcnf", Cheap, Token);

        using DataKey? opened = await _envelopes.OpenAsync(envelope, Owner, "fu\u0308nf", Token);

        opened.Should().NotBeNull();
    }

    [Fact]
    public async Task Seal_NewPassword_KeepsTheDataReadable()
    {
        FieldAddress address = new(Owner.ClubId, "People", "Name", Guid.NewGuid());
        byte[] stored = FieldCipher.Encrypt(_key, address, "Muster");
        byte[] old = await _envelopes.SealAsync(_key, Owner, "altes Passwort", Cheap, Token);

        using DataKey? opened = await _envelopes.OpenAsync(old, Owner, "altes Passwort", Token);
        byte[] renewed = await _envelopes.SealAsync(opened!, Owner, "neues Passwort", Cheap, Token);
        using DataKey? reopened = await _envelopes.OpenAsync(renewed, Owner, "neues Passwort", Token);

        FieldCipher.Decrypt(reopened!, address, stored).Should().Be("Muster");
        (await _envelopes.OpenAsync(renewed, Owner, "altes Passwort", Token)).Should().BeNull();
    }

    [Fact]
    public async Task Seal_SamePasswordTwice_UsesNewSalt()
    {
        byte[] first = await _envelopes.SealAsync(_key, Owner, "gleich", Cheap, Token);
        byte[] second = await _envelopes.SealAsync(_key, Owner, "gleich", Cheap, Token);

        first[18..34].Should().NotEqual(second[18..34]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Open_Secret_OpensOnlyItsOwnEnvelope(bool invitation)
    {
        EnvelopeSecret secret = CreateSecret(invitation);
        byte[] envelope = KeyEnvelopes.Seal(_key, Owner, secret);

        using DataKey? opened = KeyEnvelopes.Open(envelope, Owner, secret);

        opened!.CopyBytes().Should().Equal(_key.CopyBytes());
        opened.Number.Should().Be(7);
        KeyEnvelopes.Open(envelope, Owner, CreateSecret(invitation)).Should().BeNull();
    }

    // Otherwise someone with access to the database could move an envelope and sign in as another person.
    [Fact]
    public async Task Open_EnvelopeOfAnotherClubOrUser_ReturnsNull()
    {
        RecoveryKey secret = RecoveryKey.Create();
        byte[] recovery = KeyEnvelopes.Seal(_key, Owner, secret);
        byte[] password = await _envelopes.SealAsync(_key, Owner, "gleich", Cheap, Token);

        foreach (EnvelopeOwner other in new[] { Owner with { ClubId = Guid.NewGuid() }, Owner with { HolderId = Guid.NewGuid() } })
        {
            KeyEnvelopes.Open(recovery, other, secret).Should().BeNull();
            (await _envelopes.OpenAsync(password, other, "gleich", Token)).Should().BeNull();
        }
    }

    [Fact]
    public async Task Open_WrongKind_Throws()
    {
        byte[] recovery = KeyEnvelopes.Seal(_key, Owner, RecoveryKey.Create());
        Func<DataKey?> asInvitation = () => KeyEnvelopes.Open(recovery, Owner, InvitationSecret.Create());
        Func<Task<DataKey?>> asPassword = () => _envelopes.OpenAsync(recovery, Owner, "egal", Token);

        asInvitation.Should().Throw<CryptographicException>().WithMessage("*Invitation*");
        await asPassword.Should().ThrowAsync<CryptographicException>().WithMessage("*Password*");
    }

    [Fact]
    public void Open_AnyByteChanged_NeverOpens()
    {
        RecoveryKey secret = RecoveryKey.Create();
        byte[] envelope = KeyEnvelopes.Seal(_key, Owner, secret);

        for (int i = 0; i < envelope.Length; i++)
        {
            byte[] damaged = envelope.ToArray();
            damaged[i] ^= 1;
            DataKey? opened = null;
            try
            {
                opened = KeyEnvelopes.Open(damaged, Owner, secret);
            }
            catch (CryptographicException)
            {
                // Format errors throw, everything else returns null; both are fine here.
            }

            opened.Should().BeNull($"byte {i} was changed");
        }
    }

    // Offsets 6, 10 and 14 hold memory, passes and lanes.
    [Theory]
    [InlineData(6, int.MaxValue)]
    [InlineData(6, 0)]
    [InlineData(10, int.MaxValue)]
    [InlineData(10, 0)]
    [InlineData(14, 17)]
    [InlineData(14, -1)]
    public async Task Open_ImplausibleCost_ThrowsWithoutCalculating(int offset, int value)
    {
        byte[] envelope = await _envelopes.SealAsync(_key, Owner, "gleich", Cheap, Token);
        BinaryPrimitives.WriteInt32BigEndian(envelope.AsSpan(offset), value);
        Func<Task<DataKey?>> act = () => _envelopes.OpenAsync(envelope, Owner, "gleich", Token);

        await act.Should().ThrowAsync<CryptographicException>().WithMessage("*damaged*");
    }

    // Made with the crypto module of Node.js from the description in ADR 0036 and KeyEnvelopes. They prove that the code
    // follows the standards and that stored envelopes still open after a change. Never regenerate them to fix a test.
    [Fact]
    public async Task Open_EnvelopesFromAnotherImplementation_ReturnsKey()
    {
        const string password =
            "010100000007000100000000000300000001404142434445464748494a4b4c4d4e4f606162636465"
            + "666768696a6b40fe367aadf8f5035fc264ebdd8cb4bbe3e3a45e5aea6004542679f4f340db7264b5"
            + "7498509da064069936a75b52038f";
        const string invitation =
            "010300000007000000000000000000000000404142434445464748494a4b4c4d4e4f606162636465"
            + "666768696a6b77e660786e6f5c103baa7fe1c74de4d398ffb3e1a61116295645ae967e1f938ff86c"
            + "aafb2fc5a4282592d86775b2bb6b";
        IEnumerable<byte> expected = Enumerable.Range(0, DataKey.Size).Select(i => (byte)i);

        using DataKey? fromPassword = await _envelopes.OpenAsync(
            Convert.FromHexString(password), Owner, "fünf blaue Schuhe", Token);
        using DataKey? fromInvitation = KeyEnvelopes.Open(
            Convert.FromHexString(invitation), Owner, InvitationSecret.TryParse("gIGCg4SFhoeIiYqLjI2Oj5CRkpOUlZaXmJmam5ydnp8")!);

        fromPassword!.CopyBytes().Should().Equal(expected);
        fromInvitation!.CopyBytes().Should().Equal(expected);
        fromInvitation.Number.Should().Be(7);
    }

    [Fact]
    public async Task Derive_AllSlotsTaken_NextOneWaits()
    {
        using PasswordKeyDerivation single = new(maxConcurrent: 1);
        byte[] salt = new byte[PasswordKeyDerivation.SaltSize];
        Task<byte[]> running = single.DeriveAsync("a", salt, PasswordCost.Default, Token);
        using CancellationTokenSource stop = new();
        Task<byte[]> waiting = single.DeriveAsync("b", salt, Cheap, stop.Token);

        // The second calculation is far cheaper, so only the missing slot can keep it from finishing.
        await stop.CancelAsync();

        await FluentActions.Awaiting(() => waiting).Should().ThrowAsync<OperationCanceledException>();
        (await running).Should().HaveCount(DataKey.Size);
    }

    private static EnvelopeSecret CreateSecret(bool invitation) =>
        invitation ? InvitationSecret.Create() : RecoveryKey.Create();
}
