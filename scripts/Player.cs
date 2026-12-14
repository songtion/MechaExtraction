using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// 그레이박스 메카 소녀: 가는 맨몸 라인 + 굵은 팔다리 끝 + 어깨 위로 솟는 등 유닛. 소켓별 색 = 장착 부품.
public partial class Avatar : Node3D
{
    public int Peer; public Vector3 TPos, Vel; public float TYaw, LastT; public int Flags; Node3D model; Label3D label; float swing = -1; int combo; bool pSwing;
    public bool Active => (Flags & 6) == 0; public bool Downed => (Flags & 2) != 0; public bool Done => (Flags & 4) != 0;
    bool gunR, gunL, roller;
    public void Setup(int[] defs, string name)
    {
        var lo = Loadout.From(defs); gunR = W.Get(lo.Wp(0)) is { Melee: false }; gunL = W.Get(lo.Wp(1)) is { Melee: false }; roller = lo.Roller;
        model?.QueueFree(); model = MechModel.Build(this, lo);
        if (label == null) { label = new Label3D { Text = name, Position = new Vector3(0, 2.1f, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = .006f, NoDepthTest = true, Modulate = new Color(.6f, 1, .7f) }; AddChild(label); }
    }
    public override void _Process(double d)
    {
        GlobalPosition = GlobalPosition.Lerp(TPos, Mathf.Min(1, (float)d * 14));
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, TYaw, Mathf.Min(1, (float)d * 14)), 0);
        Visible = !Done;
        // 받은 상태값으로 같은 자세 코드를 돌린다
        bool sw = (Flags & 32) != 0; if (sw && !pSwing) { swing = 0; combo++; } pSwing = sw; if (swing >= 0) { swing += (float)d / .3f; if (swing > 1) swing = -1; } if (!sw && swing < 0) combo = 0;
        bool aim = (Flags & 16) != 0;
        if (model is MechRig rig) rig.Anim.Apply((float)d, new Pose { LocalVel = Basis.FromEuler(new Vector3(0, Rotation.Y, 0)).Inverse() * Vel, Ground = (Flags & 64) != 0, Crouch = (Flags & 8) != 0, Aim = aim, AimR = aim && gunR, AimL = aim && gunL, Boost = (Flags & 1) != 0, Ascend = (Flags & 1) != 0 && Vel.Y > 3 && new Vector2(Vel.X, Vel.Z).Length() < 12, Downed = Downed, Swing = swing, SwingR = (Flags & 128) != 0, Combo = combo, Roll = roller });
    }
}

// 플레이어 미사일·캐논. 락온 없이 조준한 지점으로 날아간다. Mine 인 것만 피해를 준다.
public partial class PProj : Node3D
{
    // Kind: 0 유도 미사일 / 1 직사 포탄 / 2 포물선 유탄 / 3 플라스마 탄 / 4 바늘
    public bool Mine, Split; public int Kind; public Vector3 AimPoint, Vel; public float Dmg, Imp, Direct = 1.2f, Blast = 3.5f, Life = 5, Steer = .7f, Delay; public Color Tint = new(1, .8f, .3f);
    public override void _Ready()
    {
        var (size, col) = Kind switch
        {
            0 => (new Vector3(.12f, .12f, .5f), Tint), 2 => (new Vector3(.28f, .28f, .28f), new Color(.6f, .65f, .3f)), 3 => (new Vector3(.35f, .35f, .35f), new Color(.75f, .45f, 1)),
            4 => (new Vector3(.06f, .06f, .9f), new Color(1, .95f, .4f)), _ => (new Vector3(.3f, .3f, .6f), new Color(.4f, .8f, 1)),
        };
        M.Box(this, Vector3.Zero, size, col, true);
        if (Kind == 2) Life = 8;
    }
    public override void _PhysicsProcess(double d)
    {
        float dt = (float)d; Life -= dt; Steer -= dt;
        var raid = Main.I.Raid; if (raid == null) { QueueFree(); return; }
        if (Life <= 0) { Explode(GlobalPosition, null, 0); return; }
        if (Kind == 2) Vel += Vector3.Down * 20 * dt;   // 유탄은 포물선
        if (Delay > 0) { Delay -= dt; Steer += dt; }  // 수직 미사일: 먼저 솟구친다
        else if (Kind == 0 && Split && GlobalPosition.DistanceTo(AimPoint) < 32)
        {   // 분열 미사일: 표적 근처에서 셋으로 갈라진다
            var raid0 = Main.I.Raid;
            for (int i = 0; i < 3; i++) { var side = Vel.Normalized().Cross(Vector3.Up).Normalized(); var v = (Vel.Normalized() + side * (i - 1) * .45f + Vector3.Up * .15f).Normalized() * Vel.Length(); raid0.AddChild(new PProj { Mine = Mine, Kind = 0, Vel = v, AimPoint = AimPoint + side * (i - 1) * 2.5f, Dmg = Dmg, Imp = Imp, Direct = Direct, Blast = Blast, Steer = .6f, Position = GlobalPosition, Tint = Tint }); }
            Fx.Boom(raid0, GlobalPosition, 1.2f, Tint, .1f); QueueFree(); return;
        }
        else if (Kind == 0)
        {
            float sp = Mathf.Min(Vel.Length() + 120 * dt, 85);
            if (Steer > 0 && GlobalPosition.DistanceTo(AimPoint) > 4) Vel = Vel.Normalized().Slerp((AimPoint - GlobalPosition).Normalized(), Mathf.Min(1, 10 * dt)).Normalized() * sp; else Vel = Vel.Normalized() * sp;
            if (Mine) foreach (var e in raid.Enemies.Values) if (!e.Dead && e.Aim.DistanceTo(GlobalPosition) < e.Radius + 1.6f) { Explode(GlobalPosition, e, e.NearestPart(GlobalPosition)); return; }   // 근접 신관
        }
        var from = GlobalPosition; var to = from + Vel * dt;
        var (end, en, part, hit) = raid.Scan(from, to);
        if (hit) { Explode(end, en, part); return; }
        GlobalPosition = to;
        if (Vel.LengthSquared() > .01f) LookAt(to + Vel, Mathf.Abs(Vel.Normalized().Y) > .98f ? Vector3.Right : Vector3.Up);
    }
    void Explode(Vector3 p, Enemy e, int part)
    {
        var raid = Main.I.Raid;
        if (raid != null)
        {
            float rad = Blast; if (Mine) Main.Net.Noise(p, 45);
            Fx.Boom(raid, p, rad, Kind == 3 ? new Color(.75f, .45f, 1) : Kind == 4 ? new Color(1, .95f, .4f) : Tint.R < .8f ? Tint : new Color(1, .6f, .2f));
            if (Mine)
            {
                if (e != null) raid.PlayerHit(e, part, Dmg, Imp, Direct, p);
                foreach (var o in raid.Enemies.Values) if (o != e && !o.Dead && o.Aim.DistanceTo(p) < rad + o.Radius) raid.PlayerHit(o, 0, Dmg * .5f, Imp * .5f, Direct, o.Aim);
            }
        }
        QueueFree();
    }
}

// 손 무기 하나의 상태(탄창·장전·과열·재사용)
public class HandSt { public WDef W; public int Mag, BurstLeft; public float ReloadT, ReloadMax = 1, ArZone, Heat, HeatLock, Cd, Charge, BurstT, SawT; public bool Overheat; public int ArState;   // ArState 0 = 아직 안 누름, 1 = 성공, 2 = 실패(걸림)
    public float ReloadP => 1 - ReloadT / ReloadMax;
    public const float ArWidth = .14f;
    public void StartReload(float t) { ReloadT = ReloadMax = t; ArState = 0; ArZone = .38f + GD.Randf() * .22f; } public bool Gun => W != null && !W.Melee; public bool Blade => W != null && W.Melee; }

public partial class Player : CharacterBody3D
{
    public Loadout L; public float Ap, En; public bool Exhausted, Downed, Dead, Done, Boosting, Ab, Aiming;
    // 엄폐(기어즈 오브 워식): Ctrl 한 키 겸용. 엄폐물 쪽으로 움직이며 Ctrl = 엄폐, 그 밖에서는 타이밍 회피
    public bool InCover, CoverLow, AtEdge, Crouched, CoverAhead; Vector3 coverN; float leaveT, lungeSpeed = 10, lean, ctrlHeld; bool lungeFlat, pCtrl; CollisionShape3D col;
    public Grid Bag, Safe; public Enemy Target; public float TargetT;
    public float CdG, HurtT, DownT, HazeT, FlakT, InvT; public float Yaw, Pitch = -.1f; public Camera3D Cam;
    public readonly HandSt[] Hands = { new(), new() };                 // 0 오른손(좌클릭) 1 왼손(F)
    public readonly float[] CdS = new float[2]; readonly int[] missLeft = new int[2]; readonly float[] missT = new float[2];   // 0 오른어깨(E) 1 왼어깨(Q)
    Node3D model; bool wasGround = true, trailOn; float lastVy; Vector3 trailTip, trailBase; float qbT, qbCd, enDelay, sendT, lungeT, recoil; Vector3 qbDir, lungeDir;
    public static float DbgOrbit;   // 점검용: 카메라만 옆으로 돌려 자세를 본다
    bool pSpace, pG, pR, pT, pQ, pE, pF, pL; float fov = 70, camDist = 3.4f, noiseT; int downs; bool fireR, fireL;
    public int PulseLeft = 3;   // 확장 기능 남은 횟수(어설트 펄스 3, 장막·보호 펄스 2, 최후 장갑 1)
    // 재생 쉴드(헤일로식): AP 앞에서 먼저 깎이고, 4초 동안 안 맞으면 2초에 걸쳐 다시 찬다
    public float Shield, ShieldWait, ShieldHit;
    public float BarrierHp, BarrierT, DomeT; Vector3 domePos; bool terminalUsed; Node3D domeMesh;
    // 어깨: 펄스 방패 지속, 광선 캐논 충전, 드론 지속
    public readonly float[] ShieldT = new float[2], LcT = { -1, -1 }, DroneT = new float[2]; readonly float[] droneFire = new float[2]; readonly List<MeshInstance3D>[] drones = { new(), new() };
    float turnLeft, airT; bool pShift, pX; public bool GroundBoost;
    public float CdK, KitT = -1;   // 부스트 킥 재사용, 수리 키트 시전
    Raid raid => Main.I.Raid;
    public float Speed => Velocity.Length();
    public Vector3 Center => GlobalPosition + new Vector3(0, Crouched ? .5f : .9f, 0);
    public bool UiOpen => raid != null && raid.Hud.Bag.Visible;

