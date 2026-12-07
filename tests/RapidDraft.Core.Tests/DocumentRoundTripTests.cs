using System.Text.Json;
using RapidDraft.Core.Document;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DocumentRoundTripTests
{
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
    {
        // 与原版一致：默认选项（大小写敏感、无 camelCase 策略），属性名靠 [JsonPropertyName] 显式指定。
    };

    private static bool Close(float a, float b) => Math.Abs(a - b) < 0.001f;

    [Fact]
    public void RoundTrip_PreservesPolylinesAndArcSpans()
    {
        var doc = new ContourDocument
        {
            Source = "3ds Max",
            ScenePath = @"C:\scenes\booth.max",
            Unit = "mm",
            Polylines =
            {
                new ContourPolyline
                {
                    ObjectId = "obj-1",
                    View = "顶视图",
                    Closed = true,
                    HiddenLine = false,
                    Points = { new float[] { 0, 0 }, new float[] { 100, 0 }, new float[] { 100, 50 } },
                    ArcSpans = { new ContourArcSpan { Bezier = false, Start = 0, End = 2 } }
                }
            }
        };

        var json = JsonSerializer.Serialize(doc, Json);
        var back = JsonSerializer.Deserialize<ContourDocument>(json, Json)!;

        Assert.Equal("3ds Max", back.Source);
        Assert.Single(back.Polylines);
        var p = back.Polylines[0];
        Assert.Equal("obj-1", p.ObjectId);
        Assert.Equal("顶视图", p.View);
        Assert.True(p.Closed);
        Assert.Equal(3, p.Points.Count);
        Assert.True(Close(p.Points[0][0], 0) && Close(p.Points[2][1], 50));

        var span = Assert.Single(p.ArcSpans);
        Assert.False(span.Bezier);
        Assert.Equal(0, span.Start);
        Assert.Equal(2, span.End);
    }

    [Fact]
    public void ArcSpan_UsesPascalCaseJsonNames()
    {
        // 与原版一致：ContourArcSpan 不带 [JsonPropertyName]，JSON 为 PascalCase。
        var span = new ContourArcSpan { Bezier = true, Start = 3, End = 9 };
        var json = JsonSerializer.Serialize(span, Json);
        Assert.Contains("\"Bezier\":true", json);
        Assert.Contains("\"Start\":3", json);
        Assert.Contains("\"End\":9", json);
    }

    [Fact]
    public void DeserializeFixture_ReadsAllSections()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "sample-scene.json");
        var doc = JsonSerializer.Deserialize<ContourDocument>(File.ReadAllText(path), Json)!;

        Assert.Equal("mm", doc.Unit);
        Assert.Single(doc.DrawingObjects);
        Assert.Single(doc.SpaceBoxes);
        Assert.Equal(3, doc.Polylines.Count);

        var arc = doc.Polylines[2];
        Assert.True(arc.Closed);
        Assert.Equal(24, arc.Points.Count);
        var span = Assert.Single(arc.ArcSpans);
        Assert.False(span.Bezier);
        Assert.Equal(0, span.Start);
        Assert.Equal(23, span.End);

        Assert.True(doc.Polylines[1].HiddenLine);
        Assert.False(doc.Polylines[1].Closed);
    }
}
