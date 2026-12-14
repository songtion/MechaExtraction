using Godot;
using System;
using System.Collections.Generic;

// 폐허 빌딩숲의 경계 너머. Afterrain의 precinct.gd에서 district_block과 skyline을 옮겼다.
// 지형, 물리, 전리품 생성기에 손대지 않고 100m 구간별로 묶어 그린다.
public static class RainSkyline
{
    const float Storey = 3.25f;
    const float SectorDepth = 567f;
    static readonly Color Cement = new("a59f94"), Iron = new("514c48"), Rust = new("805138");
    static readonly Color[] Walls = { new("bdb6a7"), new("aeab9d"), new("a49e96") };
    static readonly Color[] Leaves = { new("435836"), new("637d3c"), new("8f9e46") };

    public static void Emit(Node3D root)
    {
        if (City.Map != 0) return;
        var group = new Node3D { Name = "RainSkyline" };
        root.AddChild(group);
        var box = new BoxMesh { Size = Vector3.One };
        var card = new QuadMesh { Size = Vector2.One };
        var facade = new ShaderMaterial { Shader = new Shader { Code = FacadeShader } };
        var detail = new ShaderMaterial { Shader = new Shader { Code = DetailShader } };
        if (ResourceLoader.Exists("res://scripts/afterrain/wall.png"))
            facade.SetShaderParameter("masonry", GD.Load<Texture2D>("res://scripts/afterrain/wall.png"));

        for (int side = 0; side < 4; side++)
        {
            // 로컬 +Z가 시가지 안쪽. 북, 서, 남, 동 순서.
            var facing = new Basis(Vector3.Up, side * Mathf.Pi / 2);
            for (int cell = 0; cell < 10; cell++)
            {
                float x = cell * 100 - 450;
                var sector = new Sector(34765 + side * 121 + cell);
                bool landmark = (side < 2 && cell == 4) || (side == 2 && cell == 0) || (side == 3 && cell == 9);
                sector.Build(landmark, cell == 9, side);
                var at = new Transform3D(facing, facing * new Vector3(x, 0, -SectorDepth));
                sector.WallsBatch.Draw(group, at, box, facade, 355);
                sector.DetailBatch.Draw(group, at, card, detail, 215);
            }
        }
    }

    // 재질 두 개로 구간마다 최대 두 번 그린다. 색의 A는 투명도 대신 창/덩굴 구분에 사용한다.
    sealed class Batch
    {
        readonly List<(Transform3D pose, Color tint)> parts = new();
        public void Add(Transform3D pose, Color color, bool patterned)
        {
            var tint = color.SrgbToLinear();
            tint.A = patterned ? 1f : 0f;
            parts.Add((pose, tint));
        }