    public override void _Ready()
    {
        var S = Main.S;
        L = Loadout.From(S.EquipDefs(), S.EquipLvs());
        Ap = L.MaxAp; En = L.EnMax; Shield = L.ShieldMax; PulseLeft = L.Expansion == 25 ? 3 : L.Expansion == 40 ? 1 : 2;
        for (int h = 0; h < 2; h++) { Hands[h].W = W.Get(L.Wp(h)); Hands[h].Mag = Hands[h].W?.Mag ?? 0; }
        Bag = new Grid(5, L.BagRows); Safe = new Grid(2, 2);                 // 안전 주머니(2x2)는 따로
        var stash = S.StashGrid;
        int kits = Math.Min(Math.Clamp(S.KitCarry, 0, 3), stash.Count(Items.Kit)); // 정비대에서 정한 만큼(0~3) 챙겨 나간다
        if (kits > 0) { stash.Take(Items.Kit, kits); Bag.Add(new Stack { Item = Items.Kit, N = kits }); S.Write(); }
        Bag.Add(new Stack { Item = Items.Kit, N = 2 });   // 출격마다 기본 지급 2개(창고와 상관없이)
        CollisionLayer = T.LPlayer; CollisionMask = T.LWorld; FloorSnapLength = .3f; FloorMaxAngle = 1.0f;
        col = new CollisionShape3D { Shape = new CapsuleShape3D { Radius = .32f, Height = 1.6f }, Position = new Vector3(0, .8f, 0) }; AddChild(col);
        model = MechModel.Build(this, L);
        Cam = new Camera3D { Fov = fov, Far = 4000, TopLevel = true }; AddChild(Cam); Cam.MakeCurrent();
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        { float k = Aiming ? .0014f : .0025f; Yaw -= mm.Relative.X * k; Pitch = Mathf.Clamp(Pitch - mm.Relative.Y * k, -1.35f, 1.35f); }
    }

    Vector3 abDir;
    // 부스트 방향: WASD를 누르면 카메라 기준 그 방향(360도), 안 누르면 조준 방향. 위로는 25도까지만(수직 이동은 상승 부스트의 몫)
    Vector3 AbWant(Vector3 wish) { var aim = AimDir; if (wish.LengthSquared() < .01f) return ClampAb(aim); float y = Mathf.Clamp(aim.Y, -.9f, .9f); return ClampAb((wish * Mathf.Sqrt(1 - y * y) + Vector3.Up * y).Normalized()); }
    static Vector3 ClampAb(Vector3 d) { float maxY = Mathf.Sin(Mathf.DegToRad(T.AbMaxPitch)); if (d.Y <= maxY) return d; var f = new Vector3(d.X, 0, d.Z); if (f.LengthSquared() < 1e-6f) f = Vector3.Forward; return (f.Normalized() * Mathf.Cos(Mathf.DegToRad(T.AbMaxPitch)) + Vector3.Up * maxY).Normalized(); }
    public void LeaveCover() { if (!InCover) return; GlobalPosition -= coverN.Cross(Vector3.Up) * lean; lean = 0; InCover = false; AtEdge = false; }
    static bool Edge(ref bool prev, bool now) { bool r = now && !prev; prev = now; return r; }
    Basis CamBasis => Basis.FromEuler(new Vector3(Pitch + recoil, Yaw, 0));
    public Vector3 AimDir => -CamBasis.Z;
    float JumpV => L.ReverseJoint ? T.Jump * 1.6f : L.Roller ? T.Jump * .7f : L.Tank ? T.Jump * .5f : L.Quad ? T.Jump * 1.25f : T.Jump;

