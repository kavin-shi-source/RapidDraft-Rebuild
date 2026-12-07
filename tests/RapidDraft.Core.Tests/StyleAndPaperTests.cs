using System.Drawing;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Export;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Serialization;
using Xunit;

namespace RapidDraft.Core.Tests;

public class StyleAndPaperTests
{
    [Fact]
    public void DisplayUnitAndPrecisionDoNotChangeGeometry()
    {
        var item=new DimensionItem{First=new(0,0),Second=new(1234.5f,0),LinePosition=new(0,500)};
        var style=new DimensionStyle{DisplayUnit="m",Precision=3,ArrowType=2};
        var g=DimensionGeometry.Compute(item,style);
        Assert.Equal(1234.5f,g.Value);
        Assert.Equal("1.235 m",g.Text);
        Assert.Empty(g.Arrows);
        Assert.Equal(5,g.Lines.Count);
        style.ArrowType=1;
        Assert.Equal(32,DimensionGeometry.Compute(item,style).Arrows.Count);
        var project=ProjectSerializer.Deserialize(ProjectSerializer.Serialize(new ProjectFile{DimensionStyle=style}));
        Assert.Equal("m",project.DimensionStyle!.DisplayUnit);
        Assert.Equal(3,project.DimensionStyle.Precision);
    }

    [Fact]
    public void ExplicitScalePaperAndFailedExportProtection()
    {
        var dto=new ExportSceneDto{Bounds=new RectangleF(0,0,12000,4000)};
        var opts=new PdfExportOptions("A3","Landscape",50);
        var page=PdfPageLayout.Fit(dto,opts);
        Assert.Equal(0.02f,page.Scale,6);
        Assert.Throws<InvalidDataException>(()=>PdfPageLayout.Fit(dto,new("A4","Landscape",10)));
        string path=Path.GetTempFileName();
        try
        {
            File.WriteAllText(path,"old");
            Assert.Throws<InvalidDataException>(()=>ExportService.Export(dto,"pdf",path,new("A4","Landscape",10)));
            Assert.Equal("old",File.ReadAllText(path));
        }
        finally{File.Delete(path);}
    }

    [Fact]
    public void FramePagesCanHaveIndependentFit()
    {
        var dto=new ExportSceneDto{Bounds=new RectangleF(0,0,12000,5000)};
        dto.Frames.Add(new FrameItem{Bounds=new RectangleF(0,0,5000,3000),Title="A"});
        dto.Frames.Add(new FrameItem{Bounds=new RectangleF(6000,0,6000,3000),Title="B"});
        using var output=new MemoryStream();
        PdfRenderer.Render(dto,output,new PdfExportOptions(OnePagePerFrame:true));
        Assert.True(output.Length>100);
        string? artifacts=Environment.GetEnvironmentVariable("RAPIDDRAFT_DXF_TEST_ARTIFACTS");
        if(!string.IsNullOrWhiteSpace(artifacts)){Directory.CreateDirectory(artifacts);File.WriteAllBytes(Path.Combine(artifacts,"two-frames.pdf"),output.ToArray());}
    }
}
