using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// 한 판: 출격 → 파밍 → 탈출. 20분, 탈출 지점은 8·14·19분에 하나씩 호출이 마감된다. 시간이 갈수록 추적대가 온다.
public partial class Raid : Node3D
{
    public int Seed; public Player Me; public Hud Hud; public City City = new();
    internal Node3D Effects { get; private set; }
    bool restoreTaa;

    public override void _ExitTree()
    {
        if (restoreTaa) GetViewport().UseTaa = false;
    }
    public Dictionary<int, Enemy> Enemies = new(); public Dictionary<int, Avatar> Avatars = new();
    public float Time; public string Prompt = ""; public float Progress; public Vector3? PromptAt; public string PromptKey = "";
    // 전리품 상자·적 잔해. Kind 0 상자, 1 적 잔해, 2 떼어낸 부품
    public class Cont { public int Id; public Vector3 Pos; public int Kind, Tier; public Stack[] Items; public float[] Reveal; public bool Searched; public MeshInstance3D Node; public bool Empty => Items.All(i => i == null); }
    // 탈출 지점. State 0 대기 1 수송기 유도 중(패드를 지켜야 진행) 2 탑승 가능 3 마감
    public class Ex { public string Name; public Vector3 Pos; public float CloseAt, Prog, OpenLeft, ReadyAt, Away, Open, Rise; public int State, Wave; public MeshInstance3D Beam; public Node3D DoorA, DoorB, Capsule, CapDoor; }
    public Dictionary<int, Cont> Conts = new(); public List<Ex> Exits = new();
    public Dictionary<int, int> Done = new();
    readonly List<(float t, Action a)> timers = new(); readonly List<EProj> eprojs = new();
    int nextEnemy = 100000, nextCont = 100000; float snapT, holdT, exSyncT, fHeld; string holdKey = ""; bool pF, pTab, pEsc, pM, pV; int lastZone = -1;
    public const float ArriveSec = 45, OpenSec = 25, PadR = 14, RecallCd = 90, HuntEvery = 200;
    public static readonly string[] ContNames = { "보급 상자", "기계 잔해", "떼어낸 부품", "떨어진 가방" };
    public int Threat; float nextHunt = HuntEvery; readonly Dictionary<int, float> signalCd = new();
    bool lastWarn;
    public bool MapOpen; public (Vector3 p, float t, int peer)? Ping;
    public IEnumerable<EProj> EProjs => eprojs.Where(p => IsInstanceValid(p));

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        // Keep the temporal history scoped to gameplay. The project-wide SMAA
        // pass also covers the hangar and remains available without Forward+.
        var viewport = GetViewport();
        restoreTaa = !viewport.UseTaa && RenderingServer.GetCurrentRenderingMethod() == "forward_plus"
            && !args.Contains("--rain-legacy") && !args.Contains("--no-rain-taa");
        if (restoreTaa) viewport.UseTaa = true;
        City.BreakableLots=!Main.Net.Online && !args.Contains("--rain-legacy") && ClassDB.ClassExists("AfterRainDamage") && ClassDB.ClassExists("AfterRainBuildings")
            && RenderingServer.GetCurrentRenderingMethod()=="forward_plus" && RenderingServer.GetRenderingDevice()!=null
            && !args.Contains("--no-rain-damage") && !args.Contains("--no-rain-fx");
        City.Build(this, Seed); City.Sky(this); Giant.Make(this);
        if (AfterRain.Detailed && RenderingServer.GetCurrentRenderingMethod() == "forward_plus"
            && RenderingServer.GetRenderingDevice() != null && !args.Contains("--rain-legacy") && !args.Contains("--no-rain-fx"))
        {
            Effects = (Node3D)GD.Load<GDScript>("res://scripts/afterrain/fx/effects.gd").New().AsGodotObject();
            Effects.Name = "RainEffects";
            AddChild(Effects);
            if (City.BreakableLots) Effects.Call("install_towers",City.TowerLots.ToArray());
            if (!args.Contains("--no-rain-collision"))
            {
                if (ClassDB.ClassExists("AfterRainPlumeGrid")) Effects.Call("bake_solids");
                else Effects.Call("bind_solids",PlumeGrid.Bake(this)); // Stock editor compatibility.
            }
            if (City.Map == 2) GetNode("Foundry").Call("ignite", Effects);
        }
        if (RenderingServer.GetCurrentRenderingMethod() == "forward_plus"
            && !args.Contains("--rain-legacy") && !args.Contains("--no-rain-fx"))
            AddChild(new MotionTrace { Name = "MotionTrace" });
        var rng = new Random(Seed * 31 + 7);
        var spawn = City.Spawns[rng.Next(City.Spawns.Length)];
        float[] close = { 8 * 60, 14 * 60, 19 * 60 }; int rot = rng.Next(3);
        for (int i = 0; i < 3; i++)
        {
            var ex = new Ex { Name = City.Exits[i].name, Pos = City.Exits[i].pos, CloseAt = close[(i + rot) % 3] };
            ex.Beam = M.Box(this, ex.Pos + Vector3.Up * 76, new Vector3(.5f, 140, .5f), new Color(.3f, 1, .5f), true);   // 캡슐 위로 솟는 신호 빛(캡슐을 가리지 않게 위에서 시작)
            M.Box(this, ex.Pos + Vector3.Up * .03f, new Vector3(14, .04f, 14), new Color(.2f, .6f, .3f, .35f), true);
            BuildCapsule(ex);
            Exits.Add(ex);
        }
        int id = 0;
        foreach (var e in City.Enemies) { if (e.P.DistanceTo(spawn) < 60 && e.Type != 5) continue; SpawnEnemy(id++, e.Type, e.P); }
        int cid = 0;
        foreach (var s in City.Loot) { var c = MakeCont(cid, 0, s.P, s.Tier, GenLoot(new Random(Seed * 7919 + cid), s.Tier, City.Zone(s.P))); cid++; }

