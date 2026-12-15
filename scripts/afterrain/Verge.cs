using Godot;
using System;

// A single opaque mesh per approach, local to the lift's street axes.
// The stones sit slightly below grade and are never used for collisions.
public static class RainVerge
{
    static readonly Vector3 Up = Vector3.Up;
    static Vector3 Axis(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));

    public static void Emit(Node3D root, Transform3D origin)
    {
        var random = new Random(unchecked((int)origin.Origin.X * 73291 ^ (int)origin.Origin.Z * 17929));
        float R(float lo, float hi) => lo + random.NextSingle() * (hi - lo);
        var dark = new Color(.055f,.052f,.053f);
        var stone = new Color(.33f,.306f,.259f);
        var sage = new Color(.198f,.287f,.088f);
        var lime = new Color(.41f,.5f,.136f);
        var litter = new Color(.38f,.223f,.069f);
        var bud = new Color(.984f,.554f,.092f);
        using var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        void Point(Vector3 p, Color c)
        {
            st.SetColor(new Color(c.R,c.G,c.B));
            st.AddVertex(p);
        }
        void Tri(Vector3 a, Vector3 b, Vector3 c, Color tint, float baseShade = 1, float tip = 1)
        {
            var normal = (c-a).Cross(b-a).Normalized();
            if (normal.Y < 0) { normal = -normal; (b,c) = (c,b); }
            st.SetNormal(normal);
            Point(a,tint * baseShade); Point(b,tint * tip); Point(c,tint * tip);
        }
        void Rock(Vector3 p, float radius, float h, Color tone, int sides)
        {
            var rock = new WeatheredStone(random.Next(),p,radius,h,sides*2+2);
            foreach(int j in rock.Indices)
            {
                st.SetNormal(rock.Normals[j]);
                Point(rock.Vertices[j],tone*(.81f*rock.Light[j]));
            }
        }
        void Bush(Vector3 p)
        {
            float a = R(0,Mathf.Tau);
            var young = sage.Lerp(lime,R(.06f,.89f));
            for (int j = 0; j < 13; j++)
            {
                var d = Axis(a+j*2.4f);
                var seam = d.Cross(Up) * R(.023f,.069f);
                var start = p + d * R(0,.082f);
                float h = R(.145f,.366f);
                var knee = start + d*R(.06f,.138f) + Up*(.78f*h);
                var end = knee + d*R(.084f,.185f) + Up*(h*R(-.18f,.21f));
                var tint = j % 6 == 1 ? litter : young * R(.52f,1.07f);
                // A rising midrib with two thin, drooping lobes.
                var last = start;
                var oldL = start;
                var oldR = start;
                for(int k=1;k<=7;k++)
                {
                    float t=k/7f;
                    var spine=start.Lerp(knee,t).Lerp(knee.Lerp(end,t),t);
                    float width=Mathf.Sin(t*Mathf.Pi);
                    var cross=seam*width*(.77f+.23f*t);
                    var down=Up*(width*.013f);
                    var left=spine-cross-down;
                    var right=spine+cross-down;
                    if(k>1)
                    {
                        Tri(oldL,last,spine,tint,.38f+.51f*t,.67f+.41f*t);
                        Tri(oldR,last,spine,tint,.36f+.5f*t,.65f+.35f*t);
                    }
                    if(k<7)
                    {
                        Tri(oldL,left,spine,tint,.23f+.5f*t,.53f+.54f*t);
                        Tri(oldR,right,spine,tint,.25f+.5f*t,.49f+.48f*t);
                    }
                    last=spine; oldL=left; oldR=right;
                }
            }
        }
        void Flower(Vector3 p)
        {
            float a = R(0,Mathf.Tau);
            var c = p + Axis(a)*.06f + Up*R(.255f,.357f);
            var width = Vector3.Right * .006f;
            Tri(p-width,p+width,c-width,sage,.31f);
            Tri(c+width,p+width,c-width,sage);
            var petal = new Color(.97f,R(.79f,.96f),R(.38f,.79f));
            for (int j = 0; j < 5; j++)
            {
                var d = Axis(a + j * Mathf.Tau / 5);
                var rim = c + d*R(.031f,.048f) + Up*R(.004f,.026f);
                var w = d.Cross(Up) * .020f;
                Tri(c,rim+w,rim-w,petal,.68f);
            }
            var heart = c + Up*.009f;
            Tri(heart+Axis(a)*.014f,heart+Axis(a+2.1f)*.014f,heart+Axis(a+4.2f)*.014f,bud);
        }
        void Patch(int sign, float z)
        {
            Vector3 P(float x, float dz) => new(sign*x,0,z+dz);
            float x = R(4.39f,5.24f);
            bool asphalt = random.Next(3)==0;
            Rock(P(x,0),R(.29f,.55f),asphalt ? R(.065f,.14f) : R(.13f,.314f),asphalt ? dark : stone,5);
            for (int i = 0; i < 3; i++)
                Rock(P(R(4.04f,5.44f),R(-.79f,.79f)),R(.105f,.303f),R(.048f,.139f),stone.Lerp(dark,R(.07f,.97f)),4);
            // Weathered grit at the edge of the bank.
            for (int i = 0; i < 5; i++)
            {
                float size=R(.029f,.091f);
                Rock(P(R(3.65f,5.35f),R(-1.12f,1.12f)),size,size*R(.31f,.66f),dark.Lerp(stone,R(.1f,.87f)),2);
            }
            Bush(P(R(4.1f,5.32f),R(-.78f,-.28f)));
            Bush(P(R(4.17f,5.33f),R(.28f,.81f)));
            if (random.Next(4) != 0)
            {
                float spot = R(-.8f,.8f);
                int blooms = random.Next(2,5);
                for (int k = 0; k < blooms; k++)
                    Flower(P(R(4.01f,4.45f),spot+R(-.23f,.23f)));
            }
        }
        // Ground patches do not modify the terrain collision surface.
        void Strip(int sign, float start, float end, int count)
        {
            float step = (end-start-2.6f)/count;
            for (int i=0; i<count; ++i)
                Patch(sign,start+1.3f+(i+R(.04f,.96f))*step);
        }
        foreach (int sign in new[] { -1, 1 })
        {
            Strip(sign,-31,-8,6);
            Strip(sign,-66,-46,5);
            Strip(sign,10,30,5);
        }
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://scripts/afterrain/verge.gdshader") };
        AfterRain.BindSurface(material,"cast");
        root.Call("bind_weather",material);
        root.AddChild(new MeshInstance3D
        {
            Name = "RainVerge", Transform = origin, Mesh = st.Commit(), MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled, VisibilityRangeEnd = 75
        });
        if (!AfterRain.Detailed) return;

        // Keep the roots fixed and give the close grass a tapered, curved
        // silhouette. All tufts along this avenue share a single draw call.
        using var grass = new SurfaceTool();
        grass.Begin(Mesh.PrimitiveType.Triangles);
        void BladeVertex(Vector3 p, Vector3 normal, Color c, float fraction)
        {
            grass.SetNormal(normal);
            grass.SetColor(c);
            grass.SetUV(new Vector2(0, fraction));
            grass.AddVertex(p);
        }
        for (int i = 0; i < 115; i++)
        {
            float z = R(6.7f, 34f) * (i % 4 < 2 ? 1 : -1);
            var anchor = new Vector3(R(3.85f,5.44f) * (i % 2 == 0 ? 1 : -1), -.014f, z);
            var green = sage.Lerp(lime, R(.07f,.55f));
            for (int j = 0; j < 13; j++)
            {
                var d = Axis(j*2.39996f + z);
                var edge = d.Cross(Up)*R(.004f,.013f);
                var start = anchor+d*R(.02f,.26f);
                float height = R(.14f,.54f);
                var mid = start + (Up*.57f+d*.13f)*height;
                var tip = start + (Up*R(.71f,1.08f)+d*R(.31f,.89f))*height;
                var normal = (Up*.46f-d).Normalized();
                var tipNormal = (Up-d*.4f).Normalized();
                var color = j%8 == 0 ? litter : green*R(.47f,.95f);
                BladeVertex(start-edge,normal,color*.29f,0);
                BladeVertex(mid-edge*.7f,normal,color,.5f);
                BladeVertex(start+edge,normal,color*.29f,0);
                BladeVertex(start+edge,normal,color*.29f,0);
                BladeVertex(mid-edge*.7f,normal,color,.5f);
                BladeVertex(mid+edge*.7f,normal,color,.5f);
                BladeVertex(mid-edge*.7f,normal,color,.5f);
                BladeVertex(tip,tipNormal,color.Lerp(lime,.27f),1);
                BladeVertex(mid+edge*.7f,normal,color,.5f);
            }
        }
        var bladeMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://scripts/afterrain/blades.gdshader") };
        root.Call("bind_weather", bladeMaterial);
        root.AddChild(new MeshInstance3D
        {
            Name = "RainBlades", Transform = origin, Mesh = grass.Commit(), MaterialOverride = bladeMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled, VisibilityRangeEnd = 62
        });
    }
}
