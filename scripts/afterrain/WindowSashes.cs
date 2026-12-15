using Godot;
using System.Collections.Generic;

// One shared roll-formed profile. Split the instances spatially, since a
// single MultiMesh would draw the frames of the entire city for every view.
internal sealed class WindowSashes
{
    const float Bin = 32f;
    readonly Dictionary<Vector2I,List<Transform3D>> groups = new();
    readonly Dictionary<Vector2I,List<(Transform3D pose,Color data,float jamb)>> windows = new();
    internal static readonly bool Transmission = RenderingServer.GetCurrentRenderingMethod()=="forward_plus"
        && System.Array.IndexOf(OS.GetCmdlineUserArgs(),"--no-rain-glass")<0;

    public void Row(Vector3 origin, Vector3 across, Vector3 normal, float bay,
                    int bays, float height, float style, int floor, float salt)
    {
        float jamb = style >= .68f ? .576f : .286f;
        float bottom = style >= .48f ? 1.50f : 1.35f;
        float top = Mathf.Min(style >= .68f ? 3.16f : 3.28f, height - .36f);
        float transom = bottom + (top-bottom)*(style >= .4f ? .75f : .63f);
        int panes = style < .43f ? 3 : 2;
        const float radius = .032f;
        float span = (bay-2*jamb)/panes;
        bool split = floor==0 || style>.34f;
        for (int i=0;i<bays;i++)
        {
            float start = i*bay+jamb;
            if (Transmission)
            {
                float width=span*panes;
                var center=origin+across*(start+width*.5f)+Vector3.Up*((top+bottom)*.5f);
                var key=new Vector2I(Mathf.FloorToInt(center.X/Bin),Mathf.FloorToInt(center.Z/Bin));
                if (!windows.TryGetValue(key,out var list)) windows[key]=list=new();
                var basis=new Basis(across*width,Vector3.Up*(top-bottom),normal);
                float cut=split ? (transom-bottom)/(top-bottom) : 0;
                list.Add((new Transform3D(basis,center),new Color(Mathf.Floor(salt*255),i,floor,panes+cut),jamb));
            }
            for (int j=0;j<=panes;j++)
            {
                float x = start+j*span;
                float left = x+(j==0 ? radius : 0);
                float right = x+span-(j==panes-1 ? radius : 0);
                float post = left-(j==panes ? radius : 0);
                Bar(post,(top+bottom)*.5f,top-bottom,true);
                if (j==panes) break;
                float run = right-left-2*radius;
                float mid = (left+right)*.5f;
                Bar(mid,bottom+radius,run,false);
                Bar(mid,top-radius,run,false);
                if (split) Bar(mid,transom,run,false);
            }
        }

        void Bar(float x,float y,float length,bool upright)
        {
            var center = origin+across*x+Vector3.Up*y;
            var key = new Vector2I(Mathf.FloorToInt(center.X/Bin),Mathf.FloorToInt(center.Z/Bin));
            if (!groups.TryGetValue(key,out var batch)) groups[key]=batch=new();
            var basis = upright ? new Basis(Vector3.Up*length,-across,normal)
                                : new Basis(across*length,Vector3.Up,normal);
            batch.Add(new Transform3D(basis, center));
        }
    }

