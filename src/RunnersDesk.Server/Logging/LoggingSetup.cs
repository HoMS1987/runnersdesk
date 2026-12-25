using System.Globalization;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace RunnersDesk.Server.Logging;

/// <summary>Wires Serilog behind <see cref="ILogger{TCategoryName}"/> (ADR 0026).</summary>
/// <remarks>
/// The rest of the code only knows <see cref="ILogger"/>; Serilog is an implementation detail that can be replaced.
/// </remarks>
public static class LoggingSetup
{
    /// <summary>How many daily log files are kept before the oldest is deleted.</summary>
    private const int RetainedLogDays = 14;

    /// <summary>
    /// Logs to the console and, outside a container, to a daily rolling file in <c>logs</c> under the data directory.
    /// </summary>
    /// <param name="builder">The application builder whose logging providers are replaced.</param>
    /// <param name="dataDirectory">The folder that holds the <c>logs</c> subfolder.</param>
    public static void AddRunnersDeskLogging(this WebApplicationBuilder builder, string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Serilog passes everything on; the level filters of Microsoft.Extensions.Logging decide what is written,
        // so changes to [logging] in runnersdesk.toml apply without a restart.
        // The invariant culture keeps numbers and dates in the logs identical on every computer.
        LoggerConfiguration configuration = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .Filter.ByExcluding(IsRoutineHealthCheck)
            .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);

        if (!RunsInContainer())
        {
            configuration = configuration.WriteTo.File(
                Path.Combine(dataDirectory, "logs", "runnersdesk-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedLogDays,
                formatProvider: CultureInfo.InvariantCulture);
        }

        // Removes the default console, debug and event-log providers so every line is written exactly once.
        builder.Logging.ClearProviders();
        // Default without a [logging] section; settings in runnersdesk.toml such as
        // [logging.loglevel] default = "Debug" take precedence.
        builder.Logging.SetMinimumLevel(LogLevel.Information);
        // Not AddSerilog: it also adds a filter that lets every level through for Serilog, and a filter for one provider
        // beats both the default above and the [logging] section.
        // Created by the container, which therefore disposes it; dispose: true then flushes and closes the log file.
        builder.Services.AddSingleton<ILoggerProvider>(_ => new SerilogLoggerProvider(configuration.CreateLogger(), dispose: true));
    }

    /// <summary>
    /// Whether a line only says that a container platform asked for the state of the server and all is well.
    /// </summary>
    /// <remarks>
    /// The platform asks every few seconds, and each request writes several lines, which would bury everything else.
    /// Warnings and errors stay, so a database that is out of reach still shows up.
    /// </remarks>
    /// <param name="line">The line about to be written.</param>
    /// <returns><see langword="true"/> if the line is left out.</returns>
    private static bool IsRoutineHealthCheck(LogEvent line) =>
        line.Level <= LogEventLevel.Information
        // ASP.NET Core attaches the path to every line written during a request, also to those of the database.
        && line.Properties.TryGetValue("RequestPath", out LogEventPropertyValue? value)
        && value is ScalarValue { Value: string path }
        && path.StartsWith("/health/", StringComparison.OrdinalIgnoreCase);

    // The official .NET container images set this variable; there the platform collects the console output.
    private static bool RunsInContainer() =>
        string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase);
}
