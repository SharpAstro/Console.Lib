using System.Text;
using DIR.Lib;

namespace Console.Lib;

/// <summary>Shared cell-writing for the one-line painters (<see cref="CellMeter"/>, <see cref="CellGauge"/>).</summary>
internal static class CellRows
{
    /// <summary>
    /// Builds one line for the columns of <paramref name="rect"/> that lie inside the viewport (a reset, then per
    /// cell the pen and glyph from <paramref name="cell"/>, called with the column index within the rect, then a
    /// reset) and writes it on every row of the rect that lies inside the viewport.
    /// </summary>
    public static void Write(ITerminalViewport viewport, Rect<int> rect, Func<int, (string Pen, char Glyph)> cell)
    {
        var (vw, vh) = viewport.Size;
        var x0 = Math.Max(0, rect.X);
        var x1 = Math.Min(rect.Right, vw);
        if (x1 <= x0)
        {
            return;
        }

        var line = new StringBuilder();
        line.Append(VtStyle.Reset);
        for (var x = x0; x < x1; x++)
        {
            var (pen, glyph) = cell(x - rect.X);
            line.Append(pen).Append(glyph);
        }

        line.Append(VtStyle.Reset);
        var text = line.ToString();
        for (var row = Math.Max(0, rect.Y); row < Math.Min(rect.Bottom, vh); row++)
        {
            viewport.SetCursorPosition(x0, row);
            viewport.Write(text);
        }
    }
}
