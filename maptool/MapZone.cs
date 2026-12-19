using Godot;
using System;

// 구역: 지도와 화면에 뜨는 이름, 위험도, 그리고 이 안의 상자에서 무엇이 나오는지(성격)를 정한다.
// 네모는 항상 동서남북에 맞춰진다(돌려도 게임에서는 돌지 않는다).
[Tool, GlobalClass]
public partial class MapZone : MapMarker
{
    public enum Theme { 외곽_고철, 타워_회로와렌즈, 옥상가_전선과금괴, 수로_모터와셀, 분화구_보스 }
    static readonly Color[] Cols = { new(.9f, .82f, .6f), new(1f, .68f, .2f), new(.3f, .9f, .9f), new(.55f, 1f, .3f), new(1f, .25f, .2f) };
    string label = "새 구역", hint = "", loot = ""; int danger = 2; Theme theme; Vector2 size = new(80, 80);
    [Export] public string 이름 { get => label; set { label = value ?? ""; Refresh(); } }
    // 구역에 들어설 때 화면에 뜨는 한 줄 안내.
    [Export] public string 안내 { get => hint; set { hint = value ?? ""; } }
    [Export(PropertyHint.Range, "1,5,1")] public int 위험도 { get => danger; set { danger = Mathf.Clamp(value, 1, 5); Refresh(); } }
    // 이 구역 상자의 전리품 종류와 화면 색조.
    [Export] public Theme 성격 { get => theme; set { theme = value; Refresh(); } }
    // 지도에 적히는 전리품 설명(비워 두면 적히지 않는다).
    [Export] public string 전리품설명 { get => loot; set { loot = value ?? ""; } }
    // 가로(동서) × 세로(남북) 미터.
    [Export] public Vector2 크기 { get => size; set { size = new Vector2(Mathf.Max(4, value.X), Mathf.Max(4, value.Y)); Refresh(); } }
    public override int Sig() => Mix(size.X, size.Y, danger, (int)theme) ^ Str(label) ^ Str(hint) ^ Str(loot);
    protected override void Draw()
    {
        var c = Cols[(int)theme]; VBox(new Vector3(0, .04f, 0), new Vector3(size.X, .06f, size.Y), c, .1f, true);
        foreach (int s in new[] { -1, 1 }) { VBox(new Vector3(0, .3f, s * size.Y / 2), new Vector3(size.X, .6f, .4f), c, .7f, true); VBox(new Vector3(s * size.X / 2, .3f, 0), new Vector3(.4f, .6f, size.Y), c, .7f, true); }
        VText($"{label}  위험 {danger}/5", 26, c, 64);
    }
}
