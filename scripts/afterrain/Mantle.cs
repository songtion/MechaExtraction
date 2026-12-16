using Godot;
using System.Collections.Generic;

// A shell is lofted from horizontal cross sections specified in millimetres.
// Bake all rigid layers sharing one pivot into a single indexed surface.
// Keeps every animation anchor, equipment socket and gameplay collider intact.
internal sealed class Mantle
{
    readonly record struct Ring(float Y, float W, float D, float X = 0, float Z = 0);
    readonly List<Vector3> points = new(), normals = new();
    readonly List<Vector2> uv = new(), metric = new();
    readonly List<float> tangents = new();
    readonly List<Color> colors = new();
    readonly List<int> indices = new();
    readonly Node3D model;
    readonly ShaderMaterial skin;
    readonly Loadout loadout;
    readonly bool articulated;
    static Color Finish(string hex, float type = 1) => new(new Color(hex).SrgbToLinear(), type);
    static readonly Color Ivory = Finish("dbd8ca"), Edge = Finish("eee8d6"), Gunmetal = Finish("3c4048",.8f),
        Charcoal = Finish("21252e"), Seal = Finish("1c1b23",.5f), Gold = Finish("c19351",.8f),
        Lens = Finish("18303a",.7f), Ice = Finish("74f8ef",0), Amber = Finish("ffa143",0),
        Pearl = Finish("dfdbe0",.25f), Ash = Finish("a4a2ae",.25f);

    Mantle(Node3D root, Loadout parts, ShaderMaterial surface)
    {
        model = root;
        skin = surface;
        loadout = parts;
        articulated = root.HasNode("Slot3/Waist");
    }

    Color Paint(int slot) => new(loadout.D[slot].Col.SrgbToLinear().Lerp(Charcoal, .18f), 1);
    static float Power(float f, float exponent) => Mathf.Sign(f) * Mathf.Pow(Mathf.Abs(f), exponent);
    void Loft(Color finish, float power, params Ring[] rows)
    {
        int sides = finish.A == .4f ? 48 : power > .82f ? 16 : 12;
        int stride = sides + 1, first = points.Count;
        float rise = rows[^1].Y - rows[0].Y;
        float girth = 0;
        foreach (var row in rows) girth += Mathf.Pi * (row.W + row.D) / rows.Length;
        var metres = new Vector2(girth, rise) * .001f;
        for (int i = 0; i < rows.Length; ++i)
        {
            var row = rows[i];
            for (int j = 0; j <= sides; ++j)
            {
                float u = (float)j / sides;
                // Place the texture seam on the inner/front face.
                float a = Mathf.Tau * (j % sides) / sides + Mathf.Pi;
                float x = Power(Mathf.Sin(a), power), z = Power(Mathf.Cos(a), power);
                Vector3 P(Ring r) => new(r.X + r.W * x, r.Y, r.Z + r.D * z);
                Vector3 tangent = new Vector3(row.W * Power(Mathf.Cos(a),2-power), 0,
                    -row.D * Power(Mathf.Sin(a),2-power)).Normalized();
                var here = P(row);
                Vector3 normal;
                if (i == 0 || i == rows.Length - 1)
                    normal = i == 0 ? Vector3.Down : Vector3.Up;
                else
                {
                    var across = (here - P(rows[i-1])).Normalized() + (P(rows[i+1]) - here).Normalized();
                    normal = tangent.Cross(across).Normalized();
                }
                points.Add(here * .001f);
                normals.Add(normal);
                tangents.Add(tangent.X); tangents.Add(0); tangents.Add(tangent.Z); tangents.Add(1);
                uv.Add(new Vector2(u, (row.Y - rows[0].Y) / rise));
                metric.Add(metres);
                colors.Add(finish);
                if (j == sides || i == rows.Length - 1) continue;
                int k = first + i * stride + j;
                indices.Add(k); indices.Add(k + stride); indices.Add(k + 1);
                indices.Add(k + 1); indices.Add(k + stride); indices.Add(k + stride + 1);
            }
        }
        int top = first + (rows.Length - 1) * stride;
        for (int j = 1; j < sides - 1; ++j)
        {
            indices.Add(first); indices.Add(first+j); indices.Add(first+j+1);
            indices.Add(top); indices.Add(top+j+1); indices.Add(top+j);
        }
    }

    void Band(Color c, float x, float y, float z, float w, float h, float d, float tilt=0, float sweep=0, float power=.48f)
    {
        float lip = Mathf.Min(.19f * h, Mathf.Min(w,d)*.24f);
        Loft(c, power, new(y-h, w*.87f,d*.86f,x-tilt,z-sweep),
            new(y-h+lip,w,d,x-tilt,z-sweep),new(y+h-lip,w,d,x+tilt,z+sweep),
            new(y+h,w*.87f,d*.86f,x+tilt,z+sweep));
    }

