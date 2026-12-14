using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// ===== 조절 수치: 속도감은 여기서 맞춘다 (AC6 부스트를 소녀 크기로 옮긴 시작값) =====
public static class T
{
    // 평소에는 걷고 달리는 엄폐 사격전. 부스터는 EN을 쓰는 순간에만 빠르다 → 나중에 부품으로 빨라질 때 체감이 난다
    public static float Walk = 4.2f;        // 걷기
    public static float Run = 7.2f;         // 달리기(Shift 길게)
    public static float AirBoost = 7.5f;    // 공중 수평 이동
    public static float QbSpeed = 20f;      // 퀵 부스트 순간 속도(약 3.5m 회피)
    public static float QbTime = 0.22f;
    public static float QbCd = 0.55f;
    public static float QbCost = 170f;
    public static float AbSpeed = 24f;      // 어설트 부스트
    public static float AbDrain = 320f;
    public const float AbStart = 100f, AbMaxPitch = 25f, AbTurn = 90f;   // 시동 EN, 상향 한계(도), 선회(도/초)
    public static float Ascend = 10f;       // 점프 부스터 상승 속도
    public static float AscendDrain = 185f;
    public static float Jump = 7.5f;
    public static float Gravity = 24f;
    public static float EnDelay = 0.9f;     // EN 회복 시작 지연
    public static float RaidSeconds = 20 * 60f;
    public const float KickCd = 2.0f, KickCost = 150f, KitCast = 2.5f;
    public const int Port = 24565;
    public const uint LWorld = 1, LPlayer = 2, LEnemy = 4;
}

public enum Slot { Head, Core, ArmR, ArmL, Back, Legs }
public enum Wpn { None, Rifle, Shotgun, Gatling, Blade, HeavyBlade, Missile4, Missile8, Cannon }

public class PartDef
{
    public int Id; public string Name; public Slot Slot; public float Weight, Ap; public int Price;
    public Wpn Wpn; public float A, B; public Color Col; public string Desc;
    public PartDef(int id, string name, Slot slot, float w, float ap, int price, Wpn wpn, float a, float b, Color col, string desc)
    { Id = id; Name = name; Slot = slot; Weight = w; Ap = ap; Price = price; Wpn = wpn; A = a; B = b; Col = col; Desc = desc; }
}

