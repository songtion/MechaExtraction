using Godot;
using System;
using System.Collections.Generic;

// 맵툴로 만든 맵(maps/*.tscn)을 읽어 도시를 짓는다.
// 맵 파일에는 '무엇이 어디에 있는가'만 들어 있다: 회색 상자(건물·벽·엄폐물), 소품, 그리고 배치 표식
// (출현 구역, 고정 적, 증원 지점, 상자, 출격 지점, 탈출구, 구역). 적 능력치와 전리품 표는 Data.cs·Enemy.cs에 그대로 있다.
// 같은 시드면 모든 참가자가 같은 배치를 본다(출현 구역과 상자는 시드로 뽑는다).
public partial class City
{
    public static List<Vector3> Reinforce = new();   // 추적대가 들어오는 자리(없으면 예전처럼 표적 둘레에서 고른다)
    public float[] ExitClose;                        // 탈출구별 마감(분). 0이면 8·14·19분을 돌려 쓴다
    public static readonly string[] ClassNames = { "소형 지상", "소형 비행", "대형 지상", "대형 비행", "보스" };
    // 출현 구역의 크기 등급 → 그 등급에서 뽑히는 기종(트루퍼가 리퍼보다 두 배 자주 나온다). 센티넬(포탑)과 용병기는 고정 적으로만 놓는다
    public static readonly int[][] ClassTypes = { new[] { 6, 6, 2 }, new[] { 0 }, new[] { 4 }, new[] { 1 }, new[] { 5 } };
    public static readonly float[] FlyUp = { 8, 14, 0, 0, 0, 0, 0, 0 };   // 비행 기종이 표식 위로 뜨는 높이
    readonly List<(Transform3D inv, Vector3 half)> solids = new();

    public static Transform3D Xf(Node3D n, Node top) { var x = n.Transform; for (var p = n.GetParent(); p != null && p != top; p = p.GetParent()) if (p is Node3D q) x = q.Transform * x; return x; }
    public static void Walk(Node n, List<MapMarker> into) { foreach (var c in n.GetChildren()) { if (c is MapMarker m) into.Add(m); else Walk(c, into); } }
    static int Hash(params float[] v) { unchecked { int h = 17; foreach (var f in v) h = h * 486187739 + Mathf.RoundToInt(f * 10); return h; } }   // 실행할 때마다 같은 값(System.HashCode는 매번 달라서 못 쓴다)
    public bool Inside(Vector3 p) { foreach (var (inv, half) in solids) { var q = inv * p; if (Mathf.Abs(q.X) < half.X && Mathf.Abs(q.Y) < half.Y && Mathf.Abs(q.Z) < half.Z) return true; } return false; }

    public void BuildMap(Node3D root, string path, int seed)
    {
        var map = (ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null)?.Instantiate() as MapRoot;
        if (map == null) { GD.PrintErr($"[map] 맵 파일을 열 수 없다: {path} → 기본 도시로 출격"); Main.MapPath = ""; Build(root, seed); return; }
        Collect(map, seed, 0); map.Free(); Emit(root);
        GD.Print($"[map] {MapName} half={Half} enemies={Enemies.Count} loot={Loot.Count} spawns={Spawns.Length} exits={Exits.Length} reinforce={Reinforce.Count} covers={Covers.Count}");
    }