        var ids = Main.Net.Players.Keys.OrderBy(x => x).ToList();
        int my = Main.Net.MyId; int idx = Math.Max(0, ids.IndexOf(my));
        Me = new Player { Name = "Me", Position = spawn + new Vector3(idx * 2.5f, 0, 0) }; AddChild(Me); Me.StartIntro();
        var toC = -spawn; Me.Yaw = Mathf.Atan2(-toC.X, -toC.Z);
        foreach (var pid in ids) if (pid != my)
            {
                var a = new Avatar { Peer = pid, Position = spawn + new Vector3(ids.IndexOf(pid) * 2.5f, 0, 0) }; a.TPos = a.Position;
                AddChild(a); a.Setup(Enumerable.Range(0, Db.NS).ToArray(), Main.Net.Players[pid]); Avatars[pid] = a;
            }
        var layer = new CanvasLayer(); AddChild(layer); Hud = new Hud { Raid = this }; layer.AddChild(Hud);
        if (Main.Net.Online) Main.Net.SendLoadout(Main.S.EquipDefs());
        Hud.Msg("출격. 전리품을 모아 탈출 지점에서 수송기를 불러 귀환하라");
        if (Main.I.InsNote != "") { Hud.Warn(Main.I.InsNote); Hud.Msg(Main.I.InsNote); }
        // 물리 준비 뒤 안전장치: 출격 지점이 무언가의 속이면 표면 위로, 엄폐물 속에 묻힌 상자는 그 위로 올린다
        After(.25f, () =>
        {
            var (end, _, _, hit) = Scan(spawn + Vector3.Up * 200, spawn + Vector3.Down * 5, T.LWorld);
            if (hit && end.Y > 1.5f && Time < 2) foreach (var n in new Node3D[] { Me }.Concat(Avatars.Values)) if (n is Player || Main.Net.IsHost) n.GlobalPosition = new Vector3(n.GlobalPosition.X, end.Y + .3f, n.GlobalPosition.Z);
            foreach (var c in Conts.Values)
            {
                if (c.Kind != 0) continue; var (e2, _, _, h2) = Scan(c.Pos + Vector3.Up * 2.6f, c.Pos + Vector3.Up * .2f, T.LWorld);
                if (!h2)
                {   // 키 큰 설비 속에 통째로 묻힌 경우: 점 검사로 찾아 꼭대기로 올린다
                    var pq = new PhysicsPointQueryParameters3D { Position = c.Pos + Vector3.Up * .3f, CollisionMask = T.LWorld };
                    if (GetWorld3D().DirectSpaceState.IntersectPoint(pq, 1).Count > 0) (e2, _, _, h2) = Scan(c.Pos + Vector3.Up * 9f, c.Pos + Vector3.Up * .2f, T.LWorld);
                }
                if (h2) { c.Pos = e2 + Vector3.Up * .4f; c.Node.Position = c.Pos; }
            }
        });
        GD.Print("[raid] zones " + string.Join(" ", City.Enemies.GroupBy(e => City.Zone(e.P)).OrderBy(g => g.Key).Select(g => $"z{g.Key}:{g.Count()}({string.Join(",", g.GroupBy(e => e.Type).OrderBy(t => t.Key).Select(t => t.Key + "x" + t.Count()))})")) + "  loot " + string.Join(" ", City.Loot.GroupBy(l => City.Zone(l.P)).OrderBy(g => g.Key).Select(g => $"z{g.Key}:{g.Count()}")));
        GD.Print($"[raid] seed={Seed} enemies={Enemies.Count} containers={Conts.Count}");
    }

    static readonly int[][] PartPool = { new[] { 9, 18, 14, 13 }, new[] { 9, 11, 18, 14, 16, 12 }, new[] { 10, 19, 20, 21, 22, 15, 17 } };
    // 구역마다 나오는 것이 다르다: 타워=회로·렌즈·데이터, 옥상가=전선·고무·금괴, 수로=모터·에너지 셀
    static readonly int[][] ZCommon = { new[] { 0, 0, 1, 2 }, new[] { 0, 3 }, new[] { 1, 2, 1, 2, 0 }, new[] { 0, 0, 4 }, new[] { 0, 3, 4 } };
    static readonly int[][] ZUnc = { new[] { 3, 4, 5 }, new[] { 3, 5, 5 }, new[] { 1, 2, 4 }, new[] { 4, 4, 3 }, new[] { 3, 4, 5 } };
    static readonly int[][] ZRare = { new[] { 6, 13 }, new[] { 13, 13, 6 }, new[] { 13, 13, 6 }, new[] { 6, 6, 13 }, new[] { 14, 13, 6 } };
    public static List<Stack> GenLoot(Random r, int tier, int zone = 0)
    {
        var l = new List<Stack>(); int[] common = ZCommon[zone], unc = ZUnc[zone], rare = ZRare[zone];
        int n = r.Next(1 + (tier > 1 ? 1 : 0), 3 + tier / 2); if (zone == 4) n = r.Next(3, 5);   // 분화구(위험 5)는 줄 수가 많다
        for (int i = 0; i < n; i++)
        {
            int roll = r.Next(100);
            if (tier == 1) l.Add(roll < 80 ? new Stack { Item = common[r.Next(common.Length)], N = r.Next(1, 5) } : new Stack { Item = unc[r.Next(unc.Length)], N = 1 });
            else if (tier == 2) l.Add(roll < 45 ? new Stack { Item = common[r.Next(common.Length)], N = r.Next(2, 7) } : roll < 88 ? new Stack { Item = unc[r.Next(unc.Length)], N = r.Next(1, 3) } : new Stack { Item = rare[r.Next(rare.Length)], N = 1 });
            else l.Add(roll < 20 ? new Stack { Item = common[0], N = r.Next(4, 9) } : roll < 60 ? new Stack { Item = unc[r.Next(unc.Length)], N = r.Next(1, 4) } : roll < 90 || (zone != 2 && zone != 4) ? new Stack { Item = rare[r.Next(rare.Length)], N = r.Next(1, 3) } : new Stack { Item = Items.Gold, N = 1 });
        }
        if (r.Next(100) < 10) l.Add(new Stack { Item = Items.Kit, N = 1 });
        if (r.Next(100) < (tier == 1 ? 3 : tier == 2 ? 6 : 8)) { var p = PartPool[tier - 1]; l.Add(new Stack { Item = 100 + p[r.Next(p.Length)] }); }
        return l;
    }
    Cont MakeCont(int id, int kind, Vector3 p, int tier, List<Stack> items)
    {
        var col = kind == 3 ? new Color(.4f, .9f, 1) : kind == 2 ? new Color(.85f, .45f, 1) : kind == 1 ? new Color(1f, .6f, .25f) : Items.RarCol[Math.Clamp(tier, 1, 3)];
        var size = kind == 0 ? new Vector3(1.2f, .8f, .8f) : kind == 3 ? new Vector3(.8f, .6f, .5f) : kind == 1 ? new Vector3(1.3f, .5f, 1.3f) : new Vector3(.7f, .7f, .7f);
        var node = (City.Map == 0 || AfterRain.Detailed) && kind == 0 ? RainSupply.Place(this, p, size, col) : M.Box(this, p, size, col, true);
        var c = new Cont { Id = id, Pos = p, Kind = kind, Tier = tier, Items = items.ToArray(), Reveal = new float[items.Count], Node = node };
        if (kind != 0) c.Node.RotationDegrees = new Vector3(0, 30, kind == 1 ? 8 : 35);
        Conts[id] = c; return c;
    }

    // ----- 공용 판정 도구 -----
    public (Vector3 end, Enemy e, int part, bool hit) Scan(Vector3 from, Vector3 to, uint mask = T.LWorld | T.LEnemy)
    {
        var q = PhysicsRayQueryParameters3D.Create(from, to, mask); q.CollideWithAreas = true;
        var r = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (r.Count == 0) return (to, null, 0, false);
        var col = r["collider"].As<Node>(); Enemy e = null; int part = 0;
        if (col is Area3D a && a.HasMeta("eid")) { Enemies.TryGetValue(a.GetMeta("eid").AsInt32(), out e); part = a.GetMeta("part").AsInt32(); }
        return (r["position"].AsVector3(), e, part, true);
    }
    public bool Blocked(Vector3 a, Vector3 b) => GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(a, b, T.LWorld)).Count > 0;
    // 탄 두께: 조준선이 적을 아슬아슬하게 스쳐도 맞은 것으로 친다(락온 없는 고속 TPS 보정)
    public Enemy NearRay(Vector3 start, Vector3 dir, float maxDist, float radius)
    {
        Enemy best = null; float bt = maxDist;
        foreach (var e in Enemies.Values)
        {
            if (e.Dead) continue; var to = e.Aim - start; float t = to.Dot(dir); if (t < 0 || t > bt) continue;
            if ((start + dir * t).DistanceTo(e.Aim) < radius + e.Radius * .5f) { best = e; bt = t; }
        }
        return best;
    }
    public void PlayerHit(Enemy e, int part, float dmg, float imp, float direct, Vector3 at, bool ricochet = false)
    { if (Me != null) Vfx.HitSpark(this, at, Me.Center, dmg > 120);
        bool weak = part > 0 && part < e.Parts.Count && e.Parts[part].Kind != 0 && !e.Parts[part].Broken;
        Main.Net.HitEnemy(e.Id, part, dmg, imp, direct); Hud.HitMark(weak); Hud.DmgNum(at, dmg * (e.Staggered ? direct : 1), weak, e.Staggered, ricochet);
        if (Me != null) { Me.Target = e; Me.TargetT = 3; }
    }
    public void After(float t, Action a) => timers.Add((Time + t, a));
    public List<(int peer, Vector3 pos)> Targets()
    {
        var l = new List<(int, Vector3)>();
        if (Me != null && !Me.Done && !Me.Downed) l.Add((Main.Net.MyId, Me.Center));
        foreach (var a in Avatars.Values) if (a.Active) l.Add((a.Peer, a.GlobalPosition + Vector3.Up * .9f));
        return l;
    }
    public Vector3? PeerPos(int peer)
    {
        if (peer == Main.Net.MyId) return Me != null && !Me.Done ? Me.Center : null;
        return Avatars.TryGetValue(peer, out var a) && !a.Done ? a.GlobalPosition + Vector3.Up * .9f : null;
    }
    public Vector3 PeerVel(int peer) => peer == Main.Net.MyId ? (Me != null ? Me.Velocity : Vector3.Zero) : Avatars.TryGetValue(peer, out var a) ? a.Vel : Vector3.Zero;
    public bool AnyoneElseActive() => Avatars.Values.Any(a => a.Active);
    public bool AllDone => Main.Net.Players.Keys.All(k => Done.ContainsKey(k));

    // ----- 적 -----
    public void SpawnEnemy(int id, int type, Vector3 p)
    { if (Enemies.ContainsKey(id)) return; var e = new Enemy(); e.Setup(id, type, p); AddChild(e); Enemies[id] = e; }
    public Enemy HostSpawn(int type, Vector3 p, bool hunter = false)
    { if (hunter && HunterCount >= HunterCap) return null; int id = nextEnemy++; Main.Net.SendEnemySpawn(id, type, p); var e = Enemies.GetValueOrDefault(id); if (e != null) e.Hunter = hunter; return e; }
    // 소음: 총성 60m, 폭발 120m 안의 적이 깨어난다
    public void HostAlert(Vector3 p, float r)
    {   // 층과 바닥이 소리를 막는다: 높이 차는 3배로 친다 → 한 층만 조용히 터는 플레이가 된다
        foreach (var e in Enemies.Values) { if (e.Dead) continue; var d = e.Aim - p; d.Y *= 3; float dl = d.Length(); if (dl < r * .4f || (dl < r && !Blocked(p, e.Aim))) e.Alert(); }   // 벽 너머는 40%까지만 들린다
    }
    public int ActiveCount => Math.Max(1, Main.Net.Players.Keys.Count(k => !Done.ContainsKey(k)));
    int HunterCount => Enemies.Values.Count(e => !e.Dead && e.Hunter);
    public const int HunterCap = 24;
    // 와스프의 증원 신호: 구역마다 45초에 한 번
    public void HostSignal(Enemy src)
    {
        int z = City.Zone(src.Position); if (signalCd.GetValueOrDefault(z, -99) > Time - 45) return; signalCd[z] = Time;
        Main.Net.SendEnemyEvent(src.Id, 5, 0); var p = src.Aim;
        After(4, () => { for (int i = 0; i < 2; i++) HostSpawn(0, OpenSpot(p, 30, 50, 12), true); HostSpawn(2, OpenSpot(p, 25, 40, 0), true); });
    }
    // p가 보이는 열린 자리를 고른다(벽 속에 태어나지 않게)
    Vector3 OpenSpot(Vector3 p, float r0, float r1, float up)
    {
        for (int k = 0; k < 14; k++)
        {
            float a = GD.Randf() * Mathf.Tau, r = r0 + GD.Randf() * (r1 - r0); var c = p + new Vector3(Mathf.Cos(a) * r, up, Mathf.Sin(a) * r);
            if (up == 0) { var (end, _, _, hit) = Scan(c + Vector3.Up * 6, c + Vector3.Down * 40, T.LWorld); if (!hit) continue; c = end + Vector3.Up * 1; }
            if (c.Y > p.Y + up + 8) continue;   // 지하 패드인데 지상에 잡힌 자리는 버린다
            if (!Blocked(p + Vector3.Up * 2, c + Vector3.Up)) return c;
        }
        return p + new Vector3(GD.Randf() * 10 - 5, up + 2, GD.Randf() * 10 - 5);
    }
    Vector3 FarSpot(Vector3 p, float up)
    {   // 추적대: 150~250m 밖에서 온다
        float a = GD.Randf() * Mathf.Tau, r = 90 + GD.Randf() * 60; var c = new Vector3(Mathf.Clamp(p.X + Mathf.Cos(a) * r, -470, 470), 0, Mathf.Clamp(p.Z + Mathf.Sin(a) * r, -470, 470));
        var (end, _, _, hit) = Scan(c + Vector3.Up * 160, c + Vector3.Down * 30, T.LWorld); return (hit ? end : c) + Vector3.Up * (1 + up);
    }
    void HostHunt()
    {
        var tg = Targets(); if (tg.Count == 0) return; Threat++; var t = tg[(int)(GD.Randi() % tg.Count)].pos;
        if (HunterCount >= HunterCap) return;   // 이미 쫓는 적이 충분하면 더 보내지 않는다
        float k = 1 + .5f * (ActiveCount - 1); int N(float n) => Mathf.RoundToInt(n * k);
        for (int i = 0; i < N(2); i++) HostSpawn(0, FarSpot(t, 14), true);
        for (int i = 0; i < N(Threat >= 2 ? 3 : 2); i++) HostSpawn(6, FarSpot(t, 0), true);
        if (Threat >= 2) for (int i = 0; i < N(2); i++) HostSpawn(2, FarSpot(t, 0), true);
        if (Threat >= 3) for (int i = 0; i < N(1); i++) HostSpawn(1, FarSpot(t, 30), true);
        if (Threat >= 4) HostSpawn(4, FarSpot(t, 0), true);
        Main.Net.SendMsg($"위협 단계 {Threat}: 추적대가 접근한다", true);
    }
    public void HostHitEnemy(int id, int part, float dmg, float imp, float direct, int from) { if (Enemies.TryGetValue(id, out var e)) e.HostHit(part, dmg, imp, direct, from); }
    public void EnemyEvent(int id, int ev, int arg) { if (Enemies.TryGetValue(id, out var e)) e.Event(ev, arg); }
    public void EnemyFire(int id, int kind, Vector3 o, Vector3 dir, int target)
    {
        var p = new EProj { Kind = kind, Dir = dir, TargetPeer = target, Position = o }; AddChild(p); eprojs.Add(p);
        if (kind == 3) Hud.Msg("충격파! 뛰어올라라");
        if ((kind == 1 || kind == 5) && target == Main.Net.MyId) Hud.Warn("미사일 접근: 맞기 직전에 Ctrl로 회피");
        if (kind == 6) Hud.Warn("주포 충전! 고정되는 순간 Ctrl 회피");
    }
    public void EnemyMelee(int target, float dmg, Vector3 at)
    { Fx.Boom(this, at, 2.5f, new Color(1, .3f, .2f)); if (target == Main.Net.MyId && Me != null && Me.Center.DistanceTo(at) < 5) Me.TakeDamage(dmg, false, 260, at); }
    public void ClearEProj(Vector3 c, float r) { foreach (var p in eprojs) if (IsInstanceValid(p) && p.Kind != 3 && p.Kind != 2 && p.Kind != 6 && p.GlobalPosition.DistanceTo(c) < r) p.Pop(); }
    public void SpawnPProj(bool mine, int kind, Vector3 pos, Vector3 vel, Vector3 aim, float dmg, float imp, float direct, float blast, float steer = .7f, float delay = 0, bool split = false, Color? tint = null)
    { var p = new PProj { Mine = mine, Kind = kind, Vel = vel, AimPoint = aim, Dmg = dmg, Imp = imp, Direct = direct, Blast = blast, Position = pos, Steer = steer, Delay = delay, Split = split, Tint = tint ?? new Color(1, .8f, .3f) }; AddChild(p); }
    public void RemoteFx(int kind, Vector3 a, Vector3 b)
    {
        if (kind == 0) { Fx.Tracer(this, a, b, new Color(.7f, 1, .8f)); Vfx.MuzzleFlash(this, a, (b - a).Normalized(), new Color(1, .8f, .4f)); Vfx.Impact(this, a, b); }
        else if (kind == 1 || kind == 2) { var p = new PProj { Kind = kind - 1, Vel = (b - a).Normalized() * (kind == 1 ? 34 : 160), AimPoint = b, Position = a }; AddChild(p); }
        else if (kind == 3) Fx.Boom(this, a, 3.2f, new Color(.4f, 1, .9f), .15f);
        else if (kind == 4) Fx.Boom(this, a, 15, new Color(.5f, .9f, 1), .35f);
        else if (kind == 5) Fx.Tracer(this, a, b, new Color(.4f, .95f, 1), .09f, .1f);                     // 광선·드론
        else if (kind == 6) { var dm = new Fade { Mesh = new SphereMesh { Radius = 8, Height = 16 }, MaterialOverride = M.Mat(new Color(.4f, 1, .8f), true, .12f), Life = 8 }; AddChild(dm); dm.GlobalPosition = a; }   // 보호 펄스
        else if (kind == 7) { Fx.Tracer(this, a, b, new Color(.4f, .95f, 1), .4f, .3f); Fx.Boom(this, b, 1.5f, new Color(.4f, .95f, 1), .15f); }   // 관통 광선
        else if (kind >= 10 && kind <= 14) { int pk = kind - 10; var p = new PProj { Kind = pk, Vel = pk == 2 ? (b - a) / 1.5f + Vector3.Up * 15 : (b - a).Normalized() * (pk == 0 ? 30 : 80), AimPoint = b, Position = a }; AddChild(p); }
    }
    public void SetAvatarLoadout(int peer, int[] defs, int pilot) { if (Avatars.TryGetValue(peer, out var a)) a.Setup(defs, Main.Net.Players.GetValueOrDefault(peer, "?"), pilot); }
    public void AvatarState(int peer, Vector3 p, float yaw, int flags) { if (Avatars.TryGetValue(peer, out var a)) { float gap = Mathf.Max(.02f, Time - a.LastT); a.Vel = a.Vel.Lerp((p - a.TPos) / gap, .6f); a.LastT = Time; a.TPos = p; a.TYaw = yaw; a.Flags = flags; } }
    public void PeerDone(int peer, int status)
    {
        Done[peer] = status; if (peer != Main.Net.MyId) Hud.Msg($"{Main.Net.Players.GetValueOrDefault(peer, "동료")}: {(status == 1 ? "탈출 성공" : "귀환 실패")}");
        if (Avatars.TryGetValue(peer, out var a)) a.Flags |= 4;
    }
    public void PeerLeft(int peer) { Done[peer] = 0; if (Avatars.Remove(peer, out var a)) a.QueueFree(); }

    void HostSnap()
    {
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        var list = Enemies.Values.Where(e => e.Awake && !e.Dead).ToList(); w.Write((ushort)list.Count);
        foreach (var e in list) { w.Write(e.Id); w.Write(e.Position.X); w.Write(e.Position.Y); w.Write(e.Position.Z); w.Write(e.Rotation.Y); w.Write(e.Hp); w.Write(e.Imp); w.Write(e.StaggerT); }
        Main.Net.SendSnap(ms.ToArray());
    }
    public void ApplySnap(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data)); int n = r.ReadUInt16();
        for (int i = 0; i < n; i++)
        {
            int id = r.ReadInt32(); var p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); float yaw = r.ReadSingle(), hp = r.ReadSingle(), imp = r.ReadSingle(), st = r.ReadSingle();
            if (Enemies.TryGetValue(id, out var e)) { e.TPos = p; e.TYaw = yaw; e.Hp = hp; e.Imp = imp; e.StaggerT = st; }
        }
    }

    // ----- 전리품: 상자·잔해를 수색해서 한 칸씩 가방에 담는다 -----
    public void HostWreck(int kind, Vector3 p, List<Stack> items)
    { if (items.Count > 0) Main.Net.SendCont(nextCont++, kind, p, items.Select(i => i.Item).ToArray(), items.Select(i => i.N).ToArray()); }
    public void ContSpawn(int id, int kind, Vector3 p, int[] items, int[] ns)
    {
        var (end, _, _, hit) = Scan(p + Vector3.Up, p + Vector3.Down * 300, T.LWorld); if (hit) p = end + Vector3.Up * .4f;
        var l = new List<Stack>(); for (int i = 0; i < items.Length; i++) l.Add(new Stack { Item = items[i], N = ns[i] });
        MakeCont(id, kind, p, 2, l);
    }
    public void HostTake(int cid, int slot, int peer)
    {
        if (!Conts.TryGetValue(cid, out var c) || slot < 0 || slot >= c.Items.Length || c.Items[slot] == null) return;
        var pp = PeerPos(peer); if (!pp.HasValue || pp.Value.DistanceTo(c.Pos) > 8) return;      // 멀리서는 못 집는다
        Main.Net.SendTaken(cid, slot, peer);
    }
    public void Taken(int cid, int slot, int peer)
    {
        if (!Conts.TryGetValue(cid, out var c) || c.Items[slot] == null) return;
        var st = c.Items[slot]; c.Items[slot] = null;
        if (peer == Main.Net.MyId && Me != null && !Me.Done)
        {
            int left = Me.Bag.Add(st); if (left > 0 && Items.SafeOk(st.Item)) left = Me.Safe.Add(new Stack { Item = st.Item, N = left, Lv = st.Lv });
            if (left > 0) { Main.Net.ReqDrop(Me.GlobalPosition, new[] { st.Item }, new[] { left }); Hud.Warn("가방이 가득 차 일부를 바닥에 두었다"); }   // 넘친 것은 사라지지 않고 바닥에 남는다
            Hud.Pickup(st);
        }
        if (c.Empty) { if (c.Kind == 0) c.Node.MaterialOverride = M.Mat(new Color(.22f, .22f, .22f)); else { c.Node.QueueFree(); Conts.Remove(cid); if (Hud.Bag.Cont == c) Hud.Bag.Cont = null; } }
    }
    public void TryTake(Cont c, int slot)
    {
        var st = c.Items[slot]; if (st == null || c.Reveal[slot] > 0) return;
        if (!Me.Bag.CanAdd(st) && !(Items.SafeOk(st.Item) && Me.Safe.CanAdd(st))) { Hud.Warn("가방에 자리가 없다"); return; }
        Main.Net.ReqTake(c.Id, slot);
    }
    public void HostDrop(Vector3 p, int[] items, int[] ns)
    { var l = new List<Stack>(); for (int i = 0; i < items.Length && i < 60; i++) l.Add(new Stack { Item = items[i], N = ns[i] }); HostWreck(3, p + new Vector3(GD.Randf() - .5f, .5f, GD.Randf() - .5f), l); }
    public void SetPing(Vector3 p, int peer) { Ping = (p, Time, peer); if (peer != Main.Net.MyId) Hud.Msg($"{Main.Net.Players.GetValueOrDefault(peer, "동료")}: 핑"); }

    // ----- 탈출 캡슐: 해치 아래에 잠든 캡슐. 호출하면 해치가 열리고 천천히 올라온다. 도착하면 C로 타고 땅속으로 내려간다 -----
    public const float CapDepth = 6.5f;
    void BuildCapsule(Ex ex)
    {
        var root = new Node3D { Name = "ExitCapsule" }; AddChild(root); root.GlobalPosition = ex.Pos;
        var steel = new Color(.24f, .25f, .27f); var green = new Color(.3f, 1, .5f);
        foreach (var (pos, size) in new[] { (new Vector3(0, .03f, 2.35f), new Vector3(5.1f, .06f, .35f)), (new Vector3(0, .03f, -2.35f), new Vector3(5.1f, .06f, .35f)), (new Vector3(2.35f, .03f, 0), new Vector3(.35f, .06f, 5.1f)), (new Vector3(-2.35f, .03f, 0), new Vector3(.35f, .06f, 5.1f)) })
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = pos, MaterialOverride = M.Mat(steel * .8f) });
        for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + Mathf.Pi / 4; root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(.3f, .14f, .3f) }, Position = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.2f + Vector3.Up * .07f, MaterialOverride = M.Mat(green, true) }); }
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(4.4f, .02f, 4.4f) }, Position = new Vector3(0, .012f, 0), MaterialOverride = M.Mat(new Color(.01f, .01f, .015f)) });   // 열리면 보이는 어두운 구멍
        Node3D Door(float sx)
        {
            var d = new Node3D { Position = new Vector3(sx * 1.1f, .06f, 0) }; root.AddChild(d);
            d.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.2f, .12f, 4.4f) }, MaterialOverride = M.Mat(steel) });
            for (int k = 0; k < 5; k++) d.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.8f, .02f, .25f) }, Position = new Vector3(0, .07f, -1.7f + k * .85f), MaterialOverride = M.Mat(k % 2 == 0 ? green * .8f : new Color(.08f, .08f, .08f)) });
            return d;
        }
        ex.DoorA = Door(-1); ex.DoorB = Door(1);
        var cap = new Node3D(); root.AddChild(cap); ex.Capsule = cap;
        var shell = new Color(.82f, .84f, .86f);
        cap.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.55f, BottomRadius = 1.75f, Height = 3.2f, RadialSegments = 16 }, Position = new Vector3(0, 1.6f, 0), MaterialOverride = M.Mat(shell) });
        cap.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.55f, Height = 1.8f, RadialSegments = 16, Rings = 6 }, Position = new Vector3(0, 3.2f, 0), MaterialOverride = M.Mat(shell * .95f) });
        cap.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = .25f, RadialSegments = 16 }, Position = new Vector3(0, 2.6f, 0), MaterialOverride = M.Mat(new Color(.4f, .9f, 1), true) });   // 빛나는 띠
        cap.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.9f, Height = .3f, RadialSegments = 16 }, Position = new Vector3(0, .15f, 0), MaterialOverride = M.Mat(steel) });
        ex.CapDoor = new Node3D(); cap.AddChild(ex.CapDoor);
        ex.CapDoor.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.5f, 2.3f, .2f) }, Position = new Vector3(0, 1.45f, 1.62f), MaterialOverride = M.Mat(new Color(.05f, .06f, .08f)) });   // 열린 탑승구(어두운 입구)
        cap.Position = new Vector3(0, -CapDepth, 0);
    }
    void UpdateCapsule(Ex ex, float dt)
    {
        float wantOpen = ex.State == 1 || ex.State == 2 ? 1 : 0, wantRise = ex.State == 2 ? 1 : ex.State == 1 ? Mathf.Clamp(ex.Prog / ArriveSec, 0, 1) * .55f : 0;   // 호출 중엔 반쯤 올라와 기다리고, 도착하면 끝까지
        ex.Open = Mathf.MoveToward(ex.Open, wantOpen, dt * 1.2f); ex.Rise = Mathf.MoveToward(ex.Rise, wantRise, dt * (ex.State == 2 ? 1.6f : .5f));
        float o = ex.Open * ex.Open * (3 - 2 * ex.Open);
        ex.DoorA.Position = new Vector3(-1.1f - 2.3f * o, .06f - .25f * o, 0); ex.DoorB.Position = new Vector3(1.1f + 2.3f * o, .06f - .25f * o, 0);
        if (!boardingHere.Contains(ex)) ex.Capsule.Position = new Vector3(0, -CapDepth * (1 - ex.Rise), 0);
        ex.CapDoor.Visible = ex.State == 2;
    }
    readonly HashSet<Ex> boardingHere = new();
    public void BoardingStarted(Ex ex) => boardingHere.Add(ex);

    // ----- 탈출: 호출 → 패드를 지키는 동안만 수송기가 다가온다(45초) → 25초간 탑승 -----
    public int ExState(Ex e) => e.State;
    public bool CanCall(Ex e) => e.State == 0 && Time >= e.ReadyAt && Time <= e.CloseAt;
    public void HostCall(int idx, int peer)
    {
        if (idx < 0 || idx >= Exits.Count) return; var ex = Exits[idx]; if (!CanCall(ex)) return;
        var pp = PeerPos(peer); if (!pp.HasValue || pp.Value.DistanceTo(ex.Pos) > PadR + 2) return;
        ex.State = 1; ex.Prog = 0; ex.Wave = 0; ex.Away = 0; SyncEx(idx);
        HostAlert(ex.Pos, 120);
    }
    void SyncEx(int i) { var e = Exits[i]; Main.Net.SendEx(i, e.State, e.Prog, e.OpenLeft, Mathf.Max(0, e.ReadyAt - Time)); }
    public void ExSync(int i, int st, float prog, float open, float readyIn)
    {
        var e = Exits[i]; int old = e.State; e.State = st; e.Prog = prog; e.OpenLeft = open; e.ReadyAt = Time + readyIn;
        if (st == old) return;
        if (st == 1) Hud.Msg($"{e.Name}: 수송기 호출! 패드를 지켜라");
        else if (st == 2) Hud.Msg($"{e.Name}: 수송기 도착! {OpenSec:0}초 안에 탑승");
        else if (st == 3) Hud.Msg($"{e.Name}: 호출 마감");
        else if (old == 1) Hud.Warn($"{e.Name}: 패드를 비워 호출 실패. {RecallCd:0}초 뒤 재호출");
        else if (old == 2) Hud.Msg($"{e.Name}: 수송기가 떠났다");
    }
    void HostWave(Ex ex)
    {   // 방어전 3파: 인원수만큼 늘어난다. 지하 탈출구는 수로 높이에서 나온다
        float k = 1 + .5f * (ActiveCount - 1); int N(float n) => Mathf.RoundToInt(n * k); var p = ex.Pos; float fly = p.Y < -3 ? 5 : 16;
        if (HunterCount >= HunterCap) { Main.Net.SendMsg($"방어전 {ex.Wave + 1}/3파", true); return; }
        bool roof = City.Zone(p) == 2;   // 지붕 패드: 리퍼는 같은 지붕 위에 내린다(이웃 지붕에 떨어지면 못 건너온다)
        int[] wasp = { 2, 2, 2 }, leap = { 1, 2, 2 }, rock = { 0, 0, 1 }, troop = { 2, 2, 3 }; int w = ex.Wave;
        for (int i = 0; i < N(troop[w]); i++) HostSpawn(6, roof ? OpenSpot(p, 9, 13, 0) : OpenSpot(p, 24, 40, 0), true);
        for (int i = 0; i < N(wasp[w]); i++) HostSpawn(0, OpenSpot(p, 30, 50, fly), true);
        for (int i = 0; i < N(leap[w]); i++) HostSpawn(2, roof ? OpenSpot(p, 8, 12, 0) : OpenSpot(p, 22, 40, 0), true);
        for (int i = 0; i < N(rock[w]); i++) { if (p.Y < -3) HostSpawn(2, OpenSpot(p, 22, 40, 0), true); else HostSpawn(1, OpenSpot(p, 40, 60, fly + 8), true); }   // 지하에서는 로켓티어 대신 리퍼
        if (w == 2 && Time > 12 * 60 && !roof) HostSpawn(4, OpenSpot(p, 30, 45, 0), true);
        Main.Net.SendMsg($"방어전 {w + 1}/3파", true);
    }
    void HostExits(float dt, List<(int peer, Vector3 pos)> tg)
    {
        exSyncT -= dt; bool sync = exSyncT <= 0; if (sync) exSyncT = .5f;
        for (int i = 0; i < Exits.Count; i++)
        {
            var ex = Exits[i];
            if (ex.State == 0 && Time > ex.CloseAt) { ex.State = 3; SyncEx(i); }
            else if (ex.State == 1)
            {
                bool near = tg.Any(t => t.pos.DistanceTo(ex.Pos) < PadR);
                if (near) ex.Prog += dt; else { ex.Away += dt; if (ex.Away > 20)   // 패드를 비울 수 있는 시간은 호출 한 번에 합쳐서 20초
                { ex.State = Time > ex.CloseAt ? 3 : 0; ex.ReadyAt = Time + RecallCd; SyncEx(i); continue; } }
                while (ex.Wave < 3 && ex.Prog >= ex.Wave * 15) { HostWave(ex); ex.Wave++; }
                if (ex.Prog >= ArriveSec) { ex.State = 2; ex.OpenLeft = OpenSec; SyncEx(i); } else if (sync) SyncEx(i);
            }
            else if (ex.State == 2)
            {
                ex.OpenLeft -= dt;
                if (ex.OpenLeft <= 0) { ex.State = Time > ex.CloseAt ? 3 : 0; ex.ReadyAt = Time + RecallCd; SyncEx(i); } else if (sync) SyncEx(i);
            }
        }
    }

    public override void _PhysicsProcess(double d)
    {
        float dt = (float)d; Time += dt;
        for (int i = timers.Count - 1; i >= 0; i--) if (timers[i].t <= Time) { var a = timers[i].a; timers.RemoveAt(i); a(); }
        eprojs.RemoveAll(p => !IsInstanceValid(p));
        if (Main.Net.IsHost)
        {
            var tg = Targets();
            foreach (var e in Enemies.Values.ToList()) e.HostTick(dt, tg);
            snapT -= dt; if (snapT <= 0 && Main.Net.Online) { snapT = .1f; HostSnap(); }
            HostExits(dt, tg);
            if (Time >= nextHunt) { nextHunt += Time >= T.RaidSeconds ? 60 : HuntEvery; if (nextHunt > T.RaidSeconds && Time < T.RaidSeconds) nextHunt = T.RaidSeconds; HostHunt(); }
            if (!lastWarn && Time >= 18 * 60) { lastWarn = true; Main.Net.SendMsg("마지막 탈출 지점 호출 마감 60초 전!", true); }   // 붕괴 유예 중에는 60초마다
        }
        bool busy = false;
        foreach (var ex in Exits)
        {
            int st = ex.State; if (st == 1 || st == 2) busy = true;
            ex.Beam.MaterialOverride = M.Mat(st == 2 ? new Color(1, 1, .3f) : st == 1 ? new Color(1, .6f, .2f) : st == 3 ? new Color(.4f, .1f, .1f) : new Color(.3f, 1, .5f), true);
            UpdateCapsule(ex, dt);
        }
        bool tab = In.Key(Key.Tab), esc = In.Key(Key.Escape); bool tabE = tab && !pTab, escE = esc && !pEsc; pTab = tab; pEsc = esc;
        bool mk = In.Key(Key.M); bool mapEdge = mk && !pM; pM = mk;
        if (Me == null || Me.Done) { Prompt = ""; return; }
        // 도시 붕괴: 이미 부른 수송기가 있으면 그 수송기가 떠날 때까지는 버틴다
        if (Time >= T.RaidSeconds && (!busy || Time >= T.RaidSeconds + 90)) { Me.Die("도시 붕괴에 휩쓸림"); return; }   // 유예는 최대 90초
        if (Me.Downed) { Prompt = ""; Hud.Bag.Close(); Hud.Panels.Close(); return; }
        var mp = Me.GlobalPosition;
        int zone = City.Zone(mp); if (zone != lastZone) { lastZone = zone; if (zone >= 0) Hud.ZoneBanner($"{City.ZoneNames[zone]}   위험 {City.ZoneDanger[zone]}/5", $"{City.ZoneHints[zone]}   |   전리품: {City.ZoneLoot[zone]}"); }
        if (!Me.Boarding) Hud.Panels.HandleKeys(tabE, mapEdge, escE);
        if (Hud.Panels.Visible)
        {
            Prompt = ""; PromptAt = null; holdT = Progress = fHeld = 0;
            pF = In.Key(Key.C); pV = In.Key(Key.V) || In.Btn(MouseButton.Middle);
            return;
        }
        if (Hud.Bag.Visible && Hud.Bag.Cont != null && Hud.Bag.Cont.Pos.DistanceTo(mp + Vector3.Up * .5f) > 6) Hud.Bag.Close();
        // 핑(V 또는 휠 클릭): 조준한 곳을 동료에게 알린다
        bool pv = In.Key(Key.V) || In.Btn(MouseButton.Middle); if (pv && !pV && !Hud.Bag.Visible) Main.Net.SendPing(Me.AimPoint(400, Me.AimDir).point); pV = pv;
        // 상호작용(C). 상자와 탈출 호출이 겹치면: 짧게 = 수색, 길게 = 호출
        bool f = In.Key(Key.C); bool fEdge = f && !pF, fUp = !f && pF; pF = f; string key = ""; Prompt = ""; PromptAt = null; PromptKey = ""; float need = 1;
        if (Me.Boarding) return;
        float held = fHeld; fHeld = f ? fHeld + dt : 0;
        Action act = null;
        if (Hud.Bag.Visible) { if (fEdge && !Hud.Bag.TakeAll()) Hud.Bag.Close(); holdT = 0; Progress = 0; return; }   // C: 모두 담기 → 다시 C: 닫기
        var down = Avatars.Values.FirstOrDefault(a => a.Downed && !a.Done && a.GlobalPosition.DistanceTo(mp) < 3.5f);
        if (down != null) { key = "rev" + down.Peer; Prompt = "C 길게: 동료 소생"; need = 3; PromptAt = down.GlobalPosition + Vector3.Up * 1.5f; PromptKey = "소생(길게)"; act = () => Main.Net.SendRevive(down.Peer); }
        else
        {
            Cont best = null; float bd = 3.6f; foreach (var c in Conts.Values) { if (c.Empty) continue; float dd = c.Pos.DistanceTo(mp + Vector3.Up * .5f); if (dd < bd) { bd = dd; best = c; } }
            for (int i = 0; i < Exits.Count; i++)
            {
                var ex = Exits[i]; float exd = ex.Pos.DistanceTo(mp); if (exd > 12) continue; int ii = i; var capTop = ex.Pos + Vector3.Up * 3.5f;
                if (CanCall(ex)) { key = "x" + i; Prompt = "C: 탈출 캡슐 호출 (소음이 적을 부른다)"; need = 0; act = () => Main.Net.ReqCall(ii); PromptAt = ex.Pos + Vector3.Up * 1.5f; PromptKey = "탈출 캡슐 호출"; }
                else if (ex.State == 0 && Time < ex.ReadyAt) Prompt = $"재호출까지 {ex.ReadyAt - Time:0}초";
                else if (ex.State == 1) Prompt = $"캡슐 올라오는 중 {ex.Prog:0}/{ArriveSec:0}초: 주변({PadR:0}m)을 지켜라";
                else if (ex.State == 2 && ex.Rise > .95f)
                {
                    if (exd < 6) { Prompt = $"C: 캡슐 탑승 ({ex.OpenLeft:0}초 뒤 출발)"; PromptAt = capTop; PromptKey = "탑승"; if (fEdge && Hud.Bag.Visible == false) { BoardingStarted(ex); Me.Board(ex); Prompt = ""; return; } }
                    else Prompt = $"캡슐 도착! 다가가서 C로 탑승 ({ex.OpenLeft:0}초)";
                }
                else if (ex.State == 3) Prompt = "이 탈출 지점은 마감됐다";
            }
            if (best != null)
            {
                if (act == null) { Prompt = $"C: {ContNames[best.Kind]} 수색"; PromptAt = best.Pos + Vector3.Up * .8f; PromptKey = "수색"; if (fEdge) Hud.Bag.Open(best); }
                else { Prompt = $"C 짧게: {ContNames[best.Kind]} 수색   /   C 길게: 캡슐 호출"; need = 1; if (fUp && held < .3f) { Hud.Bag.Open(best); holdT = 0; return; } }
            }
        }
        if (key != holdKey) { holdKey = key; holdT = 0; }
        if (act != null && need <= 0) { if (fEdge) act(); holdT = 0; }
        else if (act != null && f) { holdT += dt; if (holdT >= need) { holdT = 0; holdKey = ""; act(); } } else holdT = 0;
        Progress = act != null ? holdT / need : 0;
    }
}
