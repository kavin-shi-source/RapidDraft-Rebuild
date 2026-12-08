using System.Text;
using System.Drawing;
using System.Text.Json;
using RapidDraft.Core.Document;
using RapidDraft.Core.Export;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class PdfTests
{
    [Fact]
    public void Pdf_ProducesValidHeaderAndFooter()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "fixtures", "sample-scene.json");
        var doc = JsonSerializer.Deserialize<ContourDocument>(File.ReadAllText(path))!;
        var dto = ExportSceneDto.From(RenderModel.From(doc));

        using var ms = new MemoryStream();
        PdfRenderer.Render(dto, ms);
        byte[] bytes = ms.ToArray();

        Assert.True(bytes.Length > 100, "PDF 输出过小");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        string tail = Encoding.ASCII.GetString(bytes, bytes.Length - 6, 6);
        Assert.Contains("%%EOF", tail);
    }
    [Fact]
    public void LargeStageUsesBoundedPageAndEmitsVectorPdf()
    {
        var dto = new ExportSceneDto { Bounds = new RectangleF(0, 0, 12000, 4000) };
        dto.Polylines.Add(new ExportPolylineDto
        {
            Points = new() { new(0, 0), new(12000, 0), new(12000, 4000), new(0, 4000) },
            Closed = true, Width = 0.2f, ColorHex = "#FFFFFF"
        });
        var page = PdfPageLayout.Fit(dto);
        Assert.Equal(420f, page.WidthMm);
        Assert.Equal(297f, page.HeightMm);
        Assert.Equal(400f / 12000, page.Scale, 6);
        using var output = new MemoryStream();
        PdfRenderer.Render(dto, output);
        Assert.True(output.Length > 100);
        string? artifacts = Environment.GetEnvironmentVariable("RAPIDDRAFT_DXF_TEST_ARTIFACTS");
        if (!string.IsNullOrWhiteSpace(artifacts))
        {
            Directory.CreateDirectory(artifacts);
            File.WriteAllBytes(Path.Combine(artifacts, "large-stage.pdf"), output.ToArray());
        }
    }
}
