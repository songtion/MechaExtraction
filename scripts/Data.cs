using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// ===== 조절 수치: 속도감은 여기서 맞춘다 =====
public static class T
{
    // 평소에는 걷는 엄폐 사격전. 부스터는 EN을 쓰는 순간에만 빠르다
    public static float Walk = 5.46f;       // 걷기(12-14 +30%)
    public static float AirBoost = 9f;      // 공중 수평 이동(+20%)
    public static float QbSpeed = 12f;      // Ctrl 짧게: 회피 순간 속도(약 1.5m)
    public static float QbTime = 0.22f;
    public static float QbCd = 0.55f;
    public static float QbCost = 170f;
    public static float DodgeInv = 0.2f;    // 회피 직후 무적
    public static float AbHold = 0.25f;     // Ctrl을 이만큼 넘게 누르고 있으면 부스트로 이어진다
    public static float AbSpeed = 15.12f;   // Ctrl 길게: 360도 부스트(+20%)
    public static float AbDrain = 416f;
    public const float AbStart = 130f, AbMaxPitch = 25f, AbTurn = 90f;   // 시동 EN, 상향 한계(도), 선회(도/초)
    public static float RollerMul = 1.35f;  // 롤러 레그: 지상 이동 배율
    public static float Ascend = 12f;       // 점프 부스터 상승 속도(+20%)
    public static float AscendDrain = 185f;
    public static float Jump = 7.5f;
    public static float Gravity = 24f;
    public static float EnDelay = 0.9f;     // EN 회복 시작 지연
    public static float RaidSeconds = 20 * 60f;
    public const float KickCd = 2.0f, KickCost = 150f, KitCast = 2.5f;
    public const int Port = 24565;
    public const uint LWorld = 1, LPlayer = 2, LEnemy = 4;
}

// 장착 자리 12개(AC6식): 프레임 5 + 무기 4 + 내장(FCS·제너레이터) 2 + 확장 기능 1. 손 무기는 어느 손에나, 어깨 무기는 어느 어깨에나
public enum Slot { Head, Core, Arms, Legs, Booster, HandR, HandL, ShoulderR, ShoulderL, Fcs, Gen, Exp }
public enum Cat { Head, Core, Arms, Legs, Booster, Hand, Shoulder, Fcs, Gen, Exp }
public enum Wpn
{
    None, Rifle, Shotgun, Gatling, Blade, HeavyBlade, Missile4, Missile8, Cannon,
    Smg, BurstRifle, Handgun, Coil, Laser, LaserPistol, Plasma, Pulse, Bazooka, Grenade, Flamer, Needle, HandMissile,   // 손 사격
    Slicer, Lance, Saw, Baton, WaveBlade,                                                                                 // 손 근접
    VMissile, SplitMissile, PlasmaMissile, GCannon, LaserCannon, Shield, Drone,                                          // 어깨
}

public class PartDef
{
    public int Id; public string Name; public Cat Cat; public float Weight, Ap; public int Price;
    public Wpn Wpn; public float A, B; public Color Col; public string Desc;
    public PartDef(int id, string name, Cat cat, float w, float ap, int price, Wpn wpn, float a, float b, Color col, string desc)
    { Id = id; Name = name; Cat = cat; Weight = w; Ap = ap; Price = price; Wpn = wpn; A = a; B = b; Col = col; Desc = desc; }
    public Slot Slot => Db.HomeSlot(Cat);
}

