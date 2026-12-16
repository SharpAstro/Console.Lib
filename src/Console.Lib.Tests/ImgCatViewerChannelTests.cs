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
}
