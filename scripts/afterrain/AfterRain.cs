using Godot;
using System.Collections.Generic;

// Map 0 only. The procedural layout and the collision groups still belong to City.
public sealed class AfterRain
{
    const string Path = "res://scripts/afterrain/";
    const float Cell = 96f;
    readonly Node3D district;
    readonly Dictionary<Vector2I, List<(Transform3D transform, Color color)>> batches = new();
    readonly List<Aabb> obstacles = new();
    readonly RainWrecks wrecks = new();
    readonly ShaderMaterial limit = new() { Shader = GD.Load<Shader>(Path + "boundary.gdshader") };
    public readonly RainFoliage Plants = new();
    public readonly ShaderMaterial Street = new() { Shader = GD.Load<Shader>(Path + "street.gdshader") };

    internal static void BindSurface(ShaderMaterial material, string surface)
    {
        material.SetShaderParameter(surface + "_normal", GD.Load<Texture2D>(Path + surface + "_normal.png"));
        material.SetShaderParameter(surface + "_orm", GD.Load<Texture2D>(Path + surface + "_orm.png"));
    }

    internal static void BindStone(ShaderMaterial material)
    {
        BindSurface(material, "cast");
        BindSurface(material, "alloy");
    }

    public AfterRain(Node3D root)
    {
        BindSurface(Street, "cast");
        BindSurface(Street, "bitumen");
        Street.SetShaderParameter("asphalt", GD.Load<Texture2D>(Path + "road.png"));
        Street.SetShaderParameter("stone", GD.Load<Texture2D>(Path + "wall.png"));
        district = (Node3D)GD.Load<GDScript>(Path + "lighting.gd").New().AsGodotObject();
        district.Name = "AfterRain";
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
        if (!fractured && size.Y >= 6.5f && size.Y < 60 && size.X >= 10 && size.Z >= 10 && at.Y > 0 && pose.Basis == Basis.Identity)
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

    public void Vehicle(Transform3D pose, Vector3 size, Color paint, bool bus)
    {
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
            break;
        }

        void Plant(float x, float d, float scale)
        {
            var verge = origin * new Vector3(x, .09f, -d);
            Plants.Grass(verge, (rotation * new Vector3(1.45f, .18f, 5.7f)).Abs());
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
    }

    public void Emit(Vector3[] spawns, RainFacade facades)
    {
        // Local batches let the renderer cull separate blocks for each GI cascade.
        var unit = new BoxMesh { Size = Vector3.One };
        foreach (var (tile, parts) in batches)
        {
            var center = new Vector3((tile.X + .5f) * Cell, 0, (tile.Y + .5f) * Cell);
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = unit,
                UseColors = true, InstanceCount = parts.Count
            };
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                mm.SetInstanceTransform(i, part.transform.Translated(-center));
                mm.SetInstanceColor(i, part.color);
            }
            district.AddChild(new MultiMeshInstance3D
            {
                Position = center, Multimesh = mm, MaterialOverride = Street,
                GIMode = GeometryInstance3D.GIModeEnum.Static
            });
        }
        Approach(spawns[0], Mathf.Pi, 8.6f);
        Approach(spawns[1], 0, 8.6f);
        Approach(spawns[2], -Mathf.Pi / 2, 13.3f);
        facades.Emit(district);
        Plants.Emit(district);
        wrecks.Emit(district);
        RainSkyline.Emit(district);
    }
}
