using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// PORCELAIN's body is a set of rigid parts in a +Z facing rest pose.
// Keep the imported head and its skinned hair together. Only move rigid meshes.
internal static class PorcelainPilot
{
    static readonly string[] Ids = { "lumi", "vega", "akane" };
    static readonly string[] Names = { "루미", "베가", "아카네" };
    static readonly string[] LegacyNames = { "세린", "레나", "유나" };
    static readonly string[] Moods = { "수줍음", "당당함", "장난기" };
    static readonly Basis Turn = new(Vector3.Up, Mathf.Pi);
    public static int Current => Mathf.Clamp(Main.S?.PilotStyle ?? 0, 0, Ids.Length - 1);
    public static int Count => Ids.Length;

    static string Folder(int pilot)
    {
        string custom = $"res://Porcelain/Custom/{Ids[pilot]}-mecha/";
        return ResourceLoader.Exists(custom + "Character.glb") ? custom : $"res://Porcelain/Library/{Ids[pilot]}/";
    }

    public static string ModelPath(int pilot) => Folder(Mathf.Clamp(pilot, 0, Count - 1)) + "Character.glb";

    public static string Label(int pilot)
    {
        var name = ResourceLoader.Exists(ModelPath(pilot)) ? Names[pilot] : LegacyNames[pilot];
        return $"{name}  ·  {Moods[pilot]}";
    }

    static readonly Dictionary<int, Texture2D> Portraits = new();
    public static Texture2D Portrait()
    {
        if (Portraits.TryGetValue(Current, out var texture)) return texture;
        var path = Folder(Current) + "portrait.png";
        return Portraits[Current] = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : Wing.Texture("pilot.png");
    }

    // Express a source joint in the local coordinate system of its game pivot.
    static Transform3D Bind(Vector3 source, Vector3 target, Vector3 scale, float roll = 0)
    {
        var basis = new Basis(Vector3.Back, roll) * Basis.FromScale(scale) * Turn;
        return new Transform3D(basis, target - basis * source);
    }

    static void Move(MeshInstance3D mesh, Node3D root, Node3D pivot, Transform3D binding)
    {
        var rest = mesh.Transform;
        for (var p = mesh.GetParent(); p != root; p = p.GetParent())
            rest = ((Node3D)p).Transform * rest;
        mesh.Owner = null;
        mesh.Reparent(pivot, false);
        mesh.Transform = binding * rest;
    }

    static void Clear(Node3D pivot)
    {
        foreach (var node in pivot.GetChildren())
            if (node is MeshInstance3D mesh) mesh.Free();
    }

