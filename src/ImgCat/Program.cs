using System.Diagnostics;
using System.Text;
using Console.Lib;
using DIR.Lib;
using SysConsole = System.Console;

namespace ImgCat;

internal static class Program
{
    private const string Usage = """
        imgcat: images in the terminal, as sixel where it has that and as half blocks where it does not.

          imgcat <image>...            print them here
          imgcat --view <image>...     look at them here, full window
          imgcat --pane <image>...     look at them in a Windows Terminal split; this pane's viewer takes them over if open.
                                       It prints `split` where it opened one
              --channel <name>         which viewer (default: the one of the Windows Terminal pane this runs in)
              --window <name>          which Windows Terminal window splits (default: the one used last)
              --size <0.1 to 0.9>      the split's share of the width (default: 0.5)
              --if-front               open a split only while this tab is the one in front, where the split would land
              --if-focused <file>      open a split only while this file says `focused`: for a program that knows whether its
                                       pane has the keyboard. Read last, right before the split
          imgcat --add <image>...      add them to this pane's viewer, which stays at the image it shows
          imgcat --close               close this pane's viewer
          imgcat --front               only say whether this tab is the one in front, by the exit code
          imgcat --ring                ring this pane's bell: Windows Terminal marks a tab that is not in front with it

        Exit codes: 0 done, 1 failed, 2 wrong usage, 3 this tab is not in front (--front; --if-front and --if-focused, which
        then open no split; the next --pane replaces the images, so pass these again), 4 no viewer is open (--add, --close).

        In the viewer: n and p, Page Down and Page Up, or the wheel with Alt (or Shift, where the terminal passes it on; Windows
        Terminal does not) the next and previous image, f fit, 1 one to one, + and - or the wheel zoom, arrows or a drag
        move, q closes. Images of one size keep the zoom and the place, to compare them.
        """;

    private const int NotInFront = 3, NoViewer = 4;
    private static readonly TimeSpan OpenWait = TimeSpan.FromSeconds(5);

    public static async Task<int> Main(string[] args)
    {
        SysConsole.OutputEncoding = Encoding.UTF8;

        var (mode, channel, window, size) = ("print", ViewerChannel.OfThisPane(Environment.GetEnvironmentVariable("WT_SESSION")), "0", 0.5);
        var onlyInFront = false;
        string? focusFile = null;
        var files = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h" or "--help": SysConsole.WriteLine(Usage); return 0;
                case "--if-front": onlyInFront = true; break;
                case "--if-focused" when i + 1 < args.Length: focusFile = args[++i]; break;
                case "--view" or "--pane" or "--add" or "--close" or "--front" or "--ring" or "--follow": mode = args[i][2..]; break;
                case "--channel" when i + 1 < args.Length: channel = args[++i]; break;
                case "--window" when i + 1 < args.Length: window = args[++i]; break;
                case "--size" when i + 1 < args.Length && double.TryParse(args[i + 1], out var share) && share is >= 0.1 and <= 0.9:
                    size = share;
                    i++;
                    break;
                case var option when option.StartsWith('-') && !File.Exists(option):
                    return Fail($"unknown or incomplete option {option}\n\n{Usage}", 2);
                case var file: files.Add(Path.GetFullPath(file)); break;
            }
        }

        if (channel.AsSpan().IndexOfAnyExcept(ViewerChannel.NameCharacters) >= 0 || channel.Length is 0 or > 80)
        {
            return Fail("a channel's name is letters, digits, '-' and '_'", 2);
        }

        if (files.Count == 0 && mode is not ("follow" or "close" or "front" or "ring")) return Fail(Usage, 2);
        foreach (var file in files)
        {
            if (!File.Exists(file)) return Fail($"no such file: {file}", 1);
        }

        var viewer = new ViewerChannel(channel);
        switch (mode)
        {
            case "pane":
                // Sent first: a split that has to wait shows them when it opens.
                viewer.Send(files);
                if (viewer.IsOpen) return 0;
                if (onlyInFront && !TerminalTab.IsInFront()) return NotInFront;
                // Last: this program needs seconds to start on a busy machine, and by then the person may be in another tab, which
                // is the one that would be split.
                if (focusFile is not null && !TerminalTab.SaysFocused(focusFile)) return NotInFront;
                if (!WindowsTerminalSplit.Open(window, size, channel, out var why)) return Fail(why, 1);
                SysConsole.WriteLine("split");

                // Until the viewer is there, so that a command right after this one finds it and does not split again.
                for (var waited = Stopwatch.StartNew(); !viewer.IsOpen && waited.Elapsed < OpenWait;) await Task.Delay(50);
                return viewer.IsOpen ? 0 : Fail("the split did not open a viewer", 1);
            case "close":
                if (!viewer.IsOpen) return NoViewer;
                viewer.AskToClose();
                for (var waited = Stopwatch.StartNew(); viewer.IsOpen && waited.Elapsed < OpenWait;) await Task.Delay(50);
                return viewer.IsOpen ? Fail("the viewer did not close", 1) : 0;
            case "front":
                return TerminalTab.IsInFront() ? 0 : NotInFront;
            case "ring":
                return TerminalTab.Ring() ? 0 : Fail("no terminal pane to ring", 1);
            case "add":
                if (!viewer.IsOpen) return NoViewer;
                viewer.Add(files);
                return 0;
            case "view":
                viewer.Send(files);
                return await Viewer.RunAsync(viewer) ?? Fail($"a viewer is open on channel {channel}; it shows them now", 0);
            case "follow":
                return await Viewer.RunAsync(viewer) ?? Fail($"a viewer is open on channel {channel}", 0);   // 0 closes the split
            default:
                return await PrintAsync(files);
        }
    }

    private static int Fail(string why, int code)
    {
        SysConsole.Error.WriteLine($"imgcat: {why}");
        return code;
    }

    private static async Task<int> PrintAsync(List<string> files)
    {
        await using var terminal = new VirtualTerminal();
        await terminal.InitAsync();
        var failed = 0;
        foreach (var file in files)
        {
            if (Picture.Load(file, out var why) is not { } picture)
            {
                SysConsole.Error.WriteLine($"imgcat: {file}: {why}");
                failed = 1;
                continue;
            }

            var (columns, rows) = terminal.Size;
            var frame = new Frame(terminal, Math.Max(1, columns - 1), Math.Max(1, rows - 2));
            var view = new PictureView(picture.Width, picture.Height);
            frame.Paint(picture, view.Place(frame.PixelWidth, frame.PixelHeight), SysConsole.Out);
            SysConsole.Out.WriteLine();
        }

        SysConsole.Out.Flush();
        return failed;
    }
}
