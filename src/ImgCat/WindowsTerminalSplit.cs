using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace ImgCat;

/// <summary>Opens the viewer in a split of a Windows Terminal window, and gives the focus back to the pane that had it.</summary>
internal static class WindowsTerminalSplit
{
    /// <summary>What starts this program again: its own file, or the dotnet host with its dll when that runs it (dnx, dotnet tool
    /// exec), where the process is not this program's file.</summary>
    internal static string[] Self(string processPath, string folder)
        => Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? [processPath, Path.Combine(folder, "imgcat.dll")]
            : [processPath];

    public static bool Open(string window, double size, string channel, out string why)
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not { } path)
        {
            why = "--pane needs Windows Terminal; use --view";
            return false;
        }

        var start = new ProcessStartInfo("wt.exe") { UseShellExecute = false, CreateNoWindow = true };
        // wt reads a ';' of its own as the end of a command: the split, then the focus back to the left.
        string[] arguments =
        [
            "-w", window, "split-pane", "-V", "--size", size.ToString(CultureInfo.InvariantCulture), "--title", "imgcat",
            .. Self(path, AppContext.BaseDirectory), "--follow", "--channel", channel, ";", "move-focus", "left",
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
