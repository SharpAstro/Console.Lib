namespace ImgCat;

/// <summary>Where a picture is drawn: the part of it from (<paramref name="Left"/>, <paramref name="Top"/>) in its own pixels,
/// at <paramref name="Zoom"/>, over <paramref name="Width"/> by <paramref name="Height"/> pixels of the terminal.</summary>
internal readonly record struct Placement(double Left, double Top, double Zoom, int Width, int Height);

/// <summary>
/// What part of a picture is looked at: fitted, or a zoom about a centre. It knows sizes only, no pixels and no terminal.
/// </summary>
internal sealed class PictureView(int pictureWidth, int pictureHeight)
{
    private const double SmallestZoom = 1.0 / 64, LargestZoom = 32;

    private double _zoom = 1;
    private double _centreX = pictureWidth / 2.0, _centreY = pictureHeight / 2.0;

    public int PictureWidth => pictureWidth;
    public int PictureHeight => pictureHeight;

    /// <summary>The whole picture, as large as the area allows and never enlarged.</summary>
    public bool Fitted { get; private set; } = true;

    private double FitZoom(int width, int height)
        => Math.Min(1, Math.Min((double)width / pictureWidth, (double)height / pictureHeight));

    public Placement Place(int width, int height)
    {
        var zoom = Fitted ? FitZoom(width, height) : _zoom;
        var (w, left, centreX) = Axis(_centreX, pictureWidth, width, zoom);
        var (h, top, centreY) = Axis(_centreY, pictureHeight, height, zoom);
        // Kept inside the picture, so a move past an edge does not have to be undone before the next one shows.
        (_centreX, _centreY) = (centreX, centreY);
        return new Placement(left, top, zoom, w, h);
    }

    private static (int Length, double Start, double Centre) Axis(double centre, int picture, int area, double zoom)
    {
        var length = Math.Clamp((int)Math.Round(picture * zoom), 1, area);
        var seen = Math.Min(picture, length / zoom);
        var start = Math.Clamp(centre - seen / 2, 0, picture - seen);
        return (length, start, start + seen / 2);
    }

    public void Fit() => Fitted = true;

    /// <summary>Sets the zoom, keeping the picture's point under <paramref name="at"/> of the drawn
    /// part where it is; its middle when none is given.</summary>
    public void ZoomTo(double zoom, int width, int height, (double X, double Y)? at = null)
    {
        var now = Place(width, height);
        zoom = Math.Clamp(zoom, SmallestZoom, LargestZoom);
        var (x, y) = at ?? (now.Width / 2.0, now.Height / 2.0);
        var (pointX, pointY) = (now.Left + x / now.Zoom, now.Top + y / now.Zoom);
        _zoom = zoom;
        Fitted = false;
        // The drawn part can grow with the zoom until it fills the area, so the point is kept relative to its middle.
        _centreX = pointX + (now.Width / 2.0 - x) / zoom;
        _centreY = pointY + (now.Height / 2.0 - y) / zoom;
        Place(width, height);
    }

    public void ZoomBy(double factor, int width, int height, (double X, double Y)? at = null)
        => ZoomTo(Place(width, height).Zoom * factor, width, height, at);

    /// <summary>Moves the view by terminal pixels.</summary>
    public void Move(double dx, double dy, int width, int height)
    {
        var zoom = Place(width, height).Zoom;
        _centreX += dx / zoom;
        _centreY += dy / zoom;
        Place(width, height);
    }
}
