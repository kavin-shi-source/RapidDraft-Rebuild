using System.Drawing;
using System.Globalization;
using System.Text;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Export;

/// <summary>Write AC1024 (DXF 2010), in millimetres, with model-space ownership and entity subclass markers.</summary>
public static class DxfRenderer
{
    public static string Render(ExportSceneDto dto)
    {
        var w = new Writer();
        w.Begin(dto.Polylines.Select(p => p.CadLayer));
        foreach (ColorPlanTriangle t in dto.ColorPlans)
            w.Solid(new[] { t.P1, t.P2, t.P3 });
        foreach (ExportPolylineDto p in dto.Polylines)
            w.Polyline(p.Points, p.Closed, p.Width, p.CadLayer, p.Dashed);
        foreach (DimensionGeometry d in dto.Dimensions)
        {
            foreach (var (a, b) in d.Lines) w.Line(a, b);
            foreach (var arc in d.Arcs) w.Polyline(arc);
            foreach (var arrow in d.Arrows) w.Solid(arrow);
            foreach (var (pos, rotation, text) in d.Texts) w.Text(pos, d.TextSize, text, rotation * 180f / MathF.PI);
        }
        foreach (TextItem t in dto.Texts) w.Text(t.Position, t.Size, t.Value, t.Rotation * 180f / MathF.PI);
        foreach (LeaderItem l in dto.Leaders)
        {
            var pts = l.EffectivePoints;
            if (pts.Count < 2) continue;
            w.Polyline(pts);
            w.Solid(DimensionGeometry.FilledArrow(pts[0], LeaderGeometry.ArrowDirection(l), LeaderGeometry.ArrowSize(l)));
            w.Text(pts[^1], l.TextSize, l.Text, 0);
        }
        foreach (HatchItem h in dto.Hatches)
            foreach (HatchSegment s in h.Segments(1f)) w.Line(s.A, s.B);
        foreach (FrameItem f in dto.Frames)
        {
            w.Rectangle(f.Bounds, 0.5f);
            var tb = FrameGeometry.TitleBlock(f.Bounds);
            w.Rectangle(tb, 0.3f);
            w.Text(new PointF(tb.Left + tb.Width / 2f, tb.Top + tb.Height / 2f), FrameGeometry.TitleTextSize(tb), f.Title, 0);
        }
        foreach (DetailViewItem dv in dto.DetailViews)
        {
            w.Polyline(dv.DestinationCircle(), true);
            foreach (var rp in dv.Content) w.Polyline(rp.Points, rp.Closed);
        }
        return w.Finish();
    }

    private sealed class Writer
    {
        private readonly StringBuilder _body = new();
        private int _handle = 0x20;
        private string _modelSpace = "";
        private string _paperSpace = "";

