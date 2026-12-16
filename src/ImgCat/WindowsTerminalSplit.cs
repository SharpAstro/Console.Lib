using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace ImgCat;

/// <summary>Opens the viewer in a split of a Windows Terminal window, and gives the focus back to the pane that had it.</summary>
internal static class WindowsTerminalSplit
{
    public static bool Open(string window, double size, string channel, out string why)
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not { } self)
        {
            why = "--pane needs Windows Terminal; use --view";
            return false;
        }

        var start = new ProcessStartInfo("wt.exe") { UseShellExecute = false, CreateNoWindow = true };
        // wt reads a ';' of its own as the end of a command: the split, then the focus back to the left.
        string[] arguments =
        [
            "-w", window, "split-pane", "-V", "--size", size.ToString(CultureInfo.InvariantCulture), "--title", $"imgcat {channel}",
            self, "--follow", "--channel", channel, ";", "move-focus", "left",
        ];
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        try
        {
            using var started = Process.Start(start);
            why = "";
            return true;
        }
        catch (Win32Exception ex)
        {
            why = $"Windows Terminal did not start ({ex.Message}); use --view";
            return false;
        }
    }
}
