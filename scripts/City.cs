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
public class City
{
    public const float Half = 500;
    public static readonly Rect2 Tower = new(-460, -460, 320, 320), Roofs = new(140, -460, 320, 600), Sewer = new(-460, 160, 560, 300);
    public const float TowerFloorH = 16, HazeY = 16, SewerFloor = -14, CraterR = 112; public const int TowerFloors = 6;
    // 작전 지역(맵). 0 폐허 빌딩숲, 1 녹해 연구단지(숲), 2 심층 주조창(지하 공장), 3 운해 기함(비공정). 구역 다섯 틀은 같고 껍데기와 고유 규칙이 다르다
    public static int Map;
    public static readonly string[] MapNames = { "폐허 빌딩숲", "녹해 연구단지", "심층 주조창", "운해 기함" };
    public static readonly string[] MapDesc = { "무너진 도시. 골목 엄폐전과 옥상, 지하 수로", "하늘을 가리는 거대 밀림과 그 속의 연구기지 하나. 숲 꼭대기(150m) 위로 날면 대공 포대가 쏜다", "산 밑 자동 공장. 천장 82m, 크레인 레일과 용광로 캣워크", "구름 위 함대. 갑판 밖으로 떨어지면 즉사, 주기적인 돌풍" };
    static readonly string[][] Names = {
        new[] { "외곽 골목 시가지", "아크 타워 내부", "수몰 옥상가", "함몰 수로 지구", "모함 분화구" },
        new[] { "원시림 외곽", "중앙 연구동", "대온실 돔 지구", "뿌리 배양 수로", "원종 격납고" },
        new[] { "자재 야적장", "관제 탑", "용광로 캣워크", "냉각수 배수갱", "주형로" },
        new[] { "호위함 선단", "함교 탑", "상부 포대 갑판", "선체 하부 기관 통로", "주 기관실" } };
    static readonly string[][] Hints = {
        new[] { "골목과 큰길: 엄폐물을 옮겨 다니며 전진하라", "건물 안으로: 층과 아트리움을 오르내려라", "아래는 부식 안개: 지붕 위로만 다녀라", "지상은 감시탑 사선: 구멍으로 내려가 수로로 다녀라", "군체모함의 둥지" },
        new[] { "길 없는 밀림: 쓰러진 거목과 나무 위 줄다리로 전진하라", "연구기지: 십자 복도에서 방마다 수색하라. 한가운데가 반응로", "돔 바닥은 오염 포자: 캣워크와 지붕으로만 다녀라", "지상은 저격탑 사선: 뿌리 굴로 내려가 우회하라", "원종이 격납고를 깨고 자란 자리" },
        new[] { "컨테이너 사이 통로를 엄폐하며 전진하라", "관제 구조물: 층을 오르내려라", "바닥은 용융 금속: 캣워크로만 다녀라", "지상은 포탑 사선: 냉각수 터널로 우회하라", "무언가를 계속 찍어내는 최종 조립 갱" },
        new[] { "갑판 사이는 케이블 통로. 떨어지면 끝이다", "함교 내부: 층을 오르내려라", "포탑 갑판: 아래는 끝없는 구름바다", "갑판 아래 기관 통로로 포대 사선을 피하라", "함선을 띄우는 부양 기관" } };
    static readonly string[][] Loots = {
        new[] { "고철·잡동사니", "회로·렌즈·데이터 드라이브 / 층마다 경비실에 최상급 상자", "전선·고무·금괴", "모터·에너지 셀", "마더 코어" },
        new[] { "목재 수지·고철", "시료·데이터 드라이브 / 보안실 최상급 상자", "희귀 표본·광학 렌즈", "에너지 셀·배양 모터", "원종 코어" },
        new[] { "고철·볼트·광석", "제어 회로·데이터 드라이브 / 관리자 금고", "특수 합금·내열 부품", "모터·에너지 셀·냉각 코일", "주형 코어" },
        new[] { "고철·밧줄·화물 상자", "항법 회로·데이터 드라이브 / 함장 금고", "포 부품·고급 탄약", "모터·에너지 셀·연료 코어", "부양 코어" } };
    static readonly string[][] ExitNames = {
        new[] { "탈출: 타워 앞 교차로", "탈출: 옥상가 입구 교차로", "탈출: 지하 수문" },
        new[] { "탈출: 연구동 앞 헬기 패드", "탈출: 화물 모노레일 역", "탈출: 뿌리 수로 수문" },
        new[] { "탈출: 화물 엘리베이터", "탈출: 환기 수직갱 아래", "탈출: 광차 레일" },
        new[] { "탈출: 수송선 도킹 데크", "탈출: 구명정 갑판", "탈출: 투하 해치" } };
    public static string[] ZoneNames => Names[Map];
    public static string[] ZoneHints => Hints[Map];
    public static readonly int[] ZoneDanger = { 1, 3, 2, 3, 5 };
    public static string[] ZoneLoot => Loots[Map];
    public const float Ceil = 104, CanopyY = 46, FlakY = 150, FallY = -30;   // 공장 천장, 숲 수관층, 대공 포대가 쏘기 시작하는 높이, 비공정 추락 판정
    // 비공정 돌풍: 70초마다 10초 동안 한 방향으로 분다(시드와 시간만으로 정해져서 모두에게 같다). 앞 5초는 예고
    public static Vector3 Wind(float t, int seed, out int phase)
    {
        int k = (int)(t / 70); float m = t % 70; phase = m >= 60 ? 2 : m >= 55 ? 1 : 0;
        float a = (float)new Random(seed * 13 + k).NextDouble() * Mathf.Tau; return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
    }
    public struct Spot { public Vector3 P; public int Tier; }
    public struct ESpot { public Vector3 P; public int Type; }
    public List<Spot> Loot = new(); public List<ESpot> Enemies = new();
    public Vector3[] Spawns = { new(-38, 1, -418), new(418, 1, 418), new(-418, 1, 38) };   // 도로 교차점(건물 블록 사이)
    public (string name, Vector3 pos)[] Exits = new (string, Vector3)[3];
    // These anchors are fixed before the raid seed populates the playable district.
    const float SewerCell = 20;
    static readonly (int i, int j)[] chambers = { (6, 7), (16, 5), (23, 11) };
    public static Vector3 ExitAnchor(int index) => index switch
    {
        0 => new Vector3(-114, 0, -418),
        1 => new Vector3(114, 0, -190),
        2 => new Vector3(Sewer.Position.X + (chambers[2].i + .5f) * SewerCell, SewerFloor,
            Sewer.Position.Y + (chambers[2].j + .5f) * SewerCell),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };
    enum Surface { Solid, Tree, Boundary, Grass, Vine, Car, Cabin, Bus, Fracture, Median, Skip, Cargo, Sacks,
        Refuse, Page, Chunk, Tyre, Scar, Spill, Post, Foundation, Trunk, Limb, Crown, Bladder, Rigging, Glazing, Trim, Rock }
    struct BoxI { public Transform3D X; public Vector3 S; public Color C; public int Grp; public Surface Skin; }
    RainFacade facades;
    internal bool BreakableLots;
    internal readonly List<Vector3> TowerLots = new();
    bool deferSkin;
    readonly List<BoxI> boxes = new(); readonly List<(Vector3 p, Vector3 s, Color c, float a)> glow = new();
    Random rng;

    public static int Zone(Vector3 p)
    {
        var q = new Vector2(p.X, p.Z);
        if (Tower.HasPoint(q)) return 1; if (Roofs.HasPoint(q)) return 2; if (Sewer.HasPoint(q)) return 3;
        return q.Length() < CraterR ? 4 : 0;
    }
    RainFracture Add(Vector3 c, Vector3 s, Color col, int grp, Basis? rot = null, Surface skin = Surface.Solid)
    {
        boxes.Add(new BoxI { X = new Transform3D(rot ?? Basis.Identity, c), S = s, C = col, Grp = grp, Skin = skin });
        // 건물 크기의 상자는 자동으로 외벽을 입힌다(창 띠, 기둥, 이끼, 담쟁이, 무너진 윗부분, 나무)
        if (rot == null && !inFacade && s.Y >= 6.5f && s.Y < 100 && Mathf.Min(s.X, s.Z) >= 10 && Mathf.Max(s.X, s.Z) < 120)
        {
            var cut = facades == null ? null : RainFracture.Plan(c, s);
            if (!deferSkin || cut!=null) facades?.Building(c, s, cut);
            if (cut != null)
            {
                // Both the renderer and physics consume these same boxes.
                boxes.RemoveAt(boxes.Count - 1);
                foreach (var piece in cut.Pieces)
                    boxes.Add(new BoxI { X = new Transform3D(Basis.Identity, piece.GetCenter()), S = piece.Size, C = col, Grp = grp, Skin = Surface.Fracture });
                int first = boxes.Count;
                // Run the complete fixture pass before clipping to keep drng in sync.
                inFacade = true; Facade(c, s, col); inFacade = false;
                ClipFixtures(first, cut);
                return cut;
            }
            if (s.Y >= 8) { inFacade = true; Facade(c, s, col); inFacade = false; }
        }
        return null;
    }

