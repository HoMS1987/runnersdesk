using RunnersDesk.Server.Settings;

namespace RunnersDesk.Server.Tests.Settings;

/// <summary>
/// Proves ADR 0024: an error in the file is reported, and while running the last valid values stay in effect.
/// </summary>
public sealed class ResilientTomlConfigurationProviderTests : IDisposable
{
    // Each test gets its own folder so tests can run in parallel.
    private readonly string directory = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;

    /// <summary>The settings file inside the test folder.</summary>
    private string FilePath => Path.Combine(directory, "runnersdesk.toml");

    /// <summary>Removes the test folder.</summary>
    public void Dispose() => Directory.Delete(directory, recursive: true);

    /// <summary>A provider without file watching: the tests call Load themselves to simulate a reload.</summary>
    private ResilientTomlConfigurationProvider CreateProvider() => new(FilePath);

    // Basic case: values appear under their section path.
    [Fact]
    public void Load_ReadsValuesFromFile()
    {
        File.WriteAllText(FilePath, "[server]\nport = 5090\n");
        ResilientTomlConfigurationProvider provider = CreateProvider();

        provider.Load();

        provider.TryGet("server:port", out string? port).Should().BeTrue();
        port.Should().Be("5090");
        provider.LastError.Should().BeNull();
    }

    // No file is normal on first start: defaults apply and nothing is reported.
    [Fact]
    public void Load_WithoutFile_ProvidesNoValues()
    {
        ResilientTomlConfigurationProvider provider = CreateProvider();

        provider.Load();

        provider.TryGet("server:port", out _).Should().BeFalse();
        provider.LastError.Should().BeNull();
    }

    // At startup there are no earlier values, so the error must stop the start instead of being swallowed.
    [Fact]
    public void Load_InvalidFileAtStartup_ThrowsWithFileName()
    {
        File.WriteAllText(FilePath, "[server]\nport = = 5090\n");
        ResilientTomlConfigurationProvider provider = CreateProvider();

        Action act = provider.Load;

        act.Should().Throw<InvalidDataException>().WithMessage("*runnersdesk.toml*");
    }

    // The second Load counts as a reload: the old port stays and the error is available for /api/status.
    [Fact]
    public void Reload_InvalidFile_KeepsLastValidValuesAndReportsError()
    {
        File.WriteAllText(FilePath, "[server]\nport = 5090\n");
        ResilientTomlConfigurationProvider provider = CreateProvider();
        provider.Load();

        File.WriteAllText(FilePath, "[server]\nport = = 5091\n");
        provider.Load();

        provider.TryGet("server:port", out string? port).Should().BeTrue();
        port.Should().Be("5090");
        provider.LastError.Should().NotBeNull();
        provider.LastError!.Should().Contain("runnersdesk.toml");
    }

    // The stock Tomlyn provider would empty all values here; this one must keep them.
    [Fact]
    public void Reload_DeletedFile_KeepsLastValidValues()
    {
        File.WriteAllText(FilePath, "[server]\nport = 5090\n");
        ResilientTomlConfigurationProvider provider = CreateProvider();
        provider.Load();

        File.Delete(FilePath);
        provider.Load();

        provider.TryGet("server:port", out string? port).Should().BeTrue();
        port.Should().Be("5090");
    }

    // Recovery: fixing the file applies the new values and removes the error message.
    [Fact]
    public void Reload_ValidFileAfterError_AppliesValuesAndClearsError()
    {
        File.WriteAllText(FilePath, "[server]\nport = 5090\n");
        ResilientTomlConfigurationProvider provider = CreateProvider();
        provider.Load();
        File.WriteAllText(FilePath, "port = = \n");
        provider.Load();

        File.WriteAllText(FilePath, "[server]\nport = 5092\n");
        provider.Load();

        provider.TryGet("server:port", out string? port).Should().BeTrue();
        port.Should().Be("5092");
        provider.LastError.Should().BeNull();
    }

    // The file belongs to the operator: comments, order and other values must survive a change made on the page.
    [Theory]
    [InlineData("", "[backup]\nkeep_days = 7\nmax_size_mb = 90\n")]
    [InlineData("[server]\nport = 5090", "[server]\nport = 5090\n\n[backup]\nkeep_days = 7\nmax_size_mb = 90\n")]
    [InlineData(
        "# mine\r\n[backup] # USB\r\n  keep_days=30   # a month\r\n\r\n[other]\r\nkeep_days = 1\r\nmax_size_mb = 2\r\n",
        "# mine\r\n[backup] # USB\r\nmax_size_mb = 90\r\n  keep_days=7   # a month\r\n\r\n[other]\r\nkeep_days = 1\r\nmax_size_mb = 2\r\n")]
    public void TrySave_ChangesOnlyTheGivenValues(string before, string after)
    {
        File.WriteAllText(FilePath, before);
        ResilientTomlConfigurationProvider provider = CreateProvider();
        provider.Load();

        provider.TrySave("backup", new Dictionary<string, int> { ["keep_days"] = 7, ["max_size_mb"] = 90 }).Should().BeTrue();

        File.ReadAllText(FilePath).Should().Be(after);
        provider.TryGet("backup:keep_days", out string? days).Should().BeTrue();
        days.Should().Be("7", "a change applies at once");
        Directory.GetFiles(directory).Should().ContainSingle();
    }

    [Fact]
    public void TrySave_WithoutFile_CreatesIt()
    {
        ResilientTomlConfigurationProvider provider = CreateProvider();
        provider.Load();

        provider.TrySave("backup", new Dictionary<string, int> { ["keep_days"] = 7 }).Should().BeTrue();

        File.ReadAllText(FilePath).Should().Be("[backup]\nkeep_days = 7\n");
    }

    // An error by hand, spellings the simple editing does not know, and text that only looks like the section.
    [Theory]
    [InlineData("[server]\nport = = 1\n")]
    [InlineData("backup.keep_days = 30\n")]
    [InlineData("backup = { keep_days = 30 }\n")]
    [InlineData("[note]\ntext = \"\"\"\n[backup]\nkeep_days = 30\n\"\"\"\n")]
    public void TrySave_FileItCannotChangeSafely_LeavesItAlone(string before)
    {
        ResilientTomlConfigurationProvider provider = CreateProvider();
        provider.Load();
        File.WriteAllText(FilePath, before);

        provider.TrySave("backup", new Dictionary<string, int> { ["keep_days"] = 7 }).Should().BeFalse();

        File.ReadAllText(FilePath).Should().Be(before);
        Directory.GetFiles(directory).Should().ContainSingle();
    }
}
