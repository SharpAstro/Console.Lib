using System.Globalization;
using System.Text;
using Console.Lib;

namespace ImgCat;

/// <summary>The full-window viewer: the channel's images, one at a time, with a line under them that says which.</summary>
internal sealed class Viewer
{
    private const int CachedPictures = 4;
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(15), FileCheck = TimeSpan.FromMilliseconds(250),
        KeysWait = TimeSpan.FromSeconds(1), DeafFor = TimeSpan.FromMilliseconds(500);

    private readonly VirtualTerminal _terminal;
    private readonly ViewerChannel _channel;
    private readonly List<Picture> _cache = [];   // the one used last at the end

    private string[] _files = [];
    private DateTime _stamp;
    private int _index;
    private Picture? _picture;
    private PictureView? _view;
    private Task<(Picture? Picture, string Why)>? _loading;
    private DateTime _loadingSince;
    private DateTime _failedAt;                   // the file time of the version that could not be read
    private string _message = "";
    private (int X, int Y)? _drag;
    private (int Column, int Row, int Width, int Height) _drawnAt;   // the cell it starts in, and its pixels
    private (int Width, int Height) _size;
    private bool _dirty = true, _done;

    private Viewer(VirtualTerminal terminal, ViewerChannel channel) => (_terminal, _channel) = (terminal, channel);

    /// <returns>The exit code, or null when the channel has a viewer already.</returns>
    public static async Task<int?> RunAsync(ViewerChannel channel)
    {
        using var open = channel.TryOpen();
        if (open is null) return null;

        await using var terminal = new VirtualTerminal { MouseTracking = MouseTracking.ButtonMotion };
        await terminal.InitAsync();
        if (terminal.IsInputRedirected || terminal.IsOutputRedirected)
        {
            System.Console.Error.WriteLine("imgcat: the viewer needs a terminal");
            return 1;
        }

        terminal.EnterAlternateScreen();
        await new Viewer(terminal, channel).LoopAsync();
        channel.Forget();
        return 0;
    }

    private async Task LoopAsync()
    {
        var nextCheck = DateTime.MinValue;
        // A new split has the keyboard for a moment, before it goes back to the pane that is being typed in: what arrives
        // then is not meant for the viewer, and a stray q would close it.
        var deafUntil = DateTime.UtcNow + DeafFor;
        while (!_done)
        {
            // A key typed right after a flip is meant for the image that is still loading, so it waits for that one; not for
            // long, so that a huge image can be left.
            while (!_done && _terminal.HasInput() && (_loading is null || DateTime.UtcNow - _loadingSince > KeysWait))
            {
                var input = _terminal.TryReadInput();
                if (DateTime.UtcNow >= deafUntil) Handle(input);
            }

            if (DateTime.UtcNow >= nextCheck)
            {
                CheckFiles();
                nextCheck = DateTime.UtcNow + FileCheck;
            }

            if (_loading is { IsCompleted: true }) TakeLoaded();
            if (_terminal.Size != _size) _dirty = true;
            if (_dirty) Draw();
            await Task.Delay(Tick);
        }
    }

    private string? Current => _index < _files.Length ? _files[_index] : null;

    private void CheckFiles()
    {
        if (_channel.Stamp != _stamp)
        {
            var (files, stamp) = _channel.Read();
            if (files.Length == 0 && stamp != default)
            {
                _done = true;
                return;
            }

            if (files.Length > 0)
            {
                // Images added at the end do not take the one that is being looked at away.
                var added = _files.Length > 0 && files.Length > _files.Length && files.AsSpan().StartsWith(_files);
                (_files, _stamp) = (files, stamp);
                if (!added) Show(0);
                _dirty = true;
                return;
            }
        }

        // The image itself was written again.
        if (_loading is null && Current is { } path && File.Exists(path) && Picture.WrittenAt(path) is var written
            && written != _failedAt && _picture?.Written != written)
        {
            Show(_index);
        }
    }