    // 에디터 미리보기: 자동 외벽과 소품만 담은 상자 묶음(회색 상자 본체는 표식이 직접 그린다)
    public MultiMesh Preview(MapRoot map)
    {
        Collect(map, 1, 1);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new BoxMesh { Size = Vector3.One } }; mm.InstanceCount = boxes.Count;
        for (int i = 0; i < boxes.Count; i++) { var b = boxes[i]; mm.SetInstanceTransform(i, new Transform3D(b.X.Basis * Basis.FromScale(b.S), b.X.Origin)); mm.SetInstanceColor(i, Grade(b.C, b.X.Origin, b.S)); }
        boxes.Clear(); return mm;
    }
    public static Color GradeAt(Color c, Vector3 at, Vector3 size) => Grade(c, at, size);

    // mode 0 = 게임, 1 = 에디터 미리보기(상자 본체와 경계벽은 뺀다), 2 = 점검용(지형은 충돌 판정만, 배치만 뽑는다)
    public void Collect(MapRoot map, int seed, int mode)
    {
        Covers.Clear(); Reinforce.Clear(); Loot.Clear(); Enemies.Clear(); boxes.Clear(); glow.Clear(); solids.Clear(); CZones.Clear();
        IsCustom = true; MapName = map.맵이름; Half = Mathf.Max(60, map.맵크기 / 2);
        var all = new List<MapMarker>(); Walk(map, all);

        // 구역: 0번은 어느 구역 표식에도 들지 않는 나머지 땅
        var zn = new List<string> { map.맵이름 }; var zh = new List<string> { map.기본구역안내 }; var zl = new List<string> { "고철·잡동사니" }; var zd = new List<int> { map.기본위험도 }; var zt = new List<int> { 0 };
        foreach (var n in all) if (n is MapZone z)
            {
                var x = Xf(z, map); var sc = x.Basis.Scale; var sz = new Vector2(z.크기.X * Mathf.Abs(sc.X), z.크기.Y * Mathf.Abs(sc.Z));
                CZones.Add(new Rect2(x.Origin.X - sz.X / 2, x.Origin.Z - sz.Y / 2, sz.X, sz.Y));
                zn.Add(z.이름); zh.Add(z.안내); zl.Add(z.전리품설명); zd.Add(z.위험도); zt.Add((int)z.성격);
            }
        ZoneNames = zn.ToArray(); ZoneHints = zh.ToArray(); ZoneLoot = zl.ToArray(); ZoneDanger = zd.ToArray(); ZoneTheme = zt.ToArray();

        rng = new Random(seed); drng = new Random(seed + 77);
        if (mode != 2)
        {
            float H = Half; inFacade = true;
            if (map.바닥자동) Add(new Vector3(0, -8, 0), new Vector3(H * 2 + 40, 16, H * 2 + 40), new Color(.25f, .25f, .26f), 0);
            if (map.경계벽자동 && mode == 0)
                foreach (var (c, s) in new[] { (new Vector3(0, 70, -H - 3), new Vector3(H * 2, 180, 6)), (new Vector3(0, 70, H + 3), new Vector3(H * 2, 180, 6)), (new Vector3(-H - 3, 70, 0), new Vector3(6, 180, H * 2)), (new Vector3(H + 3, 70, 0), new Vector3(6, 180, H * 2)) })
                    Add(c, s, new Color(.15f, .15f, .17f), 0);
            inFacade = false;
        }

        // 1) 모양: 회색 상자와 소품
        foreach (var n in all)
        {
            if (n is MapBlock b)
            {
                var x = Xf(b, map); var sc = x.Basis.Scale; var size = new Vector3(b.크기.X * Mathf.Abs(sc.X), b.크기.Y * Mathf.Abs(sc.Y), b.크기.Z * Mathf.Abs(sc.Z));
                var bs = x.Basis.Orthonormalized(); var c = x.Origin + bs.Y * (size.Y / 2);   // 표식의 원점은 상자 바닥 가운데
                bool upright = bs.Y.Dot(Vector3.Up) > .999f; float yaw = bs.GetEuler().Y;
                solids.Add((new Transform3D(bs, c).AffineInverse(), size / 2));
                if (mode == 2) continue;
                int h = Hash(c.X, c.Y, c.Z, size.X, size.Y, size.Z); drng = new Random(h); rng = new Random(h ^ 0x5bd1e995);
                if (mode == 0) { inFacade = true; Add(c, size, b.색, 0, bs); inFacade = false; }
                if (b.종류 == MapBlock.Kind.건물 && b.외벽자동 && upright && size.Y >= 4 && Mathf.Min(size.X, size.Z) >= 4)
                {   // 외벽은 축에 맞춘 상자 기준으로 만든 뒤 상자의 방향만큼 돌린다
                    int start = boxes.Count; inFacade = true; Facade(new Vector3(0, c.Y, 0), size, b.색); inFacade = false;
                    var t = new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(c.X, 0, c.Z));
                    for (int i = start; i < boxes.Count; i++) { var bx = boxes[i]; bx.X = t * bx.X; boxes[i] = bx; }
                }
                if (b.종류 == MapBlock.Kind.엄폐물) Covers.Add((x.Origin, yaw));
            }
            else if (n is MapProp p && mode != 2)
            {
                var x = Xf(p, map); var o = x.Origin; float yaw = x.Basis.GetEuler().Y, k = Mathf.Max(.2f, p.배율);
                int h = Hash(o.X, o.Y, o.Z, (int)p.종류); drng = new Random(h); rng = new Random(h ^ 0x5bd1e995);
                switch (p.종류)
                {
                    case MapProp.Kind.차: Car(o, yaw); break;
                    case MapProp.Kind.버스: Bus(o, yaw); break;
                    case MapProp.Kind.나무: Tree(o, k); break;
                    case MapProp.Kind.덤프스터: Dumpster(o, yaw); break;
                    case MapProp.Kind.상자더미: Crates(o, true); break;
                    case MapProp.Kind.샌드백: Sandbag(o, yaw); break;
                    case MapProp.Kind.방벽: Barrier(o, yaw); break;
                    case MapProp.Kind.잔해: Rubble(o, Mathf.RoundToInt(5 * k), 4 * k); break;
                    case MapProp.Kind.표지탑: Mast(o, 60 * k, ZoneCol[Theme(o)]); break;
                }
            }
        }
        if (mode == 1) glow.Clear();

        // 2) 배치: 출현 구역과 상자는 판마다 시드로 뽑는다
        var mr = new Random(seed * 31 + 11); var sp = new List<Vector3>(); var ex = new List<(string, Vector3)>(); var close = new List<float>(); var extras = new List<MapExit>();
        foreach (var n in all)
        {
            var o = Xf(n, map).Origin;
            switch (n)
            {
                case MapEnemy e: Enemies.Add(new ESpot { P = o, Type = (int)e.기종 }); break;
                case MapSpawnZone z:
                    {
                        float rad = z.반경 * Mathf.Abs(Xf(z, map).Basis.Scale.X); int lo = Math.Max(0, Math.Min(z.최소, z.최대)), hi = Math.Max(z.최소, z.최대);
                        bool on = mr.NextDouble() < z.확률; int cnt = mr.Next(lo, hi + 1); var pool = ClassTypes[(int)z.등급];
                        for (int k = 0; k < hi; k++)
                        {   // 뽑히지 않아도 난수는 같은 만큼 쓴다 → 구역 하나를 고쳐도 다른 구역의 결과가 덜 흔들린다
                            int type = z.기종 != MapSpawnZone.Pick.자동 ? (int)z.기종 - 1 : pool[mr.Next(pool.Length)]; Vector3 p = o;
                            for (int t = 0; t < 12; t++) { double a = mr.NextDouble() * Math.PI * 2, r = rad * Math.Sqrt(mr.NextDouble()); p = o + new Vector3((float)(Math.Cos(a) * r), FlyUp[type], (float)(Math.Sin(a) * r)); if (!Inside(p + Vector3.Up * .8f)) break; }
                            if (on && k < cnt) Enemies.Add(new ESpot { P = p, Type = type });
                        }
                        break;
                    }
                case MapLoot l: if (mr.NextDouble() < l.확률) Loot.Add(new Spot { P = o + Vector3.Up * .5f, Tier = Mathf.Clamp(l.등급, 1, 3) }); break;
                case MapSpawn: sp.Add(o + Vector3.Up); break;
                case MapExit x: ex.Add((x.이름.StartsWith("탈출") ? x.이름 : "탈출: " + x.이름, o)); close.Add(x.마감분); extras.Add(x); break;
                case MapReinforce: Reinforce.Add(o); break;
            }
        }
        if (sp.Count == 0) sp.Add(new Vector3(0, 1, 0));
        if (ex.Count == 0) { ex.Add(("탈출: 임시 지점", new Vector3(0, 0, Mathf.Min(40, Half - 20)))); close.Add(0); extras.Add(null); GD.PrintErr("[map] 탈출구 표식이 없어 임시 탈출구를 놓았다"); }
        Spawns = sp.ToArray(); Exits = ex.ToArray(); ExitClose = close.ToArray();
        for (int i = 0; i < Exits.Length; i++)
        {
            var x = extras[i]; if (x == null) continue; var ep = Exits[i].pos; rng = new Random(seed + 101 * (i + 1));
            if (x.엄폐물자동 && mode != 2) ExitCover(ep);
            if (x.용병기) { float a = R(0, 6.28f); Enemies.Add(new ESpot { P = ep + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 16, Type = 7 }); }
        }
        if (mode == 1) glow.Clear();
    }
}
