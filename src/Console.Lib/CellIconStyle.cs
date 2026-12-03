namespace Console.Lib;

/// <summary>
/// How a terminal spells a named icon (<see cref="DIR.Lib.Layout.Content.Icon"/>), read from
/// <see cref="ITerminalViewport.IconStyle"/>.
/// </summary>
public enum CellIconStyle
{
    /// <summary>
    /// The default: one-colour characters that the common terminal faces carry, drawn in the cell's pen like every other mark
    /// (see <c>CellLayout.IconGlyph</c> for why each one was chosen).
    /// </summary>
    Plain,

    /// <summary>
    /// The host's choice for a terminal it knows draws emoji two cells wide: the kinds a person presses in a bar (the pin, open
    /// in page, the bell) become their emoji, and every other kind keeps its plain glyph. A terminal draws an emoji in its own
    /// colours, so these marks do not follow the palette. An icon given fewer than two columns keeps its plain glyph, since
    /// half an emoji is no mark at all.
    /// </summary>
    Emoji,
}
