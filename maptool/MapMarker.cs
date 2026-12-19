using Godot;
using System;

// 맵툴 표식의 공통 바탕. 에디터에서만 자기 모습을 그리고(저장되지 않는 자식), 게임에서는 자리와 설정값만 읽힌다.
[Tool]
public partial class MapMarker : Node3D
{
    public override void _Ready() { Refresh(); }
    public void Refresh()
    {
        if (!Engine.IsEditorHint() || !IsInsideTree()) return;
        foreach (var c in GetChildren(true)) if (c.HasMeta("viz")) { RemoveChild(c); c.QueueFree(); }
        Draw();
    }
    protected virtual void Draw() { }
    public virtual int Sig() => 0;   // 설정값이 바뀌면 달라지는 수: 맵 뿌리가 이걸 보고 미리보기와 점검표를 다시 만든다
    protected static int Mix(params float[] v) { unchecked { int h = 23; foreach (var f in v) h = h * 31 + Mathf.RoundToInt(f * 100); return h; } }
    protected static int Str(string s) { unchecked { int h = 7; foreach (var ch in s ?? "") h = h * 31 + ch; return h & 0xffff; } }

    void Viz(Node n) { n.SetMeta("viz", true); AddChild(n, false, InternalMode.Front); }
    static StandardMaterial3D Mat(Color c, float alpha, bool flat)
    {
        var m = new StandardMaterial3D { AlbedoColor = new Color(c.R, c.G, c.B, alpha), Roughness = .9f };
        if (flat) m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        if (alpha < 1) { m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; }
        return m;
    }
    protected MeshInstance3D VBox(Vector3 pos, Vector3 size, Color c, float alpha = 1, bool flat = false)
    { var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = pos, MaterialOverride = Mat(c, alpha, flat) }; Viz(mi); return mi; }
    protected MeshInstance3D VDisc(float radius, float height, Color c, float alpha, float y = 0)
    { var mi = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 40, Rings = 1 }, Position = new Vector3(0, y + height / 2, 0), MaterialOverride = Mat(c, alpha, true), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; Viz(mi); return mi; }
    protected MeshInstance3D VBody(float height, float radius, Color c)
    { var mi = new MeshInstance3D { Mesh = new CapsuleMesh { Height = height, Radius = radius }, Position = new Vector3(0, height / 2, 0), MaterialOverride = Mat(c, 1, true) }; Viz(mi); return mi; }
    protected Label3D VText(string text, float y, Color c, int size = 40)
    {
        var l = new Label3D { Text = text, Position = new Vector3(0, y, 0), Modulate = c, FontSize = size, OutlineSize = 10, PixelSize = .03f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FixedSize = false };
        Viz(l); return l;
    }
}
