using Godot;
using System;
using System.Collections.Generic;

// ===== 캐릭터 모델 · 애니메이션 · 이펙트 =====
// 모델은 여전히 기본 도형이지만, 관절(어깨·팔꿈치·엉덩이·무릎·목·날개)을 나눠 두고 코드로 자세를 잡는다.
// 나중에 GPT로 만든 모델로 바꿀 때는 같은 이름의 관절에 메시만 갈아 끼우면 애니메이션이 그대로 돈다.

public struct Pose
{
    public Vector3 LocalVel;                 // 캐릭터 기준 속도(-Z가 앞)
    public bool Ground, Run, Crouch, Aim, Boost, Ascend, Downed, Stagger, Kit, Thrust, Firing;
    public bool AimR, AimL, FireR, FireL, SwingR, Roll;   // 어느 손이 총을 겨누고 쏘는지, 어느 손이 베는지(SwingR=오른손), 롤러 주행
    public float Swing;                      // 베기 진행도 0~1, 아니면 -1
    public int Combo; public float Pitch, Recoil;
}

public partial class MechRig : Node3D
{
    public MechAnim Anim;
    internal PorcelainHair Hair;
    public override void _Process(double delta) => Hair?.Follow();
}

public static class MechModel
{
    static readonly Color Skin = new(.96f, .84f, .76f), Suit = new(.13f, .14f, .19f), White = new(.93f, .94f, .96f), Joint = new(.3f, .31f, .36f), Hair = new(.87f, .85f, .97f), Eye = new(.15f, .55f, .7f);
    static readonly SphereMesh sph = new() { Radius = 1, Height = 2, RadialSegments = 16, Rings = 8 };
    static readonly CylinderMesh cone = new() { TopRadius = 0, BottomRadius = 1, Height = 1, RadialSegments = 8 };
    static readonly CylinderMesh cyl = new() { TopRadius = 1, BottomRadius = 1, Height = 1, RadialSegments = 12 };
    static MeshInstance3D Sph(Node p, Vector3 pos, Vector3 scale, Color c, bool glow = false) { var m = new MeshInstance3D { Mesh = sph, Position = pos, Scale = scale, MaterialOverride = M.Mat(c, glow) }; p.AddChild(m); return m; }
    static MeshInstance3D Cyl(Node p, Vector3 pos, Vector3 scale, Color c, Vector3 rotDeg) { var m = new MeshInstance3D { Mesh = cyl, Position = pos, Scale = scale, MaterialOverride = M.Mat(c), RotationDegrees = rotDeg }; p.AddChild(m); return m; }
    static Node3D Piv(Node p, string name, Vector3 pos) { var n = new Node3D { Name = name, Position = pos }; p.AddChild(n); return n; }
    static MeshInstance3D Rot(MeshInstance3D m, float x, float y, float z) { m.RotationDegrees = new Vector3(x, y, z); return m; }

    // 자리별로 묶는다: Slot0 머리 장비, Slot1 코어, Slot2 팔(어깨·아래팔 두 묶음), Slot3 다리, Slot4 부스터, Slot5 오른손 무기, Slot6 왼손 무기, Slot7 오른어깨 무기, Slot8 왼어깨 무기. Body는 맨몸.
    public static IEnumerable<Node3D> Groups(Node3D model) { foreach (var n in model.FindChildren("Slot*", "Node3D", true, false)) yield return (Node3D)n; yield return (Node3D)model.FindChild("Body", true, false); }
    public static Node3D SlotNode(Node3D model, int s) => (Node3D)model.FindChild("Slot" + s, true, false);

