using Godot;
using System;

// 사트바: 지평선 너머 거대한 십자가에 못 박힌 하얀 거인(그레이박스). 팔을 벌리고 고개를 떨군 채 천천히 숨 쉰다.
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
        g.Scale = Vector3.One * 1.35f;   // 십자가 높이 약 1.75km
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
        var tint = City.Map == 1 ? new Color(.7f, .76f, .71f) : City.Map == 3 ? new Color(.76f, .79f, .86f) : new Color(.78f, .77f, .75f);   // 하늘빛이 살짝 섞인 흰 살결
        skin = new StandardMaterial3D { AlbedoColor = tint, Roughness = 1, DisableFog = true, RimEnabled = true, Rim = .35f, RimTint = .5f };
        var wood = new StandardMaterial3D { AlbedoColor = City.Map == 3 ? new Color(.3f, .3f, .36f) : new Color(.26f, .24f, .23f), Roughness = 1, DisableFog = true };
        var iron = new StandardMaterial3D { AlbedoColor = new Color(.12f, .11f, .11f), Roughness = .6f, Metallic = .6f, DisableFog = true };
        // 앞이 -Z. 등 뒤에 거대한 십자가. 팔을 벌린 채 손과 발이 못 박혀 매달려 있다
        Box(new Vector3(0, 720, 80), new Vector3(170, 1440, 100), wood);                    // 세로 기둥
        Box(new Vector3(0, 940, 80), new Vector3(1560, 130, 100), wood);                     // 가로 들보
        Box(new Vector3(0, 40, 70), new Vector3(260, 80, 200), wood);                      // 밑받침
        var hip = new Vector3(0, 430, 0); var chest = new Vector3(0, 760, -10);
        foreach (int sx in new[] { -1, 1 })
        {
            var sh = new Vector3(sx * 190, 820, -5); var el = new Vector3(sx * 380, 880, -15); var hand = new Vector3(sx * 560, 935, -20);
            Limb(this, sh, el, 62); Limb(this, el, hand, 52); Ball(this, hand, new Vector3(60, 70, 40));
            Spike(hand, iron);                                                              // 손바닥 못
            var knee = new Vector3(sx * 70, 250, -40); var foot = new Vector3(sx * 30, 70, -5);
            Limb(this, hip + new Vector3(sx * 85, 0, 0), knee, 85); Limb(this, knee, foot, 65); Ball(this, foot + new Vector3(0, -15, -30), new Vector3(55, 40, 90));
        }
        Spike(new Vector3(0, 65, -40), iron);                                               // 겹친 두 발을 꿰뚫는 못
        Ball(this, hip, new Vector3(170, 120, 120));
        upper = new Node3D(); AddChild(upper); upper.Position = hip;
        Vector3 U(Vector3 v) => v - hip;
        Limb(upper, U(hip + Vector3.Up * 60), U(chest), 140);                               // 몸통(숨 쉴 때 부푼다)
        Ball(upper, U(new Vector3(0, 810, -5)), new Vector3(220, 70, 100));                 // 어깨선
        heart = new StandardMaterial3D { AlbedoColor = new Color(1, .85f, .75f), EmissionEnabled = true, Emission = new Color(1, .7f, .55f), EmissionEnergyMultiplier = .6f, DisableFog = true };
        Ball(upper, U(new Vector3(0, 690, -140)), new Vector3(35, 35, 15), heart);           // 가슴 안쪽의 따뜻한 빛: 숨에 맞춰 밝아진다
        Limb(upper, U(new Vector3(0, 830, -10)), U(new Vector3(0, 880, -50)), 60);           // 목
        head = new Node3D(); upper.AddChild(head); head.Position = U(new Vector3(0, 900, -60));
        Ball(head, new Vector3(0, 30, -20), new Vector3(110, 125, 110));
        Ball(head, new Vector3(0, 70, 25), new Vector3(125, 105, 120));                       // 뒤로 흘러내리는 머리 덩어리
        var eyeM = new StandardMaterial3D { AlbedoColor = new Color(.25f, .26f, .32f), Roughness = 1, DisableFog = true };
        for (int i = 0; i < 2; i++) eyes[i] = Ball(head, new Vector3((i * 2 - 1) * 40, 40, -125), new Vector3(18, 10, 8), eyeM);
    }
    void Box(Vector3 at, Vector3 size, StandardMaterial3D m)
    {
        var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(mi); mi.Position = at;
    }
    void Spike(Vector3 at, StandardMaterial3D m)
    {   // 앞에서 박아 넣은 굵은 쇠말뚝: 머리가 앞으로 튀어나와 있다
        var mi = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 10, BottomRadius = 22, Height = 200 }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(mi); mi.Position = at + new Vector3(0, 0, -10); mi.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        var cap = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 38, BottomRadius = 38, Height = 16 }, MaterialOverride = m }; AddChild(cap); cap.Position = at + new Vector3(0, 0, -110); cap.Rotation = mi.Rotation;
    }

    public override void _Process(double delta)
    {
        if (upper == null) return;
        t += (float)delta;
        float br = Mathf.Sin(t * Mathf.Tau / 9);                                                 // 9초에 한 번 숨
        upper.Rotation = new Vector3(-.03f * br, 0, .008f * Mathf.Sin(t * .07f));
        upper.Scale = new Vector3(1 + .015f * br, 1 + .006f * br, 1 + .03f * br);
        head.Rotation = new Vector3(-.5f + .05f * br, .1f * Mathf.Sin(t * .05f), .28f + .05f * Mathf.Sin(t * .083f));   // 고개를 떨군 채 숨에 따라 들썩인다
        heart.EmissionEnergyMultiplier = .5f + .35f * (br * .5f + .5f);
        float bl = (t % 13) < .35f ? .1f : 1;                                                    // 이따금 천천히 눈을 감았다 뜬다
        foreach (var e in eyes) e.Scale = new Vector3(18, 10 * bl, 8);
    }
}
