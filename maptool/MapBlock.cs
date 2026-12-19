using Godot;
using System;

// 회색 상자: 건물(외벽이 자동으로 입혀진다), 일반 상자(벽·바닥·경사로), 낮은 엄폐물.
// 원점은 바닥 가운데라서 땅(y=0)에 그대로 놓으면 된다. 크기는 '크기' 값이나 확대 도구로 바꾼다.
[Tool, GlobalClass]
public partial class MapBlock : MapMarker
{
    public enum Kind { 건물, 상자, 엄폐물 }
    public enum Preset { 직접입력, 낮은엄폐_1m, 높은엄폐_2m반, 한층_4m, 삼층건물_12m, 육층건물_23m, 십층건물_38m }
    static readonly float[] PresetH = { 0, 1.15f, 2.5f, 4, 12, 23, 38 };
    Kind kind = Kind.건물; Vector3 size = new(16, 12, 16); Color col = new(.62f, .6f, .56f); bool facade = true; Preset preset;

    [Export] public Kind 종류 { get => kind; set { kind = value; Refresh(); } }
    [Export] public Vector3 크기 { get => size; set { size = new Vector3(Mathf.Max(.1f, value.X), Mathf.Max(.1f, value.Y), Mathf.Max(.1f, value.Z)); Refresh(); } }
    // 자주 쓰는 높이. 고르면 크기의 높이(Y)가 바뀐다. 낮은 엄폐는 웅크려 숨는 높이, 높은 엄폐는 서서 숨는 높이.
    [Export] public Preset 높이맞춤 { get => preset; set { preset = value; if (value != Preset.직접입력) { size.Y = PresetH[(int)value]; Refresh(); } } }
    [Export] public Color 색 { get => col; set { col = value; Refresh(); } }
    // 건물일 때 창·기둥·담쟁이 같은 외벽을 자동으로 입힌다(똑바로 선, 높이 4m 이상 상자만).
    [Export] public bool 외벽자동 { get => facade; set { facade = value; Refresh(); } }

    public override int Sig() => Mix(size.X, size.Y, size.Z, col.R, col.G, col.B, (int)kind, facade ? 1 : 0);
    protected override void Draw()
    {
        var c = City.GradeAt(col, GlobalPosition, size);   // 게임과 같은 구역 색조
        VBox(new Vector3(0, size.Y / 2, 0), size, kind == Kind.엄폐물 ? c.Lerp(new Color(.3f, .8f, 1f), .25f) : c);
        var root = MapRoot.Of(this);
        if (root != null && root.치수표시) VText($"{size.X:0.#} × {size.Z:0.#} × 높이 {size.Y:0.#}m", size.Y + 1.2f, Colors.White, 28);
    }
}
