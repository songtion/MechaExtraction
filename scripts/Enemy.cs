using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// 기계 적. 부위를 부수면 행동이 바뀌고, 깨끗이 뗀 부위는 장착 부품으로 떨어진다.
// 0 와스프(비행 기총) 1 로켓티어(비행 유도탄) 2 리퍼(돌진 근접: 엄폐한 플레이어를 몰아낸다) 3 센티넬(고정 레이저) 4 바스티온(중장갑) 5 군체모함(보스)
// 6 트루퍼(엄폐 사격병: 엄폐물 뒤에 웅크렸다가 일어나 점사한다. 일어선 순간이나 옆·위에서 잡는다)
public partial class Enemy : Node3D
{
    public class Part { public string Name; public int Kind; public Area3D Area; public float Hp, Mult; public bool Broken; }
    public static readonly string[] Names = { "와스프", "로켓티어", "리퍼", "센티넬", "바스티온", "군체모함 '마더'", "트루퍼", "떠돌이 용병기" };
    static readonly int[][] DropTable = { new[] { 14, 11, 16 }, new[] { 21, 9, 17 }, new[] { 14, 20, 16, 12 }, new[] { 9, 22, 13 }, new[] { 19, 15, 10, 12 }, new[] { 22, 21, 20, 19, 17 }, new[] { 18, 9, 13 }, new[] { 12, 13, 15, 17, 19, 20, 21, 22 } };
    public int Id, Type; public float Hp, MaxHp, Imp, MaxImp, StaggerT, Radius = 1, CenterY = 1; public bool Dead;
    public List<Part> Parts = new();
    public Vector3 TPos; public float TYaw;   // 클라이언트 보간 목표
    public Vector3 Aim => GlobalPosition + Vector3.Up * CenterY;
    public bool Staggered => StaggerT > 0;
    // 호스트 AI 상태
    float atkT, stateT, orbit = 1, exposeT, ventT, exposeDmg, regenT = -1, hitAge = 9, aggroTime, patrolT; int state, phase = 1, atkIdx, brokenCount; bool aggro, grounded, immobile, slowed, signaled; Vector3 leapDir, home, patrolTo; float hoverH;
    float leapT; bool leapHit;
    public bool Hunter;                      // 추적대: 거리와 상관없이 쫓아온다
    public bool Summoned => Id >= 100000;    // 소환·증원된 적은 부품과 고유 재료를 주지 않는다(무한 파밍 방지)
    static readonly float[] PartDropChance = { .05f, .2f, .1f, .25f, .4f, 1f, .08f, .35f };
    Raid raid => Main.I.Raid;
    static readonly Color Body = new(.75f, .3f, .25f), Weak = new(1f, .75f, .1f), Leg = new(.5f, .25f, .25f);
    bool Industrial => City.Map == 0 && Type is >= 0 and <= 6;

    public void Setup(int id, int type, Vector3 pos)
    {
        Id = id; Type = type; Position = pos; TPos = pos; home = pos; Rotation = new Vector3(0, (id * 2.399f) % Mathf.Tau, 0); TYaw = Rotation.Y; orbit = (id % 2 == 0) ? 1 : -1; hoverH = 9 + id % 5;
        switch (type)
        {
            case 0: MaxHp = 120; MaxImp = 80; Radius = .9f; CenterY = 0;
                P("몸체", 0, new Vector3(0, 0, 0), new Vector3(1.2f, .5f, 1.4f), 0, 1, Body);
                P("추진기", 1, new Vector3(-.8f, 0, .2f), new Vector3(.45f, .45f, .6f), 40, 1.5f, Weak);
                P("추진기", 1, new Vector3(.8f, 0, .2f), new Vector3(.45f, .45f, .6f), 40, 1.5f, Weak); break;
            case 1: MaxHp = 280; MaxImp = 160; Radius = 1.5f; CenterY = 0;
                P("몸체", 0, new Vector3(0, 0, 0), new Vector3(2.2f, 1f, 2.2f), 0, 1, Body);
                P("하부 코어", 3, new Vector3(0, -.8f, 0), new Vector3(.8f, .7f, .8f), 90, 2.2f, Weak);
                P("추진기", 1, new Vector3(-1.4f, 0, 0), new Vector3(.6f, .6f, .9f), 70, 1.3f, Leg);
                P("추진기", 1, new Vector3(1.4f, 0, 0), new Vector3(.6f, .6f, .9f), 70, 1.3f, Leg); break;
            case 2: MaxHp = 200; MaxImp = 120; Radius = 1.2f; CenterY = 1.1f;
                P("몸체", 0, new Vector3(0, 1.2f, 0), new Vector3(1.4f, .8f, 2.2f), 0, 1, Body);
                P("다리", 2, new Vector3(-.7f, .5f, 0), new Vector3(.4f, 1f, .5f), 60, 1.2f, Weak);
                P("다리", 2, new Vector3(.7f, .5f, 0), new Vector3(.4f, 1f, .5f), 60, 1.2f, Weak); break;
            case 3: MaxHp = 350; MaxImp = 250; Radius = 1.2f; CenterY = 1.2f;
                P("포탑", 0, new Vector3(0, .9f, 0), new Vector3(1.6f, 1.8f, 1.6f), 0, 1, Body);
                P("실드 발생기", 4, new Vector3(0, 1.3f, 1.1f), new Vector3(.8f, .8f, .6f), 120, 1, Weak);
                if (!Industrial) M.Box(this, new Vector3(0, 1.5f, -1.3f), new Vector3(.25f, .25f, 1.6f), Leg); break;
            case 4: MaxHp = 1600; MaxImp = 700; Radius = 2.6f; CenterY = 3f;
                P("장갑 몸체", 0, new Vector3(0, 3.2f, 0), new Vector3(3.2f, 3f, 3.4f), 0, 1, Body);
                P("무릎", 2, new Vector3(-1.5f, 1f, 0), new Vector3(.9f, 2f, 1f), 260, 1.2f, Weak);
                P("무릎", 2, new Vector3(1.5f, 1f, 0), new Vector3(.9f, 2f, 1f), 260, 1.2f, Weak);
                P("후방 실린더", 3, new Vector3(0, 3.4f, 2f), new Vector3(1.2f, 1.8f, .8f), 300, 3f, Weak);
                if (!Industrial) M.Box(this, new Vector3(1.9f, 3.2f, -1.6f), new Vector3(.5f, .5f, 2.4f), Leg); break;
            case 5: MaxHp = 14000; MaxImp = 2600; Radius = 9; CenterY = 12f;
                P("모함 선체", 0, new Vector3(0, 14, 0), new Vector3(14, 7, 14), 0, 1, Body);
                P("코어", 3, new Vector3(0, 9.3f, 0), new Vector3(3.5f, 3f, 3.5f), 999999, 1, Weak);
                foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                    P("지지 다리", 2, new Vector3(sx * 7.5f, 6, sz * 7.5f), new Vector3(2.6f, 12, 2.6f), 1100, .6f, Leg);
                if (!Industrial) M.Box(this, new Vector3(0, 18.5f, 0), new Vector3(8, 2, 8), Leg); break;
        }
        if (type == 7) SetupRival();
        if (type == 6)
        {
            MaxHp = 170; MaxImp = 110; Radius = .8f; CenterY = 1.0f;
            P("몸체", 0, new Vector3(0, .95f, 0), new Vector3(.7f, 1.3f, .55f), 0, 1, Body);
            P("머리 센서", 3, new Vector3(0, 1.8f, 0), new Vector3(.4f, .4f, .4f), 45, 2.2f, Weak);
            if (!Industrial) M.Box(this, new Vector3(.3f, 1.25f, -.55f), new Vector3(.12f, .14f, .9f), Leg);
        }
        Hp = MaxHp;
    }

