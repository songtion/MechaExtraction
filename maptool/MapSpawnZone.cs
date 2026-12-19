using Godot;
using System;

// 출현 구역: "여기에 이 크기의 적이 나올 수 있다". 판마다 확률로 켜지고, 켜지면 최소~최대 마리가 원 안에 나온다.
// 기종은 등급 안에서 게임이 고른다(소형 지상 = 트루퍼·리퍼, 소형 비행 = 와스프, 대형 지상 = 바스티온, 대형 비행 = 로켓티어, 보스 = 마더).
[Tool, GlobalClass]
public partial class MapSpawnZone : MapMarker
{
    public enum Class { 소형지상, 소형비행, 대형지상, 대형비행, 보스 }
    public enum Pick { 자동, 와스프, 로켓티어, 리퍼, 센티넬, 바스티온, 마더, 트루퍼, 용병기 }
    static readonly Color[] Cols = { new(1, .45f, .2f), new(1, .8f, .2f), new(.9f, .15f, .15f), new(.9f, .2f, .7f), new(.6f, .1f, .9f) };
    Class cls; float radius = 15; int lo = 1, hi = 3; float chance = .6f; Pick pick;

    [Export] public Class 등급 { get => cls; set { cls = value; Refresh(); } }
    [Export(PropertyHint.Range, "2,80,0.5")] public float 반경 { get => radius; set { radius = Mathf.Max(1, value); Refresh(); } }
    [Export(PropertyHint.Range, "0,12,1")] public int 최소 { get => lo; set { lo = value; Refresh(); } }
    [Export(PropertyHint.Range, "0,12,1")] public int 최대 { get => hi; set { hi = value; Refresh(); } }
    // 한 판에 이 구역이 쓰일 확률(0~1). 1이면 매 판 나온다.
    [Export(PropertyHint.Range, "0,1,0.05")] public float 확률 { get => chance; set { chance = value; Refresh(); } }
    // 자동이 아니면 등급과 상관없이 이 기종만 나온다.
    [Export] public Pick 기종 { get => pick; set { pick = value; Refresh(); } }

    public override int Sig() => Mix((int)cls, radius, lo, hi, chance, (int)pick);
    protected override void Draw()
    {
        var c = Cols[(int)cls]; VDisc(radius, .12f, c, .28f, .05f); VBox(new Vector3(0, 1.5f, 0), new Vector3(.3f, 3, .3f), c, 1, true);
        string who = pick != Pick.자동 ? pick.ToString() : City.ClassNames[(int)cls];
        VText($"{who} {Math.Min(lo, hi)}~{Math.Max(lo, hi)}기 ({chance * 100:0}%)", 4, c, 32);
    }
}
