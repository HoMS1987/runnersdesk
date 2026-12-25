using System.ComponentModel;
using System.Diagnostics;

namespace RunnersDesk.Desktop;

/// <summary>Opens pages and files with the program Windows has for them.</summary>
internal static class Shell
{
    /// <summary>Opens a page in the usual browser.</summary>
    /// <param name="address">Its address.</param>
    public static void Open(Uri address) => Open(address.AbsoluteUri);

    /// <summary>Opens a file or folder.</summary>
    /// <param name="path">Its path.</param>
    public static void Open(string path)
    {
        try
        {
            using Process? started = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // There is no program for it. The address at least can be typed.
            MessageBox.Show(Text.Get("OpenByHand", path), Text.Get("Name"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
