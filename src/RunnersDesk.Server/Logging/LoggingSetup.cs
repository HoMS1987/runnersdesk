using System.Globalization;
using Serilog;

namespace RunnersDesk.Server.Logging;

/// <summary>Wires Serilog behind <see cref="ILogger{TCategoryName}"/> (ADR 0026).</summary>
public static class LoggingSetup
{
    private const int RetainedLogDays = 14;

    public static void AddRunnersDeskLogging(this WebApplicationBuilder builder, string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Serilog passes everything on; the level filters of Microsoft.Extensions.Logging decide what is written,
        // so changes to [logging] in runnersdesk.toml apply without a restart.
        var configuration = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);

        if (!RunsInContainer())
        {
            configuration = configuration.WriteTo.File(
                Path.Combine(dataDirectory, "logs", "runnersdesk-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedLogDays,
                formatProvider: CultureInfo.InvariantCulture);
        }

        builder.Logging.ClearProviders();
        // Default without a [logging] section; settings in runnersdesk.toml such as
        // [logging.loglevel] default = "Debug" take precedence.
        builder.Logging.SetMinimumLevel(LogLevel.Information);
        builder.Logging.AddSerilog(configuration.CreateLogger(), dispose: true);
    }

    // The official .NET container images set this variable; there the platform collects the console output.
    private static bool RunsInContainer() =>
        string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase);
}
