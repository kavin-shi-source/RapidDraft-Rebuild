using System.Drawing;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Polygonize;
using NetTopologySuite.Operation.Union;
using NetTopologySuite.Triangulate.Polygon;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Hatch;

public sealed record HatchRegion(List<PointF> Outer,List<List<PointF>> Holes);

/// <summary>Node visible linework, polygonize actual bounded faces, then locate the clicked face.</summary>
public static class HatchRegionFinder
{
    private static readonly GeometryFactory Factory=new(new PrecisionModel(1000));
    private const int MaxPoints=200000;

    public static HatchRegion? Find(IReadOnlyList<RenderPolyline> paths,PointF point)
    {
        var lines=new List<LineString>();int count=0;
        foreach(var path in paths.Where(p=>!p.HiddenLine&&p.Points.Count>=2))
        {
            count+=path.Points.Count;
            if(count>MaxPoints)throw new InvalidDataException("填充边界过于复杂，请隐藏不相关图层或分区域处理。");
            var coords=new List<Coordinate>();
            foreach(var p in path.Points)
            {
                if(!float.IsFinite(p.X)||!float.IsFinite(p.Y))continue;
                var c=Coord(p);
                if(coords.Count==0||!coords[^1].Equals2D(c))coords.Add(c);
            }
            if(coords.Count<2)continue;
            if(path.Closed&&!coords[0].Equals2D(coords[^1]))coords.Add(coords[0].Copy());
            lines.Add(Factory.CreateLineString(coords.ToArray()));
        }
        if(lines.Count==0)return null;
        var noded=UnaryUnionOp.Union((NetTopologySuite.Geometries.Geometry)Factory.CreateMultiLineString(lines.ToArray()));
        var polygonizer=new Polygonizer();
        polygonizer.Add(noded);
        var click=Factory.CreatePoint(Coord(point));
        var chosen=polygonizer.GetPolygons().OfType<NetTopologySuite.Geometries.Polygon>()
            .Where(p=>p.IsValid&&p.Area>0&&p.Covers(click)).OrderBy(p=>p.Area).FirstOrDefault();
        if(chosen==null)return null;
        return new HatchRegion(Points(chosen.ExteriorRing),Enumerable.Range(0,chosen.NumInteriorRings).Select(i=>Points(chosen.GetInteriorRingN(i))).ToList());
    }

    public static IReadOnlyList<List<PointF>> Triangles(HatchItem hatch)
    {
        var polygon=Factory.CreatePolygon(Ring(hatch.Region),hatch.Holes.Select(Ring).ToArray());
        if(!polygon.IsValid)throw new InvalidDataException("填充区域无效。");
        var triangles=PolygonTriangulator.Triangulate(polygon);
        return Enumerable.Range(0,triangles.NumGeometries).Select(i=>triangles.GetGeometryN(i).Coordinates.Take(3)
            .Select(c=>new PointF((float)c.X,(float)c.Y)).ToList()).Where(p=>p.Count==3).ToList();
    }

    private static Coordinate Coord(PointF p)=>new(Math.Round((double)p.X*1000)/1000,Math.Round((double)p.Y*1000)/1000);
    private static List<PointF> Points(LineString line)=>line.Coordinates.Take(line.NumPoints-1).Select(c=>new PointF((float)c.X,(float)c.Y)).ToList();
    private static LinearRing Ring(IReadOnlyList<PointF> points)
    {
        var coords=points.Select(Coord).ToList();
        if(coords.Count<3)throw new InvalidDataException("填充边界点不足。");
        if(!coords[0].Equals2D(coords[^1]))coords.Add(coords[0].Copy());
        return Factory.CreateLinearRing(coords.ToArray());
    }
}
