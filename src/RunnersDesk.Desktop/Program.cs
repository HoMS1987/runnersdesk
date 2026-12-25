using RunnersDesk.Desktop;
using RunnersDesk.Desktop.Firewall;
using RunnersDesk.Server.Start;

/// <summary>Starts RunnersDesk on Windows, or only opens the interface if it is running already.</summary>
internal static class Program
{
    /// <summary>Entry point. Windows Forms needs the main thread for itself, therefore it is no asynchronous method.</summary>
    /// <param name="args">Command line arguments, the same as those of the server.</param>
    /// <returns>0 if everything went well.</returns>
    [STAThread]
    private static int Main(string[] args)
    {
        if (args is [WindowsFirewall.AllowArgument])
        {
            WindowsFirewall.Allow();
            return 0;
        }

        ApplicationConfiguration.Initialize();
        string directory = RunnersDeskServer.FindDataDirectory(args);
        if (DataDirectoryLock.TryTake(directory) is not { } data)
        {
            // Without a port the other one is still starting and opens the interface itself in a moment.
            if (DataDirectoryLock.FindPort(directory) is { } port)
            {
                Shell.Open(RunnersDeskServer.AddressOf(port));
            }

            return 0;
        }

        using TrayApplication tray = new(args, data);
        Application.Run(tray);
        return tray.HasFailed ? 1 : 0;
    }
}
