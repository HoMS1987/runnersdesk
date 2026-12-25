namespace RunnersDesk.Server;

/// <summary>Options for creating the web application, kept apart from <c>Program.cs</c> so tests can check them.</summary>
public static class ServerHost
{
    /// <summary>The port when neither <c>runnersdesk.toml</c> nor the environment names one.</summary>
    public const int DefaultPort = 5080;

    /// <summary>Largest request without a limit of its own: more than any form of the interface needs.</summary>
    public const int MaxRequestBytes = 64 * 1024;

    /// <summary>Builds the options for <see cref="WebApplication.CreateBuilder(WebApplicationOptions)"/>.</summary>
    /// <param name="args">Command line arguments passed to the server.</param>
    /// <returns>The options with the command line arguments and the program folder as content root.</returns>
    /// <remarks>
    /// ASP.NET Core uses the working directory as content root by default, and <c>wwwroot</c> is looked up below it.
    /// A shortcut with another working folder, a script or a Windows service (working folder <c>System32</c>) would
    /// then serve no pages at all. The published <c>wwwroot</c> sits next to the program, so that is the content root.
    /// During development the static web assets manifest points to the source folders, independent of this path.
    /// </remarks>
    public static WebApplicationOptions CreateOptions(string[] args) =>
        new() { Args = args, ContentRootPath = AppContext.BaseDirectory };
}

/// <summary>The port the server has listened on since its start.</summary>
/// <param name="Number">The port.</param>
internal sealed record ServerPort(int Number);
