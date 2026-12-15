using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Cosmetic only. City owns terrain and trunk collisions and consumes its original
// random stream. These batches use independent local variation and no scripts.
public sealed class RainFoliage
{
    const float Span = 76f;
    const string AtlasPath = "res://scripts/afterrain/leaves.png";
    static readonly Vector3 Up = Vector3.Up;
    readonly Vector3 Sun = City.Map == 1 && AfterRain.Detailed ? new Vector3(-.37f,.81f,.46f).Normalized() :
        AfterRain.Detailed ? new Vector3(-.337f, .559f, .757f).Normalized() : new Vector3(.172f, .56f, .81f).Normalized();
    readonly Dictionary<Vector2I, Cell> cells = new();
    readonly Understory herbs = new();
    internal readonly List<Vector4> Contacts = new();
    readonly bool sculpt = AfterRain.Detailed && ClassDB.ClassExists("AfterRainDetail");
    readonly Random random = new(451717);
    float R(float lo, float hi) => lo + (hi - lo) * random.NextSingle();
    static Vector3 Radial(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));

    sealed class Cell
    {
        public readonly Vector3 Center;
        public readonly Cards Crown = new(), Drapes = new(), Ground = new();
        public readonly List<Vector3> Points = new(), Normals = new();
        public readonly List<Color> Colors = new();
        readonly List<Vector2> barkUV = new();
        public readonly List<int> Indices = new();
        public readonly Cards Sprigs = new();
        public readonly List<Vector4> Paths;

        public Cell(Vector2I key, bool sculpt)
        {
            Center = new(key.X * Span, 0, key.Y * Span);
            if (sculpt) Paths = new();
        }

        // Only send the authored branch path. The portable engine module
        // sweeps all cells in parallel, with the stock editor path below.
        void Knot(Vector3 p, float r) => Paths.Add(new Vector4(p.X,p.Y,p.Z,r));

        // Connected rings share normals. Slight longitudinal ridges give the
        // bark shape even when the tree sits entirely in a building's shade.
        public void Limb(ReadOnlySpan<Vector3> points, ReadOnlySpan<float> radii, int sides, float twist = .08f)
        {
            if (Paths != null)
            {
                Paths.Add(new Vector4(points.Length,sides,twist,0));
                for (int i=0;i<points.Length;i++) Knot(points[i],radii[i]);
                return;
            }
            int start = Points.Count, stride = sides + 1;
            float length = 0;
            float seed = points[0].X * .71f + points[0].Z * 1.12f;
            Vector3 u = Vector3.Right;
            for (int i = 0; i < points.Length; i++)
            {
                if (i > 0) length += points[i].DistanceTo(points[i - 1]);
                var axis = (points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(0, i - 1)]).Normalized();
                if (Mathf.Abs(axis.Dot(u)) > .97f) u = Vector3.Back;
                var v = axis.Cross(u).Normalized();
                u = v.Cross(axis);
                float damp = i == 0 ? .6f : (i == 1 ? .84f : 1f);
                // Split the UV seam alone so the grain follows each fork.
                for (int j = 0; j <= sides; j++)
                {
                    float a = Mathf.Tau * j / sides + i * twist;
                    var n = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                    float grain = .97f + .105f * Mathf.Sin(3 * a + seed) + .047f * Mathf.Cos(5 * a + .51f * i);
                    Points.Add(points[i] + n * (radii[i] * grain));
                    Normals.Add(n);
                    barkUV.Add(new Vector2((float)j / sides, length + seed));
                    Colors.Add(new Color(grain * damp * .8f, Mathf.Min(1, radii[i] * 3.3f), n.Y * .5f + .5f));
                    if (i == 0 || j == sides) continue;
                    int a0 = start + (i - 1) * stride + j, b0 = a0 + 1;
                    Indices.Add(a0); Indices.Add(a0 + stride); Indices.Add(b0);
                    Indices.Add(b0); Indices.Add(a0 + stride); Indices.Add(b0 + stride);
                }
            }
        }

        // Fine tapered shoots under the crown. A bent two-sided strip uses
        // four triangles and shares the trunk surface and shadow pass.
        public void Shoot(Vector3 a, Vector3 b, Vector3 c, float width)
        {
            if (Paths != null)
            {
                // Round off the elbow of visible offshoots. Small twigs keep three rings.
                if (width>.019f)
                {
                    Paths.Add(new Vector4(5,0,0,0));
                    Knot(a,width*1.19f); Knot(a.Lerp(b,.58f),width*.72f);
                    Knot(b.Lerp((a+c)*.5f,.21f),width*.56f);
                    Knot(b.Lerp(c,.43f),width*.33f); Knot(c,width*.08f);
                }
                else
                {
                    Paths.Add(new Vector4(3,0,0,0));
                    Knot(a,width); Knot(b,width*.56f); Knot(c,width*.08f);
                }
                return;
            }
            var d = (c - a).Normalized();
            var lateral = d.Cross(Mathf.Abs(d.Y) < .91f ? Up : Vector3.Back).Normalized();
            var normal = lateral.Cross(d).Normalized();
            int start = Points.Count;
            for (int i = 0; i < 3; i++)
            {
                var point = i == 0 ? a : (i == 1 ? b : c);
                float r = width * (i == 0 ? 1 : i == 1 ? .56f : .08f);
                for (int j = 0; j < 2; j++)
                {
                    Points.Add(point + lateral * ((2 * j - 1) * r));
                    Normals.Add(normal);
                    Colors.Add(new Color(.53f, .04f, .37f));
                    barkUV.Add(new Vector2(j, i * .43f));
                }
                if (i == 0) continue;
                int k = start + 2 * (i - 1);
                Indices.Add(k); Indices.Add(k + 2); Indices.Add(k + 1);
                Indices.Add(k + 1); Indices.Add(k + 2); Indices.Add(k + 3);
            }
        }

        public void Emit(Node3D root, Mesh card, Mesh folded, ShaderMaterial leaves, ShaderMaterial wood,
            Mesh trunks, Mesh spray, ShaderMaterial leaflets)
        {
            if (Points.Count > 0)
            {
                using var buffers = new Godot.Collections.Array();
                buffers.Resize((int)Mesh.ArrayType.Max);
                buffers[(int)Mesh.ArrayType.Vertex] = Points.ToArray();
                buffers[(int)Mesh.ArrayType.Normal] = Normals.ToArray();
                buffers[(int)Mesh.ArrayType.Color] = Colors.ToArray();
                buffers[(int)Mesh.ArrayType.TexUV] = barkUV.ToArray();
                buffers[(int)Mesh.ArrayType.Index] = Indices.ToArray();
                var fallback = new ArrayMesh();
                fallback.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, buffers);
                trunks = fallback;
            }
            if (trunks != null)
            {
                root.AddChild(new MeshInstance3D { Mesh = trunks, MaterialOverride = wood,
                    Position = Center, VisibilityRangeEnd = City.Map == 1 ? 342f : 204f, VisibilityRangeEndMargin = 9f,
                    GIMode = GeometryInstance3D.GIModeEnum.Disabled });
            }
            Crown.Emit(root, Center, folded, leaves, City.Map == 1 ? 322 : 204, true);
            if (spray != null) Sprigs.Emit(root, Center, spray, leaflets, 64, false);
            Drapes.Emit(root, Center, card, leaves, 116, false);
            Ground.Emit(root, Center, card, leaves, 88, false);
        }
    }

    sealed class Cards
    {
        // Upload a whole patch in one call. Rows of the 3x4 transform, then
        // four per-instance floats. Crown cards store two coordinates of the
        // lobe normal and combine age with the atlas index to keep this stride.
        readonly List<float> data = new();
        public void Add(Vector3 pos, Vector3 x, Vector3 y, float light, float age, float tone, int kind,
            Vector3 crownNormal = default)
        {
            var z = x.Cross(y).Normalized();
            data.Add(x.X); data.Add(y.X); data.Add(z.X); data.Add(pos.X);
            data.Add(x.Y); data.Add(y.Y); data.Add(z.Y); data.Add(pos.Y);
            data.Add(x.Z); data.Add(y.Z); data.Add(z.Z); data.Add(pos.Z);
            data.Add(light);
            if (crownNormal != Vector3.Zero)
            {
                // Stereographic projection, with a finite cap at the lower pole.
                float scale = 1f / Mathf.Max(.024f, 1 + crownNormal.Y);
                data.Add(crownNormal.X * scale);
                data.Add(crownNormal.Z * scale);
                data.Add(8f + kind + age * .875f);
            }
            else { data.Add(age); data.Add(tone); data.Add(kind); }
        }

        public void Emit(Node3D root, Vector3 origin, Mesh quad, ShaderMaterial mat, float range, bool shadows)
        {
            if (data.Count == 0) return;
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true, Mesh = quad, InstanceCount = data.Count / 16 };
            RenderingServer.MultimeshSetBuffer(mm.GetRid(), CollectionsMarshal.AsSpan(data));
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, Position = origin,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = range, VisibilityRangeEndMargin = 6, ExtraCullMargin = .25f });
        }
    }

    Cell At(Vector3 p)
    {
        var key = new Vector2I(Mathf.RoundToInt(p.X / Span), Mathf.RoundToInt(p.Z / Span));
        if (!cells.TryGetValue(key, out var cell)) cells[key] = cell = new Cell(key,sculpt);
        return cell;
    }

    public void Emit(Node3D root)
    {
        if (cells.Count == 0) return;
        var wood = new ShaderMaterial { Shader = GD.Load<Shader>("res://scripts/afterrain/bark.gdshader") };
        AfterRain.BindSurface(wood, "bark");
        wood.SetShaderParameter("old_growth", City.Map == 1);
        var quad = new QuadMesh { Size = Vector2.One };
        var folded = new QuadMesh { Size = Vector2.One, SubdivideWidth = 1, SubdivideDepth = sculpt ? 1 : 0 };
        var leaves = new ShaderMaterial { Shader = new Shader { Code = FoliageShader } };
        AfterRain.BindSurface(leaves, "leaves");
        leaves.SetMeta("building_plants", true);
        root.Call("bind_weather", leaves);
        root.Call("bind_weather", wood);
        if (ResourceLoader.Exists(AtlasPath) && GD.Load<Texture2D>(AtlasPath) is { } atlas)
        {
            leaves.SetShaderParameter("atlas", atlas);
            leaves.SetShaderParameter("painted", true);
        }
        var group = new Node3D { Name = "RainFoliage" };
        root.AddChild(group);
        using var paths = new Godot.Collections.Array();
        var batch = new List<Cell>(cells.Values);
        Mesh spray = null;
        ShaderMaterial leaflets = null;
        Godot.Collections.Array results = null;
        if (sculpt)
        {
            foreach (var cell in batch) paths.Add(cell.Paths.ToArray());
            results = root.Call("tree_meshes",paths).AsGodotArray();
            if (results.Count != batch.Count) throw new InvalidOperationException("Incomplete native forest batch");
            spray = root.Call("leaf_mesh").As<Mesh>();
            leaflets = new ShaderMaterial { Shader=GD.Load<Shader>("res://scripts/afterrain/sprig.gdshader") };
            root.Call("bind_weather",leaflets);
        }
        for (int i=0; i<batch.Count; i++)
            batch[i].Emit(group,quad,folded,leaves,wood,results?[i].As<Mesh>(),spray,leaflets);
        results?.Dispose();
        herbs.Emit(root);
        cells.Clear();
    }

    // A giant tree is a set of authored, walkable spans. Keep every endpoint and
    // the original collision transforms while smoothing the silhouette between them.
    internal void Timber(Transform3D pose, Vector3 size, bool trunk)
    {
        var cell=At(pose.Origin);
        var p=pose.Origin-cell.Center;
        var axis=trunk ? Up : -pose.Basis.Z;
        var u=pose.Basis.X;
        float length=trunk ? size.Y : size.Z;
        float r=.5f*size.X;
        var a=p-axis*(length*.5f);
        var b=p+axis*(length*.5f);
        float phase=R(-.2f,.2f);
        var lean=u*(r*phase);
        if (trunk)
        {
            bool baseFlare=length<12;
            // The wide root collider and bole overlap; merge the flare inside
            // the bole above eye level, leaving long flutes around the foot.
            cell.Limb(new[]{a-Up*.21f,a+axis*(length*.13f),p+lean,b-axis*(length*.12f)-lean,b,b+Up*.04f},
                new[]{1.07f*r,1.02f*r,.97f*r,(baseFlare?.63f:.92f)*r,(baseFlare?.46f:.82f)*r,.05f},12,phase);
            if (baseFlare && Mathf.Abs(a.Y)<.6f)
            {
                Contacts.Add(new Vector4(pose.Origin.X,pose.Origin.Z,r,r));
                Contacts.Add(new Vector4(u.X,u.Z,1,.95f));
                for(int i=0;i<7;i++)
                {
                    var dir=Radial(i*.8976f+phase);
                    var foot=a+dir*(r*R(1.12f,1.48f));
                    cell.Limb(new[]{a+Up*R(4,7)+dir*(.46f*r),a+Up*1.9f+dir*(.84f*r),foot,foot+dir*1.35f-Up*.48f},
                        new[]{r*.21f,r*.24f,r*.142f,.12f},6);
                    Grass(foot+cell.Center+Up*.13f,new Vector3(3,.26f,2));
                }
            }
        }
        else
        {
            float width=Mathf.Min(r,.5f*size.Y);
            var curve=lean+pose.Basis.Y*(.16f*width);
            // Rolled ends close fallen logs as well as the cut ends of elevated limbs.
            cell.Limb(new[]{a-axis*.05f,a,p+curve,b,b+axis*.04f},
                new[]{.025f,1.08f*width,width,.84f*width,.025f},r>1.45f?10:r>.6f?6:4,phase);
        }
    }

    internal void ForestFloor(Vector3[] entries)
    {
        // Separate cosmetic seed. Leave the landing pad and the route ahead clear.
        foreach (var p in entries)
        {
            var forward = new Vector3(-p.X,0,-p.Z).Normalized();
            var across = forward.Cross(Up);
            for(int k=0;k<68;k++)
            {
                var foot=forward*R(-5,26)+across*(R(2.8f,16)*(k%2==0?-1:1));
                Grass(new Vector3(p.X,.15f,p.Z)+foot,new Vector3(R(1.3f,4.8f),.3f,R(1.1f,3.2f)));
            }
        }
    }

    internal void Canopy(Transform3D pose, Vector3 size)
    {
        var cell=At(pose.Origin);
        var p=pose.Origin-cell.Center;
        float radius=Mathf.Sqrt(size.X*size.Z)*.5f;
        bool bush=pose.Origin.Y<2f;
        int n=Math.Clamp((int)(radius*4.4f),12,76);
        float age=R(.06f,.75f), phase=R(0,Mathf.Tau);
        if(bush) Grass(new Vector3(pose.Origin.X,.13f,pose.Origin.Z),new Vector3(size.X,.26f,size.Z));
        for(int i=0;i<n;i++)
        {
            float angle=phase+i*2.39996f, t=Mathf.Sqrt((i+.5f)/n);
            var radial=Radial(angle);
            var point=p+pose.Basis*(radial*size)*(.51f*t)+Up*(size.Y*(R(-.25f,.28f)+.31f-t*t*.35f));
            var normal=(pose.Basis*radial*t+Up*R(.15f,1.15f)).Normalized();
            var x=normal.Cross(Up).Normalized();
            var y=x.Cross(normal).Normalized();
            float width=radius*R(3.6f,5.85f)/Mathf.Sqrt(n);
            var tilt=y.Rotated(x,R(-1.16f,1.1f));
            float light=Mathf.Clamp(.22f+.42f*normal.Dot(Sun)+R(.01f,.21f),.09f,.93f);
            cell.Crown.Add(point,x*width,tilt*width,light,age,1,random.Next(4),normal);
            if (sculpt && i%5==1 && pose.Origin.Y<34)
                cell.Sprigs.Add(point,x*.93f,tilt*1.06f,light,age,.76f,0);
        }
    }

    public void Tree(Vector3 p, float k)
    {
        var cell = At(p);
        var root = p - cell.Center;
        float phase = R(0, Mathf.Tau), age = R(.02f, .59f);
        var side = Radial(phase);
        if (sculpt && Mathf.Abs(p.Y)<.28f)
        {
            Contacts.Add(new Vector4(p.X,p.Z,.49f*k,.49f*k));
            Contacts.Add(new Vector4(side.X,side.Z,1,.88f));
        }
        var lean = Radial(phase + 1.2f) * R(.16f, .48f);
        float Shape(float x) => Mathf.Sin(phase * 2.17f + x * 3.73f);
        float height = 1.05f + .185f * Shape(2.1f);
        float spread = 1.12f - .38f * (height - .9f) + .096f * Shape(.87f);
        // Keep the bole inside the ground-level collision footprint. Above
        // head height the leader can bow towards an opening in the canopy.
        Vector3 Stem(float h)
        {
            float high = Mathf.Max(0, h - 2.16f);
            var curl = side * ((.087f + .031f * high) * Mathf.Sin(h * 1.75f + phase));
            return root + k * (Up * (h + high * (height - 1)) + curl + lean * high * .49f);
        }
        cell.Limb([Stem(-.085f), Stem(.23f), Stem(.83f), Stem(1.77f), Stem(2.58f), Stem(3.47f), Stem(4.76f), Stem(6.24f)],
            [k * .445f, k * .33f, k * .248f, k * .224f, k * .206f, k * .154f, k * .09f, k * .022f], 11, Shape(4) * .146f);
        for (int i = 0; i < 5; i++)
        {
            var d = Radial(phase + i * 1.2566f + Shape(i) * .35f);
            var curl = d.Cross(Up) * Shape(i + 1.5f);
            float run = .79f + .24f * Shape(i + 1);
            var bend = root + (d * (run * .74f) + curl*.09f + Up*.035f) * k;
            cell.Limb([Stem(.61f + .29f * Shape(i)) + d * (.084f * k),
                Stem(.16f) + d * (.32f * k), bend,
                root + (d * run - Up * .052f - curl * .09f) * k],
                [.127f * k, .151f * k, .089f * k, .019f * k], 5);
            if (i % 2 == 0)
                cell.Limb([bend, bend+(d*.14f+curl*.174f-Up*.039f)*k,
                    bend+(d*.31f+curl*.42f-Up*.064f)*k],[.059f*k,.038f*k,.01f*k],3);
            if (AfterRain.Detailed && p.Y < 1f)
                herbs.Sow(p + (d*run+curl*.27f)*k, .68f+.24f*Shape(i+2), age, i%3==0);
        }
        const int clusters = 13;
        Span<Vector3> centers = stackalloc Vector3[clusters];
        Span<Vector3> sizes = stackalloc Vector3[clusters];
        for (int i = 0; i < 6; i++)
        {
            float angle = phase + i * 2.39996f + Shape(i * .78f) * .56f;
            var d = Radial(angle);
            var bend = Radial(angle + R(-.68f, .68f));
            float reach = spread * (1.1f - .056f * i + .22f * Shape(i * 1.22f));
            float thickness = k * (.136f - i * .0095f);
            var a = Stem(2.42f + i * .504f + Shape(i + 3) * .22f);
            var b = a + (bend * (.51f * reach) + Up * R(.43f, .89f)) * k;
            var crook = b + (d * (reach * .56f) + Up * (.24f + Shape(i) * .235f)) * k;
            var c = crook + (bend * (reach * R(.52f, 1.21f)) + Up * (height * R(.45f, 1.25f))) * k;
            var branch = Radial(angle + (i % 2 == 0 ? 1 : -1) * (1.17f + .37f * Shape(i + 2)));
            var elbow = b + (branch * (.62f * reach) + Up * (.51f + .31f * Shape(i))) * k;
            var fork = elbow + (branch * .38f + Up * (.67f + .29f * Shape(i + 1))) * k;
            // Bend around the fork instead of joining two straight branch segments at a hard elbow.
            cell.Limb([a, a.Lerp(b,.73f), b.Lerp(crook,.27f), b.Lerp(crook,.81f), crook.Lerp(c,.29f), c],
                [thickness, thickness*.85f, thickness*.71f, thickness*.56f, thickness*.39f, .014f*k], i < 2 ? 5 : 4);
            // Swell at the union and turn continuously into the secondary leader.
            var baseFork=b.Lerp(crook,.075f);
            var spurBase=baseFork.Lerp(elbow,.25f)+Up*(.062f*k)+bend*(.04f*k);
            cell.Limb([baseFork,spurBase,elbow,elbow.Lerp(fork,.57f)+d*(.103f*k),fork],
                [thickness*.77f,thickness*.49f,thickness*.32f,thickness*.19f,.006f*k],3);
            var spur = crook + (d * .21f - branch * .46f + Up * Shape(i * 3f) * .18f) * k;
            cell.Shoot(crook, spur, spur + (Up * .38f - bend * .13f - branch * .23f) * k, thickness * .28f);
            // Opposite lateral twigs carry smaller sprays above and below the main lobe.
            for (int j=-1;j<=1;j+=2)
            {
                var along = Radial(angle + j*(1.37f+.42f*Shape(i+j)));
                var start = j<0 ? crook.Lerp(c,.29f) : elbow;
                var shoot = start + (along*.48f + d*.17f + Up*(.09f+.19f*Shape(i+j)))*k;
                var end = shoot + (along*.41f + Up*(.18f+.36f*Shape(i+2*j)))*k;
                cell.Shoot(start,shoot,end,k*.026f);
                var twig = shoot+(along*.21f+d*.37f+Up*.16f)*k;
                cell.Shoot(shoot,shoot.Lerp(twig,.57f)+Up*.038f*k,twig,k*.012f);
                var n = (along+.54f*Up).Normalized();
                float value = .31f+.17f*n.Dot(Sun)+.1f*Shape(i+j);
                if (sculpt)
                {
                    // Anchor the new shoot to the end of a real woody branch.
                    cell.Sprigs.Add(end, along.Cross(Up)*(.74f*k), (end-shoot).Normalized()*(.86f*k),
                        value,age,Shape(i+j),0);
                    cell.Sprigs.Add(twig, d.Cross(Up)*(.62f*k), (twig-shoot).Normalized()*(.7f*k),
                        value+.07f,age,Shape(i-j),0);
                }
                cell.Crown.Add(end, along.Cross(Up)*(.69f*k), (along*.65f+Up*.34f)*k,
                    value,age,1,(i+1+j)%4,n);
                cell.Crown.Add(twig, d.Cross(Up)*(.52f*k), (d*.42f+Up*.37f)*k,
                    value+.07f,age,1,i%4,n);
            }
            centers[2 * i] = c;
            centers[2 * i + 1] = fork;
        }
        centers[^1] = Stem(6.47f + Shape(.8f) * .46f);
        var heart = Stem(4.92f);
        for (int i = 0; i < clusters; i++)
            sizes[i] = new Vector3(R(.84f, 1.47f) * spread, R(.54f, 1.08f) * height, R(.76f, 1.41f)) * k;
        // Sample each terminal ellipsoid on a golden spiral. Neighbouring
        // lobes occlude the sunward probe so the interior stays cool and deep.
        for (int i = 0; i < clusters; i++)
        {
            float localAge = age + R(0, .31f);
            for (int j = 0; j < 11; j++)
            {
                float h = (j + .5f) * (2f / 11) - 1;
                var n = Radial(j * 2.39996f + i + phase) * Mathf.Sqrt(1f - h * h) + Up * h;
                var q = centers[i] + n * sizes[i] * R(.44f, 1.08f);
                var body = (q - heart).Normalized();
                // The normal of a scaled sphere follows the inverse scale.
                // Blend towards the full crown to avoid disconnected blobs.
                var lobe = (n / sizes[i]).Normalized();
                var normal = (lobe * .52f + body * .44f + Up * .49f).Normalized();
                float light = .466f + .145f * lobe.Dot(Sun) + .174f * body.Dot(Sun) +
                    (q.Y - heart.Y) / (k * height) * .071f + R(-.057f, .062f);
                for (int other = 0; other < clusters; other++)
                {
                    if (other == i) continue;
                    var delta = (q + Sun * (.47f * k) - centers[other]) / sizes[other];
                    light -= .14f * Mathf.Max(0, 1.48f - delta.LengthSquared());
                }
                var rot = Basis.FromEuler(new Vector3(R(-.92f, .95f), R(0, Mathf.Tau), R(-1.1f, 1.1f)));
                float width = k * R(1.33f, 2.06f) * (1 + Shape(i * 1.7f) * .1f);
                width *= .77f + .18f * (h + 1f);
                if (sculpt)
                {
                    // Open gaps at the crown perimeter and carry fine leaves into them.
                    width *= .84f-.08f*h;
                    if (j % 3 == 1)
                    {
                        var branch = q-centers[i];
                        var across = n.Cross(Up).Normalized();
                        cell.Sprigs.Add(centers[i],across*(.9f*k),branch+n*(.32f*k),
                            Mathf.Clamp(light,.045f,.89f),localAge,Shape(i+j),0);
                    }
                }
                float stretch = R(.76f, 1.12f);
                int slot = j % 3 == 0 ? random.Next(4) : (j % 2 == 0 ? 0 : 3);
                cell.Crown.Add(q, rot.X * width, rot.Y * (width * stretch), Mathf.Clamp(light, .025f, .97f),
                    localAge, 1, slot, normal);
            }
        }
    }

    public void Ivy(Vector3 center, Vector3 size)
    {
        var cell = At(center);
        var top = center - cell.Center + Up * (.5f * size.Y);
        var across = size.X > size.Z ? Vector3.Right : Vector3.Back;
        var wall = across.Cross(Up);
        float width = Mathf.Max(size.X, size.Z), age = R(.03f, .68f);
        int strands = Math.Clamp(Mathf.CeilToInt(width * 1.23f), 2, 6);
        int longest = random.Next(strands);
        for (int i = 0; i < strands; i++)
        {
            float t = (i + .5f) / strands;
            float length = size.Y * (i == longest ? 1 : R(.31f, .88f));
            float phase = R(0, Mathf.Tau);
            var origin = top + across * ((t - .5f) * width) + wall * R(-.056f, .056f);
            int count = Math.Clamp(Mathf.CeilToInt(length / .93f), 2, 13);
            float step = length / count;
            var a = origin;
            for (int j = 0; j < count; j++)
            {
                float frac = (j + 1f) / count;
                var b = origin - Up * ((j + 1) * step) + across * (.143f * Mathf.Sin(phase + j * .91f));
                var axis = b - a;
                float light = .22f + .23f * (1 - frac) + R(-.066f, .14f);
                var spray = across * (R(.97f, 1.36f) * width / strands * (1.23f - .61f * frac));
                // Downward-facing sprigs meet at a thin stem. The last tuft
                // hangs away from the wall instead of ending on a level edge.
                cell.Drapes.Add((a + b) * .5f, across * .024f, axis, light, age, .55f, 4);
                cell.Drapes.Add(a + axis * .47f, spray, axis * 1.63f + wall * R(-.18f, .18f),
                    light, age, R(.52f, .98f), random.Next(4));
                if (j == 0 || j % 3 == 2)
                {
                    var tip = across * R(-.39f, .39f) + wall * R(-.22f, .22f);
                    cell.Drapes.Add(a + tip * .43f, spray * .88f, tip - Up * .83f,
                        light + .08f, age, .82f, 3);
                }
                a = b;
            }
        }
    }

    public void Grass(Vector3 center, Vector3 size)
    {
        var cell = At(center);
        bool tiny = Mathf.Max(size.X, size.Z) < .4f;
        // City.Clutter places all isolated weed centers .15 m above ground.
        var basePoint = center - cell.Center - Up * (tiny ? .15f : size.Y * .5f);
        var x = Vector3.Right * size.X;
        var z = Vector3.Back * size.Z;
        float age = R(.05f, .96f);
        bool roof = size.Y < .092f;
        // Dappled soil fills the gaps behind the blades. A curved contour
        // and noise cutout keep the old rectangular footprint invisible.
        if (!tiny)
            cell.Ground.Add(basePoint + Up * R(.009f, .017f), x, -z, R(.3f, .65f), age, .8f, 6);
        int plants = tiny ? 1 : (roof ? 15 : Math.Clamp((int)(size.X * size.Z * 2.8f) + 6, 8, 31));
        float phase = R(0, Mathf.Tau);
        for (int j = 0; j < plants; j++)
        {
            float theta = phase + j * 2.39996f;
            float radius = .49f * Mathf.Sqrt((j + .5f) / plants);
            var a = basePoint + (x * Mathf.Cos(theta) + z * Mathf.Sin(theta)) * radius;
            float h = (roof ? R(.12f, .28f) : R(.17f, .49f)) * (1.13f - .56f * radius);
            float w = roof ? R(.55f, 1.27f) : R(.31f, .63f);
            if (tiny) { h = Mathf.Clamp(size.Y, .14f, .38f); w = .32f; }
            float tone = R(.44f, .99f);
            if (AfterRain.Detailed && !roof && !tiny && j%2==0)
            {
                herbs.Sow(a+cell.Center,.44f+h*1.49f,age);
                if(j%10==0)
                    herbs.Sow(a+cell.Center+Radial(theta)*.21f,.81f+h*.78f,age,true);
            }
            for (int side = 0; side < 2; side++)
            {
                var axis = Radial(theta + side * 1.47f);
                var rise = (Up + axis.Cross(Up) * R(-.38f, .38f)) * h;
                cell.Ground.Add(a + rise * .486f, axis * w, rise, R(.34f, .82f), age, tone, 5);
            }
            if (!roof && !tiny && j % 6 == 0)
            {
                // Ferns and sage beside the larger tufts.
                var spray = (Up + Radial(theta) * 1.14f) * h;
                cell.Ground.Add(a + spray * .42f, Radial(theta + 1.57f) * (h * 1.54f),
                    spray, R(.36f, .72f), age, tone, random.Next(4));
            }
        }
    }

    // Leaves use the four painted atlas quadrants (0-3). Stem, grass and
    // moss are 4-6. All passes stay opaque and share a world-space wind.
    const string FoliageShader = """
shader_type spatial;
#include "res://scripts/afterrain/building_mask.gdshaderinc"
#include "res://scripts/afterrain/wind.gdshaderinc"
#include "res://scripts/afterrain/exposure.gdshaderinc"
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;
uniform sampler2D atlas : filter_linear_mipmap, repeat_disable;
uniform sampler2D leaves_normal : hint_normal, filter_linear_mipmap, repeat_disable;
uniform sampler2D leaves_orm : filter_linear_mipmap, repeat_disable;
varying vec3 leaf_right;
varying vec3 leaf_up;
uniform bool painted = false;
varying vec4 pigment;
varying flat float canopy;
varying vec3 world_pos;
varying vec3 leaf_normal;

float hash2(vec2 p) {
    vec3 a=fract(p.xyx*vec3(.1031,.1067,.0973));
    a+=dot(a,a.yzx+33.33);
    return fract((a.x+a.y)*a.z);
}

float mottling(vec2 p) {
    vec2 a=floor(p),f=fract(p);
    f=f*f*(3.0-2.0*f);
    return mix(mix(hash2(a),hash2(a+vec2(1.,0.)),f.x),
               mix(hash2(a+vec2(0.,1.)),hash2(a+vec2(1.)),f.x),f.y);
}

void vertex() {
    pigment=INSTANCE_CUSTOM;
    canopy=step(7.5,pigment.w);
    vec3 anchor=MODEL_MATRIX[3].xyz;
    float seed=dot(anchor.xz,vec2(1.18,.72))+anchor.y*.71;
    float gust=sin(seed-TIME*1.64)+.33*sin(seed*2.3-TIME*3.62);
    float flutter=sin(anchor.x*5.7+anchor.y*4.3-TIME*4.17);
    vec3 across=normalize(MODEL_MATRIX[0].xyz);
    vec3 rise=normalize(MODEL_MATRIX[1].xyz);
    leaf_right=across;
    leaf_up=rise;
    vec3 up=vec3(0.,1.,0.);
    vec3 curve=across*(UV.x-.5)+rise*(.5-UV.y);
    if (pigment.w>7.5) {
        vec2 air=city_wind(anchor,TIME-.31-UV.y*.08);
        vec3 sweep=vec3(air.x,-.34*climate.w,air.y)*(.134+.065*climate.x);
        VERTEX+=inverse(mat3(MODEL_MATRIX))*sweep;
        vec2 u=pigment.yz;
        vec3 crown=vec3(2.*u.x,1.-dot(u,u),2.*u.y)/(1.+dot(u,u));
        // Arch the sprig on its midrib and twist its two tips independently.
        float wing=UV.x-.5;
        VERTEX.z+=length(MODEL_MATRIX[0].xyz)*wing*
            (.71*wing*(.74+.22*flutter)+.48*(UV.y-.5)*sin(seed));
        VERTEX.z+=length(MODEL_MATRIX[1].xyz)*.155*sin(UV.y*3.14159)*cos(seed);
        float slot=floor(pigment.w);
        pigment.y=(pigment.w-slot)/.875;
        pigment.z=.45+.55*hash2(anchor.xz+anchor.y);
        pigment.w=slot-8.;
        // Project the card curvature into the tangent plane of its branch.
        leaf_normal=crown+.61*(curve-crown*dot(curve,crown))+.058*flutter*across;
    } else if (pigment.w<3.5) {
        leaf_normal=.81*up+.77*curve+MODEL_MATRIX[2].xyz*(.29+.31*sin(seed));
    } else if (abs(pigment.w-5.)<.25) {
        leaf_normal=mix(rise,up,.52)+across*(1.11*(UV.x-.5)+.184*gust)
            +MODEL_MATRIX[2].xyz*(.17+.27*flutter);
    } else {
        leaf_normal=up;
    }
    world_pos=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    if (pigment.w<3.5 || abs(pigment.w-5.)<.25) {
        float h=1.-UV.y;
        if(pigment.w>4.5){
            vec2 air=city_wind(anchor,TIME-.24*h);
            VERTEX+=inverse(mat3(MODEL_MATRIX))*vec3(air.x,-.32*climate.w,air.y)*h*h*.099;
        }
        float strength=(pigment.w>4.5 ? .127 : .029);
        VERTEX.x+=strength*(gust+.22*flutter)*h*h;
        VERTEX.y-=strength*.19*gust*gust*h;
    }
    pigment.x+=.014*gust+.04*dot(curve,vec3(-.337,.559,.757));
    // Use the fixed attachment, not the wind-deformed vertices.
    // Drop whole ivy, grass and moss cards with their host surface.
    if (canopy<.5 && anchor.y>.2 && wall_removed(anchor-vec3(0.,.045,0.))) {
        VERTEX=vec3(0.);
    }
}

void fragment() {
    float tag=pigment.w;
    float h=1.-UV.y;
    float life=pigment.y;
    float value=pigment.x;
    float through=0.;
    float wax=.94;
    float occlusion=1.;
    vec3 bend=leaf_normal;
    vec3 c;
    if (tag<3.5) {
        float ink=.55;
        vec3 tint=vec3(1.);
        if (painted) {
            float quadrant=floor(tag+.5);
            vec2 q=vec2(mod(quadrant,2.),floor(quadrant*.5));
            vec2 sprig=UV;
            if (pigment.z<.713) sprig.x=1.-sprig.x;
            sprig.x+=.38*sprig.x*(1.-sprig.x)*h*(pigment.z-.72);
            sprig.y+=.41*sprig.y*(1.-sprig.y)*(sprig.x-.5)*(life-.55);
            vec2 lookup=(sprig*.993+.0035+q)*.5;
            vec3 texel=texture(atlas,lookup,-.17).rgb;
            vec2 veins=texture(leaves_normal,lookup).rg*2.-1.;
            vec3 surface=texture(leaves_orm,lookup).rgb;
            if (pigment.z<.713) veins.x=-veins.x;
            bend+=.64*(leaf_right*veins.x+leaf_up*veins.y);
            wax=surface.g;
            occlusion=surface.r;
            float mask=max(texel.r,max(texel.g,texel.b));
            float softness=smoothstep(.002,.062,fwidth(sprig.x)+fwidth(sprig.y));
            // Distance-filtered coverage keeps the smaller canopy sprays legible.
            float far_leaf=smoothstep(21.,86.,length(VERTEX))*canopy;
            if (mask<.242-.057*softness-.059*far_leaf) discard;
            ink=smoothstep(.19,.95,mask);
            tint=mix(vec3(1.),texel/max(.2,mask),.26);
            bend.y+=.26*(ink-.48);
        } else {
            vec2 p=abs(UV-vec2(.5,.45));
            if (length(p*vec2(2.14,1.92))>.88+.08*sin(UV.y*43.)) discard;
        }
        float l=value+.314*(ink-.46)+.083*h-.075*abs(UV.x-.5);
        c=mix(vec3(.012,.029,.031),vec3(.035,.085,.044),smoothstep(.075,.205,l));
        c=mix(c,vec3(.092,.182,.049),smoothstep(.22,.314,l));
        c=mix(c,vec3(.224,.351,.061),smoothstep(.35,.513,l));
        c=mix(c,vec3(.33,.48,.124),smoothstep(.552,.716,l));
        c=mix(c,vec3(.486,.582,.206),smoothstep(.803,.915,l));
        float bright=smoothstep(.68,.90,ink+.13*h);
        c*=mix(.82,1.02,pigment.z)*(.81+.21*bright)*tint;
        c*=mix(vec3(.71,.78,.96),vec3(.58,.66,.74),bright);
        through=(.29+.39*ink)*smoothstep(.04,.58,l);
        c*=mix(vec3(.81,.91,1.),vec3(1.06,1.,.89),smoothstep(.13,.8,l));
        c*=mix(vec3(.76,.91,1.03),vec3(1.04,.99,.86),smoothstep(.14,.61,l));
    } else if (tag<4.5) {
        c=vec3(.043,.065,.024);
    } else if (tag<5.5) {
        float u=UV.x;
        // Fan blades outward from irregular, clustered basal sheaths.
        float m=(14.+floor(7.*life))*(.5+(u-.5)*(1.-h*.41-h*h*.34));
        m+=(1.65*life-.89)*h+.31*sin(7.*u+value*5.+h*3.)*h;
        float n=fract(floor(m)*.618+pigment.z*1.43);
        float y=h/(.42+.55*n+.06*life);
        float blade=.143*(1.-y*y)*(.61+.56*n)+.007;
        float ridge=fract(m)-.5+.54*(n-.5)*y*y+.14*sin(n*19.+3.4*y)*y;
        if (abs(ridge)>blade || y>=1.) discard;
        float rib=1.-smoothstep(.005,.076,abs(ridge));
        bend.xz+=vec2(ridge*2.1,n-.47)*(.45+.74*y);
        c=mix(vec3(.016,.069,.035),vec3(.106,.219,.061),value);
        c=mix(c,vec3(.227,.326,.088),y*(.34+.47*n));
        c=mix(c,vec3(.302,.223,.086),smoothstep(.59,.98,life)*smoothstep(.55,.97,y));
        c*=mix(.25,1.04,smoothstep(.0,.57,y))*(.48+.49*n+.094*ridge+.11*rib);
        through=.28*y;
    } else {
        vec2 p=world_pos.xz;
        float wet=.61*mottling(p*2.86)+.39*mottling(p*11.43);
        float grains=mottling(p*51.7);
        if (length(UV-.5)>.19+.32*wet+.061*grains || wet+.26*grains<.51) discard;
        c=mix(vec3(.042,.038,.023),vec3(.081,.114,.035),wet)*(.48+value*.32+.69*grains);
        bend.xz+=vec2(grains-.5,wet-.5)*.43;
    }
    c=mix(c,c*vec3(1.31,.81,.62),smoothstep(.49,.93,life)*.67);
    NORMAL=normalize((VIEW_MATRIX*vec4(bend,0.)).xyz);
    ALBEDO=c*.85;
    BACKLIGHT=c*vec3(1.16,.99,.62)*through;
    EMISSION=c*(tag<3.5 ? .103 : .053);
    ROUGHNESS=wax;
    vec3 coat=weather_layer(world_pos,normalize(bend),.2,TIME);
    weather_finish(coat,world_pos,ALBEDO,ROUGHNESS);
    BACKLIGHT*=1.-coat.y;
    EMISSION*=1.-coat.y;
    AO=occlusion;
    SPECULAR=tag<3.5 ? .18 : .0;
}
""";
}
