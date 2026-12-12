using System.Text;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class VtTextTests
{
    [Theory]
    [InlineData("abc", 3)]
    [InlineData("", 0)]
    [InlineData("日本語", 6)]          // CJK, East Asian Wide
    [InlineData("ＡＢ", 4)]            // fullwidth Latin
    [InlineData("한글", 4)]             // Hangul syllables
    [InlineData("e\u0301", 1)]          // e and a combining acute: one column
    [InlineData("💬⏳📅🔄", 8)]         // the status line's icons, U+23F3 among them
    [InlineData("⏱", 1)]               // U+23F1 defaults to text presentation: one column
    [InlineData("🌡", 1)]               // U+1F321 is N in EastAsianWidth.txt, though above U+1F300
    [InlineData("🮂", 1)]               // Symbols for Legacy Computing (U+1FB82): one column
    [InlineData("…┃░▒▓█▁", 7)]         // ellipsis (Ambiguous), box drawing and blocks
    [InlineData("a\u200Db", 2)]         // zero-width joiner
    [InlineData("\u2764\uFE0F", 1)]     // a variation selector does not widen a text-default character
    [InlineData("\u00AD", 1)]           // soft hyphen, as wcwidth counts it
    public void Width_CountsColumns(string text, int expected) => VtText.Width(text).ShouldBe(expected);

    [Theory]
    [InlineData("\e[31mred\e[0m", 3)]                                   // SGR
    [InlineData("\e[38;2;255;0;135;49mx\e[0m", 1)]                       // truecolor SGR
    [InlineData("\e]8;;https://example.com\aLink\e]8;;\a", 4)]           // OSC 8, BEL-terminated
    [InlineData("\e]8;;file:///C:/x\e\\Link\e]8;;\e\\", 4)]               // OSC 8, ST-terminated
    [InlineData("a\ePq#0;2;0;0;0#0!10~-\e\\b", 2)]                       // a Sixel image (DCS) takes no columns here
    [InlineData("\e(Bx\e7y\e8", 2)]                                     // short escapes
    [InlineData("a\tb\rc\a", 3)]                                        // C0 controls take none
    [InlineData("x\e", 1)]                                              // a lone ESC at the end
    public void Width_SkipsEscapesAndControls(string text, int expected) => VtText.Width(text).ShouldBe(expected);

    [Fact]
    public void Width_ALoneSurrogateTakesNoColumn() => VtText.Width("a\uD83Db").ShouldBe(2);

    [Fact]
    public void RuneWidth_ZeroOneTwo()
    {
        VtText.RuneWidth(new Rune('a')).ShouldBe(1);
        VtText.RuneWidth(new Rune(0x0301)).ShouldBe(0);
        VtText.RuneWidth(new Rune(0x4E00)).ShouldBe(2);
        VtText.RuneWidth(new Rune(0x1F4AC)).ShouldBe(2);
        VtText.RuneWidth(new Rune(0x0007)).ShouldBe(0);
    }

    [Fact]
    public void Clip_LeavesTextThatFitsAlone()
    {
        const string text = "\e[32mfits\e[0m";
        VtText.Clip(text, 4).ShouldBeSameAs(text);
        VtText.Clip(text, 40).ShouldBeSameAs(text);
    }

    [Fact]
    public void Clip_CutsPlainTextAndAddsTheEllipsis_WithNoEscapes()
    {
        VtText.Clip("abcdefgh", 5).ShouldBe("abcd…");
        VtText.Width(VtText.Clip("abcdefgh", 5)).ShouldBe(5);
    }

    [Fact]
    public void Clip_ResetsTheStyleInForceAtTheCut()
        => VtText.Clip("ok \e[31mdanger zone", 8).ShouldBe("ok \e[31mdang…\e[0m");

    [Fact]
    public void Clip_AddsNoResetWhenTheStyleWasAlreadyEnded()
        => VtText.Clip("\e[31mred\e[0m plain text", 8).ShouldBe("\e[31mred\e[0m pla…");

    [Fact]
    public void Clip_ClosesAHyperlinkOpenAtTheCut()
    {
        var open = Osc8.Open("https://example.com");
        VtText.Clip($"{open}a long link text{Osc8.Close}", 6).ShouldBe($"{open}a lon…{Osc8.Close}");
    }

    [Fact]
    public void Clip_ClosesAnStTerminatedLinkWithTheLibrarysClose()
        => VtText.Clip("\e]8;;file:///x\e\\folder name\e]8;;\e\\", 4).ShouldBe($"\e]8;;file:///x\e\\fol…{Osc8.Close}");

    [Fact]
    public void Clip_LeavesAWideCharacterOutWholeRatherThanSplittingIt()
    {
        // "ab" then a two-column character: 4 columns leave room for "ab" and the ellipsis, not for 日 too.
        var clipped = VtText.Clip("ab日本", 4);
        clipped.ShouldBe("ab…");
        VtText.Width(clipped).ShouldBe(3);
    }

    [Fact]
    public void Clip_KeepsAZeroWidthMarkWithItsLetter() => VtText.Clip("e\u0301xyz", 3).ShouldBe("e\u0301x…");

    [Fact]
    public void Clip_DropsAnEllipsisWiderThanTheRoom() => VtText.Clip("abcdef", 2, "...").ShouldBe("ab");

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Clip_NoColumnsIsEmpty(int columns) => VtText.Clip("abc", columns).ShouldBe("");

    [Fact]
    public void Clip_TakesAnyEllipsis() => VtText.Clip("abcdef", 4, "~").ShouldBe("abc~");

    [Fact]
    public void BoldConstants_AreThePenAttributeCellBufferReads()
    {
        var buffer = new CellBuffer();
        buffer.Resize(4, 1);
        buffer.Write($"{VtStyle.BoldOn}a{VtStyle.BoldOff}b");
        buffer.BackAt(0, 0).Bold.ShouldBeTrue();
        buffer.BackAt(1, 0).Bold.ShouldBeFalse();
    }
}

