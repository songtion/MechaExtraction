using Godot;
using System;
using System.Collections.Generic;

// 도시 생성기. 같은 시드면 모든 참가자가 같은 도시를 본다.
// 구역마다 싸우는 방식이 다르다:
//  1 아크 타워   : 거대한 건물 '안'을 층과 아트리움으로 오르내린다
//  2 수몰 옥상가 : 아래는 부식 안개. 지붕과 다리 위로만 다닌다
//  3 함몰 수로   : 지상은 감시탑 사선. 무너진 구멍으로 내려가 지하 수로로 다닌다
//  4 모함 분화구 : 보스 전장
//  0 외곽 폐허   : 출격 지점. 낮은 폐허와 도로
public partial class City
{
    public static float Half = 500;
    public static readonly Rect2 Tower = new(-460, -460, 320, 320), Roofs = new(140, -460, 320, 600), Sewer = new(-460, 160, 560, 300);
    public const float TowerFloorH = 16, HazeY = 16, SewerFloor = -14, CraterR = 112; public const int TowerFloors = 6;
    static readonly string[] CNames = { "외곽 골목 시가지", "아크 타워 내부", "수몰 옥상가", "함몰 수로 지구", "모함 분화구" };
    static readonly string[] CHints = { "골목과 큰길: 엄폐물을 옮겨 다니며 전진하라", "건물 안으로: 층과 아트리움을 오르내려라", "아래는 부식 안개: 지붕 위로만 다녀라", "지상은 감시탑 사선: 구멍으로 내려가 수로로 다녀라", "군체모함의 둥지" };
    static readonly int[] CDanger = { 1, 3, 2, 3, 5 };
    static readonly string[] CLoot = { "고철·잡동사니", "회로·렌즈·데이터 드라이브 / 층마다 경비실에 최상급 상자", "전선·고무·금괴", "모터·에너지 셀", "마더 코어" };
    // 구역 표: 기본 도시는 고정 5구역, 맵툴로 만든 맵은 맵 파일의 구역 표식으로 채운다(CityMap.cs)
    public static string[] ZoneNames = CNames, ZoneHints = CHints, ZoneLoot = CLoot; public static int[] ZoneDanger = CDanger, ZoneTheme = { 0, 1, 2, 3, 4 };
    public static bool IsCustom; public static string MapName = ""; public static List<Rect2> CZones = new();
    public static int Theme(Vector3 p) => ZoneTheme[Zone(p)];                    // 전리품 성격·색조(0 외곽 1 타워 2 옥상가 3 수로 4 분화구)
    public static bool Classic(Vector3 p, int z) => !IsCustom && Zone(p) == z;   // 기본 도시에만 있는 구역 규칙(부식 안개 등)
    public struct Spot { public Vector3 P; public int Tier; }
    public struct ESpot { public Vector3 P; public int Type; }
    public List<Spot> Loot = new(); public List<ESpot> Enemies = new();
    public Vector3[] Spawns = { new(-38, 1, -418), new(418, 1, 418), new(-418, 1, 38) };   // 도로 교차점(건물 블록 사이)
    public (string name, Vector3 pos)[] Exits = new (string, Vector3)[3];
    struct BoxI { public Transform3D X; public Vector3 S; public Color C; public int Grp; }
    readonly List<BoxI> boxes = new(); readonly List<(Vector3 p, Vector3 s, Color c, float a)> glow = new();
    Random rng;

    public static int Zone(Vector3 p)
    {
        var q = new Vector2(p.X, p.Z);
        if (IsCustom) { for (int i = 0; i < CZones.Count; i++) if (CZones[i].HasPoint(q)) return i + 1; return 0; }
        if (Tower.HasPoint(q)) return 1; if (Roofs.HasPoint(q)) return 2; if (Sewer.HasPoint(q)) return 3;
        return q.Length() < CraterR ? 4 : 0;
    }
    void Add(Vector3 c, Vector3 s, Color col, int grp, Basis? rot = null)
    {
        boxes.Add(new BoxI { X = new Transform3D(rot ?? Basis.Identity, c), S = s, C = col, Grp = grp });
        // 건물 크기의 상자는 자동으로 외벽을 입힌다(창 띠, 기둥, 이끼, 담쟁이, 무너진 윗부분, 나무)
        if (rot == null && !inFacade && s.Y >= 8 && s.Y < 100 && Mathf.Min(s.X, s.Z) >= 10 && Mathf.Max(s.X, s.Z) < 120) { inFacade = true; Facade(c, s, col); inFacade = false; }
    }
    // ----- 꾸밈(충돌 없음) -----
    const int DecoGrp = 4; bool inFacade; Random drng = new(7);
    static readonly Color Glass = new(.16f, .21f, .25f), Moss = new(.3f, .4f, .2f), Ivy = new(.3f, .42f, .22f), Leaf = new(.4f, .52f, .26f), Bark = new(.32f, .25f, .2f);
    float DR(float a, float b) => a + (float)drng.NextDouble() * (b - a);
    bool DCh(double p) => drng.NextDouble() < p;
    void Deco(Vector3 c, Vector3 s, Color col, Basis? rot = null) => boxes.Add(new BoxI { X = new Transform3D(rot ?? Basis.Identity, c), S = s, C = col, Grp = DecoGrp });
    void Facade(Vector3 c, Vector3 s, Color col)
    {
        float y0 = c.Y - s.Y / 2, top = c.Y + s.Y / 2; const float fh = 3.7f; int floors = Mathf.Clamp((int)((s.Y - 1.2f) / fh), 1, 14);
        for (int face = 0; face < 4; face++)
        {
            bool xf = face < 2; float sgn = face % 2 == 0 ? 1 : -1, w = xf ? s.Z : s.X, off = (xf ? s.X : s.Z) / 2;
            Vector3 On(float along, float y, float outp) => xf ? new Vector3(c.X + sgn * (off + outp), y, c.Z + along) : new Vector3(c.X + along, y, c.Z + sgn * (off + outp));
            Vector3 Sz(float along, float h, float depth) => xf ? new Vector3(depth, h, along) : new Vector3(along, h, depth);
            var glass = Glass * DR(.8f, 1.25f); glass.A = 1;
            for (int f = 0; f < floors; f++)
            {
                if (DCh(.1)) continue; float y = y0 + 2.3f + f * fh; if (y + 1 > top) break;
                Deco(On(0, y, .04f), Sz(w - 2.6f, 1.6f, .1f), DCh(.12) ? glass * .45f : glass);            // 층마다 창 띠, 가끔 깨져서 검게 뚫린 층
                if (f > 0 && DCh(.3)) { Add(On(0, y - 1.15f, .65f), Sz(w - 1, .3f, 1.3f), col * .85f, 0); if (dbgLedge == null && !IsCustom && Zone(c) == 0 && y > 8) dbgLedge = On(0, y - .9f + 3, .75f); if (DCh(.6)) Add(On(0, y - .65f, 1.25f), Sz(w - 1, .7f, .1f), col * .7f, 0); }   // 아파트 복도 난간: 층 전체를 따라 걷고 착지한다
                for (int u = 0; u < 2; u++) if (f > 0 && DCh(.55))
                {   // 층마다 매달린 것들: 실외기, 작은 발코니, 녹슨 간판, 창틀 화분
                    float a = DR(-w / 2 + 1.5f, w / 2 - 1.5f);
                    switch (drng.Next(4))
                    {
                        case 0: Add(On(a, y - 1.2f, .5f), Sz(1.2f, .75f, .9f), new Color(.6f, .6f, .58f) * DR(.8f, 1), 0); break;   // 실외기(밟고 설 수 있다)
                        case 1: { float bw = DR(2.6f, 4.2f); Add(On(a, y - 1.05f, .9f), Sz(bw, .25f, 1.8f), col * .8f, 0); Add(On(a, y - .6f, 1.75f), Sz(bw, .7f, .1f), new Color(.2f, .2f, .22f), 0); break; }   // 발코니: 착지할 수 있는 바닥 + 낮은 난간
                        case 2: { var sc = CarCol[drng.Next(CarCol.Length)] * DR(.6f, .9f); sc.A = 1; Deco(On(a, y + .2f, .3f), Sz(DR(1.4f, 3), DR(.8f, 1.4f), .12f), sc); break; }
                        default: { var lf = Leaf * DR(.8f, 1.1f); lf.A = 1; Deco(On(a, y - .75f, .3f), Sz(DR(.8f, 1.6f), .4f, .4f), lf); break; }
                    }
                }
            }
            if (DCh(.6)) Deco(On(DR(-w / 2 + 1, w / 2 - 1), c.Y, .3f), Sz(.25f, s.Y, .25f), new Color(.3f, .3f, .32f));   // 빗물 홈통
            if (y0 < .5f && DCh(.5)) Add(On(DR(-w / 3, w / 3), 3.2f, .8f), Sz(DR(3, 6), .2f, 1.6f), Rust * DR(.7f, 1), 0);   // 1층 차양(올라설 수 있다)
            int cols = Mathf.Max(2, (int)(w / 4.6f));
            for (int k = 0; k <= cols; k++) Deco(On(-w / 2 + k * (w / cols), c.Y, .1f), Sz(.55f, s.Y, .22f), col * .93f);   // 세로 기둥 → 창이 칸칸이 나뉘어 보인다
            Deco(On(0, y0 + .5f, .12f), Sz(w + .3f, 1f, .26f), col * .72f);                                                   // 아래 때 탄 띠
            if (DCh(.75))
            {   // 지붕에서 흘러내린 담쟁이
                int n = drng.Next(1, 4);
                for (int k = 0; k < n; k++) { float len = DR(2.5f, Mathf.Min(s.Y * .75f, 15)); var iv = Ivy * DR(.85f, 1.2f); iv.A = 1; Deco(On(DR(-w / 2 + 2, w / 2 - 2), top - len / 2 + .1f, .2f), Sz(DR(1.5f, 4.5f), len, .16f), iv); }
            }
            if (y0 < .5f && DCh(.9)) { var gr = Moss * DR(.85f, 1.15f); gr.A = 1; Deco(On(DR(-w / 3, w / 3), .14f, DR(.5f, 1.1f)), Sz(DR(2.5f, 8), .28f, DR(.8f, 1.8f)), gr); }   // 벽 밑 풀
        }
        // 지붕 이끼
        for (int k = 0; k < 4; k++) if (DCh(.6)) { var ms = Moss * DR(.85f, 1.15f); ms.A = 1; Deco(new Vector3(c.X + DR(-s.X / 4, s.X / 4), top + .04f, c.Z + DR(-s.Z / 4, s.Z / 4)), new Vector3(DR(3, s.X * .45f), .08f, DR(3, s.Z * .45f)), ms); }
        // 무너진 윗부분: 들쭉날쭉한 벽 조각과 드러난 철근 (높은 건물만: 낮은 지붕은 놀이터라 비워 둔다)
        if (s.Y > 15 && DCh(.45))
        {
            int n = drng.Next(3, 7);
            for (int k = 0; k < n; k++)
            {
                bool xs = DCh(.5); float sg = DCh(.5) ? 1 : -1; var sz = new Vector3(xs ? DR(.8f, 1.6f) : DR(3, 9), DR(1.5f, 7), xs ? DR(3, 9) : DR(.8f, 1.6f));
                var p = new Vector3(c.X + (xs ? sg * (s.X / 2 - sz.X / 2) : DR(-s.X / 3, s.X / 3)), top + sz.Y / 2, c.Z + (xs ? DR(-s.Z / 3, s.Z / 3) : sg * (s.Z / 2 - sz.Z / 2)));
                Add(p, sz, col * .88f, 0);
                if (DCh(.6)) Deco(p + new Vector3(DR(-1, 1), sz.Y / 2 + 1.2f, DR(-1, 1)), new Vector3(.12f, DR(2, 4.5f), .12f), new Color(.22f, .16f, .13f), Basis.FromEuler(new Vector3(DR(-.3f, .3f), 0, DR(-.3f, .3f))));
            }
        }
        // 건물 모퉁이에서 자란 나무
        if (y0 < .5f && DCh(.5)) Tree(new Vector3(c.X + (DCh(.5) ? 1 : -1) * (s.X / 2 + 1.5f), 0, c.Z + (DCh(.5) ? 1 : -1) * (s.Z / 2 + 1.5f)), DR(.8f, 1.3f));
    }
    void Tree(Vector3 p, float k)
    {
        float h = 5.5f * k; inFacade = true; Add(p + Vector3.Up * h / 2, new Vector3(.55f * k, h, .55f * k), Bark, 0); inFacade = false;
        Deco(p + new Vector3(.8f, h * .62f, 0), new Vector3(.25f, 2.2f * k, .25f), Bark, Basis.FromEuler(new Vector3(0, 0, -.8f)));
        for (int i = 0; i < 4; i++)
        {
            var lf = Leaf * DR(.8f, 1.2f); lf.A = 1; float r = DR(2.4f, 4f) * k;
            Deco(p + new Vector3(DR(-1.6f, 1.6f) * k, h + DR(-.6f, 1.6f) * k, DR(-1.6f, 1.6f) * k), new Vector3(r, r * DR(.55f, .8f), r), lf, Basis.FromEuler(new Vector3(DR(-.3f, .3f), DR(0, 3), DR(-.3f, .3f))));
        }
    }
    // 구역 표지: 멀리서도 보이는 높은 기둥과 구역 색 고리. 어디가 어디인지 색으로 안다
    public static readonly Color[] ZoneCol = { new(.9f, .82f, .6f), new(1f, .68f, .2f), new(.3f, .9f, .9f), new(.55f, 1f, .3f), new(1f, .25f, .2f) };
    void Mast(Vector3 b, float h, Color col)
    {
        inFacade = true; Add(b + Vector3.Up * h / 2, new Vector3(2.6f, h, 2.6f), new Color(.2f, .2f, .22f), 0); inFacade = false;
        for (float y = 18; y < h; y += 22) Glow(b + Vector3.Up * y, new Vector3(7, 1.6f, 7), col);
        Glow(b + Vector3.Up * (h + 4), new Vector3(5, 10, 5), col);
        foreach (int s in new[] { -1, 1 }) { Deco(b + new Vector3(s * 6, h * .3f, 0), new Vector3(.25f, h * .62f, .25f), new Color(.2f, .2f, .22f), Basis.FromEuler(new Vector3(0, 0, s * .2f))); Deco(b + new Vector3(0, h * .3f, s * 6), new Vector3(.25f, h * .62f, .25f), new Color(.2f, .2f, .22f), Basis.FromEuler(new Vector3(-s * .2f, 0, 0))); }
    }
    static Vector3 ZoneCenter(int z) => z == 1 ? new Vector3(Tower.GetCenter().X, 0, Tower.GetCenter().Y) : z == 2 ? new Vector3(Roofs.GetCenter().X, 0, Roofs.GetCenter().Y) : z == 3 ? new Vector3(Sewer.GetCenter().X, 0, Sewer.GetCenter().Y) : Vector3.Zero;
    // 교차로 이정표: 가장 가까운 구역 쪽으로 그 구역 색 판을 단다
    void Signpost(Vector3 c)
    {
        int best = 1; float bd = 1e9f; for (int z = 1; z <= 4; z++) { float d = (ZoneCenter(z) - c).Length(); if (d < bd) { bd = d; best = z; } }
        var dir = (ZoneCenter(best) - c); dir.Y = 0; dir = dir.Normalized(); var p = c + new Vector3(5.2f, 0, 5.2f);
        Deco(p + Vector3.Up * 2.6f, new Vector3(.22f, 5.2f, .22f), new Color(.2f, .2f, .22f));
        Glow(p + Vector3.Up * 4.6f + dir * 1.1f, Mathf.Abs(dir.X) > Mathf.Abs(dir.Z) ? new Vector3(2.4f, .8f, .18f) : new Vector3(.18f, .8f, 2.4f), ZoneCol[best]);
    }
    void Glow(Vector3 p, Vector3 s, Color c, float a = 1) => glow.Add((p, s, c, a));
    float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    bool Ch(double p) => rng.NextDouble() < p;
    bool quiet;   // 조용한 블록: 지형과 엄폐물은 그대로, 적은 없고 상자는 절반 → 교전과 탐색이 번갈아 온다
    void E(Vector3 p, int type) { if ((type == 0 || type == 2) && rng.NextDouble() < .4) return; if (!quiet) Enemies.Add(new ESpot { P = p, Type = type }); }
    void L(Vector3 p, int tier) { if (!quiet || rng.NextDouble() < .5) Loot.Add(new Spot { P = p, Tier = tier }); }

