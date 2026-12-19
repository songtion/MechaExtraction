using Godot;
using System;

// 증원 지점: 위협 단계가 오를 때 추적대가 들어오는 자리. 표적에서 40m 넘게 떨어진 지점 중 가까운 곳이 쓰인다.
// 하나도 없으면 예전처럼 표적 둘레 90~150m에서 아무 데나 나온다.
[Tool, GlobalClass]
public partial class MapReinforce : MapMarker
{
    protected override void Draw()
    {
        var c = new Color(1, .55f, .1f); VDisc(6, .1f, c, .3f, .05f); VBox(new Vector3(0, 3, 0), new Vector3(.4f, 6, .4f), c, 1, true); VText("증원 지점", 7, c, 32);
    }
}