public static class Db
{
    public const int NS = 12;
    public static readonly string[] SlotNames = { "머리", "코어", "팔", "다리", "부스터", "오른손", "왼손", "오른어깨", "왼어깨", "FCS", "제너레이터", "확장 기능" };
    public static readonly string[] CatNames = { "머리", "코어", "팔", "다리", "부스터", "손 무기", "어깨 무기", "FCS", "제너레이터", "확장 기능" };
    public static readonly string[] SlotKeys = { "", "", "", "", "", "좌클릭", "F", "E", "Q", "", "", "G" };
    // 자리마다의 기본 부품(잃지 않는다). 0~8은 자리 번호와 같고, 내장·확장은 23~25
    public static int BasicId(int slot) => slot < 9 ? slot : 23 + slot - 9;
    static Color C(float r, float g, float b) => new Color(r, g, b);
    // A/B 의미: 머리 A=유효 조준 거리 / 코어 A=EN 용량 B=EN 회복 / 팔 A=사격 피해 배율 B=근접 피해 배율 / 다리 A=적재 한계 B=속도 배율 / 부스터 A=추력 배율
    // 0~8은 기본 부품(자리 번호와 같다): 잃지 않고 몇 번이든 끼울 수 있다
    public static readonly PartDef[] Parts =
    {
        new(0, "기본 센서 헤드기어", Cat.Head, 2, 300, 0, Wpn.None, 140, 0, C(.6f,.6f,.65f), "유효 조준 140m"),
        new(1, "기본 코어", Cat.Core, 8, 1400, 0, Wpn.None, 2000, 330, C(.6f,.6f,.65f), "EN 2000 / 회복 330, 가방 5x4"),
        new(2, "기본 프레임 팔", Cat.Arms, 5, 500, 0, Wpn.None, 1, 1, C(.6f,.6f,.65f), "사격 x1.0 / 근접 x1.0"),
        new(3, "기본 2족 레그", Cat.Legs, 9, 900, 0, Wpn.None, 60, 1, C(.6f,.6f,.65f), "적재 60"),
        new(4, "기본 윙 부스터", Cat.Booster, 6, 300, 0, Wpn.None, 1, 0, C(.6f,.6f,.65f), "추력 x1.0"),
        new(5, "기본 라이플", Cat.Hand, 3, 100, 0, Wpn.Rifle, 0, 0, C(.6f,.6f,.65f), "연사 라이플"),
        new(6, "기본 펄스 블레이드", Cat.Hand, 3, 100, 0, Wpn.Blade, 0, 0, C(.6f,.6f,.65f), "돌진 베기"),
        new(7, "기본 4연장 미사일", Cat.Shoulder, 4, 50, 0, Wpn.Missile4, 0, 0, C(.6f,.6f,.65f), "4연장 미사일"),
        new(8, "비어 있음", Cat.Shoulder, 0, 0, 0, Wpn.None, 0, 0, C(.35f,.35f,.38f), "무기 없음(가볍다)"),
        new(9, "장거리 스코프 헤드기어", Cat.Head, 3, 280, 900, Wpn.None, 220, 0, C(.3f,.8f,.9f), "유효 조준 220m"),
        new(10, "대용량 제너레이터 코어", Cat.Core, 18, 1800, 1500, Wpn.None, 3000, 300, C(.9f,.6f,.2f), "EN 3000, 가방 5x5, 무거움"),
        new(11, "경량 고회복 코어", Cat.Core, 6, 1100, 1300, Wpn.None, 1700, 480, C(.4f,.9f,.5f), "EN 1700 / 회복 480, 가방 5x3"),
        new(12, "중장갑 팔", Cat.Arms, 11, 800, 1400, Wpn.None, .95f, 1.2f, C(.8f,.35f,.3f), "근접 x1.2 / 사격 x0.95, 튼튼함"),
        new(13, "정밀 사격 팔", Cat.Arms, 4, 380, 1300, Wpn.None, 1.15f, .9f, C(.3f,.6f,.95f), "사격 x1.15 / 근접 x0.9, 가벼움"),
        new(14, "역관절 레그", Cat.Legs, 7, 700, 1500, Wpn.None, 48, 1.08f, C(.3f,.9f,.7f), "높은 점프, 회피·부스트 속도 x1.3, 대신 부스터 EN 소모 x1.6, 적재 48"),
        new(15, "중장 레그", Cat.Legs, 14, 1500, 1700, Wpn.None, 90, .9f, C(.7f,.4f,.3f), "적재 90, 느림"),
        new(16, "롤러 레그", Cat.Legs, 8, 650, 1600, Wpn.None, 52, 1f, C(.95f,.8f,.25f), "지상에서 미끄러지듯 빠르다(x1.35), 점프 낮음, 자세 안정 낮음"),
        new(17, "고출력 부스터", Cat.Booster, 10, 300, 1700, Wpn.None, 1.15f, 0, C(.9f,.45f,.9f), "추력 +15%, EN 회복 -50"),
        new(18, "산탄포", Cat.Hand, 5, 150, 1100, Wpn.Shotgun, 0, 0, C(.9f,.5f,.2f), "근거리 충격 누적"),
        new(19, "개틀링", Cat.Hand, 13, 200, 1800, Wpn.Gatling, 0, 0, C(.8f,.8f,.2f), "초고속 연사, EN 회복 -40"),
        new(20, "파일 벙커", Cat.Hand, 10, 200, 1600, Wpn.HeavyBlade, 0, 0, C(.9f,.2f,.3f), "느리고 치명적인 한 방"),
        new(21, "8연장 미사일", Cat.Shoulder, 12, 100, 2000, Wpn.Missile8, 0, 0, C(.5f,.4f,.9f), "8연장 미사일, EN 회복 -30"),
        new(22, "직사 캐논", Cat.Shoulder, 11, 120, 2200, Wpn.Cannon, 0, 0, C(.2f,.5f,.9f), "직사 캐논, EN 회복 -60"),
        // ----- 내장·확장 기본 부품 (A/B: FCS A=미사일 유도 배율 B=총 탄 퍼짐 배율 / 제너레이터 A=EN 용량 배율 B=EN 회복 배율) -----
        new(23, "기본 FCS", Cat.Fcs, 1, 0, 0, Wpn.None, 1, 1, C(.6f,.6f,.65f), "미사일 유도 x1.0 / 탄 퍼짐 x1.0"),
        new(24, "기본 제너레이터", Cat.Gen, 5, 0, 0, Wpn.None, 1, 1, C(.6f,.6f,.65f), "EN 용량 x1.0 / 회복 x1.0"),
        new(25, "어설트 펄스", Cat.Exp, 0, 0, 0, Wpn.None, 0, 0, C(.5f,.9f,1f), "G: 주변에 충격파(탄 지우기 + 큰 충격), 출격당 3회"),
        // ----- 프레임 추가 -----
        new(26, "중장갑 헤드", Cat.Head, 5, 620, 1200, Wpn.None, 115, 0, C(.6f,.5f,.4f), "유효 조준 115m, 튼튼함"),
        new(27, "강화 장갑 코어", Cat.Core, 16, 2200, 1800, Wpn.None, 1600, 290, C(.55f,.55f,.7f), "AP 높음, EN 1600 / 회복 290, 가방 5x4"),
        new(28, "근접 특화 팔", Cat.Arms, 7, 560, 1500, Wpn.None, .85f, 1.35f, C(.95f,.5f,.6f), "근접 x1.35 / 사격 x0.85"),
        new(29, "탱크 레그", Cat.Legs, 22, 2300, 2400, Wpn.None, 145, .8f, C(.45f,.5f,.35f), "무한궤도: 벽에 대고 W를 누르면 건물을 타고 오른다. 적재 145, 자세 안정 최고, Space 상승 부스터가 약하다, 무거운 어깨 무기를 멈추지 않고 쏜다"),
        new(30, "4족 레그", Cat.Legs, 14, 1350, 2200, Wpn.None, 105, .92f, C(.5f,.4f,.8f), "공중에서 Space를 길게: 제자리에 떠서 버틴다(호버). 적재 105, 무거운 어깨 무기를 멈추지 않고 쏜다"),
        new(31, "고효율 부스터", Cat.Booster, 5, 260, 1400, Wpn.None, .95f, .7f, C(.4f,.8f,.6f), "추력 x0.95, 회피 EN -30%"),
        new(32, "순간 가속 부스터", Cat.Booster, 8, 280, 1800, Wpn.None, 1.02f, 1.25f, C(1f,.55f,.3f), "회피가 더 멀리(x1.45) 튄다, 회피 EN +25%"),
        // ----- FCS·제너레이터·확장 기능 추가 -----
        new(33, "근접전 FCS", Cat.Fcs, 1, 0, 1300, Wpn.None, .8f, .65f, C(.9f,.5f,.4f), "총 탄 퍼짐 x0.65 / 미사일 유도 x0.8"),
        new(34, "미사일 FCS", Cat.Fcs, 1, 0, 1500, Wpn.None, 1.8f, 1.05f, C(.5f,.6f,1f), "미사일 유도 x1.8 / 탄 퍼짐 x1.05"),
        new(35, "대용량 제너레이터", Cat.Gen, 9, 0, 1500, Wpn.None, 1.35f, .85f, C(.9f,.7f,.3f), "EN 용량 x1.35 / 회복 x0.85, 무거움"),
        new(36, "고속 충전 제너레이터", Cat.Gen, 6, 0, 1600, Wpn.None, .85f, 1.4f, C(.3f,.9f,.9f), "EN 용량 x0.85 / 회복 x1.4"),
        new(37, "광선 출력 제너레이터", Cat.Gen, 7, 0, 1900, Wpn.None, 1, .95f, C(.6f,.4f,1f), "광선·플라스마·펄스(에너지) 무기 위력 x1.25"),
        new(38, "펄스 장막", Cat.Exp, 0, 0, 1500, Wpn.None, 0, 0, C(.4f,.7f,1f), "G: 10초간 피해 1500을 대신 받는 장막, 출격당 2회"),
        new(39, "보호 펄스", Cat.Exp, 0, 0, 1700, Wpn.None, 0, 0, C(.4f,1f,.8f), "G: 제자리에 8초간 탄을 막는 반구(반경 8m), 출격당 2회"),
        new(40, "최후 장갑", Cat.Exp, 0, 0, 2000, Wpn.None, 0, 0, C(1f,.4f,.3f), "자동: 격파될 피해를 한 번 버티고 AP 1, 3초 무적"),
        // ----- 손 무기 추가: 사격 -----
        new(41, "단기관단총", Cat.Hand, 3, 90, 1100, Wpn.Smg, 0, 0, C(.6f,.8f,.5f), "아주 빠른 연사, 가까이서 강하다"),
        new(42, "점사 소총", Cat.Hand, 4, 110, 1200, Wpn.BurstRifle, 0, 0, C(.5f,.7f,.8f), "한 번 당기면 3발 점사"),
        new(43, "충격 권총", Cat.Hand, 2, 80, 1000, Wpn.Handgun, 0, 0, C(.8f,.7f,.4f), "한 발씩, 충격이 크다"),
        new(44, "코일 소총", Cat.Hand, 6, 120, 1700, Wpn.Coil, 0, 0, C(.4f,.6f,.9f), "길게 눌러 충전 → 놓으면 강한 한 발"),
        new(45, "광선 소총", Cat.Hand, 6, 110, 1800, Wpn.Laser, 0, 0, C(.4f,.9f,1f), "에너지(과열식). 길게 눌러 충전하면 관통 광선"),
        new(46, "광선 권총", Cat.Hand, 3, 80, 1300, Wpn.LaserPistol, 0, 0, C(.5f,1f,.9f), "에너지(과열식), 빠른 단발"),
        new(47, "플라스마 소총", Cat.Hand, 7, 120, 1900, Wpn.Plasma, 0, 0, C(.7f,.4f,1f), "에너지(과열식), 맞은 자리에서 터진다"),
        new(48, "펄스 건", Cat.Hand, 4, 90, 1400, Wpn.Pulse, 0, 0, C(.3f,.6f,1f), "에너지(과열식), 아주 빠르고 충격이 낮다"),
        new(49, "로켓포", Cat.Hand, 9, 150, 1800, Wpn.Bazooka, 0, 0, C(.6f,.6f,.3f), "느린 폭발탄, 충격이 아주 크다"),
        new(50, "유탄 발사기", Cat.Hand, 8, 140, 1700, Wpn.Grenade, 0, 0, C(.5f,.55f,.3f), "포물선으로 날아가 넓게 터진다"),
        new(51, "화염 방사기", Cat.Hand, 7, 130, 1500, Wpn.Flamer, 0, 0, C(1f,.45f,.2f), "아주 가까이에서 불길을 뿜는다(과열식)"),
        new(52, "스턴 니들", Cat.Hand, 8, 130, 2000, Wpn.Needle, 0, 0, C(1f,.9f,.3f), "느린 바늘 한 발, 충격으로 자세를 무너뜨린다"),
        new(53, "손 미사일 발사기", Cat.Hand, 6, 110, 1600, Wpn.HandMissile, 0, 0, C(.8f,.5f,.6f), "당기면 유도 미사일 4발"),
        // ----- 손 무기 추가: 근접 -----
        new(54, "광선 회전날", Cat.Hand, 3, 100, 1400, Wpn.Slicer, 0, 0, C(.9f,.4f,1f), "빠른 5연격, 넓게 벤다"),
        new(55, "돌격 창", Cat.Hand, 6, 120, 1700, Wpn.Lance, 0, 0, C(.4f,1f,.6f), "길게 눌러 14m 돌진 찌르기"),
        new(56, "체인톱", Cat.Hand, 8, 140, 1600, Wpn.Saw, 0, 0, C(.9f,.6f,.2f), "누르고 있는 동안 계속 갈아 낸다"),
        new(57, "전격봉", Cat.Hand, 4, 110, 1300, Wpn.Baton, 0, 0, C(.9f,.9f,.3f), "약하지만 충격이 아주 크다"),
        new(58, "광파 대검", Cat.Hand, 10, 160, 2300, Wpn.WaveBlade, 0, 0, C(.6f,.8f,1f), "느린 대검. 길게 눌러 베면 빛의 파동이 날아간다"),
        // ----- 어깨 무기 추가 -----
        new(59, "수직 미사일", Cat.Shoulder, 7, 80, 1500, Wpn.VMissile, 0, 0, C(.6f,.5f,.4f), "위로 솟았다가 내리꽂힌다(엄폐 너머)"),
        new(60, "분열 미사일", Cat.Shoulder, 8, 90, 1700, Wpn.SplitMissile, 0, 0, C(.8f,.6f,.3f), "날아가다 셋으로 갈라진다"),
        new(61, "플라스마 미사일", Cat.Shoulder, 9, 90, 1900, Wpn.PlasmaMissile, 0, 0, C(.6f,.4f,1f), "느리지만 넓게 터지는 에너지 미사일"),
        new(62, "유탄 캐논", Cat.Shoulder, 13, 130, 2100, Wpn.GCannon, 0, 0, C(.5f,.5f,.3f), "포물선 대형 유탄, 폭발이 매우 넓다"),
        new(63, "광선 캐논", Cat.Shoulder, 14, 120, 2500, Wpn.LaserCannon, 0, 0, C(.4f,.9f,1f), "1초 충전 뒤 길게 뻗는 관통 광선"),
        new(64, "펄스 방패", Cat.Shoulder, 6, 200, 1500, Wpn.Shield, 0, 0, C(.4f,.8f,1f), "누르면 3초간 앞쪽 피해 -80%, 충격 -70%"),
        new(65, "광선 드론", Cat.Shoulder, 7, 80, 2000, Wpn.Drone, 0, 0, C(.5f,1f,.8f), "드론 둘을 띄워 12초간 표적을 자동으로 쏜다"),
    };
    public static Slot HomeSlot(Cat c) => c == Cat.Hand ? Slot.HandR : c == Cat.Shoulder ? Slot.ShoulderR : (int)c >= 7 ? (Slot)((int)c + 2) : (Slot)(int)c;
    public static bool Fits(PartDef d, int slot) => slot < 5 ? (int)d.Cat == slot : slot <= 6 ? d.Cat == Cat.Hand : slot <= 8 ? d.Cat == Cat.Shoulder : (int)d.Cat == slot - 2;
    // 무기·부스터의 EN 부하: 무거운 장비는 제너레이터 회복을 깎는다
    public static float EnLoad(Wpn w) => w switch { Wpn.Gatling => 40, Wpn.Cannon => 60, Wpn.Missile8 => 30, Wpn.LaserCannon => 70, Wpn.GCannon => 50, Wpn.Drone => 40, Wpn.Laser or Wpn.Plasma => 25, _ => 0 };
    public static float EnLoad(PartDef d) => d.Id == 17 ? 50 : EnLoad(d.Wpn);
    // 상점 해금: 적에게서 뜯은 재료를 납품해야 살 수 있다
    public static readonly Dictionary<int, (int item, int n)> Unlock = new()
    {
        { 9, (Items.Lens, 4) }, { 10, (Items.Cell, 3) }, { 11, (Items.WaspDrv, 4) }, { 12, (Items.LeaperJoint, 3) }, { 13, (Items.Lens, 3) },
        { 14, (Items.LeaperJoint, 2) }, { 15, (Items.BastionCell, 2) }, { 16, (Items.WaspDrv, 3) }, { 17, (Items.RocketCore, 1) },
        { 19, (Items.SentinelCore, 2) }, { 20, (Items.LeaperJoint, 4) }, { 21, (Items.RocketCore, 2) }, { 22, (Items.BastionCell, 1) },
        { 29, (Items.BastionCell, 2) }, { 30, (Items.LeaperJoint, 3) }, { 37, (Items.SentinelCore, 1) }, { 40, (Items.Cell, 3) }, { 45, (Items.Lens, 4) }, { 47, (Items.SentinelCore, 2) },
        { 52, (Items.BastionCell, 1) }, { 58, (Items.LeaperJoint, 4) }, { 62, (Items.BastionCell, 1) }, { 63, (Items.SentinelCore, 2) }, { 65, (Items.RocketCore, 2) },
    };
    public static string WpnName(Wpn w) => W.Get(w)?.Name ?? "-";
}

