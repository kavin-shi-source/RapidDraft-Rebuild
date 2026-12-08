using System.Drawing;
using netDxf;
using netDxf.Units;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Export;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DxfRoundTripTests
{
    [Fact]
    public void RealFileRoundTrip_PreservesUnitsGeometryLayersAndLabels()
    {
        var dto = new ExportSceneDto();
        dto.Polylines.Add(new ExportPolylineDto
        {
            Points = new List<PointF> { new(0, 0), new(12000, 0), new(12000, 5000), new(0, 5000) },
            Closed = true, Width = 0.2f, CadLayer = "舞台"
        });
        dto.Polylines.Add(new ExportPolylineDto
        {
            Points = new List<PointF> { new(0, 2500), new(12000, 2500) },
            Dashed = true, Width = 0.15f, CadLayer = "隐线"
        });
        dto.Dimensions.Add(DimensionGeometry.Compute(new DimensionItem
        {
            First = new PointF(0, 0), Second = new PointF(12000, 0), LinePosition = new PointF(0, -500)
        }, new DimensionStyle()));
        dto.Texts.Add(new TextItem { Position = new PointF(500, 500), Value = "舞台 12 米", Size = 140 });
        string directory = Path.Combine(Path.GetTempPath(), "rd-dxf-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string file = Path.Combine(directory, "roundtrip.dxf");
        try
        {
            ExportService.Export(dto, "dxf", file);
            var doc = DxfDocument.Load(file);
            Assert.NotNull(doc);
            Assert.Equal(DrawingUnits.Millimeters, doc!.DrawingVariables.InsUnits);
            var outline = Assert.Single(doc.Entities.Polylines2D.Where(p => p.Layer.Name == "舞台"));
            Assert.True(outline.IsClosed);
            Assert.Equal(12000d, outline.Vertexes[1].Position.X, 6);
            Assert.Equal(5000d, outline.Vertexes[2].Position.Y, 6);
            var hidden = Assert.Single(doc.Entities.Polylines2D.Where(p => p.Layer.Name == "隐线"));
            Assert.Equal("Dashed", hidden.Linetype.Name, ignoreCase: true);
            Assert.Contains(doc.Entities.Texts, t => t.Value == "12000 mm");
            Assert.Contains(doc.Entities.Texts, t => t.Value == "舞台 12 米");
            Assert.NotEmpty(doc.Entities.Solids);
            Assert.NotEmpty(doc.Entities.Lines);
            string? artifacts = Environment.GetEnvironmentVariable("RAPIDDRAFT_DXF_TEST_ARTIFACTS");
            if (!string.IsNullOrWhiteSpace(artifacts))
            {
                Directory.CreateDirectory(artifacts);
                File.Copy(file, Path.Combine(artifacts, "roundtrip.dxf"), true);
            }
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void InvalidCoordinate_DoesNotOverwriteExistingDxf()
    {
        string file = Path.Combine(Path.GetTempPath(), "rd-dxf-protect-" + Guid.NewGuid().ToString("N") + ".dxf");
        File.WriteAllText(file, "previous drawing");
        try
        {
            var dto = new ExportSceneDto();
            dto.Polylines.Add(new ExportPolylineDto { Points = new List<PointF> { new(0, 0), new(float.NaN, 100) } });
            Assert.Throws<InvalidDataException>(() => ExportService.Export(dto, "dxf", file));
            Assert.Equal("previous drawing", File.ReadAllText(file));
        }
        finally { File.Delete(file); }
    }
}
