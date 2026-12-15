using Godot;
using System;
using System.Collections.Generic;

// Visual shell for the solid axis-aligned blocks passed to City.Facade.
// The sweep of a balcony, the 2.3 m window centre and the 3.7 m storey
// spacing are shared with City. No physics or gameplay RNG is involved.
public sealed class RainFacade
{
    const float CellSize = 80, Storey = 3.7f, Skin = .027f;
    readonly Dictionary<Vector2I, Cell> cells = new();
    readonly StreetWorks fixtures = new();
    readonly WindowSashes sashes = new();
    // Preserve the procedural facade parameters for the engine. No per-hit
    // scene traversal or managed reconstruction of the window positions.
    readonly List<Vector3> layout = new();
    readonly List<Color> facadeCodes = new();
    // Only cores behind real ground-level window bays may recede. Keep the
    // original footprint for roof coverage, GI, gameplay and FX collision.
    readonly HashSet<Vector3> cores = new();
    internal bool IsCore(Vector3 center) => cores.Contains(center);

    sealed class Cell
    {
        public readonly Batch Walls = new(), Trim = new();
    }

    sealed class Batch
    {
        readonly List<Vector3> positions = new(), normals = new();
        readonly List<float> tangents = new();
        readonly List<Vector2> uv = new(), layout = new();
        readonly List<Color> colours = new();
        readonly List<int> indices = new();

        // Clockwise from outside. UV is in metres, UV2 packs the bay
        // width and the overall height. Zero width denotes solid trim.
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector3 normal, Color colour, Vector2 span = default, Vector2 cell = default)
        {
            int i = positions.Count;
            positions.Add(a); positions.Add(b); positions.Add(c); positions.Add(d);
            uv.Add(Vector2.Zero); uv.Add(new Vector2(0, span.Y));
            uv.Add(span); uv.Add(new Vector2(span.X, 0));
            // Planar UV on end walls is (+Z,-Y), on side walls (+X,-Y)
            // and on horizontal slabs (+X,+Z). Keep the mirrored sign.
            bool horizontal = Mathf.Abs(normal.Y) > .8f;
            var axis = Mathf.Abs(normal.X) > .8f ? Vector3.Back : Vector3.Right;
            var t = (axis - normal * normal.Dot(axis)).Normalized();
            float hand = normal.Cross(t).Dot(horizontal ? Vector3.Back : Vector3.Down) < 0 ? -1f : 1f;
            for (int k = 0; k < 4; ++k)
            {
                normals.Add(normal); colours.Add(colour); layout.Add(cell);
                tangents.Add(t.X); tangents.Add(t.Y); tangents.Add(t.Z); tangents.Add(hand);
            }
            indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
            indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
        }

        public void Flush(Node3D root, Vector3 origin, ShaderMaterial material, int range, string label,
            bool stream = false, bool castsShadow = false)
        {
            if (positions.Count == 0) return;
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = positions.ToArray();
            data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            data[(int)Mesh.ArrayType.Tangent] = tangents.ToArray();
            data[(int)Mesh.ArrayType.Color] = colours.ToArray();
            var instance = new MeshInstance3D
            {
                Name = label, MaterialOverride = material, Position = origin,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                CastShadow = castsShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            };
            if (!stream || !root.Call("attach_page", instance, data).AsBool())
            {
                data[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
                data[(int)Mesh.ArrayType.TexUV2] = layout.ToArray();
                data[(int)Mesh.ArrayType.Index] = indices.ToArray();
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
                instance.Mesh = mesh;
                instance.VisibilityRangeEnd = range;
                instance.VisibilityRangeEndMargin = 14;
            }
            root.AddChild(instance);
        }
    }

    static Vector3 Center(Vector2I key) => new((key.X + .5f) * CellSize, 0, (key.Y + .5f) * CellSize);