    void ClipFixtures(int first, RainFracture cut)
    {
        var corner = cut.Corner;
        var dir = cut.Direction;
        bool detached = false;
        int write = first;
        for (int i = first; i < boxes.Count; i++)
        {
            var b = boxes[i];
            // A tilted piece of rebar belongs to the preceding roof fragment.
            if (b.X.Basis != Basis.Identity)
            {
                if (!detached && write > first)
                {
                    var support = boxes[write - 1];
                    var anchor = support.X.Origin + Vector3.Up * (support.S.Y * .5f - .1f);
                    b.X = new Transform3D(b.X.Basis, anchor + b.X.Basis.Y * (b.S.Y * .5f));
                    boxes[write++] = b;
                }
                detached = false;
                continue;
            }
            detached = false;
            var p = b.X.Origin;
            var length = b.S;
            float dx = (p.X - corner.X) * dir.X + length.X * .5f;
            float dz = (p.Z - corner.Z) * dir.Z + length.Z * .5f;
            float dy = p.Y - corner.Y + length.Y * .5f;
            if (dx > 0 && dz > 0 && dy > 0 && b.Skin != Surface.Tree)
            {
                // Cut long balcony floors, rails and downpipes back to the
                // surviving wall. Keep the intact lower tiers and corner tree.
                if (length.X - dx > .45f) { p.X -= dir.X * dx * .5f; length.X -= dx; }
                else if (length.Z - dz > .45f) { p.Z -= dir.Z * dz * .5f; length.Z -= dz; }
                else if (length.Y - dy > .45f && b.Skin != Surface.Vine) { p.Y -= dy * .5f; length.Y -= dy; }
                else { detached = true; continue; }
                b.S = length;
                b.X = new Transform3D(Basis.Identity, p);
            }
            boxes[write++] = b;
        }
        boxes.RemoveRange(write, boxes.Count - write);
    }
    // ----- 꾸밈(충돌 없음) -----
    const int DecoGrp = 4; bool inFacade; Random drng = new(7);
    static readonly Color Glass = new(.16f, .21f, .25f), Moss = new(.3f, .4f, .2f), Ivy = new(.3f, .42f, .22f), Leaf = new(.4f, .52f, .26f), Bark = new(.32f, .25f, .2f);
    float DR(float a, float b) => a + (float)drng.NextDouble() * (b - a);
    bool DCh(double p) => drng.NextDouble() < p;
    void Deco(Vector3 c, Vector3 s, Color col, Basis? rot = null, Surface skin = Surface.Solid) => boxes.Add(new BoxI { X = new Transform3D(rot ?? Basis.Identity, c), S = s, C = col, Grp = DecoGrp, Skin = skin });
    void Facade(Vector3 c, Vector3 s, Color col)
    {
        if (Map == 1) { FacadeLab(c, s, col); return; }
        if (Map == 2) { FacadePlant(c, s, col); return; }
        if (Map == 3) { FacadeShip(c, s, col); return; }
        float y0 = c.Y - s.Y / 2, top = c.Y + s.Y / 2; const float fh = 3.7f; int floors = Mathf.Clamp((int)((s.Y - 1.2f) / fh), 1, 14);
        for (int face = 0; face < 4; face++)
        {
            bool xf = face < 2; float sgn = face % 2 == 0 ? 1 : -1, w = xf ? s.Z : s.X, off = (xf ? s.X : s.Z) / 2;
            Vector3 On(float along, float y, float outp) => xf ? new Vector3(c.X + sgn * (off + outp), y, c.Z + along) : new Vector3(c.X + along, y, c.Z + sgn * (off + outp));
            Vector3 Sz(float along, float h, float depth) => xf ? new Vector3(depth, h, along) : new Vector3(along, h, depth);
            // 새 외벽의 유리와 창틀은 셰이더로 그린다. 기존 시드의 발코니 위치는 유지한다.
            DR(.8f, 1.25f);
            for (int f = 0; f < floors; f++)
            {
                if (DCh(.1)) continue; float y = y0 + 2.3f + f * fh; if (y + 1 > top) break;
                DCh(.12);
                if (f > 0 && DCh(.3)) { Add(On(0, y - 1.15f, .65f), Sz(w - 1, .3f, 1.3f), col * .85f, 0); if (dbgLedge == null && Zone(c) == 0 && y > 8) dbgLedge = On(0, y - .9f + 3, .75f); if (DCh(.6)) Add(On(0, y - .65f, 1.25f), Sz(w - 1, .7f, .1f), col * .7f, 0); }   // 아파트 복도 난간: 층 전체를 따라 걷고 착지한다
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
            Deco(On(0, y0 + .5f, .12f), Sz(w + .3f, 1f, .26f), col * .72f);                                                   // 아래 때 탄 띠
            if (DCh(.75))
            {   // 지붕에서 흘러내린 담쟁이
                int n = drng.Next(1, 4);
                for (int k = 0; k < n; k++) { float len = DR(2.5f, Mathf.Min(s.Y * .75f, 15)); var iv = Ivy * DR(.85f, 1.2f); iv.A = 1; Deco(On(DR(-w / 2 + 2, w / 2 - 2), top - len / 2 + .1f, .2f), Sz(DR(1.5f, 4.5f), len, .16f), iv, skin: Surface.Vine); }
            }
            if (y0 < .5f && DCh(.9)) { var gr = Moss * DR(.85f, 1.15f); gr.A = 1; Deco(On(DR(-w / 3, w / 3), .14f, DR(.5f, 1.1f)), Sz(DR(2.5f, 8), .28f, DR(.8f, 1.8f)), gr, skin: Surface.Grass); }   // 벽 밑 풀
        }
        // 지붕 이끼
        for (int k = 0; k < 4; k++) if (DCh(.6)) { var ms = Moss * DR(.85f, 1.15f); ms.A = 1; Deco(new Vector3(c.X + DR(-s.X / 4, s.X / 4), top + .04f, c.Z + DR(-s.Z / 4, s.Z / 4)), new Vector3(DR(3, s.X * .45f), .08f, DR(3, s.Z * .45f)), ms, skin: Surface.Grass); }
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
    // ===== 맵별 외벽 =====
    // 연구동: 흰 패널, 두 층마다 통유리 띠와 걸을 수 있는 차양 핀, 벽을 뒤덮은 덩굴과 뚫고 나온 가지, 지붕 온실
    void FacadeLab(Vector3 c, Vector3 s, Color col)
    {
        float y0 = c.Y - s.Y / 2, top = c.Y + s.Y / 2; var glass = new Color(.3f, .45f, .42f);
        for (int face = 0; face < 4; face++)
        {
            bool xf = face < 2; float sgn = face % 2 == 0 ? 1 : -1, w = xf ? s.Z : s.X, off = (xf ? s.X : s.Z) / 2;
            Vector3 On(float along, float y, float outp) => xf ? new Vector3(c.X + sgn * (off + outp), y, c.Z + along) : new Vector3(c.X + along, y, c.Z + sgn * (off + outp));
            Vector3 Sz(float along, float h, float depth) => xf ? new Vector3(depth, h, along) : new Vector3(along, h, depth);
            for (float y = y0 + 3.5f; y < top - 2; y += 7.4f)
            {
                Deco(On(0, y, .05f), Sz(w - 1.2f, 4.2f, .1f), glass * DR(.8f, 1.2f), skin: Surface.Glazing);                      // 통유리 띠
                if (AfterRain.Detailed)
                {
                    var seal = new Color(.23f, .28f, .26f);
                    Deco(On(0,y-2.11f,.16f),Sz(w-1,.14f,.36f),seal,skin:Surface.Trim);
                    Deco(On(0,y+2.1f,.16f),Sz(w-1,.12f,.28f),seal,skin:Surface.Trim);
                    for (float x=.6f;x<w-.55f;x+=2.78f)
                        Deco(On(x-w*.5f,y,.14f),Sz(.105f,4.2f,.17f),seal,skin:Surface.Trim);
                }
                if (DCh(.6)) Add(On(0, y + 2.5f, 1), Sz(w - .4f, .3f, 2), new Color(.88f, .9f, .88f), 0);   // 차양 핀(올라설 수 있다)
            }
            int vines = drng.Next(3, 7);
            for (int k = 0; k < vines; k++) { float len = DR(s.Y * .4f, s.Y * .95f); var iv = Ivy * DR(.7f, 1.2f); iv.A = 1; Deco(On(DR(-w / 2 + 1, w / 2 - 1), top - len / 2, .25f), Sz(DR(1, 3.5f), len, .25f), iv, skin: Surface.Vine); }
            for (int k = 0; k < 3; k++) if (DCh(.6))
            {   // 벽을 뚫고 나온 가지와 잎 뭉치(가지는 밟을 수 있다)
                var at = On(DR(-w / 3, w / 3), DR(y0 + 4, top - 2), 0); var d = (xf ? new Vector3(sgn, 0, 0) : new Vector3(0, 0, sgn));
                var bs = Basis.LookingAt(d, Vector3.Up) * new Basis(Vector3.Right, DR(.1f, .5f)); float len = DR(5, 10);
                Add(at + bs * new Vector3(0, 0, -len / 2), new Vector3(1, 1, len), Bark, 0, bs, skin: Surface.Limb);
                var lf = Leaf * DR(.75f, 1.1f); lf.A = 1; Deco(at + bs * new Vector3(0, 0, -len), new Vector3(DR(4, 7), DR(2.5f, 4), DR(4, 7)), lf, skin: Surface.Crown);
            }
            Deco(On(0, y0 + .4f, .15f), Sz(w + .3f, .8f, .3f), Moss * .9f);
        }
        if (s.X > 14 && s.Z > 14 && DCh(.7))
        {   // 지붕 온실: 층층이 좁아지는 유리 돔(바닥판은 밟을 수 있다)
            float r = Mathf.Min(s.X, s.Z) * .35f;
            for (int k = 0; k < 4; k++) { float rr = r * (1 - k * .22f); var gl = new Color(.55f, .75f, .7f) * (1 - k * .05f); gl.A = 1; Deco(new Vector3(c.X, top + 1 + k * 1.8f, c.Z), new Vector3(rr * 2, 1.8f, rr * 2), gl); }
            Add(new Vector3(c.X, top + .2f, c.Z), new Vector3(r * 2 + 1, .4f, r * 2 + 1), new Color(.85f, .87f, .85f), 0);
        }
        else Tree(new Vector3(c.X + DR(-s.X / 4, s.X / 4), top, c.Z + DR(-s.Z / 4, s.Z / 4)), DR(1, 1.6f));
        for (int k = 0; k < 5; k++) if (DCh(.7)) { var ms = Moss * DR(.85f, 1.15f); ms.A = 1; Deco(new Vector3(c.X + DR(-s.X / 3, s.X / 3), top + .05f, c.Z + DR(-s.Z / 3, s.Z / 3)), new Vector3(DR(3, s.X * .5f), .1f, DR(3, s.Z * .5f)), ms); }
    }
    // 공장: 창 없는 골함석 벽, 아래 노랑·검정 경고 띠, 벽을 따라 도는 배관(밟을 수 있다), 철제 점검 통로, 지붕 배기탑과 주황 작업등
    void FacadePlant(Vector3 c, Vector3 s, Color col)
    {
        float y0 = c.Y - s.Y / 2, top = c.Y + s.Y / 2; var steel = new Color(.36f, .35f, .34f); var pipe = new Color(.5f, .36f, .22f);
        for (int face = 0; face < 4; face++)
        {
            bool xf = face < 2; float sgn = face % 2 == 0 ? 1 : -1, w = xf ? s.Z : s.X, off = (xf ? s.X : s.Z) / 2;
            Vector3 On(float along, float y, float outp) => xf ? new Vector3(c.X + sgn * (off + outp), y, c.Z + along) : new Vector3(c.X + along, y, c.Z + sgn * (off + outp));
            Vector3 Sz(float along, float h, float depth) => xf ? new Vector3(depth, h, along) : new Vector3(along, h, depth);
            int ribs = Mathf.Max(3, (int)(w / 1.6f));
            for (int k = 0; k <= ribs; k += 1) Deco(On(-w / 2 + k * (w / ribs), c.Y, .1f), Sz(.35f, s.Y, .2f), col * .82f, skin:Surface.Trim);   // 골함석 주름
            if (y0 < .5f) for (float a = -w / 2 + 1; a < w / 2 - 1; a += 2) Deco(On(a + .5f, 1.2f, .22f), Sz(1, .9f, .1f), ((int)(a / 2) % 2 == 0) ? new Color(.85f, .7f, .1f) : new Color(.1f, .1f, .1f));   // 경고 띠
            for (int k = 0; k < 2; k++) if (DCh(.6)) Add(On(0, DR(y0 + 3, top - 2), .7f), Sz(w + 1.2f, .9f, .9f), pipe * DR(.8f, 1.1f), 0);   // 외벽 배관
            if (s.Y > 12 && DCh(.55)) { float y = y0 + DR(5, Mathf.Min(s.Y - 3, 14)); Add(On(0, y, 1.1f), Sz(w - 1, .25f, 2), steel, 0); Deco(On(0, y + .6f, 2.1f), Sz(w - 1, 1, .08f), new Color(.8f, .65f, .1f)); }   // 점검 통로 + 난간
            if (y0 < .5f && DCh(.5)) { Deco(On(DR(-w / 4, w / 4), 3, .06f), Sz(DR(5, 8), 6, .1f), new Color(.18f, .17f, .16f)); }   // 셔터 문
            if (DCh(.5)) Glow(On(DR(-w / 3, w / 3), Mathf.Min(top - 1, y0 + 7), .4f), Sz(.8f, .5f, .3f), new Color(1, .55f, .15f));
        }
        int st = drng.Next(1, 4);
        for (int k = 0; k < st; k++) { float sh = DR(4, 14); var p = new Vector3(c.X + DR(-s.X / 3, s.X / 3), top + sh / 2, c.Z + DR(-s.Z / 3, s.Z / 3)); if (p.Y + sh / 2 > Ceil - 4) continue; Add(p, new Vector3(1.8f, sh, 1.8f), steel * .8f, 0); Glow(p + Vector3.Up * (sh / 2 + .2f), new Vector3(1.4f, .3f, 1.4f), new Color(1, .4f, .1f), .7f); }   // 배기탑
        if (DCh(.6)) Add(new Vector3(c.X + DR(-s.X / 4, s.X / 4), top + .9f, c.Z + DR(-s.Z / 4, s.Z / 4)), new Vector3(3.5f, 1.8f, 3.5f), steel, 0);   // 환풍기 상자
    }
    // 비공정: 흰 철판 선체, 리벳 이음매 띠, 둥근 창 줄, 황동 난간, 구명정, 지붕의 굴뚝과 안테나
    void FacadeShip(Vector3 c, Vector3 s, Color col)
    {
        float y0 = c.Y - s.Y / 2, top = c.Y + s.Y / 2; var brass = new Color(.72f, .56f, .26f); var seam = new Color(.6f, .6f, .6f);
        for (int face = 0; face < 4; face++)
        {
            bool xf = face < 2; float sgn = face % 2 == 0 ? 1 : -1, w = xf ? s.Z : s.X, off = (xf ? s.X : s.Z) / 2;
            Vector3 On(float along, float y, float outp) => xf ? new Vector3(c.X + sgn * (off + outp), y, c.Z + along) : new Vector3(c.X + along, y, c.Z + sgn * (off + outp));
            Vector3 Sz(float along, float h, float depth) => xf ? new Vector3(depth, h, along) : new Vector3(along, h, depth);
            for (float y = y0 + 2.6f; y < top - .5f; y += 2.6f) Deco(On(0, y, .06f), Sz(w + .1f, .18f, .12f), seam, skin:Surface.Trim);   // 철판 이음매
            for (float y = y0 + 4; y < top - 1.5f; y += 6.5f) for (float a = -w / 2 + 2; a < w / 2 - 1.5f; a += 3.2f) Deco(On(a, y, .07f), Sz(1.1f, 1.1f, .1f), new Color(.15f, .2f, .28f), skin: Surface.Glazing);   // 황동 테두리 원형창
            if (s.Y > 10 && DCh(.5)) { float y = y0 + DR(6, s.Y - 3); Add(On(DR(-w / 4, w / 4), y, 1.6f), Sz(7, 1.6f, 2.6f), new Color(.85f, .45f, .2f), 0); Deco(On(0, y + 1.8f, .8f), Sz(9, .2f, .2f), brass); }   // 구명정(밟을 수 있다)
        }
        foreach (int sg in new[] { -1, 1 }) { Add(new Vector3(c.X + sg * (s.X / 2 - .2f), top + .5f, c.Z), new Vector3(.25f, 1, s.Z * .8f), brass, 0); Add(new Vector3(c.X, top + .5f, c.Z + sg * (s.Z / 2 - .2f)), new Vector3(s.X * .8f, 1, .25f), brass, 0); }   // 황동 난간
        if (DCh(.6)) { var p = new Vector3(c.X + DR(-s.X / 4, s.X / 4), top, c.Z + DR(-s.Z / 4, s.Z / 4)); float fh = DR(6, 12); Add(p + Vector3.Up * fh / 2, new Vector3(3.2f, fh, 4.2f), new Color(.2f, .2f, .22f), 0); Deco(p + Vector3.Up * (fh - .6f), new Vector3(3.3f, 1, 4.3f), new Color(.8f, .2f, .15f)); }   // 굴뚝
        if (DCh(.5)) Deco(new Vector3(c.X + DR(-s.X / 3, s.X / 3), top + 7, c.Z + DR(-s.Z / 3, s.Z / 3)), new Vector3(.25f, 14, .25f), new Color(.3f, .3f, .3f));   // 안테나
    }

    // ===== 맵별 건물 덩어리(외곽 블록의 한 칸) =====
    bool Lot(Vector3 c, float w, float h, Color col)
    {
        if (Map == 1)
        {
            if (Ch(.55)) { GiantTree(c, R(.55f, .85f)); if (Ch(.5)) E(c + new Vector3(R(-6, 6), 0, R(-6, 6)), 6); return true; }   // 칸의 절반은 숲
            var white = new Color(.84f, .86f, .83f) * R(.92f, 1.05f); white.A = 1; float lh = Mathf.Min(h, R(10, 22));
            Add(c + Vector3.Up * lh / 2, new Vector3(w, lh, w * R(.7f, 1)), white, 0);                     // 낮고 넓은 연구동
            if (Ch(.5)) Add(c + new Vector3(R(-3, 3), lh + 3, R(-3, 3)), new Vector3(w * .5f, 6, w * .45f), white * .95f, 0);
            L(c + new Vector3(R(-w / 3, w / 3), lh + .5f, R(-w / 3, w / 3)), 1); return true;
        }
        if (Map == 2)
        {
            var steel = new Color(.42f, .4f, .37f) * R(.85f, 1.1f); steel.A = 1;
            switch (rng.Next(3))
            {
                case 0:   // 저장 탱크: 팔각 기둥(겹친 상자 둘) + 사다리 통
                {
                    float r = w * R(.32f, .42f), th = R(16, 34);
                    Add(c + Vector3.Up * th / 2, new Vector3(r * 2, th, r * 2), steel, 0);
                    Add(c + Vector3.Up * th / 2, new Vector3(r * 2, th, r * 2), steel * .95f, 0, Yaw(Mathf.Pi / 4));
                    Add(c + Vector3.Up * (th + .8f), new Vector3(r * 1.4f, 1.6f, r * 1.4f), steel * .8f, 0, Yaw(Mathf.Pi / 8));
                    for (float y = 2; y < th; y += 4) Deco(c + new Vector3(r + .4f, y, 0), new Vector3(.2f, .2f, 1.6f), new Color(.8f, .65f, .1f));
                    E(c + new Vector3(0, th + 1.6f, 0), 3); return true;
                }
                case 1:   // 톱날 지붕 작업동: 넓고 낮은 몸체 위에 기울어진 지붕 띠
                {
                    float sh = R(9, 14); Add(c + Vector3.Up * sh / 2, new Vector3(w, sh, w), steel, 0);
                    for (float z = -w / 2 + 3; z < w / 2 - 1; z += 6) Add(c + new Vector3(0, sh + 1.4f, z), new Vector3(w - 1, .5f, 6.4f), steel * .8f, 0, new Basis(Vector3.Right, .45f));
                    L(c + new Vector3(0, .5f, w / 2 + 1.5f), 1); return true;
                }
                default:  // 굴뚝: 받침 건물 + 천장 가까이 솟은 연통
                {
                    float bh = R(8, 14); Add(c + Vector3.Up * bh / 2, new Vector3(w * .8f, bh, w * .8f), steel, 0);
                    float ch = Ceil - 14 - bh; Add(c + Vector3.Up * (bh + ch / 2), new Vector3(4.5f, ch, 4.5f), new Color(.3f, .25f, .22f), 0, Yaw(.3f));
                    for (float y = bh + 6; y < bh + ch; y += 12) Deco(c + new Vector3(0, y, 0), new Vector3(5.2f, .6f, 5.2f), new Color(.8f, .6f, .1f), Yaw(.3f));
                    Glow(c + Vector3.Up * (bh + ch), new Vector3(3.5f, .5f, 3.5f), new Color(1, .45f, .1f)); return true;
                }
            }
        }
        if (Map == 3)
        {
            var hull = new Color(.86f, .85f, .82f) * R(.9f, 1.05f); hull.A = 1;
            if (Ch(.35))
            {   // 포탑: 둥근 받침 + 포신 둘. 포신은 밟고 건너갈 수 있다
                float yaw = R(0, Mathf.Tau); var bs = Yaw(yaw);
                Add(c + Vector3.Up * 2, new Vector3(w * .6f, 4, w * .6f), hull * .8f, 0, Yaw(Mathf.Pi / 4));
                Add(c + Vector3.Up * 6, new Vector3(9, 4, 12), new Color(.4f, .42f, .45f), 0, bs);
                foreach (int sx in new[] { -1, 1 }) Add(c + bs * new Vector3(sx * 2.2f, 6.5f, -13), new Vector3(1.2f, 1.2f, 16), new Color(.25f, .26f, .28f), 0, bs);
                E(c + Vector3.Up * 8.5f, 3); return true;
            }
            float t1 = R(6, 10), t2 = R(5, 8), t3 = R(4, 7);   // 층층이 물러나는 선교루
            Add(c + Vector3.Up * t1 / 2, new Vector3(w, t1, w * .8f), hull, 0);
            Add(c + new Vector3(0, t1 + t2 / 2, w * .08f), new Vector3(w * .7f, t2, w * .55f), hull * .97f, 0);
            Add(c + new Vector3(0, t1 + t2 + t3 / 2, w * .14f), new Vector3(w * .4f, t3, w * .3f), hull * .94f, 0);
            E(c + new Vector3(0, t1, -w * .3f), 6); L(c + new Vector3(0, t1 + t2 + t3 + .5f, w * .14f), 2); return true;
        }
        return false;
    }

    void Tree(Vector3 p, float k)
    {
        float h = 5.5f * k; inFacade = true; Add(p + Vector3.Up * h / 2, new Vector3(.55f * k, h, .55f * k), Bark, 0, skin: Surface.Tree); inFacade = false;
        if (Map != 0 && !AfterRain.Detailed) Deco(p + new Vector3(.8f, h * .62f, 0), new Vector3(.25f, 2.2f * k, .25f), Bark, Basis.FromEuler(new Vector3(0, 0, -.8f)));
        for (int i = 0; i < 4; i++)
        {
            var lf = Leaf * DR(.8f, 1.2f); lf.A = 1; float r = DR(2.4f, 4f) * k;
            var center = new Vector3(DR(-1.6f, 1.6f) * k, h + DR(-.6f, 1.6f) * k, DR(-1.6f, 1.6f) * k);
            var size = new Vector3(r, r * DR(.55f, .8f), r);
            var rotation = Basis.FromEuler(new Vector3(DR(-.3f, .3f), DR(0, 3), DR(-.3f, .3f)));
            if (Map != 0 && !AfterRain.Detailed) Deco(p + center, size, lf, rotation);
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
    { Covers.Clear();
        facades = Map == 0 ? new RainFacade() : null;
        rng = new Random(seed);
        var gc = new Color(.25f, .25f, .26f);
        // 지면: 수로 지구만 비워 둔다(그 아래가 지하)
        float sx0 = Sewer.Position.X, sx1 = Sewer.End.X, sz0 = Sewer.Position.Y, sz1 = Sewer.End.Y, H = Half + 20;
        var ground = new List<Rect2> { new(-H, -H, H * 2, sz0 + H), new(-H, sz1, H * 2, H - sz1), new(-H, sz0, sx0 + H, sz1 - sz0), new(sx1, sz0, H - sx1, sz1 - sz0) };
        pits.Clear(); Dbg.Clear(); dbgLedge = null; quietSegs.Clear(); roofRamps.Clear(); openSpots.Clear();
        if (Map != 3)
            foreach (var (c, s) in new[] { (new Vector3(0, 70, -Half - 3), new Vector3(Half * 2, 180, 6)), (new Vector3(0, 70, Half + 3), new Vector3(Half * 2, 180, 6)),
                                           (new Vector3(-Half - 3, 70, 0), new Vector3(6, 180, Half * 2)), (new Vector3(Half + 3, 70, 0), new Vector3(6, 180, Half * 2)) })
                Add(c, s, Map == 2 ? new Color(.2f, .18f, .17f) : new Color(.15f, .15f, .17f), 0, skin: Surface.Boundary);
        drng = new Random(seed + 77);
        if (Map == 0) BuildTower(); else Zone1(); if (Map == 0) BuildRoofs(); else Zone2(); BuildSewer(); if (Map == 0) BuildCrater(); else Zone4();
        if (Map == 0) BuildOutskirts(); else if (Map == 1) Wild(); else if (Map == 2) Plant(); else Fleet();
        // 캡슐 자리(반경 5.5m)는 비운다: 차·잔해·상자가 캡슐을 가리거나 띄우지 않게
        boxes.RemoveAll(b => { foreach (var (_, ep) in Exits) { var c = b.X.Origin; if (new Vector2(c.X - ep.X, c.Z - ep.Z).Length() < 5.5f && c.Y - b.S.Y / 2 < ep.Y + 6 && c.Y + b.S.Y / 2 > ep.Y + .05f) return true; } return false; });
        foreach (var (_, ep) in Exits) { ExitCover(ep); float a = R(0, 6.28f); Enemies.Add(new ESpot { P = ep + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 16, Type = 7 }); }   // 캡슐마다 용병기 한 기
        // 땅: 꺼진 도로 구멍만 빼고 깐다
        foreach (var pit in pits) { var next = new List<Rect2>(); foreach (var g in ground) next.AddRange(Cut(g, pit)); ground = next; }
        if (Map == 3) ground = Decks();   // 비공정: 땅 대신 갑판 조각들. 그 사이는 구름바다
        if (Map == 1) gc = new Color(.3f, .36f, .22f); else if (Map == 2) gc = new Color(.2f, .19f, .18f); else if (Map == 3) gc = new Color(.62f, .5f, .36f);   // 나무 갑판
        inFacade = true; foreach (var g in ground) Add(new Vector3(g.GetCenter().X, Map == 3 ? -1.5f : -8, g.GetCenter().Y), new Vector3(g.Size.X, Map == 3 ? 3 : 16, g.Size.Y), gc, 0, skin: Surface.Foundation); inFacade = false;
        if (Map == 3) foreach (var g in ground) if (g.Size.X > 20 && g.Size.Y > 20) Hull(g);
        // 구역 기둥(공장은 천장 밑에 걸리지 않게 짧게)
        if (Map == 0) Mast(ZoneCenter(1) + new Vector3(0, TowerFloors * TowerFloorH, 0) + new Vector3(70, 0, 70), 70, ZoneCol[1]);
        Mast(ZoneCenter(2) + new Vector3(0, HazeY, 0), Map == 2 ? 74 : 150, ZoneCol[2]);
        Mast(ZoneCenter(3) + new Vector3(-150, 0, -172), Map == 2 ? 90 : 140, ZoneCol[3]);
        if (Map == 1) Forest(); else if (Map == 2) Factory(); else if (Map == 3) Airship();
        for (int k = 0; k < 5; k++) { float a = k * 1.2566f + .4f; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (CraterR + 14); inFacade = true; Add(p + Vector3.Up * 28, new Vector3(5, 62, 5), new Color(.12f, .1f, .1f), 0, Basis.FromEuler(new Vector3(Mathf.Sin(a) * .25f, 0, -Mathf.Cos(a) * .25f))); inFacade = false; Glow(p + new Vector3(0, 60, 0), new Vector3(3, 8, 3), ZoneCol[4]); }
        Emit(root);
    }

    // ===== 맵별 고유 지형 =====
    const float Pitch = 76, O = -494; const int GridN = 13;
    bool NearPoints(Vector3 p, float r) { foreach (var s in Spawns) if (new Vector2(p.X - s.X, p.Z - s.Z).Length() < r) return true; foreach (var (_, ep) in Exits) if (new Vector2(p.X - ep.X, p.Z - ep.Z).Length() < r) return true; return false; }
    // 숲: 큰길 교차로마다 높이 50m 안팎의 거목. 꼭대기 잎 판(수관층)은 올라설 수 있다
    void Forest()
    {
        // 연구단지 위를 덮는 잎 판(구역 위에도): 아래는 그늘, 위는 노출
        for (int k = 0; k < 70; k++) { var c = new Vector3(R(-470, 470), k % 2 == 0 ? CanopyY + R(-2, 6) : R(85, 120), R(-470, 470)); if (Zone(c) == 1 || c.Length() < CraterR) continue; var lf = Leaf * R(.65f, .9f); lf.A = 1; Add(c, new Vector3(R(18, 34), 1.4f, R(18, 34)), lf, 0, Yaw(R(0, 3)), skin: Surface.Crown); }
        for (int k = 0; k < 30; k++) Glow(new Vector3(R(-460, 460), 22, R(-460, 460)), new Vector3(3, 44, 3), new Color(1, .97f, .8f), .08f);   // 잎 사이로 떨어지는 빛 기둥
    }
    void GiantTree(Vector3 c, float k)
    {
        float h = CanopyY * k, w = 5.5f * k; inFacade = true;
        Add(c + Vector3.Up * h / 2, new Vector3(w, h, w), Bark * R(.85f, 1.1f), 0, skin: Surface.Trunk);
        for (int r = 0; r < 4; r++) { float a = r * Mathf.Pi / 2 + R(-.4f, .4f); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Add(c + d * (w * .9f) + Vector3.Up * 1.4f, new Vector3(2.2f * k, 2.8f, 7 * k), Bark * .9f, 0, Basis.LookingAt(d, Vector3.Up) * new Basis(Vector3.Right, .35f), skin: Surface.Limb); }   // 뿌리: 낮은 엄폐
        Add(c + Vector3.Up * 4, new Vector3(w * 1.6f, 8, w * 1.6f), Bark * .85f, 0, Yaw(Mathf.Pi / 4), skin: Surface.Trunk);   // 밑동이 넓게 퍼진다
        int nb = rng.Next(10, 17);
        for (int b = 0; b < nb; b++)
        {   // 굵은 가지가 줄기를 따라 나선으로 뻗고, 끝에서 잔가지와 잎 뭉치로 갈라진다(전부 밟을 수 있다)
            float a = b * 2.4f + R(-.4f, .4f), y = h * (.28f + .68f * b / nb), len = R(10, 20) * k * (1.15f - .45f * b / nb);
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var bs = Basis.LookingAt(d, Vector3.Up) * new Basis(Vector3.Right, R(.12f, .45f));
            var root = c + Vector3.Up * y + d * w * .4f; var tip = root + bs * new Vector3(0, 0, -len);
            Add((root + tip) / 2, new Vector3(1.5f * k + .4f, 1.5f * k + .4f, len), Bark * R(.85f, 1.05f), 0, bs, skin: Surface.Limb);
            for (int t = 0; t < 2; t++)
            {
                var d2 = Yaw(R(-1, 1)) * d; var bs2 = Basis.LookingAt(d2, Vector3.Up) * new Basis(Vector3.Right, R(.3f, .7f)); float l2 = len * R(.35f, .55f);
                var r2 = root + bs * new Vector3(0, 0, -len * R(.5f, .9f)); Add(r2 + bs2 * new Vector3(0, 0, -l2 / 2), new Vector3(.8f, .8f, l2), Bark * .95f, 0, bs2, skin: Surface.Limb);
                var lf2 = Leaf * R(.7f, 1); lf2.A = 1; Deco(r2 + bs2 * new Vector3(0, 0, -l2), new Vector3(R(4, 7), R(2.5f, 4), R(4, 7)) * k, lf2, Yaw(R(0, 3)), skin: Surface.Crown);
            }
            var lf = Leaf * R(.7f, 1); lf.A = 1; Add(tip + Vector3.Up * .8f, new Vector3(R(6, 10) * k, 1.6f, R(6, 10) * k), lf, 0, Yaw(R(0, 3)), skin: Surface.Crown);   // 가지 끝 잎 판
            if (Ch(.4)) { var iv = Ivy * R(.8f, 1.1f); iv.A = 1; float vl = R(4, Mathf.Min(14, y - 1)); Deco(tip + Vector3.Down * vl / 2, new Vector3(.3f, vl, .3f), iv, skin: Surface.Vine); }   // 늘어진 덩굴
        }
        for (int l = 0; l < 4; l++) { var lf = Leaf * R(.7f, 1); lf.A = 1; Add(c + new Vector3(R(-9, 9), h + R(-3, 4), R(-9, 9)) * new Vector3(k, 1, k), new Vector3(R(16, 26) * k, R(1.2f, 2.5f), R(16, 26) * k), lf, 0, Yaw(R(0, 3)), skin: Surface.Crown); }   // 수관(올라설 수 있다)
        inFacade = false;
        if (Ch(.5)) E(c + new Vector3(0, h + 5, 0), 0);
        if (Ch(.35)) L(c + new Vector3(w * .5f + 1.5f, .5f, 0), 1);
    }
    // 공장: 바위 천장, 천장까지 닿는 바위 기둥, 천장 밑 크레인 레일(올라설 수 있는 고속 길), 용광로 불빛
    void Factory()
    {
        var rock = new Color(.22f, .2f, .19f); inFacade = true;
        Add(new Vector3(0, Ceil + 3, 0), new Vector3(Half * 2 + 40, 6, Half * 2 + 40), rock, 0);
        for (int k = 0; k < 18; k++) { var c = new Vector3(R(-470, 470), 0, R(-470, 470)); if (Zone(c) != 0 || c.Length() < CraterR + 40 || NearPoints(c, 40)) continue; Add(c + Vector3.Up * Ceil / 2, new Vector3(R(9, 16), Ceil, R(9, 16)), rock * R(.85f, 1.15f), 0, Yaw(R(0, 1.5f))); }
        foreach (float z in new[] { -300f, -40f, 230f, 420f }) { Add(new Vector3(0, Ceil - 12, z), new Vector3(Half * 2, 1.4f, 5), new Color(.42f, .36f, .18f), 0); for (float x = -460; x < 470; x += 92) Add(new Vector3(x, Ceil - 5.5f, z), new Vector3(1.2f, 11, 1.2f), new Color(.25f, .24f, .24f), 0); }
        foreach (float x in new[] { -330f, 20f, 330f }) Add(new Vector3(x, Ceil - 10.5f, 0), new Vector3(5, 1.4f, Half * 2), new Color(.42f, .36f, .18f), 0);
        inFacade = false;
        for (int k = 0; k < 60; k++) Glow(new Vector3(R(-480, 480), Ceil - .5f, R(-480, 480)), new Vector3(6, .5f, 6), new Color(1, .62f, .25f));   // 천장 작업등
        for (int k = 0; k < 24; k++) { var c = new Vector3(R(-470, 470), 0, R(-470, 470)); if (Zone(c) != 0) continue; Glow(c + Vector3.Up * 6, new Vector3(1.2f, 12, 1.2f), new Color(1, .85f, .1f), .9f); }   // 노란 경고등 기둥
    }
    // 비공정: 갑판 조각 목록(땅 대신). 블록마다 갑판, 교차로마다 원판, 그 사이는 4m 케이블 통로
    List<Rect2> deckRects = new();
    List<Rect2> Decks() => deckRects;
    // 갑판 밑 선체: 아래로 좁아지는 철판(꾸밈)과 가장자리 난간
    void Hull(Rect2 g)
    {
        var c = new Vector3(g.GetCenter().X, 0, g.GetCenter().Y); var hull = new Color(.85f, .84f, .8f); var brass = new Color(.7f, .55f, .25f);
        Deco(c + Vector3.Up * -7, new Vector3(g.Size.X * .9f, 8, g.Size.Y * .9f), hull * .8f);
        Deco(c + Vector3.Up * -14, new Vector3(g.Size.X * .6f, 6, g.Size.Y * .6f), hull * .65f);
        Deco(c + Vector3.Up * -3.2f, new Vector3(g.Size.X + .4f, .6f, g.Size.Y + .4f), brass);
        if (g.Size.X < 60 && g.Size.Y < 60) return;
        foreach (int s in new[] { -1, 1 }) { Add(c + new Vector3(s * (g.Size.X / 2 - .3f), .5f, 0), new Vector3(.4f, 1, g.Size.Y * .7f), brass, 0); Add(c + new Vector3(0, .5f, s * (g.Size.Y / 2 - .3f)), new Vector3(g.Size.X * .7f, 1, .4f), brass, 0); }   // 낮은 난간(가운데는 뚫려 있다)
    }
    void Airship()
    {
        Glow(new Vector3(0, -90, 0), new Vector3(2600, 1, 2600), new Color(.55f, .66f, .85f), .95f);   // 구름바다
        for (int k = 0; k < 40; k++) Glow(new Vector3(R(-900, 900), R(-85, -60), R(-900, 900)), new Vector3(R(60, 160), R(8, 20), R(60, 160)), new Color(.8f, .86f, .98f), .75f);
        for (int k = 0; k < 14; k++)
        {   // 기구 포대: 갑판 위에 떠 있는 거대한 풍선(꾸밈)과 밧줄
            var c = new Vector3(R(-440, 440), R(95, 130), R(-440, 440)); var cl = new Color(.92f, .9f, .82f) * R(.85f, 1); cl.A = 1;
            Deco(c, new Vector3(R(40, 70), 22, 26), cl, skin: Surface.Bladder); Deco(c + Vector3.Down * 12, new Vector3(R(20, 30), 2, 8), new Color(.7f, .55f, .25f));
            foreach (int s in new[] { -1, 1 }) Deco(c + new Vector3(s * 10, -50, 0), new Vector3(.3f, 80, .3f), new Color(.3f, .25f, .2f), skin: Surface.Rigging);
        }
    }

    // ===== 맵별 배치(격자 도시를 쓰지 않는다) =====
    bool Free(Vector3 p, float m) { var v = new Vector2(p.X, p.Z); return Mathf.Abs(p.X) < Half - 14 && Mathf.Abs(p.Z) < Half - 14 && !Tower.Grow(m).HasPoint(v) && !Roofs.Grow(m).HasPoint(v) && !Sewer.Grow(m).HasPoint(v) && v.Length() > CraterR + m; }
    List<Vector3> Scatter(int tries, float minD, Func<Vector3, bool> ok, Rect2? area = null, List<Vector3> avoid = null, float avoidD = 0)
    {
        var l = new List<Vector3>(); var ar = area ?? new Rect2(-Half, -Half, Half * 2, Half * 2);
        for (int t = 0; t < tries; t++)
        {
            var c = new Vector3(R(ar.Position.X, ar.End.X), 0, R(ar.Position.Y, ar.End.Y)); if (!ok(c)) continue; bool bad = false;
            foreach (var o in l) if ((o - c).Length() < minD) { bad = true; break; }
            if (!bad && avoid != null) foreach (var o in avoid) if ((o - c).Length() < avoidD) { bad = true; break; }
            if (!bad) l.Add(c);
        }
        return l;
    }
    void Oct(Vector3 c, float r, float h, Color col) { bool f = inFacade; inFacade = true; Add(c + Vector3.Up * h / 2, new Vector3(r * 1.85f, h, r * 1.85f), col, 0); Add(c + Vector3.Up * h / 2, new Vector3(r * 1.85f, h, r * 1.85f), col * .95f, 0, Yaw(Mathf.Pi / 4)); inFacade = f; }
    void Plank(Vector3 a, Vector3 b, float w, Color col)
    {
        var d = b - a; float len = d.Length(); if (len < 1.5f) return; var bs = Basis.LookingAt(d / len, Vector3.Up);
        Add((a + b) / 2 - Vector3.Up * .3f, new Vector3(w, .6f, len + 2), col, 2, bs);
        foreach (int sg in new[] { -1, 1 }) Deco((a + b) / 2 + bs * new Vector3(sg * w / 2, .5f, 0), new Vector3(.12f, .12f, len), col * .6f, bs);
    }
    // 가까운 발판끼리 다리로 잇는다(높이 차가 크면 잇지 않는다)
    void Link(List<(Vector3 P, float R)> tops, float maxGap, float maxDy, int per, float w, Color col)
    {
        var done = new HashSet<(int, int)>();
        for (int i = 0; i < tops.Count; i++)
        {
            var near = new List<(float d, int j)>();
            for (int j = 0; j < tops.Count; j++) { if (i == j) continue; var dv = tops[j].P - tops[i].P; float gap = new Vector2(dv.X, dv.Z).Length() - tops[i].R - tops[j].R; if (gap < maxGap && Mathf.Abs(dv.Y) < maxDy) near.Add((gap, j)); }
            near.Sort((x, y) => x.d.CompareTo(y.d));
            for (int k = 0; k < Math.Min(per, near.Count); k++)
            {
                int j = near[k].j; var key = (Math.Min(i, j), Math.Max(i, j)); if (!done.Add(key)) continue;
                var dir = (tops[j].P - tops[i].P) with { Y = 0 }; dir = dir.Normalized();
                Plank(tops[i].P + dir * tops[i].R * .85f, tops[j].P - dir * tops[j].R * .85f, w, col);
            }
        }
    }

    // ---- 녹해 연구단지: 길이 없는 원시림. 거목 수백 그루, 나무 위 관측 발판과 줄다리, 쓰러진 거목, 숲속 빈터의 유리 돔 연구소 ----
    void Wild()
    {
        var white = new Color(.86f, .88f, .85f); var keep = new List<Vector3>();
        // 밀림 속 보급 캠프: 천막과 상자, 모닥불. 연구기지는 중앙 연구동 하나뿐이다
        var camps = Scatter(500, 130, c => Free(c, 40) && !NearPoints(c, 60));
        foreach (var c in camps)
        {
            keep.Add(c);
            for (int k = 0; k < 3; k++)
            {
                float a = k * 2.1f + R(0, 1); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var bs = Basis.LookingAt(d, Vector3.Up); var tent = new Color(.55f, .58f, .42f) * R(.85f, 1.1f);
                foreach (int sg in new[] { -1, 1 }) Add(c + d * 11 + bs * new Vector3(sg * 1.9f, 2, 0), new Vector3(.3f, 5.6f, 9), tent, 0, bs * new Basis(Vector3.Forward, sg * .75f));   // 맞배 천막
                Crates(c + d * 5 + bs * new Vector3(3, 0, 0), Ch(.5)); if (Ch(.7)) L(c + d * 11 + Vector3.Up * .5f, Ch(.3) ? 2 : 1); E(c + d * 17, Ch(.6) ? 6 : 2);
            }
            Glow(c + Vector3.Up * .5f, new Vector3(1.6f, 1, 1.6f), new Color(1, .6f, .2f)); for (int k = 0; k < 5; k++) { float a = k * 1.26f; Barrier(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 22, -a + Mathf.Pi / 2, 4); }
            inFacade = true; Add(c + new Vector3(14, 7, -14), new Vector3(1.2f, 14, 1.2f), Bark, 0); inFacade = false; Oct(c + new Vector3(14, 14, -14), 3.5f, .5f, new Color(.6f, .5f, .36f)); E(c + new Vector3(14, 14.6f, -14), 3);   // 망루
        }
        // 거목: 하늘을 가리는 초대형 나무 사이를 큰 나무들이 메운다
        var giants = Scatter(1500, 78, c => Free(c, 30) && !NearPoints(c, 44), null, keep, 44);
        var trees = Scatter(5000, 24, c => Free(c, 20) && !NearPoints(c, 30), null, keep, 34);
        trees.RemoveAll(c => { foreach (var g in giants) if ((g - c).Length() < 30) return true; return false; });
        var plats = new List<(Vector3 P, float R)>();
        foreach (var c in giants) { GiantTree(c, R(2, 2.7f)); float y = R(40, 70); var wood = new Color(.6f, .5f, .36f); Oct(c + Vector3.Up * y, 16, .8f, wood); plats.Add((c + Vector3.Up * (y + .8f), 15)); E(c + new Vector3(11, y + .9f, 0), 3); L(c + new Vector3(-11, y + 1.3f, 3), 2); if (Ch(.5)) L(c + new Vector3(3, y + 1.3f, -11), 3); }
        foreach (var c in trees)
        {
            float k = R(.9f, 1.55f); GiantTree(c, k);
            if (Ch(.42))
            {   // 줄기를 두른 관측 발판
                float y = R(15, 34); var wood = new Color(.6f, .5f, .36f);
                Oct(c + Vector3.Up * y, 8.5f + k, .6f, wood);
                plats.Add((c + Vector3.Up * (y + .6f), 8)); if (Ch(.5)) E(c + new Vector3(6, y + .7f, 0), Ch(.3) ? 3 : 6); if (Ch(.6)) L(c + new Vector3(-6, y + 1.1f, 2), Ch(.3) ? 2 : 1);
            }
            if (Ch(.25)) L(c + new Vector3(5 * k, .5f, 2), 1);
        }
        Link(plats, 75, 14, 2, 3.2f, new Color(.55f, .45f, .3f));
        // 쓰러진 거목: 능선처럼 걸어 오르는 길이자 긴 엄폐
        foreach (var c in Scatter(600, 60, c => Free(c, 30) && !NearPoints(c, 40), null, keep, 40))
        {
            float yaw = R(0, Mathf.Pi), len = R(34, 60); var bs = Yaw(yaw) * new Basis(Vector3.Right, R(-.12f, .12f));
            Add(c + Vector3.Up * 2.3f, new Vector3(5, 5, len), Bark * R(.8f, 1), 0, bs, skin: Surface.Limb);
            var ms = Moss * R(.9f, 1.15f); ms.A = 1; Deco(c + Vector3.Up * 4.9f, new Vector3(3.6f, .2f, len * .8f), ms, bs);
            for (int k = 0; k < 3; k++) { var d2 = bs * new Vector3(Ch(.5) ? 1 : -1, .8f, 0); Add(c + bs * new Vector3(0, 0, R(-len / 2, len / 2)) + d2 * 5 + Vector3.Up * 2, new Vector3(1.2f, 1.2f, 10), Bark, 0, Basis.LookingAt(d2.Normalized(), Vector3.Up), skin: Surface.Limb); }
            Covers.Add((c, yaw)); if (Ch(.6)) E(c + bs * new Vector3(4, 0, R(-10, 10)), 6); if (Ch(.4)) E(c + bs * new Vector3(-5, 0, R(-10, 10)), 2);
        }
        // 이끼 낀 둔덕과 바위
        for (int k = 0; k < 60; k++) { var c = new Vector3(R(-470, 470), 0, R(-470, 470)); if (!Free(c, 40) || NearPoints(c, 46)) continue; float a = R(0, Mathf.Tau); Hill(c, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), R(3, 9), Ch(.6)); }
        for (int k = 0; k < 260; k++)
        {
            var c = new Vector3(R(-480, 480), 0, R(-480, 480)); if (!Free(c, 8) || NearPoints(c, 14)) continue; var sz = new Vector3(R(2, 6), R(1.5f, 5), R(2, 6));
            Add(c + Vector3.Up * sz.Y * .35f, sz, new Color(.4f, .42f, .38f) * R(.8f, 1.1f), 0, Basis.FromEuler(new Vector3(R(-.4f, .4f), R(0, 3), R(-.4f, .4f))), skin: Surface.Rock);
            if (Ch(.25)) L(c + new Vector3(sz.X / 2 + 1, .5f, 0), 1);
        }
        // 덤불·고사리와 빛나는 버섯
        for (int k = 0; k < 1400; k++) { var c = new Vector3(DR(-490, 490), 0, DR(-490, 490)); if (!Free(c, 2)) continue; var lf = Leaf * DR(.6f, 1.1f); lf.A = 1; Deco(c + Vector3.Up * DR(.3f, .9f), new Vector3(DR(1.5f, 4), DR(.6f, 1.8f), DR(1.5f, 4)), lf, Basis.FromEuler(new Vector3(DR(-.3f, .3f), DR(0, 3), DR(-.3f, .3f))), skin: Surface.Crown); }
        for (int k = 0; k < 220; k++) { var c = new Vector3(DR(-490, 490), 0, DR(-490, 490)); if (!Free(c, 2)) continue; Glow(c + Vector3.Up * .5f, new Vector3(.5f, 1, .5f), new Color(.4f, 1, .9f), .9f); Glow(c + Vector3.Up * 1.1f, new Vector3(1.3f, .3f, 1.3f), new Color(.4f, 1, .9f), .8f); }
        // 숲을 가로지르는 얕은 개울
        Vector3 sp = new(-80, 0, -490); float sa = 1.2f;
        for (int k = 0; k < 90; k++) { sa += R(-.35f, .35f); sa = Mathf.Clamp(sa, .3f, 2.2f); var nx = sp + new Vector3(Mathf.Cos(sa), 0, Mathf.Sin(sa)) * 14; if (Mathf.Abs(nx.X) > 490 || nx.Z > 490) break; if (Free(nx, 4)) glow.Add(((sp + nx) / 2 + Vector3.Up * .12f, new Vector3(R(7, 12), .1f, 17), new Color(.45f, .75f, .85f), .55f)); sp = nx; }
        // 숲속을 떠도는 무리
        for (int k = 0; k < 70; k++) { var c = new Vector3(R(-470, 470), 0, R(-470, 470)); if (!Free(c, 12) || NearPoints(c, 50)) continue; E(c, Ch(.55) ? 2 : 6); if (Ch(.3)) E(c + Vector3.Up * R(18, 38), 0); }
    }

    // ---- 심층 주조창: 주형로에서 바퀴살처럼 뻗는 컨베이어 조립 라인, 그 위를 도는 고리 통로, 사이사이의 용광로·탱크·야적장·배관 숲 ----
    void Plant()
    {
        var steel = new Color(.4f, .39f, .37f); var belt = new Color(.16f, .16f, .17f); var warn = new Color(.85f, .68f, .1f); const int NS = 10;
        float[] sa = new float[NS];
        for (int k = 0; k < NS; k++)
        {
            float a = sa[k] = k * Mathf.Tau / NS + .2f; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var side = dir.Cross(Vector3.Up); var bs = Basis.LookingAt(dir, Vector3.Up); int n = 0;
            for (float r = CraterR + 24; r < 700; r += 16, n++)
            {
                var p = dir * r; if (!Free(p, 7) || NearPoints(p, 22)) continue;
                Add(p + Vector3.Up * 5, new Vector3(8, 1, 16.4f), belt, 0, bs);                                         // 컨베이어(올라타서 달리는 길)
                Deco(p + Vector3.Up * 5.52f, new Vector3(6.4f, .06f, 16.4f), new Color(.3f, .3f, .32f), bs);
                foreach (int sg in new[] { -1, 1 }) { Deco(p + side * sg * 4 + Vector3.Up * 5.3f, new Vector3(.3f, .9f, 16.4f), warn, bs); if (n % 2 == 0) { inFacade = true; Add(p + side * sg * 3.2f + Vector3.Up * 2.25f, new Vector3(1, 4.5f, 1), steel * .8f, 0, bs); inFacade = false; } }
                if (n % 5 == 2)
                {   // 프레스: 벨트 위에 걸친 문틀과 내려찍는 머리
                    foreach (int sg in new[] { -1, 1 }) { inFacade = true; Add(p + side * sg * 6.5f + Vector3.Up * 9, new Vector3(2.4f, 18, 3), steel, 0, bs); inFacade = false; }
                    Add(p + Vector3.Up * 17, new Vector3(15.4f, 2.4f, 4), steel * .9f, 0, bs); Add(p + Vector3.Up * 13.2f, new Vector3(6, 5, 5), new Color(.55f, .25f, .15f), 0, bs);
                    Glow(p + Vector3.Up * 10.6f, new Vector3(5, .3f, 4), new Color(1, .5f, .1f), .8f); E(p + Vector3.Up * 18.3f, 3);
                }
                else if (n % 5 == 4) { Add(p + Vector3.Up * 6.3f, new Vector3(3, 1.6f, 4), new Color(.5f, .3f, .2f), 0, bs); Glow(p + Vector3.Up * 7.2f, new Vector3(2.4f, .2f, 3.4f), new Color(1, .55f, .15f)); Covers.Add((p + Vector3.Up * 5.5f, a)); if (Ch(.5)) E(p + dir * 4 + Vector3.Up * 5.6f, 6); if (Ch(.3)) L(p - dir * 3 + Vector3.Up * 6, 1); }   // 벨트 위의 달궈진 주괴
                if (n % 6 == 3) { int sg = (n / 6) % 2 == 0 ? 1 : -1; Ramp(p + side * sg * 4 + Vector3.Up * 5.5f, p + side * sg * 17, 5, steel * .9f); }   // 벨트로 오르는 경사판
            }
        }
        // 고리 통로(16m 높이): 바퀴살 위를 넘어 한 바퀴 돈다
        foreach (float rad in new[] { 215f, 350f })
        {
            int seg = (int)(rad * Mathf.Tau / 18);
            for (int k = 0; k < seg; k++)
            {
                float a = k * Mathf.Tau / seg; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rad; if (!Free(p, 3)) continue; var tan = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); var bs = Basis.LookingAt(tan, Vector3.Up);
                Add(p + Vector3.Up * 16, new Vector3(5, .5f, rad * Mathf.Tau / seg + .6f), steel, 2, bs);
                Deco(p + Vector3.Up * 17 + bs * new Vector3(2.4f, 0, 0), new Vector3(.1f, .1f, 18), warn, bs); Deco(p + Vector3.Up * 17 + bs * new Vector3(-2.4f, 0, 0), new Vector3(.1f, .1f, 18), warn, bs);
                if (k % 3 == 0) { inFacade = true; Add(p + Vector3.Up * 7.9f, new Vector3(1, 15.8f, 1), steel * .7f, 0); inFacade = false; }
                if (k % 9 == 4) { var o = p.Normalized(); Ramp(p + o * 2.5f + Vector3.Up * 16.2f, p + o * 34, 4.5f, steel * .85f); }
                if (k % 7 == 2) E(p + Vector3.Up * 16.4f, Ch(.5) ? 6 : 3); if (k % 11 == 5) L(p + Vector3.Up * 16.8f, 2);
                if (k % 4 == 1) Glow(p + Vector3.Up * 15.6f, new Vector3(1.2f, .3f, 1.2f), new Color(1, .6f, .2f));
            }
        }
        bool OffSpoke(Vector3 c) { float a = Mathf.Atan2(c.Z, c.X), r = new Vector2(c.X, c.Z).Length(); foreach (var s in sa) if (Mathf.Abs(r * Mathf.Sin(a - s)) < 22 && Mathf.Cos(a - s) > 0) return false; return Mathf.Abs(r - 215) > 16 && Mathf.Abs(r - 350) > 16; }
        foreach (var c in Scatter(5000, 46, c => Free(c, 26) && !NearPoints(c, 36) && OffSpoke(c)))
        {
            switch (rng.Next(5))
            {
                case 0:   // 용광로: 큰 화로 몸체, 벌건 아가리, 천장까지 솟은 연통
                {
                    float yaw = rng.Next(4) * Mathf.Pi / 2; var f = Yaw(yaw) * Vector3.Forward;
                    Add(c + Vector3.Up * 10, new Vector3(22, 20, 22), new Color(.36f, .3f, .27f), 0);
                    Glow(c + f * 11.2f + Vector3.Up * 4, new Vector3(Mathf.Abs(f.X) > .5f ? .4f : 9, 6, Mathf.Abs(f.X) > .5f ? 9 : .4f), new Color(1, .45f, .1f));
                    inFacade = true; Add(c - f * 5 + Vector3.Up * (20 + (Ceil - 20) / 2), new Vector3(5, Ceil - 20, 5), new Color(.26f, .23f, .22f), 0); inFacade = false;
                    Add(c + f * 17 + Vector3.Up * .5f, new Vector3(10, 1, 10), steel, 0); E(c + f * 17 + Vector3.Up, 6); E(c + f * 22 + Vector3.Right * 6, 2); E(c + Vector3.Up * 20.2f, 3); L(c + Vector3.Up * 20.6f + Vector3.Right * 4, 2);
                    break;
                }
                case 1:   // 탱크 무리: 높이가 다른 팔각 탱크 셋과 그 사이 통로
                {
                    var tops = new List<(Vector3, float)>();
                    for (int k = 0; k < 3; k++) { float a = k * 2.1f + R(0, 1), r = R(6, 9), h = R(14, 30); var q = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 13; Oct(q, r, h, steel * R(.85f, 1.1f)); Deco(q + Vector3.Up * (h * .6f), new Vector3(r * 1.9f, 1.2f, r * 1.9f), warn, Yaw(Mathf.Pi / 8)); tops.Add((q + Vector3.Up * h, r)); if (k == 0) { E(q + Vector3.Up * (h + .2f), 3); L(q + Vector3.Up * (h + .6f) + Vector3.Right * 2, 2); } }
                    Link(tops, 30, 20, 2, 2.6f, steel * .8f); E(c, 6); L(c + new Vector3(2, .5f, 2), 1);
                    break;
                }
                case 2:   // 컨테이너 야적장: 들쭉날쭉 쌓인 미로
                {
                    for (int i = -2; i <= 2; i++) for (int j = -1; j <= 1; j++)
                    {
                        if (Ch(.25)) continue; int st = rng.Next(1, 4); var cc = new Color(R(.3f, .6f), R(.22f, .38f), R(.15f, .3f));
                        for (int y = 0; y < st; y++) Add(c + new Vector3(i * 5.4f, 1.4f + y * 2.8f, j * 13), new Vector3(2.7f, 2.8f, 9), cc * (1 - y * .08f), 0);
                    }
                    E(c + new Vector3(2.7f, 0, 6.5f), 6); E(c + new Vector3(-2.7f, 0, -6.5f), 6); if (Ch(.6)) E(c + new Vector3(8, 0, 0), 2); L(c + new Vector3(2.7f, .5f, -6.5f), 1); if (Ch(.5)) L(c + new Vector3(-8, .5f, 6.5f), 1);
                    break;
                }
                case 3:   // 배관 숲: 천장까지 선 굵은 관과 그 사이를 가로지르는 관(밟을 수 있다)
                {
                    var pc = new Color(.5f, .36f, .22f);
                    for (int k = 0; k < 8; k++) { var q = c + new Vector3(R(-15, 15), 0, R(-15, 15)); inFacade = true; Add(q + Vector3.Up * Ceil / 2, new Vector3(2, Ceil, 2), pc * R(.8f, 1.1f), 0, Yaw(Mathf.Pi / 4)); inFacade = false; Deco(q + Vector3.Up * R(6, 30), new Vector3(3, .8f, 3), steel); }
                    for (int k = 0; k < 6; k++) { bool ax = k % 2 == 0; Add(c + new Vector3(ax ? 0 : R(-12, 12), 5 + k * 4.5f, ax ? R(-12, 12) : 0), ax ? new Vector3(36, 1.6f, 1.6f) : new Vector3(1.6f, 1.6f, 36), pc * R(.8f, 1.1f), 0); }
                    E(c + Vector3.Up * R(14, 30), 0); E(c + new Vector3(6, 0, 6), 2); L(c + new Vector3(0, 5 + 4.5f * 2 + 1.3f, 0), 1);
                    break;
                }
                default: Lot(c, 28, 20, steel); E(c + new Vector3(18, 0, 0), 6); break;
            }
        }
        for (int k = 0; k < 50; k++) { var c = new Vector3(R(-470, 470), 0, R(-470, 470)); if (!Free(c, 12) || NearPoints(c, 50)) continue; E(c, Ch(.5) ? 2 : 6); if (Ch(.5)) Crates(c + new Vector3(3, 0, 1), Ch(.5)); }
    }

    // ---- 운해 기함: 크기와 방향이 제각각인 함선들이 떠 있고, 배와 배 사이를 건널판으로 잇는다 ----
    void Fleet()
    {
        deckRects.Clear(); var wood = new Color(.62f, .5f, .36f);
        var nodes = new List<Rect2> { Tower.Grow(6), new Rect2(-180, -180, 360, 360) }; deckRects.AddRange(nodes);
        var ships = new List<(Rect2 R, bool X)> { (new Rect2(-128, -442, 226, 48), true), (new Rect2(296, 394, 176, 48), true), (new Rect2(-474, 14, 176, 48), true), (new Rect2(90, -372, 38, 186), false) };
        for (int t = 0; t < 400 && ships.Count < 20; t++)
        {
            bool ax = Ch(.5); float len = R(120, 230), wid = R(34, 54); var sz = ax ? new Vector2(len, wid) : new Vector2(wid, len);
            var r = new Rect2(new Vector2(R(-476, 476 - sz.X), R(-476, 476 - sz.Y)), sz); bool bad = Roofs.Grow(14).Intersects(r) || Sewer.Grow(14).Intersects(r);
            foreach (var n in nodes) if (n.Grow(16).Intersects(r)) bad = true; foreach (var sh in ships) if (sh.R.Grow(16).Intersects(r)) bad = true;
            if (!bad) ships.Add((r, ax));
        }
        Vector2 Near(Rect2 r, Vector2 p) => new(Mathf.Clamp(p.X, r.Position.X + 3, r.End.X - 3), Mathf.Clamp(p.Y, r.Position.Y + 3, r.End.Y - 3));
        void Gang(Rect2 a, Rect2 b) { var pb = Near(b, a.GetCenter()); var pa = Near(a, pb); pb = Near(b, pa); Plank(new Vector3(pa.X, 0, pa.Y), new Vector3(pb.X, 0, pb.Y), 5, wood * .85f); }
        foreach (var (r, ax) in ships)
        {
            // 가장 가까운 두 곳과 건널판으로 잇는다
            var order = new List<Rect2>(nodes); order.Sort((x, y) => (Near(x, r.GetCenter()) - Near(r, x.GetCenter())).Length().CompareTo((Near(y, r.GetCenter()) - Near(r, y.GetCenter())).Length()));
            for (int k = 0; k < Math.Min(2, order.Count); k++) Gang(r, order[k]);
            nodes.Add(r); deckRects.Add(r); Ship(r, ax);
        }
        // 수로 지구와 포대 갑판으로 가는 건널판
        foreach (var target in new[] { Sewer, Roofs }) { var order = new List<Rect2>(nodes); order.Sort((x, y) => (Near(x, target.GetCenter()) - Near(target, x.GetCenter())).Length().CompareTo((Near(y, target.GetCenter()) - Near(target, y.GetCenter())).Length())); for (int k = 0; k < 2; k++) Gang(order[k], target); }
    }
    void Ship(Rect2 r, bool ax)
    {
        var hull = new Color(.86f, .85f, .82f) * R(.9f, 1.05f); hull.A = 1; var brass = new Color(.72f, .56f, .26f); var c = new Vector3(r.GetCenter().X, 0, r.GetCenter().Y); var wood = new Color(.62f, .5f, .36f);
        float len = ax ? r.Size.X : r.Size.Y, wid = ax ? r.Size.Y : r.Size.X; var fw = ax ? Vector3.Right : Vector3.Back; var sd = ax ? Vector3.Back : Vector3.Right;
        Vector3 P(float along, float across, float y = 0) => c + fw * along + sd * across + Vector3.Up * y;
        Vector3 S(float along, float h, float across) => ax ? new Vector3(along, h, across) : new Vector3(across, h, along);
        bool Clear(Vector3 p) => !NearPoints(p, 26);
        // 뱃머리와 고물: 좁아지는 갑판 조각
        foreach (var (o, wf, l) in new[] { (len / 2 + 7, .7f, 14f), (len / 2 + 19, .38f, 10f), (-len / 2 - 6, .8f, 12f) })
        { var q = P(o, 0); var sz = ax ? new Vector2(l, wid * wf) : new Vector2(wid * wf, l); if (Mathf.Abs(q.X) + sz.X / 2 < Half + 30 && Mathf.Abs(q.Z) + sz.Y / 2 < Half + 30) deckRects.Add(new Rect2(new Vector2(q.X, q.Z) - sz / 2, sz)); }
        // 뱃전 난간(군데군데 끊겨 있다)
        for (float a = -len / 2 + 6; a < len / 2 - 6; a += 12) foreach (int sg in new[] { -1, 1 }) if (Ch(.7)) Add(P(a, sg * (wid / 2 - .3f), .55f), S(10, 1.1f, .4f), brass, 0);
        // 고물 쪽 선교루: 층층이 물러난다
        float bx = -len * .3f; var bp = P(bx, 0);
        if (Clear(bp))
        {
            float t1 = R(7, 10), t2 = R(6, 8), t3 = R(5, 7);
            Add(P(bx, 0, t1 / 2), S(len * .26f, t1, wid * .62f), hull, 0); Add(P(bx - len * .02f, 0, t1 + t2 / 2), S(len * .18f, t2, wid * .46f), hull * .97f, 0); Add(P(bx - len * .04f, 0, t1 + t2 + t3 / 2), S(len * .1f, t3, wid * .32f), hull * .94f, 0);
            E(P(bx, 0, t1 + t2 + t3 + .2f), 3); L(P(bx + len * .1f, 0, t1 + .5f), 2); E(P(bx + len * .15f, wid * .2f), 6);
        }
        // 포탑과 화물
        for (float a = -len * .08f; a < len / 2 - 14; a += R(26, 40))
        {
            var q = P(a, R(-wid * .12f, wid * .12f)); if (!Clear(q)) continue;
            if (Ch(.5))
            {
                float yaw = (ax ? Mathf.Pi / 2 : 0) + R(-.9f, .9f) + (Ch(.5) ? Mathf.Pi : 0); var bs = Yaw(yaw);
                Oct(q, 6.5f, 3, hull * .8f); Add(q + Vector3.Up * 5, new Vector3(8, 4, 10), new Color(.4f, .42f, .45f), 0, bs);
                foreach (int sx in new[] { -1, 1 }) Add(q + bs * new Vector3(sx * 2, 5.5f, -12), new Vector3(1.1f, 1.1f, 15), new Color(.25f, .26f, .28f), 0, bs);
                if (Ch(.6)) E(q + Vector3.Up * 7.2f, 3); E(q + sd * 9, 6);
            }
            else
            {
                for (int k = 0; k < 6; k++) { var o = q + new Vector3(R(-7, 7), 0, R(-7, 7)); int st = rng.Next(1, 3); for (int y = 0; y < st; y++) Add(o + Vector3.Up * (1.1f + y * 2.2f), new Vector3(2.4f, 2.2f, 2.4f), new Color(.55f, .42f, .25f) * R(.8f, 1.1f), 0, Yaw(R(0, .4f))); }
                E(q + fw * 3, 6); if (Ch(.5)) E(q - fw * 4 + sd * 3, 2); L(q + new Vector3(1.5f, .5f, 1.5f), 1); L(q + new Vector3(-8.5f, .5f, 2), 1); if (Ch(.5)) L(q + new Vector3(3, .5f, -8.5f), 2);
            }
        }
        // 돛대와 망루, 선체를 띄우는 기낭
        var mp = P(len * .12f, 0); if (Clear(mp)) { inFacade = true; Add(mp + Vector3.Up * 17, new Vector3(1.6f, 34, 1.6f), new Color(.4f, .3f, .2f), 0); inFacade = false; Oct(mp + Vector3.Up * 24, 3.2f, .5f, wood); if (Ch(.5)) L(mp + new Vector3(1.8f, 25, 0), 2); E(mp + new Vector3(-1.6f, 24.6f, 0), 0); }
        var bal = new Color(.92f, .88f, .78f) * R(.85f, 1); bal.A = 1;
        if (AfterRain.Detailed)
            Deco(P(0, 0, 62), S(len * .95f, 22, wid * .95f), bal, skin: Surface.Bladder);
        else
        {
            Deco(P(0, 0, 62), S(len * .8f, 20, wid * .9f), bal);
            Deco(P(0, 0, 62), S(len * .95f, 12, wid * .6f), bal * .95f);
        }
        Deco(P(0, 0, 51), S(len * .5f, 2, wid * .3f), brass);
        foreach (int s1 in new[] { -1, 1 }) foreach (int s2 in new[] { -1, 1 }) Deco(P(s1 * len * .3f, s2 * wid * .4f, 26), new Vector3(.25f, 52, .25f), new Color(.3f, .25f, .2f), skin: Surface.Rigging);
        Deco(P(-len / 2 - 14, 0, 5), S(3, 14, .6f), brass);   // 고물의 키
        var bow = P(len / 2 - 6, 0); if (Clear(bow)) { Crates(bow, true); L(bow + new Vector3(2, .5f, 2), 1); if (Ch(.6)) E(bow - fw * 6, 6); L(P(-len / 2 + 5, wid * .3f, .5f), 1); }
    }

    // ---- 1구역: 숲은 속이 찬 거대 고목과 그것을 둘러싼 연구 탑, 공장은 계단식 관제 탑, 비공정은 기함의 함교 성채 ----
    void Zone1()
    {
        var cz = ZoneCenter(1); Exits[0] = (ExitNames[Map][0], ExitAnchor(0));
        var dirs = new[] { Vector3.Right, Vector3.Back, Vector3.Left, Vector3.Forward };
        if (Map == 1) ForestBase(cz);
        else if (Map == 2)
        {
            var steel = new Color(.34f, .33f, .32f); var warn = new Color(.85f, .68f, .1f);
            for (int t = 0; t < 5; t++)
            {   // 계단식 관제 탑: 층마다 28m 폭 테라스, 사방에 엇갈린 경사로
                float half = 150 - t * 28, y0 = t * 15, yt = y0 + 15; inFacade = true; Add(cz + Vector3.Up * (y0 + 7.5f), new Vector3(half * 2, 15, half * 2), steel * (1 - t * .04f), 0); inFacade = false;
                for (int k = 0; k < 4; k++)
                {
                    var d = dirs[k]; var sd = d.Cross(Vector3.Up); float off = ((t + k) % 2 == 0 ? 1 : -1) * half * .45f;
                    var top = cz + d * half + sd * off + Vector3.Up * yt; Ramp(top, top + d * 27 - Vector3.Up * 15, 9, steel * 1.15f);
                    Deco(cz + d * (half + .1f) + Vector3.Up * (y0 + 13.6f), Mathf.Abs(d.X) > .5f ? new Vector3(.2f, 1.4f, half * 2) : new Vector3(half * 2, 1.4f, .2f), warn);
                    for (int m = 0; m < 5; m++) Glow(cz + d * (half + .2f) + sd * R(-half * .9f, half * .9f) + Vector3.Up * (y0 + R(4, 11)), Mathf.Abs(d.X) > .5f ? new Vector3(.3f, .8f, R(3, 8)) : new Vector3(R(3, 8), .8f, .3f), new Color(1, .6f, .2f));
                    if (t == 4) continue;
                    for (int m = 0; m < 4; m++)
                    {   // 테라스 위 설비: 탱크·상자·제어반
                        var q = cz + d * (half - 14) + sd * R(-half + 20, half - 20) + Vector3.Up * yt;
                        switch (rng.Next(3)) { case 0: Oct(q, R(3.5f, 5), R(6, 11), steel * 1.3f); break; case 1: Add(q + Vector3.Up * 1.4f, new Vector3(2.7f, 2.8f, 9), new Color(R(.3f, .6f), R(.22f, .38f), .2f), 0, Yaw(R(0, 3))); break; default: Add(q + Vector3.Up * 1.6f, new Vector3(6, 3.2f, 2), steel * 1.5f, 0, Yaw(R(0, 3))); Glow(q + Vector3.Up * 2.2f, new Vector3(4, 1, 2.1f), new Color(.4f, .9f, 1), .6f); break; }
                        if (Ch(.5)) E(q + sd * 5, Ch(.55) ? 6 : Ch(.5) ? 3 : 2); if (Ch(.3)) L(q - sd * 4 + Vector3.Up * .5f, t >= 2 ? 2 : 1);
                    }
                }
                if (t == 2 || t == 3) { var d = dirs[rng.Next(4)]; var g = cz + d * (half - 14) + Vector3.Up * yt; L(g + new Vector3(-3, .5f, 0), 3); L(g + new Vector3(3, .5f, 0), 3); E(g + new Vector3(-9, 1.2f, -9), 3); E(g + new Vector3(9, 1.2f, 9), 3); E(g + new Vector3(-8, 0, 8), 2); Glow(g + Vector3.Up * 7, new Vector3(16, .4f, 16), new Color(1, .25f, .2f), .5f); }
            }
            var topC = cz + Vector3.Up * 75; Add(topC + Vector3.Up * 6, new Vector3(34, 12, 34), steel * 1.2f, 0);
            foreach (var d in dirs) Glow(topC + d * 17.2f + Vector3.Up * 7, Mathf.Abs(d.X) > .5f ? new Vector3(.3f, 4, 26) : new Vector3(26, 4, .3f), new Color(.5f, .95f, 1), .8f);
            for (int k = 0; k < 4; k++) { float a = k * Mathf.Pi / 2 + .8f; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 27; L(topC + o + Vector3.Up * .5f, 3); E(topC - o * .9f, k % 2 == 0 ? 3 : 2); }
            E(cz + new Vector3(0, 15, 136), 4);
            for (int k = 0; k < 8; k++) { var q = cz + new Vector3(R(-140, 140), 0, R(-140, 140)); float m = Mathf.Max(Mathf.Abs(q.X - cz.X), Mathf.Abs(q.Z - cz.Z)); inFacade = true; if (m < 120) Add(q + Vector3.Up * (Ceil + 75) / 2 + Vector3.Up * 0, new Vector3(1.6f, Ceil - 75, 1.6f), new Color(.5f, .36f, .22f), 0); inFacade = false; }
        }
        else
        {
            var hull = new Color(.86f, .85f, .82f); var brass = new Color(.72f, .56f, .26f); var dark = new Color(.25f, .26f, .28f);
            float[] hw = { 55, 40, 26, 13 }, th = { 14, 12, 12, 14 }; float y = 0;
            for (int t = 0; t < 4; t++)
            {   // 함교 성채: 층층이 물러나는 네 단. 단마다 지붕이 회랑이고 경사로로 오른다
                var c = cz + new Vector3(0, y + th[t] / 2, t * 6); Add(c, new Vector3(hw[t] * 2, th[t], hw[t] * 2), hull * (1 - t * .03f), 0);
                var d = dirs[t % 4]; var sd = d.Cross(Vector3.Up); var top = cz + new Vector3(0, y + th[t], t * 6) + d * hw[t] + sd * (hw[t] * .5f); Ramp(top, top + d * (th[t] * 1.8f) - Vector3.Up * th[t], 7, hull * .8f);
                var top2 = cz + new Vector3(0, y + th[t], t * 6) - d * hw[t] - sd * (hw[t] * .5f); Ramp(top2, top2 - d * (th[t] * 1.8f) - Vector3.Up * th[t], 7, hull * .8f);
                y += th[t];
                for (int k = 0; k < 4 - t; k++) { float a = R(0, Mathf.Tau); var q = cz + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (hw[t] - 6) + new Vector3(0, y, t * 6); if (t < 3 && new Vector2(q.X - cz.X, q.Z - cz.Z - (t + 1) * 6).Length() < hw[t + 1] + 3) q += (q - cz) with { Y = 0 } * .05f; E(q, Ch(.5) ? 6 : Ch(.5) ? 3 : 2); if (Ch(.6)) L(q + new Vector3(2, .5f, 0), t >= 2 ? 2 : 1); }
                if (t == 1) { var g = cz + new Vector3(-hw[t] + 7, y, t * 6); L(g + new Vector3(0, .5f, -3), 3); L(g + new Vector3(0, .5f, 3), 3); E(g + new Vector3(0, 1.2f, -10), 3); E(g + new Vector3(0, 0, 10), 2); }
            }
            var topC = cz + new Vector3(0, y, 18); for (int k = 0; k < 3; k++) L(topC + new Vector3(k * 4 - 4, .5f, 0), 3); E(topC + new Vector3(0, 0, 6), 3); E(topC + new Vector3(6, 0, -6), 2);
            foreach (int sg in new[] { -1, 1 })
            {   // 함교 날개와 굴뚝, 주포탑
                Add(cz + new Vector3(sg * 75, 37.5f, 12), new Vector3(100, 1, 9), hull * .9f, 2); E(cz + new Vector3(sg * 120, 38, 12), 3); L(cz + new Vector3(sg * 115, 38.5f, 14), 2);
                inFacade = true; Add(cz + new Vector3(sg * 123, 18.5f, 12), new Vector3(2, 37, 2), dark, 0); inFacade = false;
                var fq = cz + new Vector3(sg * 30, 0, 100); Oct(fq, 10, 58, dark); Deco(fq + Vector3.Up * 50, new Vector3(19.5f, 5, 19.5f), new Color(.8f, .2f, .15f)); Deco(fq + Vector3.Up * 50, new Vector3(19.5f, 5, 19.5f), new Color(.8f, .2f, .15f), Yaw(Mathf.Pi / 4));
                foreach (int sz in new[] { -1, 1 })
                {
                    var q = cz + new Vector3(sg * 115, 0, sz * 110); var bs = Yaw(sz > 0 ? Mathf.Pi : 0) * Yaw(sg * -.5f);
                    Oct(q, 17, 5, hull * .8f); Add(q + Vector3.Up * 9, new Vector3(20, 8, 26), new Color(.4f, .42f, .45f), 0, bs);
                    foreach (int sx in new[] { -1, 0, 1 }) Add(q + bs * new Vector3(sx * 6, 10, -32), new Vector3(2.4f, 2.4f, 42), dark, 0, bs);
                    E(q + Vector3.Up * 13.2f, 3); E(q + new Vector3(-sg * 22, 0, 0), 6); L(q + new Vector3(-sg * 20, .5f, 4), 2);
                }
            }
            E(cz + new Vector3(0, 0, -112), 4);
            for (int k = 0; k < 40; k++) { var q = cz + new Vector3(R(-150, 150), 0, R(-150, 150)); if (Mathf.Max(Mathf.Abs(q.X - cz.X), Mathf.Abs(q.Z - cz.Z)) < 82) continue; Crates(q, Ch(.5)); if (Ch(.3)) E(q + new Vector3(3, 0, 0), Ch(.6) ? 6 : 2); if (Ch(.2)) L(q + new Vector3(-2.5f, .5f, 0), 1); }
            foreach (var d in dirs) for (float a = -140; a <= 140; a += 20) if (Ch(.75)) Add(cz + d * 164 + d.Cross(Vector3.Up) * a + Vector3.Up * .55f, Mathf.Abs(d.X) > .5f ? new Vector3(.4f, 1.1f, 16) : new Vector3(16, 1.1f, .4f), brass, 0);
        }
    }

    // ---- 숲의 중앙 연구동: 밀림에 삼켜진 2층짜리 대형 연구기지. 십자 복도와 가운데 반응로를 축으로 종류가 다른 방들이 붙어 있다 ----
    public static readonly string[] RoomNames = { "복도", "반응로", "격납고", "대온실", "표본 보관소", "서버실", "실험실", "창고", "숙소", "통제실", "금고", "식당" };
    static int[,,] roomKind; static Vector3 roomOrg;
    public static string RoomAt(Vector3 p)
    {
        if (Map != 1 || roomKind == null) return null; int i = Mathf.FloorToInt((p.X - roomOrg.X) / 40), j = Mathf.FloorToInt((p.Z - roomOrg.Z) / 40), f = p.Y < 15.4f ? 0 : 1;
        return i < 0 || j < 0 || i > 6 || j > 6 || p.Y < -1 || p.Y > 31.5f ? null : RoomNames[roomKind[i, j, f]];
    }
    void ForestBase(Vector3 cz)
    {
        const float cell = 40, fh = 16; const int n = 7; float x0 = cz.X - n * cell / 2, z0 = cz.Z - n * cell / 2;
        var wall = new Color(.84f, .86f, .83f); var slab = new Color(.6f, .63f, .62f); var dark = new Color(.3f, .33f, .34f);
        Vector3 Cc(int i, int j, float y) => new(x0 + (i + .5f) * cell, y, z0 + (j + .5f) * cell);
        // 방 배정: kind[i,j,f], id[i,j](2x2 큰 방은 같은 id)
        var kind = new int[n, n, 2]; var id = new int[n, n]; var big = new bool[n, n]; int nid = 1;
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { id[i, j] = nid++; if (i == 3 || j == 3) kind[i, j, 0] = kind[i, j, 1] = 0; }
        kind[3, 3, 0] = kind[3, 3, 1] = 1; big[3, 3] = true;
        var bigKinds = new List<int> { 2, 3, 4, 5 }; var small = new List<int> { 9, 10, 6, 7, 8, 11, 6, 7, 8, 11, 6, 7, 6, 8, 7, 11, 6, 7, 8, 6 }; var small2 = new List<int> { 6, 8, 7, 11, 8, 6, 9, 8, 7, 6, 8, 11, 6, 7, 8, 6, 8, 7, 6, 8 };
        for (int k = bigKinds.Count - 1; k > 0; k--) { int m = rng.Next(k + 1); (bigKinds[k], bigKinds[m]) = (bigKinds[m], bigKinds[k]); }
        for (int k = small.Count - 1; k > 0; k--) { int m = rng.Next(k + 1); (small[k], small[m]) = (small[m], small[k]); }
        int si = 0; var bigC = new List<(Vector3 C, int K)>();
        for (int q = 0; q < 4; q++)
        {
            int qi = q % 2, qj = q / 2, oi = qi * 4, oj = qj * 4, bi = qi == 0 ? 0 : 5, bj = qj == 0 ? 0 : 5, bid = nid++;   // 큰 방은 바깥 모서리 2x2
            for (int i = oi; i < oi + 3; i++) for (int j = oj; j < oj + 3; j++)
            {
                if (i >= bi && i <= bi + 1 && j >= bj && j <= bj + 1) { kind[i, j, 0] = kind[i, j, 1] = bigKinds[q]; id[i, j] = bid; big[i, j] = true; }
                else { kind[i, j, 0] = small[si]; kind[i, j, 1] = small2[si]; si++; }
            }
            bigC.Add((new Vector3(x0 + (bi + 1) * cell, 0, z0 + (bj + 1) * cell), bigKinds[q]));
        }
        roomKind = kind; roomOrg = new Vector3(x0, 0, z0);
        Add(cz + Vector3.Up * .05f, new Vector3(n * cell, .3f, n * cell), new Color(.5f, .53f, .54f), 1);   // 기지 바닥
        bool In(int i, int j) => i >= 0 && j >= 0 && i < n && j < n;
        bool stair(int i, int j) => (i == 3 && (j == 1 || j == 5)) || (j == 3 && (i == 1 || i == 5));
        bool roofStair(int i, int j) => (i == 3 && (j == 2 || j == 4)) || (j == 3 && (i == 2 || i == 4));
        var typeLight = new[] { new Color(.8f, .9f, 1), new Color(.3f, 1, .8f), new Color(1, .8f, .4f), new Color(.5f, 1, .5f), new Color(.4f, 1, .9f), new Color(.3f, .5f, 1), new Color(.9f, .95f, 1), new Color(1, .85f, .6f), new Color(1, .9f, .75f), new Color(.5f, .8f, 1), new Color(1, .25f, .2f), new Color(1, .95f, .8f) };
        // 벽 한 면: door 폭만큼 가운데를 뚫는다(0이면 막힌 벽, 음수면 벽 없음)
        void Wall(Vector3 mid, bool alongX, float y, float h, float door)
        {
            if (door < 0) return;
            if (door == 0) { Add(mid + Vector3.Up * (y + h / 2), alongX ? new Vector3(cell, h, 1.6f) : new Vector3(1.6f, h, cell), wall, 1); return; }
            float seg = (cell - door) / 2; foreach (int sg in new[] { -1, 1 }) { var o = (alongX ? Vector3.Right : Vector3.Back) * sg * (door / 2 + seg / 2); Add(mid + o + Vector3.Up * (y + h / 2), alongX ? new Vector3(seg, h, 1.6f) : new Vector3(1.6f, h, seg), wall, 1); }
            if (h > 11) Add(mid + Vector3.Up * (y + h - (h - 10) / 2), alongX ? new Vector3(door, h - 10, 1.6f) : new Vector3(1.6f, h - 10, door), wall * .9f, 1);   // 문 위 상인방
            Deco(mid + Vector3.Up * (y + 10.2f), alongX ? new Vector3(door + 1, .5f, 2) : new Vector3(2, .5f, door + 1), new Color(.9f, .7f, .15f));
        }
        bool vaultDoor = false;
        for (int f = 0; f < 2; f++)
        {
            float y = f * fh;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    int k = kind[i, j, f]; var c = Cc(i, j, y);
                    // 바닥판(2층)과 지붕
                    if (f == 1 && !big[i, j] && !stair(i, j)) Add(c - Vector3.Up * .5f, new Vector3(cell, 1, cell), slab, 1);
                    if (f == 1 && !(k == 3) && !(k == 1) && !roofStair(i, j) && !(big[i, j] && Ch(.12))) Add(c + Vector3.Up * (fh - .5f), new Vector3(cell, 1, cell), slab * .9f, 1);
                    if (k == 3 && f == 1) { Deco(c + Vector3.Up * (fh - .3f), new Vector3(cell, .3f, 1), dark); Deco(c + Vector3.Up * (fh - .3f), new Vector3(1, .3f, cell), dark); }   // 온실 지붕은 뼈대만 남았다
                    if (!big[i, j] || f == 0) Glow(c + Vector3.Up * (fh - 1.4f), new Vector3(12, .3f, .8f), typeLight[k], .9f);
                    // 벽: +X, +Z 이웃과의 경계, 그리고 바깥 가장자리
                    for (int side = 0; side < 4; side++)
                    {
                        int di = side == 0 ? 1 : side == 1 ? -1 : 0, dj = side == 2 ? 1 : side == 3 ? -1 : 0, ni = i + di, nj = j + dj; bool ax = dj != 0;
                        var mid = c + new Vector3(di, 0, dj) * (cell / 2);
                        if (!In(ni, nj))
                        {   // 외벽: 복도 끝은 정문, 격납고는 큰 문, 나머지는 가끔 뿌리가 뚫고 들어온 구멍
                            float door = k == 0 && f == 0 ? 22 : k == 2 && f == 0 ? 30 : Ch(.1) ? 16 : 0;
                            if (k == 2 && f == 1) door = -1;
                            Wall(mid, ax, y, fh, door);
                            if (door == 16) { var bs = Basis.LookingAt(new Vector3(di, 0, dj), Vector3.Up) * new Basis(Vector3.Right, -.5f); Add(mid + Vector3.Up * (y + 4) + new Vector3(di, 0, dj) * 6, new Vector3(4, 4, 26), Bark, 0, bs); }
                            continue;
                        }
                        if (side == 1 || side == 3) continue;                     // 안쪽 경계는 한 번만
                        if (id[i, j] == id[ni, nj]) continue;                     // 같은 큰 방 안
                        int nk = kind[ni, nj, f]; float dw = 14;
                        if (k == 10 || nk == 10) { if (f == 0 && !vaultDoor && (k == 0 || nk == 0 || Ch(.5))) { vaultDoor = true; dw = 7; } else dw = 0; }   // 금고: 문은 하나뿐
                        else if ((big[i, j] || big[ni, nj]) && f == 1) dw = 20;   // 큰 방을 내려다보는 2층 창
                        else if (k != 0 && nk != 0 && Ch(.35)) dw = 0;
                        Wall(mid, ax, y, fh - 1, dw);
                        if ((big[i, j] || big[ni, nj]) && f == 1) Add(mid + Vector3.Up * (y + .55f), ax ? new Vector3(20, 1.1f, .5f) : new Vector3(.5f, 1.1f, 20), dark, 1);   // 창 난간
                    }
                    if (f == 0 && k == 10 && !vaultDoor && i == n - 1) { }
                    // 계단(경사로)
                    if (f == 0 && stair(i, j)) { var d = i == 3 ? new Vector3(0, 0, j < 3 ? 1 : -1) : new Vector3(i < 3 ? 1 : -1, 0, 0); var sdv = d.Cross(Vector3.Up); Ramp(c + d * 19.5f + sdv * 9 + Vector3.Up * 15.5f, c - d * 16 + sdv * 9, 12, slab * 1.1f); Add(c - sdv * 10 + Vector3.Up * 15.5f, Mathf.Abs(d.X) > .5f ? new Vector3(cell, 1, 18) : new Vector3(18, 1, cell), slab, 1); }
                    if (f == 1 && roofStair(i, j)) { var d = i == 3 ? new Vector3(0, 0, j < 3 ? 1 : -1) : new Vector3(i < 3 ? 1 : -1, 0, 0); var sdv = d.Cross(Vector3.Up); Ramp(c + d * 19.5f - sdv * 9 + Vector3.Up * (fh - .2f), c - d * 16 - sdv * 9, 12, slab * 1.1f); Add(c + sdv * 10 + Vector3.Up * (fh - .5f), Mathf.Abs(d.X) > .5f ? new Vector3(cell, 1, 18) : new Vector3(18, 1, cell), slab * .9f, 1); }
                    if (big[i, j] || (k == 0 && (stair(i, j) || (f == 1 && roofStair(i, j))))) continue;
                    Furnish(k, c, f);
                }
        }
        foreach (var (c, k) in bigC) FurnishBig(k, c);
        // 반응로: 2층 높이로 뚫린 가운데 방. 빛나는 노심 기둥과 2층 고리 통로
        var core = Cc(3, 3, 0); Oct(core, 6, 31, new Color(.2f, .3f, .3f)); Glow(core + Vector3.Up * 15, new Vector3(9, 26, 9), new Color(.3f, 1, .8f), .35f); Oct(core, 11, 1.2f, dark);
        foreach (int sg in new[] { -1, 1 }) { Add(core + new Vector3(sg * 16, fh - .5f, 0), new Vector3(8, 1, cell), slab, 1); Add(core + new Vector3(0, fh - .5f, sg * 16), new Vector3(24, 1, 8), slab, 1); }
        E(core + new Vector3(13, 0, 13), 4); for (int k = 0; k < 4; k++) { float a = k * Mathf.Pi / 2 + .8f; L(core + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 14 + Vector3.Up * .5f, 3); }
        E(core + new Vector3(-16, fh, 0), 3); E(core + new Vector3(16, fh, 0), 3);
        // 옥상: 난간, 헬리패드, 통신탑, 지붕을 덮은 덩굴과 나무
        float ry = fh * 2, half = n * cell / 2;
        foreach (var d in new[] { Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward }) for (float a = -half + 20; a < half; a += 40) if (Ch(.8)) Add(cz + d * (half - .5f) + d.Cross(Vector3.Up) * a + Vector3.Up * (ry + .6f), Mathf.Abs(d.X) > .5f ? new Vector3(1, 1.2f, 36) : new Vector3(36, 1.2f, 1), wall * .9f, 1);
        var pad = Cc(5, 1, ry); Deco(pad + Vector3.Up * .05f, new Vector3(22, .1f, 22), new Color(.25f, .27f, .28f)); Deco(pad + Vector3.Up * .12f, new Vector3(12, .1f, 2), new Color(.9f, .8f, .2f)); foreach (int sg in new[] { -1, 1 }) Deco(pad + new Vector3(sg * 5, .12f, 0), new Vector3(2, .1f, 12), new Color(.9f, .8f, .2f));
        var ant = Cc(1, 5, ry); inFacade = true; Add(ant + Vector3.Up * 20, new Vector3(2, 40, 2), dark, 0); inFacade = false; Glow(ant + Vector3.Up * 41, new Vector3(3, 2, 3), ZoneCol[1]); Oct(ant, 5, 3, wall * .8f);
        for (int k = 0; k < 22; k++) { var q = cz + new Vector3(R(-half + 6, half - 6), ry, R(-half + 6, half - 6)); if (Zone(q) != 1) continue; if (k % 3 == 0) Tree(q, R(1.6f, 3)); else { var ms = Moss * R(.85f, 1.15f); ms.A = 1; Deco(q + Vector3.Up * .06f, new Vector3(R(8, 22), .12f, R(8, 22)), ms); } if (k % 4 == 1) E(q, Ch(.5) ? 6 : 0); if (k % 5 == 2) L(q + Vector3.Up * .5f, 1); }
        for (int k = 0; k < 26; k++)
        {   // 외벽을 타고 넘는 굵은 뿌리와 덩굴 장막
            var d = new[] { Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward }[k % 4]; var sdv = d.Cross(Vector3.Up); float a = R(-half + 8, half - 8); var top = cz + d * (half + 1.5f) + sdv * a + Vector3.Up * ry;
            if (k % 2 == 0) { var bs = Basis.LookingAt((d * .35f + Vector3.Down).Normalized(), sdv) ; Add(top + (d * .35f + Vector3.Down).Normalized() * 17, new Vector3(R(2.5f, 4), R(2.5f, 4), 36), Bark * R(.85f, 1.05f), 0, bs); }
            else { var iv = Ivy * R(.8f, 1.15f); iv.A = 1; float len = R(10, 28); Deco(top + d * .4f + Vector3.Down * len / 2, Mathf.Abs(d.X) > .5f ? new Vector3(.3f, len, R(6, 16)) : new Vector3(R(6, 16), len, .3f), iv); }
        }
        // 기지 둘레: 무너진 울타리와 모서리 망루
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) { var q = cz + new Vector3(sx * (half + 12), 0, sz * (half + 12)); Oct(q, 4, 24, wall * .85f); Oct(q + Vector3.Up * 24, 7, .8f, dark); E(q + Vector3.Up * 25, 3); }
    }
    // 작은 방(40x40x16) 꾸미기. c = 방 바닥 한가운데
    void Furnish(int k, Vector3 c, int f)
    {
        var steel = new Color(.5f, .52f, .54f); var dark = new Color(.22f, .24f, .26f);
        switch (k)
        {
            case 0: if (Ch(.4)) Crates(c + new Vector3(R(-12, 12), 0, R(-12, 12)), Ch(.4)); if (Ch(.35)) E(c + new Vector3(R(-8, 8), 0, R(-8, 8)), Ch(.6) ? 2 : 6); break;   // 복도
            case 6:   // 실험실: 긴 실험대와 화면
                for (int r = -1; r <= 1; r++) { Add(c + new Vector3(0, .7f, r * 10), new Vector3(22, 1.4f, 2.4f), steel, 1); for (int m = 0; m < 3; m++) if (Ch(.6)) Glow(c + new Vector3(-8 + m * 8, 2.2f, r * 10), new Vector3(2.4f, 1.4f, .2f), new Color(.4f, .9f, 1), .8f); }
                E(c + new Vector3(13, 0, 5), 6); if (Ch(.5)) E(c + new Vector3(-13, 0, -5), 2); L(c + new Vector3(-6, 1.9f, 10), Ch(.4) ? 2 : 1); if (Ch(.5)) L(c + new Vector3(8, 1.9f, -10), 1); break;
            case 7:   // 창고: 선반과 쌓인 상자
                for (int r = -1; r <= 1; r += 2) { Add(c + new Vector3(r * 11, 4, 0), new Vector3(3, 8, 26), dark, 1); for (int m = 0; m < 3; m++) Deco(c + new Vector3(r * 11, 2 + m * 2.6f, 0), new Vector3(3.3f, .2f, 26.3f), steel); }
                for (int m = 0; m < 5; m++) Crates(c + new Vector3(R(-5, 5), 0, R(-13, 13)), Ch(.6)); L(c + new Vector3(0, .5f, 12), 1); L(c + new Vector3(0, .5f, -12), Ch(.3) ? 2 : 1); if (Ch(.6)) E(c + new Vector3(0, 0, 3), 2); break;
            case 8:   // 숙소: 칸막이 침상
                for (int r = -1; r <= 1; r += 2) for (int m = -1; m <= 1; m++) { var q = c + new Vector3(r * 11, 0, m * 11); Add(q + new Vector3(0, 1.4f, 5), new Vector3(10, 2.8f, .5f), new Color(.75f, .76f, .72f), 1); Add(q + new Vector3(0, .5f, 0), new Vector3(8, 1, 3), new Color(.4f, .5f, .6f), 1); }
                if (Ch(.5)) E(c, 6); L(c + new Vector3(11, 1.5f, 0), 1); break;
            case 9:   // 통제실: 반원형 조작대와 큰 화면
                for (int m = -3; m <= 3; m++) { float a = m * .38f; Add(c + new Vector3(Mathf.Sin(a) * 12, .8f, 4 - Mathf.Cos(a) * 12), new Vector3(4.2f, 1.6f, 1.8f), dark, 1, Yaw(-a)); Glow(c + new Vector3(Mathf.Sin(a) * 12, 1.8f, 4 - Mathf.Cos(a) * 12), new Vector3(3, .3f, 1.2f), new Color(.4f, .9f, 1)); }
                Glow(c + new Vector3(0, 8, -18.5f), new Vector3(24, 8, .3f), new Color(.3f, .7f, 1), .7f); L(c + new Vector3(-3, .5f, 8), 3); L(c + new Vector3(3, .5f, 8), 3); E(c + new Vector3(-12, 1.2f, 12), 3); E(c + new Vector3(12, 1.2f, 12), 3); E(c + new Vector3(0, 0, -2), 6); break;
            case 10:  // 금고: 두꺼운 보관함과 경비
                for (int m = -1; m <= 1; m++) { Add(c + new Vector3(m * 9, 3, -15), new Vector3(6, 6, 4), dark, 1); Glow(c + new Vector3(m * 9, 3, -12.9f), new Vector3(1, 1, .2f), new Color(1, .3f, .2f)); L(c + new Vector3(m * 9, .5f, -10), 3); }
                E(c + new Vector3(-12, 1.2f, 8), 3); E(c + new Vector3(12, 1.2f, 8), 3); E(c + new Vector3(-5, 0, 0), 2); E(c + new Vector3(5, 0, 0), 2); break;
            case 11:  // 식당: 긴 식탁과 배식대
                for (int r = -1; r <= 1; r += 2) { Add(c + new Vector3(r * 8, .6f, 3), new Vector3(4, 1.2f, 20), new Color(.7f, .68f, .6f), 1); }
                Add(c + new Vector3(0, .9f, -15), new Vector3(26, 1.8f, 3), steel, 1); if (Ch(.6)) E(c + new Vector3(0, 0, 4), 6); if (Ch(.5)) L(c + new Vector3(4, 2.3f, -15), 1); break;
        }
    }
    // 큰 방(80x80x32) 꾸미기. c = 방 바닥 한가운데
    void FurnishBig(int k, Vector3 c)
    {
        var steel = new Color(.5f, .52f, .54f); var dark = new Color(.22f, .24f, .26f);
        // 벽을 따라 도는 2층 높이 점검 통로
        foreach (int sg in new[] { -1, 1 }) { Add(c + new Vector3(sg * 34, 15.5f, 0), new Vector3(8, 1, 60), steel * .8f, 1); Add(c + new Vector3(0, 15.5f, sg * 34), new Vector3(60, 1, 8), steel * .8f, 1); }
        switch (k)
        {
            case 2:   // 격납고: 버려진 수송기 두 대와 정비대
                foreach (int sg in new[] { -1, 1 })
                {
                    var q = c + new Vector3(sg * 17, 0, 0); var bs = Yaw(sg * .15f);
                    Add(q + Vector3.Up * 4, new Vector3(9, 5, 26), new Color(.55f, .6f, .58f), 1, bs); Add(q + bs * new Vector3(0, 5, 2), new Vector3(30, 1, 7), new Color(.5f, .55f, .53f), 1, bs); Add(q + bs * new Vector3(0, 8, 11), new Vector3(1, 6, 5), new Color(.5f, .55f, .53f), 1, bs);
                    foreach (int s2 in new[] { -1, 1 }) Add(q + bs * new Vector3(s2 * 3, .9f, -6), new Vector3(1, 1.8f, 1), dark, 1);
                    L(q + bs * new Vector3(6, .5f, -10), 2); E(q + bs * new Vector3(-7, 0, 8), 6);
                }
                for (int m = 0; m < 6; m++) Crates(c + new Vector3(R(-30, 30), 0, R(22, 32)), Ch(.6)); E(c + new Vector3(34, 16, 0), 3); E(c + new Vector3(-34, 16, 10), 3); E(c + new Vector3(0, 0, -20), 2); E(c + new Vector3(4, 0, 24), 2); L(c + new Vector3(-30, .5f, 28), 2); L(c + new Vector3(30, 16.5f, -30), 2); break;
            case 3:   // 대온실: 지붕을 뚫고 자란 나무, 화단, 연못
                GiantTree(c + new Vector3(8, 0, -6), .95f);
                for (int m = 0; m < 7; m++) { float a = m * .9f; var q = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(18, 30); Tree(q, R(1.8f, 3.2f)); var pl = Moss * R(.9f, 1.2f); pl.A = 1; Add(q + Vector3.Up * .6f, new Vector3(7, 1.2f, 7), pl, 1, Yaw(R(0, 1))); }
                Glow(c + new Vector3(-16, .15f, 14), new Vector3(16, .1f, 12), new Color(.4f, .8f, .9f), .6f); for (int m = 0; m < 3; m++) E(c + new Vector3(R(-25, 25), 0, R(-25, 25)), 2); E(c + new Vector3(0, 22, 12), 0); E(c + new Vector3(-12, 26, -12), 0);
                L(c + new Vector3(-28, .5f, -28), 2); L(c + new Vector3(26, .5f, 24), 2); L(c + new Vector3(-20, 1.7f, 22), 1); L(c + new Vector3(12, .5f, -2), 1); break;
            case 4:   // 표본 보관소: 줄지어 선 배양조. 몇 개는 깨져 있다
                for (int r = -2; r <= 2; r++) for (int m = -1; m <= 1; m++)
                {
                    var q = c + new Vector3(r * 13, 0, m * 18); bool broken = Ch(.25); float h = broken ? R(3, 7) : 14;
                    Oct(q, 3.6f, 1.2f, dark); inFacade = true; Add(q + Vector3.Up * (1.2f + h / 2), new Vector3(5.6f, h, 5.6f), new Color(.45f, .75f, .65f), 1, Yaw(Mathf.Pi / 4)); inFacade = false;
                    if (!broken) { Glow(q + Vector3.Up * 8, new Vector3(3, 11, 3), new Color(.4f, 1, .7f), .5f); Oct(q + Vector3.Up * 15.2f, 3.6f, 1, dark); }
                }
                E(c + new Vector3(-6.5f, 0, 9), 6); E(c + new Vector3(6.5f, 0, -9), 6); E(c + new Vector3(19.5f, 0, 9), 2); E(c + new Vector3(-34, 16, -20), 3); E(c + new Vector3(0, 20, 0), 1);
                L(c + new Vector3(-19.5f, .5f, -9), 2); L(c + new Vector3(19.5f, .5f, -27), 2); L(c + new Vector3(6.5f, .5f, 27), 2); break;
            default:  // 서버실: 통로를 사이에 둔 랙 줄과 푸른 불빛
                for (int r = -3; r <= 3; r++)
                {
                    if (r == 0) continue; var q = c + new Vector3(r * 9, 0, 0);
                    foreach (int sg in new[] { -1, 1 }) { Add(q + new Vector3(0, 5, sg * 16), new Vector3(3, 10, 24), dark, 1); for (int m = 0; m < 4; m++) Glow(q + new Vector3(1.6f, 1.5f + m * 2.4f, sg * 16), new Vector3(.1f, .25f, 22), new Color(.3f, .6f, 1)); }
                }
                E(c + new Vector3(0, 0, 14), 6); E(c + new Vector3(0, 0, -14), 6); E(c + new Vector3(34, 16, 20), 3); E(c + new Vector3(-13.5f, 0, 0), 2); E(c + new Vector3(13.5f, 10.2f, 16), 6);
                L(c + new Vector3(-22.5f, .5f, 30), 2); L(c + new Vector3(22.5f, .5f, -30), 2); L(c + new Vector3(4.5f, 10.5f, -16), 2); break;
        }
    }