    private void Show(int index)
    {
        if (_files.Length == 0) return;
        _index = (index % _files.Length + _files.Length) % _files.Length;
        var path = _files[_index];
        _message = "";
        _dirty = true;
        if (_cache.Find(p => p.Path == path && p.Written == Picture.WrittenAt(path)) is { } cached)
        {
            _loading = null;
            Take(cached);
            return;
        }

        _loadingSince = DateTime.UtcNow;
        _loading = Task.Run(() =>
        {
            var picture = Picture.Load(path, out var why);
            return (picture, why);
        });
    }

    private void TakeLoaded()
    {
        var (picture, why) = _loading!.Result;
        _loading = null;
        _dirty = true;
        if (picture is not null)
        {
            Take(picture);
            return;
        }

        // A file that is still being written is read again when its time moves (CheckFiles); the last image stays up.
        _message = why;
        _failedAt = Current is { } path ? Picture.WrittenAt(path) : default;
    }

    private void Take(Picture picture)
    {
        _cache.Remove(picture);
        _cache.RemoveAll(p => p.Path == picture.Path);
        _cache.Add(picture);
        if (_cache.Count > CachedPictures) _cache.RemoveAt(0);

        _picture = picture;
        _failedAt = default;
        // One size, one view: flipping between two versions of an image compares the same place in both.
        if (_view is null || (_view.PictureWidth, _view.PictureHeight) != (picture.Width, picture.Height))
        {
            _view = new PictureView(picture.Width, picture.Height);
        }
    }

    private Frame Area()
    {
        var (columns, rows) = _terminal.Size;
        return new Frame(_terminal, Math.Max(1, columns), Math.Max(1, rows - 1));
    }

    private void Handle(ConsoleInputEvent input)
    {
        if (input.Mouse is { } mouse)
        {
            HandleMouse(mouse, input.Modifiers);
            return;
        }

        var key = input.KeyChar?.Value;
        switch (input.Key)
        {
            case ConsoleKey.Escape:
            case ConsoleKey.C when input.Modifiers.HasFlag(ConsoleModifiers.Control):
                _done = true;
                return;
            case ConsoleKey.PageDown or ConsoleKey.Spacebar: Show(_index + 1); return;
            case ConsoleKey.PageUp or ConsoleKey.Backspace: Show(_index - 1); return;
            case ConsoleKey.LeftArrow: Move(-1, 0); return;
            case ConsoleKey.RightArrow: Move(1, 0); return;
            case ConsoleKey.UpArrow: Move(0, -1); return;
            case ConsoleKey.DownArrow: Move(0, 1); return;
        }

        switch (key)
        {
            case 'q': _done = true; break;
            case 'n' or ' ': Show(_index + 1); break;
            case 'p': Show(_index - 1); break;
            case 'f' or '0': Change((view, _) => view.Fit()); break;
            case '1': Change((view, area) => view.ZoomTo(1, area.PixelWidth, area.PixelHeight)); break;
            case '+' or '=': Change((view, area) => view.ZoomBy(Math.Sqrt(2), area.PixelWidth, area.PixelHeight)); break;
            case '-': Change((view, area) => view.ZoomBy(1 / Math.Sqrt(2), area.PixelWidth, area.PixelHeight)); break;
        }
    }

    private void Change(Action<PictureView, Frame> change)
    {
        if (_view is null) return;
        change(_view, Area());
        _dirty = true;
    }

    /// <summary>A tenth of the area a key press.</summary>
    private void Move(int x, int y) => Change((view, area)
        => view.Move(x * area.PixelWidth / 10.0, y * area.PixelHeight / 10.0, area.PixelWidth, area.PixelHeight));

