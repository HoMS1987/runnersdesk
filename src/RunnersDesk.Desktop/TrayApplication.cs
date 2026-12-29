using System.Runtime.InteropServices;
using Microsoft.Win32;
using RunnersDesk.Desktop.Firewall;
using RunnersDesk.Server.Start;

namespace RunnersDesk.Desktop;

/// <summary>The symbol near the clock and, in the same process, the server (A-120, A-121).</summary>
internal sealed class TrayApplication : ApplicationContext
{
    /// <summary>Windows ends a program that needs more than 5 seconds when it shuts down.</summary>
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(4);

    private readonly DataDirectoryLock _data;
    private readonly Icon _picture;
    private readonly NotifyIcon _symbol;
    private readonly ContextMenuStrip _menu = new();
    private readonly System.Windows.Forms.Timer _refresh = new() { Interval = 5000 };
    private NetworkAccess? _network;
    private RunnersDeskServer? _server;

    /// <summary>Shows the symbol and starts the server.</summary>
    /// <param name="args">Command line arguments for the server.</param>
    /// <param name="data">The data directory, taken for this program.</param>
    public TrayApplication(string[] args, DataDirectoryLock data)
    {
        _data = data;
        // Whatever follows an await has to run on this thread again, because it touches windows.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        using (Stream picture = typeof(TrayApplication).Assembly.GetManifestResourceStream("icon.ico")!)
        {
            _picture = new(picture, SystemInformation.SmallIconSize);
        }

        ToolStripItem open = AddItem("Open", Open);
        open.Font = new(open.Font, FontStyle.Bold);
        AddItem("Connect", () => Open("timing"));
        AddItem("BackUp", () => Open("settings/backup"));
        _menu.Items.Add(new ToolStripSeparator());
        AddItem("Quit", Quit);
        // Until the server answers there is nothing to open and nothing to end.
        _menu.Enabled = false;
        _symbol = new() { Icon = _picture, Text = Text.Get("Starting"), ContextMenuStrip = _menu, Visible = true };
        _symbol.MouseClick += OnClick;
        _refresh.Tick += (_, _) => ShowState();
        SystemEvents.SessionEnded += OnSessionEnded;
        _ = RunAsync(args);
    }

    /// <summary>Whether the server could not start.</summary>
    public bool HasFailed { get; private set; }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.SessionEnded -= OnSessionEnded;
            _refresh.Dispose();
            // Without this the symbol stays until somebody moves the mouse over it.
            _symbol.Visible = false;
            _symbol.Dispose();
            _menu.Dispose();
            _picture.Dispose();
            _network?.Dispose();
            _data.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Runs the server until it has stopped, whoever asked for that.</summary>
    private async Task RunAsync(string[] args)
    {
        try
        {
            // Before the server listens in the network, because then Windows would ask itself (see NetworkAccess).
            bool isOpen = await Task.Run(WindowsFirewall.LetsDevicesIn);
            if (!isOpen && Dialogs.ExplainFirewall())
            {
                isOpen = await WindowsFirewall.AskAsync();
            }

            _network = new(isOpen, WindowsFirewall.AskAsync);
            // On another thread, because the symbol has to stay alive while the database is updated.
            _server = await Task.Run(() => RunnersDeskServer.StartAsync(args, _data, _network));
            _menu.Enabled = true;
            ShowState();
            _refresh.Start();
            Open();
            await _server.Stopped;
            await _server.DisposeAsync();
        }
#pragma warning disable CA1031 // Nobody would see an exception: there is no window it could reach.
        catch (Exception e)
#pragma warning restore CA1031
        {
            HasFailed = true;
            _symbol.Visible = false;
            Dialogs.ShowFailure(e, _data.Directory);
        }

        ExitThread();
    }

    /// <summary>Opens the menu on a left click or a tap as well. Windows Forms itself only does it on a right click.</summary>
    /// <remarks>Whoever uses RunnersDesk once a year tries the left button first, and a tablet has no right one.</remarks>
    private void OnClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            // Without this the menu stays open when somebody clicks elsewhere
            // (https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-trackpopupmenu#remarks).
            SetForegroundWindow(_menu.Handle);
            _menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveLeft);
        }
    }

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    private ToolStripItem AddItem(string text, Action action) => _menu.Items.Add(Text.Get(text), null, (_, _) => action());

    private void Open() => Open("");

    /// <summary>Opens a page of the interface.</summary>
    /// <param name="page">Its path without the leading slash.</param>
    private void Open(string page)
    {
        if (_server is { } server)
        {
            Shell.Open(new Uri(server.Address, page));
        }
    }

    private void ShowState()
    {
        if (_server is { } server)
        {
            _symbol.Text = Text.Count("Running", server.ActiveDevices);
        }
    }

    private void Quit()
    {
        if (_server is not { } server || (server.ActiveDevices is > 0 and int devices && !Dialogs.ConfirmQuit(devices)))
        {
            return;
        }

        _menu.Enabled = false;
        _refresh.Stop();
        _symbol.Text = Text.Get("Stopping");
        // RunAsync goes on when it has stopped.
        _ = Task.Run(() => server.StopAsync());
    }

    /// <summary>Closes the database properly before Windows shuts down or somebody signs out of Windows.</summary>
    /// <remarks>
    /// Not already when Windows asks whether it may (<c>SessionEnding</c>): another program can say no, and then the times of the
    /// devices would find nobody. A program with a window does not get the signal the server listens for on its own
    /// (https://learn.microsoft.com/windows/console/setconsolectrlhandler).
    /// </remarks>
    private void OnSessionEnded(object sender, SessionEndedEventArgs e)
    {
        if (_server is { } server)
        {
            Task.Run(() => server.StopAsync()).Wait(ShutdownTimeout);
        }
    }
}