        public void Draw(Node parent, Transform3D at, Mesh shape, Material material, float end)
        {
            if (parts.Count == 0) return;
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true, Mesh = shape, InstanceCount = parts.Count };
            for (int i = 0; i < parts.Count; i++)
            {
                mm.SetInstanceTransform(i, parts[i].pose);
                mm.SetInstanceColor(i, parts[i].tint);
            }
            parent.AddChild(new MultiMeshInstance3D {
                Multimesh = mm, MaterialOverride = material, Transform = at,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = end, VisibilityRangeEndMargin = 12
            });
        }
    }

    sealed class Sector
    {
        public readonly Batch WallsBatch = new(), DetailBatch = new();
        readonly Random rng;
        Transform3D frame;
        public Sector(int seed) => rng = new Random(seed);
        float R(float lo, float hi) => lo + (hi - lo) * rng.NextSingle();

        public void Build(bool landmark, bool corner, int side)
        {
            // 수로/도로의 기존 바닥에는 겹치지 않게 경계 바깥 지반을 낮춰 연결한다.
            frame = Transform3D.Identity;
            Block(new Vector3(corner ? 117 : 0, -4, -51), new Vector3(corner ? 334 : 100, 6, 232), new Color("5b5a53"));

            // 세 출격 교차로에서 약 100~115m 거리에 보이는 가까운 동과 그 뒤편 파손된 동.
            float left = R(-33, -16), right = R(11, 34);
            if (landmark)
            {
                if (side == 3) { left = -43; right = 3; }
                else if (side == 2) { left = -7; right = 38; }
                else { left = -14; right = 29; }
            }
            bool highLeft = landmark ? side != 2 : rng.Next(2) == 0;
            DistrictBlock(left, highLeft ? R(524, 536) : R(543, 565),
                highLeft ? rng.Next(22, 31) : rng.Next(11, 19), highLeft ? R(-.23f,-.09f) : R(.04f,.19f));
            DistrictBlock(right, !highLeft ? R(524, 536) : R(540, 568),
                !highLeft ? rng.Next(21, 32) : rng.Next(9, 18), highLeft ? R(.09f,.26f) : R(-.16f,-.05f));
            if (corner) DistrictBlock(85, 538, rng.Next(20, 29), R(-.18f, .17f));

            // 더 먼 열은 창을 셰이더로 그리고 몸체와 옥탑만 남긴다.
            for (int i = 0; i < (corner ? 8 : 5); i++)
            {
                float x = i < 3 ? -34 + i * 34 + R(-6, 6) : (i < 5 ? (i - 3.5f) * 49 : 61 + (i - 5) * 36);
                float depth = i < 3 ? R(591, 607) : R(634, 681);
                var tilt = Basis.FromEuler(new Vector3(R(-.06f,.06f), R(-.3f,.3f), R(-.17f,.17f)));
                frame = new Transform3D(tilt, new Vector3(x, -4, SectorDepth - depth));
                float w = R(15, 28), d = R(14, 29), h = Storey * rng.Next(10, 34);
                var c = Cement * R(.63f, .97f);
                Block(Vector3.Up * (h * .5f), new Vector3(w,h,d), c, true);
                Block(Vector3.Up * (h + 1.12f), new Vector3(w * .61f, 2.34f, d * .74f), c);
            }
        }

        void Block(Vector3 pos, Vector3 size, Color tint, bool windows = false, float roll = 0)
        {
            var basis = new Basis(Vector3.Back, roll) * Basis.FromScale(size);
            WallsBatch.Add(frame * new Transform3D(basis, pos), tint, windows);
        }

        // 난간과 철근은 건물 앞쪽을 향하는 폭이 좁은 양면으로 만든다.
        void Rod(Vector3 a, Vector3 b, float width, Color tint)
        {
            var axis = (b - a).Normalized();
            var up = Vector3.Back.Cross(axis).Normalized();
            if (up.IsZeroApprox()) return;
            var basis = new Basis(b - a, up * width, axis.Cross(up));
            DetailBatch.Add(frame * new Transform3D(basis, (a + b) * .5f), tint, false);
        }

        void Gallery(Vector3 p, float width)
        {
            Block(p + new Vector3(0, .11f, .66f), new Vector3(width, .23f, 1.37f), Cement * .85f);
            var tip = p + Vector3.Back * 1.28f;
            for (int i = 0; i < 4; i++)
            {
                var post = tip + Vector3.Right * ((i - 1.5f) * width / 3);
                Rod(post, post + Vector3.Up * 1.16f, .071f, Rust);
            }
            for (int i = 0; i < 3; i++)
            {
                var rail = tip + Vector3.Up * (.29f + .42f * i);
                Rod(rail - Vector3.Right * (width / 2), rail + Vector3.Right * (width / 2), .069f, Iron);
                var strand = tip + new Vector3(R(-width * .49f, width * .49f), .12f, .16f);
                int length = rng.Next(4, 10);
                for (int j = 0; j < length; j++)
                {
                    float v = j / (float)length;
                    var leaf = new Basis(Vector3.Back, R(-.75f,.75f)) * Basis.FromScale(new Vector3(1.37f - v, 1.46f - .52f * v, 1));
                    DetailBatch.Add(frame * new Transform3D(leaf, strand), Leaves[rng.Next(3)], true);
                    strand += new Vector3(R(-.21f, .21f), -.53f, .02f);
                }
            }
        }

        void DistrictBlock(float x, float distance, int n, float lean)
        {
            float w = R(16, 27), d = R(15, 23), sign = lean > 0 ? 1 : -1;
            var wall = Walls[rng.Next(Walls.Length)];
            var baseFrame = new Transform3D(new Basis(Vector3.Up, R(-.18f,.18f)), new Vector3(x,-3,SectorDepth-distance));
            int split = n - rng.Next(3, Math.Min(9,n - 1));
            var pivot = Vector3.Up * (Storey * split);
            var tilt = Basis.FromEuler(new Vector3(lean * .43f, lean * .19f, lean));
            var crown = baseFrame * new Transform3D(tilt, pivot - tilt * pivot);
            for (int k = 0; k < n; k++)
            {
                frame = k < split ? baseFrame : crown;
                var p = Vector3.Up * (Storey * k);
                float bite = k == split || k == n - 1 || rng.NextSingle() < .21f ? R(.66f, 2.92f) : 0;
                var offset = new Vector3(sign, 0, 1) * (bite / 2);
                Block(p + Vector3.Up * 1.62f - offset, new Vector3(w-bite,3.22f,d-bite), wall * R(.85f,1.02f), true);
                float lip = .32f - bite * .41f;
                Block(p + Vector3.Up * .04f - offset * .38f, new Vector3(w+lip,.22f,d+lip), wall);
                if (bite > 0)
                {
                    var edge = p + new Vector3(sign * (w * .5f - 1.2f), .68f, d * .48f);
                    Block(edge, new Vector3(3.46f, .29f, 2.31f), Cement, false, sign * R(.26f,.68f));
                    for (int j = 0; j < 3; j++)
                    {
                        var a = edge + new Vector3(R(-1.3f,1.24f), R(-.56f,.25f), 0);
                        Rod(a, a + new Vector3(sign * .44f, -R(.33f,1.71f), .59f), .083f, Rust);
                    }
                }
                if (k % 4 == 2)
                    Gallery(p + new Vector3(-sign * w * .2f, .04f, d * .5f - bite + .19f), w * .38f);
            }
            var roof = Vector3.Up * (n * Storey);
            Block(roof, new Vector3(w - 1.1f, .29f, d - 1.48f), Cement);
            Block(roof + Vector3.Up * 1.37f, new Vector3(w * .42f, 2.92f, d * .4f), wall);
            for (int j = 0; j < 7; j++)
            {
                var foot = roof + new Vector3(R(-w*.39f,w*.39f), 0, R(-d*.39f,d*.39f));
                var peak = foot + Vector3.Up * R(2.12f, 6.29f);
                Rod(foot, peak, .126f, Iron);
                Rod(peak + Vector3.Right * .91f, peak - Vector3.Right * .91f, .101f, Rust);
            }
        }
    }

    // FAR_FACE: MODEL_MATRIX에서 실제 폭과 층고를 읽는다. 원거리 창의 결손부는
    // 뒷면의 하늘이 보이지 않도록 discard 대신 어두운 내부 색으로 처리한다.
    const string FacadeShader = """
        shader_type spatial;
        uniform sampler2D masonry : source_color, repeat_enable, filter_linear_mipmap, hint_default_white;
        varying vec2 p;
        varying float cap;
        varying float phase;
        void vertex() {
            vec3 dim=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
            vec3 local=(VERTEX+.5)*dim;
            p=vec2(abs(NORMAL.z)>.5?local.x:local.z,local.y);
            cap=abs(NORMAL.y);
            phase=dot(MODEL_MATRIX[3].xyz,vec3(.332,.744,.123));
        }
        float rnd(vec2 v){
            vec3 h=fract(v.xyx*vec3(.1101,.1143,.1327));
            h+=dot(h,h.zxy+18.46);
            return fract((h.x+h.y)*h.z);
        }
        void fragment() {
            vec2 tile=p/vec2(3.48,3.25);
            vec2 uv=fract(tile);
            vec2 cell=floor(tile)+floor(phase*7.);
            float ruin=rnd(cell);
            float pane=rnd(cell+vec2(.5,floor(uv.x*3.)));
            float age=rnd(floor(p*vec2(6.27,.78))+floor(phase));
            float jag=rnd(floor(p*7.82));
            float ledge=rnd(floor(vec2(p.x*.41,phase)));
            float erosion=sin(p.y*1.7+phase)+sin(p.x*2.2)+age*.88+jag*.42;
            float broken=step(.766,ruin)*step(.91,erosion)*step(abs(uv.y-.55),.28+.05*jag);
            float margins=min(min(uv.x,1.-uv.x)-.054,min(uv.y-.26,.88-uv.y));
            float span=max(.007,fwidth(tile.x)+fwidth(tile.y));
            float glass=smoothstep(-.45*span,.45*span,margins)*(1.-cap)*COLOR.a;
            float bars=min(abs(fract(uv.x*3.+.5)-.5)/3.,abs(.715-uv.y));
            glass*=.46+.54*smoothstep(.0,.032,bars);
            float drip=.065*cos(p.x*14.+phase)+.11*sin(p.x*.77+phase+sin(p.y*.82))+.033*sin(p.x*46.);
            vec3 wall=COLOR.rgb*(.7+.43*ruin+drip);
            wall*=1.-.33*smoothstep(.07,.28,uv.y)*(1.-glass)*(1.-cap);
            vec3 pane_col=mix(vec3(.024,.037,.042),vec3(.096,.124,.118),step(.33,ruin)*pane);
            float wear=smoothstep(.39,.75,age*.51+.26*jag+.23*ruin);
            wall*=mix(vec3(1.07,1.05,.94),vec3(.29,.26,.192),wear);
            float cement=texture(masonry,p*.22+vec2(.13*phase,.0)).g;
            wall*=.67+.52*smoothstep(.035,.59,cement);
            pane_col=mix(pane_col,vec3(.009,.013,.015),broken);
            vec3 c=mix(wall,pane_col,glass);
            float ivy=smoothstep(.72,.86,.61*ledge+.17*age+.11*jag+.11*sin(p.y*1.14+phase));
            c=mix(c,vec3(.092,.138,.05)*(.82+jag),ivy);
            ALBEDO=c;
            EMISSION=(vec3(.147,.189,.215)*smoothstep(.65,.97,pane)*step(ruin,.52)*(.5+.5*uv.y)+vec3(.088,.082,.075)*step(.8,age)*step(ruin,.084))*glass*(1.-broken);
            ROUGHNESS=1.-.42*glass*pane;
        }
        void light(){
            float lit=dot(NORMAL,LIGHT);
            float cast=smoothstep(.245,.684,ATTENUATION);
            float sun=smoothstep(.035,.183,lit)*.59+smoothstep(.48,.558,lit)*.19+max(0.,lit)*.22;
            vec3 tint=mix(vec3(1.,.84,.709),vec3(1.,.977,.976),smoothstep(.12,.87,lit));
            DIFFUSE_LIGHT+=LIGHT_COLOR*tint*(sun*cast/PI);
        }
        """;

    const string DetailShader = """
        shader_type spatial;
        render_mode cull_disabled;
        void fragment() {
            vec2 q=UV*2.-1.;
            q.x=abs(q.x);
            float long_tip=abs(q.y-.14)*.91+.99*q.x+.18*q.y;
            float side=abs(q.x-.53)*.77+abs(q.y+.35-q.x*.39)*.98;
            if (COLOR.a>.5 && min(long_tip-.59,side-.38)>0.) discard;
            if(!FRONT_FACING) NORMAL=-NORMAL;
            ALBEDO=COLOR.rgb*mix(vec3(1.),(1.27-.38*UV.y+.16*step(.52,q.x))*vec3(1.07,1.12,.69),COLOR.a);
            EMISSION=(vec3(.016,.054,.019)+ALBEDO*.18)*COLOR.a;
            ROUGHNESS=.95;
        }
        void light(){
            float lit=dot(NORMAL,LIGHT);
            float cast=smoothstep(.245,.684,ATTENUATION);
            float sun=smoothstep(.035,.183,lit)*.59+smoothstep(.48,.558,lit)*.19+max(0.,lit)*.22;
            vec3 tint=mix(vec3(1.,.84,.709),vec3(1.,.977,.976),smoothstep(.12,.87,lit));
            DIFFUSE_LIGHT+=LIGHT_COLOR*tint*(sun*cast/PI);
        }
        """;
}