    void P(string name, int kind, Vector3 pos, Vector3 size, float hp, float mult, Color col)
    {
        var a = new Area3D { Position = pos, CollisionLayer = T.LEnemy, CollisionMask = 0, Monitoring = false };
        a.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        if (Industrial) RainMachine.Attach(a, Type, kind, pos, size);
        else M.Box(a, Vector3.Zero, size, col);
        a.SetMeta("eid", Id); a.SetMeta("part", Parts.Count);
        AddChild(a); Parts.Add(new Part { Name = name, Kind = kind, Area = a, Hp = hp, Mult = mult });
    }
    public int NearestPart(Vector3 p)
    {
        int best = 0; float bd = 1e9f;
        for (int i = 0; i < Parts.Count; i++) { if (Parts[i].Broken) continue; float d = Parts[i].Area.GlobalPosition.DistanceSquaredTo(p); if (Parts[i].Kind != 0) d *= .6f; if (d < bd) { bd = d; best = i; } }
        return best;
    }
    bool AllBroken(int kind) => Parts.Where(p => p.Kind == kind).All(p => p.Broken);

    // ===== 호스트: 피해 판정 =====
    public void HostHit(int pi, float dmg, float imp, float direct, int from)
    {
        if (Dead) return; if (pi < 0 || pi >= Parts.Count) pi = 0;
        var p = Parts[pi]; if (p.Broken) { pi = 0; p = Parts[0]; }
        if (Staggered) dmg *= direct;                 // 직격 보정: 스태거 중엔 무기별 배율
        float m = p.Mult; bool capped = false;
        if (Type == 3 && p.Kind == 0 && !AllBroken(4)) m *= .2f;                 // 센티넬: 실드 발생기를 먼저
        if (Type == 4 && p.Kind == 0 && !Staggered) m *= .35f;                   // 바스티온: 정면 장갑
        if (Type == 5)
        {
            if (p.Kind == 3)
            {   // 코어: 노출 창(다리 전파 / 주포 발사 후)에만 크게 들어가고, 한 번의 창에서 최대 체력의 30%까지만
                bool open = exposeT > 0 || ventT > 0; m = open ? 1.6f : AllBroken(2) ? .4f : .25f;
                capped = open;
            }
            else if (p.Kind == 0) m = .5f;
        }
        if (p.Kind != 0 && !p.Broken) { p.Hp -= dmg; if (p.Hp <= 0) Main.Net.SendEnemyEvent(Id, 0, pi); }
        float deal = dmg * m;
        if (capped) { float room = Mathf.Max(0, MaxHp * .3f - exposeDmg); if (deal > room) deal = room + (deal - room) * .125f; exposeDmg += deal; }   // 큰 한 방도 상한을 넘는 몫은 1/8만
        Hp -= deal; hitAge = 0; if (!aggro) SetAggro();
        if (!Staggered) { Imp += imp; if (Imp >= MaxImp) { Imp = 0; StaggerT = Type == 5 ? 3.5f : 2.2f; if (Type == 2) { state = 0; atkT = 1f; } } }   // 스태거는 리퍼의 도약 준비를 끊는다
        if (Hp <= 0) { Hp = 0; Main.Net.SendEnemyEvent(Id, 1, 0); }
    }
    // 경보: 하나가 깨어나면 주변 25m가 함께 깨어난다
    void SetAggro() { aggro = true; raid.HostAlert(Aim, 25); }
    public void Alert() { if (!Dead) aggro = true; }