    public void Build(Node3D root, int seed)
    { Covers.Clear(); Reinforce.Clear(); IsCustom = false; MapName = ""; Half = 500; ZoneNames = CNames; ZoneHints = CHints; ZoneLoot = CLoot; ZoneDanger = CDanger; ZoneTheme = new[] { 0, 1, 2, 3, 4 }; ExitClose = null;
        rng = new Random(seed);
        var gc = new Color(.25f, .25f, .26f);
        // 지면: 수로 지구만 비워 둔다(그 아래가 지하)
        float sx0 = Sewer.Position.X, sx1 = Sewer.End.X, sz0 = Sewer.Position.Y, sz1 = Sewer.End.Y, H = Half + 20;
        var ground = new List<Rect2> { new(-H, -H, H * 2, sz0 + H), new(-H, sz1, H * 2, H - sz1), new(-H, sz0, sx0 + H, sz1 - sz0), new(sx1, sz0, H - sx1, sz1 - sz0) };
        pits.Clear(); Dbg.Clear(); dbgLedge = null; quietSegs.Clear(); roofRamps.Clear(); openSpots.Clear();
        foreach (var (c, s) in new[] { (new Vector3(0, 70, -Half - 3), new Vector3(Half * 2, 180, 6)), (new Vector3(0, 70, Half + 3), new Vector3(Half * 2, 180, 6)),
                                       (new Vector3(-Half - 3, 70, 0), new Vector3(6, 180, Half * 2)), (new Vector3(Half + 3, 70, 0), new Vector3(6, 180, Half * 2)) })
            Add(c, s, new Color(.15f, .15f, .17f), 0);
        drng = new Random(seed + 77);
        BuildTower(); BuildRoofs(); BuildSewer(); BuildCrater(); BuildOutskirts();
        // 캡슐 자리(반경 5.5m)는 비운다: 차·잔해·상자가 캡슐을 가리거나 띄우지 않게
        boxes.RemoveAll(b => { foreach (var (_, ep) in Exits) { var c = b.X.Origin; if (new Vector2(c.X - ep.X, c.Z - ep.Z).Length() < 5.5f && c.Y - b.S.Y / 2 < ep.Y + 6 && c.Y + b.S.Y / 2 > ep.Y + .05f) return true; } return false; });
        foreach (var (_, ep) in Exits) { ExitCover(ep); float a = R(0, 6.28f); Enemies.Add(new ESpot { P = ep + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 16, Type = 7 }); }   // 캡슐마다 용병기 한 기
        // 땅: 꺼진 도로 구멍만 빼고 깐다
        foreach (var pit in pits) { var next = new List<Rect2>(); foreach (var g in ground) next.AddRange(Cut(g, pit)); ground = next; }
        inFacade = true; foreach (var g in ground) Add(new Vector3(g.GetCenter().X, -8, g.GetCenter().Y), new Vector3(g.Size.X, 16, g.Size.Y), gc, 0); inFacade = false;
        Mast(ZoneCenter(1) + new Vector3(0, TowerFloors * TowerFloorH, 0) + new Vector3(70, 0, 70), 70, ZoneCol[1]);
        Mast(ZoneCenter(2) + new Vector3(0, HazeY, 0), 150, ZoneCol[2]);
        Mast(ZoneCenter(3) + new Vector3(-150, 0, -172), 140, ZoneCol[3]);
        for (int k = 0; k < 5; k++) { float a = k * 1.2566f + .4f; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (CraterR + 14); inFacade = true; Add(p + Vector3.Up * 28, new Vector3(5, 62, 5), new Color(.12f, .1f, .1f), 0, Basis.FromEuler(new Vector3(Mathf.Sin(a) * .25f, 0, -Mathf.Cos(a) * .25f))); inFacade = false; Glow(p + new Vector3(0, 60, 0), new Vector3(3, 8, 3), ZoneCol[4]); }
        Emit(root);
    }

