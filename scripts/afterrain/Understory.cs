using Godot;
using System;
using System.Collections.Generic;

// Close botanical detail. Cells are deliberately smaller than canopy cells:
// submitting every leaf on an entire block would dominate the vertex budget.
internal sealed class Understory
{
    const int Span = 9;
    static readonly Vector3 Y = Vector3.Up;
    static Vector3 Axis(float a) => new(Mathf.Cos(a),0,Mathf.Sin(a));
    readonly Dictionary<(Vector2I cell, bool fern),List<Plant>> beds = new();
    readonly record struct Plant(Transform3D Pose, Color Variation);
    readonly Random scatter = new(72501);

    public void Sow(Vector3 p, float size, float age, bool fern = false)
    {
        var key = new Vector2I(Mathf.RoundToInt(p.X / Span),Mathf.RoundToInt(p.Z / Span));
        if (!beds.TryGetValue((key,fern),out var bed)) beds[(key,fern)] = bed = new();
        float angle = scatter.NextSingle() * Mathf.Tau;
        var scale = new Vector3(.91f+.36f*scatter.NextSingle(),.77f+.49f*scatter.NextSingle(),1) * size;
        var pose = new Transform3D(new Basis(Y,angle).ScaledLocal(scale),p-new Vector3(key.X*Span,.009f,key.Y*Span));
        bed.Add(new(pose,new Color(scatter.NextSingle(),age,scatter.NextSingle(),fern ? 1 : 0)));
    }

