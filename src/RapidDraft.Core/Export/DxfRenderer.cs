using System.Drawing;
using System.Text;
using netDxf;
using netDxf.Entities;
using netDxf.Header;
using netDxf.Tables;
using netDxf.Units;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Export;

/// <summary>
/// Serializes the existing drawing primitives through a DXF library, rather than
/// manually maintaining handles, subclass markers, layout dictionaries and tables.
/// Drawing coordinates are already millimetres and are never scaled here.
/// </summary>
public static class DxfRenderer
{
    public static string Render(ExportSceneDto dto)
    {
        using var stream = new MemoryStream();
        Write(dto, stream);
        return Encoding.UTF8.GetString(stream.ToArray()).TrimStart('\uFEFF');
    }

    public static void Write(ExportSceneDto dto, Stream output)
    {
        DxfDocument document = BuildDocument(dto);
        if (!document.Save(output, false))
            throw new InvalidDataException("DXF 序列化失败。");
    }

    private static DxfDocument BuildDocument(ExportSceneDto dto)
    {
        var document = new DxfDocument(DxfVersion.AutoCad2010);
        document.DrawingVariables.InsUnits = DrawingUnits.Millimeters;
        var layers = new Dictionary<string, Layer>(StringComparer.OrdinalIgnoreCase);
        // YaHei is a TTC collection on Windows. netDxf accepts a TrueType family
        // name via style extended data, but its filename constructor rejects TTC.
        var textStyle = new TextStyle("RapidDraftText", DrawingTypography.Family, netDxf.Tables.FontStyle.Regular);

        foreach (ColorPlanTriangle triangle in dto.ColorPlans)
            AddSolid(new[] { triangle.P1, triangle.P2, triangle.P3 });
        foreach (ExportPolylineDto polyline in dto.Polylines)
        {
            if (polyline.Curve is DrawingCurve curve && curve.IsValid) AddCurve(curve, polyline);
            else AddPolyline(polyline.Points, polyline.Closed, polyline.Width, polyline.CadLayer, polyline.Dashed,polyline);
        }
        foreach (DimensionGeometry dimension in dto.Dimensions)
        {
            foreach (var (a, b) in dimension.Lines) AddLine(a, b);
            foreach (var arc in dimension.Arcs) AddPolyline(arc);
            foreach (var arrow in dimension.Arrows) AddSolid(arrow);
            foreach (var (position, rotation, text) in dimension.Texts)
                AddText(position, dimension.TextSize, text, rotation * 180f / MathF.PI);
        }
        foreach (TextItem text in dto.Texts)
            AddText(text.Position, text.Size, text.Value, text.Rotation * 180f / MathF.PI);
        foreach (LeaderItem leader in dto.Leaders)
        {
            var points = leader.EffectivePoints;
            if (points.Count < 2) continue;
            AddPolyline(points);
            AddSolid(DimensionGeometry.FilledArrow(points[0], LeaderGeometry.ArrowDirection(leader), LeaderGeometry.ArrowSize(leader)));
            AddText(points[^1], leader.TextSize, leader.Text, 0);
        }
        foreach (HatchItem hatch in dto.Hatches)
        {
            if(hatch.IsSolid)foreach(var triangle in HatchRegionFinder.Triangles(hatch))AddSolid(triangle);
            else foreach (HatchSegment segment in hatch.Segments(1f)) AddLine(segment.A, segment.B);
        }
        foreach (FrameItem frame in dto.Frames)
        {
            AddRectangle(frame.Bounds, 0.5f);
            var title = FrameGeometry.Layout(frame);
            AddRectangle(title.Bounds,0.3f);
            foreach (var line in title.Lines) AddLine(line.A,line.B);
            foreach (var label in title.Labels) AddText(label.Position,label.Size,label.Text,0);
        }
        foreach (DetailViewItem detail in dto.DetailViews)
        {
            AddPolyline(detail.DestinationCircle(), true);
            if(detail.Caption.Length>0) AddText(detail.CaptionPosition,detail.CaptionSize,detail.Caption,0);
            foreach (var polyline in detail.Content) AddPolyline(polyline.Points, polyline.Closed);
        }
        return document;

        Layer ResolveLayer(string? value)
        {
            string name = SanitizeLayer(value);
            if (!layers.TryGetValue(name, out Layer? layer))
            {
                layer = new Layer(name);
                layers.Add(name, layer);
            }
            return layer;
        }

        void AddCurve(DrawingCurve c, ExportPolylineDto style)
        {
            EntityObject entity;
            const double deg = 180.0 / Math.PI;
            if (c.IsFull && c.IsCircle) entity = new Circle(ToVector(c.Center), c.RadiusX);
            else if (c.IsFull)
            {
                double rotation = c.Rotation + (c.RadiusY > c.RadiusX ? Math.PI / 2 : 0);
                entity = new Ellipse(ToVector(c.Center), 2*Math.Max(c.RadiusX,c.RadiusY), 2*Math.Min(c.RadiusX,c.RadiusY))
                { Rotation = rotation * deg };
            }
            else
            {
                double start = c.Rotation + c.Start, end = start + c.Sweep;
                if (c.Sweep < 0) (start,end) = (end,start);
                entity = new Arc(ToVector(c.Center), c.RadiusX, start*deg, end*deg);
            }
            entity.Layer = ResolveLayer(style.CadLayer);
            ApplyLayerStyle(entity.Layer,style);
            entity.Linetype = style.Dashed ? Linetype.Dashed : Linetype.Continuous;
            document.Entities.Add(entity);
        }

        void ApplyLayerStyle(Layer layer,ExportPolylineDto style)
        {
            if(ExportLayerInfo.TryRgb(style.ColorHex,out byte r,out byte g,out byte b))layer.Color=new AciColor(r,g,b);
            layer.IsLocked=style.Locked;
        }

        void AddPolyline(IReadOnlyList<PointF> points, bool closed = false, float width = 0f, string layerName = "0", bool dashed = false,ExportPolylineDto? style=null)
        {
            if (points.Count < 2) return;
            int count = points.Count;
            if (closed && count > 2 && points[0] == points[^1]) count--;
            var vertices = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                Vector2 vertex = ToVector(points[i]);
                if (vertices.Count == 0 || !vertices[^1].Equals(vertex)) vertices.Add(vertex);
            }
            if (vertices.Count < 2) return;
            if (closed && vertices.Count > 2 && vertices[0].Equals(vertices[^1])) vertices.RemoveAt(vertices.Count - 1);
            if (!float.IsFinite(width) || width < 0f) throw new InvalidDataException("DXF 线宽非法。");
            var entity = new Polyline2D(vertices, closed && vertices.Count > 2)
            {
                Layer = ResolveLayer(layerName),
                Linetype = dashed ? Linetype.Dashed : Linetype.Continuous
            };
            entity.SetConstantWidth(width);
            if(style!=null)ApplyLayerStyle(entity.Layer,style);
            document.Entities.Add(entity);
        }

