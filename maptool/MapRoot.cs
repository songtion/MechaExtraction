using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// 맵 하나의 뿌리. Godot 에디터가 곧 맵툴이다:
//  - 이 노드를 고르면 인스펙터에 '추가' 단추들과 점검표가 나온다
//  - 회색 상자를 놓으면 외벽이 자동으로 입혀져 보인다(미리보기)
//  - 맵 씬을 연 채 F6(현재 씬 실행)을 누르면 곧장 이 맵에 출격한다
[Tool, GlobalClass]
public partial class MapRoot : Node3D
{
    string mapName = "새 맵", baseHint = ""; float mapSize = 400; bool ground = true, walls = true, dims, preview = true; int baseDanger = 1; string report = "";

    [Export] public string 맵이름 { get => mapName; set { mapName = value ?? ""; dirty = true; } }
    // 한 변의 길이(미터). 기본 도시는 1000이다.
    [Export(PropertyHint.Range, "120,1000,20")] public float 맵크기 { get => mapSize; set { mapSize = value; dirty = true; } }
    [Export] public bool 바닥자동 { get => ground; set { ground = value; dirty = true; } }
    [Export] public bool 경계벽자동 { get => walls; set { walls = value; dirty = true; } }
    // 구역 표식 밖의 땅에 뜨는 안내와 위험도.
    [Export] public string 기본구역안내 { get => baseHint; set { baseHint = value ?? ""; } }
    [Export(PropertyHint.Range, "1,5,1")] public int 기본위험도 { get => baseDanger; set { baseDanger = value; dirty = true; } }

    [ExportCategory("보기")]
    // 회색 상자 위에 가로 × 세로 × 높이를 적는다.
    [Export] public bool 치수표시 { get => dims; set { dims = value; RefreshAll(); } }
    // 자동 외벽과 소품의 실제 모습을 에디터에 그린다.
    [Export] public bool 미리보기 { get => preview; set { preview = value; dirty = true; } }

    [ExportCategory("추가: 보고 있는 화면 가운데 바닥에 놓인다")]
    [ExportToolButton("건물 상자")] public Callable B1 => Callable.From(() => AddNew(new MapBlock(), "건물"));
    [ExportToolButton("벽·바닥 상자")] public Callable B2 => Callable.From(() => AddNew(new MapBlock { 종류 = MapBlock.Kind.상자, 크기 = new Vector3(8, 4, 1) }, "상자"));
    [ExportToolButton("낮은 엄폐물")] public Callable B3 => Callable.From(() => AddNew(new MapBlock { 종류 = MapBlock.Kind.엄폐물, 크기 = new Vector3(3.2f, 1.15f, .6f) }, "엄폐물"));
    [ExportToolButton("소품 (차·나무 등)")] public Callable B4 => Callable.From(() => AddNew(new MapProp(), "소품"));
    [ExportToolButton("적 출현 구역")] public Callable B5 => Callable.From(() => AddNew(new MapSpawnZone(), "출현구역"));
    [ExportToolButton("고정 적")] public Callable B6 => Callable.From(() => AddNew(new MapEnemy(), "고정적"));
    [ExportToolButton("증원 지점")] public Callable B7 => Callable.From(() => AddNew(new MapReinforce(), "증원"));
    [ExportToolButton("상자 자리")] public Callable B8 => Callable.From(() => AddNew(new MapLoot(), "상자자리"));
    [ExportToolButton("출격 지점")] public Callable B9 => Callable.From(() => AddNew(new MapSpawn(), "출격"));
    [ExportToolButton("탈출구")] public Callable B10 => Callable.From(() => AddNew(new MapExit(), "탈출구"));
    [ExportToolButton("구역")] public Callable B11 => Callable.From(() => AddNew(new MapZone(), "구역"));

