using Microsoft.Extensions.Configuration;
using RunnersDesk.Server.Settings;

namespace RunnersDesk.Server.Tests.Settings;

/// <summary>Where RunnersDesk keeps its data, depending on how it was installed.</summary>
public sealed class DataDirectoryTests : IDisposable
{
    private readonly string _program = Directory.CreateTempSubdirectory("runnersdesk-program-").FullName;

    /// <inheritdoc />
    public void Dispose() => Directory.Delete(_program, recursive: true);

    /// <summary>Installed for one person, or started from the package: nobody else on the computer sees the data.</summary>
    [Fact]
    public void Default_IsInTheFolderOfTheUser()
    {
        string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RunnersDesk");

        Assert.Equal(expected, DataDirectory.FindDefault(_program));
    }

    /// <summary>Installed for everybody: a second user of the laptop finds the same club.</summary>
    [Fact]
    public void Default_WithTheMarkOfTheInstaller_IsSharedByAllUsers()
    {
        File.WriteAllText(Path.Combine(_program, DataDirectory.SharedMark), "");
        string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RunnersDesk");

        Assert.Equal(expected, DataDirectory.FindDefault(_program));
    }

    /// <summary>A folder somebody names wins, also over an installation for everybody.</summary>
    [Fact]
    public void Resolve_WithANamedFolder_IgnoresTheDefault()
    {
        string named = Path.Combine(_program, "named");
        File.WriteAllText(Path.Combine(_program, DataDirectory.SharedMark), "");
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["data"] = named })
            .Build();

        Assert.Equal(named, DataDirectory.Resolve(configuration, _program));
        Assert.True(Directory.Exists(named));
    }
}