    public static Node3D Build(Node3D parent, Loadout l)
    {
        var r = new MechRig { Name = "Model" }; parent.AddChild(r);
        var upper = Piv(r, "Upper", Vector3.Zero);
        var g0 = Piv(upper, "Slot0", Vector3.Zero); var g1 = Piv(upper, "Slot1", Vector3.Zero); var g3 = Piv(r, "Slot3", Vector3.Zero); var g4 = Piv(upper, "Slot4", Vector3.Zero);
        var body = Piv(upper, "Body", Vector3.Zero);
        Color head = l.D[0].Col, core = l.D[1].Col, arm = l.D[2].Col, legs = l.D[3].Col, back = l.D[4].Col;
        int legId = l.D[3].Id; float lw = legId == 15 ? 1.3f : legId == 14 ? .88f : 1f;

        // ----- 다리: 엉덩이(.84) → 허벅지 → 무릎 → 정강이 장갑 → 발 -----
        foreach (int s in new[] { -1, 1 })
        {
            var hip = Piv(g3, s > 0 ? "LegR" : "LegL", new Vector3(s * .09f, .84f, 0));
            M.Box(hip, new Vector3(0, -.19f, 0), new Vector3(.1f, .34f, .1f), Skin);                                   // 허벅지(맨살)
            M.Box(hip, new Vector3(0, -.07f, 0), new Vector3(.118f, .07f, .118f), Suit);                               // 허벅지 밴드
            M.Box(hip, new Vector3(s * .075f, -.06f, 0), new Vector3(.04f, .2f, .15f), legs).RotationDegrees = new Vector3(0, 0, s * 8);   // 옆 스커트 장갑
            var knee = Piv(hip, "Knee", new Vector3(0, -.38f, 0));
            M.Box(knee, new Vector3(0, .01f, -.055f), new Vector3(.1f, .11f, .07f), legs);                              // 무릎 장갑
            if (legId == 14)
            {   // 역관절: 정강이가 뒤로 꺾이고, 뒤꿈치 관절에서 다시 앞으로 내려와 세 갈래 발톱으로 선다
                Rot(M.Box(knee, new Vector3(0, -.1f, .07f), new Vector3(.11f, .26f, .12f), White), 38, 0, 0);
                Cyl(knee, new Vector3(0, -.22f, .16f), new Vector3(.07f, .14f, .07f), Joint, new Vector3(0, 0, 90));            // 뒤꿈치 관절
                Rot(M.Box(knee, new Vector3(0, -.33f, .1f), new Vector3(.08f, .25f, .09f), legs), -28, 0, 0);
                Rot(M.Box(knee, new Vector3(0, -.3f, .16f), new Vector3(.06f, .14f, .05f), Joint), -28, 0, 0);                  // 뒤 추진기
                foreach (float x in new[] { -.045f, 0f, .045f }) Rot(M.Box(knee, new Vector3(x, -.44f, -.05f), new Vector3(.035f, .04f, .2f), legs), 0, x * -300, 0);   // 발톱
                M.Box(knee, new Vector3(0, -.44f, .1f), new Vector3(.035f, .04f, .09f), legs * .8f);                             // 뒷발톱
            }
            else if (legId == 29)
            {   // 탱크: 정강이 대신 다리 끝이 차체 속으로 들어간다(무한궤도는 아래에서 따로 단다)
                M.Box(knee, new Vector3(0, -.08f, 0), new Vector3(.12f, .16f, .14f), White);
            }
            else
            {
                M.Box(knee, new Vector3(0, -.2f, 0), new Vector3(.13f * lw, .32f, .15f * lw), White);                       // 정강이
                M.Box(knee, new Vector3(0, -.2f, -.078f * lw), new Vector3(.06f, .24f, .02f), legs);                        // 정강이 앞 색 띠
                M.Box(knee, new Vector3(0, -.15f, .085f * lw), new Vector3(.09f, .16f, .06f), Joint);                       // 종아리 추진기
                M.Box(knee, new Vector3(0, -.375f, .0f), new Vector3(.085f, .05f, .1f), Joint);                             // 발목
                M.Box(knee, new Vector3(0, -.42f, -.05f), new Vector3(.12f * lw, .08f, .27f), legs);                        // 발
                M.Box(knee, new Vector3(0, -.415f, .09f), new Vector3(.05f, .09f, .05f), Joint);                            // 굽
            }
            if (legId == 15)
            {   // 중장: 두꺼운 정강이 장갑, 무릎 방패, 넓은 발
                foreach (int k in new[] { -1, 1 }) M.Box(knee, new Vector3(k * .09f, -.2f, 0), new Vector3(.05f, .3f, .22f), legs * .85f);
                M.Box(knee, new Vector3(0, .0f, -.1f), new Vector3(.17f, .16f, .05f), legs);
                M.Box(knee, new Vector3(0, -.44f, -.04f), new Vector3(.22f, .05f, .34f), legs * .7f);
                M.Box(hip, new Vector3(0, -.2f, -.07f), new Vector3(.14f, .22f, .04f), legs);                                // 허벅지 앞판
            }
            if (legId == 16)
            {   // 롤러 레그: 발바닥에 바퀴 두 개와 바퀴 덮개
                foreach (float z in new[] { -.14f, .07f }) Cyl(knee, new Vector3(0, -.47f, z), new Vector3(.05f, .07f, .05f), new Color(.12f, .12f, .14f), new Vector3(0, 0, 90));
                M.Box(knee, new Vector3(0, -.44f, -.03f), new Vector3(.14f, .03f, .32f), legs * .7f);
                M.Box(knee, new Vector3(s * .075f, -.3f, 0), new Vector3(.03f, .12f, .14f), new Color(1, .85f, .3f), true);
            }
        }
        if (legId == 29)
        {   // 탱크: 엉덩이 아래 차체와 양쪽 무한궤도(걸음 동작 없이 미끄러진다)
            var tr = Piv(g3, "Treads", Vector3.Zero);
            M.Box(tr, new Vector3(0, .36f, 0), new Vector3(.34f, .2f, .46f), legs * .8f);                                      // 차체
            M.Box(tr, new Vector3(0, .48f, -.05f), new Vector3(.26f, .06f, .3f), legs);
            foreach (int s in new[] { -1, 1 })
            {
                M.Box(tr, new Vector3(s * .25f, .17f, 0), new Vector3(.16f, .3f, .72f), new Color(.14f, .14f, .15f));          // 궤도
                M.Box(tr, new Vector3(s * .25f, .34f, 0), new Vector3(.18f, .05f, .66f), legs);                               // 궤도 덮개
                M.Box(tr, new Vector3(s * .34f, .2f, 0), new Vector3(.02f, .12f, .5f), legs * .7f);
                foreach (float z in new[] { -.26f, -.09f, .09f, .26f }) Cyl(tr, new Vector3(s * .25f, .14f, z), new Vector3(.09f, .17f, .09f), Joint, new Vector3(0, 0, 90));
            }
        }
        if (legId == 30)
        {   // 4족 레그: 엉덩이 뒤로 다리 한 쌍을 더 단다
            foreach (int s in new[] { -1, 1 })
            {
                var rh = Piv(g3, s > 0 ? "RearR" : "RearL", new Vector3(s * .14f, .8f, .22f));
                Rot(M.Box(rh, new Vector3(s * .05f, -.12f, .12f), new Vector3(.09f, .3f, .1f), legs), 40, 0, 0);
                Rot(M.Box(rh, new Vector3(s * .08f, -.48f, .26f), new Vector3(.08f, .52f, .09f), White), -12, 0, 0);
                M.Box(rh, new Vector3(s * .08f, -.75f, .2f), new Vector3(.11f, .06f, .2f), legs);
            }
            M.Box(g3, new Vector3(0, .82f, .15f), new Vector3(.26f, .1f, .2f), legs * .8f);
        }
        // ----- 몸(수트) -----
        M.Box(body, new Vector3(0, .9f, 0), new Vector3(.22f, .12f, .15f), Suit);
        M.Box(body, new Vector3(0, 1.02f, 0), new Vector3(.165f, .14f, .12f), Suit);
        M.Box(body, new Vector3(0, 1.17f, 0), new Vector3(.22f, .2f, .145f), Suit);
        M.Box(body, new Vector3(0, 1.3f, 0), new Vector3(.06f, .07f, .06f), Skin);
        foreach (int s in new[] { -1, 1 }) Rot(M.Box(body, new Vector3(s * .06f, .83f, -.085f), new Vector3(.095f, .17f, .025f), White), 12, 0, 0);   // 앞 스커트
        Rot(M.Box(body, new Vector3(0, .83f, .09f), new Vector3(.21f, .18f, .025f), White), -14, 0, 0);                                           // 뒤 스커트
        // 머리: 큰 얼굴, 앞머리, 옆머리, 양갈래
        var hb = Piv(body, "Head", new Vector3(0, 1.33f, 0));
        Sph(hb, new Vector3(0, .12f, 0), new Vector3(.118f, .125f, .118f), Skin);
        Sph(hb, new Vector3(0, .14f, .018f), new Vector3(.132f, .13f, .132f), Hair);
        M.Box(hb, new Vector3(0, .2f, -.095f), new Vector3(.22f, .06f, .05f), Hair);
        foreach (int s in new[] { -1, 1 })
        {
            M.Box(hb, new Vector3(s * .118f, .07f, -.03f), new Vector3(.035f, .2f, .06f), Hair);
            M.Box(hb, new Vector3(s * .048f, .115f, -.112f), new Vector3(.036f, .046f, .012f), Eye);
            M.Box(hb, new Vector3(s * .04f, .128f, -.118f), new Vector3(.012f, .014f, .006f), Colors.White, true);
            var tail = Piv(hb, s > 0 ? "TailR" : "TailL", new Vector3(s * .135f, .19f, .05f));
            Rot(M.Box(tail, new Vector3(s * .03f, -.2f, .02f), new Vector3(.065f, .4f, .065f), Hair), 0, 0, s * 8);
            M.Box(tail, new Vector3(0, 0, 0), new Vector3(.05f, .05f, .05f), core);                                   // 머리끈(코어 색)
        }
        // ----- 머리 장비: 헤드밴드, V자 안테나, 귀 센서 -----
        var hp = Piv(g0, "P", new Vector3(0, 1.33f, 0));
        M.Box(hp, new Vector3(0, .215f, -.01f), new Vector3(.275f, .045f, .25f), head);
        M.Box(hp, new Vector3(0, .215f, -.135f), new Vector3(.045f, .055f, .02f), new Color(1, .3f, .25f), true);
        foreach (int s in new[] { -1, 1 })
        {
            Rot(M.Box(hp, new Vector3(s * .07f, .3f, -.13f), new Vector3(.022f, .19f, .018f), new Color(1, .85f, .3f)), 0, 0, -s * 32);
            M.Box(hp, new Vector3(s * .145f, .13f, 0), new Vector3(.04f, l.D[0].Id == 9 ? .2f : .12f, .1f), head);
            M.Box(hp, new Vector3(s * .165f, .13f, 0), new Vector3(.012f, .06f, .05f), new Color(.5f, 1, .9f), true);
        }
        // ----- 코어: 가슴 장갑, 칼라, 조종석 보석, 배낭 -----
        float cs = l.D[1].Id == 10 ? 1.25f : l.D[1].Id == 11 ? .85f : 1f;
        M.Box(g1, new Vector3(0, 1.19f, -.085f), new Vector3(.2f * cs, .13f * cs, .05f), core);
        M.Box(g1, new Vector3(0, 1.275f, -.02f), new Vector3(.2f, .045f, .14f), White);
        M.Box(g1, new Vector3(0, 1.17f, -.115f), new Vector3(.07f, .05f, .02f), new Color(.4f, 1, .9f), true);
        M.Box(g1, new Vector3(0, 1.02f, -.065f), new Vector3(.09f, .1f, .025f), core * .8f);
        M.Box(g1, new Vector3(0, 1.15f, .105f), new Vector3(.19f * cs, .25f * cs, .08f), core * .7f);
        // ----- 팔: 어깨 → 위팔 → 팔꿈치 → 아래팔 장갑. 손 무기는 아래팔에 달린다(어느 손이든 총·칼 아무거나) -----
        float ak = l.D[2].Id == 12 ? 1.3f : l.D[2].Id == 13 ? .85f : 1f;
        var muz = new Node3D[2]; var tips = new Node3D[2]; var bases = new Node3D[2];
        foreach (int s in new[] { -1, 1 })
        {
            int h = s > 0 ? 0 : 1;
            var sh = Piv(upper, s > 0 ? "ArmR" : "ArmL", new Vector3(s * .185f, 1.27f, 0));
            var ua = Piv(sh, "Slot2", Vector3.Zero);
            M.Box(ua, new Vector3(s * .035f, .0f, 0), new Vector3(.125f * ak, .115f * ak, .155f * ak), White);
            M.Box(ua, new Vector3(s * .04f, .068f, 0), new Vector3(.14f * ak, .03f, .17f * ak), arm);
            M.Box(ua, new Vector3(s * .02f, -.15f, 0), new Vector3(.062f, .2f, .062f), Skin);
            var el = Piv(sh, "E", new Vector3(s * .02f, -.26f, 0));
            var fa = Piv(el, "Slot2", Vector3.Zero);
            M.Box(fa, new Vector3(0, -.12f, 0), new Vector3(.098f * ak, .2f, .108f * ak), arm);
            M.Box(fa, new Vector3(0, -.025f, 0), new Vector3(.11f * ak, .045f, .12f * ak), White);
            M.Box(fa, new Vector3(0, -.255f, 0), new Vector3(.058f, .07f, .058f), Joint);
            if (l.D[2].Id == 13) M.Box(fa, new Vector3(0, -.12f, -.058f), new Vector3(.02f, .16f, .01f), new Color(.4f, .8f, 1), true);
            var wg = Piv(el, h == 0 ? "Slot5" : "Slot6", Vector3.Zero);
            HandWeapon(wg, l.D[5 + h], s, out muz[h], out tips[h], out bases[h]);
        }
        // ----- 부스터: 추진 배낭, 날개 바인더 -----
        bool hiB = l.D[4].Id == 17;
        M.Box(g4, new Vector3(0, 1.2f, .18f), new Vector3(.17f, .17f, .09f), back * .75f);
        float wl = hiB ? .62f : .5f;
        foreach (int s in new[] { -1, 1 })
        {
            var w = Piv(g4, s > 0 ? "WingR" : "WingL", new Vector3(s * .09f, 1.27f, .21f));
            M.Box(w, new Vector3(s * .11f, .14f, .08f), new Vector3(.05f, wl, .24f), back);
            M.Box(w, new Vector3(s * .11f, .14f + wl / 2, .08f), new Vector3(.055f, .1f, .2f), White);
            M.Box(w, new Vector3(s * .11f, -.05f - wl / 4, .12f), new Vector3(hiB ? .1f : .07f, .12f, .1f), Joint);   // 노즐
            var f = new MeshInstance3D { Name = "Flame", Mesh = cone, MaterialOverride = M.Mat(new Color(.55f, .9f, 1f), true, .85f), Position = new Vector3(s * .11f, -.12f - wl / 4, .3f), Scale = new Vector3(.06f, .5f, .06f), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            f.RotationDegrees = new Vector3(120, 0, 0); w.AddChild(f);
        }
        // ----- 어깨 무기: 어깨 위에 얹는다 -----
        var sm = new Node3D[2];
        foreach (int s in new[] { 1, -1 })
        {
            int k = s > 0 ? 0 : 1; var d = l.D[7 + k];
            var sg = Piv(upper, k == 0 ? "Slot7" : "Slot8", new Vector3(s * .2f, 1.42f, .06f));
            sm[k] = ShoulderWeapon(sg, d, s);
        }
        // ----- 내장·확장: FCS는 머리 옆 안테나, 제너레이터는 등 배터리, 확장 기능은 가슴 발광 문양 -----
        var g9 = Piv(upper, "Slot9", Vector3.Zero); var g10 = Piv(upper, "Slot10", Vector3.Zero); var g11 = Piv(upper, "Slot11", Vector3.Zero);
        M.Box(g9, new Vector3(-.13f, 1.6f, .03f), new Vector3(.025f, .2f, .025f), l.D[9].Col);
        M.Box(g9, new Vector3(-.13f, 1.71f, .03f), new Vector3(.04f, .04f, .04f), l.D[9].Col, true);
        M.Box(g10, new Vector3(0, 1.08f, .19f), new Vector3(.15f, .13f, .08f), l.D[10].Col * .8f);
        M.Box(g10, new Vector3(0, 1.08f, .235f), new Vector3(.11f, .03f, .01f), l.D[10].Col, true);
        M.Box(g11, new Vector3(0, 1.235f, -.115f), new Vector3(.05f, .05f, .02f), l.D[11].Col, true);
        r.Anim = new MechAnim(r) { MuzzleR = muz[0], MuzzleL = muz[1], TipR = tips[0], TipL = tips[1], BaseR = bases[0], BaseL = bases[1], ShoulderR = sm[0], ShoulderL = sm[1] };
        r.Anim.Apply(1, new Pose { Ground = true, Swing = -1 });
        return r;
    }

    // 손 무기: s=+1 오른손, -1 왼손. 총은 아래팔 바깥쪽에 총열이 손끝 방향(-Y)으로, 칼은 발생기에서 날이 선다
    static void HandWeapon(Node3D el, PartDef d, int s, out Node3D muzzle, out Node3D tip, out Node3D bbase)
    {
        muzzle = tip = bbase = null; var w = d.Wpn; var col = d.Price == 0 ? new Color(.55f, .57f, .62f) : d.Col; float x = s * .075f;
        var wd = W.Get(w); if (wd == null) return;
        if (!wd.Melee)
        {
            float gl = w switch { Wpn.Gatling => .95f, Wpn.Shotgun or Wpn.Flamer => .5f, Wpn.Handgun or Wpn.LaserPistol => .36f, Wpn.Smg => .45f, Wpn.Bazooka => 1.05f, Wpn.Coil or Wpn.Laser => .9f, Wpn.Needle => .8f, _ => .72f };
            float gw = w switch { Wpn.Gatling => .11f, Wpn.Shotgun => .095f, Wpn.Bazooka or Wpn.Grenade => .14f, Wpn.HandMissile => .16f, Wpn.Flamer => .1f, _ => .06f };
            M.Box(el, new Vector3(x, -.16f, 0), new Vector3(.07f, .26f, .09f), col * .55f);                     // 기관부
            M.Box(el, new Vector3(x, -.16f - gl / 2, 0), new Vector3(gw, gl, gw), Joint);                        // 총열
            if (w == Wpn.Gatling) foreach (int k in new[] { -1, 1 }) M.Box(el, new Vector3(x + k * .035f, -.2f - gl / 2, 0), new Vector3(.03f, gl * .9f, .03f), Joint * .7f);
            M.Box(el, new Vector3(x, -.06f, .07f), new Vector3(.05f, .14f, .07f), col * .8f);                   // 탄창
            if (wd.Energy || wd.Beam) M.Box(el, new Vector3(x + s * .036f, -.16f - gl / 2, 0), new Vector3(.012f, gl * .8f, .03f), wd.Tint, true);   // 에너지 무기: 빛나는 코일
            muzzle = Piv(el, "Muzzle", new Vector3(x, -.18f - gl, 0));
        }
        else
        {
            bool pile = w == Wpn.HeavyBlade; float bl = 1f;
            M.Box(el, new Vector3(x, -.14f, 0), new Vector3(.06f, .22f, .1f), col * .55f);
            if (pile) { M.Box(el, new Vector3(x, -.45f, 0), new Vector3(.05f, .5f, .05f), new Color(.9f, .9f, .95f)); M.Box(el, new Vector3(x, -.24f, 0), new Vector3(.11f, .2f, .13f), col * .8f); }
            else if (w == Wpn.Saw) { M.Box(el, new Vector3(x, -.6f, 0), new Vector3(.05f, .7f, .14f), new Color(.75f, .75f, .8f)); M.Box(el, new Vector3(x, -.6f, -.075f), new Vector3(.03f, .7f, .02f), new Color(.3f, .3f, .3f)); bl = .85f; }
            else if (w == Wpn.Baton) { M.Box(el, new Vector3(x, -.5f, 0), new Vector3(.045f, .5f, .045f), new Color(.2f, .2f, .22f)); M.Box(el, new Vector3(x, -.75f, 0), new Vector3(.07f, .08f, .07f), new Color(1, .95f, .4f), true); bl = .6f; }
            else if (w == Wpn.Lance) { M.Box(el, new Vector3(x, -.75f, 0), new Vector3(.035f, 1.1f, .035f), new Color(.4f, 1, .6f), true); M.Box(el, new Vector3(x, -.3f, 0), new Vector3(.09f, .12f, .12f), col * .8f); bl = 1.35f; }
            else
            {
                bl = w == Wpn.WaveBlade ? 1.3f : w == Wpn.Slicer ? .55f : 1f; var bc = w == Wpn.Slicer ? new Color(.9f, .4f, 1) : w == Wpn.WaveBlade ? new Color(.6f, .85f, 1) : new Color(.4f, 1f, .9f);
                M.Box(el, new Vector3(x, -.25f - .42f * bl, 0), new Vector3(w == Wpn.WaveBlade ? .04f : .022f, .84f * bl, w == Wpn.WaveBlade ? .16f : .1f), bc, true);
                if (w == Wpn.Slicer) M.Box(el, new Vector3(x, -.25f - .42f * bl, 0), new Vector3(.022f, .1f, .84f * bl), bc, true);   // 십자 날
            }
            bbase = Piv(el, "BladeBase", new Vector3(x, -.25f, 0)); tip = Piv(el, "BladeTip", new Vector3(x, -.25f - (pile ? .45f : .84f * bl), 0));
            if (w == Wpn.Saw || w == Wpn.Baton || w == Wpn.Lance) muzzle = tip;
        }
    }
    // 어깨 무기: 미사일 포드 또는 캐논. 발사 위치 노드를 돌려준다
    static Node3D ShoulderWeapon(Node3D g, PartDef d, int s)
    {
        var col = d.Price == 0 ? new Color(.55f, .57f, .62f) : d.Col;
        var wd = W.Get(d.Wpn);
        if (wd != null && wd.SKind == 5)
        {   // 방패: 어깨 앞으로 내린 판
            M.Box(g, new Vector3(s * .06f, -.02f, -.12f), new Vector3(.04f, .3f, .26f), col * .8f);
            M.Box(g, new Vector3(s * .085f, -.02f, -.12f), new Vector3(.01f, .22f, .2f), new Color(.4f, .8f, 1), true);
            return Piv(g, "Muzzle", new Vector3(s * .06f, .0f, -.2f));
        }
        if (wd != null && wd.SKind == 6)
        {   // 드론 거치대: 작은 원반 둘
            foreach (float z in new[] { -.05f, .1f }) { Cyl(g, new Vector3(s * .03f, .1f, z), new Vector3(.09f, .03f, .09f), col * .8f, Vector3.Zero); M.Box(g, new Vector3(s * .03f, .12f, z), new Vector3(.04f, .02f, .04f), wd.Tint, true); }
            return Piv(g, "Muzzle", new Vector3(s * .03f, .2f, 0));
        }
        if (wd != null && (wd.SKind == 4 || wd.SKind == 7))
        {   // 광선 캐논·유탄 캐논: 굵고 긴 포신
            bool las = wd.SKind == 4;
            M.Box(g, new Vector3(s * .02f, .06f, .05f), new Vector3(.16f, .16f, .3f), col * .8f);
            M.Box(g, new Vector3(s * .02f, .08f, -.4f), new Vector3(las ? .09f : .12f, las ? .09f : .12f, las ? .8f : .6f), Joint);
            if (las) M.Box(g, new Vector3(s * .02f, .135f, -.4f), new Vector3(.03f, .01f, .7f), wd.Tint, true);
            return Piv(g, "Muzzle", new Vector3(s * .02f, .08f, las ? -.82f : -.72f));
        }
        if (wd != null && wd.SKind is 0 or 2 or 3)
        {
            bool big = d.Wpn == Wpn.Missile8 || d.Wpn == Wpn.VMissile; float h = big ? .2f : .14f;
            M.Box(g, new Vector3(s * .03f, .05f, 0), new Vector3(.16f, h, .22f), col * .8f);
            M.Box(g, new Vector3(s * .03f, .05f, -.115f), new Vector3(.14f, h * .8f, .01f), Joint);
            for (int i = 0; i < (big ? 4 : 2); i++) M.Box(g, new Vector3(s * .03f + (i % 2 - .5f) * .06f, .05f + (i / 2 - .25f) * .07f, -.122f), new Vector3(.035f, .035f, .01f), wd.Energy ? wd.Tint : new Color(1, .6f, .3f), true);
        }
        else if (d.Wpn == Wpn.Cannon)
        {
            M.Box(g, new Vector3(s * .02f, .06f, .05f), new Vector3(.14f, .14f, .26f), col * .8f);
            M.Box(g, new Vector3(s * .02f, .08f, -.4f), new Vector3(.07f, .07f, .7f), Joint);
            M.Box(g, new Vector3(s * .02f, .08f, -.76f), new Vector3(.09f, .09f, .06f), col);
        }
        else return Piv(g, "Muzzle", new Vector3(0, .05f, 0));
        return Piv(g, "Muzzle", new Vector3(s * .02f, .08f, d.Wpn == Wpn.Cannon ? -.8f : -.13f));
    }
}

// 코드로 잡는 자세. 관절 각도를 목표값으로 부드럽게 따라가게 한다.
public class MechAnim
{
    readonly Node3D upper, armR, elR, armL, elL, legR, knR, legL, knL, wR, wL, tR, tL; readonly Node3D[] heads; readonly List<MeshInstance3D> flames = new();
    readonly bool tank;
    public Node3D MuzzleR, MuzzleL, TipR, TipL, BaseR, BaseL, ShoulderR, ShoulderL; public bool Stepped;
    public Node3D Muzzle(int h) => h == 0 ? MuzzleR : MuzzleL;
    public Node3D Tip(int h) => h == 0 ? TipR : TipL;
    public Node3D Base(int h) => h == 0 ? BaseR : BaseL;   // Stepped: 이번 프레임에 발을 디뎠다(먼지용)
    readonly float[] v = new float[20]; float ph, t, open; int lastStep;
    public MechAnim(Node3D m)
    {
        Node3D F(string n) => (Node3D)m.FindChild(n, true, false);
        tank = m.FindChild("Treads", true, false) != null; upper = F("Upper"); legR = F("LegR"); legL = F("LegL"); knR = legR.GetNode<Node3D>("Knee"); knL = legL.GetNode<Node3D>("Knee");
        armR = F("ArmR"); elR = armR.GetNode<Node3D>("E"); armL = F("ArmL"); elL = armL.GetNode<Node3D>("E");
        wR = F("WingR"); wL = F("WingL"); tR = F("TailR"); tL = F("TailL"); heads = new[] { F("Head"), F("Slot0").GetNode<Node3D>("P") };
        foreach (var f in m.FindChildren("Flame", "MeshInstance3D", true, false)) flames.Add((MeshInstance3D)f);
    }
    float S(int i, float target, float k) => v[i] = Mathf.Lerp(v[i], target, k);
    static float Ext(float th, float kn) => .38f * Mathf.Cos(th) + .46f * Mathf.Cos(th + kn);

