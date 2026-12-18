using System.Drawing;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

/// <summary>Clip each source segment to the circular detail boundary, then scale and translate.</summary>
public static class DetailView
{
    public static List<RenderPolyline> Generate(IReadOnlyList<RenderPolyline> source, PointF center,
        float radius, float factor, PointF destination) => Generate(source, center, radius, factor, destination, null);

    public static List<RenderPolyline> Generate(IReadOnlyList<RenderPolyline> source, PointF center,
        float radius, float factor, PointF destination, Func<RenderPolyline, bool>? dashed)
    {
        var result = new List<RenderPolyline>();
        if (!float.IsFinite(radius) || !float.IsFinite(factor) || radius <= 0 || factor <= 0) return result;
        foreach (var path in source)
        {
            if (path.Points.Count < 2) continue;
            if (path.Points.All(p => Circle3.Distance(p, center) <= radius))
            {
                Emit(path.Points, path.Closed);
                continue;
            }
            int count=path.Closed?path.Points.Count:path.Points.Count-1;
            var runs=new List<List<PointF>>();
            List<PointF>? run=null;
            for(int i=0;i<count;i++)
            {
                if(!Clip(path.Points[i],path.Points[(i+1)%path.Points.Count],center,radius,out PointF a,out PointF b))
                { run=null;continue; }
                if(run==null || Circle3.Distance(run[^1],a)>0.001f)
                { run=new List<PointF>{a};runs.Add(run); }
                if(Circle3.Distance(run[^1],b)>0.000001f) run.Add(b);
            }
            if(path.Closed && runs.Count>1 && Circle3.Distance(runs[^1][^1],runs[0][0])<=0.001f)
            {
                runs[^1].AddRange(runs[0].Skip(1));
                runs.RemoveAt(0);
            }
            foreach(var points in runs) Emit(points,false);

            void Emit(IEnumerable<PointF> points,bool closed)
            {
                var pts=points.Select(p=>new PointF(destination.X+(p.X-center.X)*factor,destination.Y+(p.Y-center.Y)*factor)).ToList();
                if(pts.Count<2)return;
                result.Add(new RenderPolyline {ObjectId=path.ObjectId+"-detail",View=path.View,Closed=closed,HiddenLine=dashed?.Invoke(path) ?? path.HiddenLine,Points=pts});
            }
        }
        return result;
    }

    private static bool Clip(PointF a,PointF b,PointF center,double radius,out PointF start,out PointF end)
    {
        start=end=default;
        double x=(double)a.X-center.X,y=(double)a.Y-center.Y,dx=(double)b.X-a.X,dy=(double)b.Y-a.Y;
        double aa=dx*dx+dy*dy,bb=2*(x*dx+y*dy),cc=x*x+y*y-radius*radius;
        if(aa<=1e-12)return false;
        double disc=bb*bb-4*aa*cc;
        if(disc<=0)return false;
        double root=Math.Sqrt(disc),lo=Math.Max(0,(-bb-root)/(2*aa)),hi=Math.Min(1,(-bb+root)/(2*aa));
        if(hi-lo<=1e-10)return false;
        start=new((float)(a.X+dx*lo),(float)(a.Y+dy*lo));
        end=new((float)(a.X+dx*hi),(float)(a.Y+dy*hi));
        return true;
    }
}