        void AddLine(PointF a, PointF b)
        {
            Vector2 start = ToVector(a), end = ToVector(b);
            if (start.Equals(end)) return;
            document.Entities.Add(new Line(start, end));
        }

        void AddSolid(IReadOnlyList<PointF> points)
        {
            if (points.Count < 3) return;
            Vector2 a = ToVector(points[0]), b = ToVector(points[1]), c = ToVector(points[2]);
            double cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(cross) <= 1e-12) return;
            document.Entities.Add(new Solid(a, b, c));
        }

        void AddText(PointF position, float height, string value, float rotation)
        {
            Vector2 anchor = ToVector(position);
            if (!float.IsFinite(height) || height <= 0f || !float.IsFinite(rotation))
                throw new InvalidDataException("DXF 文字尺寸或旋转角非法。");
            string text = new(value.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
            if (string.IsNullOrWhiteSpace(text)) return;
            document.Entities.Add(new Text(text, anchor, height)
            {
                Alignment = TextAlignment.MiddleCenter,
                Rotation = rotation,
                Style = textStyle
            });
        }

        void AddRectangle(RectangleF bounds, float width) => AddPolyline(new[]
        {
            new PointF(bounds.Left, bounds.Top), new PointF(bounds.Right, bounds.Top),
            new PointF(bounds.Right, bounds.Bottom), new PointF(bounds.Left, bounds.Bottom)
        }, true, width);
    }

    private static Vector2 ToVector(PointF point)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
            throw new InvalidDataException("DXF 坐标包含 NaN 或 Infinity。");
        return new Vector2(point.X, point.Y);
    }

    private static string SanitizeLayer(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "0";
        const string invalid = "<>/\\\":;?*|=,";
        string clean = new(value.Select(c => char.IsControl(c) || invalid.Contains(c) ? '_' : c).ToArray());
        return clean.Length > 255 ? clean[..255] : clean;
    }
}