public static class Db
{
    public static readonly string[] SlotNames = { "머리", "몸통 코어", "오른팔", "왼팔", "등 유닛", "다리" };
    static Color C(float r, float g, float b) => new Color(r, g, b);
    // A/B 의미: 머리 A=유효 조준 거리 / 코어 A=EN 용량 B=EN 회복 / 팔 A=피해 배율 / 등 A=추력 배율 / 다리 A=적재 한계 B=속도 배율
    public static readonly PartDef[] Parts =
    {
        new(0, "기본 센서 헤드기어", Slot.Head, 2, 300, 0, Wpn.None, 140, 0, C(.6f,.6f,.65f), "유효 조준 140m"),
        new(1, "기본 코어", Slot.Core, 8, 1400, 0, Wpn.None, 1000, 330, C(.6f,.6f,.65f), "EN 1000 / 회복 330, 가방 16칸"),
        new(2, "기본 라이플 암", Slot.ArmR, 5, 400, 0, Wpn.Rifle, 1, 0, C(.6f,.6f,.65f), "연사 라이플"),
        new(3, "기본 블레이드 암", Slot.ArmL, 5, 400, 0, Wpn.Blade, 1, 0, C(.6f,.6f,.65f), "돌진 베기"),
        new(4, "기본 윙 부스터", Slot.Back, 6, 300, 0, Wpn.Missile4, 1, 0, C(.6f,.6f,.65f), "4연장 미사일"),
        new(5, "기본 2족 레그", Slot.Legs, 9, 900, 0, Wpn.None, 60, 1, C(.6f,.6f,.65f), "적재 60"),
        new(6, "장거리 스코프 헤드기어", Slot.Head, 3, 280, 900, Wpn.None, 220, 0, C(.3f,.8f,.9f), "유효 조준 220m"),
        new(7, "대용량 제너레이터 코어", Slot.Core, 18, 1800, 1500, Wpn.None, 1500, 300, C(.9f,.6f,.2f), "EN 1500, 가방 20칸, 무거움"),
        new(8, "경량 고회복 코어", Slot.Core, 6, 1100, 1300, Wpn.None, 850, 480, C(.4f,.9f,.5f), "EN 850 / 회복 480, 가방 14칸"),
        new(9, "산탄 암", Slot.ArmR, 7, 500, 1100, Wpn.Shotgun, 1, 0, C(.9f,.5f,.2f), "근거리 충격 누적"),
        new(10, "개틀링 암", Slot.ArmR, 16, 550, 1800, Wpn.Gatling, 1, 0, C(.8f,.8f,.2f), "초고속 연사, EN 회복 -40"),
        new(11, "파일 블레이드 암", Slot.ArmL, 13, 520, 1600, Wpn.HeavyBlade, 1, 0, C(.9f,.2f,.3f), "느리고 치명적인 한 방"),
        new(12, "다연장 미사일 윙", Slot.Back, 16, 350, 2000, Wpn.Missile8, .95f, 0, C(.5f,.4f,.9f), "8연장 미사일, 추력 -5%, EN 회복 -30"),
        new(13, "캐논 스러스터 윙", Slot.Back, 14, 320, 2200, Wpn.Cannon, 1.12f, 0, C(.2f,.5f,.9f), "직사 캐논, 추력 +12%, EN 회복 -60"),
        new(14, "역관절 레그", Slot.Legs, 7, 700, 1500, Wpn.None, 48, 1.08f, C(.3f,.9f,.7f), "높은 점프, 적재 48"),
        new(15, "중장 레그", Slot.Legs, 14, 1500, 1700, Wpn.None, 90, .9f, C(.7f,.4f,.3f), "적재 90, 느림"),
    };
    // 무기의 EN 부하: 무거운 화기는 제너레이터 회복을 깎는다
    public static float EnLoad(Wpn w) => w == Wpn.Gatling ? 40 : w == Wpn.Cannon ? 60 : w == Wpn.Missile8 ? 30 : 0;
    // 상점 해금: 적에게서 뜯은 재료를 납품해야 살 수 있다
    public static readonly Dictionary<int, (int item, int n)> Unlock = new()
    {
        { 6, (Items.Lens, 4) }, { 7, (Items.Cell, 3) }, { 8, (Items.WaspDrv, 4) }, { 10, (Items.SentinelCore, 2) }, { 11, (Items.LeaperJoint, 4) },
        { 12, (Items.RocketCore, 2) }, { 13, (Items.BastionCell, 1) }, { 14, (Items.LeaperJoint, 2) }, { 15, (Items.BastionCell, 2) },
    };
    public static string WpnName(Wpn w) => w switch
    {
        Wpn.Rifle => "라이플", Wpn.Shotgun => "산탄", Wpn.Gatling => "개틀링", Wpn.Blade => "블레이드",
        Wpn.HeavyBlade => "파일 블레이드", Wpn.Missile4 => "미사일x4", Wpn.Missile8 => "미사일x8", Wpn.Cannon => "캐논", _ => "-"
    };
}