    // 모든 참가자: 부위 파괴/사망 연출. 호스트는 여기서 행동 변화와 드랍도 처리
    public void Event(int ev, int arg)
    {
        bool host = Main.Net.IsHost;
        if (ev == 0)
        {
            var p = Parts[arg]; if (p.Broken) return; p.Broken = true; p.Area.Visible = false; p.Area.CollisionLayer = 0;
            Fx.Boom(raid, p.Area.GlobalPosition, 2 + Radius * .4f, new Color(1, .8f, .3f));
            raid.Hud.Msg($"{Names[Type]}: {p.Name} 파괴");
            if (!host) return;
            brokenCount++;
            // 깨끗이 떼어낸 부위는 장착 부품이 된다(강한 적일수록 잘 나온다)
            if (!Summoned && GD.Randf() < PartDropChance[Type]) { var t = DropTable[Type]; raid.HostWreck(2, p.Area.GlobalPosition, new List<Stack> { new Stack { Item = 100 + t[GD.Randi() % t.Length] } }); }
            if (p.Kind == 1 && AllBroken(1)) { grounded = true; HostHit(0, MaxHp * .5f, 0, 1, 0); }      // 추진기 전부 → 추락
            if (p.Kind == 2 && Type == 2 && AllBroken(2)) immobile = true;                                    // 리퍼 다리 → 이동 불능
            if (p.Kind == 2 && Type == 4) { slowed = true; StaggerT = 4; }                                    // 바스티온 무릎 → 주저앉음
            if (p.Kind == 2 && Type == 5 && AllBroken(2)) { exposeT = 6; StaggerT = 6; exposeDmg = 0; regenT = 40; Main.Net.SendEnemyEvent(Id, 4, 0); }
        }
        else if (ev == 1)
        {
            if (Dead) return; Dead = true; Visible = false; foreach (var p in Parts) p.Area.CollisionLayer = 0;
            Fx.Boom(raid, Aim, 3 + Radius * 1.5f, new Color(1, .5f, .2f), .4f);
            if (Type == 5) raid.Hud.Msg("군체모함 격파!");
            if (!host) return;
            // 고유 재료는 부위를 부숴서 잡았을 때만 나온다. 몸체만 깎아 죽이면 고철뿐
            int[] mat = { Items.WaspDrv, Items.RocketCore, Items.LeaperJoint, Items.SentinelCore, Items.BastionCell, Items.MotherCore, Items.Circuit, Items.Drive };
            var loot = new List<Stack>();
            if (!Summoned && (brokenCount > 0 || Type == 5)) { if (Type == 5) for (int k = 0; k < Math.Max(1, Main.Net.Players.Count); k++) loot.Add(new Stack { Item = mat[5], N = 1 }); else loot.Add(new Stack { Item = mat[Type], N = Type == 4 ? Math.Min(3, brokenCount) : 1 }); }
            loot.Add(new Stack { Item = Items.Scrap, N = 1 + (int)(GD.Randi() % 3) + Type });
            if (!Summoned && GD.Randf() < .35f) loot.Add(new Stack { Item = new[] { Items.Wire, Items.Circuit, Items.Motor, Items.Lens }[GD.Randi() % 4], N = 1 });
            if (Type >= 4) { loot.Add(new Stack { Item = Items.Cell, N = Type == 5 ? 4 : 1 }); loot.Add(new Stack { Item = Items.Motor, N = 2 }); }
            if (Type == 5) { loot.Add(new Stack { Item = Items.Gold, N = 2 }); loot.Add(new Stack { Item = Items.Drive, N = 3 }); foreach (var t in DropTable[5]) if (GD.Randf() < .6f) loot.Add(new Stack { Item = 100 + t }); }
            if (Type == 7 && rDefs != null) { loot.Add(new Stack { Item = 100 + rDefs[5 + (int)(GD.Randi() % 4)] }); loot.Add(new Stack { Item = Items.Cell, N = 1 }); }   // 용병기: 달고 있던 무기 하나는 반드시 떨군다
            if (!Summoned) raid.HostWreck(1, Aim, loot);   // 증원·추적대는 아무것도 남기지 않는다
        }
        else if (ev == 2) raid.Hud.Msg("군체모함 2페이즈: 주포를 쏜 직후 코어가 열린다");
        else if (ev == 3) { var p = Parts[arg]; p.Broken = false; p.Hp = 700; p.Area.Visible = true; p.Area.CollisionLayer = T.LEnemy; raid.Hud.Msg("군체모함: 지지 다리 재생"); }
        else if (ev == 4) raid.Hud.Msg("모함이 주저앉았다! 6초간 코어 노출");
        else if (ev == 5) raid.Hud.Warn("와스프가 신호를 송출했다: 증원 접근");
        else if (ev == 6) Flash = .45f;
        else if (ev == 7) { Crouch = arg == 1; }
    }

