using ImgCat;
using Shouldly;
using Xunit;

namespace Console.Lib.Tests;

public class ImgCatPictureViewTests
{
    [Fact]
    public void Fitted_ShowsTheWholePicture_AndEnlargesNothing()
    {
        new PictureView(2000, 1000).Place(500, 500).ShouldBe(new Placement(0, 0, 0.25, 500, 250));
        new PictureView(16, 16).Place(500, 500).ShouldBe(new Placement(0, 0, 1, 16, 16));
    }

    [Fact]
    public void OneToOne_ShowsTheMiddle()
    {
        var view = new PictureView(2000, 1000);
        view.ZoomTo(1, 500, 400);
        view.Place(500, 400).ShouldBe(new Placement(750, 300, 1, 500, 400));
    }

    [Fact]
    public void ZoomAtAPoint_KeepsThatPointOfThePicture()
    {
        var view = new PictureView(4000, 4000);
        view.ZoomTo(1, 500, 500);
        var before = view.Place(500, 500);
        view.ZoomBy(2, 500, 500, (100, 400));
        var after = view.Place(500, 500);
        (after.Left + 100 / after.Zoom).ShouldBe(before.Left + 100 / before.Zoom, 1e-6);
        (after.Top + 400 / after.Zoom).ShouldBe(before.Top + 400 / before.Zoom, 1e-6);
    }

    [Fact]
    public void AMovePastTheEdge_StopsThere_AndTheNextOneBackShowsAtOnce()
    {
        var view = new PictureView(1000, 1000);
        view.ZoomTo(1, 200, 200);
        view.Move(-5000, 5000, 200, 200);
        view.Place(200, 200).ShouldBe(new Placement(0, 800, 1, 200, 200));
        view.Move(10, -10, 200, 200);
        view.Place(200, 200).ShouldBe(new Placement(10, 790, 1, 200, 200));
    }

    [Fact]
    public void AnAreaThatShrinks_KeepsTheViewInsideThePicture()
    {
        var view = new PictureView(300, 300);
        view.ZoomTo(1, 200, 200);
        view.Move(500, 500, 200, 200);
        view.Place(100, 50).ShouldBe(new Placement(150, 175, 1, 100, 50));
        view.Place(900, 900).ShouldBe(new Placement(0, 0, 1, 300, 300));
    }
}