public class LineViewportTests
{
    [Fact]
    public void CollectsWhatIsPaintedAsAString()
    {
        var line = new LineViewport(8, ColorMode.None);
        line.SetCursorPosition(0, 0);
        line.Write("ab");
        line.SetCursorPosition(4, 0);   // ahead: the gap is padded
        line.Write("cd");
        line.ToString().ShouldBe("ab  cd");
        line.Size.ShouldBe((8, 1));
    }

    [Fact]
    public void CountsColumnsWithoutTheEscapes()
    {
        var line = new LineViewport(10);
        line.Write("\e[32mab\e[0m");
        line.SetCursorPosition(3, 0);
        line.Write("c");
        line.ToString().ShouldBe("\e[32mab\e[0m c");
    }

    [Fact]
    public void RefusesToGoBackOrToAnotherRow()
    {
        var line = new LineViewport(10);
        line.Write("abc");
        Should.Throw<InvalidOperationException>(() => line.SetCursorPosition(1, 0));
        Should.Throw<ArgumentOutOfRangeException>(() => line.SetCursorPosition(5, 1));
        Should.Throw<NotSupportedException>(() => line.WriteLine("x"));
    }

    [Fact]
    public void ANegativeWidthIsRefused() => Should.Throw<ArgumentOutOfRangeException>(() => new LineViewport(-1));

    [Fact]
    public void PaintingMetersIntoALine_SkipsEscapesPadsTheGapAndRefusesGoingBack()
    {
        var fill = new VtStyle(SgrColor.Green, SgrColor.Black);
        var track = new VtStyle(SgrColor.Black, SgrColor.Black);
        var marker = new VtStyle(SgrColor.White, SgrColor.Black);
        var line = new LineViewport(20);
        CellMeter.Paint(line, new DIR.Lib.Rect<int>(0, 0, 6, 1), 0.5, null, fill, track, marker);
        var first = line.ToString();
        VtText.Width(first).ShouldBe(6);
        first.ShouldContain("\e[");

        CellMeter.Paint(line, new DIR.Lib.Rect<int>(12, 0, 6, 1), 0.5, null, fill, track, marker);
        var both = line.ToString();
        VtText.Width(both).ShouldBe(18);                       // 6 + a 6-column gap + 6, escapes taking none
        both.ShouldStartWith(first);
        both.Substring(first.Length, 6).ShouldBe("      ");    // the gap is plain spaces

        Should.Throw<InvalidOperationException>(
            () => CellMeter.Paint(line, new DIR.Lib.Rect<int>(12, 0, 6, 1), 0.5, null, fill, track, marker));
    }
}