    // Lab frames, corrugations and ship seams stream without a city bay layout.
    internal void AddTrim(Vector3 at, Vector3 size, Color paint)
    {
        var key = new Vector2I(Mathf.FloorToInt(at.X / CellSize), Mathf.FloorToInt(at.Z / CellSize));
        if (!cells.TryGetValue(key, out var cell)) cells.Add(key,cell=new Cell());
        var center = at - Center(key);
        paint.A=.7f; // World projection on the streamed faces.
        for (int i=0; i<3; ++i)
        {
            var n=Basis.Identity[i];
            var u=Basis.Identity[(i+1)%3]*size[(i+1)%3]*.5f;
            var v=Basis.Identity[(i+2)%3]*size[(i+2)%3]*.5f;
            var p=center+n*size[i]*.5f;
            cell.Trim.Quad(p-u-v,p-u+v,p+u+v,p+u-v,n,paint);
            p=center-n*size[i]*.5f;
            cell.Trim.Quad(p-u-v,p+u-v,p+u+v,p-u+v,-n,paint);
        }
    }

    internal void EmitTrim(Node3D root,ShaderMaterial material)
    {
        bool stream=root.Call("wants_pages").AsBool();
        foreach(var (key,cell) in cells)
            cell.Trim.Flush(root,Center(key),material,171,$"Trim_{key.X}_{key.Y}",stream,true);
        cells.Clear();
    }

