using Godot;
using System;

// 상자 자리: 판마다 확률로 보급 상자가 놓인다. 등급이 높을수록 좋은 전리품(1 흔함, 2 좋음, 3 최상급).
// 무엇이 나오는지는 이 자리가 속한 구역의 '성격'을 따른다.
[Tool, GlobalClass]
public partial class MapLoot : MapMarker
{
    static readonly Color[] Cols = { new(.8f, .8f, .8f), new(.4f, .8f, 1f), new(1, .8f, .2f) };
    int tier = 1; float chance = .7f;
    [Export(PropertyHint.Range, "1,3,1")] public int 등급 { get => tier; set { tier = Mathf.Clamp(value, 1, 3); Refresh(); } }
    [Export(PropertyHint.Range, "0,1,0.05")] public float 확률 { get => chance; set { chance = value; Refresh(); } }
    public override int Sig() => Mix(tier, chance);
    protected override void Draw()
    {
        var c = Cols[tier - 1]; VBox(new Vector3(0, .45f, 0), new Vector3(1.2f, .9f, .8f), c, 1, true); VText($"상자 {tier}등급 ({chance * 100:0}%)", 1.9f, c, 26);
    }
}
