using Godot;
using System;

// 소품: 차, 버스, 나무, 엄폐물 묶음 등 게임에 이미 있는 물건. 실제 모양은 미리보기에 그려진다.
[Tool, GlobalClass]
public partial class MapProp : MapMarker
{
    public enum Kind { 차, 버스, 나무, 덤프스터, 상자더미, 샌드백, 방벽, 잔해, 표지탑 }
    Kind kind; float mul = 1;
    [Export] public Kind 종류 { get => kind; set { kind = value; Refresh(); } }
    // 나무·잔해·표지탑의 크기 배율.
    [Export(PropertyHint.Range, "0.3,3,0.1")] public float 배율 { get => mul; set { mul = value; Refresh(); } }
    public override int Sig() => Mix((int)kind, mul);
    protected override void Draw()
    {
        VBox(new Vector3(0, .6f, 0), new Vector3(1.2f, 1.2f, 1.2f), new Color(.9f, .7f, .3f), .25f, true);
        VText(kind.ToString(), 3.2f, new Color(1, .85f, .5f), 26);
    }
}