// 무기 세부 수치(AC6식). 사격: 이상 거리까지 100%, 유효 거리 밖은 도탄(35%). 스태거 중엔 직격 보정 배율.
public class WDef
{
    public Wpn Id; public string Name; public bool Melee, Back;
    public float Dmg, Imp, Direct, Ideal, Eff, Rate, Reload, Spread, Recoil, HeatPer, Cool;
    public int Mag, Pellets = 1, Salvo, Combo = 1;
    public float Lunge, LungeSpeed = 10, ChargeLunge = 6, Reach, Arc, Windup, Cd, ChargeTime, ChargeMult, ProjSpeed, Blast;
    // 작동 방식: Mode 0 연사 / 1 단발 / 2 점사 / 3 충전(누르고 놓기) / 4 화염(짧은 원뿔)
    public int Mode, Burst = 1; public float BurstGap = .07f;
    public int Proj = -1;                     // -1 즉발 / 0 유도 미사일 / 1 직사 포탄 / 2 포물선 유탄 / 3 플라스마 탄 / 4 바늘
    public bool Beam, Energy, Pierce;         // 광선 표시 / 에너지 무기(제너레이터 보정) / 관통
    public Color Tint = new(1, .9f, .5f);
    public bool Saw, Wave;                    // 근접: 누르는 동안 연속 / 충전 베기에서 파동 발사
    public int SKind;                         // 어깨: 0 미사일 1 직사 캐논 2 수직 미사일 3 분열 미사일 4 광선 캐논 5 방패 6 드론 7 유탄 캐논
}
public static class W
{
    public static readonly WDef[] All =
    {
        new() { Id = Wpn.Rifle, Name = "RF 돌격 라이플", Dmg = 11, Imp = 8, Direct = 1.55f, Ideal = 40, Eff = 75, Rate = .1f, Mag = 30, Reload = 1.7f, Spread = .009f, Recoil = .008f },
        new() { Id = Wpn.Shotgun, Name = "SG 산탄포", Dmg = 16, Imp = 26, Direct = 1.4f, Ideal = 26, Eff = 55, Rate = .5f, Mag = 2, Reload = 1.9f, Spread = .055f, Recoil = .05f, Pellets = 9 },
        new() { Id = Wpn.Gatling, Name = "GA 개틀링", Dmg = 18, Imp = 10, Direct = 1.3f, Ideal = 80, Eff = 150, Rate = .045f, Spread = .02f, Recoil = .004f, HeatPer = 1.5f, Cool = 45 },
        new() { Id = Wpn.Blade, Name = "펄스 블레이드", Melee = true, Dmg = 150, Imp = 80, Direct = 2.3f, Combo = 3, Lunge = 2.8f, LungeSpeed = 10, Reach = 3.2f, Arc = 130, Windup = .08f, Cd = 1.6f, ChargeTime = .6f, ChargeMult = 2.6f, ChargeLunge = 7 },
        new() { Id = Wpn.HeavyBlade, Name = "파일 벙커", Melee = true, Dmg = 420, Imp = 230, Direct = 2.7f, Combo = 1, Lunge = 2f, LungeSpeed = 8, Reach = 3.0f, Arc = 50, Windup = .3f, Cd = 3.2f, ChargeTime = .9f, ChargeMult = 2.4f, ChargeLunge = 4 },
        new() { Id = Wpn.Missile4, Name = "4연장 미사일", Back = true, Dmg = 60, Imp = 65, Direct = 1.2f, Salvo = 4, ProjSpeed = 85, Blast = 3.5f, Cd = 4.5f, Ideal = 300, Eff = 300 },
        new() { Id = Wpn.Missile8, Name = "8연장 미사일", Back = true, Dmg = 52, Imp = 55, Direct = 1.2f, Salvo = 8, ProjSpeed = 85, Blast = 3.5f, Cd = 6f, Ideal = 300, Eff = 300 },
        new() { Id = Wpn.Cannon, Name = "직사 캐논", Back = true, SKind = 1, Dmg = 300, Imp = 270, Direct = 1.8f, Salvo = 1, ProjSpeed = 160, Blast = 6f, Cd = 3.5f, Ideal = 400, Eff = 400 },
        // ----- 손 사격 -----
        new() { Id = Wpn.Smg, Name = "SM 단기관단총", Dmg = 12, Imp = 7, Direct = 1.25f, Ideal = 45, Eff = 90, Rate = .055f, Mag = 50, Reload = 1.5f, Spread = .02f, Recoil = .005f },
        new() { Id = Wpn.BurstRifle, Name = "BR 점사 소총", Mode = 2, Burst = 3, BurstGap = .07f, Dmg = 34, Imp = 22, Direct = 1.5f, Ideal = 120, Eff = 210, Rate = .45f, Mag = 24, Reload = 2f, Spread = .007f, Recoil = .01f },
        new() { Id = Wpn.Handgun, Name = "HG 충격 권총", Mode = 1, Dmg = 70, Imp = 85, Direct = 1.3f, Ideal = 50, Eff = 95, Rate = .3f, Mag = 10, Reload = 1.4f, Spread = .012f, Recoil = .03f },
        new() { Id = Wpn.Coil, Name = "CR 코일 소총", Mode = 3, Dmg = 75, Imp = 50, Direct = 1.6f, Ideal = 150, Eff = 260, Rate = .5f, Mag = 8, Reload = 2.4f, Spread = .004f, Recoil = .03f, ChargeTime = .9f, ChargeMult = 2.8f, Tint = new(.5f, .8f, 1) },
        new() { Id = Wpn.Laser, Name = "LR 광선 소총", Mode = 3, Beam = true, Energy = true, Dmg = 90, Imp = 40, Direct = 1.7f, Ideal = 140, Eff = 240, Rate = .6f, HeatPer = 14, Cool = 30, Spread = .003f, Recoil = .02f, ChargeTime = 1.1f, ChargeMult = 3.2f, Tint = new(.4f, .95f, 1) },
        new() { Id = Wpn.LaserPistol, Name = "LH 광선 권총", Mode = 1, Beam = true, Energy = true, Dmg = 48, Imp = 24, Direct = 1.5f, Ideal = 70, Eff = 130, Rate = .18f, HeatPer = 9, Cool = 40, Spread = .008f, Recoil = .015f, Tint = new(.5f, 1, .9f) },
        new() { Id = Wpn.Plasma, Name = "PR 플라스마 소총", Proj = 3, Energy = true, Dmg = 80, Imp = 60, Direct = 1.4f, Ideal = 100, Eff = 180, Rate = .55f, HeatPer = 16, Cool = 30, ProjSpeed = 110, Blast = 3.2f, Spread = .006f, Recoil = .025f, Tint = new(.75f, .45f, 1) },
        new() { Id = Wpn.Pulse, Name = "PG 펄스 건", Beam = true, Energy = true, Dmg = 13, Imp = 5, Direct = 1.2f, Ideal = 60, Eff = 110, Rate = .04f, HeatPer = 2.2f, Cool = 45, Spread = .018f, Recoil = .003f, Tint = new(.35f, .6f, 1) },
        new() { Id = Wpn.Bazooka, Name = "BZ 로켓포", Mode = 1, Proj = 1, Dmg = 330, Imp = 300, Direct = 1.5f, Ideal = 300, Eff = 300, Rate = 1.6f, Mag = 1, Reload = 2.6f, ProjSpeed = 70, Blast = 4.5f, Recoil = .06f },
        new() { Id = Wpn.Grenade, Name = "GL 유탄 발사기", Mode = 1, Proj = 2, Dmg = 260, Imp = 220, Direct = 1.3f, Ideal = 300, Eff = 300, Rate = 1.4f, Mag = 2, Reload = 3f, ProjSpeed = 55, Blast = 7f, Recoil = .06f },
        new() { Id = Wpn.Flamer, Name = "FT 화염 방사기", Mode = 4, Pellets = 3, Dmg = 9, Imp = 9, Direct = 1.2f, Ideal = 18, Eff = 26, Rate = .06f, HeatPer = 1.6f, Cool = 35, Spread = .09f, Tint = new(1, .5f, .15f) },
        new() { Id = Wpn.Needle, Name = "SN 스턴 니들", Mode = 1, Proj = 4, Dmg = 160, Imp = 650, Direct = 1.3f, Ideal = 200, Eff = 200, Rate = 3.5f, Mag = 1, Reload = 3.5f, ProjSpeed = 60, Blast = 1.5f, Recoil = .05f },
        new() { Id = Wpn.HandMissile, Name = "HM 손 미사일", Mode = 1, Proj = 0, Salvo = 4, Dmg = 55, Imp = 50, Direct = 1.2f, Ideal = 250, Eff = 250, Rate = 1.2f, Mag = 4, Reload = 3f, ProjSpeed = 80, Blast = 3f, Recoil = .02f },
        // ----- 손 근접 -----
        new() { Id = Wpn.Slicer, Name = "광선 회전날", Melee = true, Energy = true, Dmg = 70, Imp = 35, Direct = 2f, Combo = 5, Lunge = 2.2f, LungeSpeed = 12, Reach = 3.4f, Arc = 200, Windup = .04f, Cd = 1.4f, ChargeTime = .5f, ChargeMult = 2f, ChargeLunge = 6 },
        new() { Id = Wpn.Lance, Name = "돌격 창", Melee = true, Dmg = 200, Imp = 150, Direct = 2.4f, Combo = 1, Lunge = 4f, LungeSpeed = 14, Reach = 3.6f, Arc = 40, Windup = .12f, Cd = 2.4f, ChargeTime = .7f, ChargeMult = 2.6f, ChargeLunge = 14 },
        new() { Id = Wpn.Saw, Name = "체인톱", Melee = true, Saw = true, Dmg = 24, Imp = 22, Direct = 2f, Combo = 1, Reach = 3f, Arc = 90, Windup = .1f, Cd = 1.5f, HeatPer = 2.4f, Cool = 40, Rate = .09f },
        new() { Id = Wpn.Baton, Name = "전격봉", Melee = true, Dmg = 70, Imp = 260, Direct = 2f, Combo = 2, Lunge = 2.5f, LungeSpeed = 11, Reach = 3f, Arc = 110, Windup = .08f, Cd = 1.8f, ChargeTime = .6f, ChargeMult = 2f, ChargeLunge = 6 },
        new() { Id = Wpn.WaveBlade, Name = "광파 대검", Melee = true, Wave = true, Energy = true, Dmg = 260, Imp = 160, Direct = 2.3f, Combo = 2, Lunge = 2.6f, LungeSpeed = 9, Reach = 4f, Arc = 150, Windup = .22f, Cd = 2.8f, ChargeTime = .9f, ChargeMult = 2.2f, ChargeLunge = 5 },
        // ----- 어깨 -----
        new() { Id = Wpn.VMissile, Name = "수직 미사일", Back = true, SKind = 2, Dmg = 70, Imp = 60, Direct = 1.2f, Salvo = 6, ProjSpeed = 80, Blast = 4f, Cd = 6f, Ideal = 300, Eff = 300 },
        new() { Id = Wpn.SplitMissile, Name = "분열 미사일", Back = true, SKind = 3, Dmg = 45, Imp = 40, Direct = 1.2f, Salvo = 3, ProjSpeed = 85, Blast = 3f, Cd = 5.5f, Ideal = 300, Eff = 300 },
        new() { Id = Wpn.PlasmaMissile, Name = "플라스마 미사일", Back = true, Energy = true, SKind = 0, Dmg = 110, Imp = 80, Direct = 1.2f, Salvo = 3, ProjSpeed = 60, Blast = 6.5f, Cd = 6.5f, Ideal = 300, Eff = 300, Tint = new(.7f, .45f, 1) },
        new() { Id = Wpn.GCannon, Name = "유탄 캐논", Back = true, SKind = 7, Dmg = 420, Imp = 380, Direct = 1.6f, Salvo = 1, ProjSpeed = 70, Blast = 10f, Cd = 5f, Ideal = 400, Eff = 400 },
        new() { Id = Wpn.LaserCannon, Name = "광선 캐논", Back = true, Energy = true, SKind = 4, Dmg = 520, Imp = 340, Direct = 1.9f, Salvo = 1, Cd = 7f, ChargeTime = 1f, Ideal = 400, Eff = 400, Tint = new(.4f, .95f, 1) },
        new() { Id = Wpn.Shield, Name = "펄스 방패", Back = true, SKind = 5, Cd = 6f, ChargeTime = 3f },
        new() { Id = Wpn.Drone, Name = "광선 드론", Back = true, Energy = true, SKind = 6, Dmg = 26, Imp = 12, Direct = 1.2f, Cd = 20f, ChargeTime = 12f, Rate = .35f, Ideal = 120, Eff = 160, Tint = new(.5f, 1, .8f) },
    };
    public static WDef Get(Wpn w) { foreach (var d in All) if (d.Id == w) return d; return null; }
    public const float KickDmg = 240, KickImp = 320, KickDirect = 1.6f;   // 부스트 킥: Ctrl 부스트 중 근접 무기 키
    public static string Info(Wpn w)
    {
        var d = Get(w); if (d == null) return "";
        if (d.Melee) return $"{d.Name}\n공격력 {d.Dmg:0}{(d.Combo > 1 ? " x" + d.Combo + "연격" : "")}   충격 {d.Imp:0}   직격 보정 x{d.Direct:0.0}\n베기당 전진 {d.Lunge:0.0}m(마지막 타 x1.4)   칼 범위 {d.Reach:0.0}m / {d.Arc:0}도   선딜 {d.Windup:0.00}초   재사용 {d.Cd:0.0}초\n길게 눌러 찌르기({d.ChargeTime:0.0}초): {d.ChargeLunge:0}m 돌진, 위력 x{d.ChargeMult:0.0}";
        if (d.SKind == 5) return $"{d.Name}\n누르면 {d.ChargeTime:0}초간 앞쪽 피해 -80%, 충격 -70%   재사용 {d.Cd:0}초";
        if (d.SKind == 6) return $"{d.Name}\n드론 2기, {d.ChargeTime:0}초간 표적을 자동 사격(발당 {d.Dmg:0})   재사용 {d.Cd:0}초";
        if (d.SKind == 4) return $"{d.Name}\n{d.ChargeTime:0.0}초 충전 뒤 관통 광선 {d.Dmg:0}   충격 {d.Imp:0}   재사용 {d.Cd:0}초";
        if (d.Saw) return $"{d.Name}\n누르는 동안 초당 {d.Dmg / d.Rate:0} 피해(과열식)   칼 범위 {d.Reach:0.0}m";
        if (d.Back) return $"{d.Name}\n공격력 {d.Dmg:0}{(d.Salvo > 1 ? " x" + d.Salvo + "발" : "")}   충격 {d.Imp:0}   직격 보정 x{d.Direct:0.0}\n탄속 {d.ProjSpeed:0}m/s   폭발 반경 {d.Blast:0.0}m   재장전 {d.Cd:0.0}초";
        string mode = d.Mode switch { 1 => "단발", 2 => $"{d.Burst}점사", 3 => $"충전식(길게 {d.ChargeTime:0.0}초 → x{d.ChargeMult:0.0}{(d.Beam ? ", 관통" : "")})", 4 => "화염", _ => "연사" } + (d.Proj switch { 0 => " / 유도 미사일", 1 => " / 폭발탄", 2 => " / 포물선 유탄", 3 => " / 플라스마탄", 4 => " / 바늘", _ => d.Beam ? " / 광선" : "" }) + (d.Energy ? " / 에너지" : "");
        return $"{d.Name}  [{mode}]\n공격력 {d.Dmg:0}{(d.Salvo > 1 ? " x" + d.Salvo + "발" : "")}{(d.Pellets > 1 ? " x" + d.Pellets + "발" : "")}   충격 {d.Imp:0}   직격 보정 x{d.Direct:0.00}\n이상 거리 {d.Ideal:0}m   유효 거리 {d.Eff:0}m(밖은 도탄)   연사 {1 / d.Rate:0.0}발/초\n" + (d.HeatPer > 0 ? $"과열식: 약 {100 / d.HeatPer * d.Rate:0.0}초 연사 후 냉각" : $"탄창 {d.Mag}발   장전 {d.Reload:0.0}초(R: 수동 장전)");
    }
}