    public float Flash; public bool Crouch; float crouchK = 1;
    public override void _Process(double d)
    {
        if (Type == 7) RivalAnim((float)d);
        if (Type == 6) crouchK = Mathf.MoveToward(crouchK, Crouch && !Staggered ? .5f : 1, (float)d * 5);
        if (Flash > 0) Flash -= (float)d;
        float fk = Flash > 0 ? 1 + .12f * Mathf.Sin(Flash * 40) : 1; Scale = new Vector3(fk, fk * crouchK, fk);
        if (Dead || Main.Net.IsHost) return;
        GlobalPosition = GlobalPosition.Lerp(TPos, Mathf.Min(1, (float)d * 10));
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, TYaw, Mathf.Min(1, (float)d * 10)), 0);
    }

    // ===== 호스트: AI =====
    public bool Awake;
    public void HostTick(float dt, List<(int peer, Vector3 pos)> targets)
    {
        Awake = false; if (Dead) return;
        (int peer, Vector3 pos) tg = default; float best = 1e9f; var me = Aim;
        foreach (var t in targets) { float dd = t.pos.DistanceTo(me); if (dd < best) { best = dd; tg = t; } }
        if (best > 260 && !Hunter) { aggro = false; return; }
        if (best > 1e8f) return;
        Awake = true;
        hitAge += dt; if (hitAge > 1.5f) Imp = Mathf.Max(0, Imp - MaxImp * .25f * dt);   // 압박이 끊기고 1.5초 뒤부터 충격이 빠진다
        if (regenT > 0) { regenT -= dt; if (regenT <= 0) { int n = 0; for (int i = 0; i < Parts.Count && n < 2; i++) if (Parts[i].Kind == 2 && Parts[i].Broken) { Main.Net.SendEnemyEvent(Id, 3, i); n++; } } }
        if (ventT > 0) ventT -= dt;
        if (StaggerT > 0) { StaggerT -= dt; if (exposeT > 0) exposeT -= dt; Fall(dt); return; }
        float see = Type == 5 ? 220 : Type == 3 ? 55 : Type == 6 ? 38 : Type == 7 ? 55 : 42;
        // 시야각: 앞쪽 120도만 본다. 12m 안으로 붙으면 뒤에서도 알아챈다(보스는 사방)
        bool inFov = true;
        if (Type != 5 && best > 12) { var fw = -Basis.FromEuler(new Vector3(0, Rotation.Y, 0)).Z; var tf = tg.pos - me; tf.Y = 0; inFov = tf.LengthSquared() < .01f || fw.AngleTo(tf.Normalized()) < Mathf.DegToRad(60); }
        if (!aggro) { if (Hunter || (Type == 7 && best < 30) || (best < see && inFov && !raid.Blocked(Type == 6 ? Position + Vector3.Up * 1.7f : me, tg.pos))) SetAggro(); else { Patrol(dt); return; } }
        if (!Hunter && best > see * 1.8f) { aggro = false; aggroTime = 0; return; }
        aggroTime += dt;
        var to = tg.pos - me; var flat = new Vector3(to.X, 0, to.Z); float fd = flat.Length(); var fdir = fd > .01f ? flat / fd : Vector3.Forward;
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-fdir.X, -fdir.Z), Mathf.Min(1, dt * (Type >= 4 ? 1.5f : 6))), 0);
        bool los = !raid.Blocked(me, tg.pos);
        atkT -= dt;
        switch (Type)
        {
            case 0:
                if (grounded) { Fall(dt); break; }
                Fly(tg.pos + Vector3.Up * Mathf.Min(hoverH, 5 + best * .2f) - fdir * 16 + fdir.Cross(Vector3.Up) * orbit * 10, 7, dt);
                if (los && best < 80 && atkT <= 0)
                { if (state < 5) { state++; atkT = .12f; Shoot(0, me, tg, 1.5f); } else { state = 0; atkT = 2.2f; } }
                // 교전이 길어지면 신호를 보내 증원을 부른다 → 빨리 끊어야 한다
                if (!signaled && !Summoned && aggroTime > 8) { signaled = true; raid.HostSignal(this); }
                break;
            case 1:
                if (grounded) { Fall(dt); break; }
                Fly(tg.pos + Vector3.Up * Mathf.Min(hoverH + 10, 8 + best * .2f) - fdir * 45 + fdir.Cross(Vector3.Up) * orbit * 14, 5, dt);
                if (los && best < 130 && atkT <= 0) { atkT = 5f; Main.Net.SendEnemyFire(Id, 1, me + Vector3.Up, Vector3.Up, tg.peer); Main.Net.SendEnemyFire(Id, 1, me + Vector3.Up + Vector3.Right, Vector3.Up, tg.peer); }
                break;
            case 2:
                if (state == 2)
                {   // 도약: 처음 0.15초만 방향을 고친다. 지나가는 길에 스치면 맞고, 벽에 막히면 멈춘다
                    stateT -= dt; if (stateT > leapT - .15f) leapDir = leapDir.Slerp((tg.pos + raid.PeerVel(tg.peer) * stateT * .8f - me).Normalized(), Mathf.Min(1, 14 * dt)).Normalized();
                    var step = leapDir * 18 * dt;
                    if (raid.Blocked(me, me + step * 2)) stateT = 0; else Position += step;
                    if (!leapHit && Aim.DistanceTo(tg.pos) < 2.6f) { leapHit = true; Main.Net.SendMelee(tg.peer, 240, Aim); }
                    if (stateT <= 0) { state = 0; atkT = 1.6f; Ground(); }
                    break;
                }
                if (state == 1) { stateT -= dt; if (stateT <= 0) { state = 2; leapHit = false; leapT = stateT = Mathf.Min(9f, best + 2) / 18; leapDir = (tg.pos + raid.PeerVel(tg.peer) * leapT * .8f - me).Normalized(); } break; }   // 예측 도약: 등속으로 달리면 맞는다
                if (immobile) { if (best < 5 && atkT <= 0) { atkT = 1.5f; Main.Net.SendMelee(tg.peer, 150, Aim); } break; }
                if (best < 8 && atkT <= 0 && los) { state = 1; stateT = .55f; Main.Net.SendEnemyEvent(Id, 6, 0); break; }
                Walk(fdir, 6.5f, dt);
                break;
            case 3:
                if (los && best < 110 && atkT <= 0) { atkT = 3.2f; Main.Net.SendEnemyFire(Id, 2, me + Vector3.Up * .4f, fdir, tg.peer); }
                break;
            case 4:
                if (best > 24) Walk(fdir, slowed ? 1.2f : 2.6f, dt); else Ground();
                if (los && best < 110 && atkT <= 0)
                { if (state < 18) { state++; atkT = .07f; Shoot(4, me + Vector3.Up * .3f, tg, 2.5f); } else { state = 0; atkT = 3f; } }
                break;
            case 5: Boss(dt, tg, me, fdir, fd, los); break;
            case 7: RivalAI(dt, tg, me, fdir, best, los); break;
            case 6:
                // 엄폐 사격병: 웅크림(가려짐) → 일어섬(0.4초 예고) → 4발 점사 → 다시 웅크림. 붙으면 개머리판, 오래 못 보면 전진
                if (state == 0)
                {
                    if (!Crouch) Main.Net.SendEnemyEvent(Id, 7, 1);
                    if (best < 3.2f && atkT <= .6f) { atkT = 1.4f; Main.Net.SendEnemyEvent(Id, 7, 0); Main.Net.SendMelee(tg.peer, 140, Aim); break; }
                    bool canSee = !raid.Blocked(Position + Vector3.Up * 1.7f, tg.pos);     // 일어섰을 때의 눈높이로 본다
                    if (!canSee) { stateT += dt; if (stateT > 4 && (Hunter || best < 60)) { Main.Net.SendEnemyEvent(Id, 7, 0); state = 3; stateT = 2.2f; } }
                    else { stateT = 0; if (atkT <= 0) { state = 1; stateT = .4f; Main.Net.SendEnemyEvent(Id, 7, 0); Main.Net.SendEnemyEvent(Id, 6, 0); } }
                }
                else if (state == 1) { stateT -= dt; if (stateT <= 0) { state = 2; stateT = 0; atkIdx = 0; } }
                else if (state == 2)
                {
                    stateT -= dt;
                    if (stateT <= 0) { if (atkIdx++ < 4) { stateT = .14f; if (los) Shoot(0, Position + Vector3.Up * 1.5f + fdir * .6f, tg, 1.6f); } else { state = 0; stateT = 0; atkT = 1.5f + GD.Randf(); } }
                }
                else { stateT -= dt; Walk(fdir, 3.6f, dt); if (stateT <= 0 || (los && best < 30)) { state = 0; stateT = 0; atkT = .4f; } }   // 전진해서 새 자리를 잡는다
                break;
        }
    }
    // ===== 떠돌이 용병기: 플레이어와 같은 9자리 부품으로 조립된 기체. 탈출 캡슐 곁을 지킨다 =====
    int[] rDefs; Loadout rL; Node3D rModel; Vector3 rLast; bool rGun, rBlade, rShoulder; float rBoostT, rSwitchT, rGunCd, rMisCd, rMeleeCd, rDashT, rSwingT = -1; int rBurst, rGunHand = -1; Vector3 rDashDir; bool rDashHit;
    void SetupRival()
    {
        MaxHp = 3200; MaxImp = 700; Radius = 1; CenterY = 1.3f;
        var rng = new Random(Id * 7919 + 13); rDefs = new int[Db.NS];
        for (int s = 0; s < Db.NS; s++)
        {
            var cand = new List<int>(); for (int i = 0; i < Db.Parts.Length; i++) if (Db.Fits(Db.Parts[i], s) && (s < 7 || i != 8)) cand.Add(i);   // 어깨는 비워 두지 않는다
            var other = cand.Where(i => i != s).ToList(); if (other.Count > 0 && s < 7) cand = other;   // 기본 부품은 피한다(멀티에서도 모두 같은 기체가 보이게 세이브와 무관하게 정한다)
            rDefs[s] = cand[rng.Next(cand.Count)];
        }
        rL = Loadout.From(rDefs);
        rModel = MechModel.Build(this, rL);
        for (int h = 0; h < 2; h++) { var w = W.Get(rL.Wp(h)); if (w == null) continue; if (w.Melee) rBlade = true; else { rGun = true; if (rGunHand < 0) rGunHand = h; } }
        rShoulder = W.Get(rL.Wp(2)) != null || W.Get(rL.Wp(3)) != null;
        if (!rGun && !rBlade) rGun = true;
        P("코어", 0, new Vector3(0, 1.35f, 0), new Vector3(1f, 1.2f, .8f), 0, 1, Body);
        P("머리", 3, new Vector3(0, 2.15f, 0), new Vector3(.55f, .5f, .55f), 380, 1.8f, Weak);
        P("다리", 2, new Vector3(0, .5f, 0), new Vector3(.9f, 1f, .6f), 650, 1.1f, Leg);
        foreach (var p in Parts) foreach (var c in p.Area.GetChildren()) if (c is MeshInstance3D mi) mi.Visible = false;   // 맞는 자리만 남기고 상자는 숨긴다(겉모습은 기체 모델)
        rLast = Position;
    }
    void RivalAI(float dt, (int peer, Vector3 pos) tg, Vector3 me, Vector3 fdir, float best, bool los)
    {
        rSwitchT -= dt; rBoostT -= dt; rGunCd -= dt; rMisCd -= dt; rMeleeCd -= dt;
        var side = fdir.Cross(Vector3.Up);
        float spd = slowed ? 2.5f : 4.5f;
        if (rSwitchT <= 0) { rSwitchT = 1.5f + GD.Randf() * 2.5f; if (GD.Randf() < .6f) orbit = -orbit; if (GD.Randf() < .55f) rBoostT = .7f; }   // 좌우를 바꾸며 가끔 부스트로 확 비킨다
        if (rBoostT > 0) spd = slowed ? 5 : 11;
        // 칼: 가까우면 0.35초 예고(번쩍) 후 돌진 베기
        if (rDashT > 0)
        {
            rDashT -= dt; var step = rDashDir * 22 * dt; if (!raid.Blocked(me, me + step * 2)) Position += step;
            if (!rDashHit && Aim.DistanceTo(tg.pos) < 3) { rDashHit = true; Main.Net.SendMelee(tg.peer, 260, Aim); }
            if (rDashT <= 0) Ground(); return;
        }
        if (state == 9) { stateT -= dt; if (stateT <= 0) { state = 0; rDashT = .4f; rDashHit = false; rDashDir = (tg.pos - me).Normalized(); rDashDir.Y = 0; rDashDir = rDashDir.Normalized(); rSwingT = 0; } return; }
        if (rBlade && los && best < 13 && rMeleeCd <= 0 && !slowed) { state = 9; stateT = .35f; rMeleeCd = 3.2f; Main.Net.SendEnemyEvent(Id, 6, 0); return; }
        // 자리: 총이 있으면 20m 안팎을 돌고, 칼뿐이면 파고든다. 캡슐에서 너무 멀리는 안 간다
        float want = rGun ? 20 : 5; var move = side * orbit;
        if (best > want + 6) move += fdir * 1.2f; else if (best < want - 6) move -= fdir;
        if (!Hunter && Position.DistanceTo(home) > 45) move = (home - Position) with { Y = 0 };
        if (move.LengthSquared() > .01f) Walk(move.Normalized(), spd, dt); else Ground();
        // 총: 5발 점사
        if (rGun && los && best < 95)
        {
            if (rBurst > 0) { atkT -= 0; if (atkT <= 0) { atkT = .11f; rBurst--; Shoot(0, me + Vector3.Up * .2f + fdir * .8f, tg, 1.3f); } }
            else if (rGunCd <= 0) { rBurst = 5; rGunCd = 1.8f + GD.Randf(); atkT = 0; }
        }
        // 어깨: 유도 미사일 한 쌍
        if (rShoulder && los && best < 130 && rMisCd <= 0) { rMisCd = 9 + GD.Randf() * 3; Main.Net.SendEnemyFire(Id, 1, me + Vector3.Up * 1.2f + side * .6f, Vector3.Up, tg.peer); Main.Net.SendEnemyFire(Id, 1, me + Vector3.Up * 1.2f - side * .6f, Vector3.Up, tg.peer); }
    }
    void RivalAnim(float dt)
    {
        if (rModel is not MechRig rig || dt <= 0) return;
        var v = (Position - rLast) / dt; rLast = Position; float sp = new Vector2(v.X, v.Z).Length();
        if (rSwingT >= 0) { rSwingT += dt; if (rSwingT > .45f) rSwingT = -1; }
        bool aim = rGun && (Awake || TPos != Vector3.Zero) && sp < 9;
        rig.Anim.Apply(dt, new Pose { LocalVel = Basis.FromEuler(new Vector3(0, Rotation.Y, 0)).Inverse() * v, Ground = true, Boost = sp > 7, AimR = aim && rGunHand == 0, AimL = aim && rGunHand == 1, Aim = aim, Swing = rSwingT >= 0 ? rSwingT / .45f : -1, SwingR = W.Get(rL.Wp(0))?.Melee == true, Roll = rL.Roller, Pitch = -.05f });
    }
    void Patrol(float dt)
    {   // 깨어 있지만 아직 못 본 적은 제자리 주변을 돈다
        if (Type == 3) Rotation = new Vector3(0, Rotation.Y + dt * .35f * orbit, 0);   // 센티넬은 천천히 좌우를 훑는다
        if (Type == 3 || Type == 5 || Type == 6 || Type == 7 || grounded || immobile) { Fall(dt); return; }
        patrolT -= dt; if (patrolT <= 0) { patrolT = 3 + GD.Randf() * 5; patrolTo = home + new Vector3(GD.Randf() * 50 - 25, 0, GD.Randf() * 50 - 25); }
        var to = patrolTo - Position; to.Y = 0; if (to.Length() < 2) return; var dir = to.Normalized();
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-dir.X, -dir.Z), Mathf.Min(1, dt * 3)), 0);
        if (Type <= 1) Fly(new Vector3(patrolTo.X, Position.Y, patrolTo.Z), 4, dt); else Walk(dir, Type == 4 ? 2 : 3.5f, dt);
    }

    void Boss(float dt, (int peer, Vector3 pos) tg, Vector3 me, Vector3 fdir, float fd, bool los)
    {
        if (phase == 1 && Hp < MaxHp * .5f) { phase = 2; Main.Net.SendEnemyEvent(Id, 2, 0); }
        if (!AllBroken(2) && fd > 40 && new Vector2(Position.X, Position.Z).Length() < 95) Position += fdir * 3.2f * dt;
        if (atkT > 0) return;
        float pace = phase == 2 ? .7f : 1f; var tgs = raid.Targets();
        switch (atkIdx % (phase == 2 ? 5 : 4))
        {
            case 0:   // 유도 미사일 탄막 → 퀵 부스트로 비껴 내거나 기둥 뒤로
                int n = phase == 2 ? 14 : 8;
                foreach (var t in tgs) for (int i = 0; i < Math.Max(3, n / Math.Max(1, tgs.Count)); i++)
                        Main.Net.SendEnemyFire(Id, 5, me + new Vector3(GD.Randf() * 10 - 5, 6, GD.Randf() * 10 - 5), new Vector3(GD.Randf() - .5f, 1, GD.Randf() - .5f).Normalized(), t.peer);
                atkT = 5 * pace; break;
            case 1:   // 지면 충격파 → 점프·비행으로 넘기
                Main.Net.SendEnemyEvent(Id, 6, 0);
                raid.After(.6f, () => { if (!Dead) Main.Net.SendEnemyFire(Id, 3, new Vector3(Position.X, Position.Y + .3f, Position.Z), Vector3.Zero, 0); });
                if (phase == 2) raid.After(1.7f, () => { if (!Dead) Main.Net.SendEnemyFire(Id, 3, new Vector3(Position.X, Position.Y + .3f, Position.Z), Vector3.Zero, 0); });
                atkT = 4.5f * pace; break;
            case 2:   // 기총 소사(예측 사격): 직선으로만 달리면 맞는다
                for (int i = 0; i < (phase == 2 ? 40 : 24); i++) raid.After(i * .06f, () => { if (!Dead && !Staggered) Shoot(4, Aim + Vector3.Down * 3, tg.peer, 2.5f); });
                atkT = 4.5f * pace; break;
            case 3:   // 와스프 소환
                if (raid.Enemies.Values.Count(e => !e.Dead && e.Type == 0 && e.Position.DistanceTo(Position) < 120) < 8)
                    for (int i = 0; i < (phase == 2 ? 4 : 3); i++) raid.HostSpawn(0, Aim + new Vector3(GD.Randf() * 16 - 8, 8, GD.Randf() * 16 - 8));
                atkT = 3.5f * pace; break;
            case 4:   // 2페이즈 주포: 1.5초 충전 예고 → 발사 → 3초간 코어가 열린다(반격 창)
                Main.Net.SendEnemyFire(Id, 6, Aim + Vector3.Down * 2.5f, fdir, tg.peer);
                raid.After(1.6f, () => { if (!Dead) { ventT = 3; exposeDmg = 0; Main.Net.SendEnemyEvent(Id, 4, 0); } });
                atkT = 5.5f; break;
        }
        atkIdx++;
    }

    void Shoot(int kind, Vector3 from, (int peer, Vector3 pos) tg, float spreadDeg) => ShootAt(kind, from, tg.pos, tg.peer, spreadDeg);
    void Shoot(int kind, Vector3 from, int peer, float spreadDeg)
    { foreach (var t in raid.Targets()) if (t.peer == peer) { ShootAt(kind, from, t.pos, peer, spreadDeg); return; } }
    void ShootAt(int kind, Vector3 from, Vector3 at, int peer, float spreadDeg)
    {   // 예측 사격: 지금 속도대로 가면 맞는 자리(80%)를 쏜다. 퀵 부스트의 급가속만이 이걸 깬다
        float speed = kind == 4 ? 70 : 55; var vel = raid.PeerVel(peer); float tt = from.DistanceTo(at) / speed;
        at += vel * tt * .8f;
        float s = Mathf.DegToRad(spreadDeg);
        var dir = ((at - from).Normalized() + new Vector3(GD.Randf() - .5f, GD.Randf() - .5f, GD.Randf() - .5f) * 2 * s).Normalized();
        Main.Net.SendEnemyFire(Id, kind, from, dir, peer);
    }

    void Fly(Vector3 want, float speed, float dt)
    {
        var to = want - Position; float d = to.Length(); if (d < .5f) return;
        var step = to / d * Mathf.Min(d, speed * dt);
        if (raid.Blocked(Position, Position + step.Normalized() * (Radius + 1.5f)))
        {
            var h = new Vector3(step.X, 0, step.Z); var v = new Vector3(0, step.Y, 0); step = Vector3.Zero;
            foreach (var alt in new[] { h, v, h.Rotated(Vector3.Up, 1.2f * orbit), h.Rotated(Vector3.Up, -1.2f * orbit) })
                if (alt.LengthSquared() > 1e-5f && !raid.Blocked(Position, Position + alt.Normalized() * (Radius + 1.5f))) { step = alt.Normalized() * speed * dt; break; }
        }
        Position += step;
    }
    void Walk(Vector3 dir, float speed, float dt)
    {
        var origin = Position + Vector3.Up * 1.2f;
        foreach (float a in new[] { 0f, .8f, -.8f, 1.6f, -1.6f })
        {
            var dd = dir.Rotated(Vector3.Up, a * orbit);
            if (raid.Blocked(origin, origin + dd * (Radius + 1.5f))) continue;
            Position += dd * speed * dt; break;
        }
        Ground();
    }
    void Ground()
    {
        var (end, _, _, hit) = raid.Scan(Position + Vector3.Up * 3, Position + Vector3.Down * 60, T.LWorld);
        if (hit) Position = new Vector3(Position.X, Mathf.MoveToward(Position.Y, end.Y, .5f), Position.Z);
    }
    void Fall(float dt)
    {
        if (!grounded) return;
        var (end, _, _, hit) = raid.Scan(Position, Position + Vector3.Down * 200, T.LWorld);
        float gy = hit ? end.Y + .5f : 0; if (Position.Y > gy) Position = new Vector3(Position.X, Mathf.Max(gy, Position.Y - 25 * dt), Position.Z);
    }
}