    internal void Building(Vector3 c, Vector3 size, RainFracture scar)
    {
        if (AfterRain.Detailed && WindowSashes.Transmission && Mathf.Abs(c.Y-size.Y*.5f)<.3f)
        {
            if (scar == null) cores.Add(c);
            else foreach (var part in scar.Pieces) cores.Add(part.GetCenter());
        }
        var key = new Vector2I(Mathf.FloorToInt(c.X / CellSize), Mathf.FloorToInt(c.Z / CellSize));
        if (!cells.TryGetValue(key, out Cell cell)) cells.Add(key, cell = new Cell());
        int seed = unchecked((int)(c.X * 16) * 73856093 ^ (int)(c.Z * 16) * 19349663 ^ (int)(c.Y * 16) * 83492791);
        var r = new Random(seed);
        float style = r.NextSingle(), value = r.NextSingle();
        var basePoint = c - Center(key) - Vector3.Up * (size.Y * .5f);
        scar?.Dress((a,b,d,e,n,tint) =>
        {
            var origin = Center(key);
            cell.Walls.Quad(a-origin,b-origin,d-origin,e-origin,n,tint);
        }, (a,b,d,e,n,tint) =>
        {
            var origin = Center(key);
            cell.Trim.Quad(a-origin,b-origin,d-origin,e-origin,n,tint);
        });
        for (int face = 0; face < 4; ++face)
        {
            Vector3 n = face < 2 ? Vector3.Right : Vector3.Back;
            if (face % 2 == 0) n = -n;
            float w = face < 2 ? size.Z : size.X;
            float depth = face < 2 ? size.X : size.Z;
            var right = Vector3.Up.Cross(n);
            var corner = basePoint + n * (.5f * depth) - right * (.5f * w);
            if (scar != null && n.Dot(scar.Direction) > .5f)
            {
                float bite = face < 2 ? scar.Depth : scar.Width;
                bool start = right.Dot(scar.Direction) < 0;
                Draw(corner + right * (start ? bite : 0),right,n,w-bite,size.Y);
                Draw(corner + right * (start ? 0 : w-bite),right,n,bite,scar.Base);
            }
            else Draw(corner,right,n,w,size.Y);
        }

        void Draw(Vector3 corner, Vector3 right, Vector3 n, float w, float h)
        {
            Vector3 P(float x, float y, float z) => corner + right * x + Vector3.Up * y + n * z;
            int bays = Math.Max(2, Mathf.RoundToInt(w / (3.64f + 1.92f * style)));
            float bay = w / bays;
            if (AfterRain.Detailed && Mathf.Abs(corner.Y) < .3f && w >= 6 && h >= 4.4f)
            {
                // Do not consume the layout RNG. Mount on existing piers and keep the
                // utility brackets inside the projecting lip of the ground floor.
                int id = (seed ^ Mathf.RoundToInt((corner.X + corner.Z*3.72f)*1387)) & 0x7fffffff;
                var frame = new Basis(right,Vector3.Up,n);
                var unit = new Transform3D(frame, Center(key) + P(bay,0,0));
                fixtures.Add(StreetWorks.Kind.Riser,unit);
                if (bay>3 && (id%4==0 || h<8.5f))
                    fixtures.Add(StreetWorks.Kind.Shutter,unit.TranslatedLocal(new(bay*.5f,0,.087f)),new Vector3(bay-.54f,3.43f,.34f));
                if (bays>=3 && id%3!=1)
                    fixtures.Add(StreetWorks.Kind.Condenser,unit.TranslatedLocal(new(bay*1.5f,3.48f,0)));
            }
            // Match the shader's byte-quantized style. Negative height
            // marks the bays with physical posts and transoms at street level.
            bool framed = AfterRain.Detailed && bay>2 && Mathf.Abs(corner.Y)<.3f && h>=2.76f;
            float encoded = Mathf.Floor(style*255f)/255f;
            float salt = r.NextSingle();
            if (h >= 2.76f && bay > 1.16f)
            {
                layout.Add(Center(key) + P(0,0,0));
                layout.Add(right*w);
                layout.Add(new Vector3(bay,h,encoded));
                facadeCodes.Add(new Color(salt,encoded+.0001f,value,framed ? 1f : 0f));
            }
            if (framed)
            {
                for (int floor=0;floor<2 && h-floor*Storey>=2.76f;floor++)
                    sashes.Row(Center(key)+P(0,floor*Storey,Skin),right,n,bay,bays,h-floor*Storey,encoded,floor,salt);
            }
            cell.Walls.Quad(P(0, 0, Skin), P(0, h, Skin), P(w, h, Skin), P(w, 0, Skin),
                n, new Color(salt, encoded+.0001f, value), new Vector2(w, h), new Vector2(bay, framed ? -h : h));

            var trim = cell.Trim;
            // Open-backed reveals, with a shaded return on either edge.
            var cement = new Color(.35f, .32f, .275f) * (.79f + value * .29f);
            var rust = new Color(.14f, .061f, .028f);
            var wire = new Color(.026f, .025f, .026f);
            for (int j = 0; j <= bays; ++j)
            {
                float x0 = Math.Max(.006f, j * bay - .215f), x1 = Math.Min(w - .006f, j * bay + .215f);
                // Broken arrises on projecting piers. A broad central face survives
                // when the small stone profiles fall below the page LOD threshold.
                float bevel = Math.Min(.041f+.015f*Mathf.Sin(j*3.7f+salt*14),.21f*(x1-x0));
                float z = .161f+.031f*encoded;
                void Pier(float left,float near,float end,float far,Color shade)
                {
                    var outside=(right*(end-left)+n*(far-near)).Cross(Vector3.Up).Normalized();
                    trim.Quad(P(left,0,near),P(left,h,near),P(end,h,far),P(end,0,far),outside,shade);
                }
                Pier(x0,Skin,x0,z-bevel,cement*.71f);
                Pier(x0,z-bevel,x0+bevel,z,cement*.91f);
                Pier(x0+bevel,z,x1-bevel,z,cement);
                Pier(x1-bevel,z,x1,z-bevel,cement*.94f);
                Pier(x1,z-bevel,x1,Skin,cement*.71f);
            }

            // Flat rods stay attached to the wall plane and read as thin
            // silhouettes. The same strip works on any of the four faces.
            void Rod(float x1, float y1, float x2, float y2, float z, float diameter, Color tint)
            {
                var a = P(x1, y1, z);
                var b = P(x2, y2, z);
                var side = n.Cross(b - a).Normalized() * (diameter * .5f);
                trim.Quad(a - side, a + side, b + side, b - side, n, tint);
            }
            void Beam(float start, float end, float y, float cutLeft, float cutRight)
            {
                const float z = .215f;
                float top = y + .26f;
                var a = P(start,y,z); var b = P(start + cutLeft,top,z);
                var d = P(end,y,z); var e = P(end + cutRight,top,z);
                trim.Quad(a,b,e,d,n,cement * .93f);
                trim.Quad(b,P(start + cutLeft,top,Skin),P(end + cutRight,top,Skin),e,Vector3.Up,cement * 1.17f);
                trim.Quad(P(start,y,Skin),a,d,P(end,y,Skin),Vector3.Down,cement * .44f);
                // Thin projecting drip edge. The page's coarser cuts keep
                // the load-bearing beam while dropping this narrow cap.
                float l = start + cutLeft, r = end + cutRight;
                var nose = P(l, top - .033f, z + .047f);
                var tip = P(r, top - .033f, z + .047f);
                trim.Quad(nose,b,e,tip,(n * .033f + Vector3.Up * .047f).Normalized(),cement * 1.13f);
                trim.Quad(P(l,top-.067f,z+.047f),nose,tip,P(r,top-.067f,z+.047f),n,cement * .71f);
                trim.Quad(P(l,top-.067f,z),P(l,top-.067f,z+.047f),
                    P(r,top-.067f,z+.047f),P(r,top-.067f,z),Vector3.Down,cement * .36f);
            }
            // A shallow sloped lintel with an underside, fascia and a dark
            // drip line. Follow the bay extents even on a clipped upper floor.
            void Hood(float left,float end,float y,float depth)
            {
                float z=depth-.032f;
                trim.Quad(P(left,y,Skin),P(left,y,z),P(end,y,z),P(end,y,Skin),Vector3.Down,cement*.51f);
                trim.Quad(P(left,y,z),P(left,y+.029f,depth),P(end,y+.029f,depth),P(end,y,z),
                    (n*.029f-Vector3.Up*.032f).Normalized(),cement*.69f);
                trim.Quad(P(left,y+.029f,depth),P(left,y+.083f,depth),P(end,y+.083f,depth),P(end,y+.029f,depth),n,cement*.94f);
                trim.Quad(P(left,y+.083f,depth),P(left,y+.143f,Skin),P(end,y+.143f,Skin),P(end,y+.083f,depth),
                    (Vector3.Up*(depth-Skin)+n*.06f).Normalized(),cement*1.09f);
                for(int side=-1;side<=1;side+=2)
                {
                    float edge=side<0?left:end;
                    var a=P(edge,y,Skin); var b=P(edge,y+.143f,Skin);
                    var c=P(edge,y+.083f,depth); var d=P(edge,y,z);
                    if (side>0) trim.Quad(d,c,b,a,right,cement*.7f);
                    else trim.Quad(a,b,c,d,-right,cement*.7f);
                }
            }

            // Align with the clipped top-floor openings in facade.gdshader.
            // A 6.5 m shop gets a second row of low windows above its awning.
            for (int f = 0; f * Storey + 2.76f <= h; ++f)
            {
                float y = f * Storey + 1.08f;
                if (AfterRain.Detailed && w>2f && f<4)
                {
                    float top=f*Storey+(encoded>=.68f ? 3.16f : 3.28f);
                    if (top+.24f<h)
                    {
                        float projection=.256f+.142f*value+(f==0?.061f:0);
                        Hood(.012f,w-.012f,top+.038f,projection);
                    }
                }
                if (r.NextSingle() > .34f)
                {
                    Beam(.04f,w - .04f,y,0,0);
                    continue;
                }
                float gap = (r.Next(bays) + .5f) * bay;
                float a = gap - .57f - r.NextSingle() * .61f, b = gap + .65f + r.NextSingle() * .46f;
                Beam(.04f,a,y,0,.31f); Beam(b,w - .04f,y,-.19f,0);
                Rod(a,y + .08f,b,y + .08f,.183f,.039f,rust);
                Rod(a,y + .19f,gap + .13f,y + .14f,.196f,.041f,rust);
                Rod(gap + .13f,y + .14f,gap + .47f,y - .2f,.196f,.037f,rust);
                for (int k = -1; k <= 1; ++k)
                    Rod(gap + k * .36f,y + .03f,gap + k * .36f + .055f,y + .23f,.188f,.026f,rust);
            }
            // A projecting coping closes off the open tops of the piers.
            Beam(.01f,w - .01f,h - .26f,0,0);

            // Some upper windows keep their external steel sunshades.
            // Their brackets and slats share this wall's cut mask and page.
            if (AfterRain.Detailed && h>7 && bay>2.5f)
            {
                int rhythm=1+(int)(salt*3.91f);
                for(int level=1;level<=3;level++)
                {
                    float y=level*Storey+2.94f;
                    if (y+.45f>=h) break;
                    for(int col=0;col<bays;col++)
                    {
                        if ((col*3+level+rhythm)%5>1) continue;
                        float left=col*bay+.32f, end=(col+1)*bay-.32f;
                        float slope=.15f+.11f*Mathf.Sin(salt*7+level+col);
                        var steel=new Color(.12f,.115f,.094f)*(.72f+value*.35f);
                        for(int s=0;s<4;s++)
                        {
                            float v=y-s*.117f;
                            float dz=.13f+.054f*s;
                            float tip=dz+.143f;
                            float fall=.065f+slope*.21f;
                            var a=P(left,v,dz); var b=P(end,v,dz);
                            var c=P(left,v-fall,tip); var d=P(end,v-fall,tip);
                            trim.Quad(c,a,b,d,(Vector3.Up*.143f+n*fall).Normalized(),steel);
                            trim.Quad(c-Vector3.Up*.028f,c,d,d-Vector3.Up*.028f,n,steel*.63f);
                        }
                        for(int bracket=0;bracket<2;bracket++)
                        {
                            float mountX=bracket==0 ? left+.036f : end-.036f;
                            var foot=P(mountX,y-.52f,.365f);
                            var head=P(mountX,y+.087f,.118f);
                            trim.Quad(foot,head,head+right*.052f,foot+right*.052f,n,rust);
                            var anchor=P(mountX,y-.66f,Skin);
                            trim.Quad(anchor,foot,foot+right*.052f,anchor+right*.052f,Vector3.Down,wire);
                        }
                    }
                }
            }
            // Loose utility lines with one snapped lead and ceramic sockets.
            if (h < 5 || r.NextSingle() > .7f) return;
            float x = .51f + (w - 2 * bay) * r.NextSingle();
            float run = bay * 1.73f;
            float yStart = 4.52f + Math.Max(0, h - 6) * r.NextSingle();
            float sag = 1.1f + r.NextSingle() * 1.67f;
            float drop = r.NextSingle() * 1.12f;
            float Y(float t) => yStart - 4 * sag * t * (1 - t) - drop * t;
            for (int k = 0; k < 8; ++k)
            {
                float t = k * .125f, u = t + .125f;
                Rod(x + run*t,Y(t),x + run*u,Y(u),.257f,.048f,wire);
            }
            Rod(x,yStart+.13f,x,yStart-.15f,.27f,.16f,rust);
            Rod(x+run,Y(1)+.13f,x+run,Y(1)-.15f,.27f,.16f,rust);
            Rod(x,yStart,x+.31f,yStart-1.12f,.247f,.04f,wire);
            Rod(x+.31f,yStart-1.12f,x+.19f,yStart-2.04f,.247f,.036f,wire);
        }
    }

    public void Emit(Node3D root)
    {
        if (cells.Count == 0) return;
        root.SetMeta("facade_layout",layout.ToArray());
        root.SetMeta("facade_codes",facadeCodes.ToArray());
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://scripts/afterrain/facade.gdshader") };
        material.SetShaderParameter("open_bays", WindowSashes.Transmission);
        material.SetShaderParameter("masonry", GD.Load<Texture2D>("res://scripts/afterrain/wall.png"));
        AfterRain.BindStone(material);
        AfterRain.BindSurface(material, "wall");
        AfterRain.BindRelief(material);
        root.Call("bind_field", material);
        bool stream = root.Call("wants_pages").AsBool();
        foreach (var (key, cell) in cells)
        {
            var origin = Center(key);
            cell.Walls.Flush(root, origin, material, 344, $"RainWalls_{key.X}_{key.Y}");
            cell.Trim.Flush(root, origin, material, 171, $"RainSills_{key.X}_{key.Y}", stream,AfterRain.Detailed);
        }
        sashes.Emit(root);
        fixtures.Emit(root);
        cells.Clear();
    }
}
