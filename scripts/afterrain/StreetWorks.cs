using Godot;
using System;
using System.Collections.Generic;

// Street furniture is authored in metres. A type shares one indexed mesh and
// a coarse index buffer across the city. Instances are culled per street cell.
internal sealed class StreetWorks
{
    internal enum Kind { Median, Skip, Cargo, Sacks, Bundle, Riser, Shutter, Condenser, Drain, Debris,
        Refuse, Page, Chunk, Tyre, Scar, Spill, Post }
    enum Surface { Stone, Steel, Paint, Stripe, Reflector, Recess, Wood, Canvas, Glass, Enamel, Lamp, Leaf,
        Rubber, Paper, Patch, Oil, Vinyl, Aggregate, Sediment }
    readonly Dictionary<(Kind type, int x, int z),List<Transform3D>> cells = new();
    const int Cell = 64;
    static readonly Vector3 X=Vector3.Right,Y=Vector3.Up,Z=Vector3.Back;
    static readonly Color Rust=new("995131"), Zinc=new("84857d"), Tar=new("292728"),
        Chalk=new("c8bda4"), Sage=new("48615c"), Amber=new("e1953a"), Bone=new("a09a85");
    static Vector3 Extent(Kind type) => type switch
    {
        Kind.Median=>new(3.2f,1.16f,.6f), Kind.Sacks=>new(4.4f,1.1f,1), Kind.Bundle=>new(1.2f,.5f,1),
        Kind.Skip=>new(2.3f,1.2f,1.2f), Kind.Cargo=>new(1.4f,1.2f,1.4f), Kind.Shutter=>new(3,3.43f,.34f),
        Kind.Refuse=>new(.74f,.44f,.6f),Kind.Page=>new(.38f,.02f,.4f),Kind.Chunk=>new(.7f,.49f,.7f),
        Kind.Tyre=>new(.62f,.26f,.62f),Kind.Scar=>new(1,.02f,1),Kind.Spill=>new(1,.015f,1),
        Kind.Post=>new(.12f,.12f,2.7f),_=>Vector3.One
    };

    internal void Add(Kind kind, Transform3D pose, Vector3? size=null)
    {
        var p=pose.Origin;
        var key=(kind,Mathf.FloorToInt(p.X/Cell),Mathf.FloorToInt(p.Z/Cell));
        if(!cells.TryGetValue(key,out var bucket)) cells[key]=bucket=new();
        bucket.Add(size.HasValue ? pose.ScaledLocal(size.Value/Extent(kind)) : pose);
    }

