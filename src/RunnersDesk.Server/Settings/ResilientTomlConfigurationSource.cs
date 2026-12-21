using Microsoft.Extensions.Configuration;

namespace RunnersDesk.Server.Settings;

/// <summary>Configuration source for <see cref="ResilientTomlConfigurationProvider"/>.</summary>
/// <param name="filePath">Path of <c>runnersdesk.toml</c>; the file does not have to exist.</param>
public sealed class ResilientTomlConfigurationSource(string filePath) : IConfigurationSource
{
    /// <summary>Creates the provider with change watching on, so edits apply while the server runs (ADR 0024).</summary>
    /// <param name="builder">The configuration builder; not used.</param>
    /// <returns>The provider that reads and watches the file.</returns>
    public IConfigurationProvider Build(IConfigurationBuilder builder) =>
        new ResilientTomlConfigurationProvider(filePath, watchForChanges: true);
}
