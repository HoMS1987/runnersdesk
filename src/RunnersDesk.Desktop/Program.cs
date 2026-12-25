using RunnersDesk.Desktop;
using RunnersDesk.Desktop.Firewall;
using RunnersDesk.Server.Start;

/// <summary>Starts RunnersDesk on Windows, or only opens the interface if it is running already.</summary>
internal static class Program
{
    /// <summary>A little longer than the server waits for requests when it stops, which is 30 seconds.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(35);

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
        DataDirectoryLock? data;
        try
        {
            data = TakeOrOpen(RunnersDeskServer.FindDataDirectory(args));
        }
#pragma warning disable CA1031 // There is no console, so an exception would reach nobody.
        catch (Exception e)
#pragma warning restore CA1031
        {
            Dialogs.ShowFailure(e, dataDirectory: null);
            return 1;
        }

        if (data is null)
        {
            return 0;
        }

        using TrayApplication tray = new(args, data);
        Application.Run(tray);
        return tray.HasFailed ? 1 : 0;
    }

    /// <summary>Takes the data directory, or opens the interface of the RunnersDesk that uses it already.</summary>
    /// <param name="directory">The data directory.</param>
    /// <returns>Null if there is nothing to start.</returns>
    private static DataDirectoryLock? TakeOrOpen(string directory)
    {
        if (DataDirectoryLock.TryTake(directory) is { } data)
        {
            return data;
        }

        if (DataDirectoryLock.FindPort(directory) is { } port)
        {
            Shell.Open(RunnersDeskServer.AddressOf(port));
            return null;
        }

        // Without a port the other one is closing, and this one takes over, or it is starting and opens the interface itself.
        return DataDirectoryLock.WaitFor(directory, Patience);
    }
}
