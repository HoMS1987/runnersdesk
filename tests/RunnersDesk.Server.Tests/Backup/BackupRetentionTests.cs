using Microsoft.Extensions.Configuration;
using RunnersDesk.Server.Backup;

namespace RunnersDesk.Server.Tests.Backup;

/// <summary>Proves which backups are deleted and that the limits in the settings cannot delete everything.</summary>
public sealed class BackupRetentionTests
{
    private const int Megabyte = 1_000_000;

    private static readonly DateOnly Today = new(2026, 5, 31);

    private static BackupFile At(string time, int megabytes = 1) =>
        new(time, DateTimeOffset.Parse($"{time}:00+02:00", System.Globalization.CultureInfo.InvariantCulture), megabytes * Megabyte);

    private static IEnumerable<string> Expired(BackupSettings settings, params BackupFile[] files) =>
        BackupRetention.Expired(files, Today, settings).Select(f => f.Name);

    [Fact]
    public void Expired_KeepsAllOfTodayAndTheLastOfEarlierDays() =>
        Expired(
            BackupSettings.Default,
            At("2026-05-30T09:00"), At("2026-05-31T08:00"), At("2026-05-29T10:00"), At("2026-05-30T18:00"), At("2026-05-31T09:00"),
            At("2026-05-29T07:00"))
            .Should().BeEquivalentTo("2026-05-30T09:00", "2026-05-29T07:00");

    [Fact]
    public void Expired_DropsWhatIsTooOldButNeverTheNewest()
    {
        Expired(new(2, 500), At("2026-05-31T08:00"), At("2026-05-29T08:00"), At("2026-05-28T23:59"))
            .Should().Equal("2026-05-28T23:59");
        Expired(new(2, 500), At("2026-01-02T08:00"), At("2026-01-01T08:00")).Should().Equal("2026-01-01T08:00");
    }

    [Fact]
    public void Expired_OverTheSizeLimit_DropsTheOldestFirst() =>
        Expired(
            new(30, 10), At("2026-05-31T08:00", 3), At("2026-05-31T07:00", 3), At("2026-05-31T06:00", 3), At("2026-05-31T05:00", 3), At("2026-05-30T05:00"))
            .Should().BeEquivalentTo("2026-05-31T05:00", "2026-05-30T05:00");

    [Fact]
    public void Expired_ThreeNewestAloneTooLarge_KeepsThem() =>
        Expired(
            new(30, 10), At("2026-05-31T08:00", 20), At("2026-05-31T07:00", 20), At("2026-05-31T06:00", 20), At("2026-05-31T05:00"))
            .Should().Equal("2026-05-31T05:00");

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("viel")]
    [InlineData("1.5")]
    public void Read_UnusableValue_UsesTheDefaultAndSaysSo(string value)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [BackupSettings.KeepDaysKey] = value,
            [BackupSettings.MaxMegabytesKey] = "200",
        }).Build();
        var invalid = new List<string>();

        BackupSettings.Read(configuration, invalid.Add).Should().Be(new BackupSettings(30, 200));

        invalid.Should().Equal(BackupSettings.KeepDaysKey);
    }
}