// 무기 세부 수치(AC6식). 사격: 이상 거리까지 100%, 유효 거리 밖은 도탄(35%). 스태거 중엔 직격 보정 배율.
public class WDef
{
    public Wpn Id; public string Name; public bool Melee, Back;
    public float Dmg, Imp, Direct, Ideal, Eff, Rate, Reload, Spread, Recoil, HeatPer, Cool;
    public int Mag, Pellets = 1, Salvo, Combo = 1;
    public float Lunge, LungeSpeed = 10, ChargeLunge = 6, Reach, Arc, Windup, Cd, ChargeTime, ChargeMult, ProjSpeed, Blast;
}
public static class W
{
    public static readonly WDef[] All =
    {
        new() { Id = Wpn.Rifle, Name = "RF 돌격 라이플", Dmg = 24, Imp = 14, Direct = 1.55f, Ideal = 110, Eff = 190, Rate = .1f, Mag = 30, Reload = 1.7f, Spread = .009f, Recoil = .008f },
        new() { Id = Wpn.Shotgun, Name = "SG 산탄포", Dmg = 16, Imp = 26, Direct = 1.4f, Ideal = 26, Eff = 55, Rate = .5f, Mag = 2, Reload = 1.9f, Spread = .055f, Recoil = .05f, Pellets = 9 },
        new() { Id = Wpn.Gatling, Name = "GA 개틀링", Dmg = 18, Imp = 10, Direct = 1.3f, Ideal = 80, Eff = 150, Rate = .045f, Spread = .02f, Recoil = .004f, HeatPer = 1.5f, Cool = 45 },
        new() { Id = Wpn.Blade, Name = "펄스 블레이드", Melee = true, Dmg = 150, Imp = 80, Direct = 2.3f, Combo = 3, Lunge = 2.8f, LungeSpeed = 10, Reach = 3.2f, Arc = 130, Windup = .08f, Cd = 1.6f, ChargeTime = .6f, ChargeMult = 2.6f, ChargeLunge = 7 },
        new() { Id = Wpn.HeavyBlade, Name = "파일 벙커", Melee = true, Dmg = 420, Imp = 230, Direct = 2.7f, Combo = 1, Lunge = 2f, LungeSpeed = 8, Reach = 3.0f, Arc = 50, Windup = .3f, Cd = 3.2f, ChargeTime = .9f, ChargeMult = 2.4f, ChargeLunge = 4 },
        new() { Id = Wpn.Missile4, Name = "4연장 미사일", Back = true, Dmg = 60, Imp = 65, Direct = 1.2f, Salvo = 4, ProjSpeed = 85, Blast = 3.5f, Cd = 4.5f, Ideal = 300, Eff = 300 },
        new() { Id = Wpn.Missile8, Name = "8연장 미사일", Back = true, Dmg = 52, Imp = 55, Direct = 1.2f, Salvo = 8, ProjSpeed = 85, Blast = 3.5f, Cd = 6f, Ideal = 300, Eff = 300 },
        new() { Id = Wpn.Cannon, Name = "직사 캐논", Back = true, Dmg = 300, Imp = 270, Direct = 1.8f, Salvo = 1, ProjSpeed = 160, Blast = 6f, Cd = 3.5f, Ideal = 400, Eff = 400 },
    };
    public static WDef Get(Wpn w) { foreach (var d in All) if (d.Id == w) return d; return null; }
    public const float KickDmg = 240, KickImp = 320, KickDirect = 1.6f;   // 부스트 킥: 어설트 부스트 중 E
    public static string Info(Wpn w)
    {
        var d = Get(w); if (d == null) return "";
        if (d.Melee) return $"{d.Name}\n공격력 {d.Dmg:0}{(d.Combo > 1 ? " x" + d.Combo + "연격" : "")}   충격 {d.Imp:0}   직격 보정 x{d.Direct:0.0}\n베기당 전진 {d.Lunge:0.0}m(마지막 타 x1.4)   칼 범위 {d.Reach:0.0}m / {d.Arc:0}도   선딜 {d.Windup:0.00}초   재사용 {d.Cd:0.0}초\n길게 눌러 찌르기({d.ChargeTime:0.0}초): {d.ChargeLunge:0}m 돌진, 위력 x{d.ChargeMult:0.0}";
        if (d.Back) return $"{d.Name}\n공격력 {d.Dmg:0}{(d.Salvo > 1 ? " x" + d.Salvo + "발" : "")}   충격 {d.Imp:0}   직격 보정 x{d.Direct:0.0}\n탄속 {d.ProjSpeed:0}m/s   폭발 반경 {d.Blast:0.0}m   재장전 {d.Cd:0.0}초";
        return $"{d.Name}\n공격력 {d.Dmg:0}{(d.Pellets > 1 ? " x" + d.Pellets + "발" : "")}   충격 {d.Imp:0}   직격 보정 x{d.Direct:0.00}\n이상 거리 {d.Ideal:0}m   유효 거리 {d.Eff:0}m(밖은 도탄)   연사 {1 / d.Rate:0.0}발/초\n" + (d.HeatPer > 0 ? $"과열식: 약 {100 / d.HeatPer * d.Rate:0.0}초 연사 후 냉각" : $"탄창 {d.Mag}발   장전 {d.Reload:0.0}초");
    }
}