public class ItemDef
{
    public int Id; public string Name; public int Rar, Max; public float W; public int Val; public Color Col; public string Desc; public int GW = 1, GH = 1;
    public ItemDef(int id, string name, int rar, int max, float w, int val, Color col, string desc, int gw = 1, int gh = 1) { Id = id; Name = name; Rar = rar; Max = max; W = w; Val = val; Col = col; Desc = desc; GW = gw; GH = gh; }
}

// 아이템 한 묶음. X·Y·Rot은 격자 안의 자리(가방·창고)
public class Stack
{
    public int Item { get; set; } public int N { get; set; } = 1; public int Lv { get; set; }
    public int X { get; set; } public int Y { get; set; } public bool Rot { get; set; }
    public Stack Clone() => new Stack { Item = Item, N = N, Lv = Lv, X = X, Y = Y, Rot = Rot };
}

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
        new(4, "구동 모터", 1, 10, .8f, 45, C(.5f,.5f,.7f), "팔·다리 고급 강화 재료"),
        new(5, "센서 렌즈", 1, 10, .3f, 50, C(.3f,.8f,.9f), "머리 고급 강화 재료"),
        new(6, "에너지 셀", 2, 5, 1f, 120, C(.3f,.9f,1f), "코어 고급 강화 재료", 1, 2),
        new(7, "와스프 드라이버", 1, 10, .5f, 60, C(.9f,.7f,.2f), "와스프 잔해. 부스터·어깨 무기 고급 강화 재료"),
        new(8, "로켓티어 추진핵", 2, 5, 1f, 140, C(.9f,.3f,.5f), "로켓티어의 부위를 부숴야 나온다. 8연장 미사일·고출력 부스터 해금 재료", 2, 2),
        new(9, "리퍼 관절", 1, 10, .7f, 55, C(.7f,.3f,.3f), "리퍼 잔해. 손 무기 고급 강화 재료"),
        new(10, "센티넬 코어", 2, 5, 1f, 150, C(.9f,.2f,.2f), "센티넬의 실드 발생기를 부숴야 나온다. 개틀링 해금 재료", 2, 2),
        new(11, "바스티온 셀", 2, 5, 2f, 260, C(.9f,.5f,.2f), "바스티온의 부위를 부숴야 나온다. 중장 레그·캐논 해금, +4 강화 재료", 2, 2),
        new(12, "마더 코어", 4, 1, 5f, 3000, C(1f,.3f,.3f), "군체모함의 심장. +5 강화 재료", 3, 3),
        new(13, "데이터 드라이브", 2, 5, .2f, 300, C(.4f,.5f,1f), "귀중품. 가볍고 비싸다"),
        new(14, "구시대 금괴", 3, 3, 2f, 800, C(1f,.8f,.2f), "귀중품. 무겁다", 2, 1),
        new(15, "수리 키트", 1, 3, 1f, 80, C(.3f,.9f,.5f), "T 또는 가방에서 우클릭: 2.5초 시전 후 AP 50% 회복", 1, 2),
    };
    public static bool IsPart(int item) => item >= 100;
    public static PartDef Part(int item) => Db.Parts[item - 100];
    public static string Name(Stack s) => IsPart(s.Item) ? Part(s.Item).Name + (s.Lv > 0 ? $" +{s.Lv}" : "") : mats[s.Item].Name;
    public static int Rar(int item) { if (!IsPart(item)) return mats[item].Rar; int p = Part(item).Price; return p == 0 ? 0 : p < 1400 ? 1 : p < 1900 ? 2 : 3; }
    public static int Max(int item) => IsPart(item) ? 1 : mats[item].Max;
    public static float Wt(int item) => IsPart(item) ? Part(item).Weight : mats[item].W;
    public static int Val(Stack s) => IsPart(s.Item) ? Math.Max(120, Part(s.Item).Price / 2) + s.Lv * 150 : mats[s.Item].Val;
    public static Color Col(int item) => IsPart(item) ? Part(item).Col : mats[item].Col;
    public static string Desc(int item) => IsPart(item) ? $"[{Db.CatNames[(int)Part(item).Cat]}] {Part(item).Desc}" + (Part(item).Wpn != Wpn.None ? "\n" + W.Info(Part(item).Wpn) : "") : mats[item].Desc;
    // 격자 크기(가로x세로): 재료는 대부분 1x1, 부품은 부위마다 다르다
    public static (int w, int h) Size(int item)
    {
        if (!IsPart(item)) return (mats[item].GW, mats[item].GH);
        var d = Part(item);
        return d.Cat switch
        {
            Cat.Head => (2, 2), Cat.Core => (3, 3), Cat.Arms => (2, 3), Cat.Booster => (3, 2), Cat.Fcs => (1, 2), Cat.Gen => (2, 2), Cat.Exp => (2, 1),
            Cat.Legs => d.Id == 15 || d.Id == 29 || d.Id == 30 ? (3, 4) : (2, 4),
            Cat.Hand => d.Wpn is Wpn.Gatling or Wpn.HeavyBlade or Wpn.Bazooka or Wpn.WaveBlade or Wpn.Lance ? (2, 4) : d.Wpn is Wpn.Handgun or Wpn.LaserPistol or Wpn.Baton ? (2, 2) : (2, 3),
            _ => d.Wpn is Wpn.Cannon or Wpn.GCannon or Wpn.LaserCannon ? (2, 4) : (2, 3),
        };
    }
    // 부품 강화 비용: 고철 + 회로, +2부터는 부위별 적 재료
    static readonly int[] catMat = { Lens, Cell, Motor, Motor, WaspDrv, LeaperJoint, WaspDrv, Lens, Cell, Circuit };
    public static List<(int item, int n)> UpgradeCost(Stack p)
    {
        var l = new List<(int, int)> { (Scrap, 5 + p.Lv * 3) };
        if (p.Lv >= 1) l.Add((Circuit, p.Lv));
        if (p.Lv >= 2) l.Add((catMat[(int)Part(p.Item).Cat], p.Lv - 1));
        if (p.Lv == 3) l.Add((BastionCell, 1));      // +4: 바스티온을 잡아야 한다
        if (p.Lv == 4) l.Add((MotherCore, 1));       // +5: 보스를 잡아야 한다
        return l;
    }
    public static int UpgradeCredits(Stack p) => 300 * (p.Lv + 1);
    public static float SearchTime(int item) => new[] { .6f, 1.0f, 1.6f, 2.2f, 2.2f }[Rar(item)];
    public static bool SafeOk(int item) => Rar(item) <= 2;   // 안전 주머니에는 희귀 등급까지만
}