    public static bool Fit(Node3D rig, Loadout parts, int pilot, out PorcelainMaterials materials)
    {
        materials = null;
        pilot = Mathf.Clamp(pilot, 0, Count - 1);
        var path = ModelPath(pilot);
        if (!ResourceLoader.Exists(path)) return false;
        var scene = GD.Load<PackedScene>(path);
        if (scene == null) return false;
        var root = scene.Instantiate<Node3D>();
        var meshes = root.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
        // Mesh numbers vary by pilot. Each side is ordered joint, segment, joint,
        // segment, joint, extremity. Only accept complete matching packages.
        MeshInstance3D[] Group(string prefix) => meshes.Where(m => m.Skin == null &&
            m.Name.ToString().StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(m => int.TryParse(m.Name.ToString().Split('_')[^1], out int n) ? n : int.MaxValue).ToArray();
        var arms = Group("Arms_");
        var legs = Group("Legs_");
        var torso = Group("Torso_");
        var back = Group("Back_");
        if (arms.Length != 12 || legs.Length != 12 || torso.Length != 2 || back.Length != 1 ||
            !meshes.Any(m => m.Name == "Face_Jaw_Neck"))
        {
            GD.PushWarning($"PORCELAIN 파츠 구성이 달라 기본 프레임을 사용합니다. {path}");
            root.Free();
            return false;
        }

        materials = PorcelainMaterials.LoadFor(rig, Folder(pilot), true);
        PorcelainCharacter.ApplyColors(meshes, materials, rig.GetParent() is Player or Avatar);
        var body = rig.GetNode<Node3D>("Upper/Body");
        var head = body.GetNode<Node3D>("Head");
        Clear(body);
        Clear(head);
        Clear(head.GetNode<Node3D>("TailR"));
        Clear(head.GetNode<Node3D>("TailL"));
        var core = rig.GetNode<Node3D>("Upper/Slot1");
        Clear(core);
        var trunk = Bind(new(0, .81f, 0), new(0, .84f, 0), new(1.28f, 1.27f, 1.18f));
        foreach (var mesh in torso) Move(mesh, root, core, trunk);
        Move(back[0], root, rig.GetNode<Node3D>("Upper/Slot4"), trunk);

        for (int i = 0; i < 12; i += 6)
        {
            int side = i == 0 ? -1 : 1;
            string suffix = side == 1 ? "R" : "L";
            var shoulder = rig.GetNode<Node3D>("Upper/Arm" + suffix);
            var arm = shoulder.GetNode<Node3D>("Slot2");
            var forearm = shoulder.GetNode<Node3D>("E/Slot2");
            Clear(arm);
            Clear(forearm);
            shoulder.Position = new(side * .137f, 1.24f, 0);
            // Rotate the splayed rest arms onto the existing elbow and wrist axes.
            var upper = Bind(new(-side * .092f, 1.122f, 0), Vector3.Zero, Vector3.One * 1.387f, -side * .176f);
            var lower = Bind(new(-side * .139f, .94f, 0), Vector3.Zero, Vector3.One * 1.17f, -side * .417f);
            for (int j = 0; j < 6; j++)
                Move(arms[i+j], root, j < 2 ? arm : forearm, j < 2 ? upper : lower);

            var hip = rig.GetNode<Node3D>("Slot3/Leg" + suffix);
            var knee = hip.GetNode<Node3D>("Knee");
            var boot = knee.GetNodeOrNull<Node3D>("Boot") ?? knee;
            Clear(hip);
            Clear(knee);
            var thigh = Bind(new(-side * .068f, .81f, 0), Vector3.Zero, new(1.24f, .38f / .323f, 1.16f));
            var shin = Bind(new(-side * .068f, .487f, 0), Vector3.Zero, new(1.2f, .371f / .35f, 1.15f));
            var foot = Bind(new(-side * .062f, .137f, 0), new(0, -.371f, 0), new(1.24f, .089f / .137f, 1.18f));
            for (int j = 0; j < 3; j++) Move(legs[i+j], root, j < 2 ? hip : knee, j < 2 ? thigh : shin);
            // Nonstandard lower legs use the equipment's articulated calf or chassis.
            if (parts.D[3].Id is 14 or 15 or 16 or 29)
            {
                for (int j = 3; j < 6; j++) legs[i+j].Free();
            }
            else
            {
                Move(legs[i+3], root, knee, shin);
                Move(legs[i+4], root, knee, shin);
                Move(legs[i+5], root, boot, foot);
            }
        }
        root.Name = "Porcelain_" + Ids[pilot];
        root.Transform = Bind(new(0, 1.18f, 0), Vector3.Zero, Vector3.One * 1.13f);
        head.AddChild(root);
        if (rig is MechRig mech &&
            root.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() is Skeleton3D skeleton)
            mech.Hair = new PorcelainHair(skeleton, head);
        return true;
    }
}

// Convert the existing bay follow-through and raid speed poses into FK rotations
// in the local rest axes of each hair chain. Keep roots and bangs on the scalp.
internal sealed class PorcelainHair
{
    readonly record struct Link(int Index, Quaternion Rest, Quaternion FromHead, Node3D Driver, float Weight);
    readonly List<Link> links = new();
    readonly Skeleton3D skeleton;

    public PorcelainHair(Skeleton3D skeleton, Node3D head)
    {
        this.skeleton = skeleton;
        var basis = Basis.Identity;
        for (var p = (Node3D)skeleton; p != head; p = p.GetParent<Node3D>())
            basis = p.Basis * basis;
        for (int i = 0; i < skeleton.GetBoneCount(); i++)
        {
            string name = skeleton.GetBoneName(i);
            if (!name.StartsWith("L_") && !name.StartsWith("R_")) continue;
            if (!name.EndsWith("_02") && !name.EndsWith("_03")) continue;
            var axes = basis * skeleton.GetBoneGlobalRest(i).Basis;
            var driver = head.GetNode<Node3D>(name.StartsWith("R_") ? "TailR" : "TailL");
            float weight = name.Contains("Cascade") || name.Contains("Pony") ? .30f : .11f;
            links.Add(new(i, skeleton.GetBonePoseRotation(i), axes.GetRotationQuaternion().Inverse(), driver, weight));
        }
    }

    public void Follow()
    {
        foreach (var link in links)
        {
            var delta = Quaternion.Identity.Slerp(link.Driver.Quaternion, link.Weight);
            skeleton.SetBonePoseRotation(link.Index, link.Rest * link.FromHead * delta * link.FromHead.Inverse());
        }
    }
}
