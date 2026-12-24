using System.Buffers;

namespace ImgCat;

/// <summary>
/// How a later <c>imgcat --pane</c> hands images to a viewer that is already open: a file with one path a line, which the
/// viewer reads again when it changes, and a lock file the viewer holds open, which says that there is one. Both are in the
/// user's own application data folder.
/// <para>
/// A channel is by default the Windows Terminal pane the command runs in (<see cref="OfThisPane"/>), so two sessions in two
/// tabs have a viewer each. Not a process id: one process holds every window of the terminal, and an id is used again.
/// </para>
/// </summary>
internal sealed class ViewerChannel(string name)
{
    public static readonly SearchValues<char> NameCharacters =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");

    private static readonly TimeSpan KeepLists = TimeSpan.FromDays(7);

    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "imgcat");

    private readonly string _list = Path.Combine(Folder, $"{name}.list");
    private readonly string _lock = Path.Combine(Folder, $"{name}.lock");

    public string Name => name;

    /// <summary>The channel of a pane, from its WT_SESSION: an id of its own that everything started in it inherits. A process
    /// with none (another terminal, a background session) is on the shared channel, unless it names one.</summary>
    public static string OfThisPane(string? wtSession) => Guid.TryParse(wtSession, out var pane) ? pane.ToString() : "default";

    public void Send(IReadOnlyList<string> files)
    {
        Directory.CreateDirectory(Folder);
        // A viewer whose pane was closed leaves its list behind, and no later pane has the same id.
        foreach (var list in Directory.EnumerateFiles(Folder, "*.list"))
        {
            if (list != _list && DateTime.UtcNow - File.GetLastWriteTimeUtc(list) > KeepLists) File.Delete(list);
        }

        // Written beside and moved over, so a viewer never reads half a list.
        var next = $"{_list}.{Environment.ProcessId}";
        File.WriteAllLines(next, files);
        File.Move(next, _list, overwrite: true);
    }

    /// <summary>Puts images after those sent before; one that is there already stays where it is.</summary>
    public void Add(IReadOnlyList<string> files)
    {
        var sent = Read().Files;
        if (files.Except(sent, StringComparer.OrdinalIgnoreCase).ToArray() is { Length: > 0 } more) Send([.. sent, .. more]);
    }

    /// <summary>Asks the channel's viewer to close, by a list with nothing in it.</summary>
    public void AskToClose() => Send([]);

    /// <summary>The images last sent, and a stamp that changes when some are sent again. No images with a stamp: the viewer is asked
    /// to close. With none: there is no list, or it is being replaced.</summary>
    public (string[] Files, DateTime Stamp) Read()
    {
        try
        {
            return File.Exists(_list) ? (File.ReadAllLines(_list), File.GetLastWriteTimeUtc(_list)) : ([], default);
        }
        catch (IOException)
        {
            return ([], default);   // being replaced at this moment: the next look reads it
        }
    }

    /// <summary>Drops the list: what its viewer does when it closes.</summary>
    public void Forget() => File.Delete(_list);

    public DateTime Stamp => File.GetLastWriteTimeUtc(_list);

    /// <summary>Becomes the channel's viewer until disposed; null when there is one. The system lets the lock go when the
    /// process ends, however it ends, so a closed split never leaves the channel taken.</summary>
    public IDisposable? TryOpen()
    {
        Directory.CreateDirectory(Folder);
        try
        {
            return new FileStream(_lock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException)
        {
            return null;
        }
    }

    public bool IsOpen
    {
        get
        {
            using var free = TryOpen();
            return free is null;
        }
    }
}