    public void Apply(float dt, Pose p)
    {
        t += dt; float k = Mathf.Min(1, dt * 14), kf = Mathf.Min(1, dt * 30);
        float sp = new Vector2(p.LocalVel.X, p.LocalVel.Z).Length(); bool move = p.Ground && sp > .4f; float dirS = p.LocalVel.Z > .5f ? -1 : 1;
        if (move) ph += dt * sp / (1.6f + .28f * sp) * Mathf.Tau * (p.Roll ? .35f : 1);   // 롤러는 발을 덜 굴린다(미끄러지는 보폭)
        int step = Mathf.FloorToInt(ph / Mathf.Pi); Stepped = move && step != lastStep; lastStep = step;
        float amp = move ? .28f + Mathf.Clamp(sp / 7.5f, 0, 1) * .55f : 0, s = Mathf.Sin(ph) * dirS, c = Mathf.Cos(ph) * dirS;
        float thR, thL, kR, kL, lean, roll = Mathf.Clamp(-p.LocalVel.X * .02f, -.2f, .2f), yaw = 0;
        float shR = .2f, eR = 1.15f, shL = .1f, eL = 1.0f, yR = 0, yL = 0; bool fastL = false, fastR = false;

        if (p.Downed) { thR = 1.3f; kR = -2.2f; thL = 1.0f; kL = -2.3f; lean = .9f; shR = .3f; eR = .4f; shL = .3f; eL = .4f; }
        else if (!p.Ground)
        {
            if (p.Boost && !p.Ascend) { thR = -.45f; kR = -.5f; thL = -.15f; kL = -1.0f; lean = .6f; }        // 돌진: 몸을 눕히고 다리를 뒤로
            else if (p.Ascend) { thR = .12f; kR = -.3f; thL = -.15f; kL = -.55f; lean = .1f; }                 // 상승
            else { thR = .55f; kR = -1.0f; thL = -.2f; kL = -.45f; lean = .05f; }                              // 낙하
            shR = .35f; eR = .9f; shL = .35f; eL = .9f;
        }
        else if (p.Crouch)
        {   // 한쪽 무릎을 꿇고 웅크린다. 옆으로 움직이면 잰걸음
            thR = 1.2f + s * amp * .4f; kR = -2.05f; thL = .45f - s * amp * .4f; kL = -2.15f; lean = .28f;
            shR = .55f; eR = 1.5f; shL = .45f; eL = 1.5f;
        }
        else
        {
            thR = s * amp; thL = -s * amp; kR = -(.12f + Mathf.Max(0, c) * amp * 1.7f); kL = -(.12f + Mathf.Max(0, -c) * amp * 1.7f);
            lean = p.Run ? .24f : move ? .07f : 0;
            if (move && !p.Boost) { shR -= s * amp * .8f; shL += s * amp * .8f; if (p.Run) { eR = 1.45f; eL = 1.45f; } }
            if (p.Boost) { lean = .5f; thR = .5f; kR = -1.1f; thL = -.5f; kL = -.3f; shR = .35f; eR = .9f; shL = .35f; eL = .9f; }   // 부스트 중엔 팔을 흔들지 않고 붙인다                         // 지상 퀵 부스트: 미끄러지는 자세
        }
        if (p.Stagger) { lean = -.3f; shR = -.4f; shL = -.5f; eR = .6f; eL = .5f; }
        else
        {
            // 조준: 총 든 팔을 조준선에 맞춘다(양손 총이면 두 팔 다). 안 든 팔은 받쳐 든다
            if (p.AimR) { shR = 1.5f + p.Pitch + lean - p.Recoil * 2; eR = .08f; yR = .07f; if (!p.AimL) { shL = .7f; eL = 1.5f; yL = -.5f; } }
            else if (p.FireR) { shR = 1.05f + p.Pitch + lean - p.Recoil * 2; eR = .45f; }                                           // 눈먼 사격·허리 사격
            if (p.AimL) { shL = 1.5f + p.Pitch + lean - p.Recoil * 2; eL = .08f; yL = -.07f; if (!p.AimR) { shR = .7f; eR = 1.5f; yR = .5f; } }
            else if (p.FireL) { shL = 1.05f + p.Pitch + lean - p.Recoil * 2; eL = .45f; }
            if (p.Kit) { shL = .75f; eL = 2.1f; yL = -.6f; }
            if (p.Swing >= 0)
            {   // 베는 팔: 왼손 기준으로 계산하고, 오른손이면 좌우를 뒤집는다
                float e = p.Swing * p.Swing * (3 - 2 * p.Swing), bs, be, by = 0, byaw = 0;
                if (p.Thrust) { bs = 1.5f + lean; be = Mathf.Lerp(1.7f, 0, Mathf.Min(1, e * 2.5f)); byaw = -.35f; lean = Mathf.Max(lean, .35f); }   // 찌르기
                else if (p.Combo % 3 == 0) { bs = Mathf.Lerp(2.9f, .5f, e); be = .15f; by = -.25f; lean = Mathf.Max(lean, .3f * e); }            // 세 번째: 내려찍기
                else { float d = p.Combo % 2 == 1 ? 1 : -1; bs = 1.4f; be = .12f; by = Mathf.Lerp(1.5f, -1.2f, e) * d; byaw = by * .4f; lean = Mathf.Max(lean, .18f); }   // 가로 베기(좌우 번갈아)
                if (p.SwingR) { fastR = true; shR = bs; eR = be; yR = -by; yaw = -byaw; if (!p.AimL) { shL = .1f; eL = 1.5f; } }
                else { fastL = true; shL = bs; eL = be; yL = by; yaw = byaw; if (!p.AimR) { shR = .1f; eR = 1.5f; } }
            }
        }
        thR = S(0, thR, k); kR = S(1, kR, k); thL = S(2, thL, k); kL = S(3, kL, k); lean = S(4, lean, k); roll = S(5, roll, k); yaw = S(6, yaw, kf);
        shR = S(7, shR, p.AimR || p.FireR || fastR ? kf : k); eR = S(8, eR, fastR ? kf : k); yR = S(9, yR, fastR ? kf : k); shL = S(10, shL, fastL || p.AimL || p.FireL ? kf : k); eL = S(11, eL, fastL ? kf : k); yL = S(12, yL, fastL ? kf : k);
        // 발이 땅에 닿도록 엉덩이 높이를 다리 길이에서 계산한다(공중에서는 그대로)
        float drop = p.Ground ? .84f - Mathf.Max(Ext(thR, kR), Ext(thL, kL)) : 0; drop = S(13, drop, kf);
        if (tank) { thR = thL = kR = kL = 0; }
        legR.Rotation = new Vector3(thR, 0, 0); knR.Rotation = new Vector3(kR, 0, 0); legL.Rotation = new Vector3(thL, 0, 0); knL.Rotation = new Vector3(kL, 0, 0);
        legR.Position = new Vector3(.09f, .84f - drop, 0); legL.Position = new Vector3(-.09f, .84f - drop, 0);
        var ub = Basis.FromEuler(new Vector3(-lean, yaw, roll)); var hipP = new Vector3(0, .9f, 0);
        upper.Transform = new Transform3D(ub, hipP - ub * hipP + new Vector3(0, -drop + (move ? Mathf.Abs(Mathf.Sin(ph)) * .02f : Mathf.Sin(t * 2) * .004f), 0));
        armR.Rotation = new Vector3(shR, yR, -.06f); elR.Rotation = new Vector3(eR, 0, 0); armL.Rotation = new Vector3(shL, yL, .06f); elL.Rotation = new Vector3(eL, 0, 0);
        float hx = lean * .75f + Mathf.Clamp(p.Pitch, -.6f, .6f) * .5f; foreach (var h in heads) h.Rotation = new Vector3(hx, -yaw * .6f, 0);
        float tail = -Mathf.Clamp(sp * .08f, 0, 1.0f) - lean * .5f + Mathf.Sin(t * 3) * .04f; tR.Rotation = new Vector3(tail, 0, .08f); tL.Rotation = new Vector3(tail, 0, -.08f);
        bool thrust = p.Boost || p.Ascend; open = Mathf.Lerp(open, thrust ? 1 : 0, k);
        wR.Rotation = new Vector3(-.3f - open * .45f, 0, -.38f - open * .5f); wL.Rotation = new Vector3(-.3f - open * .45f, 0, .38f + open * .5f);
        foreach (var f in flames) { f.Visible = thrust; if (thrust) f.Scale = new Vector3(.06f, (p.Ascend && !p.Boost ? .35f : .7f) * (.8f + GD.Randf() * .4f), .06f); }
    }
}

// ===== 이펙트: 총구 화염, 착탄 불꽃과 먼지, 벽 탄흔, 폭발 파편과 연기, 칼 궤적, 발 먼지 =====
public partial class Puff : CpuParticles3D
{
    public float Life = 1;
    public override void _Process(double d) { Life -= (float)d; if (Life <= 0) QueueFree(); }
}
public static class Vfx
{
    static bool Play(Node parent, string kind, Vector3 at, Vector3 axis, float scale, Color tint, float density = 1f)
    {
        if (parent is not Raid { Effects: { } effects }) return false;
        effects.Call("play", kind, at, axis, scale, tint, density);
        return true;
    }