// 격자 가방(타르코프식): 아이템이 크기만큼 칸을 차지한다. 같은 재료는 한 묶음에 쌓인다
public class Grid
{
    public int W, H; public List<Stack> L;
    public Grid(int w, int h, List<Stack> list = null) { W = w; H = h; L = list ?? new List<Stack>(); }
    public static (int w, int h) Dim(Stack s) { var (w, h) = Items.Size(s.Item); return s.Rot ? (h, w) : (w, h); }
    public static (int w, int h) Dim(int item, bool rot) { var (w, h) = Items.Size(item); return rot ? (h, w) : (w, h); }
    public float Weight { get { float w = 0; foreach (var s in L) w += Items.Wt(s.Item) * s.N; return w; } }
    public int Count(int item) { int c = 0; foreach (var s in L) if (s.Item == item) c += s.N; return c; }
    public int Cells { get { int c = 0; foreach (var s in L) { var (w, h) = Dim(s); c += w * h; } return c; } }
    public Stack At(int x, int y) { foreach (var s in L) { var (w, h) = Dim(s); if (x >= s.X && x < s.X + w && y >= s.Y && y < s.Y + h) return s; } return null; }
    public bool Free(int x, int y, int w, int h, Stack ignore = null)
    {
        if (x < 0 || y < 0 || x + w > W || y + h > H) return false;
        foreach (var s in L) { if (s == ignore) continue; var (sw, sh) = Dim(s); if (x < s.X + sw && s.X < x + w && y < s.Y + sh && s.Y < y + h) return false; }
        return true;
    }
    // 빈 자리를 찾는다(위에서부터, 안 들어가면 돌려서)
    public bool FindSpot(int item, out int fx, out int fy, out bool rot)
    {
        foreach (bool r in new[] { false, true })
        {
            var (w, h) = Dim(item, r); if (r && w == h) continue;
            for (int y = 0; y + h <= H; y++) for (int x = 0; x + w <= W; x++) if (Free(x, y, w, h)) { fx = x; fy = y; rot = r; return true; }
        }
        fx = fy = 0; rot = false; return false;
    }
    // 남은 개수를 돌려준다(0이면 전부 들어감)
    public int Add(Stack st)
    {
        int left = st.N, max = Items.Max(st.Item);
        if (max > 1) foreach (var s in L) { if (left <= 0) break; if (s.Item == st.Item && s.N < max) { int k = Math.Min(left, max - s.N); s.N += k; left -= k; } }
        while (left > 0 && FindSpot(st.Item, out int x, out int y, out bool r)) { int k = Math.Min(left, max); L.Add(new Stack { Item = st.Item, N = k, Lv = st.Lv, X = x, Y = y, Rot = r }); left -= k; }
        return left;
    }
    public bool CanAdd(Stack st) => Clone().Add(st.Clone()) == 0;
    public Grid Clone() => new Grid(W, H, L.Select(s => s.Clone()).ToList());
    public bool Take(int item, int n)
    {
        if (Count(item) < n) return false;
        for (int i = L.Count - 1; i >= 0 && n > 0; i--) if (L[i].Item == item) { int k = Math.Min(n, L[i].N); L[i].N -= k; n -= k; if (L[i].N <= 0) L.RemoveAt(i); }
        return true;
    }
    public void Remove(Stack s) => L.Remove(s);
    // 크기가 바뀌었을 때(코어 교체 등): 밖으로 삐져나온 것을 다시 넣는다. 못 넣은 것을 돌려준다
    public List<Stack> Repack()
    {
        var all = L.OrderByDescending(s => { var (w, h) = Items.Size(s.Item); return w * h; }).ToList(); L.Clear(); var left = new List<Stack>();
        foreach (var s in all) { if (FindSpot(s.Item, out int x, out int y, out bool r)) { s.X = x; s.Y = y; s.Rot = r; L.Add(s); } else left.Add(s); }
        return left;
    }
}

