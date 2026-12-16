using Godot;
using System.Collections.Generic;
using System.Text.Json;

// Per-instance materials. The root carries the common light axes even when
// individual shells are moved to different gameplay pivots.
internal partial class PorcelainMaterials : Node3D
{
    const string Path = "res://scripts/porcelain/";
    static readonly Dictionary<string, Texture2D> inkMaps = new();
    readonly List<ShaderMaterial> shells = new();
    readonly Dictionary<Vector3, ShaderMaterial> hair = new();
    readonly Dictionary<Material, ShaderMaterial> faces = new();
    ShaderMaterial hairTemplate, faceOutline;
    public ShaderMaterial Body { get; private set; }

    static ShaderMaterial Pass(string name) => new() { Shader = GD.Load<Shader>(Path + name + ".gdshader") };

    // PNGs may arrive with Godot's 2D defaults. Build the Viewer's mip chain once
    // per drawing, without modifying the package or the user's import settings.
    static Texture2D Drawing(string file)
    {
        if (inkMaps.TryGetValue(file, out var texture)) return texture;
        texture = GD.Load<Texture2D>(file);
        using var image = texture.GetImage();
        if (image != null && !image.HasMipmaps() && !image.IsCompressed() && image.GenerateMipmaps() == Error.Ok)
            texture = ImageTexture.CreateFromImage(image);
        return inkMaps[file] = texture;
    }
    static Vector3 Rgb(string hex)
    {
        var c = new Color(hex);
        return new(c.R, c.G, c.B);
    }

    static ShaderMaterial Outline(int kind, float width)
    {
        var mat = Pass("outline");
        mat.SetShaderParameter("surface_kind", kind);
        mat.SetShaderParameter("width", width);
        return mat;
    }

    // Viewer.sculptHair landmarks and display palettes are absent from the GLB.
    static (string Base, string Shade, string Light, Vector4 Glint, int Eye) Profile(string id) => id switch
    {
        "vega" => ("c3ede8", "76afb5", "f6fffc", new(43,9,10,2.45f),194),
        "akane" => ("f6f1ed", "c5b8b5", "fffdfb", new(91,11,1,1.1f),190),
        "nox" => ("e8e3e9", "b2a4bf", "fefaff", new(99,11,-9,.8f),195),
        "mimo" => ("d6eafa", "87b3de", "ffffff", new(113,8,-21,2.9f),193),
        "rook" => ("f4eeeb", "bfb2ae", "fffdfb", new(56,11,-16,1.7f),183),
        "coco" => ("feb46e", "d77138", "ffd094", new(65,10,3,3.2f),187),
        "lumi" => ("f2e6f0", "c7b3ce", "fffbfe", new(88,11,9,.3f),195),
        _ => ("000000", "000000", "000000", new(88,11,9,.3f),195)
    };