    static readonly BoxMesh box = new() { Size = Vector3.One };
    static readonly SphereMesh sph = new() { Radius = .5f, Height = 1, RadialSegments = 8, Rings = 4 };
    static readonly Queue<Node3D> decals = new(); const int MaxDecals = 220;
    static Gradient fade;
    static Gradient Fade() { if (fade == null) { fade = new Gradient(); fade.SetColor(0, Colors.White); fade.SetColor(1, new Color(1, 1, 1, 0)); } return fade; }

    public static void Dust(Node3D parent, Vector3 pos, float size)
    {
        if (Play(parent, "landing", pos, Vector3.Up, size, Colors.White)) return;
        Burst(parent, pos, Vector3.Up, 14, new Color(.72f, .69f, .62f, .8f), 6 * size, .7f * size, .9f, 80, .4f, false, true);
        Burst(parent, pos, Vector3.Up, 8, new Color(1, .75f, .35f), 9 * size, .05f, .3f, 60, -18, true);
    }
    static Puff Burst(Node parent, Vector3 pos, Vector3 dir, int n, Color c, float speed, float size, float life, float spread, float gravity, bool glow, bool round = false)
    {
        var mat = new StandardMaterial3D { AlbedoColor = c, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = glow ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel };
        var p = new Puff
        {
            Mesh = round ? sph : box, MaterialOverride = mat, Amount = n, OneShot = true, Explosiveness = .95f, Lifetime = life, Life = life + .3f, Direction = dir, Spread = spread,
            InitialVelocityMin = speed * .4f, InitialVelocityMax = speed, Gravity = new Vector3(0, gravity, 0), ScaleAmountMin = size * .5f, ScaleAmountMax = size, ColorRamp = Fade(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Emitting = true, AngleMax = 180, AngularVelocityMax = 300,
        };
        parent.AddChild(p); p.GlobalPosition = pos; return p;
    }
    public static void MuzzleFlash(Node parent, Vector3 pos, Vector3 dir, Color c, float size = 1)
    {
        if (Play(parent, "flare", pos, dir, size, c)) return;
        Fx.Tracer(parent, pos, pos + dir * .7f * size, new Color(1, .95f, .7f), .09f * size, .05f);
        var l = new OmniLight3D { LightColor = c, LightEnergy = 2.5f, OmniRange = 7 * size, ShadowEnabled = false }; parent.AddChild(l); l.GlobalPosition = pos + dir * .3f;
        l.GetTree().CreateTimer(.05).Timeout += () => { if (GodotObject.IsInstanceValid(l)) l.QueueFree(); };
    }
    // 벽·바닥에 맞았을 때: 불꽃, 먼지, 탄흔. 표면의 방향은 착탄 지점 근처로 광선을 한 번 더 쏴서 얻는다
    public static void Impact(Node3D parent, Vector3 from, Vector3 at, float size = 1)
    {
        var d = (at - from); if (d.LengthSquared() < .01f) return; d = d.Normalized();
        var r = parent.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at - d * .6f, at + d * .6f, T.LWorld));
        if (r.Count == 0) { Fx.Boom(parent, at, .3f, new Color(1, .9f, .6f), .06f); return; }
        var n = r["normal"].AsVector3(); var hp = r["position"].AsVector3();
        if (Play(parent, "impact", hp + n * .06f, n, size, Colors.White))
        {
            if (parent is not Raid { Effects: { } effects } || !effects.Call("handles_surface",hp,n).AsBool())
                Decal(parent, hp, n, .16f * size, .34f * size);
            return;
        }
        Burst(parent, hp + n * .05f, n, 7, new Color(1, .8f, .35f), 9 * size, .06f, .28f, 50, -18, true);                       // 불꽃
        Burst(parent, hp + n * .1f, n, 4, new Color(.72f, .69f, .62f, .7f), 2.2f * size, .55f * size, .7f, 35, .6f, false, true);     // 먼지
        Burst(parent, hp + n * .05f, n, 3, new Color(.4f, .39f, .36f), 5 * size, .1f * size, .6f, 40, -16, false);                  // 파편
        Decal(parent, hp, n, .16f * size, .34f * size);
    }
    public static void Decal(Node3D parent, Vector3 hp, Vector3 n, float hole, float chip)
    {
        if (n.LengthSquared() < .01f) n = Vector3.Up; n = n.Normalized();
        var up = Mathf.Abs(n.Y) > .95f ? Vector3.Right : Vector3.Up; var b = Basis.LookingAt(n, up) * new Basis(Vector3.Forward, GD.Randf() * 6.28f);
        var root = new Node3D(); parent.AddChild(root); root.GlobalTransform = new Transform3D(b, hp + n * .012f);
        var a = new MeshInstance3D { Mesh = box, Scale = new Vector3(chip, chip * (.6f + GD.Randf() * .5f), .012f), MaterialOverride = M.Mat(new Color(.3f, .29f, .27f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; root.AddChild(a);
        var h = new MeshInstance3D { Mesh = box, Position = new Vector3(0, 0, -.006f), Scale = new Vector3(hole, hole, .014f), MaterialOverride = M.Mat(new Color(.05f, .05f, .05f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; root.AddChild(h);
        decals.Enqueue(root); while (decals.Count > MaxDecals) { var o = decals.Dequeue(); if (GodotObject.IsInstanceValid(o)) o.QueueFree(); }
    }
    public static void Reset() => decals.Clear();
    // 적에게 맞았을 때: 금속 불꽃
    public static void HitSpark(Node parent, Vector3 at, Vector3 from, bool heavy)
    {
        var n = (from - at).Normalized();
        if (Play(parent, "spark", at, n, heavy ? 1.24f : .86f, Colors.White, heavy ? 1.2f : .6f)) return;
        Burst(parent, at, n, heavy ? 14 : 6, new Color(1, .75f, .3f), heavy ? 13 : 8, heavy ? .09f : .06f, .3f, 60, -14, true);
        if (heavy) Burst(parent, at, n, 5, new Color(.3f, .3f, .32f), 6, .16f, .7f, 70, -14, false);
    }
    // 폭발: 파편, 연기, 바닥 그을음, 순간 조명
    public static void Explosion(Node3D parent, Vector3 p, float r, Color c)
    {
        if (!Play(parent, "burst", p, Vector3.Up, r * .42f, c))
        {
            Burst(parent, p, Vector3.Up, (int)Mathf.Clamp(r * 5, 8, 30), new Color(1, .7f, .3f), 5 + r * 2.5f, .1f + r * .02f, .55f, 180, -12, true);
            Burst(parent, p, Vector3.Up, (int)Mathf.Clamp(r * 2.5f, 5, 14), new Color(.25f, .24f, .23f, .75f), 1.5f + r * .5f, r * .55f, 1.4f, 70, 1.5f, false, true);
            var l = new OmniLight3D { LightColor = c, LightEnergy = 4, OmniRange = 6 + r * 3, ShadowEnabled = false }; parent.AddChild(l); l.GlobalPosition = p + Vector3.Up * .5f;
            l.GetTree().CreateTimer(.12).Timeout += () => { if (GodotObject.IsInstanceValid(l)) l.QueueFree(); };
        }
        var g = parent.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(p + Vector3.Up * .3f, p + Vector3.Down * (1.5f + r * .4f), T.LWorld));
        if (g.Count > 0 && (parent is not Raid { Effects: { } effects } ||
            !effects.Call("handles_surface",g["position"].AsVector3(),g["normal"].AsVector3()).AsBool()))
            Decal(parent, g["position"].AsVector3(), g["normal"].AsVector3(), r * .5f, r * .9f);
    }
    public static void Dust(Node parent, Vector3 at, float size = 1, int n = 4)
    {
        at += Vector3.Up * .1f;
        if (!Play(parent, "step", at, Vector3.Up, size, Colors.White, n * .25f))
            Burst(parent, at, Vector3.Up, n, new Color(.75f, .72f, .64f, .55f), 1.6f * size, .5f * size, .6f, 80, .4f, false, true);
    }
    public static void BoostBurst(Node parent, Vector3 at, Vector3 dir)
    {
        if (Play(parent, "boost", at, -dir, 1f, new Color(.6f, .9f, 1f))) return;
        Burst(parent, at, -dir, 10, new Color(.55f, .9f, 1f), 12, .1f, .25f, 25, 0, true);
        Fx.Boom(parent, at, 1.2f, new Color(.6f, .9f, 1f), .12f);
    }
    // 칼 궤적: 지난 프레임의 날과 이번 프레임의 날 사이를 빛나는 띠로 잇는다
    public static void Trail(Node parent, Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, Color c)
    {
        for (int i = 0; i <= 3; i++) { float f = i / 3f; Fx.Tracer(parent, a0.Lerp(a1, f), b0.Lerp(b1, f), c, .035f + .03f * f, .14f); }
    }
}
