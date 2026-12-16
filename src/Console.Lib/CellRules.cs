using System.Collections.Immutable;
using DIR.Lib;

namespace Console.Lib;

/// <summary>The three cell-only rules, judged over the facts the recorder kept. Findings are in cells; tolerance is 0.</summary>
internal static class CellRules
{
    public static ImmutableArray<CellWireframeFinding> Judge(CellWireframeFrame frame, CellWireframeRules rules)
    {
        var facts = frame.Facts;
        var found = ImmutableArray.CreateBuilder<CellWireframeFinding>();
        var wf = frame.Frame;
        if (rules.HasFlag(CellWireframeRules.NothingRecorded) && frame.CellsWritten > 0
            && wf.Texts.Length == 0 && wf.Fills.Length == 0 && wf.Regions.Length == 0 && !facts.Any(f => f.Bordered))
        {
            found.Add(new CellWireframeFinding(CellWireframeRules.NothingRecorded,
                $"{frame.CellsWritten} cell(s) were written but the frame recorded no text, fill or region, so nothing was judged",
                wf.Bounds));
        }

        for (var i = 0; i < facts.Length; i++)
        {
            var f = facts[i];
            var box = new RectF32(f.Bounds.X, f.Bounds.Y, f.Bounds.Width, f.Bounds.Height);

            if (rules.HasFlag(CellWireframeRules.DoubledRow) && f.IsText && f.OwnFill && f.TextLength > 0 && f.Clipped.Height > 1)
            {
                found.Add(new CellWireframeFinding(CellWireframeRules.DoubledRow,
                    $"one-line text is arranged {f.Clipped.Height} rows tall; rows other than {f.Row} are empty inside its fill", box));
            }

            // A scroll viewport's room is for what it scrolls (#78), and a container a viewport cuts may hold the rest of its content in the rows that are not there (#108).
            if (rules.HasFlag(CellWireframeRules.EmptyRows) && !f.IsText && f.OwnFill && f.FillPainted && !f.Scrolls && !f.RowsCut
                && SingleContentRow(facts, i) is { } contentRow
                && f.Clipped.Height > 1 + f.PaddingRows + f.BorderRows)
            {
                var empty = f.Clipped.Height - 1 - f.BorderRows;
                found.Add(new CellWireframeFinding(CellWireframeRules.EmptyRows,
                    $"a filled container is arranged {f.Clipped.Height} rows tall but its content sits on row {contentRow} only; {empty} row(s) are empty inside its fill (own vertical padding {f.PaddingRows} row(s), visible border {f.BorderRows} row(s))",
                    // Where is the clipped rect (what a person sees), unlike the rules above that report the arranged box.
                    new RectF32(f.Clipped.X, f.Clipped.Y, f.Clipped.Width, f.Clipped.Height)));
            }

            // A leaf that paints its own content on its fill (an icon's glyph, a field) holds what it shows, as a label inside it would:
            // a button group's icon segment, one row on its own fill, is a button, not a bar (pilot #1071).
            // A host-drawn Fill leaf is exempt too, on purpose: the recorder cannot tell whether drawFill wrote anything, and HoldsContent
            // already treats a Fill descendant as content, so a bar drawn that way is not reported here.
            if (rules.HasFlag(CellWireframeRules.SolidStrip) && !f.IsText && !f.PaintsContent && f.OwnFill && f.FillPainted && !f.ThinFill
                // One row as arranged: a card of several rows a scroll viewport cuts down to its edge is not a bar (#108).
                && f.Clipped.Height == 1 && !f.RowsCut && f.Clipped.Width > 0 && f.Clipped.Width == ContainerWidth(facts, i, wf)
                && !HoldsContent(facts, i))
            {
                found.Add(new CellWireframeFinding(CellWireframeRules.SolidStrip,
                    $"a filled node one row tall and {f.Clipped.Width} cells wide holds nothing and is painted solid; a rule should be a thin line, not a bar",
                    new RectF32(f.Clipped.X, f.Clipped.Y, f.Clipped.Width, f.Clipped.Height)));
            }

            if (rules.HasFlag(CellWireframeRules.VanishedFill) && f.OwnFill && !f.FillPainted)
            {
                found.Add(new CellWireframeFinding(CellWireframeRules.VanishedFill,
                    "a filled node is arranged but paints no cell", box));
            }

            if (rules.HasFlag(CellWireframeRules.CutWithRoom) && f.IsText && f.PaintedLength < f.TextLength
                && RoomToTheRight(facts, i) is { } room)
            {
                found.Add(new CellWireframeFinding(CellWireframeRules.CutWithRoom,
                    $"text is cut ({f.PaintedLength} of {f.TextLength} cells) while {room.Width} free cell(s) remain to its right in its container",
                    new RectF32(room.X, f.Row, room.Width, 1f)));
            }
        }

        return found.ToImmutable();
    }