    // ===== 1. 아크 타워: 거대한 건물 내부 =====
    void BuildTower()
    {
        float x0 = Tower.Position.X, z0 = Tower.Position.Y, cell = 40, fh = TowerFloorH; int n = 8, F = TowerFloors;
        var wall = new Color(.3f, .37f, .42f); var slab = new Color(.24f, .29f, .33f); var shell = new Color(.2f, .25f, .3f);
        bool Atr(int i, int j) => i >= 3 && i <= 4 && j >= 3 && j <= 4;
        Vector3 Cc(int i, int j, float y) => new(x0 + (i + .5f) * cell, y, z0 + (j + .5f) * cell);
        // 층마다 경비실 하나: 센티넬 2 + 리퍼 2가 지키는 최상급 상자
        var gi = new int[F + 1]; var gj = new int[F + 1];
        for (int f = 0; f < F; f++) do { gi[f] = rng.Next(n); gj[f] = rng.Next(n); } while (gi[f] >= 2 && gi[f] <= 5 && gj[f] >= 2 && gj[f] <= 5);
        for (int f = 0; f <= F; f++)
        {
            float y = f * fh;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (Atr(i, j)) continue;
                    bool guard = f < F && i == gi[f] && j == gj[f];
                    bool hole = f > 0 && Ch(f == F ? .08 : .13) && !(f == F && i == 1 && j == 1) && !guard && !(i == gi[Math.Max(0, f - 1)] && j == gj[Math.Max(0, f - 1)]);
                    if (f > 0 && !hole) Add(Cc(i, j, y - .5f), new Vector3(cell, 1, cell), slab, 1);
                    if (f == F) continue;
                    if (hole) Glow(Cc(i, j, y + .2f) + new Vector3(0, 0, cell / 2 - 1), new Vector3(cell - 4, .3f, .3f), new Color(1, .7f, .2f));   // 뚫린 바닥 표시
                    var c = Cc(i, j, y);
                    if (guard)
                    {
                        L(c + new Vector3(-3, .5f, 0), 3); L(c + new Vector3(3, .5f, 0), 3);
                        E(c + new Vector3(-12, 1.2f, -12), 3); E(c + new Vector3(12, 1.2f, 12), 3); E(c + new Vector3(-10, 0, 10), 2); E(c + new Vector3(10, 0, -10), 2);
                        Glow(c + new Vector3(0, fh - 1.3f, 0), new Vector3(16, .4f, 16), new Color(1, .25f, .2f), .5f);   // 붉은 천장등 = 경비실
                        continue;
                    }
                    if (!hole && Ch(.12)) L(c + new Vector3(R(-12, 12), .5f, R(-12, 12)), f >= 2 ? 2 : 1);
                    if (!hole && Ch(.22)) { var ep = c + new Vector3(R(-8, 8), 0, R(-8, 8)); int et = Ch(.5) ? 6 : Ch(.25) ? 3 : 2; E(ep, et); if (et == 6) Add(ep + new Vector3(0, .55f, Ch(.5) ? 1.6f : -1.6f), new Vector3(4, 1.1f, .6f), wall * .9f, 1); }   // 사격병은 자기 엄폐물과 함께 놓인다
                    if (!hole && Ch(.55)) { var s = new Vector3(R(3, 8), Ch(.5) ? 1.15f : R(2.2f, 4), R(1, 4)); Add(c + new Vector3(R(-13, 13), s.Y / 2, R(-13, 13)), s, wall * .8f, 1); }   // 엄폐물(기계 설비)
                    // 칸막이 벽: 가운데 14m 문이 뚫려 있다
                    if (i < n - 1 && !Atr(i + 1, j) && Ch(.55)) { float wx = x0 + (i + 1) * cell; foreach (int s in new[] { -1, 1 }) Add(new Vector3(wx, y + fh / 2 - .5f, c.Z + s * 13.5f), new Vector3(1, fh - 1, 13), wall, 1); }
                    if (j < n - 1 && !Atr(i, j + 1) && Ch(.55)) { float wz = z0 + (j + 1) * cell; foreach (int s in new[] { -1, 1 }) Add(new Vector3(c.X + s * 13.5f, y + fh / 2 - .5f, wz), new Vector3(13, fh - 1, 1), wall, 1); }
                    if ((i + j + f) % 3 == 0) Glow(c + new Vector3(0, fh - 1.3f, 0), new Vector3(10, .3f, .6f), new Color(.6f, .9f, 1f));   // 천장 조명
                }
            if (f == F) break;
            // 외벽: 군데군데 뚫린 곳이 출입구
            for (int k = 0; k < n; k++)
            {
                double breach = f == 0 ? .4 : .22; float yc = y + fh / 2, t = (k + .5f) * cell;
                if (!Ch(breach)) Add(new Vector3(x0 + t, yc, z0), new Vector3(cell, fh, 2), shell, 1); else Glow(new Vector3(x0 + t, y + fh - .5f, z0), new Vector3(cell - 6, .4f, .4f), new Color(.3f, 1, .5f));
                if (!Ch(breach)) Add(new Vector3(x0 + t, yc, z0 + n * cell), new Vector3(cell, fh, 2), shell, 1); else Glow(new Vector3(x0 + t, y + fh - .5f, z0 + n * cell), new Vector3(cell - 6, .4f, .4f), new Color(.3f, 1, .5f));
                if (!Ch(breach)) Add(new Vector3(x0, yc, z0 + t), new Vector3(2, fh, cell), shell, 1); else Glow(new Vector3(x0, y + fh - .5f, z0 + t), new Vector3(.4f, .4f, cell - 6), new Color(.3f, 1, .5f));
                if (!Ch(breach)) Add(new Vector3(x0 + n * cell, yc, z0 + t), new Vector3(2, fh, cell), shell, 1); else Glow(new Vector3(x0 + n * cell, y + fh - .5f, z0 + t), new Vector3(.4f, .4f, cell - 6), new Color(.3f, 1, .5f));
            }
            // 아트리움: 층마다 다리 하나, 떠 있는 와스프
            var ac = new Vector3(x0 + 4 * cell, y, z0 + 4 * cell);
            if (f > 0) { if (Ch(.5)) Add(ac + new Vector3(0, -.5f, R(-30, 30)), new Vector3(80, 1, 6), slab * 1.2f, 1); else Add(ac + new Vector3(R(-30, 30), -.5f, 0), new Vector3(6, 1, 80), slab * 1.2f, 1); }
            E(ac + new Vector3(R(-20, 20), 8, R(-20, 20)), 0); if (f >= 3) E(ac + new Vector3(R(-20, 20), 9, R(-20, 20)), f == 5 ? 1 : 0);
        }
        E(new Vector3(x0 + 4 * cell, 0, z0 + 4 * cell), 4);                                    // 아트리움 바닥의 바스티온
        for (int k = 0; k < 4; k++) L(new Vector3(x0 + 4 * cell + R(-30, 30), .5f, z0 + 4 * cell + R(-30, 30)), 3);
        var pad = new Vector3(x0 + 1.5f * cell, F * fh, z0 + 1.5f * cell);                     // 옥상 헬리패드 = 탈출 지점
        Exits[0] = ("탈출: 타워 앞 교차로", new Vector3(-114, 0, -418));   // 캡슐은 땅으로 내려가므로 지상 도로에 둔다(옥상은 닿기 어렵다)
    }

    // ===== 2. 수몰 옥상가: 지붕 위 =====
    void BuildRoofs()
    {
        float x0 = Roofs.Position.X, z0 = Roofs.Position.Y, pitch = 40; int nx = 8, nz = 15;
        float s1 = R(0, 6), s2 = R(0, 6); var hs = new float[nx, nz]; var ws = new Vector2[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                bool keep = (i == 6 && j == 7) || !Ch(.1);
                hs[i, j] = keep ? Mathf.Clamp(46 + 16 * (Mathf.Sin(i * .9f + s1) + Mathf.Cos(j * .7f + s2)) + R(-5, 5), 26, 84) : 0;
                ws[i, j] = new Vector2(R(27, 33), R(27, 33));
            }
        // 최상급 상자는 가장 높은 지붕 8곳에만, 센티넬 1 + 와스프 2가 지킨다
        var tall = new List<float>(); for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) if (!(i == 6 && j == 7)) tall.Add(hs[i, j]);
        tall.Sort(); float topH = tall[tall.Count - 8];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float h = hs[i, j]; if (h <= 0) continue; bool pad = i == 6 && j == 7, vault = !pad && h >= topH;
                var c = new Vector3(x0 + (i + .5f) * pitch, 0, z0 + (j + .5f) * pitch); float w = ws[i, j].X, d = ws[i, j].Y;
                var col = new Color(.5f, .37f, .29f) * R(.8f, 1.15f); col.A = 1;
                Add(c + Vector3.Up * h / 2, new Vector3(w, h, d), col, 2);
                var top = c + Vector3.Up * h;
                // 난간·설비·광고판: 지붕 위 엄폐물
                int props = rng.Next(2, 5); if (pad) props = 0;   // 탈출 패드 지붕은 비워 둔다
                for (int k = 0; k < props; k++)
                {
                    int kind = rng.Next(3);
                    var p = top + new Vector3(R(-w / 2 + 2, w / 2 - 2), 0, R(-d / 2 + 2, d / 2 - 2));
                    if (kind == 0) { var s = new Vector3(R(2, 4), R(1.4f, 2.4f), R(2, 4)); Add(p + Vector3.Up * s.Y / 2, s, col * .7f, 2); }
                    else if (kind == 1) { bool ax = Ch(.5); Add(p + Vector3.Up * 3.5f, ax ? new Vector3(R(8, 14), 7, .5f) : new Vector3(.5f, 7, R(8, 14)), new Color(.6f, .5f, .3f), 2); }
                    else { Add(p + Vector3.Up * 2.5f, new Vector3(3, 5, 3), new Color(.35f, .4f, .45f), 2); }
                }
                if (!pad && (vault || Ch(.4)))
                {   // 옥탑방: 안에 전리품
                    var p = top + new Vector3(R(-w / 4, w / 4), 0, R(-d / 4, d / 4)); var hc = col * .6f;
                    Add(p + new Vector3(0, 3.2f, 0), new Vector3(7, .4f, 7), hc, 2); Add(p + new Vector3(-3.3f, 1.5f, 0), new Vector3(.4f, 3, 7), hc, 2);
                    Add(p + new Vector3(3.3f, 1.5f, 0), new Vector3(.4f, 3, 7), hc, 2); Add(p + new Vector3(0, 1.5f, 3.3f), new Vector3(7, 3, .4f), hc, 2);
                    L(p + new Vector3(0, .5f, 1.5f), vault ? 3 : 2);
                    if (vault) Glow(p + new Vector3(0, 3.6f, 0), new Vector3(7.4f, .4f, 7.4f), new Color(1, .25f, .2f));   // 붉은 지붕 = 최상급 상자
                }
                else if (!pad && Ch(.3)) L(top + new Vector3(R(-w / 3, w / 3), .5f, R(-d / 3, d / 3)), 2);
                // 옆 건물로 건너가는 다리(판자·무너진 크레인)
                if (i + 1 < nx && hs[i + 1, j] > 0 && Ch(.6)) Bridge(top + new Vector3(w / 2 - 1, 0, R(-6, 6)), new Vector3(c.X + pitch - ws[i + 1, j].X / 2 + 1, hs[i + 1, j], c.Z + R(-6, 6)));
                if (j + 1 < nz && hs[i, j + 1] > 0 && Ch(.6)) Bridge(top + new Vector3(R(-6, 6), 0, d / 2 - 1), new Vector3(c.X + R(-6, 6), hs[i, j + 1], c.Z + pitch - ws[i, j + 1].Y / 2 + 1));
                double e = rng.NextDouble();
                if (vault) { E(top + new Vector3(R(-5, 5), 0, -6), 3); E(top + new Vector3(0, 9, 0), 0); E(top + new Vector3(4, 11, 3), 0); }
                else if (pad) { }
                else if (e < .26) { E(top + new Vector3(0, 9, 0), 0); E(top + new Vector3(4, 11, 3), 0); }
                else if (e < .38) E(top + new Vector3(R(-5, 5), 0, R(-5, 5)), 3);
                else if (e < .46) E(top + new Vector3(0, 16, 0), 1);
                else if (e < .56) E(top + new Vector3(R(-5, 5), 0, R(-5, 5)), 2);
                else if (e < .74) { var ep = top + new Vector3(R(-6, 6), 0, R(-6, 6)); E(ep, 6); Add(ep + new Vector3(0, .55f, 1.5f), new Vector3(3.6f, 1.1f, .6f), col * .8f, 2); Add(ep + new Vector3(1.9f, .55f, 0), new Vector3(.6f, 1.1f, 3), col * .8f, 2); }
                if (!pad) foreach (int s in new[] { -1, 1 }) if (Ch(.6)) Add(top + new Vector3(s * (w / 2 - .4f), .55f, R(-5, 5)), new Vector3(.6f, 1.1f, R(5, 9)), col * .85f, 2);   // 난간(낮은 엄폐)
            }
        // 부식 안개: HazeY 아래는 피해를 입는다
        Glow(new Vector3(Roofs.GetCenter().X, HazeY, Roofs.GetCenter().Y), new Vector3(Roofs.Size.X + 16, .3f, Roofs.Size.Y + 16), new Color(.75f, .8f, .2f), .5f);
        Glow(new Vector3(Roofs.GetCenter().X, HazeY - 6, Roofs.GetCenter().Y), new Vector3(Roofs.Size.X + 16, .3f, Roofs.Size.Y + 16), new Color(.6f, .7f, .15f), .6f);
        Exits[1] = ("탈출: 옥상가 입구 교차로", new Vector3(114, 0, -190));
    }
    void Bridge(Vector3 a, Vector3 b)
    {
        var mid = (a + b) / 2; var d = b - a; float len = d.Length(); if (len < 2) return;
        var up = Vector3.Up; var basis = Basis.LookingAt(d / len, up);
        Add(mid - Vector3.Up * .2f, new Vector3(3.2f, .4f, len + 2), new Color(.55f, .45f, .3f), 2, basis);
    }

    // ===== 3. 함몰 수로: 부서진 지면과 지하 =====
    void BuildSewer()
    {
        float x0 = Sewer.Position.X, z0 = Sewer.Position.Y, cell = 20, fy = SewerFloor; int nx = 28, nz = 15;
        var earth = new Color(.27f, .25f, .22f); var road = new Color(.3f, .3f, .31f); var tun = new Color(.2f, .28f, .25f);
        Add(new Vector3(Sewer.GetCenter().X, fy - 1, Sewer.GetCenter().Y), new Vector3(Sewer.Size.X, 2, Sewer.Size.Y), tun, 3);
        (int i, int j)[] chambers = { (6, 7), (16, 5), (23, 11) };
        bool Cham(int i, int j) { foreach (var c in chambers) if (Math.Abs(i - c.i) <= 1 && Math.Abs(j - c.j) <= 1) return true; return false; }
        bool Tun(int i, int j) => j % 4 == 1 || i % 5 == 2 || Cham(i, j);
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                var c = new Vector3(x0 + (i + .5f) * cell, 0, z0 + (j + .5f) * cell);
                if (!Tun(i, j))
                {
                    Add(c + Vector3.Up * fy / 2, new Vector3(cell, -fy, cell), earth * R(.9f, 1.1f), 3);
                    if (Ch(.3)) { var s = new Vector3(R(3, 9), R(1.5f, 5), R(1, 4)); Add(c + new Vector3(R(-5, 5), s.Y / 2, R(-5, 5)), s, road * .85f, 3, Basis.FromEuler(new Vector3(0, R(0, 3), R(-.15f, .15f)))); }
                    if (i % 6 == 3 && j % 4 == 3) { Add(c + Vector3.Up * 7, new Vector3(3, 14, 3), new Color(.4f, .2f, .2f), 3); E(c + Vector3.Up * 14, 3); }   // 감시탑
                    else if (Ch(.05)) L(c + new Vector3(R(-5, 5), .5f, R(-5, 5)), 1);
                    continue;
                }
                bool cham = Cham(i, j); bool hole = !cham && Ch(.24);
                if (!hole) Add(c - Vector3.Up, new Vector3(cell, 2, cell), road * R(.9f, 1.05f), 3);
                else
                {   // 무너진 구멍: 떨어진 판이 경사로가 된다
                    Glow(c + new Vector3(0, -1.6f, 0), new Vector3(cell - 2, .25f, .25f), new Color(.3f, 1, .9f));
                    if (Ch(.7)) Add(c + new Vector3(0, fy / 2, 0), new Vector3(cell - 6, 1.2f, 24), road * .8f, 3, new Basis(Vector3.Right, Ch(.5) ? .62f : -.62f));
                }
                if ((i * 3 + j) % 4 == 0) Glow(c + new Vector3(0, -2.4f, 0), new Vector3(1, .3f, 6), new Color(.3f, .9f, .8f));   // 수로 조명
                var fl = c + Vector3.Up * fy;
                if (!cham) { if (Ch(.11)) { var ep = fl + new Vector3(R(-4, 4), 0, R(-4, 4)); bool tr = Ch(.5); E(ep, tr ? 6 : 2); if (tr) { Add(ep + new Vector3(1.5f, .55f, 0), new Vector3(.6f, 1.1f, 3.4f), tun * 1.4f, 3); Add(ep + new Vector3(0, .55f, 1.5f), new Vector3(3.4f, 1.1f, .6f), tun * 1.4f, 3); } } else if (Ch(.04)) E(fl + Vector3.Up * 6, 0); if (Ch(.16)) L(fl + new Vector3(R(-6, 6), .5f, R(-6, 6)), 2); }
                if (Ch(.3)) { var s = new Vector3(R(2, 5), Ch(.6) ? 1.15f : R(2.2f, 4), R(.8f, 2.5f)); Add(fl + new Vector3(R(-6, 6), s.Y / 2, R(-6, 6)), s, tun * 1.3f, 3); }   // 수로 안 엄폐물(파이프·잔해)
            }
        for (int k = 0; k < chambers.Length; k++)
        {
            var c = new Vector3(x0 + (chambers[k].i + .5f) * cell, fy, z0 + (chambers[k].j + .5f) * cell);
            for (int q = 0; q < (k == 2 ? 2 : 3); q++) L(c + new Vector3(R(-20, 20), .5f, R(-20, 20)), k == 2 ? 2 : 3);   // 탈출구 방(k=2)은 최상급 상자를 두지 않는다
            Glow(c + new Vector3(0, -fy - 2.5f, 0), new Vector3(30, .3f, 1), new Color(1, .8f, .4f));
            if (k < 2) E(c + new Vector3(8, 0, 8), 4); E(c + new Vector3(-10, 0, 5), 2); E(c + new Vector3(10, 0, -10), 2);
        }
        Glow(new Vector3(Sewer.GetCenter().X, fy + .35f, Sewer.GetCenter().Y), new Vector3(Sewer.Size.X, .2f, Sewer.Size.Y), new Color(.15f, .4f, .45f), .55f);   // 고인 물
        Exits[2] = ("탈출: 지하 수문", new Vector3(x0 + (chambers[2].i + .5f) * cell, fy, z0 + (chambers[2].j + .5f) * cell));
    }

    // ===== 4. 모함 분화구 =====
    void BuildCrater()
    {
        var col = new Color(.33f, .2f, .18f);
        for (int k = 0; k < 30; k++)
        {
            if (Ch(.25)) continue; float a = k / 30f * Mathf.Tau; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (CraterR - 4);
            var s = new Vector3(R(14, 22), R(6, 18), R(5, 9));
            Add(p + Vector3.Up * s.Y * .4f, s, col * R(.8f, 1.2f), 0, Basis.FromEuler(new Vector3(R(-.2f, .2f), -a + Mathf.Pi / 2, R(-.2f, .2f))));
        }
        for (int k = 0; k < 8; k++)
        {   // 부러진 기둥: 탄막을 끊는 엄폐물
            float a = k / 8f * Mathf.Tau + .3f; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(48, 66); float h = R(14, 30);
            Add(p + Vector3.Up * h / 2, new Vector3(7, h, 7), col * 1.3f, 0, Basis.FromEuler(new Vector3(R(-.12f, .12f), R(0, 1), R(-.12f, .12f))));
        }
        for (int k = 0; k < 8; k++) { float a = R(0, Mathf.Tau); L(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(70, 95) + Vector3.Up * .5f, 3); }
        E(Vector3.Zero, 5);
    }

    // ===== 0. 외곽 골목 시가지 =====
    // 큰길(폭 12m)이 76m 격자로 나 있고, 블록마다 건물 넷 사이로 폭 6m 십자 골목이 지난다.
    // 모든 길 구간과 블록은 '교전 틀'로 채운다: 엄폐 사격병(닻) + 엄폐를 깨는 돌격병(몰이) + 위에서 보는 감시(지붕·공중) → 그 너머에 보상.
    static readonly Color Asph = new(.22f, .22f, .24f), Conc = new(.62f, .6f, .56f), Rust = new(.45f, .3f, .22f), Dump = new(.2f, .38f, .3f);
    static readonly Color[] CarCol = { new(.5f, .16f, .14f), new(.2f, .3f, .45f), new(.6f, .58f, .5f), new(.25f, .26f, .28f), new(.55f, .45f, .2f) };
    Basis Yaw(float a) => new Basis(Vector3.Up, a);
    void Car(Vector3 p, float yaw)
    {   // 보닛(낮은 엄폐) + 객실(반쯤 높은 엄폐)
        var col = CarCol[rng.Next(CarCol.Length)] * R(.7f, 1f); col.A = 1; var bs = Yaw(yaw);
        Add(p + Vector3.Up * .62f, new Vector3(1.9f, 1.15f, 4.3f), col, 0, bs);
        Add(p + bs * new Vector3(0, 1.45f, .3f), new Vector3(1.7f, .55f, 2.1f), col * .7f, 0, bs);
        Deco(p + bs * new Vector3(0, 1.47f, .3f), new Vector3(1.74f, .36f, 1.7f), Glass, bs); Deco(p + bs * new Vector3(0, 1.47f, .3f), new Vector3(1.4f, .38f, 2.14f), Glass, bs);     // 유리
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Deco(p + bs * new Vector3(sx * .9f, .32f, sz * 1.4f), new Vector3(.28f, .64f, .64f), new Color(.08f, .08f, .09f), bs);   // 바퀴
        if (DCh(.4)) { var rs = Rust * DR(.8f, 1.1f); rs.A = 1; Deco(p + bs * new Vector3(DR(-.4f, .4f), 1.2f, DR(-1.9f, -1)), new Vector3(1.5f, .03f, 1.2f), rs, bs); }                      // 녹
    }
    void Bus(Vector3 p, float yaw) { var col = CarCol[rng.Next(CarCol.Length)] * .8f; col.A = 1; Add(p + Vector3.Up * 1.4f, new Vector3(2.6f, 2.7f, 10.5f), col, 0, Yaw(yaw) * new Basis(Vector3.Forward, R(-.06f, .06f))); }
    public static List<(Vector3 P, float Yaw)> Covers = new();
    void Barrier(Vector3 p, float yaw, float len = 3.2f) { Covers.Add((p, yaw)); BarrierBox(p, yaw, len); }
    void BarrierBox(Vector3 p, float yaw, float len) => Add(p + Vector3.Up * .58f, new Vector3(len, 1.16f, .6f), Conc * R(.85f, 1.05f), 0, Yaw(yaw));
    void Sandbag(Vector3 p, float yaw) { Add(p + Vector3.Up * .55f, new Vector3(4.4f, 1.1f, 1f), new Color(.5f, .45f, .33f), 0, Yaw(yaw)); Add(p + Yaw(yaw) * new Vector3(1.6f, 1.35f, 0), new Vector3(1.2f, .5f, 1f), new Color(.46f, .41f, .3f), 0, Yaw(yaw)); }
    void Dumpster(Vector3 p, float yaw) => Add(p + Vector3.Up * .6f, new Vector3(2.3f, 1.2f, 1.2f), Dump * R(.8f, 1.1f), 0, Yaw(yaw));
    void Crates(Vector3 p, bool tall) { Add(p + Vector3.Up * .6f, new Vector3(1.4f, 1.2f, 1.4f), Rust, 0, Yaw(R(0, 1))); if (tall) Add(p + new Vector3(.1f, 1.8f, 0), new Vector3(1.3f, 1.2f, 1.3f), Rust * .85f, 0, Yaw(R(0, 1))); }
    void Slab(Vector3 p, float yaw, float len, float tilt)
    {   // 들린 도로 판: 한쪽이 솟아 낮은 엄폐가 되고, 반대쪽은 타고 오르는 경사
        Add(p + Vector3.Up * (Mathf.Sin(Mathf.Abs(tilt)) * len * .5f - .15f), new Vector3(R(4, 7), .45f, len), Asph * R(.9f, 1.2f), 0, Yaw(yaw) * new Basis(Vector3.Right, tilt));
    }
    void Ledge(Vector3 p, float yaw, int tier)
    {   // 비상계단 발판: 점프 부스터로 올라서는 자리. 가끔 보상
        Add(p, new Vector3(4.2f, .3f, 1.5f), Rust * .8f, 0, Yaw(yaw)); Glow(p + Yaw(yaw) * new Vector3(0, .5f, .7f), new Vector3(4.2f, .08f, .08f), new Color(1, .7f, .2f));
        if (tier > 0) L(p + Vector3.Up * .6f, tier);
    }

    void BuildOutskirts()
    {
        const float pitch = 76, road = 12, alley = 6; int n = 13; float o = -494, lot = pitch - road, q = (lot - alley) / 2;   // lot 64, 건물 한 칸 29
        bool Skip(Vector2 v) => Tower.Grow(34).HasPoint(v) || Roofs.Grow(34).HasPoint(v) || Sewer.Grow(34).HasPoint(v) || v.Length() < CraterR + 45;
        bool NearSpawn(Vector3 p, float r) { foreach (var s in Spawns) if (new Vector2(p.X - s.X, p.Z - s.Z).Length() < r) return true; foreach (var (_, ep) in Exits) if (ep.Y < 5 && new Vector2(p.X - ep.X, p.Z - ep.Z).Length() < r) return true; return false; }   // 출격 지점·지상 탈출구 근처엔 구덩이·언덕을 만들지 않는다
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                var bc = new Vector3(o + i * pitch + pitch / 2, 0, o + j * pitch + pitch / 2);
                if (Skip(new Vector2(bc.X, bc.Z))) continue;
                quiet = Ch(.5); Block(bc, q, alley, rng.Next(5)); quiet = false;
                // 이 블록의 서쪽 길(Z 방향)과 남쪽 길(X 방향)
                var inter = new Vector3(o + i * pitch, 0, o + j * pitch);
                Street(inter, false, NearSpawn(inter + new Vector3(0, 0, 38), 46) ? 4 : rng.Next(12));   // 교전 구간 넷 + 한산한 구간(절반): 싸움과 숨 돌리기가 번갈아 온다
                Street(inter, true, NearSpawn(inter + new Vector3(38, 0, 0), 46) ? 4 : rng.Next(12));
                if (!NearSpawn(inter, 20)) Intersection(inter, (i + 2 * j) % 4 == 0 ? rng.Next(1, 3) : 0);
            }
        FinishTerrain(NearSpawn);
    }

    // ---- 큰길 한 구간(76m). s = 길 따라 6~70, t = 길 폭 -6~6 ----
    void Street(Vector3 org, bool alongX, int kind)
    {
        Vector3 P(float s, float t, float y = 0) => org + (alongX ? new Vector3(s, y, t) : new Vector3(t, y, s));
        float ya = alongX ? 0 : Mathf.Pi / 2;    // 길을 가로막는 방향의 회전(장벽이 길에 수직)
        float acr = alongX ? Mathf.Pi / 2 : 0;   // 길을 가로지르는 긴 물체
        for (int k = 0; k < 7; k++) if (DCh(.75)) Deco(P(11 + k * 9, 0, .02f), alongX ? new Vector3(3.2f, .04f, .22f) : new Vector3(.22f, .04f, 3.2f), new Color(.7f, .66f, .5f));   // 닳은 중앙선
        foreach (int sd in new[] { -1, 1 }) if (DCh(.5)) { var gr = Moss * DR(.8f, 1.1f); gr.A = 1; Deco(P(DR(10, 66), sd * DR(3.5f, 5.5f), .05f), alongX ? new Vector3(DR(3, 9), .1f, DR(.6f, 2)) : new Vector3(DR(.6f, 2), .1f, DR(3, 9)), gr); }   // 갈라진 틈의 풀
        for (int k = 0; k < 40; k++) Clutter(P(DR(6, 70), DR(-5.8f, 5.8f)));
        if (Zone(P(38, 0)) != 0) return;
        switch (kind)
        {
            case 0:   // 바리케이드 교전로: 좌우 엇갈린 장벽을 징검다리처럼 건너며 전진. 끝에는 모래주머니 진지
                for (int k = 0; k < 7; k++) Barrier(P(11 + k * 8.5f, (k % 2 == 0 ? -1 : 1) * R(2.2f, 3.8f)), acr + R(-.15f, .15f));
                Sandbag(P(52, -1.5f), acr); Sandbag(P(58, 3), acr + .3f);
                E(P(54.2f, -1.5f), 6); E(P(60.2f, 3), 6);              // 닻: 진지 뒤 사격병 둘(서로 엇갈린 사선)
                E(P(34, 5.2f), 2);                                      // 몰이: 길가에서 튀어나오는 리퍼
                if (Ch(.5)) E(P(64, 0, 11), 0);                         // 감시
                L(P(66, -4.5f, .5f), 1);                                // 보상은 진지 너머
                Glow(P(56, 0, 5.5f), new Vector3(alongX ? .2f : 10, .15f, alongX ? 10 : .2f), new Color(1, .5f, .2f));
                break;
            case 1:   // 차량 정체: 멈춘 차 사이로 누비는 구간. 버스가 시야를 끊는다
                for (int k = 0; k < 9; k++) Car(P(9 + k * 7 + R(-1, 1), R(-3.6f, 3.6f)), (alongX ? Mathf.Pi / 2 : 0) + R(-.5f, .5f));
                Bus(P(40, R(-2, 2)), (alongX ? Mathf.Pi / 2 : 0) + R(-.9f, .9f));
                E(P(47, -3), 6); E(P(24, 3.5f), 6); if (Ch(.6)) E(P(58, 0), 2);
                E(P(40, 0, 10), 0); E(P(43, 3, 12), 0);                 // 버스 위를 도는 와스프: 엄폐 뒤를 내려다본다
                L(P(41, alongX ? 3.4f : -3.4f, .5f), 1); if (Ch(.4)) L(P(63, 4.5f, .5f), 2);
                break;
            case 2:   // 부서진 도로: 들린 판과 무너진 잔해. 판을 타고 올라 뛰어넘는다
                for (int k = 0; k < 6; k++) Slab(P(10 + k * 10.5f + R(-2, 2), R(-3, 3)), ya + R(-.5f, .5f) + (k % 2) * Mathf.Pi, R(6, 9), R(.22f, .42f));
                Rubble(P(30, R(-3, 3)), 4, 4); Rubble(P(52, R(-3, 3)), 4, 4);
                Add(P(41, 0, 2.2f), new Vector3(alongX ? 1.2f : 13, 1.2f, alongX ? 13 : 1.2f), Rust * .8f, 0);   // 가로지른 배관: 아래로 숙여 지나가거나 위로 넘는다
                E(P(33, 2), 2); E(P(50, -2), 2); E(P(62, 0), 6);
                if (Ch(.5)) E(P(45, 0, 12), 0);
                L(P(52, 4.5f, .5f), 1);
                break;
            case 3:   // 검문소: 높은 벽이 길을 막고 좁은 문 하나. 정면은 센티넬 사선, 옆 골목으로 돌아 뒤를 친다
                Add(P(38, -3.4f, 2.2f), new Vector3(alongX ? 1 : 5.2f, 4.4f, alongX ? 5.2f : 1), Conc * .8f, 0); Add(P(38, 3.9f, 2.2f), new Vector3(alongX ? 1 : 4.2f, 4.4f, alongX ? 4.2f : 1), Conc * .8f, 0);
                Add(P(38, .5f, 3.9f), new Vector3(alongX ? 1 : 3.2f, 1, alongX ? 3.2f : 1), Conc * .7f, 0);
                Glow(P(38, .5f, 3.2f), new Vector3(alongX ? .3f : 2.6f, .2f, alongX ? 2.6f : .3f), new Color(1, .2f, .2f));
                Barrier(P(26, -2), acr); Barrier(P(20, 2.5f), acr); Barrier(P(50, 2), acr); Barrier(P(56, -2.5f), acr); Car(P(30, 3.5f), R(0, 3));
                Add(P(46, 0, .9f), new Vector3(2, 1.8f, 2), Rust, 0); E(P(46, 0, 1.8f), 3);                         // 문 뒤 포대 위의 센티넬
                E(P(52.2f, 2), 6); E(P(42, -4.5f), 6);
                L(P(48, 4.8f, .5f), 2);
                break;
            default:  // 한산한 길: 나중에 꺼진 도로·잔해 언덕·보통 길 중 하나로 정한다
                quietSegs.Add((org, alongX));
                break;
        }
    }

    void Intersection(Vector3 c, int kind)
    {
        if (Zone(c) != 0 || c.Length() < CraterR + 30) return;
        Signpost(c);
        for (int k = 0; k < 12; k++) Clutter(c + new Vector3(DR(-5.5f, 5.5f), 0, DR(-5.5f, 5.5f)));
        if (kind == 0) openSpots.Add(c);
        if (kind == 1)
        {   // 교차로 거점: 뒤집힌 트럭을 가운데 두고 사방 장벽. 네 길 어디서 와도 한 면은 열려 있다
            Bus(c + new Vector3(R(-1, 1), 0, R(-1, 1)), R(0, 3));
            for (int k = 0; k < 4; k++) { float a = k * Mathf.Pi / 2 + .4f; Barrier(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.6f, -a + Mathf.Pi / 2); }
            E(c + new Vector3(3.4f, 0, 2.2f), 6); E(c + new Vector3(-3.4f, 0, -2.2f), 6); E(c + Vector3.Up * 11, 0);
            L(c + new Vector3(2.2f, .5f, -3), 2);
        }
        else if (kind == 2)
        {   // 함몰 교차로: 솟은 판이 둥글게 둘러싼 분지. 가운데 보상, 둘레에 리퍼
            for (int k = 0; k < 5; k++) { float a = k * Mathf.Tau / 5 + R(-.2f, .2f); Slab(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.2f, -a + Mathf.Pi / 2, 5, .4f); }
            E(c + new Vector3(4.5f, 0, -4.5f), 2); E(c + new Vector3(-4.5f, 0, 4.5f), 2);
            L(c + Vector3.Up * .5f, 1);
        }
        else { Glow(c + Vector3.Up * .06f, new Vector3(1.4f, .06f, 1.4f), new Color(.3f, .9f, .8f)); if (Ch(.25)) Car(c + new Vector3(R(-3, 3), 0, R(-3, 3)), R(0, 3)); }
    }

    // ---- 블록 하나(64m 사방): 건물 넷과 십자 골목 ----
    void Block(Vector3 bc, float q, float alley, int kind)
    {
        float off = alley / 2 + q / 2;   // 블록 중심에서 건물 중심까지
        var quad = new[] { new Vector3(-off, 0, -off), new Vector3(off, 0, -off), new Vector3(-off, 0, off), new Vector3(off, 0, off) };
        int special = rng.Next(4);       // 틀마다 특별 취급하는 칸
        for (int k = 0; k < 4; k++)
        {
            var c = bc + quad[k]; var col = new Color(.46f, .45f, .41f) * R(.8f, 1.15f); col.A = 1;
            float h = R(12, 32); bool isSpecial = k == special;
            if (kind == 1 && (isSpecial || k == (special + 3) % 4)) { Piloti(c, q, h, col, isSpecial); continue; }
            if (kind == 2 && isSpecial) { Collapsed(c, q, col, quad[k]); continue; }
            if (kind == 2 && k == (special ^ 1)) h = R(7, 9);                 // 무너진 칸 옆의 낮은 지붕: 잔해 경사로 올라간다
            if (kind == 3 && (k == special || k == (special ^ 1))) { Parking(c, q, k == special); continue; }
            if (kind == 4) { float w4 = q - 5; var c4 = bc + quad[k] + new Vector3(Mathf.Sign(quad[k].X), 0, Mathf.Sign(quad[k].Z)) * 2.5f; Solid(c4, w4, w4, h, col, false); continue; }
            if (kind == 0 && isSpecial) h = R(6.5f, 8.5f);                    // 낮은 건물 하나: 지붕이 감시 자리이자 지름길
            Solid(c, q, q, h, col, h < 9.5f);
            if (h < 20 && Ch(.6)) RoofRamp(c, q, h, quad[k]);
        }
        // 십자 골목: 쓰레기통이 좌우로 엇갈리고, 벽에는 발판
        for (int arm = 0; arm < 4; arm++)
        {
            var d = new[] { Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward }[arm]; var side = d.Cross(Vector3.Up); float ya = Mathf.Atan2(d.X, d.Z);
            bool open = (kind == 3 || kind == 1) ;   // 주차장·필로티 블록은 골목이 트여 있어 벽 소품을 줄인다
            for (int m = 0; m < 3; m++)
            {
                var p = bc + d * (7 + m * 9 + R(-1, 1)) + side * ((m + arm) % 2 == 0 ? -1.9f : 1.9f);
                if (kind == 4) p += side * ((m + arm) % 2 == 0 ? -3 : 3);
                if (Ch(open ? .35 : .8)) { if (Ch(.6)) Dumpster(p, ya + Mathf.Pi / 2); else Crates(p, Ch(.4)); }
            }
            for (int m = 0; m < 14; m++) Clutter(bc + d * DR(4, 30) + side * DR(-2.6f, 2.6f));
            if (!open && kind != 4 && Ch(.6)) Ledge(bc + d * R(10, 24) + side * (Ch(.5) ? 2.3f : -2.3f) + Vector3.Up * 4.4f, ya + Mathf.Pi / 2, Ch(.35) ? 1 : 0);
        }
        switch (kind)
        {
            case 0:   // 주거 블록: 골목 한 팔에 철문(좁은 틈) → 틈 뒤에 사격병, 반대 팔에서 리퍼가 돌아 나온다
            {
                var d = new[] { Vector3.Right, Vector3.Back }[rng.Next(2)] * (Ch(.5) ? 1 : -1); var side = d.Cross(Vector3.Up);
                Add(bc + d * 16 + side * 1.1f + Vector3.Up * 1.6f, new Vector3(Mathf.Abs(side.X) * 3.8f + Mathf.Abs(d.X) * .4f, 3.2f, Mathf.Abs(side.Z) * 3.8f + Mathf.Abs(d.Z) * .4f), Rust * .7f, 0);
                E(bc + d * 19 + side * 1.2f, 6); E(bc - d * 14, 2);
                L(bc + d * 27 + side * 1.8f + Vector3.Up * .5f, 1); if (Ch(.5)) L(bc + Vector3.Up * .5f, 1);
                Crates(bc + new Vector3(1.4f, 0, -1.2f), true);
                break;
            }
            case 4:   // 안뜰: 넓은 십자 마당. 화단(낮은 엄폐) 고리와 가운데 조형물(높은 엄폐). 사격병 셋이 서로를 엄호한다
            {
                Add(bc + Vector3.Up * 2, new Vector3(2.4f, 4, 2.4f), Conc * .7f, 0);
                for (int k = 0; k < 6; k++) { float a = k * Mathf.Tau / 6; var p = bc + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 6.5f; Add(p + Vector3.Up * .55f, new Vector3(3, 1.1f, 1), new Color(.3f, .4f, .28f), 0, Yaw(-a + Mathf.Pi / 2)); }
                for (int k = 0; k < 3; k++) { float a = k * Mathf.Tau / 3 + .5f; E(bc + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 5.2f, 6); }
                E(bc + new Vector3(0, 12, 0), 0); if (Ch(.5)) E(bc + new Vector3(18, 0, 0), 2);
                L(bc + new Vector3(1.9f, .5f, 0), 2); L(bc + new Vector3(-1.9f, .5f, 0), 1);
                break;
            }
            default: if (Ch(.3)) E(bc + new Vector3(R(-2, 2), 0, R(-20, 20)), 2); break;
        }
    }
    void Solid(Vector3 c, float w, float d, float h, Color col, bool roofPlay)
    {
        Add(c + Vector3.Up * h / 2, new Vector3(w, h, d), col, 0);
        Add(c + new Vector3(R(-w / 3, w / 3), h + 1, R(-d / 3, d / 3)), new Vector3(R(4, w * .4f), 2, .6f), col * .8f, 0);
        if (!roofPlay) { if (Ch(.2)) L(c + new Vector3(R(-w / 3, w / 3), h + .5f, R(-d / 3, d / 3)), 1); return; }
        // 낮은 지붕: 난간(낮은 엄폐)과 실외기. 올라오면 아래 골목을 내려다보는 자리가 된다
        foreach (int s in new[] { -1, 1 }) { Add(c + new Vector3(s * (w / 2 - .4f), h + .55f, 0), new Vector3(.6f, 1.1f, d * .7f), col * .9f, 0); Add(c + new Vector3(0, h + .55f, s * (d / 2 - .4f)), new Vector3(w * .7f, 1.1f, .6f), col * .9f, 0); }
        Add(c + new Vector3(R(-6, 6), h + .7f, R(-6, 6)), new Vector3(2.4f, 1.4f, 1.6f), Conc * .6f, 0);
        for (int k = 0; k < 8; k++) Clutter(c + new Vector3(DR(-w / 2 + 1.5f, w / 2 - 1.5f), h, DR(-d / 2 + 1.5f, d / 2 - 1.5f)));
        E(c + new Vector3(R(-8, 8), h, R(-8, 8)), 6); L(c + new Vector3(R(-9, 9), h + .5f, R(-9, 9)), 2);
    }
    void Piloti(Vector3 c, float q, float h, Color col, bool guarded)
    {   // 필로티: 1층이 뚫린 건물. 기둥과 낮은 벽 사이로 큰길과 골목을 잇는 지름길이자 실내 교전 공간
        float clear = 4.2f; Add(c + Vector3.Up * (clear + (h - clear) / 2), new Vector3(q, h - clear, q), col, 0);
        foreach (int sx in new[] { -1, 0, 1 }) foreach (int sz in new[] { -1, 0, 1 }) { if (sx == 0 && sz == 0) continue; Add(c + new Vector3(sx * (q / 2 - 1.2f), clear / 2, sz * (q / 2 - 1.2f)), new Vector3(1.6f, clear, 1.6f), col * .75f, 0); }
        Add(c + new Vector3(0, clear / 2, 0), new Vector3(5, clear, 5), col * .7f, 0);                         // 계단실(높은 엄폐)
        for (int k = 0; k < 4; k++) { float a = k * Mathf.Pi / 2 + Mathf.Pi / 4; var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 7.5f; Add(p + Vector3.Up * .55f, new Vector3(4.5f, 1.1f, .5f), Conc * .8f, 0, Yaw(-a + Mathf.Pi / 2)); }
        Glow(c + new Vector3(0, clear - .2f, 5), new Vector3(8, .15f, .4f), new Color(.7f, .9f, 1));
        if (guarded) { E(c + new Vector3(6.2f, 0, 4.4f), 6); E(c + new Vector3(-6.2f, 0, -4.4f), 6); E(c + new Vector3(-9, 0, 9), 2); L(c + new Vector3(3.4f, .5f, 0), 2); }
        else { L(c + new Vector3(-3.4f, .5f, 0), 1); if (Ch(.5)) E(c + new Vector3(8, 0, -8), 2); }
    }
    void Collapsed(Vector3 c, float q, Color col, Vector3 quadDir)
    {   // 무너진 건물: 잔해 더미 + 옆 건물의 낮은 지붕으로 이어지는 경사 판
        Rubble(c, 9, q * .32f);
        Add(c + new Vector3(0, 3, 0), new Vector3(q * .5f, 6, q * .4f), col * .8f, 0, new Basis(Vector3.Right, .3f) * new Basis(Vector3.Up, R(0, 3)));
        var toward = new Vector3(-Mathf.Sign(quadDir.X), 0, 0);      // special ^ 1 = 가로로 이웃한 칸
        Add(c + toward * (q * .28f) + Vector3.Up * 3.6f, new Vector3(q * .62f, .6f, 5), Asph * 1.2f, 0, new Basis(Vector3.Forward, -toward.X * .44f));
        E(c + new Vector3(R(-5, 5), 12, R(-5, 5)), 0); E(c + new Vector3(R(-5, 5), 14, R(-5, 5)), 0); E(c + new Vector3(4, 0, -9), 2);
        L(c + new Vector3(R(-6, 6), .5f, R(6, 10)), 1);
    }
    void Parking(Vector3 c, float q, bool kiosk)
    {   // 주차장: 차 줄 사이가 사선. 요금소 위 센티넬이 훑고, 차 뒤로 옮겨 다니며 접근한다
        for (int r = 0; r < 3; r++) for (int k = 0; k < 4; k++) if (Ch(.7)) Car(c + new Vector3(-9 + r * 9, 0, -10 + k * 6.5f + R(-.6f, .6f)), R(-.12f, .12f));
        if (kiosk) { Add(c + new Vector3(0, 1.5f, 12.5f), new Vector3(3, 3, 3), Conc * .7f, 0); E(c + new Vector3(0, 3, 12.5f), 3); E(c + new Vector3(4.5f, 0, -3), 6); L(c + new Vector3(-9, .5f, -12.5f), 2); }
        else { E(c + new Vector3(-4.5f, 0, 3.2f), 6); E(c + new Vector3(9, 0, -6), 2); L(c + new Vector3(9, .5f, 11), 1); }
    }

    // ===== 땅 높낮이: 꺼진 도로(구덩이+경사로), 걸어 오르는 잔해 언덕, 낮은 지붕으로 걸친 무너진 바닥판 =====
    readonly List<Rect2> pits = new(); readonly List<(Vector3 org, bool alongX)> quietSegs = new();
    readonly List<(Vector3 top, Vector3 bot, float w)> roofRamps = new(); readonly List<Vector3> openSpots = new();
    public int PitCount, HillCount, RoofRampCount; Vector3? dbgLedge; public List<(Vector3 p, Vector3 dir)> Dbg = new();   // 시험 봇용: 구덩이·지붕판·언덕 앞 자리
    static IEnumerable<Rect2> Cut(Rect2 a, Rect2 b)
    {
        if (!a.Intersects(b)) { yield return a; yield break; }
        var c = a.Intersection(b);
        if (c.Position.X > a.Position.X) yield return new Rect2(a.Position.X, a.Position.Y, c.Position.X - a.Position.X, a.Size.Y);
        if (c.End.X < a.End.X) yield return new Rect2(c.End.X, a.Position.Y, a.End.X - c.End.X, a.Size.Y);
        if (c.Position.Y > a.Position.Y) yield return new Rect2(c.Position.X, a.Position.Y, c.Size.X, c.Position.Y - a.Position.Y);
        if (c.End.Y < a.End.Y) yield return new Rect2(c.Position.X, c.End.Y, c.Size.X, a.End.Y - c.End.Y);
    }
    // 위 끝(top)과 아래 끝(bot)을 잇는 기울어진 판. 윗면이 두 점을 지나고, 아래 끝은 땅속으로 조금 묻힌다
    void Ramp(Vector3 top, Vector3 bot, float width, Color col)
    {
        var d = top - bot; float len = d.Length(); var dir = d / len; var b = Basis.LookingAt(dir, Vector3.Up);
        Add((top + bot) / 2 - dir * .25f - b.Y * .3f, new Vector3(width, .6f, len + .5f), col, 0, b);
    }
    void FinishTerrain(Func<Vector3, float, bool> nearSpawn)
    {
        for (int i = quietSegs.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (quietSegs[i], quietSegs[j]) = (quietSegs[j], quietSegs[i]); }
        int nPit = rng.Next(20, 31), nHill = rng.Next(55, 76);
        PitCount = HillCount = RoofRampCount = 0;
        foreach (var (org, alongX) in quietSegs)
        {
            Vector3 P(float s, float t, float y = 0) => org + (alongX ? new Vector3(s, y, t) : new Vector3(t, y, s));
            var along = alongX ? Vector3.Right : Vector3.Back;
            bool ns = nearSpawn(P(38, 0), 50);
            if (!ns && PitCount < nPit) { Pit(org, alongX); PitCount++; continue; }
            if (!ns && HillCount < nHill)
            {
                Hill(P(R(18, 24), R(-1, 1)), along, R(2.6f, 4.4f)); HillCount++;
                if (HillCount < nHill && Ch(.8)) { Hill(P(R(50, 56), R(-1, 1)), along, R(2.6f, 4.4f)); HillCount++; }
                if (Ch(.5)) Barrier(P(38, R(-3, 3)), (alongX ? Mathf.Pi / 2 : 0) + R(-.4f, .4f));
                continue;
            }
            float ya = alongX ? 0 : Mathf.Pi / 2, acr = alongX ? Mathf.Pi / 2 : 0;   // 보통 한산한 길: 엄폐물 몇 개와 가로등
            Car(P(R(14, 30), R(-3.5f, 3.5f)), R(0, 3)); Barrier(P(R(36, 46), R(-3, 3)), acr + R(-.4f, .4f)); Dumpster(P(R(52, 64), alongX ? -5 : 5), ya);
            Glow(P(38, 5.6f, 5), new Vector3(.25f, .25f, .25f), new Color(1, .9f, .6f)); Add(P(38, 5.6f, 2.5f), new Vector3(.2f, 5, .2f), Asph, 0);
            if (Ch(.3)) L(P(R(20, 60), R(-4, 4), .5f), 1);
        }
        foreach (var c in openSpots) { if (HillCount >= nHill) break; if (nearSpawn(c, 30)) continue; Hill(c + new Vector3(R(-1, 1), 0, R(-1, 1)), Ch(.5) ? Vector3.Right : Vector3.Back, R(2.2f, 3.4f), true); HillCount++; }
        // 구덩이 위에 떠 버린 바닥 꾸밈은 지운다
        boxes.RemoveAll(b => b.Grp == DecoGrp && b.X.Origin.Y > -1 && b.X.Origin.Y < 1.5f && InPit(b.X.Origin, 0));
        foreach (var (top, bot, w) in roofRamps)
        {
            if (InPit(top, 3) || InPit(bot, 3) || InPit((top + bot) / 2, 3)) continue;
            {   // 경사판 위로 머리가 걸리지 않게 그 자리의 발코니·실외기·복도 난간을 치운다
                var side0 = (top - bot).Cross(Vector3.Up).Normalized() * (w / 2 + .4f);
                var lo = top.Min(bot).Min(top + side0).Min(top - side0).Min(bot + side0).Min(bot - side0); var hi = top.Max(bot).Max(top + side0).Max(top - side0).Max(bot + side0).Max(bot - side0) + Vector3.Up * 2.4f;
                var ra = new Aabb(lo, hi - lo);
                boxes.RemoveAll(b => b.Grp == 0 && b.X.Basis == Basis.Identity && b.S.Y <= .8f && b.X.Origin.Y > 1 && new Aabb(b.X.Origin - b.S / 2, b.S).Intersects(ra));
            }
            Ramp(top, bot, w, Conc * R(.75f, .95f)); RoofRampCount++; if (RoofRampCount <= 4) { var hd = top - bot; hd.Y = 0; Dbg.Add((bot - hd.Normalized() * 1.5f + Vector3.Up, hd.Normalized())); }
            var dir = (top - bot).Normalized(); var side = dir.Cross(Vector3.Up).Normalized();
            var flat = top - bot; flat.Y = 0; flat = flat.Normalized();   // 위 끝 난간: 곧장 떨어지지 않고 옆 지붕으로 내려선다
            Add(top + flat * .25f + Vector3.Up * .5f, new Vector3(w, 1.2f, .4f), new Color(.3f, .22f, .18f), 0, Basis.LookingAt(flat, Vector3.Up));
            for (int k = 0; k < 3; k++) Deco(bot + (top - bot) * DR(.2f, .9f) + side * (w / 2) * (DCh(.5) ? 1 : -1) + Vector3.Up * .35f, new Vector3(.08f, .08f, DR(.8f, 1.8f)), new Color(.3f, .22f, .18f), Basis.LookingAt(dir.Rotated(Vector3.Up, DR(-.8f, .8f)), Vector3.Up));   // 삐져나온 철근
        }
        Dbg.Add((dbgLedge ?? Vector3.Zero, Vector3.Right));   // 마지막: 복도 난간 위 3m
        GD.Print($"[city] pits={PitCount} hills={HillCount} roofRamps={RoofRampCount}/{roofRamps.Count}");
    }
    bool InPit(Vector3 p, float grow) { var q = new Vector2(p.X, p.Z); foreach (var r in pits) if (r.Grow(grow).HasPoint(q)) return true; return false; }

    // 꺼진 도로: 길 가운데가 4~5m 내려앉았다. 양 끝 경사로로 오르내리고, 바닥은 위에서 안 보이는 숨는 길
    void Pit(Vector3 org, bool alongX)
    {
        Vector3 P(float s, float t, float y = 0) => org + (alongX ? new Vector3(s, y, t) : new Vector3(t, y, s));
        float D = R(4, 5), s0 = 14, s1 = 62, hw = 5, run = 13;
        var a = P(s0, -hw); var b = P(s1, hw); if (pits.Count == 0) Dbg.Add((P(6, 0, 1), alongX ? Vector3.Right : Vector3.Back));
        pits.Add(new Rect2(Mathf.Min(a.X, b.X), Mathf.Min(a.Z, b.Z), Mathf.Abs(b.X - a.X), Mathf.Abs(b.Z - a.Z)));
        Add(P(38, 0, -D - 1), alongX ? new Vector3(s1 - s0, 2, hw * 2) : new Vector3(hw * 2, 2, s1 - s0), Asph * .85f, 0);
        Ramp(P(s0, 0), P(s0 + run, 0, -D), hw * 2, Asph * R(.95f, 1.15f));
        Ramp(P(s1, 0), P(s1 - run, 0, -D), hw * 2, Asph * R(.95f, 1.15f));
        foreach (int sd in new[] { -1, 1 }) for (int k = 0; k < 4; k++)   // 무너진 벽면의 균열·흙
        { var gr = new Color(.3f, .28f, .25f) * DR(.85f, 1.1f); gr.A = 1; Deco(P(DR(s0 + 3, s1 - 3), sd * (hw - .05f), -DR(.8f, D - .8f)), alongX ? new Vector3(DR(2, 6), DR(.5f, 1.5f), .1f) : new Vector3(.1f, DR(.5f, 1.5f), DR(2, 6)), gr); }
        for (int k = 0; k < 6; k++) Clutter(P(DR(s0 + run, s1 - run), DR(-hw + .6f, hw - .6f), -D));
        Car(P(R(29, 35), R(-2.5f, 2.5f), -D), (alongX ? Mathf.Pi / 2 : 0) + R(-.4f, .4f));
        if (Ch(.6)) Crates(P(R(40, 46), R(-3, 3), -D), Ch(.4));
        if (Ch(.5)) E(P(R(36, 44), R(-3, 3), -D), Ch(.5) ? 6 : 2);
        if (Ch(.6)) L(P(R(30, 46), R(-4, 4), -D + .5f), Ch(.3) ? 2 : 1);
        Glow(P(38, hw - .2f, -D + 3), alongX ? new Vector3(16, .12f, .12f) : new Vector3(.12f, .12f, 16), new Color(1, .55f, .2f), .6f);
    }

    // 잔해 언덕: 가운데 단단한 더미에 사방 경사판. 그대로 걸어 올라가 길을 내려다본다
    void Hill(Vector3 c, Vector3 along, float H, bool round = false)
    {
        var across = along.Cross(Vector3.Up).Normalized(); if (HillCount == 0) Dbg.Add((c - along * (H * 2.5f + 8) + Vector3.Up, along));
        float coreA = R(3.5f, 5), coreC = round ? coreA : R(2.6f, 3.4f), runA = H * R(1.6f, 2.2f), runC = round ? runA : H * R(.75f, .95f);
        var col = new Color(.36f, .35f, .33f) * R(.85f, 1.1f); col.A = 1;
        Add(c + Vector3.Up * (H / 2), new Vector3(coreC, H, coreA), col, 0, Basis.LookingAt(along, Vector3.Up));
        foreach (int sg in new[] { -1, 1 })
        {
            Ramp(c + along * sg * coreA / 2 + Vector3.Up * H, c + along * sg * (coreA / 2 + runA), coreC + .5f, col * R(.9f, 1.1f));
            Ramp(c + across * sg * coreC / 2 + Vector3.Up * H, c + across * sg * (coreC / 2 + runC), coreA + .5f, col * R(.9f, 1.1f));
        }
        foreach (int sa in new[] { -1, 1 }) foreach (int sc in new[] { -1, 1 })   // 모서리 틈을 메우는 돌무더기(꾸밈)
        { var rc = col * DR(.85f, 1.05f); rc.A = 1; Deco(c + along * sa * (coreA / 2 + runA * .3f) + across * sc * (coreC / 2 + runC * .3f) + Vector3.Up * H * .3f, new Vector3(runC * .7f, H * .6f, runA * .6f), rc, Basis.LookingAt(along, Vector3.Up) * Basis.FromEuler(new Vector3(DR(-.3f, .3f), DR(-.5f, .5f), DR(-.3f, .3f)))); }
        for (int k = 0; k < 4; k++) Clutter(c + along * DR(-coreA / 2, coreA / 2) + across * DR(-coreC / 2, coreC / 2) + Vector3.Up * H);
        if (Ch(.25)) L(c + Vector3.Up * (H + .5f), 1);
    }

    // 무너진 바닥판: 낮은 건물 벽에 비스듬히 기대어 지붕까지 걸어 오르는 길
    void RoofRamp(Vector3 c, float q, float h, Vector3 quadDir)
    {
        bool fx = Ch(.5); var n = fx ? new Vector3(Mathf.Sign(quadDir.X), 0, 0) : new Vector3(0, 0, Mathf.Sign(quadDir.Z));
        var run = fx ? new Vector3(0, 0, Ch(.5) ? 1 : -1) : new Vector3(Ch(.5) ? 1 : -1, 0, 0);
        float len = Mathf.Clamp(h * 1.8f, 9, q - 2);
        var top = c + n * (q / 2 + 1.9f) + run * (q / 2 - 1) + Vector3.Up * (h + .05f);
        roofRamps.Add((top, top - run * len - Vector3.Up * (h + .05f), 3.6f));
    }

    // 바닥 잡동사니(충돌 없음): 쓰레기봉투, 종이, 콘크리트 조각, 타이어, 패인 자국, 기름 자국, 쓰러진 표지 기둥, 잡초
    static readonly Color[] TrashCol = { new(.12f, .14f, .12f), new(.2f, .22f, .18f), new(.1f, .1f, .12f) };
    void Clutter(Vector3 p)
    {
        var yaw = Yaw(DR(0, 6.28f));
        switch (drng.Next(8))
        {
            case 0: Deco(p + Vector3.Up * .22f, new Vector3(DR(.6f, .9f), .44f, DR(.5f, .7f)), TrashCol[drng.Next(3)], yaw); break;
            case 1: { var c = new Color(.75f, .72f, .64f) * DR(.8f, 1.05f); c.A = 1; Deco(p + Vector3.Up * .02f, new Vector3(DR(.25f, .5f), .02f, DR(.3f, .45f)), c, yaw); break; }
            case 2: { float k = DR(.3f, .9f); var c = new Color(.4f, .39f, .36f) * DR(.8f, 1.1f); c.A = 1; Deco(p + Vector3.Up * k * .35f, new Vector3(k, k * .7f, k * DR(.8f, 1.3f)), c, Basis.FromEuler(new Vector3(DR(-.4f, .4f), DR(0, 6), DR(-.4f, .4f)))); break; }
            case 3: Deco(p + Vector3.Up * .14f, new Vector3(.62f, .26f, .62f), new Color(.07f, .07f, .08f), Basis.FromEuler(new Vector3(DR(-.2f, .2f), DR(0, 6), DR(-.2f, .2f)))); break;
            case 4: Deco(p + Vector3.Up * .015f, new Vector3(DR(1, 2.2f), .02f, DR(.8f, 1.6f)), new Color(.12f, .12f, .13f), yaw); break;
            case 5: Deco(p + Vector3.Up * .012f, new Vector3(DR(.8f, 1.8f), .015f, DR(.8f, 1.8f)), new Color(.08f, .08f, .1f), yaw); break;
            case 6: Deco(p + Vector3.Up * .08f, new Vector3(.12f, .12f, DR(2, 3.5f)), new Color(.25f, .25f, .27f), yaw); break;
            default: { var c = Moss * DR(.8f, 1.2f); c.A = 1; for (int k = 0; k < 3; k++) Deco(p + new Vector3(DR(-.4f, .4f), .15f, DR(-.4f, .4f)), new Vector3(.12f, DR(.2f, .45f), .12f), c, Basis.FromEuler(new Vector3(DR(-.4f, .4f), 0, DR(-.4f, .4f)))); break; }
        }
    }

    // 탈출 캡슐 둘레의 방어 진지: 낮은 장벽 고리와 높은 콘크리트 블록이 엇갈린다. 가운데 5m는 비운다
    void ExitCover(Vector3 p)
    {
        int n = 10; float off = R(0, 1);
        for (int k = 0; k < n; k++)
        {
            float a = (k + off) * Mathf.Tau / n, r = k % 2 == 0 ? R(6, 7.5f) : R(8.5f, 10.5f); var q = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r; float yaw = -a + Mathf.Pi / 2 + R(-.25f, .25f);
            if (k % 3 == 2) { Add(q + Vector3.Up * 1.25f, new Vector3(2.6f, 2.5f, 1.2f), Conc * R(.7f, .85f), 0, Yaw(yaw)); Covers.Add((q, yaw)); }   // 높은 엄폐
            else Barrier(q, yaw, R(3.2f, 4.4f));
        }
        for (int k = 0; k < 4; k++) { float a = k * Mathf.Pi / 2 + R(-.3f, .3f) + .4f; Crates(p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(11.5f, 12.5f), Ch(.5)); }
    }
    void Rubble(Vector3 c, int n, float spread)
    {
        for (int k = 0; k < n; k++)
        {
            var s = new Vector3(R(1.5f, 6), R(1, 3.5f), R(1.5f, 6));
            Add(c + new Vector3(R(-spread, spread), s.Y * .35f, R(-spread, spread)), s, new Color(.33f, .32f, .3f), 0, Basis.FromEuler(new Vector3(R(-.3f, .3f), R(0, 3.1f), R(-.3f, .3f))));
        }
    }

    // 색 보정: 채도를 낮추고 바랜 느낌으로 밝힌 뒤 구역마다 색조를 준다 (외곽=모래빛, 타워=푸른 회색, 옥상가=청록, 수로=올리브, 분화구=그을음)
    static readonly Vector3[] Tint = { new(1.08f, 1.03f, .93f), new(.9f, .98f, 1.08f), new(.93f, 1.05f, 1.04f), new(.9f, .95f, .76f), new(.74f, .62f, .6f) };
    static Color Grade(Color c, Vector3 at, Vector3 size)
    {
        float lum = c.R * .3f + c.G * .59f + c.B * .11f; var t = size.X > 300 || size.Z > 300 ? Vector3.One : Tint[Theme(at)];
        return new Color(Mathf.Min(1, Mathf.Lerp(c.R, lum, .3f) * 1.12f * t.X), Mathf.Min(1, Mathf.Lerp(c.G, lum, .3f) * 1.12f * t.Y), Mathf.Min(1, Mathf.Lerp(c.B, lum, .3f) * 1.12f * t.Z));
    }
    void Emit(Node3D root)
    {
        var mesh = new BoxMesh { Size = Vector3.One };
        var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .9f };
        var bodies = new Dictionary<int, StaticBody3D>();
        for (int g = 0; g < 4; g++)
        {
            var list = boxes.FindAll(b => b.Grp == g);
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh }; mm.InstanceCount = list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                mm.SetInstanceTransform(i, new Transform3D(b.X.Basis * Basis.FromScale(b.S), b.X.Origin)); mm.SetInstanceColor(i, Grade(b.C, b.X.Origin, b.S));
                int key = Mathf.FloorToInt(b.X.Origin.X / 120) * 100 + Mathf.FloorToInt(b.X.Origin.Z / 120);
                if (!bodies.TryGetValue(key, out var body)) { body = new StaticBody3D { CollisionLayer = T.LWorld, CollisionMask = 0 }; root.AddChild(body); bodies[key] = body; }
                body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = b.S }, Transform = b.X });
            }
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat });
        }
        // 꾸밈은 120m 조각으로 나눠 340m 밖에서는 그리지 않는다
        var chunks = new Dictionary<int, List<BoxI>>();
        foreach (var b in boxes) if (b.Grp == DecoGrp) { int key = (Mathf.FloorToInt(b.X.Origin.X / 120) + 50) * 1000 + Mathf.FloorToInt(b.X.Origin.Z / 120) + 50; if (!chunks.TryGetValue(key, out var l)) chunks[key] = l = new(); l.Add(b); }
        foreach (var l in chunks.Values)
        {
            var ctr = Vector3.Zero; foreach (var b in l) ctr += b.X.Origin; ctr /= l.Count;
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh }; mm.InstanceCount = l.Count;
            for (int i = 0; i < l.Count; i++) { var b = l[i]; mm.SetInstanceTransform(i, new Transform3D(b.X.Basis * Basis.FromScale(b.S), b.X.Origin - ctr)); mm.SetInstanceColor(i, Grade(b.C, b.X.Origin, b.S)); }
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, Position = ctr, VisibilityRangeEnd = 340, VisibilityRangeEndMargin = 20 });
        }
        foreach (var gl in glow)
        {
            var mi = new MeshInstance3D { Mesh = mesh, Position = gl.p, Scale = gl.s, MaterialOverride = M.Mat(gl.c, true, gl.a), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            root.AddChild(mi);
        }
        GD.Print($"[city] boxes={boxes.Count} deco={boxes.FindAll(b => b.Grp == DecoGrp).Count}"); boxes.Clear();
    }

    public static void Sky(Node3D root)
    {
        // 바랜 하늘과 옅은 안개: 무너진 도시에 풀이 덮인, 밝고 쓸쓸한 낮
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color(.6f, .66f, .7f), SkyHorizonColor = new Color(.9f, .88f, .8f), GroundHorizonColor = new Color(.82f, .8f, .72f), GroundBottomColor = new Color(.4f, .4f, .38f), SunAngleMax = 40, SunCurve = .08f } },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = .75f,
            FogEnabled = true, FogDensity = .0012f, FogLightColor = new Color(.86f, .85f, .78f), FogSkyAffect = .4f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 1.5f, TonemapExposure = .95f,
            GlowEnabled = true, GlowIntensity = .7f, GlowBloom = .06f, GlowHdrThreshold = .92f,
            SsaoEnabled = true, SsaoRadius = 1.6f, SsaoIntensity = 1.6f,
            AdjustmentEnabled = true, AdjustmentSaturation = .9f, AdjustmentContrast = 1.12f,
        };
        root.AddChild(new WorldEnvironment { Environment = env });
        var sun = new DirectionalLight3D { ShadowEnabled = true, LightEnergy = 1.05f, LightColor = new Color(1, .96f, .88f), DirectionalShadowMaxDistance = 220 };
        root.AddChild(sun); sun.RotationDegrees = new Vector3(-48, 35, 0);
    }
}
