using System.Buffers;

namespace ImgCat;

/// <summary>
/// How a later <c>imgcat --pane</c> hands images to a viewer that is already open: a file with one path a line, which the
/// viewer reads again when it changes, and a lock file the viewer holds open, which says that there is one. Both are in the
/// user's own application data folder.
/// </summary>
internal sealed class ViewerChannel(string name)
{
    public static readonly SearchValues<char> NameCharacters =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");

    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "imgcat");

    private readonly string _list = Path.Combine(Folder, $"{name}.list");
    private readonly string _lock = Path.Combine(Folder, $"{name}.lock");

    public string Name => name;

    public void Send(IReadOnlyList<string> files)
    {
        Directory.CreateDirectory(Folder);
        // Written beside and moved over, so a viewer never reads half a list.
        var next = $"{_list}.{Environment.ProcessId}";
        File.WriteAllLines(next, files);
        File.Move(next, _list, overwrite: true);
    }

    /// <summary>The images last sent, and a stamp that changes when some are sent again.</summary>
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

    public DateTime Stamp => File.GetLastWriteTimeUtc(_list);

    /// <summary>Becomes the channel's viewer until disposed; null when there is one. The system lets the lock go when the
    /// process ends, however it ends, so a closed split never leaves the channel taken.</summary>
    public IDisposable? TryOpen()
    {
        Directory.CreateDirectory(Folder);
        try
        {
            return new FileStream(_lock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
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