    /// <summary>The one row every descendant of fact <paramref name="index"/> occupies, or null when it has none, they span several rows, or one is a scroll viewport of several rows.</summary>
    private static int? SingleContentRow(ImmutableArray<CellFact> facts, int index)
    {
        var depth = facts[index].Depth;
        int? row = null;
        for (var j = index + 1; j < facts.Length && facts[j].Depth > depth; j++)
        {
            var d = facts[j];
            if (d.Scrolls && d.Clipped.Height > 1)
            {
                // The rows are the viewport's to fill, however few lines it holds now.
                return null;
            }

            int top, bottom;
            if (d.IsText)
            {
                if (d.Row < 0)
                {
                    // The text leaf never painted (TextFact was not called), so it has no row: it is not content.
                    continue;
                }

                top = d.Row;
                bottom = d.Row + 1;
            }
            else if (d.PaintsContent || (d.OwnFill && d.FillPainted))
            {
                top = d.Clipped.Y;
                bottom = d.Clipped.Bottom;
            }
            else
            {
                continue;
            }

            if (bottom - top != 1 || (row is { } r && r != top))
            {
                return null;
            }

            row = top;
        }

        return row;
    }

    /// <summary>The clipped width of the nearest enclosing fact, or the frame width when there is none.</summary>
    private static int ContainerWidth(ImmutableArray<CellFact> facts, int index, WireframeFrame wf)
    {
        for (var j = index - 1; j >= 0; j--)
        {
            if (facts[j].Depth < facts[index].Depth)
            {
                return facts[j].Clipped.Width;
            }
        }

        return (int)wf.Bounds.Width;
    }

    /// <summary>Whether any descendant of fact <paramref name="index"/> is text with a row, paints content, or has its own painted fill.</summary>
    private static bool HoldsContent(ImmutableArray<CellFact> facts, int index)
    {
        var depth = facts[index].Depth;
        for (var j = index + 1; j < facts.Length && facts[j].Depth > depth; j++)
        {
            var d = facts[j];
            if ((d.IsText && d.Row >= 0) || d.PaintsContent || (d.OwnFill && d.FillPainted))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The indices of the facts enclosing fact <paramref name="index"/>: walking back, each strictly shallower fact is an ancestor.</summary>
    private static HashSet<int> AncestorsOf(ImmutableArray<CellFact> facts, int index)
    {
        var ancestors = new HashSet<int>();
        var depth = facts[index].Depth;
        for (var j = index - 1; j >= 0 && depth > 0; j--)
        {
            if (facts[j].Depth < depth)
            {
                ancestors.Add(j);
                depth = facts[j].Depth;
            }
        }

        return ancestors;
    }

    /// <summary>The free cells right of text on its row inside the nearest enclosing container, or null when there are none.</summary>
    private static Rect<int>? RoomToTheRight(ImmutableArray<CellFact> facts, int index)
    {
        var f = facts[index];
        var container = -1;
        for (var j = index - 1; j >= 0; j--)
        {
            if (facts[j].Depth < f.Depth)
            {
                container = j;
                break;
            }
        }

        if (container < 0)
        {
            return null;
        }

        // Up to the container's content edge: its right border column and right padding are its inset, not room the text could have had (pilot #1215).
        var from = f.Clipped.Right;
        var to = Math.Min(facts[container].Clipped.Right, facts[container].Bounds.Right - facts[container].BorderColumns - facts[container].PaddingColumns);
        if (to <= from || f.Row < facts[container].Clipped.Y || f.Row >= facts[container].Clipped.Bottom)
        {
            return null;
        }

        // Any other arranged thing that paints in the span takes the room: text, a painted fill (a Box
        // swatch or a node's own background), or a non-text leaf such as an icon or a text input. Ancestors
        // are skipped (the container's own fill is the ground the label sits on, not a neighbour).
        var ancestors = AncestorsOf(facts, index);
        for (var j = 0; j < facts.Length; j++)
        {
            if (j == index || ancestors.Contains(j))
            {
                continue;
            }

            var other = facts[j];
            var paints = other.IsText || (other.OwnFill && other.FillPainted) || other.PaintsContent;
            if (paints && other.Clipped.Y <= f.Row && other.Clipped.Bottom > f.Row
                && other.Clipped.X < to && other.Clipped.Right > from)
            {
                return null;
            }
        }

        return new Rect<int>(from, f.Row, to - from, 1);
    }
}