public class Save
{
    public const int StashW = 10, StashH = 14;
    public string Name { get; set; } = "레이더";
    public int PilotStyle { get; set; }
    public int Credits { get; set; } = 800;
    public List<Stack> Stash { get; set; } = new();
    public Stack[] Equip { get; set; }
    public int[] BasicLv { get; set; } = new int[Db.NS];
    public int SafeSlot { get; set; } = 1;
    public int Raids { get; set; }
    public bool InRaid { get; set; }          // 출격 중 강제 종료하면 다음 실행 때 사망 정산
    public int MapSel { get; set; }            // 고른 작전 지역(City.MapNames)
    public int KitCarry { get; set; } = 3;     // 챙겨 나갈 수리 키트 수
    public bool Insured { get; set; }          // 이번 출격 보험: 죽어도 장착 부품을 잃지 않는다(1회)
    public List<int> Unlocked { get; set; } = new() { 18 };
    public int Extracts { get; set; }
    public bool TestAll { get; set; } = true;               // 시험 모드: 정비대에서 모든 부품을 공짜로 끼운다(잃지 않는다)
    public bool[] TestSlot { get; set; } = new bool[Db.NS];  // 시험 모드로 끼운 자리

    static string Path => ProjectSettings.GlobalizePath(In.Bot ? "user://save_bot.json" : "user://save3.json");
    public static Save Load()
    {
        Save s = null;
        try { if (System.IO.File.Exists(Path)) s = JsonSerializer.Deserialize<Save>(System.IO.File.ReadAllText(Path)); } catch { }
        if (s != null && s.Equip != null && s.Equip.Length < Db.NS && s.Stash != null)
        {   // 옛 세이브(9자리): 새 자리(FCS·제너레이터·확장)에 기본 부품을 끼워 이어 쓴다
            var eq = s.Equip.ToList(); for (int i = eq.Count; i < Db.NS; i++) eq.Add(new Stack { Item = 100 + Db.BasicId(i) }); s.Equip = eq.ToArray();
            if (s.BasicLv != null && s.BasicLv.Length < Db.NS) { var bl = s.BasicLv.ToList(); while (bl.Count < Db.NS) bl.Add(0); s.BasicLv = bl.ToArray(); }
        }
        if (s == null || s.Equip == null || s.Equip.Length != Db.NS || s.Stash == null)
        {
            s = new Save(); s.Equip = new Stack[Db.NS]; for (int i = 0; i < Db.NS; i++) s.Equip[i] = new Stack { Item = 100 + Db.BasicId(i) };
            s.StashGrid.Add(new Stack { Item = Items.Kit, N = 3 }); s.StashGrid.Add(new Stack { Item = Items.Kit, N = 2 });
        }
        if (s.BasicLv == null || s.BasicLv.Length != Db.NS) s.BasicLv = new int[Db.NS];
        s.Unlocked ??= new() { 18 };
        if (s.TestSlot == null || s.TestSlot.Length != Db.NS) s.TestSlot = new bool[Db.NS];
        return s;
    }
    public void Write() { try { System.IO.File.WriteAllText(Path, JsonSerializer.Serialize(this)); } catch { } }
    public Grid StashGrid => new Grid(StashW, StashH, Stash);
    public int[] EquipDefs() => Equip.Select(e => e.Item - 100).ToArray();
    public int[] EquipLvs() => Equip.Select(e => e.Lv).ToArray();
    public bool IsBasic(int slot) => Items.Part(Equip[slot].Item).Price == 0 || (TestSlot != null && slot < TestSlot.Length && TestSlot[slot]);
    // 보험료: 출격하는 순간의 장착(강화 포함)으로 계산해 그때 낸다
    public int InsCost() { int c = 150; for (int s = 0; s < Db.NS; s++) if (s != SafeSlot && !IsBasic(s)) c += Items.Part(Equip[s].Item).Price / 5 + Equip[s].Lv * 150; return c; }
    // 사망: 안전 소켓을 뺀 장착 부품(기본 부품 제외)을 잃는다
    public List<string> LoseEquipped()
    {
        var lost = new List<string>();
        for (int s = 0; s < Db.NS; s++)
        {
            if (s == SafeSlot || IsBasic(s)) continue;
            lost.Add(Items.Name(Equip[s])); Equip[s] = new Stack { Item = 100 + Db.BasicId(s), Lv = BasicLv[s] };
        }
        return lost;
    }
}

