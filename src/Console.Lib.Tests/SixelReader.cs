using System.Text.RegularExpressions;

namespace Console.Lib.Tests;

/// <summary>A sixel image read back as a terminal would: the percentages painted, and where nothing is.</summary>
internal sealed partial record SixelReader(int Width, int Height, int Colours, (int Red, int Green, int Blue)?[] Pixels)
{
    public (int Red, int Green, int Blue)? this[int x, int y] => Pixels[y * Width + x];

    [GeneratedRegex("""^\eP0;1q"1;1;(?<width>\d+);(?<height>\d+)(?<body>[^\e]*)\e\\$""")]
    private static partial Regex Whole();

    [GeneratedRegex(@"#(?<define>\d+);2;(?<r>\d+);(?<g>\d+);(?<b>\d+)|#(?<use>\d+)|!(?<count>\d+)(?<run>[?-~])|(?<one>[?-~])|(?<move>[$-])")]
    private static partial Regex Tokens();

    public static SixelReader Read(string sixel)
    {
        var whole = Whole().Match(sixel);
        if (!whole.Success) throw new FormatException("not one whole sixel image");
        var (width, height) = (int.Parse(whole.Groups["width"].Value), int.Parse(whole.Groups["height"].Value));
        var pixels = new (int, int, int)?[width * height];
        var palette = new Dictionary<int, (int, int, int)>();
        var body = whole.Groups["body"].Value;
        var (x, y, colour, read) = (0, 0, -1, 0);
        foreach (Match token in Tokens().Matches(body))
        {
            if (token.Index != read) throw new FormatException($"unknown data at {read}");
            read += token.Length;
            int Number(string name) => int.Parse(token.Groups[name].Value);
            if (token.Groups["define"].Success) palette.Add(Number("define"), (Number("r"), Number("g"), Number("b")));
            else if (token.Groups["use"].Success) colour = Number("use");
            else if (token.Groups["move"].Success) (x, y) = (0, token.Value == "-" ? y + 6 : y);
            else
            {
                var bits = token.Value[^1] - '?';
                for (var end = x + (token.Groups["count"].Success ? Number("count") : 1); x < end; x++)
                {
                    for (var row = 0; row < 6; row++)
                    {
                        if ((bits >> row & 1) == 0) continue;
                        // Throws past the right edge or the last row, which a terminal would show or clip.
                        if (x >= width || y + row >= height) throw new FormatException($"paints outside, at {x},{y + row}");
                        if (pixels[(y + row) * width + x] is not null) throw new FormatException($"paints {x},{y + row} twice");
                        pixels[(y + row) * width + x] = palette[colour];
                    }
                }
            }
        }

        if (read != body.Length) throw new FormatException($"unknown data at {read}");
        return new SixelReader(width, height, palette.Count, pixels);
    }
}