    static ArrayMesh Profile()
    {
        // Glass sits at z=0. Set a narrow back seal under a recessed web,
        // followed by the chamfered face and rolled rims of the steel cap.
        Vector2[] profile = {
            new(-.028f,.002f), new(-.028f,.026f), new(-.018f,.034f),
            new(-.018f,.092f), new(-.032f,.10f), new(-.032f,.119f),
            new(-.024f,.127f), new(.024f,.127f), new(.032f,.119f),
            new(.032f,.10f), new(.018f,.092f), new(.018f,.034f),
            new(.028f,.026f), new(.028f,.002f)
        };
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=1;i<profile.Length;i++)
        {
            var a=profile[i-1]; var b=profile[i];
            var normal=new Vector3(0,a.Y-b.Y,b.X-a.X).Normalized();
            void Vertex(float x,Vector2 yz)
            {
                mesh.SetNormal(normal);
                mesh.SetUV(new Vector2(x,yz.X));
                mesh.AddVertex(new Vector3(x,yz.X,yz.Y));
            }
            Vertex(-.5f,a); Vertex(-.5f,b); Vertex(.5f,b);
            Vertex(-.5f,a); Vertex(.5f,b); Vertex(.5f,a);
        }
        mesh.Index();
        return mesh.Commit();
    }

    public void Emit(Node3D root)
    {
        if (groups.Count==0) return;
        var material=new ShaderMaterial { Shader=GD.Load<Shader>("res://scripts/afterrain/sash.gdshader") };
        material.SetShaderParameter("mill_detail",GD.Load<Texture2D>("res://scripts/afterrain/mill_detail.png"));
        root.Call("bind_weather",material);
        var mesh=Profile();
        foreach(var (cell,parts) in groups)
        {
            var origin=new Vector3((cell.X+.5f)*Bin,0,(cell.Y+.5f)*Bin);
            var batch=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                Mesh=mesh,InstanceCount=parts.Count };
            for(int i=0;i<parts.Count;i++) batch.SetInstanceTransform(i,parts[i].Translated(-origin));
            root.AddChild(new MultiMeshInstance3D {
                Name=$"RainSash_{cell.X}_{cell.Y}", Position=origin, Multimesh=batch,
                MaterialOverride=material, GIMode=GeometryInstance3D.GIModeEnum.Disabled,
                VisibilityRangeEnd=57, VisibilityRangeEndMargin=3
            });
        }
        groups.Clear();
        if (windows.Count==0) return;
        var glass=new ShaderMaterial { Shader=GD.Load<Shader>("res://scripts/afterrain/pane.gdshader"),
            RenderPriority=-32 };
        glass.SetShaderParameter("mill_detail",GD.Load<Texture2D>("res://scripts/afterrain/mill_detail.png"));
        root.Call("bind_weather",glass);
        var room=new ShaderMaterial { Shader=GD.Load<Shader>("res://scripts/afterrain/recess.gdshader") };
        root.Call("bind_weather",room);
        room.SetShaderParameter("plaster",GD.Load<Texture2D>("res://scripts/afterrain/wall.png"));
        var opening=Recess(room,glass);
        foreach(var (cell,parts) in windows)
        {
            var origin=new Vector3((cell.X+.5f)*Bin,0,(cell.Y+.5f)*Bin);
            var batch=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                Mesh=opening,UseCustomData=true,InstanceCount=parts.Count };
            for(int i=0;i<parts.Count;i++)
            {
                batch.SetInstanceTransform(i,parts[i].pose.Translated(-origin));
                batch.SetInstanceCustomData(i,parts[i].data);
            }
            var bays=new MultiMeshInstance3D {
                Name=$"RainBay_{cell.X}_{cell.Y}",Position=origin,Multimesh=batch,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode=GeometryInstance3D.GIModeEnum.Disabled,VisibilityRangeEnd=56
            };
            bays.SetMeta("jamb_width",parts.ConvertAll(part=>part.jamb).ToArray());
            root.AddChild(bays);
        }
        windows.Clear();
    }

    // Both surfaces share one instance buffer. XY is normalized to the
    // opening, Z is metres. The returns taper to clear adjoining corner bays.
    static ArrayMesh Recess(Material room,Material glass)
    {
        var mesh=new SurfaceTool();
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int part)
        {
            var normal=(d-a).Cross(b-a).Normalized();
            void V(Vector3 p,float u,float v)
            {
                mesh.SetNormal(normal);
                mesh.SetUV(new Vector2(u,v));
                mesh.SetUV2(new Vector2(part,0));
                mesh.AddVertex(p);
            }
            V(a,0,0); V(b,0,1); V(c,1,1); V(a,0,0); V(c,1,1); V(d,1,0);
        }
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        mesh.SetMaterial(room);
        Vector3 a=new(-.5f,-.5f,0), b=new(-.5f,.5f,0), c=new(.5f,.5f,0), d=new(.5f,-.5f,0);
        Vector3 e=new(-.41f,-.5f,-.54f), f=new(-.41f,.5f,-.54f), g=new(.41f,.5f,-.54f), h=new(.41f,-.5f,-.54f);
        Face(e,f,g,h,0);
        Face(a,b,f,e,1); Face(h,g,c,d,1);
        Face(a,e,h,d,1); Face(f,b,c,g,1);
        // A louvred blind, its tapes and a steel stud at different depths.
        for (int i=0;i<13;i++)
        {
            float y=.451f-i*.039f;
            Face(new(-.46f,y,-.089f),new(-.46f,y+.031f,-.14f),
                new(.46f,y+.031f,-.14f),new(.46f,y,-.089f),2);
        }
        foreach (float x in new[]{-.31f,.31f})
            Face(new(x,0,-.08f),new(x,.5f,-.08f),new(x+.005f,.5f,-.08f),new(x+.005f,0,-.08f),3);
        Face(new(-.25f,-.5f,-.34f),new(-.25f,.5f,-.34f),new(-.22f,.5f,-.34f),new(-.22f,-.5f,-.34f),4);
        mesh.Index();
        var result=mesh.Commit();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        mesh.SetMaterial(glass);
        Face(a,b,c,d,0);
        mesh.Index();
        return mesh.Commit(result);
    }
}
