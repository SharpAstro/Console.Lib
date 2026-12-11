namespace Console.Lib;

/// <summary>The one place the left-eighth block glyph is chosen, for <see cref="CellLayout"/> and <see cref="CellMeter"/>.</summary>
internal static class BlockGlyphs
{
    /// <summary>
    /// The block whose LEFT <paramref name="eighths"/>/8 of the cell is ink: U+258F (1/8) through U+2589 (7/8).
    /// 8 gives the full block U+2588; 0 or less gives a space.
    /// </summary>
    public static char LeftEighths(int eighths)
        => eighths <= 0 ? ' ' : eighths >= 8 ? '\u2588' : (char)(0x2590 - eighths);
}
