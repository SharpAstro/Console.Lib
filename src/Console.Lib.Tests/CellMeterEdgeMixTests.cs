using System.Text;
using DIR.Lib;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

/// <summary>
/// The edge cell of <see cref="CellMeter"/>'s background track (#154): under TrueColor a label or marker cell on the
/// fill's edge takes the track mixed toward the fill by the eighths covered. Sgr16 and None keep the half rule, pinned
/// here against strings recorded before the rule changed.
/// </summary>
public class CellMeterEdgeMixTests
{
    private static readonly string PinnedPath = Path.Combine(AppContext.BaseDirectory, "Golden", "CellMeterEdgeMix.pinned.txt");

    private static RGBAColor32 Rgb(int r, int g, int b) => new((byte)r, (byte)g, (byte)b, 0xff);

    private static string Escaped(string s) => s.Replace("\u001b", "\\e");

    /// <summary>Sgr16 and None, label over the edge cell for every rest 0..7 and a marker alone on it.</summary>
    private static string PinnedLines()
    {
        var fill = Rgb(0xd9, 0x77, 0x57);
        var track = Rgb(0x3a, 0x3a, 0x4c);
        var sb = new StringBuilder();
        foreach (var mode in new[] { ColorMode.Sgr16, ColorMode.None })
        {
            for (var rest = 0; rest < 8; rest++)
            {
                var line = new LineViewport(10, mode);
                CellMeter.Paint(line, new Rect<int>(0, 0, 10, 1), (8 + rest) / 80.0, null,
                    new VtStyle(fill, track), new VtStyle(track, track), new VtStyle(Rgb(0xff, 0xff, 0xff), track),
                    "13%", new VtStyle(Rgb(0xf2, 0xf2, 0xf2), default));
                sb.Append($"{mode} label rest {rest}: {Escaped(line.ToString())}\n");

                var marked = new LineViewport(10, mode);
                CellMeter.Paint(marked, new Rect<int>(0, 0, 10, 1), (8 + rest) / 80.0, 0.15,
                    new VtStyle(fill, track), new VtStyle(track, track), new VtStyle(Rgb(0xff, 0xff, 0xff), track));
                sb.Append($"{mode} marker rest {rest}: {Escaped(marked.ToString())}\n");
            }
        }

        return sb.ToString();
    }

    [Fact]
    public void Sgr16AndNone_PaintAsBeforeTheEdgeMix()
    {
        var actual = PinnedLines();
        var expected = File.Exists(PinnedPath) ? File.ReadAllText(PinnedPath) : "";
        if (expected.ReplaceLineEndings("\n") != actual)
        {
            var actualPath = Path.Combine(AppContext.BaseDirectory, "Golden", "CellMeterEdgeMix.pinned.actual.txt");
            File.WriteAllText(actualPath, actual);
            Assert.Fail($"Sgr16 and None edge cells no longer match the strings recorded at c75b377; today's are in {actualPath}");
        }
    }
}