public class ItemDef
{
    public int Id; public string Name; public int Rar, Max; public float W; public int Val; public Color Col; public string Desc;
    public ItemDef(int id, string name, int rar, int max, float w, int val, Color col, string desc) { Id = id; Name = name; Rar = rar; Max = max; W = w; Val = val; Col = col; Desc = desc; }
}

public class Stack { public int Item { get; set; } public int N { get; set; } = 1; public int Lv { get; set; } public Stack Clone() => new Stack { Item = Item, N = N, Lv = Lv }; }

// 아이템: 0~ 재료·귀중품·소모품, 100+부품ID = 장착 부품
public static class Items
{
    static Color C(float r, float g, float b) => new Color(r, g, b);
    public static readonly Color[] RarCol = { C(.62f, .62f, .62f), C(.35f, .85f, .4f), C(.3f, .6f, 1f), C(.75f, .4f, 1f), C(1f, .78f, .2f) };
    public static readonly string[] RarName = { "일반", "고급", "희귀", "영웅", "전설" };
    public const int Scrap = 0, Wire = 1, Rubber = 2, Circuit = 3, Motor = 4, Lens = 5, Cell = 6, WaspDrv = 7, RocketCore = 8, LeaperJoint = 9, SentinelCore = 10, BastionCell = 11, MotherCore = 12, Drive = 13, Gold = 14, Kit = 15;
    static readonly ItemDef[] mats =
    {
        new(0, "고철", 0, 20, .3f, 8, C(.55f,.55f,.55f), "가장 흔한 강화 재료"),
        new(1, "전선 뭉치", 0, 20, .2f, 10, C(.8f,.5f,.2f), "판매용 잡동사니"),
        new(2, "고무 패킹", 0, 20, .2f, 9, C(.25f,.25f,.28f), "판매용 잡동사니"),
        new(3, "회로 기판", 1, 10, .3f, 35, C(.2f,.6f,.3f), "부품 강화 재료"),
        new(4, "구동 모터", 1, 10, .8f, 45, C(.5f,.5f,.7f), "오른팔·다리 고급 강화 재료"),
        new(5, "센서 렌즈", 1, 10, .3f, 50, C(.3f,.8f,.9f), "머리 고급 강화 재료"),
        new(6, "에너지 셀", 2, 5, 1f, 120, C(.3f,.9f,1f), "코어 고급 강화 재료"),
        new(7, "와스프 드라이버", 1, 10, .5f, 60, C(.9f,.7f,.2f), "와스프 잔해. 등 유닛 고급 강화 재료"),
        new(8, "로켓티어 추진핵", 2, 5, 1f, 140, C(.9f,.3f,.5f), "로켓티어의 부위를 부숴야 나온다. 다연장 미사일 해금 재료"),
        new(9, "리퍼 관절", 1, 10, .7f, 55, C(.7f,.3f,.3f), "리퍼 잔해. 왼팔 고급 강화 재료"),
        new(10, "센티넬 코어", 2, 5, 1f, 150, C(.9f,.2f,.2f), "센티넬의 실드 발생기를 부숴야 나온다. 개틀링 해금 재료"),
        new(11, "바스티온 셀", 2, 5, 2f, 260, C(.9f,.5f,.2f), "바스티온의 부위를 부숴야 나온다. 중장 레그·캐논 해금, +4 강화 재료"),
        new(12, "마더 코어", 4, 1, 5f, 3000, C(1f,.3f,.3f), "군체모함의 심장. +5 강화 재료"),
        new(13, "데이터 드라이브", 2, 5, .2f, 300, C(.4f,.5f,1f), "귀중품. 가볍고 비싸다"),
        new(14, "구시대 금괴", 3, 3, 2f, 800, C(1f,.8f,.2f), "귀중품. 무겁다"),
        new(15, "수리 키트", 1, 3, 1f, 80, C(.3f,.9f,.5f), "R 또는 가방에서 우클릭: 2.5초 시전 후 AP 50% 회복"),
    };
    public static bool IsPart(int item) => item >= 100;
    public static PartDef Part(int item) => Db.Parts[item - 100];
    public static string Name(Stack s) => IsPart(s.Item) ? Part(s.Item).Name + (s.Lv > 0 ? $" +{s.Lv}" : "") : mats[s.Item].Name;
    public static int Rar(int item) { if (!IsPart(item)) return mats[item].Rar; int p = Part(item).Price; return p == 0 ? 0 : p < 1400 ? 1 : p < 1900 ? 2 : 3; }
    public static int Max(int item) => IsPart(item) ? 1 : mats[item].Max;
    public static float Wt(int item) => IsPart(item) ? Part(item).Weight : mats[item].W;
    public static int Val(Stack s) => IsPart(s.Item) ? Math.Max(120, Part(s.Item).Price / 2) + s.Lv * 150 : mats[s.Item].Val;
    public static Color Col(int item) => IsPart(item) ? Part(item).Col : mats[item].Col;
    public static string Desc(int item) => IsPart(item) ? $"[{Db.SlotNames[(int)Part(item).Slot]}] {Part(item).Desc}" + (Part(item).Wpn != Wpn.None ? "\n" + W.Info(Part(item).Wpn) : "") : mats[item].Desc;
    // 부품 강화 비용: 고철 + 회로, +2부터는 부위별 적 재료
    static readonly int[] slotMat = { Lens, Cell, Motor, LeaperJoint, WaspDrv, Motor };
    public static List<(int item, int n)> UpgradeCost(Stack p)
    {
        var l = new List<(int, int)> { (Scrap, 5 + p.Lv * 3) };
        if (p.Lv >= 1) l.Add((Circuit, p.Lv));
        if (p.Lv >= 2) l.Add((slotMat[(int)Part(p.Item).Slot], p.Lv - 1));
        if (p.Lv == 3) l.Add((BastionCell, 1));      // +4: 바스티온을 잡아야 한다
        if (p.Lv == 4) l.Add((MotherCore, 1));       // +5: 보스를 잡아야 한다
        return l;
    }
    public static int UpgradeCredits(Stack p) => 300 * (p.Lv + 1);
    public static float SearchTime(int item) => new[] { .6f, 1.0f, 1.6f, 2.2f, 2.2f }[Rar(item)];
    public static bool SafeOk(int item) => Rar(item) <= 2;   // 안전 주머니에는 희귀 등급까지만
}

