using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace ImgCat;

/// <summary>
/// Whether the Windows Terminal tab this command belongs to is the one that a split would land in. <c>wt -w 0 split-pane</c>
/// splits the front tab of the window used last, and no command names a tab or a pane, so a split is right only while the
/// own tab is that one.
/// <para>
/// A pane's console has a hidden window of its own, owned by the terminal's window, and a terminal window's title is its front
/// tab's. So: the window used last (the first in z-order) has to be the console's owner, and its title the console's. A program
/// that runs under a console host of its own and is only shown in a tab (a Claude Code background session) has no such owner; for
/// it the title alone decides. Two tabs with one title are taken for each other.
/// </para>
/// </summary>
internal static class TerminalTab
{
    private const string TerminalClass = "CASCADIA_HOSTING_WINDOW_CLASS", PaneClass = "PseudoConsoleWindow";
    private const uint RootOwner = 3, GenericReadWrite = 0xC0000000;

    public static bool IsInFront()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10)) return false;
        return FrontWindow() is var front and not 0 && InOwnConsole(Pane) is { } own
            && (own.Window == front || own.Window == 0) && SameTitle(TextOf(front), own.Title);
    }

    /// <summary>Whether a program that knows has written <c>focused</c> into this file. No file, or one that is being written: no.</summary>
    public static bool SaysFocused(string file)
    {
        try
        {
            return File.Exists(file) && File.ReadAllText(file).Trim() == "focused";
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>Rings the pane's bell, whoever draws in it: a BEL of its own changes nothing on the screen.</summary>
    public static bool Ring()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10)) return false;
        return InOwnConsole(static () =>
        {
            using var output = new SafeFileHandle(CreateFileW("CONOUT$", GenericReadWrite, 3, 0, 3, 0, 0), ownsHandle: true);
            if (output.IsInvalid) return (bool?)false;
            using var stream = new FileStream(output, FileAccess.Write, bufferSize: 0);
            stream.Write("\a"u8);
            return true;
        }) == true;
    }

    /// <summary>One title, but for a mark in front of it: a program turns a spinner there, and a tab may show it or not.</summary>
    internal static bool SameTitle(string one, string other)
    {
        var bare = Bare(one);
        return bare.Length > 0 && bare.SequenceEqual(Bare(other));

        static ReadOnlySpan<char> Bare(string title)
        {
            var text = title.AsSpan().Trim();
            var start = 0;
            while (start < text.Length && !char.IsLetterOrDigit(text[start])) start++;
            return text[start..];
        }
    }

    /// <summary>The terminal window used last: the first visible one from the top. The terminal keeps closed windows, hidden.</summary>
    [SupportedOSPlatform("windows")]
    private static nint FrontWindow()
    {
        nint window = 0;
        while ((window = FindWindowExW(0, window, TerminalClass, null)) != 0)
        {
            if (IsWindowVisible(window)) return IsIconic(window) ? 0 : window;
        }

        return 0;
    }

    /// <summary>
    /// Runs <paramref name="work"/> attached to the terminal pane's console: this process's own or the nearest one up its
    /// parents, since a command is often started with a hidden console of its own. Null when there is none.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static T? InOwnConsole<T>(Func<T?> work) where T : struct
    {
        if (IsPane()) return work();

        var process = Process.GetCurrentProcess();
        try
        {
            while (ParentOf(process) is { } parent)
            {
                process.Dispose();
                process = parent;
                FreeConsole();
                if (AttachConsole((uint)parent.Id) && IsPane()) return work();
            }

            return null;
        }
        finally
        {
            process.Dispose();
            // Back to the console it was started with, where its output may still have to go.
            FreeConsole();
            AttachConsole(uint.MaxValue);
        }
    }

    [SupportedOSPlatform("windows")]
    private static bool IsPane() => GetConsoleWindow() is var console and not 0 && ClassOf(console) == PaneClass;

    /// <summary>The title of the attached console, and the terminal window that owns it: 0 when it has none.</summary>
    [SupportedOSPlatform("windows")]
    private static (nint Window, string Title)? Pane()
    {
        var owner = GetAncestor(GetConsoleWindow(), RootOwner);
        var title = new char[512];
        var length = GetConsoleTitleW(title, title.Length);
        return (ClassOf(owner) == TerminalClass ? owner : 0, new string(title, 0, Math.Min(length, title.Length)));
    }

    /// <summary>The process that started <paramref name="process"/>, null when it is gone: its id may be another's by now, which
    /// shows in a start time after the child's.</summary>
    [SupportedOSPlatform("windows")]
    private static Process? ParentOf(Process process)
    {
        try
        {
            var information = new nint[6];
            if (NtQueryInformationProcess(process.Handle, 0, information, information.Length * nint.Size, out _) != 0) return null;
            var parent = Process.GetProcessById((int)information[5]);
            if (parent.StartTime <= process.StartTime) return parent;
            parent.Dispose();
            return null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    private static string TextOf(nint window)
    {
        var text = new char[512];
        return new string(text, 0, GetWindowTextW(window, text, text.Length));
    }

    [SupportedOSPlatform("windows")]
    private static string ClassOf(nint window)
    {
        var text = new char[80];
        return new string(text, 0, GetClassNameW(window, text, text.Length));
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowExW(nint parent, nint after, string className, string? title);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextW(nint window, [Out] char[] text, int length);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(nint window, [Out] char[] text, int length);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetAncestor(nint window, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool IsIconic(nint window);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint GetConsoleWindow();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetConsoleTitleW([Out] char[] title, int length);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool AttachConsole(uint process);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool FreeConsole();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateFileW(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DllImport("ntdll.dll", ExactSpelling = true)]
    private static extern int NtQueryInformationProcess(nint process, int kind, [Out] nint[] information, int length, out int returned);
}
