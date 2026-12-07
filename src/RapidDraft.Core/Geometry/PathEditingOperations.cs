using System.Drawing;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

/// <summary>Explicitly bounded 2D editing operations. No implicit extension of unrelated segments.</summary>
public static class PathEditingOperations
{
    private const double Epsilon=0.001;
    public static bool IsLine(RenderPolyline p) => p.Curve == null && !p.Closed && p.Points.Count==2 && D(p.Points[0],p.Points[1])>Epsilon;

    public static RenderPolyline? Offset(RenderPolyline path,PointF side)
    {
        if(!IsLine(path))return null;
        var a=path.Points[0];var b=path.Points[1];
        double dx=(double)b.X-a.X,dy=(double)b.Y-a.Y,l=Math.Sqrt(dx*dx+dy*dy);
        double nx=-dy/l,ny=dx/l,dist=((double)side.X-a.X)*nx+((double)side.Y-a.Y)*ny;
        if(Math.Abs(dist)<=Epsilon)return null;
        return DrawingPathEditor.Translated(path,(float)(nx*dist),(float)(ny*dist));
    }

    public static RenderPolyline? AdjustEnd(RenderPolyline path, PointF endHint, PointF newEnd)
    {
        if(!IsLine(path)||!float.IsFinite(newEnd.X)||!float.IsFinite(newEnd.Y))return null;
        int end=D(path.Points[0],endHint)<=D(path.Points[1],endHint)?0:1;
        if(D(path.Points[1-end],newEnd)<=Epsilon)return null;
        var copy=path.Clone();copy.Points[end]=newEnd;return copy;
    }

    public static RenderPolyline? TrimOrExtend(RenderPolyline target,PointF endHint,RenderPolyline boundary,bool extend)
    {
        if(!IsLine(target)||!IsLine(boundary))return null;
        var a=target.Points[0];var b=target.Points[1];var c=boundary.Points[0];var d=boundary.Points[1];
        double rx=(double)b.X-a.X,ry=(double)b.Y-a.Y,sx=(double)d.X-c.X,sy=(double)d.Y-c.Y;
        double det=rx*sy-ry*sx;
        if(Math.Abs(det)<=1e-10*Math.Sqrt((rx*rx+ry*ry)*(sx*sx+sy*sy)))return null;
        double qx=(double)c.X-a.X,qy=(double)c.Y-a.Y,t=(qx*sy-qy*sx)/det,u=(qx*ry-qy*rx)/det;
        if(u< -1e-8||u>1+1e-8)return null; // finite boundary only
        int end=D(a,endHint)<=D(b,endHint)?0:1;
        if(extend?(end==0?t>=0:t<=1):(t<=0||t>=1))return null;
        return AdjustEnd(target,endHint,new PointF((float)(a.X+t*rx),(float)(a.Y+t*ry)));
    }

    public static (RenderPolyline A,RenderPolyline B,RenderPolyline Connector)? Corner(
        RenderPolyline a,RenderPolyline b,float amount,bool fillet)
    {
        if(!IsLine(a)||!IsLine(b)||!float.IsFinite(amount)||amount<=0)return null;
        var pairs=(from i in new[]{0,1} from j in new[]{0,1} let distance=D(a.Points[i],b.Points[j])
                   where distance<=Epsilon select (i,j)).ToList();
        if(pairs.Count!=1)return null;
        var (ia,ib)=pairs[0];var joint=a.Points[ia];var pa=a.Points[1-ia];var pb=b.Points[1-ib];
        double la=D(joint,pa),lb=D(joint,pb);
        double ux=(pa.X-joint.X)/la,uy=(pa.Y-joint.Y)/la,vx=(pb.X-joint.X)/lb,vy=(pb.Y-joint.Y)/lb;
        double angle=Math.Acos(Math.Clamp(ux*vx+uy*vy,-1,1));
        if(angle<=1e-5||angle>=Math.PI-1e-5)return null;
        double distance=fillet?amount/Math.Tan(angle/2):amount;
        if(distance<=Epsilon||distance>=Math.Min(la,lb)-Epsilon)return null;
        var ta=new PointF((float)(joint.X+ux*distance),(float)(joint.Y+uy*distance));
        var tb=new PointF((float)(joint.X+vx*distance),(float)(joint.Y+vy*distance));
        RenderPolyline? connector;
        if(fillet)
        {
            double bx=ux+vx,by=uy+vy,len=Math.Sqrt(bx*bx+by*by),centerDistance=amount/Math.Sin(angle/2);
            var mid=new PointF((float)(joint.X+bx/len*(centerDistance-amount)),(float)(joint.Y+by/len*(centerDistance-amount)));
            connector=DrawingPathEditor.Arc(ta,mid,tb);
        }
        else connector=DrawingPathEditor.Create(new[]{ta,tb},false);
        if(connector==null)return null;
        var ac=a.Clone();var bc=b.Clone();ac.Points[ia]=ta;bc.Points[ib]=tb;
        connector.View=a.View;
        return(ac,bc,connector);
    }

    public static RenderPolyline? Join(IReadOnlyList<RenderPolyline> paths,float tolerance=0.001f)
    {
        if(paths.Count<2||!float.IsFinite(tolerance)||tolerance<0||
            paths.Any(p=>p.Closed||p.Curve!=null||p.Points.Count<2||p.HiddenLine!=paths[0].HiddenLine||p.View!=paths[0].View))
            return null;
        var remaining=paths.Skip(1).ToList();
        var points=new List<PointF>(paths[0].Points);
        while(remaining.Count>0)
        {
            var matches=new List<(RenderPolyline Path,bool Prepend,bool Reverse)>();
            foreach(var p in remaining)
            {
                if(D(points[^1],p.Points[0])<=tolerance)matches.Add((p,false,false));
                if(D(points[^1],p.Points[^1])<=tolerance)matches.Add((p,false,true));
                if(D(points[0],p.Points[^1])<=tolerance)matches.Add((p,true,false));
                if(D(points[0],p.Points[0])<=tolerance)matches.Add((p,true,true));
            }
            if(matches.Count==0)return null;
            // At each end there must be at most one distinct candidate; reject branch ambiguity.
            if(matches.Where(m=>!m.Prepend).Select(m=>m.Path).Distinct().Count()>1||
               matches.Where(m=>m.Prepend).Select(m=>m.Path).Distinct().Count()>1)return null;
            var m=matches[0];var other=m.Reverse?m.Path.Points.AsEnumerable().Reverse().ToList():m.Path.Points;
            if(m.Prepend)points.InsertRange(0,other.Take(other.Count-1));else points.AddRange(other.Skip(1));
            remaining.Remove(m.Path);
        }
        bool closed=points.Count>3&&D(points[0],points[^1])<=tolerance;
        if(closed)points.RemoveAt(points.Count-1);
        var result=DrawingPathEditor.Create(points,closed,paths[0].View);
        if(result!=null)result.HiddenLine=paths[0].HiddenLine;
        return result;
    }

    private static double D(PointF a,PointF b)
    { double x=(double)a.X-b.X,y=(double)a.Y-b.Y;return Math.Sqrt(x*x+y*y); }
}
