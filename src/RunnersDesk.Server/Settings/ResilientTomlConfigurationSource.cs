using Microsoft.Extensions.Configuration;

namespace RunnersDesk.Server.Settings;

/// <summary>Configuration source for <see cref="ResilientTomlConfigurationProvider"/>.</summary>
public sealed class ResilientTomlConfigurationSource(string filePath) : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) =>
        new ResilientTomlConfigurationProvider(filePath, watchForChanges: true);
}
