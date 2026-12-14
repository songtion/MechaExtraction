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
            float angle = R(0,Mathf.Tau), squish = R(.41f,.85f);
            var axis = Axis(angle);
            var side = axis.Cross(Up);
            var crest = p + Up * h + axis * (radius * R(-.2f,.2f));
            Span<Vector3> rim = stackalloc Vector3[5];
            Span<Vector3> foot = stackalloc Vector3[5];
            for (int j = 0; j < sides; j++)
            {
                float a = (j + R(-.14f,.14f)) * Mathf.Tau / sides;
                var offset = (axis*Mathf.Cos(a) + side*(Mathf.Sin(a)*squish)) * (radius*R(.67f,1));
                foot[j] = p + offset - Up*.012f;
                rim[j] = p + offset*R(.62f,.95f) + Up*(h*R(.32f,.96f));
            }
            for (int j = 0; j < sides; j++)
            {
                int next = (j+1)%sides;
                Tri(crest,rim[j],rim[next],tone * R(.81f,1.17f),1.1f,.87f);
                var crust = tone * R(.42f,.71f);
                Tri(foot[j],rim[j],rim[next],crust,.39f);
                Tri(rim[next],foot[j],foot[next],crust,1,.39f);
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
                Tri(start,knee+seam,knee-seam,tint,.15f,.82f);
                Tri(end,knee+seam,knee-seam,tint,1.26f,.82f);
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
            // Three-sided loose aggregate spills towards the lane markings.
            for (int i = 0; i < 10; i++)
            {
                var p = P(R(3.65f,5.35f),R(-1.12f,1.12f));
                float size = R(.033f,.119f), a=R(0,Mathf.Tau);
                var peak = p + Up * (size*R(.42f,.89f));
                var gravel = dark.Lerp(stone,R(.1f,1));
                for (int j = 0; j < 3; j++)
                    Tri(peak,p+Axis(a+j*2.0944f)*size,p+Axis(a+(j+1)*2.0944f)*size,gravel,1.1f,.51f);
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
        // 32 uneven clumps. Maximum 32 * (15 + 36 + 30 + 52 + 32) = 5280 triangles.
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
        var material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true, Roughness = .92f, CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "RainVerge", Transform = origin, Mesh = st.Commit(), MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled, VisibilityRangeEnd = 75
        });
    }
}
