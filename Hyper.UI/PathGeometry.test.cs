namespace Hyper.Tests;

public sealed class PathGeometryTests
{
    [Fact]
    public void ProgressMeasuresDistanceAndFollowsTheOutgoingTangent()
    {
        var path = PathGeometry.Begin(0, 0).LineTo(3, 0).LineTo(3, 7);
        Assert.Equal((3d, 0d, 90d), path.Sample(.3));
        Assert.Equal((3d, 2d, 90d), path.Sample(.5));
        Assert.Equal((3d, 7d, 90d), path.Sample(1));
        var curve = path.QuadraticTo(3, 9, 5, 9);
        Assert.Equal(10d, path.Length);
        Assert.Equal(5d, curve.Sample(1).X);
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.Sample(-1));
        Assert.Throws<ArgumentException>(() => path.LineTo(3, 7));
    }
}
