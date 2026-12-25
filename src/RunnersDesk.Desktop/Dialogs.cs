using RunnersDesk.Server.Start;

namespace RunnersDesk.Desktop;

/// <summary>The few windows of RunnersDesk outside the browser.</summary>
internal static class Dialogs
{
    /// <summary>Explains the question of Windows that comes next.</summary>
    /// <returns>Whether Windows may ask.</returns>
    public static bool ExplainFirewall()
    {
        TaskDialogButton go = new(Text.Get("FirewallGo")) { ShowShieldIcon = true };
        return Show("FirewallHeading", Text.Get("FirewallText"), TaskDialogIcon.Information, go, new(Text.Get("FirewallSkip"))) == go;
    }

    /// <summary>Asks before devices lose touch.</summary>
    /// <param name="devices">Number of devices in touch.</param>
    /// <returns>Whether to end RunnersDesk.</returns>
    public static bool ConfirmQuit(int devices)
    {
        TaskDialogButton quit = new(Text.Get("Quit"));
        // The first button is the one the Enter key presses.
        return Show("QuitHeading", $"{Text.Count("QuitDevices", devices)} {Text.Get("QuitText")}", TaskDialogIcon.Warning, new(Text.Get("KeepRunning")), quit) == quit;
    }

    /// <summary>Says why RunnersDesk could not start and offers what helps.</summary>
    /// <param name="failure">What happened.</param>
    /// <param name="dataDirectory">The data directory, which also has the log; null if there is none.</param>
    public static void ShowFailure(Exception failure, string? dataDirectory)
    {
        StartFailedException? known = failure as StartFailedException;
        if (known is { Reason: StartFailure.OtherData, Port: { } port })
        {
            TaskDialogButton open = new(Text.Get("OpenOther"));
            if (Show("OtherDataHeading", Text.Get("OtherDataText"), TaskDialogIcon.Warning, open, new(Text.Get("Close"))) == open)
            {
                Shell.Open(RunnersDeskServer.AddressOf(port));
            }

            return;
        }

        string text = known?.Reason switch
        {
            StartFailure.PortInUse => Text.Get("PortInUse", known.Port!),
            StartFailure.PortForbidden => Text.Get("PortForbidden", known.Port!),
            StartFailure.NewerDatabase => Text.Get("NewerDatabase"),
            _ when failure is IOException or UnauthorizedAccessException => Text.Get("CannotSave", failure.Message),
            _ => Text.Get("UnknownFailure", failure.Message),
        };
        TaskDialogButton close = new(Text.Get("Close"));
        TaskDialogButton log = new(Text.Get("OpenLog"));
        if (Show("FailureHeading", text, TaskDialogIcon.Error, dataDirectory is null ? [close] : [close, log]) == log && dataDirectory is not null)
        {
            string logs = Path.Combine(dataDirectory, "logs");
            Shell.Open(Directory.Exists(logs) ? logs : dataDirectory);
        }
    }

    private static TaskDialogButton Show(string heading, string text, TaskDialogIcon icon, params TaskDialogButton[] buttons)
    {
        TaskDialogPage page = new()
        {
            Caption = Text.Get("Name"),
            Heading = Text.Get(heading),
            Text = text,
            Icon = icon,
            AllowCancel = true,
            DefaultButton = buttons[0],
        };
        foreach (TaskDialogButton button in buttons)
        {
            page.Buttons.Add(button);
        }

        return TaskDialog.ShowDialog(page);
    }
}
