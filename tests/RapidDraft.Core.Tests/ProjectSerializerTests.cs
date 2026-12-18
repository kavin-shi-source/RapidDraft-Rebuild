using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Document;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Serialization;
using Xunit;

namespace RapidDraft.Core.Tests;

public class ProjectSerializerTests
{
    [Fact]
    public void RoundTrip_PreservesScene()
    {
        var file = new ProjectFile
        {
            Source = new ContourDocument
            {
                Unit = "mm",
                Polylines =
                {
                    new ContourPolyline
                    {
                        ObjectId = "o1",
                        View = "顶视图",
                        Closed = true,
                        Points = { new float[] { 0, 0 }, new float[] { 10, 0 }, new float[] { 10, 10 } }
                    }
                }
            }
        };
        file.Scene.Hatches.Add(new HatchItem
        {
            Id = "h1",
            Region = { new PointF(0, 0), new PointF(10, 0), new PointF(10, 10) },
            Pattern = PatHatchPatterns.Cross(5f),
            Scale = 2f
        });
        file.Scene.Dimensions.Add(new DimensionItem
        {
            Id = "d1",
            First = new PointF(0, 0),
            Second = new PointF(10, 0),
            LinePosition = new PointF(0, 5),
            TextSize = 140
        });
        file.Scene.Frames.Add(new FrameItem { Id = "f1", Bounds = new RectangleF(0, 0, 100, 80), Title = "方案" });
        file.Scene.LayerAssignments["o1"] = "thick";

        string json = ProjectSerializer.Serialize(file);
        var back = ProjectSerializer.Deserialize(json);

        Assert.Equal("mm", back.Source.Unit);
        Assert.Single(back.Source.Polylines);

        var h = Assert.Single(back.Scene.Hatches);
        Assert.Equal(2f, h.Scale);
        Assert.Equal(5f, h.Pattern.Lines[0].DeltaY);
        Assert.Equal(3, h.Region.Count);

        var d = Assert.Single(back.Scene.Dimensions);
        Assert.Equal(0f, d.First.X);
        Assert.Equal(5f, d.LinePosition.Y);

        var f = Assert.Single(back.Scene.Frames);
        Assert.Equal(100f, f.Bounds.Width);
        Assert.Equal("方案", f.Title);

        Assert.Equal("thick", back.Scene.LayerAssignments["o1"]);
    }
    [Fact]
    public void AtomicSaveReplacesExistingFileAndPreservesItOnSerializationFailure()
    {
        string directory = Path.Combine(Path.GetTempPath(), "3AD-save-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "test.rdproj");
        try
        {
            ProjectSerializer.Save(path, new ProjectFile { Source = new ContourDocument { Unit = "mm" } });
            string original = File.ReadAllText(path);
            var invalid = new ProjectFile();
            invalid.Scene.Dimensions.Add(new DimensionItem { TextSize = float.NaN });
            Assert.ThrowsAny<Exception>(() => ProjectSerializer.Save(path, invalid));
            Assert.Equal(original, File.ReadAllText(path));
            ProjectSerializer.Save(path, new ProjectFile { Source = new ContourDocument { Unit = "mm", Source = "updated" } });
            Assert.Equal("updated", ProjectSerializer.Deserialize(File.ReadAllText(path)).Source.Source);
            Assert.Single(Directory.GetFiles(directory));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void PrepareRejectsBrokenProjectsBeforeReplacement()
    {
        var file = new ProjectFile();
        PreparedProject Prepare() => PreparedProject.Prepare(file, new(), RapidDraft.Core.Export.LayerLibrary.Defaults());
        file.Scene.Dimensions.Add(new DimensionItem { Kind = "unknown" });
        Assert.Throws<InvalidDataException>(() => Prepare());
        file.Scene.Dimensions.Clear();
        file.Source.Unit = "inch";
        Assert.Throws<InvalidDataException>(() => Prepare());
        file.Source.Unit = "mm";
        file.Source.Polylines.Add(new ContourPolyline { Points = { new float[] { float.NaN, 1 } } });
        Assert.Throws<InvalidDataException>(() => Prepare());
        file.Scene = null!;
        Assert.Throws<InvalidDataException>(() => Prepare());
    }

    [Fact]
    public void LegacyProjectUsesIndependentStyleDefaults()
    {
        var defaults = new DimensionStyle { Precision = 2 };
        var file = new ProjectFile { DimensionStyle = new DimensionStyle { DisplayUnit = "m" } };
        var layers = RapidDraft.Core.Export.LayerLibrary.Defaults();
        Assert.Equal("m", PreparedProject.Prepare(file, defaults, layers).Style.DisplayUnit);
        file.DimensionStyle = null;
        var next = PreparedProject.Prepare(file, defaults, layers);
        Assert.Equal("mm", next.Style.DisplayUnit);
        next.Style.Precision = 0;
        Assert.Equal(2, defaults.Precision);
    }

    [Fact]
    public void MissingRootDataCannotMasqueradeAsBlankDrawing()
    {
        Assert.Throws<System.Text.Json.JsonException>(() => ProjectSerializer.Deserialize("{}"));
        Assert.Throws<System.Text.Json.JsonException>(() => ProjectSerializer.Deserialize("{\"Source\":{}}"));
        var legacy = ProjectSerializer.Deserialize("{\"Source\":{},\"Scene\":{}}");
        Assert.Null(legacy.DimensionStyle);
    }

    [Fact]
    public void ReviewFlagPersistsAndLeavesOriginalSnapshotUntouched()
    {
        var file = new ProjectFile();
        file.Scene.Dimensions.Add(new DimensionItem());
        var before = file.Scene.Clone();
        file.Scene.MarkGeometryChanged();
        Assert.False(before.NeedsGeometryReview);
        Assert.True(ProjectSerializer.Deserialize(ProjectSerializer.Serialize(file)).Scene.NeedsGeometryReview);
        Assert.True(file.Scene.Clone().NeedsGeometryReview);
    }

    [Fact]
    public void OpeningFileCannotBeUsedAsAnotherDrawingsSaveTarget()
    {
        Assert.True(ProjectSerializer.ConflictsWithOpen(null, "b.rdproj", "./B.rdproj"));
        Assert.True(ProjectSerializer.ConflictsWithOpen("a.rdproj", "b.rdproj", "b.rdproj"));
        Assert.False(ProjectSerializer.ConflictsWithOpen("a.rdproj", "A.rdproj", "a.rdproj"));
        Assert.False(ProjectSerializer.ConflictsWithOpen("a.rdproj", "b.rdproj", "a.rdproj"));
        Assert.True(ProjectSerializer.SamePath("a.rdproj", "./A.rdproj"));
    }

    [Fact]
    public void AnnotationIdsAreUniqueAcrossKindsAfterReopen()
    {
        var file = new ProjectFile();
        file.Scene.Texts.Add(new TextItem { Id = "same", Value = "first" });
        file.Scene.Texts.Add(new TextItem { Value = "second" });
        file.Scene.Leaders.Add(new LeaderItem { Id = "same", Text = "third" });
        var layers = RapidDraft.Core.Export.LayerLibrary.Defaults();
        Assert.Equal(2, PreparedProject.Prepare(file, new(), layers).RepairedIds);
        var reopened = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(file));
        Assert.Equal(0, PreparedProject.Prepare(reopened, new(), layers).RepairedIds);
        var selected = reopened.Scene.Texts[0].Id;
        Assert.Equal(1, reopened.Scene.Texts.RemoveAll(t => t.Id == selected));
        Assert.NotEqual(selected, reopened.Scene.Leaders[0].Id);
        Assert.Equal("second", Assert.Single(reopened.Scene.Texts).Value);
    }

    [Fact]
    public void AmbiguousPathReferencesStopReplacement()
    {
        var file = new ProjectFile();
        var p = RapidDraft.Core.Geometry.DrawingPathEditor.Rectangle(new(0,0), new(2,2))!;
        file.Scene.DrawnPaths.Add(p);
        file.Scene.DrawnPaths.Add(p.Clone());
        var layers = RapidDraft.Core.Export.LayerLibrary.Defaults();
        Assert.Throws<InvalidDataException>(() => PreparedProject.Prepare(file, new(), layers));
        file.Scene.DrawnPaths.Clear();
        file.Scene.PathEdits["orphan"] = null;
        Assert.Throws<InvalidDataException>(() => PreparedProject.Prepare(file, new(), layers));
    }

    [Fact]
    public void ReviewClearsOnRemovalAndReturnsOnlyForNewChanges()
    {
        var file = new ProjectFile();
        var scene = file.Scene;
        scene.Texts.Add(new TextItem { Value = "check" });
        scene.MarkGeometryChanged();
        var before = scene.Clone();
        scene.NeedsGeometryReview = false;
        Assert.False(ProjectSerializer.Deserialize(ProjectSerializer.Serialize(file)).Scene.NeedsGeometryReview);
        Assert.True(before.NeedsGeometryReview);
        scene.MarkGeometryChanged();
        Assert.True(scene.NeedsGeometryReview);
        scene.Texts.Clear();
        scene.ClearReviewIfEmpty();
        scene.Texts.Add(new TextItem { Value = "new" });
        Assert.False(scene.NeedsGeometryReview);
    }

    [Fact]
    public void StaleEditorCannotOverwriteAChangedOrDeletedDrawing()
    {
        var directory = Directory.CreateTempSubdirectory("3ad-versions-");
        try
        {
            var path = Path.Combine(directory.FullName, "a.rdproj");
            var file = new ProjectFile();
            string first = ProjectSerializer.SaveVersion(path, file, null);
            var other = ProjectSerializer.ReadVersion(path);
            Assert.Equal(first, other.Version);
            file.Scene.Texts.Add(new TextItem { Value = "newer" });
            string next = ProjectSerializer.SaveVersion(path, file, first);
            Assert.NotEqual(first, next);
            Assert.Throws<IOException>(() => ProjectSerializer.SaveVersion(path, other.File, other.Version));
            var current = ProjectSerializer.ReadVersion(path);
            Assert.Equal(next, current.Version);
            Assert.Equal("newer", Assert.Single(current.File.Scene.Texts).Value);
            Assert.Single(directory.GetFiles());
            File.Delete(path);
            Assert.Throws<IOException>(() => ProjectSerializer.SaveVersion(path, file, next));
            Assert.Empty(directory.GetFiles());
        }
        finally { directory.Delete(true); }
    }
}
