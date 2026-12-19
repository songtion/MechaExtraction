using Godot;
using System;

// 탈출구: 수송기를 부르는 자리. 초록 원(14m)이 지켜야 하는 패드 범위다.
[Tool, GlobalClass]
public partial class MapExit : MapMarker
{
    string label = "새 탈출구"; float close; bool cover = true, rival = true;
    [Export] public string 이름 { get => label; set { label = value ?? ""; Refresh(); } }
    // 호출이 마감되는 시각(분). 0이면 8·14·19분을 판마다 돌려 쓴다.
    [Export(PropertyHint.Range, "0,20,0.5")] public float 마감분 { get => close; set { close = value; Refresh(); } }
    // 패드 둘레에 방어전용 엄폐물을 자동으로 두른다.
    [Export] public bool 엄폐물자동 { get => cover; set { cover = value; Refresh(); } }
    // 패드 근처에 떠돌이 용병기 한 기를 둔다.
    [Export] public bool 용병기 { get => rival; set { rival = value; Refresh(); } }
    public override int Sig() => Mix(close, cover ? 1 : 0, rival ? 1 : 0) ^ Str(label);
    protected override void Draw()
    {
        var c = new Color(.3f, 1, .5f); VDisc(14, .08f, c, .22f, .04f); VBox(new Vector3(0, 10, 0), new Vector3(.5f, 20, .5f), c, 1, true);
        VText("탈출: " + label + (close > 0 ? $" ({close:0.#}분 마감)" : ""), 21.5f, c, 36);
    }
}