    [ExportCategory("점검")]
    [ExportToolButton("점검표 새로 고침")] public Callable BCheck => Callable.From(() => { Rebuild(); NotifyPropertyListChanged(); GD.Print(report); });   // 아래 Output 창에도 찍는다(넓게 보기)
    [Export(PropertyHint.MultilineText)] public string 점검표 { get => report; set { } }

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {   // 점검표는 보기만 하고 맵 파일에는 저장하지 않는다
        if (property["name"].AsStringName() == PropertyName.점검표) property["usage"] = (int)(PropertyUsageFlags.Editor | PropertyUsageFlags.ReadOnly);
    }

    bool dirty = true; int lastSig, lastZoneSig; double timer; MultiMeshInstance3D pv; MeshInstance3D[] border;
    public static MapRoot Of(Node n) { for (var p = n.GetParent(); p != null; p = p.GetParent()) if (p is MapRoot r) return r; return null; }

    public override void _Ready()
    {
        if (!Engine.IsEditorHint())
        {   // 맵 씬을 직접 실행(F6)했다면 게임을 띄워 이 맵으로 곧장 출격한다
            if (GetTree().CurrentScene == this) { Main.MapPath = SceneFilePath; Main.QuickStart = true; GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://Main.tscn"); }
            return;
        }
        Rebuild(); RefreshAll();
    }
    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint()) return;
        timer += delta; if (timer < .4) return; timer = 0;
        int sig = Sig(); if (sig != lastSig || dirty) { lastSig = sig; Rebuild(); }
    }
    List<MapMarker> Markers() { var l = new List<MapMarker>(); City.Walk(this, l); return l; }
    int Sig() { unchecked { int h = 1; foreach (var m in Markers()) { var x = City.Xf(m, this); var o = x.Origin; var e = x.Basis.GetEuler(); var s = x.Basis.Scale; h = h * 31 + m.Sig(); foreach (var f in new[] { o.X, o.Y, o.Z, e.X, e.Y, e.Z, s.X, s.Y, s.Z }) h = h * 31 + Mathf.RoundToInt(f * 50); h = h * 31 + m.GetType().Name.Length; } return h; } }
    void RefreshAll() { if (Engine.IsEditorHint() && IsInsideTree()) foreach (var m in Markers()) m.Refresh(); }

    void Rebuild()
    {
        dirty = false;
        try
        {
            var city = new City(); var mm = city.Preview(this);
            if (pv == null) { pv = new MultiMeshInstance3D { MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .9f } }; pv.SetMeta("viz", true); AddChild(pv, false, InternalMode.Front); }
            pv.Multimesh = mm; pv.Visible = preview;
            DrawBorder();
            int zs = 0; unchecked { foreach (var m in Markers()) if (m is MapZone) { var o = City.Xf(m, this).Origin; zs = zs * 31 + m.Sig() + Mathf.RoundToInt(o.X) * 7 + Mathf.RoundToInt(o.Z); } }
            if (zs != lastZoneSig) { lastZoneSig = zs; foreach (var m in Markers()) if (m is MapBlock) m.Refresh(); }   // 구역이 바뀌면 상자 색조도 바뀐다
            report = MakeReport();
        }
        catch (Exception e) { report = "점검 중 오류: " + e.Message; GD.PrintErr(e.ToString()); }
    }
    void DrawBorder()
    {
        float h = Mathf.Max(60, mapSize / 2);
        if (border == null)
        {
            border = new MeshInstance3D[4]; var mat = new StandardMaterial3D { AlbedoColor = new Color(1, .3f, .3f, .8f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            for (int i = 0; i < 4; i++) { border[i] = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One }, MaterialOverride = mat }; border[i].SetMeta("viz", true); AddChild(border[i], false, InternalMode.Front); }
        }
        for (int i = 0; i < 4; i++) { bool xs = i < 2; float s = i % 2 == 0 ? -1 : 1; border[i].Position = xs ? new Vector3(0, 1, s * h) : new Vector3(s * h, 1, 0); border[i].Scale = xs ? new Vector3(h * 2, 2, .6f) : new Vector3(.6f, 2, h * 2); }
    }

    // ----- 점검표: 한 판에 무엇이 얼마나 나오는지 20판을 뽑아 보고, 흔한 실수를 짚는다 -----
    public string MakeReport()
    {
        var ms = Markers(); var sb = new StringBuilder(); float half = Mathf.Max(60, mapSize / 2);
        int Cnt<T>() => ms.Count(m => m is T);
        var blocks = ms.OfType<MapBlock>().ToList();
        sb.AppendLine($"[{mapName}]  {half * 2:0} × {half * 2:0}m");
        sb.AppendLine($"건물 {blocks.Count(b => b.종류 == MapBlock.Kind.건물)} · 벽·바닥 상자 {blocks.Count(b => b.종류 == MapBlock.Kind.상자)} · 엄폐물 {blocks.Count(b => b.종류 == MapBlock.Kind.엄폐물)} · 소품 {Cnt<MapProp>()}");
        sb.AppendLine($"출격 지점 {Cnt<MapSpawn>()} · 탈출구 {Cnt<MapExit>()} · 증원 지점 {Cnt<MapReinforce>()} · 구역 {Cnt<MapZone>()}");

        const int N = 20; var city = new City(); var eTot = new float[8]; var lTot = new float[4]; int eMin = int.MaxValue, eMax = 0; float eSum = 0, lSum = 0;
        string[] zoneNames = null; float[] zE = null, zL = null;
        for (int s = 1; s <= N; s++)
        {
            city.Collect(this, s * 7919, 2);
            if (zE == null) { zoneNames = City.ZoneNames; zE = new float[zoneNames.Length]; zL = new float[zoneNames.Length]; }
            foreach (var e in city.Enemies) { eTot[e.Type]++; zE[City.Zone(e.P)]++; }
            foreach (var l in city.Loot) { lTot[l.Tier]++; zL[City.Zone(l.P)]++; }
            eMin = Math.Min(eMin, city.Enemies.Count); eMax = Math.Max(eMax, city.Enemies.Count); eSum += city.Enemies.Count; lSum += city.Loot.Count;
        }
        string[] en = { "와스프", "로켓티어", "리퍼", "센티넬", "바스티온", "마더", "트루퍼", "용병기" };
        sb.AppendLine();
        sb.AppendLine($"적: 출현 구역 {Cnt<MapSpawnZone>()}곳 + 고정 {Cnt<MapEnemy>()}기");
        sb.AppendLine($"  한 판 평균 {eSum / N:0.#}기 (적을 때 {eMin} ~ 많을 때 {eMax}, {N}판 뽑아 봄)");
        sb.AppendLine("  기종별 평균: " + string.Join(", ", Enumerable.Range(0, 8).Where(i => eTot[i] > 0).Select(i => $"{en[i]} {eTot[i] / N:0.#}")));
        sb.AppendLine($"상자: 자리 {Cnt<MapLoot>()}곳, 한 판 평균 {lSum / N:0.#}개 (1등급 {lTot[1] / N:0.#} / 2등급 {lTot[2] / N:0.#} / 3등급 {lTot[3] / N:0.#})");
        sb.AppendLine("구역별 한 판 평균:");
        for (int i = 0; i < zoneNames.Length; i++) sb.AppendLine($"  {(i == 0 ? "(구역 밖) " : "")}{zoneNames[i]}: 적 {zE[i] / N:0.#}기, 상자 {zL[i] / N:0.#}개");

        var spawns = ms.OfType<MapSpawn>().ToList(); var exits = ms.OfType<MapExit>().ToList();
        if (spawns.Count > 0 && exits.Count > 0)
        {
            sb.AppendLine(); sb.AppendLine($"걸어서 가는 시간(직선, 초속 {T.Walk:0.#}m. 실제로는 돌아가므로 1.3~1.6배):");
            for (int i = 0; i < spawns.Count; i++)
                sb.AppendLine($"  출격 {i + 1} → " + string.Join(", ", exits.Select(x => { float d = City.Xf(spawns[i], this).Origin.DistanceTo(City.Xf(x, this).Origin); int sec = Mathf.RoundToInt(d / T.Walk); return $"{x.이름} {d:0}m {sec / 60}분 {sec % 60:00}초"; })));
        }

        var warn = new List<string>();
        if (spawns.Count == 0) warn.Add("출격 지점이 없습니다. 맵 한가운데에서 시작하게 됩니다.");
        if (exits.Count == 0) warn.Add("탈출구가 없습니다. 임시 탈출구가 하나 놓입니다.");
        if (Cnt<MapReinforce>() == 0) warn.Add("증원 지점이 없습니다. 추적대가 표적 둘레 아무 데서나 나옵니다.");
        city.Collect(this, 1, 2);
        foreach (var m in ms)
        {
            var o = City.Xf(m, this).Origin; string nm = m.Name;
            if (Mathf.Abs(o.X) > half || Mathf.Abs(o.Z) > half) warn.Add($"'{nm}'이(가) 맵 밖에 있습니다.");
            if (m is MapBlock || m is MapZone || m is MapProp) continue;
            if (m is not MapSpawnZone && city.Inside(o + Vector3.Up * .8f)) warn.Add($"'{nm}'이(가) 상자 속에 묻혀 있습니다.");
            if (m is MapExit) foreach (var s in spawns) if (City.Xf(s, this).Origin.DistanceTo(o) < 80) warn.Add($"탈출구 '{nm}'이(가) 출격 지점 '{s.Name}'에서 80m 안입니다. 시작하자마자 탈출할 수 있습니다.");
            if (m is MapSpawnZone || m is MapEnemy) foreach (var s in spawns) if (City.Xf(s, this).Origin.DistanceTo(o) < 60) { warn.Add($"'{nm}'은(는) 출격 지점 '{s.Name}'에서 60m 안이라, 거기서 시작하는 판에는 적이 빠집니다."); break; }
        }
        sb.AppendLine(); sb.AppendLine(warn.Count == 0 ? "경고 없음" : "경고 " + warn.Count + "건:"); foreach (var w in warn.Take(30)) sb.AppendLine("  - " + w);
        return sb.ToString();
    }

    // ----- 추가 단추 -----
    void AddNew(MapMarker n, string baseName)
    {
#if TOOLS
        if (!Engine.IsEditorHint()) return;
        var pos = Vector3.Zero;
        var cam = EditorInterface.Singleton.GetEditorViewport3D(0)?.GetCamera3D();
        if (cam != null)
        {   // 화면 가운데가 닿는 바닥(y=0). 하늘을 보고 있으면 카메라 앞 30m
            var o = cam.GlobalPosition; var d = -cam.GlobalBasis.Z; float t = d.Y < -.05f ? -o.Y / d.Y : 30;
            pos = o + d * Mathf.Clamp(t, 5, 300); pos = new Vector3(Mathf.Round(pos.X), 0, Mathf.Round(pos.Z));
        }
        int k = 1; while (HasNode(baseName + k)) k++; n.Name = baseName + k; n.Position = ToLocal(pos);
        var root = GetTree().EditedSceneRoot ?? this; var ur = EditorInterface.Singleton.GetEditorUndoRedo();
        ur.CreateAction("맵툴: " + baseName + " 추가");
        ur.AddDoMethod(this, Node.MethodName.AddChild, n, true); ur.AddDoProperty(n, Node.PropertyName.Owner, root); ur.AddDoReference(n);
        ur.AddUndoMethod(this, Node.MethodName.RemoveChild, n);
        ur.CommitAction();
        var sel = EditorInterface.Singleton.GetSelection(); sel.Clear(); sel.AddNode(n);
#endif
    }
}