// 칸 가방: 같은 재료는 한 칸에 쌓이고, 칸이 다 차면 못 줍는다
public class Inv
{
    public Stack[] S;
    public Inv(int n) { S = new Stack[n]; }
    public float Weight { get { float w = 0; foreach (var s in S) if (s != null) w += Items.Wt(s.Item) * s.N; return w; } }
    public int Count(int item) { int c = 0; foreach (var s in S) if (s != null && s.Item == item) c += s.N; return c; }
    public bool CanAdd(Stack st, int from = 0)
    {
        int left = st.N; int max = Items.Max(st.Item);
        for (int i = from; i < S.Length; i++) { if (S[i] == null) left -= max; else if (S[i].Item == st.Item && max > 1) left -= max - S[i].N; if (left <= 0) return true; }
        return false;
    }
    // 남은 개수를 돌려준다(0이면 전부 들어감). from: 이 칸부터 채운다(안전 주머니 건너뛰기)
    public int Add(Stack st, int from = 0)
    {
        int left = st.N; int max = Items.Max(st.Item);
        if (max > 1) for (int i = from; i < S.Length && left > 0; i++) if (S[i] != null && S[i].Item == st.Item && S[i].N < max) { int k = Math.Min(left, max - S[i].N); S[i].N += k; left -= k; }
        for (int i = from; i < S.Length && left > 0; i++) if (S[i] == null) { int k = Math.Min(left, max); S[i] = new Stack { Item = st.Item, N = k, Lv = st.Lv }; left -= k; }
        return left;
    }
    public bool Take(int item, int n)
    {
        if (Count(item) < n) return false;
        for (int i = S.Length - 1; i >= 0 && n > 0; i--) if (S[i] != null && S[i].Item == item) { int k = Math.Min(n, S[i].N); S[i].N -= k; n -= k; if (S[i].N <= 0) S[i] = null; }
        return true;
    }
}