public class Loadout
{
    public PartDef[] D = new PartDef[Db.NS]; public int[] Lv = new int[Db.NS];
    public static Loadout From(int[] defs, int[] lvs = null)
    {
        var l = new Loadout();
        for (int i = 0; i < Db.NS; i++) { int id = defs != null && i < defs.Length ? defs[i] : Db.BasicId(i); if (id < 0 || id >= Db.Parts.Length || !Db.Fits(Db.Parts[id], i)) id = Db.BasicId(i); l.D[i] = Db.Parts[id]; l.Lv[i] = lvs != null && i < lvs.Length ? lvs[i] : 0; }
        return l;
    }
    public float K(int i) => 1 + .1f * Lv[i];
    public float MaxAp { get { float a = 0; for (int i = 0; i < Db.NS; i++) a += D[i].Ap * K(i); return a; } }
    public float EnMax => D[1].A * K(1) * D[10].A * K(10);
    public float EnRegen { get { float r = D[1].B * K(1) * D[10].B * K(10); for (int i = 4; i < Db.NS; i++) r -= Db.EnLoad(D[i]); return r; } }
    public int QbCount => (int)(EnMax / (T.QbCost * QbCostMul * EnMult(0)));
    public float QbCostMul => (D[4].B > 0 ? D[4].B : 1) * DashCost;
    public float DashMul => ReverseJoint ? 1.3f : 1;      // 역관절: 회피·부스트가 빠르다
    public float DashCost => ReverseJoint ? 1.6f : 1;     // 대신 부스터 EN을 많이 먹는다                 // 부스터: 회피 EN 배율
    public float QbSpeedMul => D[4].Id == 32 ? 1.45f : 1;
    public float MissileHoming => D[9].A * (1 + .05f * Lv[9]);         // FCS
    public float SpreadMul => D[9].B / (1 + .05f * Lv[9]);
    public int Expansion => D[11].Id;                                  // 25 어설트 펄스 / 38 펄스 장막 / 39 보호 펄스 / 40 최후 장갑
    public bool Tank => D[3].Id == 29;
    public bool Quad => D[3].Id == 30;
    public bool HeavyOk => Tank || Quad;                                // 무거운 어깨 무기를 쏴도 멈추지 않는다
    public float EnergyK(WDef w) => w != null && w.Energy && D[10].Id == 37 ? 1.25f : 1;
    public float ShieldMax => 450 + 40 * Lv[1];                         // 재생 쉴드: 약하지만 가만히 있으면 다시 찬다
    // 무기 자리 w(0 오른손 1 왼손 2 오른어깨 3 왼어깨)
    public Wpn Wp(int w) => D[5 + w].Wpn;
    public float Dmg(int w) { var d = W.Get(Wp(w)); float k = K(5 + w); if (d == null) return k; return d.Back ? k : d.Melee ? D[2].B * K(2) * k : D[2].A * K(2) * k; }
    // 지속 초당 피해(두 손의 총): 장전·과열 냉각 시간을 포함한다
    public float Dps { get { float t = 0; for (int h = 0; h < 2; h++) { var w = W.Get(Wp(h)); if (w == null || w.Melee) continue; float per = w.Dmg * w.Pellets * Dmg(h); if (w.HeatPer > 0) { float shots = 100 / w.HeatPer; t += per * shots / (shots * w.Rate + 100 / w.Cool + .5f); } else t += per * w.Mag / (w.Mag * w.Rate + w.Reload); } return t; } }
    public bool Overweight => Weight > Load;
    public float Weight => D.Sum(d => d.Weight);
    public float Load => D[3].A * K(3);
    public float AimRange => D[0].A * K(0);          // 머리: 유효 조준 거리(탄 퍼짐이 줄어든다)
    public bool ReverseJoint => D[3].Id == 14;
    public bool Roller => D[3].Id == 16;
    public float Stability => (D[3].Id switch { 15 => 1500, 14 => 850, 16 => 700, 29 => 2400, 30 => 1900, _ => 1100 } + (D[1].Id == 27 ? 250 : 0)) * K(3);   // 자세 안정: 이만큼 충격이 쌓이면 스태거
    public int BagRows => D[1].Id == 10 ? 5 : D[1].Id == 11 ? 3 : 4;   // 코어가 가방 줄 수를 정한다(가로 5칸)
    public int BagSlots => BagRows * 5;
    public float Ratio(float bag) => (Weight + bag) / Load;
    public float EnMult(float bag) { float r = Ratio(bag); return 1 + r * r * .6f; }
    public float SpeedMult(float bag) => Mathf.Clamp(1.2f - .35f * Ratio(bag), .5f, 1.1f) * D[4].A * D[3].B;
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
        if (r >= 2 && r < 12 && parent is Raid { Effects: not null } raid && raid.IsInsideTree())
        {
            Vfx.Explosion(raid, p, r, c);
            return;
        }
        var f = new Fade { Mesh = sph, MaterialOverride = M.Mat(c, true, .55f), Life = life, Grow = 1.2f };
        parent.AddChild(f); f.GlobalPosition = p; f.Scale = Vector3.One * r * .45f;
        if (r >= 2 && r < 12 && parent is Node3D n3 && n3.IsInsideTree()) Vfx.Explosion(n3, p, r, c);
    }
}

// 입력 래퍼. 자동 점검용 봇이 키를 대신 누를 수 있게 한다.
public static class In
{
    // Decide before loading a save or entering the hub, including --autoraid startup.
    public static readonly bool Bot = DisplayServer.GetName() == "headless" ||
        OS.GetCmdlineUserArgs().Any(arg => arg == "--bot" || arg.StartsWith("--bot="));
    public static readonly HashSet<Key> Keys = new();
    public static readonly HashSet<MouseButton> Btns = new();
    public static void CaptureMouse(bool capture)
    {
        if (!Bot) Input.MouseMode = capture ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
    }
    public static bool Key(Key k) => Bot ? Keys.Contains(k) : Input.IsKeyPressed(k);
    public static bool Btn(MouseButton b) => Bot ? Btns.Contains(b) : Input.IsMouseButtonPressed(b);
}