    void Mount(string path, bool replace = true)
    {
        var anchor = model.GetNode<Node3D>(path);
        if (replace)
            foreach (var item in anchor.GetChildren())
                if (item is MeshInstance3D mesh && mesh.Name != "Flame") mesh.Free();
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Tangent] = tangents.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = metric.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var shell = new ArrayMesh();
        shell.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        anchor.AddChild(new MeshInstance3D { Name = "Mantle", Mesh = shell, MaterialOverride = skin });
        points.Clear(); normals.Clear(); tangents.Clear(); uv.Clear(); metric.Clear(); colors.Clear(); indices.Clear();
    }

    void TorsoAndHead()
    {
        // Padded collar, laminated rear cowl and continuous dark faceplate.
        Band(Seal,0,1310,0,56,50,51,power:1);
        Loft(Seal,.84f,new(826,100,72),new(874,136,90),new(995,93,71),new(1140,124,85),new(1240,148,87),new(1290,76,52));
        for(int i=0;i<4;i++) Band(Gunmetal,0,948+i*34,0,107-i*2,12,77,power:.72f);
        // The bay's belt rotates with the pelvis, independently of the ribcage.
        if (articulated) Mount("Upper/Body");
        Band(Charcoal,0,919,2,144,27,94);
        Band(Gold,0,932,2,144,4,95);
        foreach(int s in new[]{-1,1})
        {
            Loft(Charcoal,.52f, new(700,27,17,s*124,136),new(724,54,23,s*100,128),
                new(852,69,33,s*73,103),new(894,55,28,s*71,88));
            Band(Ivory,88*s,803,139,41,75,14,-s*18,-18);
            Band(Gold,89*s,786,155,5,54,4,-s*12,-13);
            Band(Gunmetal,63*s,828,-96,55,77,22,-17*s,15);
        }
        Mount(articulated ? "Slot3/Waist" : "Upper/Body");
        Loft(Finish("f9cdb2",.4f),.93f,new(4,21,28,0,-53),new(14,43,48,0,-41),new(31,66,69,0,-30),
            new(59,86,89,0,-17),new(80,97,96,0,-13),new(111,104,103,0,-6),
            new(143,105,106,0,-6),new(176,101,102),new(213,71,83),new(226,36,41));
        for(int j=-5;j<=5;j++)
        {
            float x=j*19, z=x*x*.0044f;
            float tip=j switch { -5=>3,-4=>58,-3=>105,-2=>123,-1=>131,0=>94,1=>114,2=>129,3=>121,4=>29,_=>64 };
            float arc=j switch { -5=>-5,-4=>-18,-3=>-28,-2=>-21,-1=>-36,0=>-9,1=>-5,2=>-9,3=>-11,4=>-3,_=>7 };
            Loft(j%3==2?Ash:Pearl,.92f,new(tip,.7f,.7f,x+arc,z-126+Mathf.Abs(arc)*.29f),
                new(Mathf.Lerp(tip,156,.43f),9,5,x+arc*.7f+8,z-127),
                new(156,16,9,x+arc*.39f+5,z-118), new(183,21,17,x,z-112),
                new(222,26,18,x*.81f-6,z-94),new(253,18,13,x*.45f-12,z*.4f-53),new(267,7,7,x*.23f-14,-15));
        }
        Loft(Pearl,.92f,new(27,55,39,0,68),new(68,113,77,0,52),new(173,129,112,0,28),
            new(219,110,116,0,12),new(253,72,84,0,12),new(267,15,19,0,8));
        // Swept tapered locks, with distinct roots and an uneven lower hairline.
        for(int j=-8;j<=8;j++)
        {
            float a=j*.21f;
            float x=Mathf.Sin(a), z=Mathf.Cos(a);
            Loft((j+9)%3==0?Ash:Pearl,.92f,
                new(5+23*Mathf.Cos(j*1.52f),1,1,x*96-28,z*95+27),
                new(44,21,14,x*115-16,z*107+26),new(99,27,16,x*122-7,z*121+20),
                new(176,29,19,x*118+9,z*122+15),new(234,22,21,x*86+11,z*88+9),new(264,8,9,x*41+5,z*31+14));
        }
        Mount("Upper/Body/Head");
    }

    void Headgear()
    {
        Band(Paint(0),0,184,-1,133,20,138,power:.76f);
        Band(Gold,0,170,1,134,4,140,power:.74f);
        Band(Lens,0,189,-136,27,17,11);
        Band(Amber,0,190,-148,12,5,2);
        foreach(int s in new[]{-1,1})
        {
            Band(Charcoal,s*130,127,0,24,loadout.D[0].Id==9?97:66,59,4*s,-10);
            Band(Edge,s*146,126,0,14,46,40,4*s,-13);
            Band(Ice,s*134,135,53,9,14,5,0,-3);
            Loft(Gold,.47f,new(174,12,12,s*71,-81),new(218,16,13,s*100,-48),
                new(282,9,11,s*142,24),new(342,2,2,s*169,78));
        }
        Mount("Upper/Slot0/P");
    }

    void Core()
    {
        float size = loadout.D[1].Id switch { 10=>1.22f, 11=>.86f, _=>1 };
        Loft(Paint(1),.59f,new(1054,75,66),new(1081,97*size,98),new(1193,153*size,128,0,-8),
            new(1231,157*size,113),new(1263,128,98),new(1279,89,76));
        Band(Seal,0,1281,0,104,23,87);
        Band(Gold,0,1298,0,97,5,85);
        Band(Charcoal,0,1181,-132,39,44,12);
        Band(Ice,0,1180,-145,14,27,4);
        foreach (int s in new[]{-1,1})
        {
            Loft(Ivory,.54f,new(1130,11,12,s*36,-126),new(1172,43,21,s*72,-121),
                new(1225,52,33,s*90,-100),new(1259,37,22,s*101,-76));
            Band(Gold,s*88,1210,-146,33,5,4,s*5,1);
        }
        Mount("Upper/Slot1");
    }

    void Pack()
    {
        Band(Charcoal,0,1167,172,121,153,85);
        Band(Gunmetal,0,1193,245,84,115,21);
        Band(Seal,0,1200,265,65,91,6);
        for(int i=0;i<7;i++) Band(i==5?Gold:Gunmetal,0,1132+22*i,276,61,7,13,0,-6);
        foreach(int s in new[]{-1,1})
        {
            Band(Ivory,94*s,1174,238,22,113,44,s*9,-7);
            Band(Gold,95*s,1130,281,14,13,5);
            Band(Ice,105*s,1242,276,4,31,4);
        }
        Mount("Upper/Slot4");
        Band(Paint(10),0,1045,208,89,44,70);
        Band(Seal,0,1048,275,72,22,10);
        for(int j=-2;j<3;j++) Band(Ice,j*22,1048,285,7,8,4);
        Mount("Upper/Slot10");
    }

    void Side(int s)
    {
        string side = s>0 ? "R" : "L";
        Band(Gold,0,0,8,36,29,44,power:.85f);
        for (int j=0;j<6;j++)
        {
            float dx=(j-2.5f)*13, end=-390+Mathf.Sin(j*5)*59;
            Loft(j%3==0?Ash:Pearl,.91f,new(end,1,1,s*(dx+63),165+j*11),
                new(-307,13,16,s*(dx+103),130+j*9),new(-242,22,18,s*(dx+82),102+j*8),
                new(-135,24,20,s*(dx+43),83+j*6),new(-61,20,21,s*(dx+31),73),
                new(0,14,15,s*dx*.63f,32),new(18,9,11,s*dx*.33f,12));
        }
        Mount("Upper/Body/Head/Tail"+side);

        float arm = loadout.D[2].Id switch { 12=>1.22f, 13=>.84f, _=>1 };
        Band(Seal,s*20,-140,0,42,117,45,power:1);
        Band(Gold,s*20,-145,0,46,9,48,power:1);
        Loft(Paint(2),.57f,new(-114,46,67,84*s),new(-82,85*arm,97,72*s),new(-16,101*arm,114,52*s),
            new(49,88*arm,108,42*s),new(76,55,87,23*s));
        Band(Ivory,s*59,34,0,87*arm,35,119,-s*27,0);
        Band(Gold,s*75,-15,108,55,6,6);
        Band(Seal,s*84,-49,98,46,19,8);
        for(int i=-1;i<=1;i++) Band(Gunmetal,s*(84+i*22),-49,108,5,14,4,5*s);
        Mount("Upper/Arm"+side+"/Slot2");
        Band(Seal,0,-122,0,47,153,46,power:1);
        Loft(Paint(2),.59f,new(-232,38,45),new(-207,51*arm,55),new(-79,71*arm,77,9*s,6),
            new(-20,65*arm,75,7*s),new(3,54,59));
        Band(Gold,0,-201,0,54*arm,8,59);
        Band(Ivory,s*13,-48,18,64*arm,27,66,-s*9,10);
        Band(Seal,0,-263,0,43,44,48,power:.74f);
        Mount("Upper/Arm"+side+"/E/Slot2");

        Loft(Seal,.91f,new(-389,51,53),new(-301,59,64),new(-164,76,76),new(-75,85,88),new(10,70,65));
        Band(Gunmetal,0,-146,0,79,15,80,power:1);
        Band(Gold,0,-166,0,78,5,79,power:1);
        Loft(Paint(3),.5f,new(-212,11,50,s*97),new(-173,28,78,s*94),new(-72,45,106,s*76),
            new(8,31,102,s*67),new(26,22,76,s*65));
        Band(Ivory,s*101,-57,80,21,66,25,-s*10,7);
        Mount("Slot3/Leg"+side);
        bool standard = loadout.D[3].Id is not (14 or 15 or 16 or 29);
        Band(Gunmetal,0,0,0,66,65,65,power:1);
        Band(Gold,s*62,0,0,12,34,33);
        Band(Charcoal,s*72,0,0,8,24,25);
        if (standard)
        {
            Band(Paint(3),0,0,-63,73,79,42,0,-14);
            Band(Seal,0,-201,0,53,180,63,power:.8f);
            Loft(Ivory,.63f,new(-357,41,51,0,-5),new(-328,52,65,0,-7),
                new(-181,81,86,0,8),new(-94,82,95,0,14),new(-49,68,67,0,9));
            Band(Paint(3),0,-188,-72,34,122,17,0,-12);
            Band(Charcoal,0,-149,92,51,92,34,0,19);
            for(int j=0;j<4;j++) Band(Gunmetal,0,-162+j*21,126+j*4,35,6,9);
            Band(Amber,0,-201,117,26,6,6);
            Band(Gold,0,-335,0,54,9,67);
            Band(Charcoal,0,-385,0,63,27,76);
            if (articulated) Mount("Slot3/Leg"+side+"/Knee");
            Band(Seal,0,-446,-38,77,14,146);
            Loft(Paint(3),.54f,new(-435,71,143,0,-39),new(-414,77,134,0,-39),
                new(-373,61,82,0,-12),new(-351,51,69));
            Band(Gunmetal,0,-412,90,49,32,23);
        }
        Mount("Slot3/Leg"+side+"/Knee"+(articulated && standard ? "/Boot" : ""),standard);

    }

    // The imported arms are narrower than the original frame. Give upgraded
    // outer plates a solid mounting surface across the gap to the forearm.
    void ArmMounts(int s)
    {
        string arm = s > 0 ? "Upper/ArmR" : "Upper/ArmL";
        Loft(Paint(2),.62f,new(-92,49,69,48*s),new(-54,78,92,59*s),
            new(12,87,108,53*s),new(48,67,84,45*s),new(64,41,63,33*s));
        Band(Gold,55*s,29,0,78,5,96);
        Mount(arm+"/Slot2",false);
        Loft(Charcoal,.74f,new(-194,42,50),new(-163,51,62),new(-72,58,73),new(-46,42,55));
        Band(Paint(2),0,-129,-61,43,62,15);
        Mount(arm+"/E/Slot2",false);
    }

    void Wing(int s)
    {
        string side = s>0 ? "R" : "L";
        float tip = loadout.D[4].Id==17 ? 545 : 470;
        float x=112*s;
        Band(Gunmetal,65*s,0,52,86,44,57);
        Loft(Charcoal,.43f,new(-191,41,45,x,130),new(-128,63,88,x,110),new(73,57,114,x,96),
            new(tip-65,26,80,x+30*s,67),new(tip,6,23,x+55*s,50));
        Loft(Paint(4),.48f,new(-123,24,56,x,138),new(-42,71,109,x,112),new(105,61,137,x,87),
            new(tip-83,36,89,x+29*s,81),new(tip+4,9,34,x+54*s,68));
        Loft(Ivory,.44f,new(12,6,17,x+52*s,166),new(107,27,73,x+53*s,145),
            new(tip-61,18,76,x+56*s,103),new(tip+7,5,26,x+59*s,78));
        Band(Seal,x,189,212,28,145,14,13*s,-25);
        Band(Ice,x,199,226,7,114,6,11*s,-19);
        for(int i=0;i<4;i++) Band(i==3?Gold:Gunmetal,x,-63+23*i,224,36,7,13,0,-5);
        Band(Gold,x,-122,119,59,12,84);
        Band(Gunmetal,x,-169,119,51,36,70);
        Band(Ice,x,-192,181,26,9,11);
        Mount("Upper/Slot4/Wing"+side);
    }

    internal static bool Fit(Node3D root, Loadout parts, ShaderMaterial surface, int pilot, out PorcelainMaterials materials)
    {
        var suit = new Mantle(root, parts, surface);
        suit.Pack();
        suit.Headgear();
        suit.Wing(-1);
        suit.Wing(1);
        if (PorcelainPilot.Fit(root, parts, pilot, out materials))
        {
            if (parts.D[2].Id != 2)
            {
                suit.ArmMounts(-1);
                suit.ArmMounts(1);
            }
            return true;
        }
        suit.TorsoAndHead();
        suit.Core();
        suit.Side(-1);
        suit.Side(1);
        return false;
    }
}