    internal void Emit(Node3D root,ShaderMaterial road=null,List<Vector4> contacts=null)
    {
        var material=new ShaderMaterial { Shader=GD.Load<Shader>("res://scripts/afterrain/works.gdshader") };
        AfterRain.BindStone(material);
        AfterRain.BindSurface(material,"patina");
        material.SetShaderParameter("chips",GD.Load<Texture2D>("res://scripts/afterrain/wall.png"));
        material.SetShaderParameter("aggregate",GD.Load<Texture2D>("res://scripts/afterrain/road.png"));
        root.Call("bind_field",material);
        var bevels=AfterRain.Detailed && ClassDB.ClassExists("AfterRainDetail") ? root : null;
        var meshes=new Dictionary<Kind,ArrayMesh>();
        var totals=new Dictionary<Kind,int>();
        foreach(var (key,list) in cells)
        {
            var type=key.type;
            if (!meshes.TryGetValue(type,out var mesh)) meshes[type]=mesh=Build(type,bevels);
            totals[type]=totals.GetValueOrDefault(type)+list.Count;
            var center=new Vector3((key.x+.5f)*Cell,0,(key.z+.5f)*Cell);
            var batch=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData=true,Mesh=mesh,InstanceCount=list.Count };
            for(int i=0;i<list.Count;i++)
            {
                var pose=list[i];
                var seed=Mathf.PosMod(pose.Origin.X*37.356f + pose.Origin.Z*18.271f,.997f);
                if (type==Kind.Debris)
                {
                    pose=pose.RotatedLocal(Y,(seed-.5f)*1.46f);
                    pose=pose.ScaledLocal(new Vector3(.74f+.47f*seed,.69f+.62f*seed,1.26f-.37f*seed));
                }
                if (contacts!=null && bevels!=null && type is Kind.Tyre or Kind.Post or Kind.Median or Kind.Cargo
                    or Kind.Chunk or Kind.Refuse or Kind.Skip or Kind.Sacks or Kind.Bundle)
                {
                    var half=Extent(type)*pose.Basis.Scale.Abs()*.5f;
                    if (pose.Origin.Y>=-.1f && pose.Origin.Y<half.Y+.21f)
                    {
                        var x=pose.Basis.X;
                        bool round=type is Kind.Tyre or Kind.Chunk or Kind.Refuse;
                        contacts.Add(new Vector4(pose.Origin.X,pose.Origin.Z,half.X,half.Z));
                        contacts.Add(new Vector4(x.X,x.Z,round?1f:.18f,type==Kind.Post?.68f:.89f));
                    }
                }
                batch.SetInstanceTransform(i,pose.Translated(-center));
                batch.SetInstanceCustomData(i,new Color(seed,.86f+seed*.24f,0,1));
            }
            bool small=type>=Kind.Drain;
            bool ground=type is Kind.Drain or Kind.Page or Kind.Scar or Kind.Spill;
            bool fixture=type is Kind.Riser or Kind.Shutter or Kind.Condenser;
            root.AddChild(new MultiMeshInstance3D { Name=$"Street{type}_{key.x}_{key.z}", Position=center,
                Multimesh=batch, MaterialOverride=material, GIMode=GeometryInstance3D.GIModeEnum.Disabled,
                CastShadow=ground?GeometryInstance3D.ShadowCastingSetting.Off:GeometryInstance3D.ShadowCastingSetting.On,
                VisibilityRangeEnd=small?57:fixture?92:195, VisibilityRangeEndMargin=5 });
        }
        if (contacts is { Count: >0 } && bevels!=null && road!=null)
            root.Call("bind_ground_contacts",road,contacts.ToArray());
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"--rain-study")>=0)
            foreach(var (type,count) in totals) GD.Print($"STREET_KIT {type} instances={count} tris={meshes[type].SurfaceGetArrayIndexLen(0)/3}");
        cells.Clear();
    }

    readonly List<Vector3> vertices=new(), normals=new();
    readonly List<Vector2> uv=new(), ids=new();
    readonly List<Color> tint=new();
    readonly List<int> triangles=new(), reduced=new(), boxes=new();
    bool detail;
    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward,Color paint,Surface surface)
    {
        var normal=(c-a).Cross(d-b).Normalized();
        bool flip=normal.Dot(outward)>0;
        if(!flip) normal=-normal;
        int k=vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        uv.Add(Vector2.Zero); uv.Add(Vector2.Right); uv.Add(Vector2.One); uv.Add(Vector2.Down);
        var albedo=paint.SrgbToLinear();
        for(int j=0;j<4;j++)
        {
            ids.Add(new Vector2((int)surface,0)); normals.Add(normal); tint.Add(albedo);
        }
        void Index(int j) { triangles.Add(j); if(!detail) reduced.Add(j); }
        Index(k); Index(k+(flip?2:1)); Index(k+(flip?1:2));
        if (c!=d) { Index(k); Index(k+(flip?3:2)); Index(k+(flip?2:3)); }
    }

    void Box(Vector3 center,Vector3 size,Color paint,Surface surface=Surface.Steel,Basis? rotation=null)
    {
        // Keep foil, labels and individual grille wires thin. Send major
        // housings and rails to the engine as runs of six oriented faces.
        if (Mathf.Min(size.X,Mathf.Min(size.Y,size.Z))>=.034f && surface!=Surface.Recess)
            boxes.Add(vertices.Count);
        var b=(rotation??Basis.Identity).ScaledLocal(size*.5f);
        for (int axis=0;axis<3;axis++)
        for (int s=-1;s<=1;s+=2)
        {
            var n=b[axis]*s;
            var u=b[(axis+1)%3]; var v=b[(axis+2)%3];
            var p=center+n;
            Quad(p-u-v,p+u-v,p+u+v,p-u+v,n,paint,surface);
        }
    }

    void Tube(Vector3 a,Vector3 b,float radius,Color paint,Surface surface=Surface.Steel,int sides=10)
    {
        if (radius>.052f) sides=Math.Max(18,sides);
        var axis=(b-a).Normalized();
        var x=axis.Cross(Mathf.Abs(axis.Y)>.9f?X:Y).Normalized();
        var z=x.Cross(axis);
        Vector3 Ray(int j)=>radius*(x*Mathf.Cos(Mathf.Tau*j/sides)+z*Mathf.Sin(Mathf.Tau*j/sides));
        for(int i=0;i<sides;i++)
        {
            var u=Ray(i); var v=Ray((i+1)%sides);
            Quad(a+u,b+u,b+v,a+v,u+v,paint,surface);
            // Smooth only the cylindrical wall, keeping a sharp cap.
            normals[^4]=normals[^3]=u.Normalized();
            normals[^2]=normals[^1]=v.Normalized();
            Quad(a+u,a+v,a,a,-axis,paint,surface);
            Quad(b+u,b+v,b,b,axis,paint,surface);
        }
    }

    // Link clipped rectangular rings to form bevels, dents and tapered sides.
    readonly record struct Slice(float Height,float W,float D,float R,float Shift=0);
    void Shell(Vector3 p,Color paint,Surface finish,params Slice[] rings)
    {
        Vector3 Corner(Slice row,int i)
        {
            int sx=i is 0 or 1 or 6 or 7 ? -1:1, sz=i < 4 ? -1:1;
            bool edge=i is 1 or 2 or 5 or 6;
            return p+new Vector3(sx*(row.W-(edge?row.R:0))+row.Shift,row.Height,sz*(row.D-(edge?0:row.R)));
        }
        for (int i=0;i<8;i++)
        {
            int j=(i+1)%8;
            for (int r=1;r<rings.Length;r++)
            {
                var a=Corner(rings[r-1],i); var b=Corner(rings[r-1],j);
                Quad(a,b,Corner(rings[r],j),Corner(rings[r],i),(a+b-2*p)*new Vector3(1,0,1),paint,finish);
            }
            foreach (var row in new[]{rings[0],rings[^1]})
            {
                var mid=p+Y*row.Height+X*row.Shift;
                Quad(Corner(row,i),Corner(row,j),mid,mid,row.Height==rings[0].Height?-Y:Y,paint,finish);
            }
        }
    }

    void Median()
    {
        Shell(Vector3.Zero,Bone,Surface.Stone,new(0,1.59f,.29f,.054f),new(.15f,1.59f,.3f,.038f),
            new(.42f,1.578f,.171f,.027f),new(1.104f,1.56f,.126f,.023f),new(1.16f,1.51f,.094f,.031f));
        detail=true;
        foreach(int s in new[]{-1,1})
        {
            Box(new(0,.846f,s*.15f),new(2.96f,.266f,.012f),Amber,Surface.Stripe,new Basis(X,-.064f*s));
            foreach(float x in new[]{-1.29f,-.85f,.85f,1.29f})
                Tube(new(x,.576f,s*.157f),new(x,.576f,s*.169f),.028f,Tar,Surface.Recess);
            Box(new(s*1.568f,.86f,0),new(.018f,.31f,.187f),Tar);
            Box(new(s*1.582f,.86f,0),new(.014f,.258f,.136f),Amber,Surface.Reflector);
            float center=.96f*s;
            for(int k=-1;k<=1;k+=2)
                Tube(new(center+.076f*k,1.15f,0),new(center+.076f*k,1.236f,0),.014f,Rust);
            Tube(new(center-.083f,1.23f,0),new(center+.083f,1.23f,0),.015f,Rust);
            foreach(float x in new[]{-.92f,.92f})
                Box(new(x,.046f,s*.295f),new(.26f,.098f,.013f),Tar,Surface.Recess);
        }
    }

    void Skip()
    {
        Shell(Y*.12f,Sage,Surface.Paint,new(0,.906f,.433f,.04f),new(.092f,.983f,.468f,.06f),
            new(.875f,1.083f,.573f,.034f),new(.925f,1.121f,.578f,.026f));
        Box(Y*1.053f,new(2.26f,.083f,1.2f),Zinc);
        for(int s=-1;s<=1;s+=2)
        {
            var tilt=new Basis(Z,s*.034f);
            Box(new(.553f*s,1.117f,0),new(1.082f,.091f,1.14f),Tar,Surface.Paint,tilt);
            detail=true;
            for(int i=-2;i<=2;i++)
                Box(new(.553f*s+i*.19f,1.17f+s*i*.0065f,0),new(.064f,.035f,1.06f),Zinc,Surface.Paint,tilt);
            for(int j=-3;j<=3;j++)
                Box(new(j*.292f,.61f,.54f*s),new(.061f,.775f,.058f),Sage,Surface.Paint,new Basis(X,s*.13f));
            Box(new(.448f,.724f,.612f*s),new(.51f,.286f,.016f),Chalk,Surface.Enamel);
            Box(new(s*1.08f,.74f,0),new(.11f,.157f,.61f),Rust);
            foreach(int k in new[]{-1,1})
            {
                Vector3 p=new(s*.89f,.112f,k*.363f);
                Tube(p-X*.056f,p+X*.056f,.112f,Tar,Surface.Recess,14);
                Tube(p-X*.063f,p+X*.063f,.063f,Zinc);
                Box(new(.947f*s,.735f,.59f*k),new(.117f,.41f,.016f),Amber,Surface.Stripe,new Basis(X,k*.125f));
            }
            detail=false;
        }
    }

    void Cargo()
    {
        Shell(Vector3.Zero,new Color("845534"),Surface.Wood,new(0,.638f,.638f,.06f),new(1.18f,.638f,.638f,.06f));
        for(int s=-1;s<=1;s+=2)
        {
            foreach(float y in new[]{.086f,1.111f})
            {
                Box(new(0,y,.661f*s),new(1.4f,.172f,.074f),Bone,Surface.Wood);
                Box(new(.661f*s,y,0),new(.074f,.172f,1.23f),Bone,Surface.Wood);
            }
            detail=true;
            for(int j=-1;j<=1;j+=2)
            {
                Box(new(.53f*j,.6f,.657f*s),new(.136f,.87f,.082f),Bone,Surface.Wood);
                Box(new(.657f*s,.6f,.53f*j),new(.082f,.87f,.136f),Bone,Surface.Wood);
                Box(new(.346f*j,.6f,.699f*s),new(.045f,1.2f,.017f),Zinc);
                if(s>0) Box(new(.346f*j,1.189f,0),new(.045f,.027f,1.395f),Zinc);
            }
            Box(new(0,.606f,.671f*s),new(.113f,1.138f,.063f),Bone,Surface.Wood,new Basis(Z,.785f*s));
            Box(new(.673f*s,.6f,0),new(.07f,1.144f,.12f),Bone,Surface.Wood,new Basis(X,.787f*s));
            detail=false;
        }
    }

    void Sandbags(bool small)
    {
        var rng=new Random(278);
        int rows=small?2:4, cols=small?2:6;
        float length=(small?1.2f:4.4f)/cols, h=(small?.5f:1.1f)/rows;
        for(int i=0;i<rows;i++)
        for(int k=-1;k<=1;k+=2)
        for(int j=0;j<cols;j++)
        {
            var p=new Vector3((j-cols*.5f+.5f)*length+.061f*Mathf.Sin(i*3.9f),i*h,.24f*k+.026f*rng.NextSingle());
            float w=length*.51f;
            var cloth=Bone.Lerp(new Color("786546"),rng.NextSingle());
            Shell(p,cloth,Surface.Canvas,new(0,w-.044f,.188f,.074f),new(h*.44f,w,.257f,.069f),
                new(h*.8f,w-.016f,.232f,.076f,.02f),new(h+.007f,w-.081f,.174f,.09f));
            detail=true;
            Box(p+new Vector3(0,h*.46f,.255f*k),new(length*.81f,.012f,.014f),Chalk,Surface.Canvas);
            detail=false;
        }
    }

    void Riser()
    {
        // Broken iron downpipe, strap clamps and a weatherproof fuse cabinet.
        var p=Z*.269f;
        Tube(p+Y*.41f,p+Y*4.82f,.079f,Rust);
        Tube(p+Y*.4f,p+Y*.22f+Z*.128f,.084f,Rust);
        Tube(p+Y*4.8f,p+Y*5.06f-Z*.19f,.081f,Rust);
        Box(new(-.464f,1.12f,.134f),new(.477f,.681f,.2f),Sage,Surface.Paint);
        detail=true;
        for(int i=0;i<4;i++)
        {
            float y=.57f+1.306f*i;
            Tube(p+Y*y,p+Y*(y+.082f),.095f,Zinc);
            Box(new(0,y+.04f,.19f),new(.26f,.061f,.092f),Tar);
        }
        Tube(new(-.31f,0,.134f),new(-.31f,2.8f,.134f),.019f,Zinc);
        Tube(new(-.31f,2.8f,.134f),new(-.31f,3.1f,0),.019f,Zinc);
        Box(new(-.464f,1.12f,.244f),new(.412f,.61f,.027f),Zinc,Surface.Paint);
        Box(new(-.464f,1.22f,.265f),new(.231f,.124f,.014f),Bone,Surface.Enamel);
        for(int i=0;i<5;i++) Box(new(-.494f,.904f+i*.031f,.264f),new(.216f,.014f,.013f),Tar,Surface.Recess);
        Box(new(-.285f,1.094f,.27f),new(.027f,.14f,.044f),Rust);
        Tube(p+Y*.223f+Z*.13f,p+Y*.212f+Z*.138f,.069f,Tar,Surface.Recess);
        for(int i=0;i<2;i++)
        {
            var start=new Vector3(-.63f+.07f*i,1.44f,.131f);
            for(int j=0;j<9;j++)
            {
                float t=(j+1)/9f;
                var next=new Vector3(-.63f+.07f*i+.416f*t,1.44f+.875f*t+.13f*Mathf.Sin(t*5.4f+i),.131f);
                Tube(start,next,.013f,Tar,Surface.Recess,6);
                start=next;
            }
        }
    }

    void Shutter()
    {
        Box(new(0,1.555f,.118f),new(2.91f,3.11f,.123f),Tar,Surface.Recess);
        Box(new(0,1.63f,.192f),new(2.821f,2.9f,.045f),Zinc,Surface.Paint);
        Box(new(0,3.24f,.197f),new(3,.38f,.276f),Sage,Surface.Paint);
        foreach(int s in new[]{-1,1})
            Box(new(s*1.443f,1.55f,.18f),new(.107f,3.1f,.188f),Rust);
        detail=true;
        for(int j=0;j<25;j++)
        {
            float bend=Mathf.Max(0,1-j*.176f);
            Box(new(0,.211f+j*.115f,.228f+.037f*bend),new(2.804f,.042f,.036f),Zinc,Surface.Steel,new Basis(X,.39f+bend*.72f));
        }
        Box(new(0,.178f,.263f),new(2.802f,.113f,.077f),Rust);
        Box(new(0,3.23f,.343f),new(1.314f,.252f,.035f),Chalk,Surface.Enamel);
        for(int s=-1;s<=1;s+=2)
        {
            Box(new(s*1.439f,.801f,.283f),new(.091f,1.34f,.017f),Amber,Surface.Stripe);
            Box(new(s*1.14f,3.24f,.35f),new(.306f,.15f,.116f),Tar);
            Box(new(s*1.14f,3.225f,.406f),new(.27f,.096f,.027f),Amber,Surface.Lamp);
        }
    }

    void Condenser()
    {
        Box(new(0,0,.287f),new(1.17f,.66f,.539f),Bone,Surface.Paint);
        Tube(new(-.214f,0,.54f),new(-.214f,0,.58f),.289f,Tar,Surface.Recess,20);
        detail=true;
        // Rolled fan guard and the recessed service door, all in the shared LOD.
        var hub=new Vector3(-.214f,0,.622f);
        for(int j=0;j<28;j++)
        {
            Vector3 Rim(int index)=>hub+new Basis(Z,Mathf.Tau*index/28).X*.285f;
            Tube(Rim(j),Rim(j+1),.011f,Zinc,Surface.Steel,5);
        }
        Box(new(.332f,.0f,.557f),new(.389f,.577f,.021f),Zinc,Surface.Paint);
        foreach(int sx in new[]{-1,1}) foreach(int sy in new[]{-1,1})
        {
            var pin=new Vector3(.332f+sx*.163f,sy*.26f,.57f);
            Tube(pin,pin+Z*.012f,.013f,Rust,Surface.Steel,6);
        }
        for(int j=0;j<6;j++)
        {
            var rot=new Basis(Z,Mathf.Tau*j/6);
            Box(new Vector3(-.214f,0,.588f)+rot.X*.153f,new(.216f,.078f,.019f),Zinc,Surface.Steel,rot*new Basis(X,.27f));
        }
        Tube(new(-.214f,0,.572f),new(-.214f,0,.611f),.063f,Zinc);
        for(int i=-6;i<=6;i++)
        {
            float w=Mathf.Sqrt(.0784f-i*i*.00173f)*2;
            Box(new(-.214f,i*.0416f,.618f),new(w,.012f,.01f),Zinc);
            Box(new(.328f,i*.037f,.576f),new(.328f,.015f,.018f),Tar,Surface.Recess);
        }
        foreach(float x in new[]{-.43f,.43f})
        {
            Box(new(x,-.358f,.294f),new(.058f,.056f,.6f),Rust);
            Box(new(x,-.515f,.269f),new(.053f,.639f,.053f),Rust,Surface.Steel,new Basis(X,1.02f));
        }
        Tube(new(.57f,-.08f,.188f),new(.91f,-.17f,.184f),.03f,Zinc);
        Tube(new(.91f,-.17f,.184f),new(.96f,.325f,0),.03f,Zinc);
    }

    void Drain()
    {
        Box(Y*.012f,new(.81f,.024f,1.22f),Tar,Surface.Recess);
        for(int s=-1;s<=1;s+=2)
        {
            Box(new(s*.39f,.023f,0),new(.058f,.03f,1.26f),Zinc);
            Box(new(0,.023f,s*.602f),new(.771f,.03f,.055f),Zinc);
        }
        Box(Y*.026f,new(.068f,.029f,1.16f),Rust);
        for(int i=-6;i<=6;i++) Box(new(0,.029f,i*.09f),new(.751f,.027f,.044f),Zinc);
        detail=true;
        for(int s=-1;s<=1;s+=2)
        for(int j=-2;j<=2;j++)
        {
            var p=new Vector3(s*.391f,.037f,j*.261f);
            Tube(p,p+Y*.009f,.018f,Tar,Surface.Steel,6);
        }
    }

    void Tyre()
    {
        // Closed radial section with a real opening, shoulder and tread blocks.
        Vector2[] profile=[new(.166f,-.096f),new(.18f,-.128f),new(.268f,-.122f),new(.31f,-.085f),
            new(.31f,.085f),new(.269f,.122f),new(.206f,.13f),new(.168f,.103f)];
        const int segments=40;
        static Vector3 Radial(int i)=>new(Mathf.Sin(Mathf.Tau*i/segments),0,Mathf.Cos(Mathf.Tau*i/segments));
        for(int i=0;i<segments;i++)
        {
            var a=Radial(i); var b=Radial(i+1);
            for(int j=0;j<profile.Length;j++)
            {
                var u=profile[j]; var v=profile[(j+1)%profile.Length];
                var n=a*(v.Y-u.Y)-Y*(v.X-u.X);
                Quad(a*u.X+Y*u.Y,b*u.X+Y*u.Y,b*v.X+Y*v.Y,a*v.X+Y*v.Y,n,Tar,Surface.Rubber);
                Vector3 Side(Vector3 dir,Vector2 section)=> (dir*section.Y-Y*section.X).Normalized();
                var first=v-profile[(j+profile.Length-1)%profile.Length];
                var last=profile[(j+2)%profile.Length]-u;
                normals[^4]=Side(a,first); normals[^3]=Side(b,first);
                normals[^2]=Side(b,last); normals[^1]=Side(a,last);
            }
            detail=true;
            var tangent=a.Cross(Y)*.018f;
            var basePoint=a*.314f;
            Quad(basePoint-tangent-Y*.076f,basePoint+tangent-Y*.076f,
                basePoint+tangent*2+Y*.076f,basePoint+Y*.076f,a,CharcoalRubber,Surface.Rubber);
            Quad(a*.245f+Y*.128f,b*.245f+Y*.128f,b*.251f+Y*.127f,a*.251f+Y*.127f,Y,Zinc,Surface.Rubber);
            detail=false;
        }
    }

    static readonly Color CharcoalRubber = new("171719");
    void Litter(Kind kind)
    {
        if(kind==Kind.Post)
        {
            Tube(-Z*1.34f,Z*1.34f,.058f,Zinc,Surface.Steel,12);
            Tube(-Z*1.34f,-Z*1.26f,.086f,Rust);
            detail=true;
            for(int i=0;i<3;i++) Tube(Z*(.64f+i*.177f),Z*(.72f+i*.177f),.061f,Amber,Surface.Reflector);
        }
        else if(kind==Kind.Chunk)
        {
            Fragment(new Random(831),new Vector3(0,-.255f,0),.422f,.49f,Bone,10);
            detail=true;
            Tube(new(-.04f,.11f,.09f),new(-.312f,.285f,.18f),.013f,Rust);
            Tube(new(-.312f,.285f,.18f),new(-.414f,.29f,.142f),.013f,Rust);
        }
        else if(kind==Kind.Refuse)
        {
            Shell(Vector3.Zero,Tar,Surface.Vinyl,new(-.236f,.284f,.23f,.108f),new(-.146f,.353f,.296f,.124f),
                new(.033f,.324f,.253f,.142f,-.043f),new(.111f,.235f,.194f,.134f),
                new(.181f,.036f,.045f,.022f,.069f),new(.23f,.087f,.071f,.033f,.096f));
            Tube(new(.061f,.168f,0),new(.07f,.19f,0),.057f,Bone,Surface.Canvas);
        }
        else if(kind==Kind.Page)
        {
            var fold=new Basis(X,.12f);
            Box(new(0,-.003f,-.041f),new(.38f,.003f,.31f),Chalk,Surface.Paper);
            Box(new(0,.003f,.157f),new(.38f,.003f,.09f),Chalk,Surface.Paper,fold.Inverse());
        }
        else
        {
            Quad(new(-.5f,0,-.5f),new(.5f,0,-.5f),new(.5f,0,.5f),new(-.5f,0,.5f),
                Y,Tar,kind==Kind.Scar?Surface.Patch:Surface.Oil);
        }
    }

    // A broken slab has a tilted fracture plane, a narrow chipped bevel
    // and a darker layer of exposed aggregate at the bottom.
    void Fragment(Random rng,Vector3 center,float radius,float h,Color paint,int sides)
    {
        var stone = new WeatheredStone(rng.Next(),center,radius,h,2*sides);
        int start = vertices.Count;
        var baseColor = paint.SrgbToLinear();
        for(int i=0;i<stone.Vertices.Length;i++)
        {
            vertices.Add(stone.Vertices[i]);
            normals.Add(stone.Normals[i]);
            uv.Add(new Vector2(.5f,stone.Light[i]));
            ids.Add(new Vector2((int)Surface.Aggregate,0));
            tint.Add(new Color(baseColor.R,baseColor.G,baseColor.B));
        }
        foreach(int index in stone.Indices)
        {
            triangles.Add(start+index);
            if (!detail) reduced.Add(start+index);
        }
    }

    void FallenLeaf(Vector3 p,Vector3 axis,Vector3 side,Color color,float curl)
    {
        // A folded midrib and two independently curled, serrated margins.
        // UVs run continuously along the entire leaf, not per face.
        int start=vertices.Count;
        var paint=color.SrgbToLinear();
        float h=axis.Length();
        for(int j=0;j<=9;j++)
        {
            float t=j/9f;
            float width=Mathf.Pow(Mathf.Max(.001f,Mathf.Sin(t*Mathf.Pi)),.72f)*(j%2==1?.94f:1.08f);
            var mid=p+axis*(2*t-1)+side*(.29f*curl*width)+Y*(h*(.07f*width+.22f*t*t));
            for(int k=-1;k<=1;k++)
            {
                var wing=side*k+Y*(Mathf.Abs(k)*h*(.15f+.14f*curl*k));
                vertices.Add(mid+wing*width);
                normals.Add((Y-side.Normalized()*(.42f*k+.24f*curl)).Normalized());
                ids.Add(new Vector2((int)Surface.Leaf,0));
                tint.Add(paint);
                uv.Add(new Vector2(t,.5f+.5f*k));
            }
            if(j==0) continue;
            for(int k=0;k<2;k++)
            {
                int a=start+3*(j-1)+k;
                triangles.AddRange([a,a+3,a+1,a+1,a+3,a+4]);
            }
        }
    }

    void Debris()
    {
        var rng=new Random(73);
        float R(float a,float b)=>a+(b-a)*rng.NextSingle();
        Vector3 Axis(float a)=>X*Mathf.Cos(a)+Z*Mathf.Sin(a);
        var shale=new Color("574e43");
        var brick=new Color("884c35");
        // Asymmetric impact fans with a size gradient, not evenly spaced stones.
        for(int j=0;j<6;j++)
        {
            var center=new Vector3((j-2.6f)*.458f,0,R(-.43f,.46f));
            float radius=R(.112f,.229f);
            var paint=j==3 ? brick.Darkened(.18f) : Bone.Lerp(shale,R(.15f,.91f));
            detail=false;
            Fragment(rng,center,radius,radius*R(.34f,.93f),paint,8);
            var u=X*(radius*2.17f);
            var v=Z*(radius*1.71f);
            var p=center+Y*R(.004f,.007f);
            Quad(p-u-v,p+u-v,p+u+v,p-u+v,Y,shale,Surface.Sediment);
            for(int k=0;k<20;k++)
            {
                detail=k>=2;
                float t=Mathf.Sqrt((k+.23f)/20f);
                var d=Axis(k*2.39996f+j*3.17f);
                var site=center+d*(radius*(.88f+t*R(.59f,2.33f)))+X*t*.22f;
                float size=radius*(1.06f-t)*R(.26f,.84f);
                var tone=paint.Lerp(k%7==2 ? brick : Tar,R(.04f,.87f));
                if(size>.009f) Fragment(rng,site,size,size*R(.29f,.79f),tone,k<6 ? 6 : 3);
            }
        }
        detail=true;
        for(int i=0;i<58;i++)
        {
            var p=new Vector3(R(-1.63f,1.61f),R(.006f,.013f),R(-.97f,.91f));
            var d=Axis(R(0,Mathf.Tau));
            float size=R(.036f,.093f);
            var a=d*size;
            var b=d.Cross(Y)*size*R(.24f,.59f);
            if(i%4==0)
            {
                // Angular pieces of safety glass catch a narrow highlight on the break.
                var tip=p+a+Y*R(.009f,.031f);
                Quad(p-a,p+b,tip,p-b*.34f,Y,new Color("719490"),Surface.Glass);
                Quad(p+b,tip,tip-Y*.004f,p+b-Y*.004f,b,Chalk,Surface.Glass);
                continue;
            }
            var leaf=Rust.Lerp(Amber,R(.01f,.81f)).Darkened(R(.21f,.51f));
            FallenLeaf(p,a,b*R(.65f,.93f),leaf,R(-1,1));
            if(i%5==1)
            {
                var knee=p+d*.21f+Y*.014f;
                Tube(p,knee,.008f,shale,Surface.Wood,5);
                Tube(knee,knee+d*.13f+b*2-Y*.016f,.005f,shale,Surface.Wood,5);
            }
        }
    }

    ArrayMesh Build(Kind type,GodotObject builder)
    {
        detail=false;
        switch(type)
        {
            case Kind.Median: Median(); break;
            case Kind.Skip: Skip(); break;
            case Kind.Cargo: Cargo(); break;
            case Kind.Sacks: case Kind.Bundle: Sandbags(type==Kind.Bundle); break;
            case Kind.Shutter: Shutter(); break;
            case Kind.Riser: Riser(); break;
            case Kind.Condenser: Condenser(); break;
            case Kind.Drain: Drain(); break;
            case Kind.Debris: Debris(); break;
            case Kind.Tyre: Tyre(); break;
            default: Litter(type); break;
        }
        using var data=new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();
        data[(int)Mesh.ArrayType.Normal]=normals.ToArray();
        data[(int)Mesh.ArrayType.TexUV]=uv.ToArray();
        data[(int)Mesh.ArrayType.TexUV2]=ids.ToArray();
        data[(int)Mesh.ArrayType.Color]=tint.ToArray();
        data[(int)Mesh.ArrayType.Index]=triangles.ToArray();
        using var lod=new Godot.Collections.Dictionary();
        if (reduced.Count<triangles.Count) lod[.059f]=reduced.ToArray();
        ArrayMesh mesh;
        if (builder!=null && boxes.Count>0)
            mesh=builder.Call("prop_mesh",data,boxes.ToArray(),reduced.ToArray()).As<ArrayMesh>();
        else
        {
            mesh=new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data,null,lod);
        }
        boxes.Clear();
        vertices.Clear(); normals.Clear(); uv.Clear(); ids.Clear(); tint.Clear(); triangles.Clear(); reduced.Clear();
        return mesh;
    }
}
