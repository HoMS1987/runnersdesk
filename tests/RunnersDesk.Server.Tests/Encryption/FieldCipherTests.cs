using System.Security.Cryptography;
using RunnersDesk.Server.Encryption;

namespace RunnersDesk.Server.Tests.Encryption;

/// <summary>Encryption of single values (ADR 0036). All names are invented.</summary>
public sealed class FieldCipherTests
{
    private static readonly FieldAddress Address =
        new(Guid.Parse("11111111-1111-7111-8111-111111111111"), "People", "Name", Guid.Parse("22222222-2222-7222-8222-222222222222"));

    [Theory]
    [InlineData("Łucja Müller-Süß")]
    [InlineData("🏃")]
    [InlineData("")]
    public void Decrypt_SamePlace_ReturnsText(string text)
    {
        using var key = DataKey.Create();

        FieldCipher.Decrypt(key, Address, FieldCipher.Encrypt(key, Address, text)).Should().Be(text);
    }

    // Made with Node.js, see KeyEnvelopesTests. Stored values must open after every change.
    [Fact]
    public void Decrypt_ValueFromAnotherImplementation_ReturnsText()
    {
        using var key = new DataKey(7, Enumerable.Range(0, DataKey.Size).Select(i => (byte)i).ToArray());
        const string stored =
            "0100000007606162636465666768696a6b2f5aee36d121ba186003888608eafac689e13079072d";

        FieldCipher.Decrypt(key, Address, Convert.FromHexString(stored)).Should().Be("Łucja");
    }

    // Somebody can sign out on one browser while a request of another one still encrypts. The value may be refused then, but
    // never be written with the zeros a wiped key leaves behind.
    [Fact]
    public async Task Encrypt_WhileTheKeyIsWiped_NeverUsesAnotherKey()
    {
        var bytes = Enumerable.Range(1, DataKey.Size).Select(i => (byte)i).ToArray();
        using var reference = new DataKey(1, bytes);
        for (var i = 0; i < 3000; i++)
        {
            var key = new DataKey(1, bytes);
            // Wiped only once the encrypting is in full swing, so that every round compares something on any computer.
            using var running = new ManualResetEventSlim();
            var wiping = Task.Run(() =>
            {
                running.Wait();
                key.Dispose();
            }, TestContext.Current.CancellationToken);
            try
            {
                while (true)
                {
                    FieldCipher.Decrypt(reference, Address, FieldCipher.Encrypt(key, Address, "Muster")).Should().Be("Muster");
                    running.Set();
                }
            }
            catch (ObjectDisposedException)
            {
                // Signed out.
            }

            await wiping;
        }
    }

    [Fact]
    public void Encrypt_SameTextTwice_GivesDifferentBytes()
    {
        using var key = DataKey.Create();

        var first = FieldCipher.Encrypt(key, Address, "Muster");
        var second = FieldCipher.Encrypt(key, Address, "Muster");

        // Nonce and ciphertext separately: a fixed nonce would be a serious flaw and must not hide behind the tag.
        first[5..17].Should().NotEqual(second[5..17]);
        first[17..^16].Should().NotEqual(second[17..^16]);
    }

    [Theory]
    [InlineData("club")]
    [InlineData("table")]
    [InlineData("column")]
    [InlineData("row")]
    [InlineData("boundary")]
    public void Decrypt_ValueFromAnotherPlace_Throws(string changed)
    {
        using var key = DataKey.Create();
        var stored = FieldCipher.Encrypt(key, Address, "Muster");
        var other = changed switch
        {
            "club" => Address with { ClubId = Guid.NewGuid() },
            "table" => Address with { Table = "Teams" },
            "column" => Address with { Column = "Email" },
            "row" => Address with { RowId = Guid.NewGuid() },
            _ => Address with { Table = "PeopleN", Column = "ame" },
        };

        var act = () => FieldCipher.Decrypt(key, other, stored);

        act.Should().Throw<CryptographicException>();
    }

    // Every byte counts: version, key number, nonce, ciphertext and tag.
    [Fact]
    public void Decrypt_AnyByteChanged_Throws()
    {
        using var key = DataKey.Create();
        var stored = FieldCipher.Encrypt(key, Address, "Muster");

        for (var i = 0; i < stored.Length; i++)
        {
            var damaged = stored.ToArray();
            damaged[i] ^= 1;
            var act = () => FieldCipher.Decrypt(key, Address, damaged);
            act.Should().Throw<CryptographicException>($"byte {i} was changed");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void Decrypt_TooShort_Throws(int length)
    {
        using var key = DataKey.Create();
        var act = () => FieldCipher.Decrypt(key, Address, new byte[length]);

        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Decrypt_OtherKeyWithSameNumber_Throws()
    {
        using var key = DataKey.Create();
        using var other = DataKey.Create();
        var stored = FieldCipher.Encrypt(key, Address, "Muster");
        var act = () => FieldCipher.Decrypt(other, Address, stored);

        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Decrypt_ValueOfOlderKey_NamesTheMissingKey()
    {
        using var old = DataKey.Create(1);
        using var current = DataKey.Create(2);
        var stored = FieldCipher.Encrypt(old, Address, "Muster");
        var act = () => FieldCipher.Decrypt(current, Address, stored);

        act.Should().Throw<CryptographicException>().WithMessage("*data key 1*key 2*");
    }

    [Fact]
    public void Encrypt_BrokenCharacter_ThrowsInsteadOfChangingTheName()
    {
        using var key = DataKey.Create();
        var act = () => FieldCipher.Encrypt(key, Address, "A\ud800");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Encrypt_DisposedKey_Throws()
    {
        var key = DataKey.Create();
        key.Dispose();
        var act = () => FieldCipher.Encrypt(key, Address, "Muster");

        act.Should().Throw<ObjectDisposedException>();
    }
}
