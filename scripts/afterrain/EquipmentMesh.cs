using Godot;
using System.Collections.Generic;

// Millimetres in the plane of a painted panel. +Z faces the viewer.
// Each rigid group shares a single indexed surface and the actor's enamel.
internal sealed partial class EquipmentMesh
{
    static Color Paint(string hex, float finish = 1) => new(new Color(hex).SrgbToLinear(),finish);
    static readonly Color
        Ink = Paint("1c202b", .5f), Dark = Paint("343b49", .83f), Metal = Paint("848b91", .8f),
        White = Paint("eae5d5"), Gold = Paint("c79859", .81f), Ember = Paint("ec7239"),
        Clay = Paint("b84036"), Sea = Paint("267d84"), Violet = Paint("7663ac"), Blue = Paint("396797"),
        Mint = Paint("50b5ac",0), Arc = Paint("4585c1",0), Fire = Paint("ee833a",0),
        Lilac = Paint("ac72d8",0), Rose = Paint("f05568",0), Lime = Paint("9ec854",0);
    readonly List<Vector3> points = new(), normals = new();
    readonly List<float> tangents = new();
    readonly List<Vector2> uv = new(), metric = new();
    readonly List<Color> colors = new();
    readonly List<int> indices = new();
    Transform3D plane = Transform3D.Identity;

    // Change work plane for front insets, outer fairings and side faces.
    void Face(Vector3 center = default, float yaw = 0, float pitch = 0, float roll = 0)
        => plane = new(Basis.FromEuler(new Vector3(pitch,yaw,roll)*Mathf.Pi/180), center);

    int Vertex(Vector3 p, Vector3 n, Color c)
    {
        int i = points.Count;
        var v = plane*p;
        points.Add(v*.001f);
        normals.Add(plane.Basis*n);
        var t = plane.Basis*(Mathf.Abs(n.Y) < .95f ? Vector3.Up : Vector3.Back).Cross(n).Normalized();
        tangents.Add(t.X); tangents.Add(t.Y); tangents.Add(t.Z); tangents.Add(1);
        uv.Add(new(.5f+(p.X+.31f*p.Z)*.00084f,.5f+(p.Y-.47f*p.Z)*.00084f));
        metric.Add(new(1.19f,1.19f));
        colors.Add(c);
        return i;
    }

    void Tri(int a,int b,int c)
    {
        indices.Add(a); indices.Add(b); indices.Add(c);
    }

    void Strip(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float z, float end, Color paint)
    {
        Vector3 va = new(a.X,a.Y,z), vb = new(b.X,b.Y,z);
        Vector3 vc = new(c.X,c.Y,end), vd = new(d.X,d.Y,end);
        var n = (vb-va).Cross(vd-va).Normalized();
        int start = Vertex(va,n,paint);
        Vertex(vb,n,paint); Vertex(vc,n,paint); Vertex(vd,n,paint);
        Tri(start,start+2,start+1); Tri(start,start+3,start+2);
    }

    // Closed double-beveled extrusion. Silhouette and rim widths are authored,
    // so a thin illuminated trim does not disappear at inventory scale.
    void Plate(Color paint,float z,float depth,params Vector2[] path)
    {
        if (Geometry2D.IsPolygonClockwise(path)) System.Array.Reverse(path);
        var tris = Geometry2D.TriangulatePolygon(path);
        if (tris.Length == 0) throw new System.ArgumentException("Invalid panel contour");
        var inner = new Vector2[path.Length];
        float lip = Mathf.Min(depth*.24f,4.5f);
        float front = z+depth*.5f, back = z-depth*.5f;
        for(int i=0;i<path.Length;i++)
        {
            var a = path[i]-path[(i+path.Length-1)%path.Length];
            var b = path[(i+1)%path.Length]-path[i];
            var bisector = a.Normalized()+b.Normalized();
            inner[i] = path[i] + new Vector2(-bisector.Y,bisector.X).Normalized()
                * Mathf.Min(lip,.31f*Mathf.Min(a.Length(),b.Length()));
        }
        int start = points.Count;
        foreach(var p in inner)
        {
            Vertex(new(p.X,p.Y,front),Vector3.Back,paint);
            Vertex(new(p.X,p.Y,back),Vector3.Forward,paint);
        }
        for(int i=0;i<tris.Length;i+=3)
        {
            int a=start+tris[i]*2,b=start+tris[i+1]*2,c=start+tris[i+2]*2;
            Tri(a,c,b); Tri(a+1,b+1,c+1);
        }
        for(int i=0;i<path.Length;i++)
        {
            int j = (i+1)%path.Length;
            Strip(inner[i],inner[j],path[j],path[i],back,back+lip,paint);
            Strip(path[i],path[j],path[j],path[i],back+lip,front-lip,paint);
            Strip(path[i],path[j],inner[j],inner[i],front-lip,front,paint);
        }
    }