    // ---- 4구역(보스): 숲은 격납고를 뚫고 자란 뿌리 아치, 공장은 도가니가 둘러싼 주형 구덩이, 비공정은 부양 기관실 ----
    void Zone4()
    {
        for (int k = 0; k < 8; k++) { float a = R(0, Mathf.Tau); L(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(70, 95) + Vector3.Up * .5f, 3); }
        E(Vector3.Zero, 5);
        for (int k = 0; k < 24; k++)
        {
            float a = k / 24f * Mathf.Tau; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var p = d * (CraterR - 6); bool gap = k % 6 == 0;
            if (Map == 1)
            {   // 안쪽으로 휘어 드는 거대 뿌리
                if (gap) continue; float h = R(22, 44); var bs = Basis.LookingAt(-d, Vector3.Up) * new Basis(Vector3.Right, R(.9f, 1.2f));
                Add(p + Vector3.Up * h * .45f, new Vector3(R(6, 10), R(6, 10), h * 1.15f), Bark * R(.8f, 1.05f), 0, bs, skin: Surface.Limb);
                var bs2 = Basis.LookingAt(-d, Vector3.Up) * new Basis(Vector3.Right, R(.2f, .45f)); Add(p - d * (h * .35f) + Vector3.Up * (h * .95f), new Vector3(4.5f, 4.5f, h * .8f), Bark * .9f, 0, bs2, skin: Surface.Limb);
                var lf = Leaf * R(.7f, 1); lf.A = 1; Add(p - d * (h * .7f) + Vector3.Up * (h * 1.1f), new Vector3(R(14, 22), 2, R(14, 22)), lf, 0, Yaw(R(0, 3)), skin: Surface.Crown);
            }
            else if (Map == 2)
            {   // 쇳물이 끓는 도가니 고리
                if (gap) continue; float h = R(10, 18); Oct(p, 9.5f, h, new Color(.24f, .21f, .2f)); Glow(p + Vector3.Up * (h + .1f), new Vector3(14, .3f, 14), new Color(1, .5f, .1f));
                if (k % 2 == 0) Glow(d * (CraterR - 40) + Vector3.Up * .12f, new Vector3(Mathf.Abs(d.X) > .7f ? 60 : 3, .1f, Mathf.Abs(d.X) > .7f ? 3 : 60), new Color(1, .45f, .1f), .0f);
            }
            else
            {   // 부양 기관: 푸른 빛을 뿜는 굵은 원통과 회전 날개 기둥
                if (gap) continue; float h = R(16, 26); Oct(p, 8.5f, h, new Color(.8f, .8f, .78f)); Glow(p + Vector3.Up * (h + .1f), new Vector3(12, .4f, 12), new Color(.4f, .8f, 1)); Deco(p + Vector3.Up * h * .5f, new Vector3(16.6f, 2, 16.6f), new Color(.72f, .56f, .26f), Yaw(Mathf.Pi / 8));
                if (k % 3 == 1) { inFacade = true; Add(p + d * 12 + Vector3.Up * 24, new Vector3(2, 48, 2), new Color(.3f, .3f, .32f), 0); inFacade = false; Deco(p + d * 12 + Vector3.Up * 48, new Vector3(30, .5f, 3), new Color(.85f, .85f, .85f), Yaw(R(0, 3))); Deco(p + d * 12 + Vector3.Up * 48, new Vector3(3, .5f, 30), new Color(.85f, .85f, .85f), Yaw(R(0, 3))); }
            }
        }
        for (int k = 0; k < 8; k++)
        {   // 탄막을 끊는 엄폐물
            float a = k / 8f * Mathf.Tau + .3f; var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(48, 66); float h = R(12, 26);
            if (Map == 1) { inFacade = true; Add(p + Vector3.Up * h / 2, new Vector3(8, h, 3), new Color(.86f, .88f, .85f), 0, Basis.FromEuler(new Vector3(R(-.2f, .2f), R(0, 3), R(-.2f, .2f)))); inFacade = false; }   // 부서진 격납고 벽
            else if (Map == 2) { inFacade = true; Add(p + Vector3.Up * h / 2, new Vector3(7, h, 7), new Color(.3f, .27f, .25f), 0, Yaw(R(0, 1))); inFacade = false; Add(p + Vector3.Up * (h + 1), new Vector3(16, 2, 3), new Color(.85f, .68f, .1f), 0, Yaw(R(0, 3))); }   // 주형 기둥과 팔
            else { Oct(p, 4, h, new Color(.5f, .36f, .22f)); Deco(p + Vector3.Up * h * .7f, new Vector3(9, 1.2f, 9), new Color(.72f, .56f, .26f)); }   // 굵은 증기관
        }
        if (Map == 2) for (int k = 0; k < 6; k++) { float a = k * Mathf.Pi / 3; var bs = Yaw(-a); glow.Add((new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 60 + Vector3.Up * .12f, new Vector3(70, .1f, 3), new Color(1, .45f, .1f), .8f)); }   // 바닥의 쇳물 홈
        if (Map == 3) { Glow(Vector3.Up * .12f, new Vector3(60, .1f, 60), new Color(.4f, .8f, 1), .35f); Deco(Vector3.Up * 70, new Vector3(6, 30, 6), new Color(.5f, .85f, 1)); }
        if (Map == 1) { var lf = Leaf * .8f; lf.A = 1; for (int k = 0; k < 10; k++) Add(new Vector3(R(-80, 80), R(52, 62), R(-80, 80)), new Vector3(R(30, 50), 2, R(30, 50)), lf, 0, Yaw(R(0, 3)), skin: Surface.Crown); }   // 격납고 위를 덮은 수관
    }