    public static PorcelainMaterials LoadFor(Node3D parent, string folder, bool gameplay)
    {
        string file = folder + "Shaders/material.json";
        if (!FileAccess.FileExists(file)) return null;
        try
        {
            using var json = JsonDocument.Parse(FileAccess.GetFileAsString(file));
            using var fit = JsonDocument.Parse(FileAccess.GetFileAsString(folder + "fit.json"));
            var m = json.RootElement;
            var id = m.GetProperty("id").GetString();
            if (m.GetProperty("schema").GetInt32() != 1 || fit.RootElement.GetProperty("id").GetString() != id ||
                m.GetProperty("textures").GetProperty("drawing").GetProperty("file").GetString() != "hair-ink.png")
                throw new JsonException("Unsupported PORCELAIN package");
            var drawing = folder + "Shaders/hair-ink.png";
            if (!ResourceLoader.Exists(drawing)) throw new JsonException("Import " + drawing);
            var profile = Profile(id);
            var g = profile.Glint;
            var orbit = fit.RootElement.GetProperty("orbit")[1].GetSingle();
            var glint = new Vector4(orbit + (g.X-profile.Eye)*1.915f, g.Y*1.915f, g.Z*1.915f, g.W);
            var pigment = Rgb(m.GetProperty("hairInk").GetString());
            var dark = Rgb(m.GetProperty("darkInk").GetString());
            var effects = new Vector2(.0092f*m.GetProperty("gloss").GetSingle(), .0024f*m.GetProperty("rim").GetSingle());
            var outline = Outline(1,.92f);
            outline.SetShaderParameter("ink", pigment);
            outline.SetShaderParameter("dark_ink", dark);
            var template = Pass("hair");
            template.NextPass = outline;
            template.SetShaderParameter("body", Rgb(profile.Base));
            template.SetShaderParameter("shade", Rgb(profile.Shade));
            template.SetShaderParameter("spark", Rgb(profile.Light));
            template.SetShaderParameter("drawing", Drawing(drawing));
            template.SetShaderParameter("glint", glint);
            template.SetShaderParameter("pigment", pigment);
            template.SetShaderParameter("dark_ink", dark);
            template.SetShaderParameter("effects", effects);
            template.SetShaderParameter("filmic_scene", gameplay);
            var result = new PorcelainMaterials
            {
                Name = "PorcelainMaterials", Body = Pass("body"), hairTemplate = template,
                faceOutline = Outline(2,.85f), Rotation = new(0, gameplay ? Mathf.Pi : 0, 0)
            };
            result.Body.NextPass = Outline(0,1.0f);
            result.Body.SetShaderParameter("filmic_scene", gameplay);
            result.shells.Add(result.Body);
            result.SetNotifyTransform(true);
            parent.AddChild(result);
            return result;
        }
        catch (System.Exception e) when (e is JsonException or KeyNotFoundException or System.InvalidOperationException
            or System.FormatException or System.IndexOutOfRangeException)
        {
            GD.PushWarning($"PORCELAIN 재질을 읽을 수 없습니다. {file} {e.Message}");
            return null;
        }
    }

    public override void _Notification(int what)
    {
        if (what != NotificationTransformChanged || !IsInsideTree()) return;
        var axes = GlobalBasis.Orthonormalized();
        foreach (var mat in shells) mat.SetShaderParameter("actor_axes", axes);
    }

    public ShaderMaterial Paint(Color color)
    {
        var mat = (ShaderMaterial)Body.Duplicate();
        mat.SetShaderParameter("paint", new Vector3(color.R, color.G, color.B));
        shells.Add(mat);
        return mat;
    }

    ShaderMaterial Hair(string name)
    {
        Vector3 response = name.Contains("Under") || name.Contains("EarFeather") || name.Contains("Nape") || name.Contains("Mantle")
            ? new(.40f,.32f,.934f)
            : name.Contains("Pony") || name.Contains("Twin") || name.Contains("Bun") || name.Contains("Knot")
                ? new(.60f,.78f,.966f) : new(1,.88f,1);
        if (hair.TryGetValue(response, out var mat)) return mat;
        mat = (ShaderMaterial)hairTemplate.Duplicate();
        mat.SetShaderParameter("response_scale", response);
        return hair[response] = mat;
    }

    public ShaderMaterial Surface(MeshInstance3D mesh, StandardMaterial3D source)
    {
        switch (source.ResourceName)
        {
            case "Porcelain": return Body;
            case "HairColor": return Hair(mesh.Name);
            case "Face": case "Skin": case "Ear":
                if (faces.TryGetValue(source, out var mat)) return mat;
                mat = Pass("face");
                mat.SetShaderParameter("filmic_scene", Body.GetShaderParameter("filmic_scene"));
                mat.NextPass = faceOutline;
                mat.SetShaderParameter("ear", source.ResourceName == "Ear");
                if (source.AlbedoTexture != null)
                {
                    mat.SetShaderParameter("painted", true);
                    mat.SetShaderParameter("portrait", source.AlbedoTexture);
                }
                return faces[source] = mat;
            default: return null;
        }
    }
}
