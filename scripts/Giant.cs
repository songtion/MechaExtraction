using Godot;
using System;

// 사트바: 지평선 너머에 앉아 있는 하얀 거인(그레이박스). 무릎을 끌어안고 고개를 기울인 채 천천히 숨 쉰다.
// 매끈한 둥근 덩어리만으로 만든다(갑옷·뿔 없음). 안개를 무시해 먼 거리에서도 실루엣이 보인다. 지하 공장에서는 보이지 않는다
public partial class Giant : Node3D
{
    Node3D upper, head; MeshInstance3D[] eyes = new MeshInstance3D[2]; StandardMaterial3D heart; float t;
    StandardMaterial3D skin;

    public static void Make(Node3D root)
    {
        if (City.Map == 2) return;
        var g = new Giant { Name = "Satva" }; root.AddChild(g);
        float dist = 1900, yaw = City.Map == 1 ? .6f : City.Map == 3 ? -2.2f : 2.4f;   // 맵마다 다른 방위
        g.Position = new Vector3(Mathf.Cos(yaw) * dist, City.Map == 3 ? -110 : -20, Mathf.Sin(yaw) * dist);   // 비공정: 구름바다에 허리까지 잠겨 있다
        g.LookAt(new Vector3(0, g.Position.Y, 0), Vector3.Up);
        g.Scale = Vector3.One * 1.5f;   // 앉은키 약 1.6km
        g.Build();
    }

    MeshInstance3D Ball(Node3D p, Vector3 at, Vector3 r, StandardMaterial3D m = null)
    {
        var mi = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 24, Rings = 12 }, MaterialOverride = m ?? skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        p.AddChild(mi); mi.Position = at; mi.Scale = r; return mi;
    }
    void Limb(Node3D p, Vector3 a, Vector3 b, float r)
    {
        var d = b - a; var mi = new MeshInstance3D { Mesh = new CapsuleMesh { Radius = r, Height = d.Length() + 2 * r, RadialSegments = 20, Rings = 6 }, MaterialOverride = skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        p.AddChild(mi); mi.Position = (a + b) / 2;
        var y = d.Normalized(); var x = y.Cross(Mathf.Abs(y.Z) < .9f ? Vector3.Back : Vector3.Right).Normalized(); mi.Basis = new Basis(x, y, x.Cross(y));
    }

    void Build()
    {
        var tint = City.Map == 1 ? new Color(.66f, .72f, .67f) : City.Map == 3 ? new Color(.72f, .75f, .82f) : new Color(.74f, .73f, .71f);   // 하늘빛이 살짝 섞인 흰 살결
        skin = new StandardMaterial3D { AlbedoColor = tint, Roughness = 1, DisableFog = true, RimEnabled = true, Rim = .35f, RimTint = .5f };
        // 앞이 -Z. 엉덩이를 땅에 붙이고 무릎을 세워 앉는다
        var pelvis = new Vector3(0, 150, 80);
        Ball(this, pelvis, new Vector3(190, 150, 170));
        foreach (int s in new[] { -1, 1 })
        {
            var hip = new Vector3(s * 120, 150, 40); var knee = new Vector3(s * 150, 470, -300); var foot = new Vector3(s * 170, 60, -470);
            Limb(this, hip, knee, 95); Limb(this, knee, foot, 75); Ball(this, knee, new Vector3(100, 100, 100));
            Ball(this, foot + new Vector3(0, -20, -60), new Vector3(70, 50, 130));
        }
        upper = new Node3D(); AddChild(upper); upper.Position = pelvis;
        Vector3 U(Vector3 v) => v - pelvis;
        Limb(upper, U(new Vector3(0, 220, 70)), U(new Vector3(0, 560, -20)), 150);           // 몸통
        Ball(upper, U(new Vector3(0, 590, -30)), new Vector3(230, 90, 120));                   // 어깨 둔덕
        heart = new StandardMaterial3D { AlbedoColor = new Color(1, .85f, .75f), EmissionEnabled = true, Emission = new Color(1, .7f, .55f), EmissionEnergyMultiplier = .6f, DisableFog = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        Ball(upper, U(new Vector3(0, 470, -150)), new Vector3(40, 40, 20), heart);            // 가슴 안쪽의 따뜻한 빛: 숨에 맞춰 밝아진다
        foreach (int s in new[] { -1, 1 })
        {   // 두 팔로 무릎을 느슨하게 감싼다
            var sh = new Vector3(s * 220, 580, -30); var el = new Vector3(s * 270, 380, -230); var hand = new Vector3(s * 70, 470, -430);
            Limb(upper, U(sh), U(el), 70); Limb(upper, U(el), U(hand), 58); Ball(upper, U(hand), new Vector3(70, 55, 80));
        }
        Limb(upper, U(new Vector3(0, 600, -40)), U(new Vector3(0, 690, -150)), 70);           // 목
        head = new Node3D(); upper.AddChild(head); head.Position = U(new Vector3(0, 720, -190));
        Ball(head, new Vector3(0, 40, 0), new Vector3(125, 140, 125));
        Ball(head, new Vector3(0, 110, 30), new Vector3(140, 110, 135));                       // 뒤로 흘러내리는 머리 덩어리
        var eyeM = new StandardMaterial3D { AlbedoColor = new Color(.25f, .26f, .32f), Roughness = 1, DisableFog = true };
        for (int s = 0; s < 2; s++) eyes[s] = Ball(head, new Vector3((s * 2 - 1) * 45, 55, -112), new Vector3(20, 12, 8), eyeM);
        head.Rotation = new Vector3(.25f, 0, .32f);                                             // 무릎 쪽으로 고개를 갸웃
    }

    public override void _Process(double delta)
    {
        if (upper == null) return;
        t += (float)delta;
        float br = Mathf.Sin(t * Mathf.Tau / 9);                                                 // 9초에 한 번 숨
        upper.Rotation = new Vector3(-.05f + .025f * br, 0, .01f * Mathf.Sin(t * .07f));
        upper.Scale = new Vector3(1 + .012f * br, 1 + .008f * br, 1 + .015f * br);
        head.Rotation = new Vector3(.25f + .04f * Mathf.Sin(t * .11f), .08f * Mathf.Sin(t * .05f), .32f + .05f * Mathf.Sin(t * .083f));
        heart.EmissionEnergyMultiplier = .5f + .35f * (br * .5f + .5f);
        float bl = (t % 13) < .35f ? .1f : 1;                                                    // 이따금 천천히 눈을 감았다 뜬다
        foreach (var e in eyes) e.Scale = new Vector3(20, 12 * bl, 8);
    }
}
