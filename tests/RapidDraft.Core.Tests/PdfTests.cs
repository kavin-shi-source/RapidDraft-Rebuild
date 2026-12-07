using System.Text;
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
}