    // ---- 2구역(위험 바닥 위의 발판 지대): 숲은 거대 버섯, 공장은 쇳물 위 주조 발판, 비공정은 떠 있는 포대 바지선 ----
    void Zone2()
    {
        var area = Roofs.Grow(-16); var tops = new List<(Vector3 P, float R)>(); var cz = ZoneCenter(2);
        Exits[1] = (ExitNames[Map][1], ExitAnchor(1));
        if (Map != 3)
        {
            var hz = Map == 1 ? new Color(1, .35f, .75f) : new Color(1, .45f, .1f);
            Glow(new Vector3(cz.X, HazeY, cz.Z), new Vector3(Roofs.Size.X + 16, .3f, Roofs.Size.Y + 16), hz, .5f);
            Glow(new Vector3(cz.X, HazeY - 6, cz.Z), new Vector3(Roofs.Size.X + 16, .3f, Roofs.Size.Y + 16), hz * .8f, Map == 2 ? .9f : .6f);
        }
        var pts = Scatter(3000, Map == 1 ? 34 : 44, c => true, area);
        foreach (var c in pts)
        {
            if (Map == 1)
            {   // 거대 버섯: 기둥과 팔각 갓. 갓 위가 길이고, 중간의 작은 갓은 디딤돌
                float h = R(19, 56), r = R(10, 17), w = R(3.5f, 6); var cap = new[] { new Color(.8f, .3f, .35f), new Color(.85f, .75f, .55f), new Color(.6f, .4f, .75f), new Color(.9f, .55f, .3f) }[rng.Next(4)] * R(.85f, 1.05f); cap.A = 1;
                inFacade = true; Add(c + Vector3.Up * h / 2, new Vector3(w, h, w), new Color(.85f, .82f, .72f), 0, Yaw(R(0, 1))); inFacade = false;
                Oct(c + Vector3.Up * (h - 2.5f), r, 2.5f, cap); Oct(c + Vector3.Up * h, r * .6f, 1.6f, cap * 1.05f);
                for (int k = 0; k < 5; k++) { float a = R(0, Mathf.Tau), d = R(2, r * .8f); Deco(c + new Vector3(Mathf.Cos(a) * d, h + (d < r * .55f ? 1.62f : .02f), Mathf.Sin(a) * d), new Vector3(R(1.5f, 3), .06f, R(1.5f, 3)), new Color(.97f, .95f, .88f)); }
                Deco(c + Vector3.Up * (h - 3.2f), new Vector3(r * 1.5f, 1.4f, r * 1.5f), cap * .6f, Yaw(.39f));
                if (Ch(.6)) { float a = R(0, Mathf.Tau); var q = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (w / 2 + 3.5f); Oct(q + Vector3.Up * (h * R(.45f, .7f)), 4.5f, 1.2f, cap * .9f); }
                tops.Add((c + Vector3.Up * (h + .05f), r));
            }
            else if (Map == 2)
            {   // 주조 발판: 네 다리로 선 철판. 위에는 쇳물 도가니나 조종실
                float h = R(19, 46), w = R(20, 30), d = R(20, 30); var steel = new Color(.4f, .39f, .37f) * R(.85f, 1.1f); steel.A = 1;
                Add(c + Vector3.Up * (h - .6f), new Vector3(w, 1.2f, d), steel, 0);
                foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) { inFacade = true; Add(c + new Vector3(sx * (w / 2 - 1.5f), (h - 1.2f) / 2, sz * (d / 2 - 1.5f)), new Vector3(2, h - 1.2f, 2), steel * .7f, 0); inFacade = false; }
                foreach (int sg in new[] { -1, 1 }) { Add(c + new Vector3(sg * (w / 2 - .3f), h + .55f, 0), new Vector3(.4f, 1.1f, d * .6f), new Color(.85f, .68f, .1f), 0); }
                if (Ch(.5)) { Oct(c + Vector3.Up * h, 5, 6, new Color(.25f, .22f, .2f)); Glow(c + Vector3.Up * (h + 6.1f), new Vector3(7, .3f, 7), new Color(1, .5f, .1f)); Glow(c + new Vector3(5.5f, h / 2, 0), new Vector3(1.2f, h, 1.2f), new Color(1, .45f, .1f), .7f); }
                else Add(c + new Vector3(0, h + 2, -d / 4), new Vector3(w * .5f, 4, d * .3f), steel * .9f, 0);
                tops.Add((c + Vector3.Up * h, Mathf.Min(w, d) / 2));
            }
            else
            {   // 포대 바지선: 기낭에 매달린 갑판과 포탑
                float h = R(6, 46), w = R(24, 34); var hull = new Color(.86f, .85f, .82f); var wood = new Color(.62f, .5f, .36f);
                Add(c + Vector3.Up * (h - 1), new Vector3(w, 2, w), wood, 0); Deco(c + Vector3.Up * (h - 4.5f), new Vector3(w * .8f, 5, w * .8f), hull * .8f); Deco(c + Vector3.Up * (h - 9), new Vector3(w * .45f, 4, w * .45f), hull * .65f);
                var bs = Yaw(R(0, Mathf.Tau)); Oct(c + Vector3.Up * h, 5, 2.5f, hull * .8f); Add(c + Vector3.Up * (h + 4), new Vector3(6, 3, 8), new Color(.4f, .42f, .45f), 0, bs);
                foreach (int sx in new[] { -1, 1 }) Add(c + bs * new Vector3(sx * 1.6f, h + 4.3f, -10), new Vector3(1, 1, 13), new Color(.25f, .26f, .28f), 0, bs);
                var bal = new Color(.92f, .88f, .78f); Deco(c + Vector3.Up * (h + 34), new Vector3(w * .9f, 13, w * .6f), bal); foreach (int sx in new[] { -1, 1 }) Deco(c + new Vector3(sx * w * .35f, h + 14, 0), new Vector3(.2f, 28, .2f), new Color(.3f, .25f, .2f));
                foreach (int sg in new[] { -1, 1 }) Add(c + new Vector3(sg * (w / 2 - .3f), h + .55f, 0), new Vector3(.4f, 1.1f, w * .6f), new Color(.72f, .56f, .26f), 0);
                tops.Add((c + Vector3.Up * h, w / 2));
            }
            var top = tops[^1]; float rr = top.R * .6f;
            if (Ch(.75)) E(top.P + new Vector3(R(-rr, rr), .2f, R(-rr, rr)), new[] { 6, 6, 1, 3, 6, 2 }[rng.Next(6)]);
            if (Ch(.3)) E(top.P + Vector3.Up * R(10, 22), 0);
            if (Ch(.6)) L(top.P + new Vector3(R(-rr, rr), .5f, R(-rr, rr)), Ch(.25) ? 3 : Ch(.5) ? 2 : 1);
        }
        Link(tops, Map == 1 ? 34 : 40, 11, 3, Map == 1 ? 3.2f : 4, Map == 1 ? Bark : Map == 2 ? new Color(.36f, .35f, .34f) : new Color(.55f, .45f, .3f));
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
        Exits[0] = (ExitNames[Map][0], ExitAnchor(0));   // 캡슐은 땅으로 내려가므로 지상 도로에 둔다(옥상은 닿기 어렵다)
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
                hs[i, j] = keep ? Mathf.Clamp(46 + 16 * (Mathf.Sin(i * .9f + s1) + Mathf.Cos(j * .7f + s2)) + R(-5, 5), 26, Map == 2 ? 62 : 84) : 0;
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
        if (Map != 3)
        {   // 위험 바닥: 빌딩숲 부식 안개(노랑), 숲 오염 포자(분홍), 공장 용융 금속(주황). 비공정은 아래가 그냥 하늘이다
            var hz = Map == 1 ? new Color(1, .35f, .75f) : Map == 2 ? new Color(1, .45f, .1f) : new Color(.75f, .8f, .2f);
            Glow(new Vector3(Roofs.GetCenter().X, HazeY, Roofs.GetCenter().Y), new Vector3(Roofs.Size.X + 16, .3f, Roofs.Size.Y + 16), hz, .5f);
            Glow(new Vector3(Roofs.GetCenter().X, HazeY - 6, Roofs.GetCenter().Y), new Vector3(Roofs.Size.X + 16, .3f, Roofs.Size.Y + 16), hz * .8f, Map == 2 ? .9f : .6f);
        }
        Exits[1] = (ExitNames[Map][1], ExitAnchor(1));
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
        float x0 = Sewer.Position.X, z0 = Sewer.Position.Y, cell = SewerCell, fy = SewerFloor; int nx = 28, nz = 15;
        var earth = new Color(.27f, .25f, .22f); var road = new Color(.3f, .3f, .31f); var tun = new Color(.2f, .28f, .25f);
        Add(new Vector3(Sewer.GetCenter().X, fy - 1, Sewer.GetCenter().Y), new Vector3(Sewer.Size.X, 2, Sewer.Size.Y), tun, 3);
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
        Exits[2] = (ExitNames[Map][2], ExitAnchor(2));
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
    {
        if (Map == 1) { var bs1 = Yaw(yaw + R(-.4f, .4f)); Add(p + Vector3.Up * .9f, new Vector3(1.8f, 1.8f, R(6, 10)), Bark * R(.85f, 1.1f), 0, bs1); var ms = Moss * R(.9f, 1.1f); ms.A = 1; Deco(p + Vector3.Up * 1.85f, new Vector3(1.6f, .15f, 3), ms, bs1); return; }   // 숲: 쓰러진 통나무
        if (Map == 2) { var bs2 = Yaw(yaw); Add(p + Vector3.Up * .9f, new Vector3(2.2f, 1.6f, 3.6f), new Color(.75f, .55f, .1f) * R(.8f, 1), 0, bs2); Deco(p + Vector3.Up * 1.8f, new Vector3(1.8f, .4f, 3), new Color(.3f, .2f, .15f), bs2); return; }   // 공장: 광차
        if (Map == 3) { var bs3 = Yaw(yaw); Add(p + Vector3.Up * .8f, new Vector3(2.4f, 1.6f, 2.4f), new Color(.55f, .42f, .25f) * R(.8f, 1.1f), 0, bs3); if (Ch(.5)) Add(p + Vector3.Up * 2.2f, new Vector3(1.8f, 1.2f, 1.8f), new Color(.5f, .4f, .25f), 0, bs3); return; }   // 비공정: 화물 상자
   // 보닛(낮은 엄폐) + 객실(반쯤 높은 엄폐)
        var col = CarCol[rng.Next(CarCol.Length)] * R(.7f, 1f); col.A = 1; var bs = Yaw(yaw);
        Add(p + Vector3.Up * .48f, new Vector3(1.86f, .86f, 4.76f), col, 0, bs, Surface.Car);
        Add(p + bs * new Vector3(0, 1.13f, .3f), new Vector3(1.57f, .44f, 2.1f), col * .7f, 0, bs, Surface.Cabin);
        // 새 차체에 녹이 포함된다. 이후 발코니와 지붕 배치에 쓰는 기존 난수 순서는 유지한다.
        if (DCh(.4)) { DR(.8f, 1.1f); DR(-.4f, .4f); DR(-1.9f, -1); }
    }
    void Bus(Vector3 p, float yaw) { if (Map != 0) { Car(p, yaw); Car(p + Yaw(yaw) * new Vector3(0, 0, 5), yaw); return; } var col = CarCol[rng.Next(CarCol.Length)] * .8f; col.A = 1; Add(p + Vector3.Up * 1.4f, new Vector3(2.6f, 2.7f, 10.5f), col, 0, Yaw(yaw) * new Basis(Vector3.Forward, R(-.06f, .06f)), Surface.Bus); }
    public static List<(Vector3 P, float Yaw)> Covers = new();
    void Barrier(Vector3 p, float yaw, float len = 3.2f) { Covers.Add((p, yaw)); BarrierBox(p, yaw, len); }
    void BarrierBox(Vector3 p, float yaw, float len) => Add(p + Vector3.Up * .58f, new Vector3(len, 1.16f, .6f), Conc * R(.85f, 1.05f), 0, Yaw(yaw), Surface.Median);
    void Sandbag(Vector3 p, float yaw) { Add(p + Vector3.Up * .55f, new Vector3(4.4f, 1.1f, 1f), new Color(.5f, .45f, .33f), 0, Yaw(yaw), Surface.Sacks); Add(p + Yaw(yaw) * new Vector3(1.6f, 1.35f, 0), new Vector3(1.2f, .5f, 1f), new Color(.46f, .41f, .3f), 0, Yaw(yaw), Surface.Sacks); }
    void Dumpster(Vector3 p, float yaw) => Add(p + Vector3.Up * .6f, new Vector3(2.3f, 1.2f, 1.2f), Dump * R(.8f, 1.1f), 0, Yaw(yaw), Surface.Skip);
    void Crates(Vector3 p, bool tall) { Add(p + Vector3.Up * .6f, new Vector3(1.4f, 1.2f, 1.4f), Rust, 0, Yaw(R(0, 1)), Surface.Cargo); if (tall) Add(p + new Vector3(.1f, 1.8f, 0), new Vector3(1.3f, 1.2f, 1.3f), Rust * .85f, 0, Yaw(R(0, 1)), Surface.Cargo); }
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
                if (Map == 3) continue;   // 비공정: 길 자리는 구름바다(케이블 통로는 Decks에서)
                Street(inter, false, NearSpawn(inter + new Vector3(0, 0, 38), 46) ? 4 : rng.Next(12));   // 교전 구간 넷 + 한산한 구간(절반): 싸움과 숨 돌리기가 번갈아 온다
                Street(inter, true, NearSpawn(inter + new Vector3(38, 0, 0), 46) ? 4 : rng.Next(12));
                if (!NearSpawn(inter, 20)) Intersection(inter, (i + 2 * j) % 4 == 0 ? rng.Next(1, 3) : 0);
            }
        if (Map != 3) FinishTerrain(NearSpawn);
    }

    // ---- 큰길 한 구간(76m). s = 길 따라 6~70, t = 길 폭 -6~6 ----
    void Street(Vector3 org, bool alongX, int kind)
    {
        Vector3 P(float s, float t, float y = 0) => org + (alongX ? new Vector3(s, y, t) : new Vector3(t, y, s));
        float ya = alongX ? 0 : Mathf.Pi / 2;    // 길을 가로막는 방향의 회전(장벽이 길에 수직)
        float acr = alongX ? Mathf.Pi / 2 : 0;   // 길을 가로지르는 긴 물체
        for (int k = 0; k < 7; k++) if (DCh(.75) && Map != 0) Deco(P(11 + k * 9, 0, .02f), alongX ? new Vector3(3.2f, .04f, .22f) : new Vector3(.22f, .04f, 3.2f), new Color(.7f, .66f, .5f));   // 닳은 중앙선
        foreach (int sd in new[] { -1, 1 }) if (DCh(.5)) { var gr = Moss * DR(.8f, 1.1f); gr.A = 1; Deco(P(DR(10, 66), sd * DR(3.5f, 5.5f), .05f), alongX ? new Vector3(DR(3, 9), .1f, DR(.6f, 2)) : new Vector3(DR(.6f, 2), .1f, DR(3, 9)), gr, skin: Surface.Grass); }   // 갈라진 틈의 풀
        for (int k = 0; k < 40; k++) Clutter(P(DR(6, 70), DR(-5.8f, 5.8f)));
        if (Zone(P(38, 0)) != 0) return;
        if (Map == 1) for (int k = 0; k < 2; k++) { var lp = P(R(14, 62), R(-3, 3)); var bs = Yaw((alongX ? Mathf.Pi / 2 : 0) + R(-.7f, .7f)); Add(lp + Vector3.Up * .8f, new Vector3(1.8f, 1.6f, R(9, 15)), Bark * R(.9f, 1.2f), 0, bs); Covers.Add((lp, alongX ? Mathf.Pi / 2 : 0)); }   // 쓰러진 거목: 낮은 엄폐 벽
        if (Map == 2) for (int k = 0; k < 2; k++) { var cp = P(R(14, 62), R(-3.5f, 3.5f)); var cc = new Color(R(.3f, .6f), R(.2f, .35f), R(.15f, .3f)); var bs = Yaw((alongX ? 0 : Mathf.Pi / 2) + R(-.2f, .2f)); Add(cp + Vector3.Up * 1.3f, new Vector3(2.5f, 2.6f, 6), cc, 0, bs); if (Ch(.4)) Add(cp + Vector3.Up * 3.9f, new Vector3(2.5f, 2.6f, 6), cc * .8f, 0, bs); }   // 컨테이너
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
        if (!roofPlay && Lot(c, w, h, col)) return;
        var center = c + Vector3.Up * h / 2;
        var size = new Vector3(w, h, d);
        // Keep the original layout rolls, rooftop loot, ramps and fractured
        // corners. Only replace plain unoccupied, non-traversal office lots.
        int first=boxes.Count, lootStart=Loot.Count;
        // These sites get a paired office model. All map buildings register
        // independently of this architectural variation at emission time.
        deferSkin=BreakableLots && Map==0 && !roofPlay && h>=21 && w>=24 && d>=24 &&
            TowerLots.Count<5 && !TowerLots.Exists(p=>p.DistanceSquaredTo(c)<185*185) &&
            System.Array.TrueForAll(Spawns,p=>p.DistanceSquaredTo(c)>58*58);
        var scar = Add(center, size, col, 0);
        bool candidate=deferSkin && scar==null;
        deferSkin=false;
        var panel = c + new Vector3(R(-w / 3, w / 3), h + 1, R(-d / 3, d / 3));
        var panelSize = new Vector3(R(4, w * .4f), 2, .6f);
        Vector3 Supported(Vector3 point, float halfX, float halfZ)
        {
            if (scar == null) return point;
            var corner = scar.Corner;
            if ((point.X - corner.X) * scar.Direction.X + halfX > 0 &&
                (point.Z - corner.Z) * scar.Direction.Z + halfZ > 0)
                point.Z = corner.Z - scar.Direction.Z * (halfZ + .25f);
            return point;
        }
        panel = Supported(panel, panelSize.X * .5f, .3f);
        Add(panel, panelSize, col * .8f, 0);
        if (!roofPlay)
        {
            if (Ch(.2))
            {
                var spot = Supported(c + new Vector3(R(-w / 3, w / 3), h + .5f, R(-d / 3, d / 3)), 1, 1);
                if (scar != null && Mathf.Abs(spot.Z - panel.Z) < 1.4f && Mathf.Abs(spot.X - panel.X) < panelSize.X * .5f + 1)
                    spot.Z = panel.Z - scar.Direction.Z * 1.65f;
                L(spot, 1);
            }
            if (candidate)
            {
                if (Loot.Count!=lootStart) facades.Building(center,size,null);
                else
                {
                    boxes.RemoveRange(first,boxes.Count-first);
                    TowerLots.Add(c);
                }
            }
            return;
        }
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
        int kind = drng.Next(8);
        // 폐허 빌딩숲은 노면 셰이더에서 얼룩과 물웅덩이를 그린다.
        if (Map == 0 && (kind == 4 || kind == 5)) { drng.NextDouble(); drng.NextDouble(); return; }
        switch (kind)
        {
            case 0: Deco(p + Vector3.Up * .22f, new Vector3(DR(.6f, .9f), .44f, DR(.5f, .7f)), TrashCol[drng.Next(3)], yaw, Surface.Refuse); break;
            case 1: { var c = new Color(.75f, .72f, .64f) * DR(.8f, 1.05f); c.A = 1; Deco(p + Vector3.Up * .02f, new Vector3(DR(.25f, .5f), .02f, DR(.3f, .45f)), c, yaw, Surface.Page); break; }
            case 2: { float k = DR(.3f, .9f); var c = new Color(.4f, .39f, .36f) * DR(.8f, 1.1f); c.A = 1; Deco(p + Vector3.Up * k * .35f, new Vector3(k, k * .7f, k * DR(.8f, 1.3f)), c, Basis.FromEuler(new Vector3(DR(-.4f, .4f), DR(0, 6), DR(-.4f, .4f))), Surface.Chunk); break; }
            case 3: Deco(p + Vector3.Up * .14f, new Vector3(.62f, .26f, .62f), new Color(.07f, .07f, .08f), Basis.FromEuler(new Vector3(DR(-.2f, .2f), DR(0, 6), DR(-.2f, .2f))), Surface.Tyre); break;
            case 4: Deco(p + Vector3.Up * .015f, new Vector3(DR(1, 2.2f), .02f, DR(.8f, 1.6f)), new Color(.12f, .12f, .13f), yaw, Surface.Scar); break;
            case 5: Deco(p + Vector3.Up * .012f, new Vector3(DR(.8f, 1.8f), .015f, DR(.8f, 1.8f)), new Color(.08f, .08f, .1f), yaw, Surface.Spill); break;
            case 6: Deco(p + Vector3.Up * .08f, new Vector3(.12f, .12f, DR(2, 3.5f)), new Color(.25f, .25f, .27f), yaw, Surface.Post); break;
            default: { var c = Moss * DR(.8f, 1.2f); c.A = 1; for (int k = 0; k < 3; k++) Deco(p + new Vector3(DR(-.4f, .4f), .15f, DR(-.4f, .4f)), new Vector3(.12f, DR(.2f, .45f), .12f), c, Basis.FromEuler(new Vector3(DR(-.4f, .4f), 0, DR(-.4f, .4f))), Surface.Grass); break; }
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
    static readonly Vector3[] MapTint = { Vector3.One, new(.95f, 1.0f, .93f), new(.8f, .78f, .76f), new(1.06f, 1.06f, 1.1f) };
    static Color Grade(Color c, Vector3 at, Vector3 size)
    {
        float lum = c.R * .3f + c.G * .59f + c.B * .11f; var t = (size.X > 300 || size.Z > 300 ? Vector3.One : Tint[Zone(at)]) * MapTint[Map];
        return new Color(Mathf.Min(1, Mathf.Lerp(c.R, lum, .3f) * 1.12f * t.X), Mathf.Min(1, Mathf.Lerp(c.G, lum, .3f) * 1.12f * t.Y), Mathf.Min(1, Mathf.Lerp(c.B, lum, .3f) * 1.12f * t.Z));
    }
    void Emit(Node3D root)
    {
        var mesh = new BoxMesh { Size = Vector3.One };
        var rain = Map == 0 || AfterRain.Detailed ? new AfterRain(root) : null;
        Material mat = rain != null ? rain.Street : new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .9f };
        var bodies = new Dictionary<int, StaticBody3D>();
        for (int g = 0; g < 4; g++)
        {
            var list = boxes.FindAll(b => b.Grp == g);
            int visibleCount = 0;
            var mm = rain == null ? new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = list.Count } : null;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                var color = Grade(b.C, b.X.Origin, b.S);
                if (AfterRain.Industrial && b.X.Origin.Y > Ceil && b.S.X > 900)
                {
                    // Preserve the roof collider without blocking the diffuse ceiling light.
                    root.AddChild(new MeshInstance3D { Mesh = mesh, Transform = new Transform3D(b.X.Basis * Basis.FromScale(b.S), b.X.Origin),
                        MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                }
                else if (rain != null)
                {
                    if (b.Skin == Surface.Rock) rain.Boulder(b.X,b.S,color);
                    else if (b.Skin == Surface.Tree) rain.Plants.Tree(b.X.Origin - Vector3.Up * b.S.Y * .5f, b.S.Y / 5.5f);
                    else if (b.Skin is Surface.Trunk or Surface.Limb) rain.Plants.Timber(b.X, b.S, b.Skin == Surface.Trunk);
                    else if (b.Skin == Surface.Crown) rain.Plants.Canopy(b.X, b.S);
                    else if (b.Skin == Surface.Boundary && !AfterRain.Industrial) rain.Perimeter(b.X.Origin, b.S);
                    else if (b.Skin == Surface.Car || b.Skin == Surface.Bus) rain.Vehicle(b.X, b.S, color, b.Skin == Surface.Bus);
                    else if (AfterRain.Detailed && b.Skin is Surface.Median or Surface.Skip or Surface.Cargo or Surface.Sacks)
                        rain.Prop(b.X, b.S, b.Skin switch
                        {
                            Surface.Median => StreetWorks.Kind.Median,
                            Surface.Skip => StreetWorks.Kind.Skip,
                            Surface.Cargo => StreetWorks.Kind.Cargo,
                            _ => b.S.Y > 1 ? StreetWorks.Kind.Sacks : StreetWorks.Kind.Bundle
                        });
                    else if (b.Skin != Surface.Cabin) rain.Solid(b.X, b.S, color, b.Skin == Surface.Fracture);
                }
                else
                {
                    mm.SetInstanceTransform(visibleCount, new Transform3D(b.X.Basis * Basis.FromScale(b.S), b.X.Origin));
                    mm.SetInstanceColor(visibleCount++, color);
                }
                int key = Mathf.FloorToInt(b.X.Origin.X / 120) * 100 + Mathf.FloorToInt(b.X.Origin.Z / 120);
                if (!bodies.TryGetValue(key, out var body)) { body = new StaticBody3D { CollisionLayer = T.LWorld, CollisionMask = 0 }; root.AddChild(body); bodies[key] = body; }
                var collider = new CollisionShape3D { Shape = new BoxShape3D { Size = b.S }, Transform = b.X };
                if (BreakableLots && b.Skin is Surface.Solid or Surface.Fracture && b.S.X < 900 && b.S.Z < 900)
                    collider.SetMeta("map_member", true);
                body.AddChild(collider);
            }
            if (mm != null)
            {
                mm.VisibleInstanceCount = visibleCount;
                var batch = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat };
                batch.SetMeta("map_batch", true);
                root.AddChild(batch);
            }
        }
        // 꾸밈은 120m 조각으로 나눠 340m 밖에서는 그리지 않는다
        var chunks = new Dictionary<int, List<BoxI>>();
        foreach (var b in boxes) if (b.Grp == DecoGrp)
        {
            if (rain != null && b.Skin == Surface.Trim) { rain.Trim.AddTrim(b.X.Origin, b.S, Grade(b.C,b.X.Origin,b.S)); continue; }
            if (rain != null && b.Skin == Surface.Crown) { rain.Plants.Canopy(b.X, b.S); continue; }
            if (rain != null && b.Skin is Surface.Bladder or Surface.Rigging)
            {
                rain.Airframe(b.X,b.S,color: Grade(b.C,b.X.Origin,b.S),cable: b.Skin == Surface.Rigging);
                continue;
            }
            if (rain != null && b.Skin == Surface.Grass) { rain.Plants.Grass(b.X.Origin, b.S); continue; }
            if (rain != null && b.Skin == Surface.Vine) { rain.Plants.Ivy(b.X.Origin, b.S); continue; }
            if (rain != null && AfterRain.Detailed && b.Skin >= Surface.Refuse && b.Skin <= Surface.Post)
            {
                rain.Clutter(b.X,b.S,b.Skin switch
                {
                    Surface.Refuse => StreetWorks.Kind.Refuse,
                    Surface.Page => StreetWorks.Kind.Page,
                    Surface.Chunk => StreetWorks.Kind.Chunk,
                    Surface.Tyre => StreetWorks.Kind.Tyre,
                    Surface.Scar => StreetWorks.Kind.Scar,
                    Surface.Spill => StreetWorks.Kind.Spill,
                    _ => StreetWorks.Kind.Post
                });
                continue;
            }
            int key = (Mathf.FloorToInt(b.X.Origin.X / 120) + 50) * 1000 + Mathf.FloorToInt(b.X.Origin.Z / 120) + 50;
            if (!chunks.TryGetValue(key, out var l)) chunks[key] = l = new();
            l.Add(b);
        }
        rain?.Emit(Spawns, facades);
        foreach (var l in chunks.Values)
        {
            var ctr = Vector3.Zero; foreach (var b in l) ctr += b.X.Origin; ctr /= l.Count;
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh }; mm.InstanceCount = l.Count;
            for (int i = 0; i < l.Count; i++) { var b = l[i]; mm.SetInstanceTransform(i, new Transform3D(b.X.Basis * Basis.FromScale(b.S), b.X.Origin - ctr)); var tint = Grade(b.C, b.X.Origin, b.S); if (b.Skin == Surface.Glazing && AfterRain.Detailed) tint.A = .25f; mm.SetInstanceColor(i, tint); }
            var decor = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, Position = ctr, VisibilityRangeEnd = 340, VisibilityRangeEndMargin = 20 };
            if (rain != null)
            {
                decor.VisibilityRangeEnd = Map switch { 0 => 185, 3 => 410, _ => 250 };
                decor.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
            }
            root.AddChild(decor);
        }
        foreach (var gl in glow)
        {
            // The sky and light volumes replace the former box-shaped cloud sea and shafts.
            if (AfterRain.Detailed && ((Map == 3 && gl.p.Y < -55) ||
                (Map == 1 && gl.s == new Vector3(3,44,3)))) continue;
            var mi = new MeshInstance3D { Mesh = mesh, Position = gl.p, Scale = gl.s, MaterialOverride = M.Mat(gl.c, true, gl.a), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            root.AddChild(mi);
        }
        GD.Print($"[city] boxes={boxes.Count} deco={boxes.FindAll(b => b.Grp == DecoGrp).Count}"); boxes.Clear();
    }

    public static void Sky(Node3D root)
    {
        if (Map == 0 || AfterRain.Detailed) return;
        if (Map == 2)
        {   // 지하 공장: 어둡고 주황빛. 해 대신 천장 작업등 같은 약한 빛
            var fe = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(.06f, .05f, .05f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.7f, .62f, .55f), AmbientLightEnergy = .85f,
                FogEnabled = true, FogDensity = .004f, FogLightColor = new Color(.25f, .14f, .08f), TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapExposure = 1.05f, GlowEnabled = true, GlowIntensity = 1, GlowBloom = .12f, GlowHdrThreshold = .8f, SsaoEnabled = true, SsaoIntensity = 2 };
            root.AddChild(new WorldEnvironment { Environment = fe });
            var top = new DirectionalLight3D { ShadowEnabled = false, LightEnergy = .45f, LightColor = new Color(1, .75f, .5f) }; root.AddChild(top); top.RotationDegrees = new Vector3(-80, 20, 0);
            return;
        }
        var skyTop = Map == 1 ? new Color(.62f, .7f, .68f) : Map == 3 ? new Color(.35f, .58f, .9f) : new Color(.6f, .66f, .7f);
        var skyHor = Map == 1 ? new Color(.9f, .92f, .84f) : Map == 3 ? new Color(.95f, .9f, .78f) : new Color(.9f, .88f, .8f);
        var fogC = Map == 1 ? new Color(.84f, .87f, .8f) : Map == 3 ? new Color(.9f, .92f, .98f) : new Color(.86f, .85f, .78f);
        // 바랜 하늘과 옅은 안개: 무너진 도시에 풀이 덮인, 밝고 쓸쓸한 낮
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = skyTop, SkyHorizonColor = skyHor, GroundHorizonColor = Map == 3 ? new Color(.95f, .95f, 1) : new Color(.82f, .8f, .72f), GroundBottomColor = Map == 3 ? new Color(.9f, .92f, 1) : new Color(.4f, .4f, .38f), SunAngleMax = 40, SunCurve = .08f } },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = .75f,
            FogEnabled = true, FogDensity = Map == 1 ? .0016f : Map == 3 ? .0009f : .0012f, FogLightColor = fogC, FogSkyAffect = .4f,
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
