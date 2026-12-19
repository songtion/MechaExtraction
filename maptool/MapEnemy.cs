using Godot;
using System;

// 고정 적: 항상 이 자리에 나온다. 포탑(센티넬), 보스, 꼭 지켜야 하는 방의 경비에 쓴다.
[Tool, GlobalClass]
public partial class MapEnemy : MapMarker
{
    public enum Type { 와스프, 로켓티어, 리퍼, 센티넬, 바스티온, 마더, 트루퍼, 용병기 }
    Type type = Type.센티넬;
    [Export] public Type 기종 { get => type; set { type = value; Refresh(); } }
    public override int Sig() => Mix((int)type);
    protected override void Draw()
    {
        bool big = type == Type.바스티온 || type == Type.마더; var c = new Color(1, .25f, .2f);
        VBody(big ? 5 : 2, big ? 1.8f : .6f, c); VText("고정: " + type, big ? 6.5f : 3.2f, c, 32);
    }
}