public class Save
{
    public const int StashSize = 80;
    public string Name { get; set; } = "레이더";
    public int Credits { get; set; } = 800;
    public Stack[] Stash { get; set; } = new Stack[StashSize];
    public Stack[] Equip { get; set; }
    public int[] BasicLv { get; set; } = new int[6];
    public int SafeSlot { get; set; } = 2;
    public int Raids { get; set; }
    public bool InRaid { get; set; }          // 출격 중 강제 종료하면 다음 실행 때 사망 정산
    public int KitCarry { get; set; } = 3;     // 챙겨 나갈 수리 키트 수
    public bool Insured { get; set; }          // 이번 출격 보험: 죽어도 장착 부품을 잃지 않는다(1회)
    public List<int> Unlocked { get; set; } = new() { 9 };
    public int Extracts { get; set; }

    static string Path => ProjectSettings.GlobalizePath("user://save2.json");
    public static Save Load()
    {
        Save s = null;
        try { if (System.IO.File.Exists(Path)) s = JsonSerializer.Deserialize<Save>(System.IO.File.ReadAllText(Path)); } catch { }
        if (s == null || s.Equip == null || s.Equip.Length != 6 || s.Stash == null || s.Stash.Length != StashSize)
        {
            s = new Save(); s.Equip = new Stack[6]; for (int i = 0; i < 6; i++) s.Equip[i] = new Stack { Item = 100 + i };
            s.Stash[0] = new Stack { Item = Items.Kit, N = 3 }; s.Stash[1] = new Stack { Item = Items.Kit, N = 2 };
        }
        s.Unlocked ??= new() { 9 };
        return s;
    }
    public void Write() { try { System.IO.File.WriteAllText(Path, JsonSerializer.Serialize(this)); } catch { } }
    public Inv StashInv => new Inv(0) { S = Stash };
    public int[] EquipDefs() => Equip.Select(e => e.Item - 100).ToArray();
    public int[] EquipLvs() => Equip.Select(e => e.Lv).ToArray();
    public bool IsBasic(int slot) => Equip[slot].Item == 100 + slot;
    // 보험료: 출격하는 순간의 장착(강화 포함)으로 계산해 그때 낸다
    public int InsCost() { int c = 150; for (int s = 0; s < 6; s++) if (s != SafeSlot && !IsBasic(s)) c += Items.Part(Equip[s].Item).Price / 5 + Equip[s].Lv * 150; return c; }
    // 사망: 안전 소켓을 뺀 장착 부품(기본 부품 제외)을 잃는다
    public List<string> LoseEquipped()
    {
        var lost = new List<string>();
        for (int s = 0; s < 6; s++)
        {
            if (s == SafeSlot || IsBasic(s)) continue;
            lost.Add(Items.Name(Equip[s])); Equip[s] = new Stack { Item = 100 + s, Lv = BasicLv[s] };
        }
        return lost;
    }
}

public class Loadout
{
    public PartDef[] D = new PartDef[6]; public int[] Lv = new int[6];
    public static Loadout From(int[] defs, int[] lvs = null)
    {
        var l = new Loadout();
        for (int i = 0; i < 6; i++) { l.D[i] = Db.Parts[defs[i]]; l.Lv[i] = lvs?[i] ?? 0; }
        return l;
    }
    float K(int i) => 1 + .1f * Lv[i];
    public float MaxAp { get { float a = 0; for (int i = 0; i < 6; i++) a += D[i].Ap * K(i); return a; } }
    public float EnMax => D[1].A * K(1);
    public float EnRegen => D[1].B * K(1) - Db.EnLoad(WR) - Db.EnLoad(WB);
    public int QbCount => (int)(EnMax / (T.QbCost * EnMult(0)));
    // 지속 초당 피해: 장전·과열 냉각 시간을 포함한다
    public float Dps { get { var w = W.Get(WR); float per = w.Dmg * w.Pellets * DmgR; if (w.HeatPer > 0) { float shots = 100 / w.HeatPer; return per * shots / (shots * w.Rate + 100 / w.Cool + .5f); } return per * w.Mag / (w.Mag * w.Rate + w.Reload); } }
    public bool Overweight => Weight > Load;
    public float Weight => D.Sum(d => d.Weight);
    public float Load => D[5].A * K(5);
    public float AimRange => D[0].A * K(0);          // 머리: 유효 조준 거리(탄 퍼짐이 줄어든다)
    public float DmgR => K(2); public float DmgL => K(3); public float DmgB => K(4);
    public Wpn WR => D[2].Wpn; public Wpn WL => D[3].Wpn; public Wpn WB => D[4].Wpn;
    public bool ReverseJoint => D[5].Id == 14;
    public float Stability => (D[5].Id == 15 ? 1500 : D[5].Id == 14 ? 850 : 1100) * K(5);   // 자세 안정: 이만큼 충격이 쌓이면 스태거
    public int BagSlots => D[1].Id == 7 ? 20 : D[1].Id == 8 ? 14 : 16;   // 코어가 가방 칸 수를 정한다(ARC의 증강기 자리)
    public float Ratio(float bag) => (Weight + bag) / Load;
    public float EnMult(float bag) { float r = Ratio(bag); return 1 + r * r * .6f; }
    public float SpeedMult(float bag) => Mathf.Clamp(1.2f - .35f * Ratio(bag), .5f, 1.1f) * D[4].A * D[5].B;
}

