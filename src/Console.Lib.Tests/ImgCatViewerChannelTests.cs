using ImgCat;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class ImgCatViewerChannelTests
{
    [Theory]
    [InlineData("b109c6cd-3fa9-4afb-a748-9c7b2cc18404", "b109c6cd-3fa9-4afb-a748-9c7b2cc18404")]
    [InlineData(null, "default")]
    [InlineData("", "default")]
    [InlineData("../elsewhere", "default")]
    public void OfThisPane_IsTheTerminalsIdOfThePane_ElseTheSharedOne(string? wtSession, string expected)
    {
        ViewerChannel.OfThisPane(wtSession).ShouldBe(expected);
        expected.AsSpan().IndexOfAnyExcept(ViewerChannel.NameCharacters).ShouldBe(-1);
    }

    [Fact]
    public void TwoChannels_HaveAViewerEach_AndOneHasOnlyOne()
    {
        var (one, other) = (new ViewerChannel($"test-{Guid.NewGuid()}"), new ViewerChannel($"test-{Guid.NewGuid()}"));
        one.IsOpen.ShouldBeFalse();
        using (one.TryOpen().ShouldNotBeNull())
        {
            one.IsOpen.ShouldBeTrue();
            one.TryOpen().ShouldBeNull();
            other.IsOpen.ShouldBeFalse();
        }

        one.IsOpen.ShouldBeFalse();
    }

    [Fact]
    public void Add_PutsNewImagesAtTheEnd_AndNoneTwice()
    {
        var channel = new ViewerChannel($"test-{Guid.NewGuid()}");
        try
        {
            channel.Send(["a.png", "b.png"]);
            channel.Add(["b.png", "c.png"]);
            channel.Read().Files.ShouldBe(["a.png", "b.png", "c.png"]);
        }
        finally
        {
            channel.Forget();
        }
    }

    [Fact]
    public void Send_TakesThePlaceOfWhatWasSentBefore()
    {
        var channel = new ViewerChannel($"test-{Guid.NewGuid()}");
        try
        {
            channel.Send(["a.png"]);
            channel.Send(["b.png"]);
            channel.Read().Files.ShouldBe(["b.png"]);
        }
        finally
        {
            channel.Forget();
        }
    }

    [Fact]
    public void AskToClose_IsAListWithNothingInIt_WhichIsNotTheSameAsNoList()
    {
        var channel = new ViewerChannel($"test-{Guid.NewGuid()}");
        try
        {
            channel.Read().Stamp.ShouldBe(default);
            channel.Send(["a.png"]);
            channel.AskToClose();
            var (files, stamp) = channel.Read();
            files.ShouldBeEmpty();
            stamp.ShouldNotBe(default);

            // Images sent after that are shown, by the next viewer or by one that has not looked yet.
            channel.Send(["b.png"]);
            channel.Read().Files.ShouldBe(["b.png"]);
        }
        finally
        {
            channel.Forget();
        }

        channel.Read().Stamp.ShouldBe(default);
    }

    [Theory]
    [InlineData("focused", true)]
    [InlineData("focused\n", true)]
    [InlineData("blurred", false)]
    [InlineData("unknown", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SaysFocused_IsWhatTheFileSays_AndNoFileSaysNo(string? text, bool expected)
    {
        var file = Path.Combine(Path.GetTempPath(), $"imgcat-test-{Guid.NewGuid()}");
        try
        {
            if (text is not null) File.WriteAllText(file, text);
            TerminalTab.SaysFocused(file).ShouldBe(expected);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Self_IsTheProgramsFile_OrTheHostWithItsDll()
    {
        var (folder, tool) = (Path.Combine("x", "tools"), Path.Combine("x", "imgcat.exe"));
        WindowsTerminalSplit.Self(tool, folder).ShouldBe([tool]);
        WindowsTerminalSplit.Self(Path.Combine("sdk", "dotnet.exe"), folder)
            .ShouldBe([Path.Combine("sdk", "dotnet.exe"), Path.Combine(folder, "imgcat.dll")]);
    }

    [Theory]
    [InlineData("◐ Behavior differences between two sessions", "◑ Behavior differences between two sessions", true)]
    [InlineData("SharpAstro.AppShell.dll version mismatch", "✳ SharpAstro.AppShell.dll version mismatch", true)]
    [InlineData("PowerShell", "imgcat", false)]
    [InlineData("", "", false)]
    [InlineData("✳", "◐", false)]
    public void SameTitle_IgnoresTheMarkInFront(string window, string console, bool same)
        => TerminalTab.SameTitle(window, console).ShouldBe(same);
}
