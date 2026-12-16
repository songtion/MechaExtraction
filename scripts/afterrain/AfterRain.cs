using Godot;
using System.Collections.Generic;

// Per-raid rendering bridge. City retains layout, collision and gameplay seeds.
public sealed class AfterRain
{
    const string Path = "res://scripts/afterrain/";
    const float Cell = 96f;
    readonly Node3D district;
    readonly Dictionary<Vector2I, List<(Transform3D transform, Color color)>> batches = new();
    readonly List<Aabb> obstacles = new();
    readonly List<Transform3D> covers = new();

    // Project each upward face onto a half-metre grid, including sloped roofs.
    ImageTexture BakeRoof()
    {
        const int n = 2048;
        var heights = new System.Half[n * n];
        System.Array.Fill(heights, (System.Half)(-48f));
        int Texel(float value) => Mathf.Clamp(Mathf.CeilToInt(value * 2 + n / 2 - .5f), 0, n);
        void Stamp(Transform3D pose)
        {
            for (int axis = 0; axis < 3; ++axis)
            {
                var u = pose.Basis[(axis + 1) % 3];
                var v = pose.Basis[(axis + 2) % 3];
                var det = u.X * v.Z - u.Z * v.X;
                if (Mathf.Abs(det) < .06f) continue;
                var k = pose.Basis[axis];
                var p = pose.Origin + k * (.5f * Mathf.Sign(k.Y));
                var span = (u.Abs() + v.Abs()) * .5f;
                int x0 = Texel(p.X - span.X), z0 = Texel(p.Z - span.Z);
                int x1 = Texel(p.X + span.X), z1 = Texel(p.Z + span.Z);
                for (int j = z0; j < z1; ++j)
                for (int i = x0; i < x1; ++i)
                {
                    float x = (i + .5f - n/2) * .5f - p.X, z = (j + .5f - n/2) * .5f - p.Z;
                    float a = (x*v.Z - z*v.X) / det, b = (z*u.X - x*u.Z) / det;
                    if (Mathf.Abs(a) > .50001f || Mathf.Abs(b) > .50001f) continue;
                    var y = p.Y + a*u.Y + b*v.Y;
                    if (y > (float)heights[j*n+i]) heights[j*n+i] = (System.Half)y;
                }
            }
        }
        foreach (var parts in batches.Values)
        foreach (var part in parts) Stamp(part.transform);
        foreach (var roof in covers) Stamp(roof);
        var data = System.Runtime.InteropServices.MemoryMarshal.AsBytes(new System.Span<System.Half>(heights)).ToArray();
        using var field = Image.CreateFromData(n, n, false, Image.Format.Rh, data);
        return ImageTexture.CreateFromImage(field);
    }
    readonly RainWrecks wrecks = new();
    readonly StreetWorks streetWorks = new();
    internal readonly RainFacade Trim = new();
    internal void Clutter(Transform3D pose, Vector3 size, StreetWorks.Kind kind)
        => streetWorks.Add(kind,pose,size);
    internal void Prop(Transform3D pose, Vector3 size, StreetWorks.Kind kind)
    {
        var bounds = pose.ScaledLocal(size);
        covers.Add(bounds);
        obstacles.Add(bounds * new Aabb(-Vector3.One * .5f, Vector3.One));
        streetWorks.Add(kind, pose.TranslatedLocal(Vector3.Down * size.Y * .5f), size);
    }
    readonly ShaderMaterial limit = new() { Shader = GD.Load<Shader>(Path + "boundary.gdshader") };
    public readonly RainFoliage Plants = new();
    public readonly ShaderMaterial Street;
    readonly bool urban = City.Map == 0;

    internal static void BindSurface(ShaderMaterial material, string surface)
    {
        material.SetShaderParameter(surface + "_normal", GD.Load<Texture2D>(Path + surface + "_normal.png"));
        material.SetShaderParameter(surface + "_orm", GD.Load<Texture2D>(Path + surface + "_orm.png"));
    }

