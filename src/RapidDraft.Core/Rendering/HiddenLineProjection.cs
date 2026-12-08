using System.Drawing;

namespace RapidDraft.Core.Rendering;

/// <summary>
/// Orthographic hidden-line removal for opaque triangle meshes. In each view,
/// larger depth is nearer. Clip each candidate edge against projected triangles,
/// then subtract the depth-occluded parameter intervals. No raster pixel rounding.
/// </summary>
public static class HiddenLineProjection
{
    private const double Weld = 0.001;          // model millimetres
    private const double DepthEpsilon = 0.001; // coplanar faces do not occlude
    private const double ParameterEpsilon = 1e-10;

    private readonly record struct P(double X, double Y, double Z)
    {
        public static P operator -(P a, P b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P operator +(P a, P b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P operator *(P a, double t) => new(a.X * t, a.Y * t, a.Z * t);
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public PointF Point => new((float)X, (float)Y);
    }
    private readonly record struct Interval(double Start, double End);
    private readonly record struct Key2(double X, double Y) : IComparable<Key2>
    {
        public int CompareTo(Key2 b) { int x = X.CompareTo(b.X); return x != 0 ? x : Y.CompareTo(b.Y); }
    }
    private readonly record struct Key3(double X, double Y, double Z);
    private readonly record struct Segment(string ObjectId, bool Hidden, P A, P B);
    private readonly record struct Box(double Left, double Bottom, double Right, double Top)
    {
        public static Box Of(P a, P b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        public Box Union(Box b) => new(Math.Min(Left, b.Left), Math.Min(Bottom, b.Bottom), Math.Max(Right, b.Right), Math.Max(Top, b.Top));
        public bool Overlaps(Box b) => Left <= b.Right && Right >= b.Left && Bottom <= b.Top && Top >= b.Bottom;
        public double Center(bool x) => x ? (Left + Right) * 0.5 : (Bottom + Top) * 0.5;
    }
    private sealed class Triangle
    {
        public P A, B, C;
        public Box Bounds;
        public double Area, MaxDepth;
        public Triangle(P a, P b, P c)
        {
            A = a; B = b; C = c;
            Bounds = Box.Of(a, b).Union(Box.Of(c, c));
            Area = Cross2(b - a, c - a);
            MaxDepth = Math.Max(a.Z, Math.Max(b.Z, c.Z));
        }
        public double Depth(P p)
        {
            double u = Cross2(p - A, C - A) / Area;
            double v = Cross2(B - A, p - A) / Area;
            return A.Z + u * (B.Z - A.Z) + v * (C.Z - A.Z);
        }
    }

    // A projected bounding-volume tree keeps the exact interval tests local.
    private sealed class Node
    {
        private readonly Box _bounds;
        private readonly double _maxDepth;
        private readonly Node? _left, _right;
        private readonly Triangle[]? _leaf;
        public Node(Triangle[] faces)
        {
            _bounds = faces[0].Bounds;
            _maxDepth = faces[0].MaxDepth;
            foreach (var f in faces) { _bounds = _bounds.Union(f.Bounds); _maxDepth = Math.Max(_maxDepth, f.MaxDepth); }
            if (faces.Length <= 12) { _leaf = faces; return; }
            bool x = _bounds.Right - _bounds.Left >= _bounds.Top - _bounds.Bottom;
            Array.Sort(faces, (a, b) => a.Bounds.Center(x).CompareTo(b.Bounds.Center(x)));
            int middle = faces.Length / 2;
            _left = new Node(faces[..middle]);
            _right = new Node(faces[middle..]);
        }
        public void Collect(Box bounds, double minimumDepth, List<Triangle> result)
        {
            if (!_bounds.Overlaps(bounds) || _maxDepth <= minimumDepth + DepthEpsilon) return;
            if (_leaf != null)
            {
                foreach (var t in _leaf)
                    if (t.MaxDepth > minimumDepth + DepthEpsilon && t.Bounds.Overlaps(bounds)) result.Add(t);
            }
            else { _left!.Collect(bounds, minimumDepth, result); _right!.Collect(bounds, minimumDepth, result); }
        }
    }

    public static List<RenderPolyline> Project(IReadOnlyList<RawMeshObject> objects, string view, bool includeHidden = false,double creaseAngleDegrees=30,CancellationToken cancellationToken=default)
    {
        if(!double.IsFinite(creaseAngleDegrees)||creaseAngleDegrees<0||creaseAngleDegrees>90)throw new ArgumentOutOfRangeException(nameof(creaseAngleDegrees));
        double creaseCos=Math.Cos(creaseAngleDegrees*Math.PI/180);
        var triangles = new List<Triangle>();
        var candidates = new List<Segment>();
        foreach (RawMeshObject obj in objects)
        { cancellationToken.ThrowIfCancellationRequested();CollectObject(obj, view, triangles, candidates,creaseCos,cancellationToken); }
        var index = triangles.Count > 0 ? new Node(triangles.ToArray()) : null;
        var segments = new List<Segment>();
        var nearby = new List<Triangle>();
        var intervals = new List<Interval>();
        foreach (Segment edge in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            nearby.Clear(); intervals.Clear();
            index?.Collect(Box.Of(edge.A, edge.B), Math.Min(edge.A.Z, edge.B.Z), nearby);
            foreach (Triangle face in nearby)
                if (TryOccluded(edge.A, edge.B, face, out Interval interval)) intervals.Add(interval);

            intervals.Sort((a, b) => a.Start.CompareTo(b.Start));
            double cursor = 0;
            foreach (var interval in intervals)
            {
                if (interval.End <= cursor + ParameterEpsilon) continue;
                if (interval.Start > cursor + ParameterEpsilon) Emit(cursor, interval.Start, false);
                if (includeHidden) Emit(Math.Max(cursor, interval.Start), interval.End, true);
                cursor = Math.Max(cursor, interval.End);
                if (cursor >= 1 - ParameterEpsilon) break;
            }
            if (cursor < 1 - ParameterEpsilon) Emit(cursor, 1, false);

            void Emit(double start, double end, bool hidden)
            {
                P a = edge.A + (edge.B - edge.A) * start, b = edge.A + (edge.B - edge.A) * end;
                if (Key(a) != Key(b)) segments.Add(new Segment(edge.ObjectId, hidden, a, b));
            }
        }

        // Deduplicate identical projected segments; prefer a visible edge and,
        // for coincident visible objects, keep the first object's identity.
        var unique = new Dictionary<(Key2, Key2), Segment>();
        foreach (Segment segment in segments)
        {
            Key2 a = Key(segment.A), b = Key(segment.B);
            var key = a.CompareTo(b) <= 0 ? (a, b) : (b, a);
            if (!unique.TryGetValue(key, out Segment previous) || (previous.Hidden && !segment.Hidden))
                unique[key] = segment;
        }
        return unique.Values.GroupBy(s => (s.ObjectId, s.Hidden))
            .SelectMany(group => Chain(group.ToList(), view)).ToList();
    }

    private static void CollectObject(RawMeshObject obj, string view, List<Triangle> triangles, List<Segment> edges,double creaseCos,CancellationToken cancellationToken)
    {
        var vertices = new List<P>();
        var weld = new Dictionary<Key3, int>();
        var adjacency = new Dictionary<(int A, int B), List<P>>();
        int[] remap = Enumerable.Repeat(-1, obj.Vertices.Count).ToArray();
        for (int i = 0; i < obj.Vertices.Count; i++)
        {
            if((i&4095)==0)cancellationToken.ThrowIfCancellationRequested();
            var v = obj.Vertices[i];
            if (v.Length < 3 || !float.IsFinite(v[0]) || !float.IsFinite(v[1]) || !float.IsFinite(v[2])) continue;
            var projected = OrthographicViews.Project(view, v[0], v[1], v[2]);
            P p = new(projected.X, projected.Y, projected.Depth);
            var key = new Key3(Q(p.X), Q(p.Y), Q(p.Z));
            if (!weld.TryGetValue(key, out int idx))
            {
                idx = vertices.Count; vertices.Add(p); weld.Add(key, idx);
            }
            remap[i] = idx;
        }
        foreach (var face in obj.Faces)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (face.Length < 3 || face.Take(3).Any(i => i < 0 || i >= remap.Length || remap[i] < 0)) continue;
            int a = remap[face[0]], b = remap[face[1]], c = remap[face[2]];
            if (a == b || b == c || c == a) continue;
            P cross = Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            double length = cross.Length;
            if (length <= 1e-12) continue;
            P normal = cross * (1 / length);
            Add(a, b, normal); Add(b, c, normal); Add(c, a, normal);
            var triangle = new Triangle(vertices[a], vertices[b], vertices[c]);
            if (Math.Abs(triangle.Area) > 1e-12) triangles.Add(triangle);
        }
        foreach (var entry in adjacency)
        {
            var normals = entry.Value;
            bool feature = normals.Count == 1 || normals.Count > 2;
            if (!feature)
            {
                P a = normals[0], b = normals[1];
                // Treat opposite winding of coplanar triangles as coplanar, not a crease.
                double dot = a.X * b.X + a.Y * b.Y + a.Z * b.Z;
                if (Math.Abs(dot) < 1 - 1e-9)
                {
                    feature = Math.Abs(dot) < creaseCos ||
                        (a.Z > 1e-9 && b.Z <= 1e-9) || (b.Z > 1e-9 && a.Z <= 1e-9) ||
                        (a.Z < -1e-9 && b.Z >= -1e-9) || (b.Z < -1e-9 && a.Z >= -1e-9);
                }
            }
            if (!feature) continue;
            P p = vertices[entry.Key.A], q = vertices[entry.Key.B];
            if (Key(p) != Key(q)) edges.Add(new Segment(obj.Id, false, p, q));
        }

        void Add(int a, int b, P normal)
        {
            var key = a < b ? (a, b) : (b, a);
            if (!adjacency.TryGetValue(key, out var list)) adjacency[key] = list = new List<P>();
            list.Add(normal);
        }
    }

    private static bool TryOccluded(P a, P b, Triangle t, out Interval interval)
    {
        interval = default;
        double lo = 0, hi = 1;
        double sign = Math.Sign(t.Area);
        // Clip the projected segment against all three oriented half-planes.
        if (!Clip(t.A, t.B) || !Clip(t.B, t.C) || !Clip(t.C, t.A)) return false;
        double da = t.Depth(a) - a.Z - DepthEpsilon, db = t.Depth(b) - b.Z - DepthEpsilon;
        if (!ClipPositive(da, db, ref lo, ref hi)) return false;
        if (hi - lo <= ParameterEpsilon) return false;
        interval = new Interval(lo, hi);
        return true;

        bool Clip(P p, P q)
        {
            P d = q - p;
            double edgeLength = Math.Sqrt(d.X * d.X + d.Y * d.Y);
            double tolerance = 1e-9 * edgeLength;
            return ClipPositive(sign * Cross2(d, a - p) + tolerance,
                sign * Cross2(d, b - p) + tolerance, ref lo, ref hi);
        }
    }

    private static bool ClipPositive(double a, double b, ref double lo, ref double hi)
    {
        if (a <= 0 && b <= 0) return false;
        if (a >= 0 && b >= 0) return true;
        double crossing = a / (a - b);
        if (a < 0) lo = Math.Max(lo, crossing);
        else hi = Math.Min(hi, crossing);
        return hi - lo > ParameterEpsilon;
    }

    private static List<RenderPolyline> Chain(List<Segment> segments, string view)
    {
        var adjacency = new Dictionary<Key2, List<int>>();
        for (int i = 0; i < segments.Count; i++) { Add(Key(segments[i].A), i); Add(Key(segments[i].B), i); }
        var used = new bool[segments.Count];
        var result = new List<RenderPolyline>();
        // Stop at junctions; never arbitrarily stitch together unrelated branches.
        foreach (var node in adjacency.Where(kv => kv.Value.Count != 2))
            foreach (int i in node.Value) if (!used[i]) Trace(i, node.Key);
        for (int i = 0; i < segments.Count; i++) if (!used[i]) Trace(i, Key(segments[i].A));
        return result;

        void Add(Key2 key, int i)
        {
            if (!adjacency.TryGetValue(key, out var list)) adjacency[key] = list = new List<int>();
            list.Add(i);
        }

        void Trace(int i, Key2 start)
        {
            Segment first = segments[i];
            Key2 current = start;
            var points = new List<PointF> { (Key(first.A) == current ? first.A : first.B).Point };
            bool closed = false;
            while (!used[i])
            {
                used[i] = true;
                Segment s = segments[i];
                P next = Key(s.A) == current ? s.B : s.A;
                current = Key(next);
                if (current == start) { closed = true; break; }
                points.Add(next.Point);
                var incident = adjacency[current];
                if (incident.Count != 2) break;
                i = incident.FirstOrDefault(j => !used[j], -1);
                if (i < 0) break;
            }
            // Preserve branch endpoints and corners; simplify only straight, forward runs.
            var simplified = new List<PointF>();
            foreach (PointF p in points)
            {
                while (simplified.Count >= 2 && CollinearForward(simplified[^2], simplified[^1], p))
                    simplified.RemoveAt(simplified.Count - 1);
                simplified.Add(p);
            }
            if (simplified.Count < 2) return;
            result.Add(new RenderPolyline
            {
                ObjectId = first.ObjectId, View = view, HiddenLine = first.Hidden,
                Closed = closed && simplified.Count >= 3, Points = simplified
            });
        }
    }

    private static bool CollinearForward(PointF a, PointF b, PointF c)
    {
        double ux = (double)b.X - a.X, uy = (double)b.Y - a.Y, vx = (double)c.X - b.X, vy = (double)c.Y - b.Y;
        double length = Math.Sqrt((ux + vx) * (ux + vx) + (uy + vy) * (uy + vy));
        return length > 0 && ux * vx + uy * vy > 0 && Math.Abs(ux * vy - uy * vx) / length <= Weld;
    }

    private static double Q(double x) => Math.Round(x / Weld);
    private static Key2 Key(P p) => new(Q(p.X), Q(p.Y));
    private static double Cross2(P a, P b) => a.X * b.Y - a.Y * b.X;
    private static P Cross(P a, P b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
}
