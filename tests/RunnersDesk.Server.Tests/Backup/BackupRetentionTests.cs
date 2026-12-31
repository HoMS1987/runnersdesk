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
    public void Expired_DropsWhatIsTooOldButNothingWithoutARecentDay()
    {
        Expired(new(2, 500), At("2026-05-31T08:00"), At("2026-05-29T08:00"), At("2026-05-28T23:59"))
            .Should().Equal("2026-05-28T23:59");
        Expired(new(2, 500), At("2026-01-02T08:00"), At("2026-01-01T08:00")).Should().BeEmpty();
    }

    // The computer starts with a wrong date, or was away for a year. Which of the two it was, only a second day shows.
    [Fact]
    public void Expired_AfterALongGap_WaitsForASecondDay()
    {
        BackupFile[] before = [At("2025-05-02T08:00"), At("2025-05-01T08:00")];
        Expired(new(30, 500), [At("2026-05-31T08:00"), .. before]).Should().BeEmpty();
        Expired(new(30, 500), [At("2026-05-31T08:00"), At("2026-05-30T08:00"), .. before]).Should().Equal("2025-05-02T08:00", "2025-05-01T08:00");
    }

    [Fact]
    public void Expired_ClockWasAheadForTwoDays_KeepsTheRealOnes() =>
        Expired(new(30, 500), At("2031-01-02T08:00"), At("2031-01-01T08:00"), At("2026-05-31T08:00"), At("2026-05-30T08:00")).Should().BeEmpty();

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
        IConfigurationRoot configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [BackupSettings.KeepDaysKey] = value,
            [BackupSettings.MaxMegabytesKey] = "200",
        }).Build();
        List<string> invalid = new();

        BackupSettings.Read(configuration, invalid.Add).Should().Be(new BackupSettings(30, 200));

        invalid.Should().Equal(BackupSettings.KeepDaysKey);
    }

    // Somebody who wants to keep everything writes a large number. It must neither stop the backups, because the date
    // falls out of the calendar, nor count as unusable, because the default would then delete what should stay.
    [Theory]
    [InlineData("9999999")]
    [InlineData("99999999999")]
    public void Read_VeryLargeValue_KeepsAsMuchAsPossible(string value)
    {
        IConfigurationRoot configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [BackupSettings.KeepDaysKey] = value,
            [BackupSettings.MaxMegabytesKey] = value,
        }).Build();
        List<string> invalid = new();

        BackupSettings settings = BackupSettings.Read(configuration, invalid.Add);

        Expired(settings, At("2026-05-31T08:00"), At("2020-05-31T08:00")).Should().BeEmpty();
        invalid.Should().BeEmpty();
    }
}
