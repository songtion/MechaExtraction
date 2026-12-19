using Godot;
using System;

// 출격 지점: 판마다 이 중 한 곳에서 시작한다. 파란 인형은 캐릭터 키(1.6m)라서 주변 치수를 가늠하는 자로 쓸 수 있다.
// 출격 지점 60m 안의 적은 그 판에서 빠진다.
[Tool, GlobalClass]
public partial class MapSpawn : MapMarker
{
    protected override void Draw()
    {
        var c = new Color(.3f, .6f, 1f); VBody(1.6f, .35f, c); VDisc(60, .06f, c, .06f, .03f); VText("출격 지점", 2.6f, c, 32);
    }
}
