using System.Drawing;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class HatchRegionTests
{
    private static RenderPolyline Line(float x,float y,float a,float b)=>new(){Points=new(){new(x,y),new(a,b)}};
    private static RenderPolyline Box(float x,float y,float a,float b)=>new(){Closed=true,Points=new(){new(x,y),new(a,y),new(a,b),new(x,b)}};

    [Fact]
    public void FourIndependentLinesCreateRegionAndCrossingSplitsFace()
    {
        var paths=new[]{Line(0,0,100,0),Line(100,0,100,100),Line(100,100,0,100),Line(0,100,0,0),Line(50,-10,50,110)};
        var region=HatchRegionFinder.Find(paths,new(25,25))!;
        Assert.NotNull(region);Assert.Equal(50f,region.Outer.Max(p=>p.X),3);
        Assert.Null(HatchRegionFinder.Find(paths,new(150,150)));
    }

    [Fact]
    public void HolesAreExcludedByPatternAndSolidTriangulation()
    {
        var region=HatchRegionFinder.Find(new[]{Box(0,0,100,100),Box(30,30,70,70)},new(10,10))!;
        Assert.Single(region.Holes);
        var hatch=new HatchItem{Region=region.Outer,Holes=region.Holes,Pattern=PatHatchPatterns.Horizontal(10)};
        Assert.False(hatch.Contains(new(50,50)));
        Assert.All(hatch.Segments(1),s=>Assert.False(s.A.Y>30&&s.A.Y<70&&Math.Min(s.A.X,s.B.X)<70&&Math.Max(s.A.X,s.B.X)>30));
        double area=HatchRegionFinder.Triangles(hatch).Sum(t=>Math.Abs(((double)t[1].X-t[0].X)*(t[2].Y-t[0].Y)-((double)t[1].Y-t[0].Y)*(t[2].X-t[0].X))/2);
        Assert.Equal(8400d,area,3);
    }
}
