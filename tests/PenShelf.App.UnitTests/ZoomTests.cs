using PenShelf.App.ViewModels;

namespace PenShelf.App.UnitTests;

public sealed class ZoomTests
{
    [Theory]
    [InlineData(0.5, 1.0)]
    [InlineData(1.0, 1.0)]
    [InlineData(1.24, 1.1)]
    [InlineData(1.25, 1.25)]
    [InlineData(1.8, 1.75)]
    [InlineData(2.25, 2.0)]
    public void SnapZoom_PicksTheNearestStepBelow(double scale, double expected) =>
        Assert.Equal(expected, MainWindowViewModel.SnapZoom(scale));
}
