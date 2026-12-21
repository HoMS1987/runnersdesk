using RunnersDesk.Server.Settings;

namespace RunnersDesk.Server.Tests.Settings;

// ADR 0024: an error in the file is reported, and while running the last valid values stay in effect.
public sealed class ResilientTomlConfigurationProviderTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("runnersdesk-tests-").FullName;

    private string FilePath => Path.Combine(directory, "runnersdesk.toml");

    public void Dispose() => Directory.Delete(directory, recursive: true);

    private ResilientTomlConfigurationProvider CreateProvider() => new(FilePath);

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

    [Fact]
    public void Load_WithoutFile_ProvidesNoValues()
    {
        var provider = CreateProvider();

        provider.Load();

        provider.TryGet("server:port", out _).Should().BeFalse();
        provider.LastError.Should().BeNull();
    }

    [Fact]
    public void Load_InvalidFileAtStartup_ThrowsWithFileName()
    {
        File.WriteAllText(FilePath, "[server]\nport = = 5090\n");
        var provider = CreateProvider();

        var act = provider.Load;

        act.Should().Throw<InvalidDataException>().WithMessage("*runnersdesk.toml*");
    }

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