        private string Handle() => (_handle++).ToString("X", CultureInfo.InvariantCulture);
        private void G(int code, string value) => _body.Append(code).Append('\n').Append(value).Append('\n');
        private void G(int code, int value) => G(code, value.ToString(CultureInfo.InvariantCulture));
        private void G(int code, float value)
        {
            if (!float.IsFinite(value)) throw new InvalidDataException("DXF contains a non-finite coordinate.");
            G(code, value.ToString("R", CultureInfo.InvariantCulture));
        }
        private static string Layer(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "0";
            const string invalid = "<>/\\\":;?*|=,";
            string clean = new(value.Select(c => char.IsControl(c) || invalid.Contains(c) ? '_' : c).ToArray());
            return clean.Length > 255 ? clean[..255] : clean;
        }
        private void Section(string name) { G(0, "SECTION"); G(2, name); }
        private void EndSection() => G(0, "ENDSEC");
        private string Table(string name, int count)
        {
            string handle = Handle();
            G(0, "TABLE"); G(2, name); G(5, handle); G(330, "0"); G(100, "AcDbSymbolTable"); G(70, count);
            return handle;
        }
        private void Record(string name, string owner, string subclass, string handle)
        {
            G(0, name); G(5, handle); G(330, owner); G(100, "AcDbSymbolTableRecord"); G(100, subclass);
        }
        private void EndTable() => G(0, "ENDTAB");
        private void LineType(string owner, string name, float[] pattern)
        {
            Record("LTYPE", owner, "AcDbLinetypeTableRecord", Handle());
            G(2, name); G(70, 0); G(3, name); G(72, 65); G(73, pattern.Length); G(40, pattern.Sum(x => Math.Abs(x)));
            foreach (float item in pattern) { G(49, item); G(74, 0); }
        }
        private void Block(string name, string owner)
        {
            Entity("BLOCK", "AcDbBlockBegin", "0", false, owner);
            G(2, name); G(70, 0); G(10, 0f); G(20, 0f); G(30, 0f); G(3, name); G(1, "");
            Entity("ENDBLK", "AcDbBlockEnd", "0", false, owner);
        }
        public void Begin(IEnumerable<string> layers)
        {
            _modelSpace = Handle();
            _paperSpace = Handle();
            Section("TABLES");
            string lt = Table("LTYPE", 4);
            LineType(lt, "BYBLOCK", Array.Empty<float>());
            LineType(lt, "BYLAYER", Array.Empty<float>());
            LineType(lt, "CONTINUOUS", Array.Empty<float>());
            // Add the dashed type as an ordinary, model-space linetype.
            LineType(lt, "DASHED", new[] { 12f, -6f });
            EndTable();
            var names = layers.Select(Layer).Append("0").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string lay = Table("LAYER", names.Length);
            foreach (string name in names)
            {
                Record("LAYER", lay, "AcDbLayerTableRecord", Handle());
                G(2, name); G(70, 0); G(62, 7); G(6, "CONTINUOUS");
            }
            EndTable();
            string style = Table("STYLE", 1);
            Record("STYLE", style, "AcDbTextStyleTableRecord", Handle());
            G(2, "STANDARD"); G(70, 0); G(40, 0f); G(41, 1f); G(50, 0f); G(71, 0); G(42, 2.5f); G(3, "txt"); G(4, "");
            EndTable();
            string blocks = Table("BLOCK_RECORD", 2);
            Record("BLOCK_RECORD", blocks, "AcDbBlockTableRecord", _modelSpace);
            G(2, "*Model_Space"); G(70, 0); G(280, 1); G(281, 0);
            Record("BLOCK_RECORD", blocks, "AcDbBlockTableRecord", _paperSpace);
            G(2, "*Paper_Space"); G(70, 0); G(280, 1); G(281, 0);
            EndTable();
            EndSection();
            Section("BLOCKS");
            Block("*Model_Space", _modelSpace);
            Block("*Paper_Space", _paperSpace);
            EndSection();
            Section("ENTITIES");
        }
        private void Entity(string type, string subclass, string layer = "0", bool dashed = false, string? owner = null)
        {
            G(0, type); G(5, Handle()); G(330, owner ?? _modelSpace); G(100, "AcDbEntity"); G(8, Layer(layer));
            if (dashed) G(6, "DASHED");
            G(100, subclass);
        }
        private void Point(int code, PointF point, bool z = true)
        {
            G(code, point.X); G(code + 10, point.Y);
            if (z) G(code + 20, 0f);
        }
        public void Polyline(IReadOnlyList<PointF> pts, bool closed = false, float width = 0f, string layer = "0", bool dashed = false)
        {
            if (pts.Count < 2) return;
            int count = pts.Count;
            if (closed && count > 2 && pts[0] == pts[^1]) count--;
            if (count < 2) return;
            Entity("LWPOLYLINE", "AcDbPolyline", layer, dashed);
            G(90, count); G(70, closed && count > 2 ? 1 : 0); G(43, width);
            for (int i = 0; i < count; i++) Point(10, pts[i], false);
        }
        public void Line(PointF a, PointF b)
        {
            Entity("LINE", "AcDbLine"); Point(10, a); Point(11, b);
        }
        public void Solid(IReadOnlyList<PointF> pts)
        {
            if (pts.Count < 3) return;
            Entity("SOLID", "AcDbTrace");
            Point(10, pts[0]); Point(11, pts[1]); Point(12, pts[2]); Point(13, pts[2]);
        }
        public void Text(PointF pos, float height, string text, float rotation)
        {
            Entity("TEXT", "AcDbText"); Point(10, pos); G(40, height);
            G(1, text.Replace('\r', ' ').Replace('\n', ' '));
            G(50, rotation); G(7, "STANDARD"); G(72, 1); Point(11, pos);
            G(73, 2);
        }
        public void Rectangle(RectangleF b, float width) => Polyline(new[]
        {
            new PointF(b.Left, b.Top), new PointF(b.Right, b.Top),
            new PointF(b.Right, b.Bottom), new PointF(b.Left, b.Bottom)
        }, true, width);
        public string Finish()
        {
            EndSection(); G(0, "EOF");
            var header = new StringBuilder("0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1024\n9\n$INSUNITS\n70\n4\n9\n$MEASUREMENT\n70\n1\n9\n$HANDSEED\n5\n");
            header.Append(_handle.ToString("X", CultureInfo.InvariantCulture)).Append("\n0\nENDSEC\n");
            return header.Append(_body).ToString();
        }
    }
}
