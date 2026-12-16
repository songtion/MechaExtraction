using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Game-side loader. It only reads resources imported by Godot, including in exported builds.
[GlobalClass]
public partial class PorcelainCharacter : Node3D
{
    [Export] public string CharacterId { get; set; } = "";
    [Export] public bool UseCustom { get; set; }

    public Node3D Model { get; private set; }
    public Texture2D Portrait { get; private set; }

    // This editor imports COLOR_0 but leaves vertex_color_use_as_albedo off.
    // Override the instance surfaces so the GLB materials stay immutable.
    internal static void ApplyColors(IEnumerable<MeshInstance3D> pieces, PorcelainMaterials materials, bool outdoors = false)
    {
        var copies = new Dictionary<Material, StandardMaterial3D>();
        foreach (var piece in pieces)
        {
            if (piece.Mesh is not ArrayMesh mesh) continue;
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                if (piece.GetActiveMaterial(i) is not StandardMaterial3D source) continue;
                if (materials?.Surface(piece, source) is ShaderMaterial toon)
                {
                    piece.SetSurfaceOverrideMaterial(i, toon);
                    continue;
                }
                if (outdoors && source.ResourceName == "Face" && source.AlbedoTexture != null)
                {
                    var face = new ShaderMaterial { Shader = GD.Load<Shader>("res://scripts/porcelain_face.gdshader") };
                    face.SetShaderParameter("portrait", source.AlbedoTexture);
                    piece.SetSurfaceOverrideMaterial(i, face);
                    continue;
                }
                bool colored = (mesh.SurfaceGetFormat(i) & Mesh.ArrayFormat.FormatColor) != 0;
                if (!colored && source.ResourceName != "Face") continue;
                if (!copies.TryGetValue(source, out var material))
                {
                    material = (StandardMaterial3D)source.Duplicate();
                    material.VertexColorUseAsAlbedo = colored;
                    material.MetallicSpecular = .24f;
                    if (source.ResourceName == "Face")
                    {
                        material.EmissionEnabled = true;
                        material.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
                        material.EmissionTexture = source.AlbedoTexture;
                        material.Emission = Colors.White;
                        material.EmissionEnergyMultiplier = .12f;
                        material.DisableReceiveShadows = true;
                    }
                    copies.Add(source, material);
                }
                piece.SetSurfaceOverrideMaterial(i, material);
            }
        }
    }

    public override void _Ready()
    {
        if (!Regex.IsMatch(CharacterId, @"\A[a-z][a-z0-9_-]{1,39}\z"))
        {
            GD.PushError("PORCELAIN 캐릭터 ID를 확인하세요.");
            return;
        }

        var folder = UseCustom ? "Custom" : "Library";
        var path = $"res://Porcelain/{folder}/{CharacterId}/";
        var model = UseCustom && ResourceLoader.Exists(path + "Character.tscn")
            ? path + "Character.tscn" : path + "Character.glb";
        var scene = ResourceLoader.Exists(model) ? GD.Load<PackedScene>(model) : null;
        if (scene == null)
        {
            GD.PushError($"PORCELAIN 모델을 설치하고 임포트하세요. {model}");
            return;
        }

        var instance = scene.Instantiate();
        if (instance is not Node3D node)
        {
            instance.Free();
            GD.PushError($"PORCELAIN 모델 루트는 Node3D여야 합니다. {model}");
            return;
        }
        Model = node;
        if (model.EndsWith(".glb"))
            ApplyColors(Model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>(),
                PorcelainMaterials.LoadFor(Model, path, false));
        if (ResourceLoader.Exists(path + "portrait.png"))
            Portrait = GD.Load<Texture2D>(path + "portrait.png");
        AddChild(Model);
    }
}