public static class M
{
    static readonly Dictionary<string, StandardMaterial3D> cache = new();
    public static StandardMaterial3D Mat(Color c, bool glow = false, float alpha = 1)
    {
        string k = c.ToHtml() + glow + alpha;
        if (cache.TryGetValue(k, out var m)) return m;
        m = new StandardMaterial3D { AlbedoColor = new Color(c.R, c.G, c.B, alpha), Roughness = .8f };
        if (glow) { m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded; }
        if (alpha < 1) m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        cache[k] = m; return m;
    }
    static readonly BoxMesh box = new() { Size = Vector3.One };
    public static MeshInstance3D Box(Node parent, Vector3 pos, Vector3 size, Color c, bool glow = false)
    {
        var mi = new MeshInstance3D { Mesh = box, Position = pos, Scale = size, MaterialOverride = Mat(c, glow) };
        parent.AddChild(mi); return mi;
    }
}

public partial class Fade : MeshInstance3D
{
    public float Life = .1f, Grow = 0; float t; Vector3 s0;
    public override void _Ready() { s0 = Scale; }
    public override void _Process(double d)
    {
        t += (float)d; if (t >= Life) { QueueFree(); return; }
        if (Grow > 0) Scale = s0 * (1 + Grow * t / Life);
    }
}

public static class Fx
{
    static readonly BoxMesh box = new() { Size = Vector3.One };
    static readonly SphereMesh sph = new() { Radius = 1, Height = 2, RadialSegments = 12, Rings = 6 };
    public static void Tracer(Node parent, Vector3 a, Vector3 b, Color c, float w = .06f, float life = .07f)
    {
        float len = a.DistanceTo(b); if (len < .05f) return;
        var f = new Fade { Mesh = box, MaterialOverride = M.Mat(c, true), Life = life };
        parent.AddChild(f);
        f.GlobalPosition = (a + b) / 2;
        var dir = (b - a) / len;
        var up = Mathf.Abs(dir.Y) > .98f ? Vector3.Right : Vector3.Up;
        f.GlobalBasis = Basis.LookingAt(dir, up) * Basis.FromScale(new Vector3(w, w, len));
    }
    public static void Boom(Node parent, Vector3 p, float r, Color c, float life = .25f)
    {
        var f = new Fade { Mesh = sph, MaterialOverride = M.Mat(c, true, .55f), Life = life, Grow = 1.2f };
        parent.AddChild(f); f.GlobalPosition = p; f.Scale = Vector3.One * r * .45f;
        if (r >= 2 && r < 12 && parent is Node3D n3 && n3.IsInsideTree()) Vfx.Explosion(n3, p, r, c);
    }
}

// 입력 래퍼. 자동 점검용 봇이 키를 대신 누를 수 있게 한다.
public static class In
{
    public static bool Bot; public static readonly HashSet<Key> Keys = new(); public static readonly HashSet<MouseButton> Btns = new();
    public static bool Key(Key k) => Bot ? Keys.Contains(k) : Input.IsKeyPressed(k);
    public static bool Btn(MouseButton b) => Bot ? Btns.Contains(b) : Input.IsMouseButtonPressed(b);
}