    public void Emit(Node3D group)
    {
        if (beds.Count==0) return;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://scripts/afterrain/understory.gdshader") };
        group.Call("bind_weather",material);
        var tuft = Build(false);
        var frond = Build(true);
        var garden = new Node3D { Name="Understory" };
        group.AddChild(garden);
        foreach (var (key,bed) in beds)
        {
            var mesh = new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData=true, Mesh=key.fern ? frond : tuft, InstanceCount=bed.Count };
            for(int i=0; i<bed.Count; i++)
            {
                mesh.SetInstanceTransform(i,bed[i].Pose);
                mesh.SetInstanceCustomData(i,bed[i].Variation);
            }
            garden.AddChild(new MultiMeshInstance3D {
                Position=new Vector3(key.cell.X*Span,0,key.cell.Y*Span), Multimesh=mesh, MaterialOverride=material,
                GIMode=GeometryInstance3D.GIModeEnum.Disabled, ExtraCullMargin=.22f,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd=22, VisibilityRangeEndMargin=2
            });
        }
        beds.Clear();
    }

    // All distances in metres. UV.x crosses a curled leaf, UV.y drives
    // bending. UV2 holds an independent weight for the whole frond and a
    // stable phase so pinnae stay attached when the plant moves.
    static ArrayMesh Build(bool fern)
    {
        var rng = new Random(fern ? 301 : 915);
        float R(float a,float b) => a+rng.NextSingle()*(b-a);
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var data = new List<Vector2>();
        var colors = new List<Color>();
        var full = new List<int>();
        var coarse = new List<int>();
        var olive = new Color(.083f,.177f,.048f);
        var fernTip = new Color(.242f,.339f,.076f);
        var straw = new Color(.406f,.296f,.126f);

        void Vertex(Vector3 p, Vector3 normal, Color tone, float u, float v, float weight, float phase)
        {
            points.Add(p); normals.Add(normal.Normalized());
            colors.Add(new(tone.R,tone.G,tone.B)); uv.Add(new(u,v)); data.Add(new(weight,phase));
        }
        void Connect(int k, bool keep)
        {
            full.AddRange([k-2,k-1,k,k,k-1,k+1]);
            if (keep) coarse.AddRange([k-2,k-1,k,k,k-1,k+1]);
        }
        void Ribbon(Vector3 root, Vector3 rise, Vector3 fall, Vector3 edge, Color paint,
            float phase, bool keep, int steps, float parent = -1)
        {
            bool attached = parent >= 0;
            var direction = edge.Cross(Y).Normalized();
            for (int j=0;j<=steps;j++)
            {
                float t=(float)j/steps;
                var center=root+rise*t+fall*(t*t);
                float w=attached ? .038f+.962f*Mathf.Pow(Mathf.Sin(Mathf.Pi*Mathf.Min(.99999f,t)),.81f) : 1-.965f*t*t;
                var wing=edge.Rotated(direction,(phase-.48f)*t*1.76f)*w;
                var normal=(Y*(.54f+t*.66f)+direction*(attached?.18f:.64f)*(1-t));
                float weight=attached ? parent : t;
                var c=paint*(attached ? .71f+.36f*t : .19f+.87f*Mathf.Sqrt(t));
                int k=points.Count;
                Vertex(center-wing,normal-edge.Normalized()*.274f,c*.83f,0,t,weight,phase);
                Vertex(center+wing,normal+edge.Normalized()*.274f,c,1,t,weight,phase);
                if(j>0) Connect(k,keep);
            }
        }
        if(fern)
        {
            for (int j=0;j<6;j++)
            {
                var d=Axis(j*2.39996f);
                var side=d.Cross(Y);
                float phase=R(0,1), span=R(.32f,.58f), height=R(.39f,.69f);
                var rise=Y*height+d*(span*.62f);
                var fall=d*(span*.38f)-Y*height*R(.43f,.84f);
                var green=olive.Lerp(fernTip,R(.05f,.87f));
                Ribbon(Vector3.Zero,rise,fall,side*.0041f,green,phase,true,10);
                for(int i=2;i<=10;i++)
                {
                    float t=i*.1f;
                    var root=rise*t+fall*(t*t);
                    float length=span*(.041f+.234f*Mathf.Sin(Mathf.Pi*(t+.02f)));
                    foreach(int sign in new[]{-1,1})
                    {
                        var axis=side*sign+d*(.31f+.39f*t);
                        var width=axis.Cross(Y)*(.145f*length);
                        Ribbon(root,(axis+Y*R(.21f,.51f))*length,(d*.18f-Y*.65f)*length,width,
                            green.Lerp(fernTip,t*.37f),phase,j<4 && i%2==0,5,t);
                    }
                }
            }
        }
        else
        {
            for (int j=0;j<34;j++)
            {
                float phase=R(0,1), spread=R(.04f,1);
                var d=Axis(2.39996f*j+R(-.34f,.34f));
                var side=d.Cross(Y);
                var root=d*(.108f*spread)+side*R(-.018f,.018f);
                float height=R(.22f,.52f)*(1-.38f*spread);
                var rise=(Y+d*(.09f+.34f*spread))*height;
                var fall=(d*(.72f*spread+.14f)-Y*(.63f*spread*spread)+side*R(-.23f,.17f))*height;
                var tone=j%9==2 ? straw : olive.Lerp(fernTip,R(0,.71f));
                Ribbon(root,rise,fall,side*R(.0031f,.0092f),tone*R(.59f,1.17f),phase,j%3==0,5);
            }
            for(int j=0;j<2;j++)
            {
                var d=Axis(.37f+j*2.83f);
                var side=d.Cross(Y);
                var rise=Y*R(.49f,.65f)+d*.067f;
                var fall=d*.117f-Y*.057f;
                float phase=R(.06f,.85f);
                Ribbon(Vector3.Zero,rise,fall,side*.0026f,straw*.74f,phase,false,5);
                for(int i=0;i<8;i++)
                {
                    float t=.81f+i*.023f;
                    var shoot=Axis(i*2.4f);
                    Ribbon(rise*t+fall*(t*t),Y*.038f+shoot*.012f,shoot*.009f,shoot.Cross(Y)*.0036f,
                        straw*R(.76f,1.26f),phase,false,2,t);
                }
            }
        }
        using var dataArray = new Godot.Collections.Array();
        dataArray.Resize((int)Mesh.ArrayType.Max);
        dataArray[(int)Mesh.ArrayType.Vertex]=points.ToArray();
        dataArray[(int)Mesh.ArrayType.Normal]=normals.ToArray();
        dataArray[(int)Mesh.ArrayType.TexUV]=uv.ToArray();
        dataArray[(int)Mesh.ArrayType.TexUV2]=data.ToArray();
        dataArray[(int)Mesh.ArrayType.Color]=colors.ToArray();
        dataArray[(int)Mesh.ArrayType.Index]=full.ToArray();
        using var lod=new Godot.Collections.Dictionary();
        lod[.009f]=coarse.ToArray();
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,dataArray,null,lod);
        return mesh;
    }
}
