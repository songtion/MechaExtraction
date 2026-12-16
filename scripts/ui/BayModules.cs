using Godot;

// Rigid surfaces only. Preserve the gameplay markers, skeleton and FX nodes.
internal static class BayModules
{
    public static void Fit(Node3D rig, Loadout parts, ShaderMaterial enamel, bool porcelain)
    {
        void Attach(string path, ArrayMesh mesh, Vector3 offset, Basis orientation, bool replace = true)
        {
            var anchor = rig.GetNode<Node3D>(path);
            if (mesh == null) return;
            if (replace)
                foreach (var node in anchor.GetChildren())
                    if (node is MeshInstance3D visual && visual.Name != "Flame") visual.Free();
            anchor.AddChild(new MeshInstance3D
            {
                Name = "Display", Mesh = mesh, MaterialOverride = enamel,
                Transform = new Transform3D(orientation, offset)
            });
        }
        void Shell(int slot, string group, string path, int side = 1, bool replace = false)
            => Attach(path, EquipmentMesh.Get(parts.D[slot],group), Vector3.Zero,
                Basis.FromScale(new(side,1,1)), replace);

        static ArrayMesh Baked(string id) => GD.Load<ArrayMesh>("res://scripts/ui/items/"+id+".res");
        var front = new Basis(Vector3.Up, Mathf.Pi);
        Shell(0,"Crown","Upper/Slot0/P");
        if (!porcelain || parts.D[1].Id != 1) Shell(1,"Breastplate","Upper/Slot1");
        Shell(3,"Belt","Slot3",replace:true);
        if (parts.Tank) Shell(3,"Treads","Slot3/Treads",replace:true);

        foreach (int s in new[] { 1, -1 })
        {
            string side = s == 1 ? "R" : "L";
            string arm = "Upper/Arm"+side;
            if (!porcelain || parts.D[2].Id != 2)
            {
                Shell(2,"Pauldron",arm+"/Slot2",s);
                Shell(2,"Cuff",arm+"/E/Slot2",s);
            }
            string knee = "Slot3/Leg"+side+"/Knee";
            bool separate = parts.D[3].Id is 14 or 15 or 16 && rig.HasNode(knee+"/Boot");
            if (!porcelain || parts.D[3].Id != 3)
                Shell(3,separate ? "Calf" : "Shin",knee,s,parts.D[3].Id is 14 or 15 or 16 or 29);
            if (separate) Shell(3,"Boot",knee+"/Boot",s);
            if (parts.Quad) Shell(3,"Rear","Slot3/Rear"+side,s,true);
            Shell(4,"Wing","Upper/Slot4/Wing"+side,s);
            int hand = s == 1 ? 5 : 6;
            var socket = arm+"/E/Slot"+hand;
            var outward = new Basis(Vector3.Down, Vector3.Forward, Vector3.Right * s);
            switch (parts.D[hand].Wpn)
            {
                case Wpn.Rifle:
                    Attach(socket, Baked("burst"), new(.104f*s,-.402f,0), outward.Scaled(new(.195f,.228f,.162f)));
                    break;
                case Wpn.Blade:
                    Attach(socket, Baked("blade"), new(.103f*s,-.454f,0), outward.Scaled(new(.195f,.266f,.201f)));
                    break;
                default:
                    Attach(socket,EquipmentMesh.Get(parts.D[hand]),new(.113f*s,0,0),outward);
                    break;
            }

            int shoulder = hand + 2;
            string pod = "Upper/Slot" + shoulder;
            switch (parts.D[shoulder].Wpn)
            {
                case Wpn.None: break;
                case Wpn.Missile4:
                    Attach(pod, Baked("array"), new(s*.065f,.037f,0),front.Scaled(new(.083f,.083f,.105f)));
                    break;
                case Wpn.Shield:
                    Attach(pod, Baked("shield"), new(s*.105f,.004f,-.093f),
                        new Basis(Vector3.Up, s*Mathf.DegToRad(119)) * Basis.FromScale(new(.12f,.12f,.091f)));
                    break;
                default:
                    Attach(pod,EquipmentMesh.Get(parts.D[shoulder]),new(.088f*s,.055f,0),front);
                    break;
            }
        }
        Attach("Upper/Slot9",EquipmentMesh.Get(parts.D[9]),new(-.158f,1.487f,.005f),new Basis(Vector3.Up,-2.34f));
        Attach("Upper/Slot10",EquipmentMesh.Get(parts.D[10]),new(0,1.04f,.222f),Basis.Identity);
        if (parts.Expansion == 25)
            Attach("Upper/Slot11", Baked("pulse"), new(0,1.194f,-.154f),front.Scaled(new(.055f,.055f,.032f)));
        else
            Attach("Upper/Slot11",EquipmentMesh.Get(parts.D[11]),new(0,1.194f,-.158f),front);
    }
}
