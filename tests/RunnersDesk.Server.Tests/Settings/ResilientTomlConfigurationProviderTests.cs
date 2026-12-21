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
        var provider = CreateProvider();

        provider.Load();

        provider.TryGet("server:port", out var port).Should().BeTrue();
        port.Should().Be("5090");
        provider.LastError.Should().BeNull();
    }

    // No file is normal on first start: defaults apply and nothing is reported.
    [Fact]
    public void Load_WithoutFile_ProvidesNoValues()
    {
        var provider = CreateProvider();

        provider.Load();

        provider.TryGet("server:port", out _).Should().BeFalse();
        provider.LastError.Should().BeNull();
    }

    // At startup there are no earlier values, so the error must stop the start instead of being swallowed.
    [Fact]
    public void Load_InvalidFileAtStartup_ThrowsWithFileName()
    {
        File.WriteAllText(FilePath, "[server]\nport = = 5090\n");
        var provider = CreateProvider();

        var act = provider.Load;

        act.Should().Throw<InvalidDataException>().WithMessage("*runnersdesk.toml*");
    }

    // The second Load counts as a reload: the old port stays and the error is available for /api/status.
    [Fact]
    public void Reload_InvalidFile_KeepsLastValidValuesAndReportsError()
    {
        File.WriteAllText(FilePath, "[server]\nport = 5090\n");
        var provider = CreateProvider();
        provider.Load();

        File.WriteAllText(FilePath, "[server]\nport = = 5091\n");
        provider.Load();

        provider.TryGet("server:port", out var port).Should().BeTrue();
        port.Should().Be("5090");
        provider.LastError.Should().NotBeNull();
        provider.LastError!.Should().Contain("runnersdesk.toml");
    }

    // The stock Tomlyn provider would empty all values here; this one must keep them.
    [Fact]
    public void Reload_DeletedFile_KeepsLastValidValues()
    {
        File.WriteAllText(FilePath, "[server]\nport = 5090\n");
        var provider = CreateProvider();
        provider.Load();

        File.Delete(FilePath);
        provider.Load();

        provider.TryGet("server:port", out var port).Should().BeTrue();
        port.Should().Be("5090");
    }

    // Recovery: fixing the file applies the new values and removes the error message.
    [Fact]
    public void Reload_ValidFileAfterError_AppliesValuesAndClearsError()
    {
        File.WriteAllText(FilePath, "[server]\nport = 5090\n");
        var provider = CreateProvider();
        provider.Load();
        File.WriteAllText(FilePath, "port = = \n");
        provider.Load();

        File.WriteAllText(FilePath, "[server]\nport = 5092\n");
        provider.Load();

        provider.TryGet("server:port", out var port).Should().BeTrue();
        port.Should().Be("5092");
        provider.LastError.Should().BeNull();
    }
}