    private void HandleMouse(MouseEvent mouse, ConsoleModifiers modifiers)
    {
        // Alt as well as Shift: Windows Terminal keeps the mouse to itself while Shift is down.
        if (mouse.Button is 64 or 65 && (modifiers & (ConsoleModifiers.Shift | ConsoleModifiers.Alt)) != 0)
        {
            Show(_index + (mouse.Button == 64 ? -1 : 1));
            return;
        }

        if (mouse.Button is 64 or 65)
        {
            Change((view, area) =>
            {
                // Mouse positions are in the terminal's own cell pixels; half blocks have fewer.
                var (sx, sy) = ((double)area.PixelWidth / (area.Columns * _terminal.CellSize.Width),
                    (double)area.PixelHeight / (area.Rows * _terminal.CellSize.Height));
                var place = view.Place(area.PixelWidth, area.PixelHeight);
                var (column, row, _, _) = area.CellsOf(place);
                var x = (mouse.X - column * _terminal.CellSize.Width) * sx;
                var y = (mouse.Y - row * _terminal.CellSize.Height) * sy;
                view.ZoomBy(mouse.Button == 64 ? Math.Sqrt(2) : 1 / Math.Sqrt(2), area.PixelWidth, area.PixelHeight,
                    (Math.Clamp(x, 0, place.Width), Math.Clamp(y, 0, place.Height)));
            });
            return;
        }

        if (mouse.IsRelease || mouse.Button != 0)
        {
            _drag = null;
            return;
        }

        if (mouse.IsMotion && _drag is { } from)
        {
            Change((view, area) => view.Move(from.X - mouse.X, from.Y - mouse.Y, area.PixelWidth, area.PixelHeight));
        }

        _drag = (mouse.X, mouse.Y);
    }

    private void Draw()
    {
        _dirty = false;
        var size = _terminal.Size;
        var area = Area();
        // One write, in a synchronized update: the terminal never shows the cleared screen between two images.
        var output = new StringWriter(CultureInfo.InvariantCulture);
        output.Write("\e[?2026h");

        Placement? place = null;
        if (_picture is { } picture && _view is { } view)
        {
            var at = view.Place(area.PixelWidth, area.PixelHeight);
            place = at;
            var cells = area.CellsOf(at);
            // Only an image of the same pixels in the same place covers the old one: one that ends inside the same last
            // cell leaves a strip of it.
            var drawnAt = (cells.Column, cells.Row, at.Width, at.Height);
            if (drawnAt != _drawnAt || size != _size) output.Write("\e[0m\e[2J");
            _drawnAt = drawnAt;
            output.Write($"\e[{cells.Row + 1};{cells.Column + 1}H");
            area.Paint(picture, at, output, cells.Column);
        }
        else if (size != _size)
        {
            output.Write("\e[0m\e[2J");
        }

        output.Write($"\e[0m\e[{size.Height};1H\e[2K\e[2m{StatusRow(StatusLine(place, area), size.Width)}\e[0m\e[?2026l");
        _size = size;

        _terminal.Flush();
        _terminal.OutputStream.Write(Encoding.UTF8.GetBytes(output.ToString()));
        _terminal.OutputStream.Flush();
    }

    /// <summary>The status line as it is written: a file's name is words, and the row is not filled to its last column.</summary>
    internal static string StatusRow(string status, int width) => VtText.Clip(VtText.Words(status), Math.Max(1, width - 1));

    private string StatusLine(Placement? place, Frame area)
    {
        if (Current is not { } path) return $"imgcat: waiting for images on channel {_channel.Name} (imgcat --pane <image>) · q close";

        var name = Path.GetFileName(path);
        var position = _files.Length > 1 ? $"{_index + 1}/{_files.Length} " : "";
        if (_message.Length > 0) return $"{position}{name}: {_message} · q close";
        if (_loading is not null || place is not { } at || _picture is null) return $"{position}{name}: loading";

        var zoom = (at.Zoom * 100).ToString(at.Zoom < 0.1 ? "0.0" : "0", CultureInfo.InvariantCulture);
        var flip = _files.Length > 1 ? " · n/p flip" : "";
        var blocks = area.Sixel ? "" : " · no sixel here, half blocks";
        return $"{position}{name} · {_picture.Width}x{_picture.Height} at {zoom}%{(_view!.Fitted ? " (fit)" : "")}{blocks}{flip} · f fit · 1 1:1 · +/- zoom · q close";
    }
}
