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
    static readonly Vector3 Up = Vector3.Up, Sun = new Vector3(.172f, .56f, .81f).Normalized();
    readonly Dictionary<Vector2I, Cell> cells = new();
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
        public Cell(Vector2I key) => Center = new(key.X * Span, 0, key.Y * Span);

        // Connected rings share normals. Slight longitudinal ridges give the
        // bark shape even when the tree sits entirely in a building's shade.
        public void Limb(ReadOnlySpan<Vector3> points, ReadOnlySpan<float> radii, int sides, float twist = .08f)
        {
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

        public void Emit(Node3D root, Mesh card, ShaderMaterial leaves, ShaderMaterial wood)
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
                var trunks = new ArrayMesh();
                trunks.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, buffers);
                root.AddChild(new MeshInstance3D { Mesh = trunks, MaterialOverride = wood,
                    Position = Center, VisibilityRangeEnd = 164f, VisibilityRangeEndMargin = 9f,
                    GIMode = GeometryInstance3D.GIModeEnum.Disabled });
            }
            Crown.Emit(root, Center, card, leaves, 164, true);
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
        if (!cells.TryGetValue(key, out var cell)) cells[key] = cell = new Cell(key);
        return cell;
    }

    public void Emit(Node3D root)
    {
        if (cells.Count == 0) return;
        var wood = new ShaderMaterial { Shader = new Shader { Code = BarkShader } };
        var quad = new QuadMesh { Size = Vector2.One };
        var leaves = new ShaderMaterial { Shader = new Shader { Code = FoliageShader } };
        if (ResourceLoader.Exists(AtlasPath) && GD.Load<Texture2D>(AtlasPath) is { } atlas)
        {
            leaves.SetShaderParameter("atlas", atlas);
            leaves.SetShaderParameter("painted", true);
        }
        var group = new Node3D { Name = "RainFoliage" };
        root.AddChild(group);
        foreach (var cell in cells.Values) cell.Emit(group, quad, leaves, wood);
        cells.Clear();
    }

    public void Tree(Vector3 p, float k)
    {
        var cell = At(p);
        var root = p - cell.Center;
        float phase = R(0, Mathf.Tau), age = R(.02f, .59f);
        var side = Radial(phase);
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
            [k * .445f, k * .33f, k * .248f, k * .224f, k * .206f, k * .154f, k * .09f, k * .022f], 7, Shape(4) * .19f);
        for (int i = 0; i < 3; i++)
        {
            var d = Radial(phase + i * 2.09f + Shape(i) * .28f);
            cell.Limb([Stem(.57f + .21f * Shape(i)) + d * (.118f * k), Stem(.11f) + d * (.4f * k),
                root + (d * (.81f + .25f * Shape(i + 1)) - Up * .016f + side * .105f) * k],
                [.132f * k, .159f * k, .032f * k], 3);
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
            cell.Limb([a, b, crook, c], [thickness, thickness * .79f, thickness * .5f, .018f * k], i < 2 ? 4 : 3);
            cell.Limb([b, elbow], [thickness * .57f, thickness * .27f], 3);
            cell.Shoot(elbow, elbow.Lerp(fork, .57f) + d * (.103f * k), fork, thickness * .31f);
            var spur = crook + (d * .21f - branch * .46f + Up * Shape(i * 3f) * .18f) * k;
            cell.Shoot(crook, spur, spur + (Up * .38f - bend * .13f - branch * .23f) * k, thickness * .28f);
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
                float stretch = R(.83f, 1.15f);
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
            float w = roof ? R(.69f, 1.54f) : R(.35f, .73f);
            if (tiny) { h = Mathf.Clamp(size.Y, .14f, .38f); w = .32f; }
            float tone = R(.44f, .99f);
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

    // Grain runs along the length of each limb. Periodic lattice coordinates
    // keep the bark continuous where the two edges of a ring meet.
    const string BarkShader = """
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
float bark_hash(vec2 p) {
    vec3 a=fract(p.xyx*vec3(.1031,.1067,.0973));
    a+=dot(a,a.yzx+33.33);
    return fract((a.x+a.y)*a.z);
}
float grain(vec2 uv,float ribs,float hz) {
    vec2 p=uv*vec2(ribs,hz);
    vec2 i=floor(p),f=fract(p);
    f=f*f*(3.-2.*f);
    vec2 a=vec2(mod(i.x,ribs),i.y),b=vec2(mod(i.x+1.,ribs),i.y);
    return mix(mix(bark_hash(a),bark_hash(b),f.x),
               mix(bark_hash(a+vec2(0.,1.)),bark_hash(b+vec2(0.,1.)),f.x),f.y);
}
void fragment() {
    float fold=grain(UV,9.,1.16);
    vec2 bark=UV+vec2(.057*fold,0.);
    float flake=grain(bark,31.,3.2);
    float pale=grain(bark,17.,11.);
    float closeup=1.-smoothstep(.007,.044,fwidth(UV.x));
    float ridge=mix(.46,smoothstep(.22,.68,flake),closeup);
    float exposure=COLOR.r*(.72+.64*fold);
    vec3 c=mix(vec3(.065,.043,.036),vec3(.236,.164,.104),ridge)*exposure;
    c=mix(c,vec3(.245,.223,.178),smoothstep(.71,.91,pale)*.46*closeup);
    float moss=smoothstep(.55,.84,fold*.52+pale*.35+COLOR.g*.26+COLOR.b*.085);
    c=mix(c,vec3(.067,.099,.038)*(.46+.81*flake),moss*.79);
    ALBEDO=c;
    EMISSION=c*.044;
    ROUGHNESS=.93;
}
""";

    // Leaves use the four painted atlas quadrants (0-3). Stem, grass and
    // moss are 4-6. All passes stay opaque and share a world-space wind.
    const string FoliageShader = """
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
uniform sampler2D atlas : filter_linear_mipmap, repeat_disable;
uniform bool painted = false;
varying vec4 pigment;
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
    vec3 anchor=MODEL_MATRIX[3].xyz;
    float seed=dot(anchor.xz,vec2(1.18,.72))+anchor.y*.71;
    float gust=sin(seed-TIME*1.64)+.33*sin(seed*2.3-TIME*3.62);
    float flutter=sin(anchor.x*5.7+anchor.y*4.3-TIME*4.17);
    vec3 across=normalize(MODEL_MATRIX[0].xyz);
    vec3 rise=normalize(MODEL_MATRIX[1].xyz);
    vec3 up=vec3(0.,1.,0.);
    vec3 curve=across*(UV.x-.5)+rise*(.5-UV.y);
    if (pigment.w>7.5) {
        vec2 u=pigment.yz;
        vec3 crown=vec3(2.*u.x,1.-dot(u,u),2.*u.y)/(1.+dot(u,u));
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
        float strength=(pigment.w>4.5 ? .127 : .029);
        VERTEX.x+=strength*(gust+.22*flutter)*h*h;
        VERTEX.y-=strength*.19*gust*gust*h;
    }
    pigment.x+=.021*gust+.04*dot(curve,vec3(.172,.56,.81));
}

void fragment() {
    float tag=pigment.w;
    float h=1.-UV.y;
    float life=pigment.y;
    float value=pigment.x;
    float through=0.;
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
            vec3 texel=texture(atlas,(sprig*.993+.0035+q)*.5,-.17).rgb;
            float mask=max(texel.r,max(texel.g,texel.b));
            float softness=smoothstep(.002,.062,fwidth(sprig.x)+fwidth(sprig.y));
            if (mask<.241-.062*softness) discard;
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
        c=mix(c,vec3(.44,.55,.103),smoothstep(.552,.716,l));
        c=mix(c,vec3(.748,.787,.209),smoothstep(.803,.871,l));
        float bright=smoothstep(.68,.90,ink+.13*h);
        c*=mix(.82,1.02,pigment.z)*(.81+.21*bright)*tint;
        c+=bright*max(.0,l-.53)*vec3(.21,.17,.047);
        through=(.18+.24*ink)*smoothstep(.08,.61,l);
    } else if (tag<4.5) {
        c=vec3(.043,.065,.024);
    } else if (tag<5.5) {
        float u=UV.x;
        float m=(8.+floor(4.*life))*u-3.2*(u-.5)*h*h+(.93*life-.44)*h;
        float n=fract(floor(m)*.618+pigment.z*1.43);
        float y=h/(.42+.55*n+.06*life);
        float blade=.31*(1.-y*y)*(.81+.37*n)+.026;
        float ridge=fract(m)-.5+.26*(n-.5)*y*y;
        if (abs(ridge)>blade || y>=1.) discard;
        float rib=1.-smoothstep(.005,.076,abs(ridge));
        bend.xz+=vec2(ridge,n-.47)*(.35+.64*y);
        c=mix(vec3(.016,.069,.035),vec3(.146,.333,.062),value);
        c=mix(c,vec3(.404,.525,.102),y*(.32+.37*n));
        c*=mix(.25,1.04,smoothstep(.0,.57,y))*(.63+.39*n+.095*ridge+.08*rib);
        through=.28*y;
    } else {
        vec2 p=world_pos.xz;
        float wet=.61*mottling(p*2.86)+.39*mottling(p*11.43);
        if (length(UV-.5)>.29+.24*wet || wet<.16) discard;
        c=mix(vec3(.042,.054,.031),vec3(.118,.169,.045),wet)*(.69+value*.47);
    }
    c=mix(c,c*vec3(1.31,.81,.62),smoothstep(.49,.93,life)*.67);
    NORMAL=normalize((VIEW_MATRIX*vec4(bend,0.)).xyz);
    ALBEDO=c*.85;
    BACKLIGHT=c*vec3(1.16,.99,.62)*through;
    EMISSION=c*(tag<3.5 ? .173 : .078);
    ROUGHNESS=.94;
}
""";
}