    void Block(Color paint,float x,float y,float z,float w,float h,float depth,float angle=0,float cut=9)
    {
        cut=Mathf.Min(cut,.26f*Mathf.Min(w,h));
        float a=w*.5f,b=h*.5f;
        Vector2 P(float dx,float dy) => new Vector2(dx,dy).Rotated(Mathf.DegToRad(angle))+new Vector2(x,y);
        Plate(paint,z,depth,P(-a+cut,-b),P(a-cut,-b),P(a,-b+cut),P(a,b-cut),
            P(a-cut,b),P(-a+cut,b),P(-a,b-cut),P(-a,-b+cut));
    }
    void Disc(Color paint,float x,float y,float z,float radius,float depth,int sides=20,float angle=0)
    {
        Vector2[] path=new Vector2[sides];
        for(int i=0;i<sides;i++) path[i]=new Vector2(x,y)+Vector2.FromAngle(Mathf.Tau*i/sides+Mathf.DegToRad(angle))*radius;
        Plate(paint,z,depth,path);
    }
    void Rim(Color paint,float x,float y,float z,float radius,float width,float depth,float start=0,float arc=360)
    {
        int steps=Mathf.CeilToInt(arc/12);
        Vector2 P(int i,float r) => new Vector2(x,y)+Vector2.FromAngle(Mathf.DegToRad(start+arc*i/steps))*r;
        float near=z+depth*.5f, far=z-depth*.5f, inner=radius-width;
        for(int i=0;i<steps;i++)
        {
            var a=P(i,radius); var b=P(i+1,radius); var c=P(i+1,inner); var d=P(i,inner);
            Strip(a,b,c,d,near,near,paint); Strip(d,c,b,a,far,far,paint);
            Strip(a,b,b,a,far,near,paint); Strip(c,d,d,c,far,near,paint);
            if(i==0 && arc<360) Strip(d,a,a,d,far,near,paint);
            if(i==steps-1 && arc<360) Strip(b,c,c,b,far,near,paint);
        }
    }
    void Jewel(float x,float y,float face,float r,Color light)
    {
        Disc(Ink,x,y,face,r,8,12,15);
        Disc(Metal,x,y,face+4,r*.82f,5);
        Disc(Dark,x,y,face+7,r*.66f,5);
        Disc(light,x,y,face+10,r*.46f,4);
        Rim(Gold,x,y,face+9,r*.91f,r*.1f,3,27,78);
        Rim(White,x,y,face+9,r*.91f,r*.1f,3,201,101);
    }
    void Bars(float x,float y,float z,int count,float size=1)
    {
        for(int i=0;i<count;i++) Block(i==0 ? Gold : Ink,x+i*12*size,y,z,6*size,19*size,4,-23);
    }
    ArrayMesh Finish()
    {
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex]=points.ToArray();
        data[(int)Mesh.ArrayType.Normal]=normals.ToArray();
        data[(int)Mesh.ArrayType.Tangent]=tangents.ToArray();
        data[(int)Mesh.ArrayType.Color]=colors.ToArray();
        data[(int)Mesh.ArrayType.TexUV]=uv.ToArray();
        data[(int)Mesh.ArrayType.TexUV2]=metric.ToArray();
        data[(int)Mesh.ArrayType.Index]=indices.ToArray();
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
        return result;
    }

    // Geometry is immutable once fitted. Never cache the character material,
    // which holds the current pilot's expression and weather state.
    static readonly Dictionary<(int,string),ArrayMesh> cache = new();
    internal static ArrayMesh Get(PartDef part,string group = "")
    {
        var key = (part.Id,group);
        if(cache.TryGetValue(key,out var mesh)) return mesh;
        var model = new EquipmentMesh();
        switch(part.Cat)
        {
            case Cat.Hand: model.Hand(part.Wpn); break;
            case Cat.Shoulder: model.Shoulder(part.Wpn); break;
            case Cat.Exp: model.Emblem(part.Id); break;
            case Cat.Gen: model.Power(part.Id); break;
            case Cat.Fcs: model.Sensor(part.Id); break;
            default: model.Frame(part.Id,group); break;
        }
        return cache[key] = model.Finish();
    }
}