    internal static void BindStone(ShaderMaterial material)
    {
        BindSurface(material, "cast");
        BindSurface(material, "alloy");
        material.SetShaderParameter("mortar_detail", GD.Load<Texture2D>(Path + "mortar_detail.png"));
        material.SetShaderParameter("mill_detail", GD.Load<Texture2D>(Path + "mill_detail.png"));
    }

    internal static void BindRelief(ShaderMaterial material)
    {
        material.SetShaderParameter("cast_relief", GD.Load<Texture2D>(Path + "cast_relief.png"));
        if (!Detailed || System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--no-rain-parallax") >= 0)
            material.SetShaderParameter("relief_scale", 0f);
    }

    static readonly bool Legacy = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--rain-legacy") >= 0;
    internal static bool Detailed => !Legacy;
    internal static bool Industrial => City.Map == 2 && !Legacy;
    static readonly BoxMesh RolledPanel = new() { Size = Vector3.One, SubdivideWidth = 2, SubdivideHeight = 2, SubdivideDepth = 2 };
    static readonly SphereMesh Shell = new() { Radius = 1, Height = 2, RadialSegments = 32, Rings = 16 };

    internal static ShaderMaterial Enamel(Color paint, bool panel, bool lift = false)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(Path + "armour.gdshader") };
        BindSurface(material, "alloy");
        material.SetShaderParameter("paint", paint);
        material.SetShaderParameter("panel", panel);
        material.SetShaderParameter("lift", lift);
        material.SetShaderParameter("finish_type", paint.IsEqualApprox(new Color(.87f,.85f,.97f)) ? 1 :
            paint.IsEqualApprox(new Color(.96f,.84f,.76f)) ? 2 : paint.IsEqualApprox(new Color(.13f,.14f,.19f)) ? 3 : 0);
        return material;
    }

    internal static void FinishModel(Node3D model, Loadout parts, bool garage = false, int? pilot = null)
    {
        int style = pilot ?? PorcelainPilot.Current;
        if (!garage && Legacy && !ResourceLoader.Exists(PorcelainPilot.ModelPath(style))) return;
        var skin = Enamel(Colors.White, false);
        skin.SetShaderParameter("contoured", true);
        bool porcelain = Mantle.Fit(model, parts, skin, style, out var toon);
        BayModules.Fit(model, parts, skin, porcelain);
        skin.SetShaderParameter("pilot_style", Mathf.Clamp(style,0,2));
        var finishes = new Dictionary<(Color, bool), ShaderMaterial>();
        foreach (var child in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (toon != null && child is MeshInstance3D panelMesh && panelMesh.MaterialOverride == skin)
            {
                panelMesh.MaterialOverride = toon.Body;
                continue;
            }
            if (child is not MeshInstance3D { MaterialOverride: StandardMaterial3D paint } piece ||
                paint.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded ||
                paint.Transparency != BaseMaterial3D.TransparencyEnum.Disabled) continue;
            var key = (paint.AlbedoColor, piece.Mesh is BoxMesh);
            if (!finishes.TryGetValue(key, out var finish))
                finishes[key] = finish = toon?.Paint(key.Item1) ?? Enamel(key.Item1, key.Item2);
            piece.MaterialOverride = finish;
            if (piece.Mesh is BoxMesh panel && panel.Size == Vector3.One) piece.Mesh = RolledPanel;
            if (piece.Mesh is SphereMesh { Radius: 1, Height: 2 }) piece.Mesh = Shell;
        }
        var district = Lighting(model.GetParent()?.GetParent());
        if (district != null)
        {
            var surfaces = new Godot.Collections.Array<ShaderMaterial>(finishes.Values) { toon?.Body ?? skin };
            district.Call("bind_actor", model, surfaces);
        }
    }


    internal static Node Lighting(Node root) =>
        root?.GetNodeOrNull<Node>("AfterRain") ?? root?.GetNodeOrNull<Node>("Foundry");

    public AfterRain(Node3D root)
    {
        string region = City.Map switch { 1 => "canopy", 2 => "smelter", 3 => "fleet", _ => "ruins" };
        string shader = urban ? "street" : Industrial ? "foundry" : "regional";
        Street = new ShaderMaterial { Shader = GD.Load<Shader>(Path + shader + ".gdshader") };
        if (urban)
        {
            BindSurface(Street, "cast");
            BindSurface(Street, "bitumen");
            BindSurface(Street, "road");
            BindSurface(Street, "wall");
            BindRelief(Street);
            Street.SetShaderParameter("mortar_detail", GD.Load<Texture2D>(Path + "mortar_detail.png"));
            Street.SetShaderParameter("gravel_detail", GD.Load<Texture2D>(Path + "gravel_detail.png"));
            Street.SetShaderParameter("bitumen_relief", GD.Load<Texture2D>(Path + "bitumen_relief.png"));
            Street.SetShaderParameter("asphalt", GD.Load<Texture2D>(Path + "road.png"));
            Street.SetShaderParameter("stone", GD.Load<Texture2D>(Path + "wall.png"));
        }
        else
        {
            BindStone(Street);
            Street.SetShaderParameter("rust", GD.Load<Texture2D>(Path + "patina.png"));
            Street.SetShaderParameter("cement", GD.Load<Texture2D>(Path + "wall.png"));
            if (!Industrial)
            {
                Street.SetShaderParameter("fleet", City.Map == 3);
                Street.SetShaderParameter("gravel_detail", GD.Load<Texture2D>(Path + "gravel_detail.png"));
                BindSurface(Street, "bark");
                BindRelief(Street);
            }
        }
        district = (Node3D)GD.Load<GDScript>(Path + (Industrial ? "foundry.gd" : "lighting.gd")).New().AsGodotObject();
        district.Name = Industrial ? "Foundry" : "AfterRain";
        district.Call("select_region", region);
        root.AddChild(district);
    }

    public void Solid(Transform3D pose, Vector3 size, Color color, bool fractured = false)
    {
        var at = pose.Origin;
        var tile = new Vector2I(Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell));
        if (!batches.TryGetValue(tile, out var parts)) batches[tile] = parts = new();
        parts.Add((new Transform3D(pose.Basis * Basis.FromScale(size), at), color));
        if (at.Y + size.Y * .5f > .1f && at.Y - size.Y * .5f < 4f)
            obstacles.Add(pose * new Aabb(-size / 2, size));
        if (urban && !fractured && size.Y >= 6.5f && size.Y < 60 && size.X >= 10 && size.Z >= 10 && at.Y > 0 && pose.Basis == Basis.Identity)
        {
            // Spill from the parapet, keeping the middle of each playable roof clear.
            float side = Mathf.Sin(at.X + at.Z * 3) < 0 ? -1 : 1;
            float fall = Mathf.Min(9.5f, size.Y * .74f);
            var roof = at + Vector3.Up * (size.Y * .5f);
            var offset = new Vector3(size.X * .5f + .36f, 0, size.Z * .27f);
            Plants.Ivy(roof + offset * side - Vector3.Up * (fall * .5f - .15f), new Vector3(.14f, fall, 4.3f));
            Plants.Ivy(roof - offset * side - Vector3.Up * (fall * .5f - .15f), new Vector3(.14f, fall, 3.6f));
            if (size.Y < 9 || Mathf.Cos(at.Z + at.X * 7) > .55f)
            {
                Plants.Tree(roof + (offset - Vector3.Right * 1.2f) * side, size.Y < 9 ? .91f : .74f);
                var spill = new Vector3(-size.X * .29f * side, 0, (size.Z * .5f + .34f) * side);
                Plants.Ivy(roof + spill - Vector3.Up * (fall * .5f), new Vector3(5.6f, fall, .14f));
                if (size.Y < 9 && size.X > 20 && size.Z > 20)
                {
                    // A windblown sapling and a shorter curtain round the corner.
                    var edge = roof + new Vector3(size.X * .5f, 0, size.Z * .5f) * side;
                    Plants.Tree(edge - new Vector3(2.43f, 0, 1.16f) * side, .56f);
                    Plants.Ivy(edge + new Vector3(.3f, 0, -2.26f) * side - Vector3.Up * (fall * .41f),
                        new Vector3(.14f, fall * .89f, 4.61f));
                    Plants.Ivy(edge + new Vector3(-2.5f, 0, .33f) * side - Vector3.Up * (fall * .31f),
                        new Vector3(5.1f, fall * .73f, .14f));
                }
            }
        }
    }

    readonly List<(Transform3D pose, Color tint)> stones = new();
    internal void Boulder(Transform3D pose, Vector3 size, Color color)
    {
        var scaled=pose.ScaledLocal(size);
        stones.Add((scaled,color));
        covers.Add(scaled);
        Plants.Contacts.Add(new Vector4(pose.Origin.X,pose.Origin.Z,size.X*.47f,size.Z*.47f));
        Plants.Contacts.Add(new Vector4(pose.Basis.X.X,pose.Basis.X.Z,.73f,.94f));
    }

    readonly List<(Transform3D pose, Color tint)> envelopes = new(), rigging = new();
    internal void Airframe(Transform3D pose, Vector3 size, Color color, bool cable)
    {
        if (!cable && size.Z > size.X)
        {
            pose = pose.RotatedLocal(Vector3.Up,Mathf.Pi*.5f);
            size = new Vector3(size.Z,size.Y,size.X);
        }
        (cable ? rigging : envelopes).Add((pose.ScaledLocal(size),color));
    }

    void EmitRegionalMeshes()
    {
        void Batch(List<(Transform3D pose,Color tint)> parts, Mesh primitive, ShaderMaterial finish)
        {
            if (parts.Count==0) return;
            var mm = new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                Mesh=primitive, UseColors=true, InstanceCount=parts.Count };
            for (int i=0;i<parts.Count;i++)
            {
                mm.SetInstanceTransform(i, parts[i].pose);
                mm.SetInstanceColor(i, parts[i].tint);
            }
            district.AddChild(new MultiMeshInstance3D { Multimesh=mm, MaterialOverride=finish });
        }
        if (stones.Count>0)
        {
            var stone=new ShaderMaterial { Shader=GD.Load<Shader>(Path+"outcrop.gdshader") };
            BindSurface(stone,"cast");
            stone.SetShaderParameter("grit",GD.Load<Texture2D>(Path+"gravel_detail.png"));
            district.Call("bind_field",stone);
            Batch(stones,new SphereMesh { Radius=.5f, Height=1, RadialSegments=22, Rings=13 },stone);
        }
        if (envelopes.Count==0) return;
        var silk = new ShaderMaterial { Shader=GD.Load<Shader>(Path+"envelope.gdshader") };
        district.Call("bind_weather",silk);
        Batch(envelopes,new SphereMesh { Radius=.5f, Height=1f, RadialSegments=48, Rings=24 },silk);
        Batch(rigging,new CylinderMesh { TopRadius=.5f, BottomRadius=.5f, Height=1f, RadialSegments=8, Rings=1 },Street);
    }

    public void Vehicle(Transform3D pose, Vector3 size, Color paint, bool bus)
    {
        covers.Add(new Transform3D(pose.Basis * Basis.FromScale(size), pose.Origin));
        obstacles.Add(pose * new Aabb(-size / 2, size));
        wrecks.Car(pose.Translated(Vector3.Down * (bus ? 1.4f : .48f)), paint, bus);
    }

    public void Perimeter(Vector3 at, Vector3 size)
    {
        // Keep the full collider readable to pilots without obscuring the skyline.
        bool alongX = size.X > size.Z;
        var wall = new QuadMesh { Size = new Vector2(alongX ? size.X : size.Z, size.Y) };
        district.AddChild(new MeshInstance3D
        {
            Mesh = wall, MaterialOverride = limit,
            Position = at - new Vector3(at.X, 0, at.Z).Normalized() * 3.02f,
            Rotation = new Vector3(0, alongX ? 0 : Mathf.Pi / 2, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled
        });
        at.Y = 1.35f;
        size.Y = 2.7f;
        Solid(new Transform3D(Basis.Identity, at), size, new Color("625e58"));
        Vector3 along = size.X > size.Z ? Vector3.Right : Vector3.Back;
        for (int i = -20; i <= 20; i++)
        {
            var p = at + along * (i * 24) + Vector3.Up * 2;
            Solid(new Transform3D(Basis.Identity, p), new Vector3(3, 4 + i % 3, 3), new Color("595762"));
        }
    }

    // Fit the actual concourse mesh into a clear part of the 12 m avenue.
    // Leave all four lift positions and the central walking lane unobstructed.
    void Approach(Vector3 start, float yaw, float distance)
    {
        var rotation = new Basis(Vector3.Up, yaw);
        var origin = new Transform3D(rotation, new Vector3(start.X, 0, start.Z));
        RainVerge.Emit(district, origin);
        if (Detailed)
        {
            foreach (var axis in new[] { origin, origin.RotatedLocal(Vector3.Up, Mathf.Pi*.5f) })
                for (int j = -1; j <= 1; j+=2)
                {
                    streetWorks.Add(StreetWorks.Kind.Drain, axis.TranslatedLocal(new(j*4.24f,0,j*7.33f)));
                    streetWorks.Add(StreetWorks.Kind.Drain, axis.TranslatedLocal(new(j*4.34f,0,-j*19.4f)));
                    streetWorks.Add(StreetWorks.Kind.Debris, axis.TranslatedLocal(new(j*3.36f,0,j*5.12f)).RotatedLocal(Vector3.Up,j*1.54f));
                }
        }
        for (int i = 0; i < 8; i++)
        {
            var pose = origin.TranslatedLocal(new Vector3(-.85f, 0, -distance - i * 1.7f));
            // Check each solid part. A low roadside obstruction under the open
            // span is fine if there is clear passage between the columns.
            bool Hit(Vector3 center, Vector3 size)
            {
                var bounds = pose * new Aabb(center - size / 2, size);
                return obstacles.Exists(other => other.Intersects(bounds));
            }
            if (Hit(new(1, 3.2f, 1), new(10.61f, .8f, 7.4f)) ||
                Hit(new(-2.35f, 1.69f, -1.25f), new(.83f, 3, .9f)) ||
                Hit(new(4.5f, 1.69f, -.9f), new(.83f, 3, .9f)) ||
                Hit(new(3.52f, .43f, .05f), new(2.6f, .65f, 1.54f)) ||
                Hit(new(.85f, 1.5f, 1.56f), new(2.6f, 2.56f, 6.4f))) continue;
            district.Call("concourse", pose);
            covers.Add(pose * new Transform3D(Basis.FromScale(new Vector3(10.6f, .38f, 5.84f)), new Vector3(1, 3.35f, 1.76f)));
            covers.Add(pose * new Transform3D(Basis.FromScale(new Vector3(9.8f, .38f, 1.12f)), new Vector3(1, 3.19f, -1.7f)));
            break;
        }

        void Plant(float x, float d, float scale, bool crossStreet = false)
        {
            var verge = origin * (crossStreet ? new Vector3(-d, .09f, x) : new Vector3(x, .09f, -d));
            Plants.Grass(verge, (rotation * (crossStreet ? new Vector3(5.7f, .18f, 1.45f) : new Vector3(1.45f, .18f, 5.7f))).Abs());
            if (scale == 0) return;
            var trunkSpace = new Aabb(verge + new Vector3(-.4f, .18f, -.4f), new Vector3(.8f, 4, .8f));
            if (!obstacles.Exists(other => other.Intersects(trunkSpace)))
                Plants.Tree(verge - Vector3.Up * .09f, scale);
        }
        for (int i = 0; i < 14; i++)
        {
            var d = 12f + i * 3.85f;
            if (d > 33 && d < 42) continue;
            Plant(i % 2 == 0 ? -5.08f : 5.08f, d, i == 0 || i % 4 == 3 ? 0 : .74f + i % 3 * .16f);
        }
        Plant(-4.86f, -12.7f, 1.13f);
        Plant(5.15f, -17.3f, .68f);
        Plant(-5.11f, -21.1f, .75f);
        Plant(4.8f, -28.4f, 1.05f);
        Plant(5.0f, -48.7f, .85f);
        if (Detailed)
        {
            // Fill the transverse avenue without placing trees on the lift or in the centre lane.
            RainVerge.Emit(district, origin.RotatedLocal(Vector3.Up, Mathf.Pi * .5f));
            for (int i = 0; i < 12; i++)
            {
                float distanceAlongRoad = 8.8f + i * 4.37f;
                if (distanceAlongRoad > 33 && distanceAlongRoad < 43) continue;
                Plant(-4.75f, distanceAlongRoad, i % 3 == 2 ? 0 : 1.15f + (i % 4) * .17f, true);
                Plant(4.96f, distanceAlongRoad + 1.12f, i % 3 == 1 ? 1.36f : 0, true);
            }
        }
    }

    public void Emit(Vector3[] spawns, RainFacade facades)
    {
        if (district.Call("wants_field").AsBool())
        {
            var bounds = new List<Vector3>();
            var colors = new List<Color>();
            var box = new Aabb(-Vector3.One * .5f, Vector3.One);
            foreach (var parts in batches.Values)
            foreach (var part in parts)
            {
                var volume = part.transform * box;
                if (volume.End.Y < 1 || volume.Size.Y < 1 || volume.Size.X < 1 || volume.Size.Z < 1) continue;
                bounds.Add(volume.Position);
                bounds.Add(volume.End);
                colors.Add(part.color);
            }
            district.Call("seed_field", bounds.ToArray(), colors.ToArray(), Street);
        }
        // Local batches let the renderer cull separate blocks for each GI cascade.
        var unit = new BoxMesh { Size = Vector3.One };
        foreach (var (tile, parts) in batches)
        {
            var center = new Vector3((tile.X + .5f) * Cell, 0, (tile.Y + .5f) * Cell);
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = unit,
                UseColors = true, UseCustomData = urban && WindowSashes.Transmission, InstanceCount = parts.Count
            };
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                mm.SetInstanceTransform(i, part.transform.Translated(-center));
                mm.SetInstanceColor(i, part.color);
                if (mm.UseCustomData && facades != null && facades.IsCore(part.transform.Origin))
                    mm.SetInstanceCustomData(i,new Color(1,0,0,0));
            }
            var batch = new MultiMeshInstance3D
            {
                Position = center, Multimesh = mm, MaterialOverride = Street,
                GIMode = GeometryInstance3D.GIModeEnum.Static
            };
            batch.SetMeta("map_batch", true);
            district.AddChild(batch);
        }
        if (urban)
        {
            Approach(spawns[0], Mathf.Pi, 8.6f);
            Approach(spawns[1], 0, 8.6f);
            Approach(spawns[2], -Mathf.Pi / 2, 13.3f);
            facades.Emit(district);
        }
        else if (Industrial) district.Call("build",spawns,Street);
        else EmitRegionalMeshes();
        Trim.EmitTrim(district,Street);
        streetWorks.Emit(district,Street,Plants.Contacts);
        if (City.Map == 1) Plants.ForestFloor(spawns);
        Plants.Emit(district);
        if (urban)
        {
            wrecks.Emit(district);
            RainSkyline.Emit(district);
        }
        if (Detailed && district.Call("wants_weather").AsBool())
            district.Call("start_weather", BakeRoof(), Street);
    }
}
