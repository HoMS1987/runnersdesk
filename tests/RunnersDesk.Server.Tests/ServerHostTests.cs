using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;

namespace RunnersDesk.Server.Tests;

/// <summary>Checks the options the server is created with.</summary>
public sealed class ServerHostTests
{
    /// <summary>
    /// A shortcut, a script or a Windows service may start the server from any folder; the web files must still be
    /// found next to the program, not in the working directory.
    /// </summary>
    [Fact]
    public void CreateOptions_UsesTheProgramFolderAsContentRoot_NotTheWorkingDirectory()
    {
        WebApplicationOptions options = ServerHost.CreateOptions([]);

        options.ContentRootPath.Should().Be(AppContext.BaseDirectory);
    }
}