// 적 탄. 각 참가자 화면에서 따로 날아가고, 자기 캐릭터가 맞았는지만 스스로 판정한다.
// 0 기총탄 1 유도 미사일 2 레이저(예고 후 발사) 3 지면 충격파 4 중기관총탄 5 보스 미사일
public partial class EProj : Node3D
{
    public int Kind, TargetPeer; public Vector3 Dir; public bool Aimed; float t, speed, dmg; bool hitDone; MeshInstance3D mesh;
    public bool Homing => Kind == 1 || Kind == 5;
    Raid raid => Main.I.Raid;
    public override void _Ready()
    {
        switch (Kind)
        {
            case 0: speed = 55; dmg = 22; mesh = M.Box(this, Vector3.Zero, new Vector3(.12f, .12f, .9f), new Color(1, .4f, .3f), true); break;
            case 4: speed = 70; dmg = 30; mesh = M.Box(this, Vector3.Zero, new Vector3(.16f, .16f, 1.2f), new Color(1, .5f, .2f), true); break;
            case 1: speed = 10; dmg = 220; mesh = M.Box(this, Vector3.Zero, new Vector3(.3f, .3f, .9f), new Color(1, .2f, .5f), true); break;
            case 5: speed = 12; dmg = 260; mesh = M.Box(this, Vector3.Zero, new Vector3(.4f, .4f, 1.2f), new Color(1, .2f, .8f), true); break;
            case 6: dmg = 900; mesh = M.Box(this, Vector3.Zero, new Vector3(.3f, .3f, 1), new Color(1, .6f, .1f), true); break;
            case 2: dmg = 420; mesh = M.Box(this, Vector3.Zero, new Vector3(.05f, .05f, 1), new Color(1, .2f, .2f), true); break;
            case 3: dmg = 550; mesh = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = .92f, OuterRadius = 1f, Rings = 48, RingSegments = 6 }, MaterialOverride = M.Mat(new Color(1, .5f, .1f), true) }; AddChild(mesh); break;
        }
        if (Kind != 3 && Kind != 2 && Kind != 6 && Dir.LengthSquared() > 0) Face(Dir);
    }
    void Face(Vector3 d) { if (d.LengthSquared() < .0001f) return; LookAt(GlobalPosition + d, Mathf.Abs(d.Normalized().Y) > .98f ? Vector3.Right : Vector3.Up); }

    public override void _PhysicsProcess(double dd)
    {
        float dt = (float)dd; t += dt; if (raid == null) { QueueFree(); return; }
        var me = raid.Me; bool can = me != null && !me.Done && !me.Downed; var pc = me?.Center ?? Vector3.Zero;
        if (Kind == 3)
        {   // 퍼지는 고리: 땅에 붙어 있으면 맞는다
            float r = t * 18; mesh.Scale = new Vector3(r, 1.5f, r);
            if (can && !hitDone && Mathf.Abs(new Vector2(pc.X - GlobalPosition.X, pc.Z - GlobalPosition.Z).Length() - r) < 2 && me.GlobalPosition.Y < GlobalPosition.Y + .55f) { hitDone = true; me.TakeDamage(dmg, false, 450, GlobalPosition); }
            if (r > 110) QueueFree(); return;
        }
        if (Kind == 2 || Kind == 6)
        {   // 조준 예고(가는 선이 따라온다) → 0.12초 고정 → 발사. 고정되는 순간 퀵 부스트
            float aimEnd = Kind == 6 ? 1.25f : 1.15f, fireAt = Kind == 6 ? 1.5f : 1.4f, w = Kind == 6 ? 3f : .4f;
            // 발사 순간에 있을 자리를 겨눈다 → 등속 이동은 맞는다. 선이 고정되는(굵어지는) 0.25초 안에 퀵 부스트로 궤도를 바꿔야 한다
            if (t < aimEnd) { var tp = raid.PeerPos(TargetPeer); if (tp.HasValue) Dir = (tp.Value + raid.PeerVel(TargetPeer) * (fireAt - t) - GlobalPosition).Normalized(); }
            var (end, _, _, _) = raid.Scan(GlobalPosition, GlobalPosition + Dir * 260, T.LWorld);
            float len = GlobalPosition.DistanceTo(end); Face(Dir); mesh.Position = new Vector3(0, 0, -len / 2);
            bool fire = t >= fireAt; float tw = fire ? w : (Kind == 6 ? .25f : .03f) * (t >= aimEnd ? 2.5f : 1); mesh.Scale = new Vector3(tw, tw, len);
            Aimed = !fire && TargetPeer == Main.Net.MyId;
            if (fire && !hitDone) { hitDone = true; if (can && SegDist(GlobalPosition, end, pc) < (Kind == 6 ? 2.4f : 1.5f)) me.TakeDamage(dmg * (Kind == 2 && City.Zone(pc) == 3 && pc.Y > -2 ? 1.5f : 1), false, Kind == 6 ? 900 : 320, GlobalPosition); }
            if (t > fireAt + (Kind == 6 ? .35f : .15f)) QueueFree(); return;
        }
        if (Kind == 1 || Kind == 5)
        {
            speed = Mathf.Min(speed + 14 * dt, Kind == 5 ? 22 : 20);
            var tp = raid.PeerPos(TargetPeer);
            if (tp.HasValue && t > .4f && t < 7) Dir = Dir.Slerp((tp.Value - GlobalPosition).Normalized(), Mathf.Min(1, (Kind == 5 ? 1.7f : 2.0f) * dt)).Normalized();
            if (t > 9) { Pop(); return; }
        }
        else if (t > 5) { QueueFree(); return; }
        var from = GlobalPosition; var to = from + Dir * speed * dt;
        if (can && SegDist(from, to, pc) < (Kind == 1 || Kind == 5 ? 1.6f : .8f)) { me.TakeDamage(dmg, false, Kind == 1 || Kind == 5 ? 260 : 40, GlobalPosition - Dir * 3); Pop(); return; }
        if (raid.Blocked(from, to)) { Pop(); return; }
        GlobalPosition = to; Face(Dir);
    }
    public void Pop() { if (Kind == 1 || Kind == 5) Fx.Boom(raid, GlobalPosition, 2.5f, new Color(1, .3f, .5f)); QueueFree(); }
    static float SegDist(Vector3 a, Vector3 b, Vector3 p)
    { var ab = b - a; float l = ab.LengthSquared(); float u = l < 1e-6f ? 0 : Mathf.Clamp((p - a).Dot(ab) / l, 0, 1); return (a + ab * u).DistanceTo(p); }
}