    // ===== 출격 연출: 땅의 해치가 열리고 지하 리프트가 기체를 밀어 올린다 =====
    bool introOn, introHit; float introAge; Vector3 introBase; Node3D introRoot, doorA, doorB, plat; MeshInstance3D hole;
    const float IntroOpen = .7f, IntroRise0 = .85f, IntroRise1 = 1.5f, IntroLen = 2.2f, IntroDepth = 6;
    public bool InIntro => introOn;
    // 탈출 캡슐 탑승: 캡슐 안으로 들어가 함께 땅속으로 내려간 뒤 정산
    bool boardOn; float boardAge; Raid.Ex boardEx; Vector3 boardFrom;
    public bool Boarding => boardOn;
    public void Board(Raid.Ex ex) { if (boardOn || Done) return; boardOn = true; boardAge = 0; boardEx = ex; boardFrom = GlobalPosition; introBase = new Vector3(ex.Pos.X, ex.Pos.Y, ex.Pos.Z); raid.Hud.Bag.Close(); CancelKit(); }
    void BoardStep(float dt)
    {
        boardAge += dt;
        float m = Mathf.Clamp(boardAge / .5f, 0, 1); m = m * m * (3 - 2 * m);
        float dn = Mathf.Clamp((boardAge - .9f) / 1.3f, 0, 1), y = -Raid.CapDepth * dn * dn;   // 문이 닫히고 천천히 → 빠르게 가라앉는다
        GlobalPosition = boardFrom.Lerp(introBase, m) + Vector3.Up * y; Velocity = Vector3.Zero;
        boardEx.Capsule.Position = new Vector3(0, y, 0); boardEx.CapDoor.Visible = boardAge < .8f;
        if (boardAge > .9f && boardAge - dt <= .9f) { raid.Hud.Kick(.4f); Vfx.Dust(raid, introBase + Vector3.Up * .2f, 1.2f); }
        model.Visible = boardAge < .8f;
        ((MechRig)model).Anim.Apply(dt, new Pose { Ground = true, LocalVel = m < 1 ? Vector3.Back * -3 : Vector3.Zero, Swing = -1, Roll = L.Roller });
        if (boardAge >= 2.4f) { boardOn = false; Extract(); }
    }
    public void StartIntro()
    {
        if (In.Bot && !OS.GetCmdlineUserArgs().Contains("--intro")) return;
        introOn = true; introAge = -.8f; introHit = false;   // 처음 0.8초는 닫힌 해치를 보여 준다
        introBase = new Vector3(Position.X, 0, Position.Z);
        introRoot = new Node3D { Name = "LiftHatch" }; raid.AddChild(introRoot); introRoot.GlobalPosition = introBase; introRoot.Rotation = new Vector3(0, Yaw, 0);
        var steel = new Color(.24f, .25f, .27f); var amber = new Color(1, .62f, .15f);
        hole = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3.6f, .02f, 3.6f) }, Position = new Vector3(0, .015f, 0), MaterialOverride = M.Mat(new Color(.01f, .01f, .015f)), Visible = false }; introRoot.AddChild(hole);
        foreach (var (pos, size) in new[] { (new Vector3(0, .03f, 1.95f), new Vector3(4.3f, .06f, .35f)), (new Vector3(0, .03f, -1.95f), new Vector3(4.3f, .06f, .35f)), (new Vector3(1.95f, .03f, 0), new Vector3(.35f, .06f, 4.3f)), (new Vector3(-1.95f, .03f, 0), new Vector3(.35f, .06f, 4.3f)) })
            introRoot.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = pos, MaterialOverride = M.Mat(steel * .8f) });   // 해치 테두리
        for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + Mathf.Pi / 4; introRoot.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(.25f, .12f, .25f) }, Position = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.75f + Vector3.Up * .06f, MaterialOverride = M.Mat(amber, true) }); }   // 모서리 경고등
        Node3D Door(float sx)
        {
            var d = new Node3D { Position = new Vector3(sx * .9f, .05f, 0) }; introRoot.AddChild(d);
            d.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.8f, .1f, 3.6f) }, MaterialOverride = M.Mat(steel) });
            for (int k = 0; k < 4; k++) d.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.4f, .02f, .22f) }, Position = new Vector3(0, .06f, -1.35f + k * .9f), MaterialOverride = M.Mat(k % 2 == 0 ? amber * .9f : new Color(.08f, .08f, .08f)) });   // 줄무늬
            return d;
        }
        doorA = Door(-1); doorB = Door(1);
        plat = new Node3D(); introRoot.AddChild(plat);
        plat.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3.5f, .3f, 3.5f) }, Position = new Vector3(0, -.15f, 0), MaterialOverride = M.Mat(new Color(.3f, .31f, .33f)) });
        plat.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.4f, .02f, 2.4f) }, Position = new Vector3(0, .01f, 0), MaterialOverride = M.Mat(new Color(.4f, .8f, 1f), true, .5f) });
        plat.Position = new Vector3(0, -IntroDepth, 0);
        GlobalPosition = introBase + Vector3.Up * -IntroDepth; Velocity = Vector3.Zero;
    }
    void IntroStep(float dt)
    {
        introAge += dt;
        float o = Mathf.Clamp(introAge / IntroOpen, 0, 1); o = o * o * (3 - 2 * o);
        hole.Visible = introAge > .05f && introAge < IntroRise1;
        doorA.Position = new Vector3(-.9f - 1.9f * o, .05f - .2f * o, 0); doorB.Position = new Vector3(.9f + 1.9f * o, .05f - .2f * o, 0);   // 문이 옆으로 밀려 땅속으로 들어간다
        float r = Mathf.Clamp((introAge - IntroRise0) / (IntroRise1 - IntroRise0), 0, 1);
        float y = -IntroDepth * (1 - r * r * r);   // 점점 빨라지다가 맨 위에서 '탁' 멈춘다
        plat.Position = new Vector3(0, y, 0);
        GlobalPosition = introBase + Vector3.Up * y; Velocity = Vector3.Zero;
        if (r >= 1 && !introHit) { introHit = true; raid.Hud.Kick(.9f); Vfx.Dust(raid, introBase + Vector3.Up * .2f, 1.4f); }
        ((MechRig)model).Anim.Apply(dt, new Pose { Ground = true, Crouch = introAge < IntroRise1 + .18f, Swing = -1, Roll = L.Roller });
        if (introAge >= IntroLen) { introOn = false; GlobalPosition = introBase + Vector3.Up * .05f; }
    }
    public override void _PhysicsProcess(double d)
    {
        float dt = (float)d;
        if (introOn && !Done) { IntroStep(dt); Send(dt); return; }
        if (boardOn && !Done) { BoardStep(dt); Send(dt); return; }
        HurtT -= dt; TargetT -= dt; recoil = Mathf.MoveToward(recoil, 0, dt * .25f); StaggerT -= dt; BrakeT -= dt; InvT -= dt;
        impDelay -= dt; if (impDelay <= 0) Imp = Mathf.Max(0, Imp - L.Stability * .35f * dt);
        CdK -= dt; noiseT -= dt;
        if (Done) return;
        bool cap = (Input.MouseMode == Input.MouseModeEnum.Captured || In.Bot) && !UiOpen;
        if (Downed)
        {
            DownT -= dt; Velocity = new Vector3(0, Velocity.Y - T.Gravity * dt, 0); MoveAndSlide();
            if (DownT <= 0 || !raid.AnyoneElseActive()) Die("쓰러진 뒤 구조되지 못함");
            ((MechRig)model).Anim.Apply(dt, new Pose { Ground = true, Downed = true, Swing = -1 });
            Send(dt); return;
        }
        float bag = Bag.Weight + Safe.Weight, mul = L.EnMult(bag), sp = L.SpeedMult(bag);
        var fwd = new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw)); var right = new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw));
        float ix = (In.Key(Key.D) ? 1 : 0) - (In.Key(Key.A) ? 1 : 0), iz = (In.Key(Key.W) ? 1 : 0) - (In.Key(Key.S) ? 1 : 0);
        if (!cap) ix = iz = 0;
        var wish = (fwd * iz + right * ix); if (wish.LengthSquared() > 0) wish = wish.Normalized();
        if (StaggerT > 0 || BrakeT > 0) wish = Vector3.Zero;
        bool ground = IsOnFloor(); bool consuming = false;
        qbCd -= dt;
        var hv = new Vector3(Velocity.X, 0, Velocity.Z); float vy = Velocity.Y;
        Aiming = cap && In.Btn(MouseButton.Right);
        bool space = cap && In.Key(Key.Space), spaceE = space && !pSpace; pSpace = space;
        bool ctrl = cap && In.Key(Key.Ctrl), ctrlE = ctrl && !pCtrl; pCtrl = ctrl; ctrlHeld = ctrl ? ctrlHeld + dt : 0;
        bool shift = cap && In.Key(Key.Shift);
        if (ground) airT = 0; else airT += dt;
        // X: 퀵 턴. EN을 써서 0.25초 만에 뒤로 돈다
        if (Edge(ref pX, cap && In.Key(Key.X)) && turnLeft <= 0 && !Exhausted && StaggerT <= 0 && !InCover) { turnLeft = Mathf.Pi; En -= 200 * mul; consuming = true; Vfx.BoostBurst(raid, Center, -fwd); }
        if (turnLeft > 0) { float st = Mathf.Min(turnLeft, 12.5f * dt); Yaw += st; turnLeft -= st; }

        // ----- 엄폐: 엄폐물 쪽으로 움직이며 Ctrl -----
        var space3 = GetWorld3D().DirectSpaceState;
        Godot.Collections.Dictionary Ray(Vector3 from, Vector3 to) => space3.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, T.LWorld));
        CoverAhead = false;
        if (!InCover && ground && lungeT <= 0 && !Ab && qbT <= 0)
        {
            var probe = wish.LengthSquared() > 0 ? wish : fwd;
            var r = Ray(GlobalPosition + Vector3.Up * .5f, GlobalPosition + Vector3.Up * .5f + probe * 1.9f);
            if (r.Count > 0 && Mathf.Abs(r["normal"].AsVector3().Y) < .35f)
            {
                CoverAhead = true;
                if (ctrlE && wish.LengthSquared() > 0 && wish.Dot(-r["normal"].AsVector3()) > .5f)
                {   // 미끄러져 들어가 붙는다
                    var n = r["normal"].AsVector3(); n.Y = 0; coverN = n.Normalized(); var hp = r["position"].AsVector3();
                    GlobalPosition = new Vector3(hp.X, GlobalPosition.Y, hp.Z) + coverN * .5f; InCover = true; ctrlE = false; ctrlHeld = -99; leaveT = 0; hv = Vector3.Zero; CancelKit();
                }
            }
        }
        if (InCover)
        {
            var tan = coverN.Cross(Vector3.Up); float along = wish.Dot(tan), away = wish.Dot(coverN);
            var basePos = GlobalPosition - tan * lean; lean = 0; AtEdge = false; hv = Vector3.Zero;
            bool Wall(Vector3 at, float h) => Ray(at + Vector3.Up * h, at + Vector3.Up * h - coverN * 1.3f).Count > 0;
            if (!Wall(basePos, .5f)) { GlobalPosition = basePos; LeaveCover(); }
            else
            {
                CoverLow = !Wall(basePos, 1.45f);
                float edge = 0;
                if (Mathf.Abs(along) > .3f && !Aiming)
                {
                    var np = basePos + tan * Mathf.Sign(along) * 3.2f * sp * dt;
                    if (Wall(np + tan * Mathf.Sign(along) * .35f, .5f)) hv = tan * Mathf.Sign(along) * 3.2f * sp; else { AtEdge = true; edge = Mathf.Sign(along); }
                }
                foreach (float s in new[] { -1f, 1f }) if (!Wall(basePos + tan * s * .8f, .5f)) { AtEdge = true; if (edge == 0) edge = s; }
                // 높은 엄폐물: 모서리에서 조준하면 옆으로 몸을 내민다. 낮은 엄폐물: 조준하면 일어선다
                if (Aiming && !CoverLow && AtEdge) lean = edge * .95f;
                GlobalPosition = basePos + tan * lean;
                if (away > .5f) { leaveT += dt; if (leaveT > .18f) LeaveCover(); } else leaveT = 0;
                if (ctrlE && CoverLow && away < -.3f) { ctrlE = false; ctrlHeld = -99; LeaveCover(); lungeDir = -coverN; lungeSpeed = 5.5f; lungeFlat = true; lungeT = .6f; lungeTarget = null; vy = 8.4f; }   // W+Ctrl: 넘어가기
                else if (ctrlE) LeaveCover();                                   // 그 밖의 Ctrl: 엄폐에서 굴러 나간다(아래 회피)
                else if (spaceE) { spaceE = false; LeaveCover(); vy = JumpV; }
            }
        }
        // ----- Ctrl 짧게: 타이밍 회피(누른 직후 0.2초 무적). 길게: 회피에서 이어서 360도 부스트 -----
        if (ctrlE && qbCd <= 0 && !Exhausted && StaggerT <= 0 && lungeT <= 0)
        { qbDir = wish.LengthSquared() > 0 ? wish : -fwd; qbT = T.QbTime; qbCd = T.QbCd; InvT = T.DodgeInv; En -= T.QbCost * L.QbCostMul * mul; consuming = true; raid.Hud.Kick(.4f); CancelKit(); Vfx.BoostBurst(raid, Center - qbDir * .3f, qbDir); if (ground) Vfx.Dust(raid, GlobalPosition, 1.1f, 5); }
        bool abWas = Ab; Ab = ctrl && ctrlHeld >= T.AbHold && !Exhausted && StaggerT <= 0 && BrakeT <= 0 && !InCover;
        if (Ab && !abWas) { if (En < T.AbStart) { Ab = false; ctrlHeld = -99; } else { En -= T.AbStart; abDir = AbWant(wish); qbT = 0; LeaveCover(); } }   // 시동 비용
        if (Ab) { CancelKit(); var want = AbWant(wish); float ang = abDir.AngleTo(want); float rate = wish.LengthSquared() > 0 ? 420 : T.AbTurn; if (ang > 2.6f) abDir = want; else if (ang > .001f) abDir = abDir.Slerp(want, Mathf.Min(1, Mathf.DegToRad(rate) * dt / ang)).Normalized(); }   // 선회 제한
        if (StaggerT > 0) LeaveCover();
        bool wantCrouch = InCover && CoverLow && !Aiming && lungeT <= 0;
        if (wantCrouch != Crouched)
        {
            Crouched = wantCrouch; ((CapsuleShape3D)col.Shape).Height = Crouched ? 1.0f : 1.6f; col.Position = new Vector3(0, Crouched ? .5f : .8f, 0);
        }

        bool ascending = false;
        if (lungeT > 0)
        {   // 베기 전진·넘어가기·킥: 정해진 방향으로 밀고 나간다. 표적이 있으면 초당 120도까지 따라 꺾는다
            lungeT -= dt;
            if (lungeTarget != null && IsInstanceValid(lungeTarget) && !lungeTarget.Dead)
            {
                var want = (lungeTarget.Aim - Center).Normalized(); if (lungeFlat) { want.Y = 0; want = want.Normalized(); } float ang = lungeDir.AngleTo(want);
                if (ang > .001f) lungeDir = lungeDir.Slerp(want, Mathf.Min(1, Mathf.DegToRad(120) * dt / ang)).Normalized();
            }
            hv = new Vector3(lungeDir.X, 0, lungeDir.Z) * lungeSpeed;
            if (lungeFlat) vy -= T.Gravity * dt; else vy = lungeDir.Y * lungeSpeed;
        }
        else if (Ab)
        {   // Ctrl 부스트: WASD 방향으로 계속 난다
            var v = abDir * T.AbSpeed * sp * (L.Tank ? 1.15f : 1) * L.DashMul; hv = hv.MoveToward(new Vector3(v.X, 0, v.Z), 90 * dt);
            if (space) { vy = ground && spaceE ? Mathf.Max(vy, JumpV) : Mathf.MoveToward(vy, Mathf.Max(T.Ascend * (L.Tank ? .7f : 1), v.Y), 60 * dt); En -= T.AscendDrain * mul * dt; ascending = true; }   // 부스트 중 Space: 앞으로 날면서 위로 오른다
            else vy = Mathf.MoveToward(vy, v.Y, 90 * dt);
            En -= T.AbDrain * L.DashCost * mul * dt; consuming = true;
        }
        else if (!InCover)
        {
            bool roll = (L.Roller || L.Tank) && ground;
            // Shift: 그라운드 부스트. 땅에서 EN을 조금씩 쓰며 빠르게 미끄러진다
            GroundBoost = shift && ground && wish.LengthSquared() > 0 && !Exhausted && !Aiming;
            bool hover = L.Quad && !ground && space && airT > .9f && !Exhausted;
            float top = (ground ? (Aiming ? T.Walk * .6f : T.Walk) * (roll ? T.RollerMul : 1) * (GroundBoost ? (L.Tank ? 2.2f : 1.9f) * L.DashMul : 1) : T.AirBoost * (hover ? 1.15f : 1)) * sp;
            hv = hv.MoveToward(wish * top, (ground ? (roll ? 12 : 45) : 22) * dt);   // 롤러·탱크는 천천히 붙고 천천히 선다(미끄러짐)
            if (GroundBoost) { En -= 75 * L.DashCost * mul * dt; consuming = true; }
            if (qbT > 0) { qbT -= dt; hv = qbDir * Mathf.Lerp(T.Walk * sp, T.QbSpeed * sp * L.QbSpeedMul * L.DashMul * (L.Tank ? .85f : 1), qbT / T.QbTime); }
            bool climb = L.Tank && IsOnWall() && !Exhausted && wish.LengthSquared() > 0 && wish.Dot(-GetWallNormal() with { Y = 0 }) > .5f;
            if (climb) { vy = 6.5f; hv += -GetWallNormal() with { Y = 0 } * 2f; En -= 40 * mul * dt; consuming = true; }   // 탱크: 벽에 대고 밀면 무한궤도로 타고 오른다
            else if (ground && spaceE) vy = JumpV;
            else if (hover) { vy = Mathf.MoveToward(vy, 0, 40 * dt); En -= 70 * mul * dt; consuming = true; ascending = true; }   // 4족: 공중에서 Space를 계속 누르면 제자리에 떠 있는다
            else if (space && !ground && !Exhausted) { vy = Mathf.MoveToward(vy, T.Ascend * (L.Tank ? .7f : 1), 45 * dt); En -= T.AscendDrain * mul * dt; consuming = true; ascending = true; }   // 점프 부스터: 공중에서 Space를 누르고 있으면 떠오른다
            else if (!ground) vy = Mathf.Max(vy - T.Gravity * dt, -40);
        }
        else if (!ground) vy = Mathf.Max(vy - T.Gravity * dt, -40);
        Boosting = ascending || Ab || qbT > 0 || GroundBoost;
        // 재생 쉴드
        ShieldWait -= dt; ShieldHit -= dt; if (ShieldWait <= 0 && Shield < L.ShieldMax) Shield = Mathf.Min(L.ShieldMax, Shield + L.ShieldMax * .5f * dt);
        BarrierT -= dt; if (BarrierT <= 0) BarrierHp = 0;
        if (DomeT > 0) { DomeT -= dt; raid.ClearEProj(domePos, 8); if (DomeT <= 0 && IsInstanceValid(domeMesh)) domeMesh.QueueFree(); }
        if (consuming) enDelay = T.EnDelay; else { enDelay -= dt; if (enDelay <= 0) En = Mathf.Min(L.EnMax, En + L.EnRegen * (ground ? 1.6f : .6f) * dt); }
        if (En <= 0) { En = 0; Exhausted = true; }
        if (Exhausted && En >= L.EnMax * .3f) Exhausted = false;
        var wind = Vector3.Zero;
        if (City.Map == 3 && !ground) { var wd = City.Wind(raid.Time, raid.Seed, out int wph); if (wph == 2) wind = wd * 7.5f; }   // 돌풍: 공중에 있을 때만 밀린다
        Velocity = hv + Vector3.Up * vy + wind; MoveAndSlide();
        if (GlobalPosition.Y < -40) GlobalPosition = new Vector3(GlobalPosition.X, 5, GlobalPosition.Z);
        Rotation = new Vector3(0, Yaw, 0);
        // 자세와 이펙트
        var rig = (MechRig)model; bool swinging = swingT > 0;
        bool aimR = Aiming && Hands[0].Gun, aimL = Aiming && Hands[1].Gun;
        rig.Anim.Apply(dt, new Pose { LocalVel = Basis.FromEuler(new Vector3(0, Yaw, 0)).Inverse() * Velocity, Ground = IsOnFloor(), Crouch = Crouched, Aim = Aiming, AimR = aimR, AimL = aimL, FireR = fireR, FireL = fireL, Boost = Ab || qbT > 0, Ascend = ascending, Downed = Downed, Stagger = StaggerT > 0, Kit = KitT >= 0, Thrust = swingFull, Firing = recoil > .004f, Swing = swinging ? swingAge / (swingAge + swingT) : -1, SwingR = swingHand == 0, Combo = combo, Pitch = Pitch, Recoil = recoil, Roll = L.Roller && IsOnFloor() });
        if (rig.Anim.Stepped && Speed > 5) Vfx.Dust(raid, GlobalPosition, .7f, 2);
        if (L.Roller && IsOnFloor() && Speed > 4 && GD.Randf() < .3f) Vfx.Dust(raid, GlobalPosition, .4f, 1);
        if (IsOnFloor() && !wasGround && lastVy < -9) Vfx.Dust(raid, GlobalPosition, 1.6f, 8);
        wasGround = IsOnFloor(); lastVy = vy;
        var bt = rig.Anim.Tip(swingHand); var bb = rig.Anim.Base(swingHand);
        if (swinging && bt != null)
        {
            var tp = bt.GlobalPosition; var bp = bb.GlobalPosition;
            if (trailOn) Vfx.Trail(raid, trailBase, trailTip, bp, tp, swingFull ? new Color(1, 1, .8f) : new Color(.45f, 1, .9f));
            trailTip = tp; trailBase = bp; trailOn = true;
        }
        else trailOn = false;
        // 수몰 옥상가의 부식 안개
        if (City.Map != 3 && City.Zone(GlobalPosition) == 2 && GlobalPosition.Y < City.HazeY - 1) { HazeT += dt; if (HazeT > .25f) { HazeT = 0; TakeDamage(45, true); } }
        // 숲: 수관층 위(58m)로 1.5초 넘게 떠 있으면 대공 포자 포대가 쏜다
        if (City.Map == 1 && GlobalPosition.Y > City.FlakY && City.Zone(GlobalPosition) != 4) { FlakT += dt; if (FlakT > 1.5f) { FlakT -= .3f; TakeDamage(70, true); Vfx.Explosion(raid, Center + new Vector3(GD.Randf() * 6 - 3, GD.Randf() * 4, GD.Randf() * 6 - 3), 1.5f, new Color(1, .4f, .8f)); } }
        else FlakT = Mathf.Max(0, FlakT - dt * 2);
        // 비공정: 구름바다로 떨어지면 그대로 끝
        if (City.Map == 3 && GlobalPosition.Y < City.FallY && !Done) { Die("구름바다로 추락"); return; }

        fireR = fireL = false;
        if (cap) Weapons(dt);
        if (KitT >= 0) { KitT += dt; if (KitT >= T.KitCast) { KitT = -1; if (Bag.Take(Items.Kit, 1) || Safe.Take(Items.Kit, 1)) { Ap = Mathf.Min(L.MaxAp, Ap + L.MaxAp * .5f); raid.Hud.Msg("수리 완료"); } } }
        for (int h = 0; h < 2; h++) { Hands[h].Cd -= dt; CdS[h] -= dt; }
        CdG -= dt;
        Send(dt);
    }

    void Send(float dt)
    {
        sendT -= dt; if (sendT > 0 || !Main.Net.Online) return; sendT = .05f;
        Main.Net.SendState(GlobalPosition, Yaw, (Boosting ? 1 : 0) | (Downed ? 2 : 0) | (Done ? 4 : 0) | (Crouched ? 8 : 0) | (Aiming ? 16 : 0) | (swingT > 0 ? 32 : 0) | (IsOnFloor() ? 64 : 0) | (swingHand == 0 ? 128 : 0));
    }

    public Vector3 Muzzle(int h)
    {
        var mz = model is MechRig mr ? mr.Anim.Muzzle(h) : null;
        if (mz != null && Aiming) return mz.GlobalPosition;
        return GlobalPosition + Basis.FromEuler(new Vector3(0, Yaw, 0)) * new Vector3(h == 0 ? .25f : -.25f, Crouched ? .75f : 1.15f, -.8f);
    }
    Vector3 ShoulderPos(int k)
    {
        var n = model is MechRig mr ? (k == 0 ? mr.Anim.ShoulderR : mr.Anim.ShoulderL) : null;
        return n != null ? n.GlobalPosition : GlobalPosition + Basis.FromEuler(new Vector3(0, Yaw, 0)) * new Vector3(k == 0 ? .3f : -.3f, 1.6f, .2f);
    }
    // 조준점이 가리키는 곳(카메라에서 쏜 광선). TPS: 총알은 총구에서 이 지점으로 간다
    public (Vector3 point, Enemy e, int part) AimPoint(float range, Vector3 dir)
    {
        var start = Cam.GlobalPosition + dir * 1.5f; var (end, e, part, hit) = raid.Scan(start, start + dir * range);
        if (e == null) { var near = raid.NearRay(start, dir, start.DistanceTo(end), .55f); if (near != null) { e = near; part = e.NearestPart(start + dir * (e.Aim - start).Dot(dir)); end = e.Aim; } }
        return (end, e, part);
    }

    // 근접 상태(HUD가 읽는다)
    public float ChargeT; public int ChargeHand = -1; int combo, swingHand = 1, queuedHand = -1; float comboT, bladeDmgMul = 1, kickT = -1, swingT, swingAge, swingFx; bool swingFull; Enemy lungeTarget, lastLook; readonly HashSet<int> swingHit = new();
    public WDef Shoulder(int k) => W.Get(L.Wp(2 + k));
    bool HandDown(int h) => h == 0 ? In.Btn(MouseButton.Left) : In.Key(Key.F);

    void Weapons(float dt)
    {
        var dir = AimDir;
        var look = AimPoint(300, dir); if (look.e != null) { Target = look.e; TargetT = 2.5f; }
        lastLook = look.e; comboT -= dt;
        float rangeK = L.AimRange / 140f;
        // ----- 손 무기: 좌클릭 = 오른손, F = 왼손. 총이면 사격, 칼이면 베기 -----
        for (int h = 0; h < 2; h++)
        {
            var hs = Hands[h]; if (hs.W == null) continue; var w = hs.W;
            bool down = HandDown(h), edge = h == 0 ? Edge(ref pL, down) : Edge(ref pF, down);
            if (w.HeatPer > 0) { hs.HeatLock -= dt; if (hs.HeatLock <= 0) hs.Heat = Mathf.Max(0, hs.Heat - w.Cool * dt); if (hs.Overheat && hs.Heat <= 0) hs.Overheat = false; }
            if (hs.Gun)
            {
                if (hs.ReloadT > 0) { hs.ReloadT -= dt; if (hs.ReloadT <= 0) hs.Mag = w.Mag; }
                bool can = hs.Cd <= 0 && hs.ReloadT <= 0 && !hs.Overheat && StaggerT <= 0;
                if (hs.BurstLeft > 0)
                {   // 점사: 정해진 발수를 짧은 간격으로 이어 쏜다
                    hs.BurstT -= dt;
                    if (hs.ReloadT > 0 || StaggerT > 0) hs.BurstLeft = 0;
                    else if (hs.BurstT <= 0) { hs.BurstLeft--; hs.BurstT = w.BurstGap; Fire(h, dir, rangeK); }
                }
                else if (w.Mode == 1 || w.Mode == 2) { if (edge && can) { if (w.Mode == 2) { hs.BurstLeft = w.Burst; hs.BurstT = 0; } else Fire(h, dir, rangeK); } }
                else if (w.Mode == 3)
                {   // 충전식: 누르고 있으면 차오르고, 놓으면 쏜다(가득 차면 강한 한 발)
                    if (down && can) hs.Charge = Mathf.Min(w.ChargeTime, hs.Charge + dt);
                    else if (!down && hs.Charge > 0) { bool full = hs.Charge >= w.ChargeTime; hs.Charge = 0; if (can) Fire(h, dir, rangeK, full ? w.ChargeMult : 1, full); }
                }
                else if (down && can) Fire(h, dir, rangeK);
            }
            else if (w.Saw)
            {   // 체인톱: 누르는 동안 앞의 적을 계속 갈아 낸다(과열식)
                if (down && !hs.Overheat && StaggerT <= 0)
                {
                    hs.SawT -= dt; CancelKit(); if (h == 0) fireR = true; else fireL = true;
                    if (hs.SawT <= 0)
                    {
                        hs.SawT = w.Rate; hs.Heat += w.HeatPer; hs.HeatLock = .4f; if (hs.Heat >= 100) { hs.Overheat = true; raid.Hud.Warn("체인톱 과열"); }
                        var c = Center + dir * 2.4f; Fx.Boom(raid, c, .3f, new Color(1, .75f, .3f), .05f);
                        foreach (var e in raid.Enemies.Values) { if (e.Dead) continue; var to = e.Aim - Center; if (to.Length() > w.Reach + e.Radius || to.Normalized().Dot(dir) < .3f) continue; raid.PlayerHit(e, e.NearestPart(c), w.Dmg * L.Dmg(h), w.Imp, w.Direct, c); raid.Hud.Kick(.2f); }
                        if (noiseT <= 0) { noiseT = .5f; Main.Net.Noise(Center, 25); }
                    }
                }
            }
            else if (edge && StaggerT <= 0 && kickT < 0)
            {
                CancelKit();
                if (Ab) { if (CdK <= 0 && En > T.KickCost * .5f) { kickT = .12f; lungeDir = dir; lungeTarget = null; lungeFlat = false; lungeSpeed = T.AbSpeed; lungeT = .2f; CdK = T.KickCd; En -= T.KickCost; enDelay = T.EnDelay; } }   // 부스트 킥
                else if (swingT > 0) queuedHand = h;
                else if (combo > 0) StartSwing(h, false);
                else if (hs.Cd <= 0) { ChargeHand = h; ChargeT = 0; }
            }
        }
        if (combo > 0 && comboT <= 0 && swingT <= 0) { Hands[swingHand].Cd = Hands[swingHand].W?.Cd ?? 1; combo = 0; }
        if (ChargeHand >= 0)
        {   // 길게 누르면 찌르기
            var w = Hands[ChargeHand].W; ChargeT += dt; bool full = ChargeT >= w.ChargeTime;
            if (!HandDown(ChargeHand) || full) { int hh = ChargeHand; ChargeHand = -1; ChargeT = 0; StartSwing(hh, full); }
        }
        if (swingT > 0)
        {
            var wl = Hands[swingHand].W;
            swingT -= dt; swingAge += dt;
            if (swingAge >= wl.Windup)
            {   // 전진하는 내내 칼날이 살아 있다: 지나가며 닿는 적을 한 번씩 벤다
                float reach = wl.Reach * (swingFull ? 1.2f : 1), cos = Mathf.Cos(Mathf.DegToRad(wl.Arc / 2));
                foreach (var e in raid.Enemies.Values)
                {
                    if (e.Dead || swingHit.Contains(e.Id)) continue; var to = e.Aim - Center; float dist = to.Length();
                    if (dist > reach + e.Radius || (dist > e.Radius + 1 && to.Normalized().Dot(lungeDir) < cos)) continue;
                    swingHit.Add(e.Id); raid.PlayerHit(e, e.NearestPart(Center + lungeDir * reach * .5f), wl.Dmg * L.Dmg(swingHand) * bladeDmgMul, wl.Imp * (swingFull ? 2.2f : 1), wl.Direct, e.Aim); raid.Hud.Kick(.6f);
                }
                swingFx -= dt; if (swingFx <= 0) { swingFx = .07f; var c = Center + lungeDir * reach * .6f; Fx.Boom(raid, c, reach * .55f, swingFull ? new Color(1, 1, .8f) : new Color(.4f, 1, .9f), .12f); Main.Net.SendFx(3, c, c); }
            }
            if (swingT <= 0)
            {
                if (swingFull || combo >= wl.Combo)
                {   // 연격 끝. 양손 칼이면 다른 손으로 바로 이어 벤다
                    combo = 0; Hands[swingHand].Cd = wl.Cd;
                    if (queuedHand >= 0 && queuedHand != swingHand && Hands[queuedHand].Cd <= 0) { int q = queuedHand; queuedHand = -1; StartSwing(q, false); } else queuedHand = -1;
                }
                else { comboT = .55f; if (queuedHand >= 0) { int q = queuedHand; queuedHand = -1; StartSwing(q, false); } }
            }
        }
        if (kickT >= 0)
        {
            kickT -= dt;
            if (kickT < 0)
            {
                var c = Center + dir * 1.5f; Fx.Boom(raid, c, 2.6f, new Color(1, .7f, .3f), .15f); Main.Net.SendFx(3, c, c); BrakeT = .3f;
                foreach (var e in raid.Enemies.Values) if (!e.Dead && e.Aim.DistanceTo(c) < 3 + e.Radius) { raid.PlayerHit(e, 0, W.KickDmg * L.D[2].B, W.KickImp, W.KickDirect, e.Aim); raid.Hud.Kick(.8f); }
            }
        }
        // ----- 어깨 무기: E = 오른어깨, Q = 왼어깨. 조준한 지점으로 미사일 다발 / 캐논(지상에서 쏘면 반동으로 잠깐 멈춘다) -----
        for (int k = 0; k < 2; k++)
        {
            var wb = Shoulder(k); bool press = k == 0 ? Edge(ref pE, In.Key(Key.E)) : Edge(ref pQ, In.Key(Key.Q));
            if (wb == null) continue;
            float sk = L.Dmg(2 + k) * L.EnergyK(wb);
            if (press && CdS[k] <= 0 && StaggerT <= 0)
            {
                CdS[k] = wb.Cd; CancelKit(); if (wb.SKind != 5) Main.Net.Noise(Center, 35);
                switch (wb.SKind)
                {
                    case 1: case 7:
                    {   // 직사 캐논 / 유탄 캐논(포물선). 탱크·4족이 아니면 땅에서 쏠 때 반동으로 잠깐 멈춘다
                        var mz = ShoulderPos(k); bool arc = wb.SKind == 7;
                        var v = arc ? Lob(mz, look.point, wb.ProjSpeed) : (look.point - mz).Normalized() * wb.ProjSpeed;
                        raid.SpawnPProj(true, arc ? 2 : 1, mz, v, look.point, wb.Dmg * sk, wb.Imp, wb.Direct, wb.Blast); Main.Net.SendFx(arc ? 12 : 2, mz, look.point); recoil += .03f;
                        if (IsOnFloor() && !L.HeavyOk) BrakeT = .35f;
                        break;
                    }
                    case 4: LcT[k] = wb.ChargeTime; raid.Hud.Msg("광선 캐논 충전..."); if (!L.HeavyOk && IsOnFloor()) BrakeT = wb.ChargeTime + .25f; break;   // 긴 레이저: 충전 뒤 발사
                    case 5: ShieldT[k] = wb.ChargeTime; break;
                    case 6: DroneT[k] = wb.ChargeTime; droneFire[k] = .5f; SpawnDrones(k); break;
                    default: missLeft[k] = wb.Salvo; missT[k] = 0; break;
                }
            }
            if (LcT[k] >= 0)
            {
                LcT[k] -= dt; var mz = ShoulderPos(k);
                if (GD.Randf() < .5f) Fx.Boom(raid, mz, .35f + (1 - LcT[k] / wb.ChargeTime) * .4f, wb.Tint, .05f);
                if (LcT[k] < 0) { PierceBeam(mz, AimDir, 420, wb.Dmg * sk, wb.Imp, wb.Direct, wb.Tint, .3f); recoil += .05f; raid.Hud.Kick(.9f); }
            }
            if (ShieldT[k] > 0) { ShieldT[k] -= dt; if (GD.Randf() < .3f) Fx.Boom(raid, Center + new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw)) * 1.1f, .9f, new Color(.4f, .8f, 1, .5f), .06f); }
            if (DroneT[k] > 0)
            {   // 드론: 내 양옆 위에 떠서 표적(없으면 조준한 적)을 쏜다
                DroneT[k] -= dt; droneFire[k] -= dt; float t0 = (float)Time.GetTicksMsec() / 1000f;
                for (int i = 0; i < drones[k].Count; i++) { var dn = drones[k][i]; if (!IsInstanceValid(dn)) continue; float a = t0 * 2.2f + i * Mathf.Pi + k * 1.3f; dn.GlobalPosition = dn.GlobalPosition.Lerp(Center + new Vector3(Mathf.Cos(a) * 1.6f, 1.4f + Mathf.Sin(t0 * 3 + i) * .2f, Mathf.Sin(a) * 1.6f), Mathf.Min(1, dt * 8)); }
                var tg = Target != null && !Target.Dead && TargetT > 0 ? Target : lastLook;
                if (droneFire[k] <= 0 && tg != null && !tg.Dead)
                {
                    droneFire[k] = wb.Rate;
                    foreach (var dn in drones[k]) if (IsInstanceValid(dn) && dn.GlobalPosition.DistanceTo(tg.Aim) < wb.Eff && !raid.Blocked(dn.GlobalPosition, tg.Aim))
                    { Fx.Tracer(raid, dn.GlobalPosition, tg.Aim, wb.Tint, .07f, .08f); raid.PlayerHit(tg, tg.NearestPart(dn.GlobalPosition), wb.Dmg * sk, wb.Imp, wb.Direct, tg.Aim); Main.Net.SendFx(5, dn.GlobalPosition, tg.Aim); }
                }
                if (DroneT[k] <= 0) { foreach (var dn in drones[k]) if (IsInstanceValid(dn)) dn.QueueFree(); drones[k].Clear(); }
            }
            if (missLeft[k] > 0)
            {
                missT[k] -= dt;
                if (missT[k] <= 0)
                {
                    missT[k] = .07f; missLeft[k]--;
                    missT[k] = wb.SKind == 2 ? .1f : .07f;
                    var mz = ShoulderPos(k) + new Vector3(GD.Randf() - .5f, GD.Randf() - .5f, 0) * .15f;
                    bool vert = wb.SKind == 2;
                    var v = vert ? (Vector3.Up + new Vector3(GD.Randf() - .5f, 0, GD.Randf() - .5f) * .25f).Normalized() * 45 : (Vector3.Up * .8f + new Vector3(GD.Randf() - .5f, 0, GD.Randf() - .5f) * 1.2f + dir).Normalized() * (wb.ProjSpeed < 70 ? 26 : 34);
                    var pt = AimPoint(300, AimDir).point;
                    raid.SpawnPProj(true, 0, mz, v, pt, wb.Dmg * sk, wb.Imp, wb.Direct, wb.Blast, .7f * L.MissileHoming * (vert ? 2 : 1), vert ? .55f : 0, wb.SKind == 3, wb.Energy ? wb.Tint : new Color(1, .8f, .3f)); Main.Net.SendFx(1, mz, pt);
                }
            }
        }
        // ----- G: 코어 확장 어설트 펄스. 주변 탄을 지우고 큰 충격을 준다 -----
        if (Edge(ref pG, In.Key(Key.G)) && CdG <= 0 && StaggerT <= 0 && PulseLeft > 0 && L.Expansion != 40)
        {
            PulseLeft--;
            if (L.Expansion == 38) { CdG = 15; BarrierHp = 1500; BarrierT = 10; raid.Hud.Msg("펄스 장막: 10초간 피해 1500 흡수"); Fx.Boom(raid, Center, 3, new Color(.4f, .7f, 1), .3f); }
            else if (L.Expansion == 39)
            {   // 보호 펄스: 제자리에 탄을 지우는 반구
                CdG = 20; DomeT = 8; domePos = GlobalPosition; raid.Hud.Msg("보호 펄스: 8초간 반구 안의 탄을 막는다");
                if (IsInstanceValid(domeMesh)) domeMesh.QueueFree();
                domeMesh = new MeshInstance3D { Mesh = new SphereMesh { Radius = 8, Height = 16, RadialSegments = 24, Rings = 12 }, MaterialOverride = M.Mat(new Color(.4f, 1, .8f), true, .12f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                raid.AddChild(domeMesh); domeMesh.GlobalPosition = domePos; Main.Net.SendFx(6, domePos, domePos);
            }
            else
            {
                CdG = 35; Fx.Boom(raid, Center, 15, new Color(.5f, .9f, 1), .35f); Main.Net.SendFx(4, Center, Center); raid.Hud.Kick(1);
                foreach (var e in raid.Enemies.Values) if (!e.Dead && e.Aim.DistanceTo(Center) < 15 + e.Radius) raid.PlayerHit(e, 0, 350, 600, 1.2f, e.Aim);
                raid.ClearEProj(Center, 16); Imp = 0;
            }
        }
        if (Edge(ref pR, In.Key(Key.R))) Reload();
        if (Edge(ref pT, In.Key(Key.T))) UseKit();
    }
    // R: 두 손의 탄창식 총을 장전한다(이미 가득이면 그대로)
    public void Reload()
    {
        // 장전 중에 R을 한 번 더: 표시된 구간에 맞추면 그 자리에서 장전 완료, 빗나가면 0.6초 더 걸린다(한 번만)
        bool tried = false;
        foreach (var hs in Hands) if (hs.Gun && hs.ReloadT > 0 && hs.ArState == 0)
        {
            tried = true; float p = hs.ReloadP;
            if (p >= hs.ArZone && p <= hs.ArZone + HandSt.ArWidth) { hs.ArState = 1; hs.ReloadT = 0; hs.Mag = hs.W.Mag; hs.Cd = 0; raid.Hud.ActiveReload(true); }
            else { hs.ArState = 2; hs.ReloadT += .6f; hs.ReloadMax += .6f; raid.Hud.ActiveReload(false); }
        }
        if (tried) return;
        bool any = false;
        foreach (var hs in Hands) if (hs.Gun && hs.W.HeatPer <= 0 && hs.ReloadT <= 0 && hs.Mag < hs.W.Mag) { hs.StartReload(hs.W.Reload); any = true; }
        if (any) CancelKit();
    }
    // 포물선으로 aim에 떨어지도록 쏘는 속도(중력 20)
    static Vector3 Lob(Vector3 from, Vector3 aim, float speed)
    {
        var d = aim - from; var flat = new Vector3(d.X, 0, d.Z); float dist = Mathf.Max(1, flat.Length()), t = Mathf.Clamp(dist / speed, .3f, 3.5f);
        return flat / t + Vector3.Up * ((d.Y + .5f * 20 * t * t) / t);
    }
    // 관통 광선: 벽까지 뻗으며 지나는 적을 모두 맞힌다
    void PierceBeam(Vector3 from, Vector3 dir, float range, float dmg, float imp, float direct, Color c, float width)
    {
        var start = Cam.GlobalPosition + dir * 1.5f; var (end, _, _, _) = raid.Scan(start, start + dir * range, T.LWorld); float len = start.DistanceTo(end);
        foreach (var e in raid.Enemies.Values)
        {
            if (e.Dead) continue; float t = (e.Aim - start).Dot(dir); if (t < 0 || t > len) continue;
            if ((start + dir * t).DistanceTo(e.Aim) > e.Radius + .9f) continue;
            raid.PlayerHit(e, e.NearestPart(start + dir * t), dmg, imp, direct, e.Aim);
        }
        var vis = from + (end - from).Normalized() * Mathf.Min(1.2f, from.DistanceTo(end) * .5f);   // 내 화면을 덮지 않게 총구 조금 앞에서부터 그린다
        Fx.Tracer(raid, vis, end, c, width, .3f); Fx.Tracer(raid, vis, end, Colors.White, width * .35f, .3f); Fx.Boom(raid, end, width * 4, c, .15f);
        Main.Net.SendFx(7, from, end); Main.Net.Noise(from, 40);
    }
    void SpawnDrones(int k)
    {
        foreach (var dn in drones[k]) if (IsInstanceValid(dn)) dn.QueueFree(); drones[k].Clear();
        var c = Shoulder(k)?.Tint ?? new Color(.5f, 1, .8f);
        for (int i = 0; i < 2; i++) { var dn = new MeshInstance3D { Mesh = new SphereMesh { Radius = .18f, Height = .25f }, MaterialOverride = M.Mat(c, true) }; raid.AddChild(dn); dn.GlobalPosition = ShoulderPos(k); drones[k].Add(dn); }
    }
    void Fire(int h, Vector3 dir, float rangeK, float mult = 1, bool full = false)
    {
        var hs = Hands[h]; var w = hs.W;
        float spread = w.Spread * L.SpreadMul * (Aiming ? .3f : Crouched ? 3f : 1);   // 웅크린 채 쏘면 눈먼 사격(크게 퍼진다)
        CancelKit(); if (noiseT <= 0) { noiseT = .5f; Main.Net.Noise(Center, 30); }
        if (h == 0) fireR = true; else fireL = true;
        hs.Cd = w.Rate; var mz = Muzzle(h); recoil = Mathf.Min(recoil + w.Recoil * (Aiming ? .6f : 1), .12f); raid.Hud.Kick(.15f);
        if (w.HeatPer > 0) { hs.Heat += w.HeatPer * (full ? 3 : 1); hs.HeatLock = .5f; if (hs.Heat >= 100) { hs.Overheat = true; raid.Hud.Warn("과열! 냉각 중"); } }
        else { hs.Mag--; if (hs.Mag <= 0) { hs.BurstLeft = 0; hs.StartReload(w.Reload); } }
        float dk = L.Dmg(h) * mult * L.EnergyK(w);
        if (w.Proj >= 0)
        {   // 실체탄: 유도 미사일·포탄·유탄·플라스마·바늘
            var pt = AimPoint(400, dir).point;
            for (int i = 0; i < Math.Max(1, w.Salvo); i++)
            {
                var dd = (dir + new Vector3(GD.Randf() - .5f, GD.Randf() - .5f, GD.Randf() - .5f) * 2 * spread).Normalized();
                var v = w.Proj switch
                {
                    0 => (Vector3.Up * .45f + dd + new Vector3(GD.Randf() - .5f, GD.Randf() * .3f, GD.Randf() - .5f) * .7f).Normalized() * 30,
                    2 => Lob(mz, pt, w.ProjSpeed),
                    _ => (pt + (dd - dir) * pt.DistanceTo(mz) - mz).Normalized() * w.ProjSpeed,
                };
                raid.SpawnPProj(true, w.Proj, mz, v, pt, w.Dmg * dk, w.Imp, w.Direct, w.Blast, .7f * L.MissileHoming, 0, false, new Color(1, .8f, .3f));
                Main.Net.SendFx(10 + w.Proj, mz, pt);
            }
            Vfx.MuzzleFlash(raid, mz, dir, w.Proj == 3 ? w.Tint : new Color(1, .8f, .4f), 1.3f);
            return;
        }
        if (w.Beam && full) { PierceBeam(mz, dir, w.Eff * rangeK * 1.6f, w.Dmg * dk, w.Imp * 2, w.Direct, w.Tint, .28f); Vfx.MuzzleFlash(raid, mz, dir, w.Tint, 1.6f); return; }   // 가득 충전한 광선은 관통
        for (int i = 0; i < w.Pellets; i++)
        {
            var dd = (dir + new Vector3(GD.Randf() - .5f, GD.Randf() - .5f, GD.Randf() - .5f) * 2 * spread).Normalized();
            var (end, e, part) = AimPoint(w.Eff * rangeK * 1.6f, dd);
            if (w.Mode == 4) { end = mz + (end - mz).LimitLength(w.Eff * 1.1f); if (e != null && e.Aim.DistanceTo(mz) > w.Eff * 1.1f + e.Radius) e = null; Fx.Boom(raid, mz.Lerp(end, GD.Randf()), .5f + GD.Randf() * .6f, w.Tint, .12f); }   // 화염: 짧은 원뿔
            Fx.Tracer(raid, mz, end, w.Tint, w.Beam ? .09f : w.Mode == 4 ? .25f : .06f, w.Beam ? .1f : .07f);
            if (i == 0) { Main.Net.SendFx(w.Beam ? 5 : 0, mz, end); Vfx.MuzzleFlash(raid, mz, dir, w.Beam || w.Mode == 4 ? w.Tint : new Color(1, .8f, .4f), w.Pellets > 1 ? 1.5f : 1); }
            if (e != null)
            {   // 이상 거리까지 100%, 유효 거리에서 70%, 그 밖은 도탄
                float dist = e.Aim.DistanceTo(Center), ideal = w.Ideal * rangeK, eff = w.Eff * rangeK; bool rico = dist > eff;
                float k = dist <= ideal ? 1 : rico ? .35f : Mathf.Lerp(1, .7f, (dist - ideal) / (eff - ideal));
                raid.PlayerHit(e, part, w.Dmg * dk * k, w.Imp * (rico ? .3f : 1) * (full ? 1.6f : 1), w.Direct, end, rico);
            }
            else if (w.Mode != 4) Vfx.Impact(raid, mz, end, w.Pellets > 1 ? .8f : 1);
        }
    }
    // 한 번 휘두르기 시작: 조준 방향(표적이 가까우면 표적 쪽)으로 전진하면서 벤다
    void StartSwing(int h, bool full)
    {
        var wl = Hands[h].W; if (wl == null || !wl.Melee) return;
        LeaveCover(); swingHand = h; swingFull = full; combo++; swingHit.Clear(); swingAge = 0; swingFx = 0;
        bool last = !full && wl.Combo > 1 && combo >= wl.Combo;
        float adv = full ? wl.ChargeLunge : wl.Lunge * (last ? 1.4f : 1), spd = full ? wl.LungeSpeed * 2 : wl.LungeSpeed;
        var d = AimDir; d.Y = 0; d = d.LengthSquared() > .001f ? d.Normalized() : new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw));
        var tg = lastLook ?? raid.NearRay(Cam.GlobalPosition + AimDir * 1.5f, AimDir, adv + wl.Reach + 6, 2.5f);
        lungeTarget = tg != null && !tg.Dead && tg.Aim.DistanceTo(Center) < adv + wl.Reach + tg.Radius + 1 ? tg : null;
        lungeFlat = lungeTarget == null || lungeTarget.Aim.Y - Center.Y < 1.5f;      // 공중의 적에게는 뛰어오르며 벤다
        if (lungeTarget != null) { d = lungeTarget.Aim - Center; if (lungeFlat) d.Y = 0; d = d.Normalized(); }
        lungeDir = d; lungeSpeed = spd; lungeT = swingT = adv / spd + wl.Windup;
        bladeDmgMul = full ? wl.ChargeMult : last ? 1.5f : 1;
        Main.Net.Noise(Center, 15);
        if (full && wl.Wave)
        {   // 광파 대검: 가득 충전해 베면 빛의 파동이 앞으로 날아간다(관통)
            var from = Center + d * 1.2f; PierceBeam(from, AimDir, 60, wl.Dmg * L.Dmg(h) * L.EnergyK(wl) * .8f, wl.Imp, wl.Direct, new Color(.6f, .85f, 1), .7f);
        }
    }
    // 수리 키트: 2.5초 시전. 사격·근접·회피·부스트를 하면 취소된다 → 엄폐하고 써야 한다
    public bool UseKit()
    {
        if (KitT >= 0 || Ap >= L.MaxAp || Bag.Count(Items.Kit) + Safe.Count(Items.Kit) <= 0) return false;
        KitT = 0; raid.Hud.Msg("수리 중... (공격·회피하면 취소)"); return true;
    }
    void CancelKit() { if (KitT >= 0) { KitT = -1; raid.Hud.Warn("수리 취소"); } }

    public override void _Process(double d)
    {
        if (Cam == null) return;
        if (Done)
        {   // 관전: 아직 싸우는 동료를 따라간다
            Spectating = raid?.Avatars.Values.FirstOrDefault(a => !a.Done);
            if (Spectating != null) { var sp = Spectating.GlobalPosition + new Vector3(0, 1.5f, 0); var sb = Basis.FromEuler(new Vector3(-.25f, Spectating.Rotation.Y, 0)); Cam.GlobalPosition = Cam.GlobalPosition.Lerp(sp + sb * new Vector3(0, .6f, 6), Mathf.Min(1, (float)d * 8)); Cam.LookAt(sp, Vector3.Up); Cam.Fov = 78; }
            return;
        }
        if (boardOn)
        {   // 캡슐 옆에서 내려가는 모습을 지켜본다
            var bb = Basis.FromEuler(new Vector3(-.2f, Yaw + .6f, 0)); var bp = introBase + bb * new Vector3(0, 2.2f, 9);
            Cam.GlobalPosition = Cam.GlobalPosition.Lerp(bp, Mathf.Min(1, (float)d * 4)); Cam.LookAt(introBase + Vector3.Up * 1.2f, Vector3.Up); Cam.Fov = 70; return;
        }
        if (introOn)
        {   // 해치 옆에서 올려다보다가, 기체가 솟으면 평소 시점으로 넘어간다
            float f = Mathf.Clamp((introAge - IntroRise1 - .25f) / .5f, 0, 1); f = f * f * (3 - 2 * f);
            var ib = Basis.FromEuler(new Vector3(-.12f, Yaw + .5f, 0)); var ipos = introBase + ib * new Vector3(0, 1.4f, 7.5f);
            var nb = CamBasis; var npos = introBase + new Vector3(0, 1.45f, 0) + nb * new Vector3(.8f, .3f, 3.4f);
            Cam.GlobalPosition = ipos.Lerp(npos, f);
            var lookB = Basis.LookingAt((introBase + Vector3.Up * 1.3f - ipos).Normalized(), Vector3.Up);
            Cam.GlobalBasis = new Basis(lookB.GetRotationQuaternion().Slerp(nb.GetRotationQuaternion(), f)); Cam.Fov = 70;
            return;
        }
        var b = CamBasis; camPivotY = Mathf.Lerp(camPivotY, Crouched ? 1.25f : 1.45f, Mathf.Min(1, (float)d * 10)); var pivot = GlobalPosition + new Vector3(0, camPivotY, 0);
        camDist = Mathf.Lerp(camDist, Aiming ? 2.1f : InCover ? 3.0f : 3.4f, Mathf.Min(1, (float)d * 12));
        if (DbgOrbit != 0) b = Basis.FromEuler(new Vector3(-.15f, Yaw + DbgOrbit, 0));
        var want = pivot + b * new Vector3(DbgOrbit != 0 ? 0 : Aiming ? .78f : .8f, DbgOrbit != 0 ? -.4f : Aiming ? .22f : .3f, camDist);
        if (raid != null) { var (end, _, _, hit) = raid.Scan(pivot, want, T.LWorld); if (hit) want = pivot + (end - pivot) * .9f; }
        Cam.GlobalPosition = want; Cam.GlobalBasis = b;
        float target = Aiming ? 44 : 70 + Mathf.Clamp((Speed - T.Walk * 1.5f) / (T.AbSpeed - T.Walk * 1.5f), 0, 1) * 22;   // 부스터로 빨라질 때만 시야가 넓어진다
        fov = Mathf.Lerp(fov, target, Mathf.Min(1, (float)d * 10)); Cam.Fov = fov;
    }

    // 자세 제어(ACS): 맞을수록 충격이 쌓이고, 가득 차면 스태거(잠깐 무방비, 받는 피해 증가)
    float camPivotY = 1.45f;
    public float Imp, StaggerT, BrakeT; float impDelay; public Avatar Spectating;
    public void TakeDamage(float dmg, bool silent = false, float imp = 0, Vector3? from = null)
    {
        if (Done || Downed || boardOn || introOn) return;   // 출격·탑승 연출 중엔 맞지 않는다
        if (InvT > 0 && !silent) { raid.Hud.Dodged(); return; }   // 타이밍 회피 성공: 맞기 직전에 Ctrl
        if (from.HasValue) raid.Hud.HurtFrom(from.Value);
        if (from.HasValue && (ShieldT[0] > 0 || ShieldT[1] > 0))
        {   // 펄스 방패: 앞쪽에서 온 공격을 줄인다
            var to = from.Value - Center; to.Y = 0;
            if (to.LengthSquared() > .01f && to.Normalized().Dot(new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw))) > .2f) { dmg *= .2f; imp *= .3f; Fx.Boom(raid, Center + to.Normalized() * 1.1f, 1.1f, new Color(.4f, .8f, 1), .1f); }
        }
        if (BarrierHp > 0) { float a = Mathf.Min(dmg, BarrierHp); BarrierHp -= a; dmg -= a; if (BarrierHp <= 0) raid.Hud.Warn("펄스 장막 소멸"); }
        ShieldWait = 4;
        if (Shield > 0)
        {   // 재생 쉴드가 먼저 받는다
            float a = Mathf.Min(dmg, Shield); Shield -= a; dmg -= a; ShieldHit = .25f;
            if (Shield <= 0) { raid.Hud.Warn("쉴드 붕괴"); Fx.Boom(raid, Center, 2.2f, new Color(.4f, .85f, 1), .2f); }
            if (dmg <= 0) { HurtT = .1f; return; }
        }
        if (StaggerT > 0) dmg *= 1.4f;
        else if (imp > 0) { Imp += imp; impDelay = 3.5f; if (Imp >= L.Stability) { Imp = 0; StaggerT = 1.3f; CancelKit(); lungeT = 0; swingT = 0; queuedHand = -1; kickT = -1; ChargeHand = -1; ChargeT = 0; missLeft[0] = missLeft[1] = 0; combo = 0; LcT[0] = LcT[1] = -1; Hands[0].Charge = Hands[1].Charge = 0; Hands[0].BurstLeft = Hands[1].BurstLeft = 0;   // 스태거는 하던 공격을 모두 끊는다
            raid.Hud.Warn("스태거! 자세 붕괴"); raid.Hud.Kick(1); } }
        Ap -= dmg; HurtT = .3f; if (!silent) raid.Hud.Kick(.4f);
        if (Ap > 0) return;
        if (L.Expansion == 40 && !terminalUsed) { terminalUsed = true; PulseLeft = 0; Ap = 1; InvT = 3; raid.Hud.Warn("최후 장갑 발동! 3초 무적"); Fx.Boom(raid, Center, 4, new Color(1, .4f, .3f), .3f); return; }
        Ap = 0; KitT = -1;
        // 쓰러질 때마다 구조를 기다릴 수 있는 시간이 줄어든다: 45 → 30 → 15초
        if (raid.AnyoneElseActive()) { Downed = true; DownT = Math.Max(15, 45 - 15 * downs); downs++; raid.Hud.Msg("쓰러짐! 동료의 소생을 기다리는 중"); }
        else Die("격파됨");
    }
    public void Revive() { if (!Downed || Done) return; Downed = false; Ap = L.MaxAp * .3f; raid.Hud.Msg("소생됨"); }
    public void Die(string reason)
    {
        if (Done) return; Dead = Done = true; Downed = false; model.Visible = false;
        // 가방(안전 주머니 제외)은 그 자리에 떨어진다 → 동료가 주워 갈 수 있다
        if (Main.Net.Players.Count > 1) { var drop = Bag.L.ToList(); Main.Net.ReqDrop(GlobalPosition, drop.Select(s => s.Item).ToArray(), drop.Select(s => s.N).ToArray()); }
        Main.I.Settle(false, Bag, Safe, reason); Finish(0);
    }
    public void Extract()
    {
        if (Done) return; Done = true; model.Visible = false;
        Main.I.Settle(true, Bag, Safe, ""); Finish(1);
    }
    void Finish(int status)
    {
        raid.Hud.Bag.Close(); Input.MouseMode = Input.MouseModeEnum.Visible;
        if (Main.Net.Online) Main.Net.SendState(GlobalPosition, Yaw, 4);
        Main.Net.SendDone(status);
    }
}
