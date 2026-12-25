using RunnersDesk.Server.Encryption;

namespace RunnersDesk.Server.Tests.Encryption;

/// <summary>The printed recovery key and the secret of an invitation link (ADR 0036).</summary>
public sealed class RecoveryKeyTests
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    [Fact]
    public void ToString_NewKey_HasEightGroupsAndCheckCharacter() =>
        RecoveryKey.Create().ToString().Should().MatchRegex($"^([{Alphabet}]{{4}}-){{8}}[{Alphabet}]$");

    [Fact]
    public void Create_Twice_GivesDifferentKeys() =>
        RecoveryKey.Create().ToString().Should().NotBe(RecoveryKey.Create().ToString());

    [Fact]
    public void TryParse_PrintedKey_ReturnsSameBytes()
    {
        RecoveryKey key = RecoveryKey.Create();

        RecoveryKey.TryParse(key.ToString())!.Bytes.ToArray().Should().Equal(key.Bytes.ToArray());
    }

    // The first group holds the digits people mix up: 0 and 1.
    [Fact]
    public void TryParse_TypedCarelessly_ReturnsSameKey()
    {
        string printed = WithCheck("0011" + "ABCDEFGHJKMNPQRSTVWXYZ234567");
        string typed = " oOiL " + printed[4..].Replace("-", " ", StringComparison.Ordinal).ToLowerInvariant();

        RecoveryKey.TryParse(typed)!.ToString().Should().Be(printed);
    }

    [Fact]
    public void TryParse_AnySingleWrongCharacter_ReturnsNull()
    {
        string text = RecoveryKey.Create().ToString().Replace("-", "", StringComparison.Ordinal);

        for (int i = 0; i < text.Length; i++)
        {
            foreach (char c in Alphabet.Where(c => c != text[i]))
            {
                RecoveryKey.TryParse(text[..i] + c + text[(i + 1)..]).Should().BeNull($"position {i} became {c}");
            }
        }
    }

    [Fact]
    public void TryParse_AnyTwoNeighboursSwapped_ReturnsNull()
    {
        string text = WithCheck(Alphabet).Replace("-", "", StringComparison.Ordinal);
        int swaps = 0;

        for (int i = 0; i < text.Length - 1; i++)
        {
            if (text[i] == text[i + 1])
            {
                continue;
            }

            swaps++;
            RecoveryKey.TryParse(text[..i] + text[i + 1] + text[i] + text[(i + 2)..]).Should().BeNull($"position {i}");
        }

        swaps.Should().BeGreaterThanOrEqualTo(31);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0000-0000-0000-0000-0000-0000-0000-0000")]
    [InlineData("0000-0000-0000-0000-0000-0000-0000-0000-00")]
    [InlineData("0000-0000-0000-0000-0000-0000-0000-000U-0")]
    public void TryParse_WrongLengthOrCharacter_ReturnsNull(string? text) =>
        RecoveryKey.TryParse(text).Should().BeNull();

    [Fact]
    public void Invitation_LinkText_ReturnsSameBytesAndNeedsNoEscaping()
    {
        InvitationSecret secret = InvitationSecret.Create();

        secret.Bytes.Length.Should().Be(32);
        secret.ToString().Should().MatchRegex("^[A-Za-z0-9_-]{43}$");
        InvitationSecret.TryParse(secret.ToString())!.Bytes.ToArray().Should().Equal(secret.Bytes.ToArray());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AAAA")]
    [InlineData("!!!")]
    public void Invitation_DamagedLink_ReturnsNull(string? text) => InvitationSecret.TryParse(text).Should().BeNull();

    /// <summary>Finds the check character by trying all of them, without repeating the calculation here.</summary>
    private static string WithCheck(string characters) =>
        Alphabet.Select(c => RecoveryKey.TryParse(characters + c)).Single(k => k is not null)!.ToString();
}
