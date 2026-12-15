using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// 스탯 비교 막대: 지금 장착과 미리 보는 부품의 차이를 초록/빨강으로 보여 준다
public partial class StatBars : Control
{
    public Loadout Cur, Pre; Font font;
    public override void _Ready() { font = ThemeDB.FallbackFont; CustomMinimumSize = new Vector2(0, 380); }
    public override void _Process(double d) { if (Cur != null) { int n = Rows(Cur, Pre ?? Cur).Length; var h = 52 + n * 24 + 6; if (Mathf.Abs(CustomMinimumSize.Y - h) > 1) CustomMinimumSize = new Vector2(0, h); } QueueRedraw(); }
    public static (string n, float a, float b, float max, bool lowGood)[] Rows(Loadout a, Loadout b)
    {
        var l = new List<(string n, float a, float b, float max, bool lowGood)>
        {
            ("AP(내구)", a.MaxAp, b.MaxAp, 6500, false), ("재생 쉴드", a.ShieldMax, b.ShieldMax, 800, false), ("자세 안정", a.Stability, b.Stability, 2700, false),
            ("이동 속도", a.SpeedMult(0) * 100, b.SpeedMult(0) * 100, 130, false), ("회피 횟수", a.QbCount, b.QbCount, 20, false),
            ("EN 용량", a.EnMax, b.EnMax, 2600, false), ("EN 회복", a.EnRegen, b.EnRegen, 800, false),
            ("유효 조준", a.AimRange, b.AimRange, 260, false), ("총 초당 피해", a.Dps, b.Dps, 600, false), ("가방 칸", a.BagSlots, b.BagSlots, 25, false),
        };
        // 무기 자리는 무기 자체의 수치도 견준다
        foreach (var (nm, wa, wb) in new[] { ("오른손", a.Wp(0), b.Wp(0)), ("왼손", a.Wp(1), b.Wp(1)), ("오른어깨", a.Wp(2), b.Wp(2)), ("왼어깨", a.Wp(3), b.Wp(3)) })
        {
            if (wa == wb) continue; var x = W.Get(wa); var y = W.Get(wb); if (x == null && y == null) continue;
            l.Add((nm + " 공격력", x?.Dmg ?? 0, y?.Dmg ?? 0, 1000, false)); l.Add((nm + " 충격", x?.Imp ?? 0, y?.Imp ?? 0, 500, false));
            if ((x?.Melee ?? false) || (y?.Melee ?? false)) { l.Add((nm + " 베기 전진(m)", x?.Lunge ?? 0, y?.Lunge ?? 0, 6, false)); l.Add((nm + " 칼 범위(m)", x?.Reach ?? 0, y?.Reach ?? 0, 5, false)); }
        }
        return l.ToArray();
    }
    static readonly Color Dim = new(.62f, .66f, .74f), Up = new(.4f, 1, .5f), Down = new(1, .45f, .4f);
    // 적재 계기: 막대 끝의 흰 선이 한계. 넘으면 빨갛다
    void Meter(float y, string name, float a, float b, float lim, float top, string unit)
    {
        float w = Size.X; DrawString(font, new Vector2(0, y + 14), name, HorizontalAlignment.Left, -1, 14, Dim);
        string val = Mathf.Abs(b - a) > .01f ? $"{a:0} → {b:0} / {lim:0}{unit}" : $"{a:0} / {lim:0}{unit}";
        DrawString(font, new Vector2(0, y + 14), val, HorizontalAlignment.Right, w, 14, b > lim ? Down : Mathf.Abs(b - a) > .01f ? (b < a ? Up : new Color(1, .85f, .4f)) : Colors.White);
        float by = y + 22, bh = 10; DrawRect(new Rect2(0, by, w, bh), new Color(0, 0, 0, .55f));
        float fa = Mathf.Clamp(a / top, 0, 1), fb = Mathf.Clamp(b / top, 0, 1);
        DrawRect(new Rect2(0, by, w * fb, bh), b > lim ? new Color(.95f, .3f, .3f) : new Color(.75f, .82f, .92f));
        if (Mathf.Abs(fb - fa) > .001f) DrawRect(new Rect2(w * Mathf.Min(fa, fb), by, w * Mathf.Abs(fb - fa), bh), b > a ? new Color(1, .75f, .3f) : new Color(.3f, .9f, .4f));
        float lx = w * Mathf.Clamp(lim / top, 0, 1); DrawRect(new Rect2(lx - 1, by - 4, 2, bh + 8), Colors.White);
    }
    public override void _Draw()
    {
        if (Cur == null) return; var p = Pre ?? Cur; float w = Size.X;
        float top = Mathf.Max(Mathf.Max(p.Load, Cur.Load) * 1.25f, Mathf.Max(p.Weight, Cur.Weight) * 1.05f);
        Meter(0, "총 무게 / 적재 한계", Cur.Weight, p.Weight, p.Load, top, "");
        var rows = Rows(Cur, p);
        for (int i = 0; i < rows.Length; i++)
        {
            var r = rows[i]; float y = 52 + i * 24; bool chg = Mathf.Abs(r.b - r.a) > .01f, better = r.lowGood ? r.b < r.a : r.b > r.a;
            if (i % 2 == 0) DrawRect(new Rect2(0, y, w, 24), new Color(1, 1, 1, .03f));
            DrawString(font, new Vector2(6, y + 17), r.n, HorizontalAlignment.Left, -1, 14, Dim);
            float bx = 130, bw = w - bx - 150; DrawRect(new Rect2(bx, y + 9, bw, 6), new Color(0, 0, 0, .5f));
            float fa = Mathf.Clamp(r.a / r.max, 0, 1), fb = Mathf.Clamp(r.b / r.max, 0, 1);
            DrawRect(new Rect2(bx, y + 9, bw * Mathf.Min(fa, fb), 6), new Color(.75f, .8f, .9f));
            if (chg) DrawRect(new Rect2(bx + bw * Mathf.Min(fa, fb), y + 9, bw * Mathf.Abs(fb - fa), 6), better ? Up : Down);
            if (chg) { DrawString(font, new Vector2(0, y + 17), $"{r.a:0}", HorizontalAlignment.Right, w - 74, 14, new Color(.7f, .7f, .7f)); DrawString(font, new Vector2(0, y + 17), $"▶ {r.b:0}", HorizontalAlignment.Right, w - 4, 15, better ? Up : Down); }
            else DrawString(font, new Vector2(0, y + 17), $"{r.a:0}", HorizontalAlignment.Right, w - 4, 15, Colors.White);
        }
    }
}

// 대기실: 정비대(누운 캐릭터에서 부위를 집어 갈아 끼운다) · 창고 · 상점 · 협동 · 출격
public partial class Hub : Node
{
    Node3D stage, modelRoot, model; Camera3D cam; Control ui; int page, slot = -1, hoverSlot = -1; Stack stashSel; string ip = "127.0.0.1";
    Stack preview; string shownKey = ""; Vector3 camPos, camLook, curLook; StatBars bars; Tip tip;
    readonly MeshInstance3D[] hi = new MeshInstance3D[Db.NS]; readonly Label3D[] labels = new Label3D[Db.NS]; readonly List<Area3D> picks = new();
    static readonly (Vector3 c, Vector3 s)[][] PickBoxes =
    {
        new[] { (new Vector3(0, 1.5f, 0), new Vector3(.4f, .42f, .36f)) },                                                         // 머리
        new[] { (new Vector3(0, 1.12f, 0), new Vector3(.3f, .4f, .3f)) },                                                          // 코어
        new[] { (new Vector3(.25f, 1.15f, 0), new Vector3(.16f, .38f, .2f)), (new Vector3(-.25f, 1.15f, 0), new Vector3(.16f, .38f, .2f)) },   // 팔
        new[] { (new Vector3(0, .44f, 0), new Vector3(.46f, .86f, .42f)) },                                                        // 다리
        new[] { (new Vector3(.3f, 1.42f, .3f), new Vector3(.22f, .7f, .3f)), (new Vector3(-.3f, 1.42f, .3f), new Vector3(.22f, .7f, .3f)) },   // 부스터
        new[] { (new Vector3(.28f, .66f, -.02f), new Vector3(.16f, .55f, .2f)) },                                                  // 오른손
        new[] { (new Vector3(-.28f, .66f, -.02f), new Vector3(.16f, .55f, .2f)) },                                                 // 왼손
        new[] { (new Vector3(.21f, 1.5f, -.05f), new Vector3(.2f, .2f, .4f)) },                                                    // 오른어깨
        new[] { (new Vector3(-.21f, 1.5f, -.05f), new Vector3(.2f, .2f, .4f)) },                                                   // 왼어깨
        new[] { (new Vector3(-.13f, 1.82f, .03f), new Vector3(.14f, .14f, .14f)) },                                                // FCS(머리 위 안테나)
        new[] { (new Vector3(0, 1.0f, .26f), new Vector3(.2f, .16f, .12f)) },                                                      // 제너레이터(등)
        new[] { (new Vector3(0, 1.32f, -.2f), new Vector3(.12f, .1f, .08f)) },                                                     // 확장 기능(가슴)
    };
    const uint PickLayer = 8;
    static readonly Vector3 HomePos = new(0, 1.2f, -4.6f), HomeLook = new(0, .98f, 0);
    static readonly Vector3[] LabelOff = { new(-.55f, .2f, 0), new(-.7f, 0, 0), new(.5f, .05f, 0), new(.6f, -.1f, 0), new(.45f, .45f, 0), new(.45f, -.25f, 0), new(-.45f, -.25f, 0), new(.4f, .22f, 0), new(-.4f, .22f, 0), new(-.35f, .12f, 0), new(.45f, -.2f, 0), new(-.65f, .12f, 0) };
    float spin; bool dragging, dragged;
    const float LeftW = .27f, RightX = .7f;   // 조립 화면: 왼쪽 목록 | 가운데 기체 | 오른쪽 능력치
    static readonly (string name, int[] slots)[] SlotGroups = { ("무기", new[] { 5, 6, 7, 8 }), ("프레임", new[] { 0, 1, 2, 3 }), ("내장", new[] { 4, 9, 10 }), ("확장", new[] { 11 }) };

    public override void _Ready()
    {
        stage = new Node3D(); AddChild(stage);
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(.07f, .08f, .1f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.6f, .62f, .7f), AmbientLightEnergy = .55f };
        stage.AddChild(new WorldEnvironment { Environment = env });
        var sun = new DirectionalLight3D { LightEnergy = .55f, ShadowEnabled = true }; stage.AddChild(sun); sun.RotationDegrees = new Vector3(-60, -110, 0);
        // 정비대: 바닥, 둥근 받침대, 뒤쪽 벽과 정비 암. 캐릭터는 받침대 위에 서 있다
        M.Box(stage, new Vector3(0, -.05f, 0), new Vector3(10, .1f, 8), new Color(.2f, .21f, .25f));
        var ped = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = .75f, BottomRadius = .85f, Height = .12f }, MaterialOverride = M.Mat(new Color(.3f, .32f, .38f)), Position = new Vector3(0, .06f, 0) }; stage.AddChild(ped);
        var ring = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = .8f, BottomRadius = .8f, Height = .02f }, MaterialOverride = M.Mat(new Color(.5f, .8f, .9f), true), Position = new Vector3(0, .125f, 0) }; stage.AddChild(ring);
        M.Box(stage, new Vector3(0, 1.4f, 2.0f), new Vector3(8, 2.8f, .1f), new Color(.16f, .17f, .2f));           // 뒷벽
        foreach (float x in new[] { -1.5f, 0f, 1.5f }) M.Box(stage, new Vector3(x, 1.4f, 1.92f), new Vector3(.06f, 2.6f, .05f), new Color(.9f, .6f, .2f), true);
        foreach (int sx in new[] { -1, 1 }) { M.Box(stage, new Vector3(sx * 1.25f, 1.1f, .5f), new Vector3(.1f, 2.2f, .1f), new Color(.28f, .3f, .35f)); M.Box(stage, new Vector3(sx * .95f, 2.15f, .5f), new Vector3(.7f, .08f, .08f), new Color(.28f, .3f, .35f)); }
        cam = new Camera3D { Fov = 40, HOffset = .75f }; stage.AddChild(cam); camPos = HomePos; camLook = curLook = HomeLook; cam.Position = camPos; cam.MakeCurrent();
        modelRoot = new Node3D { Position = new Vector3(0, .13f, 0) }; stage.AddChild(modelRoot);   // 받침대 위에 선 자세
        for (int s = 0; s < Db.NS; s++)
        {
            foreach (var (c, sz) in PickBoxes[s])
            {
                var a = new Area3D { Position = c, CollisionLayer = PickLayer, CollisionMask = 0, Monitoring = false }; a.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = sz } }); a.SetMeta("slot", s);
                modelRoot.AddChild(a); picks.Add(a);
                var h = new MeshInstance3D { Mesh = new BoxMesh { Size = sz * 1.06f }, MaterialOverride = M.Mat(new Color(1, .9f, .3f), true, .28f), Visible = false }; a.AddChild(h); if (hi[s] == null) hi[s] = h; else h.SetMeta("pair", s);
            }
            labels[s] = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, PixelSize = .0021f, FontSize = 30, OutlineSize = 8, Position = PickBoxes[s][0].c + LabelOff[s] };
            modelRoot.AddChild(labels[s]);
        }
        var layer = new CanvasLayer(); AddChild(layer);
        ui = new Control(); ui.SetAnchorsPreset(Control.LayoutPreset.FullRect); ui.MouseFilter = Control.MouseFilterEnum.Ignore; layer.AddChild(ui);
    }

    Loadout Lo(Stack over = null)
    {
        var S = Main.S; var defs = S.EquipDefs(); var lvs = S.EquipLvs();
        if (over != null) { int s = SlotFor(over); defs[s] = over.Item - 100; lvs[s] = over.Lv; }
        return Loadout.From(defs, lvs);
    }
    // 미리 보기할 자리: 지금 고른 자리에 맞으면 거기, 아니면 그 부품의 기본 자리
    int SlotFor(Stack st) { var d = Items.Part(st.Item); return slot >= 0 && Db.Fits(d, slot) ? slot : (int)d.Slot; }
    void ShowModel(Stack over, bool pop = false)
    {
        var lo = Lo(over); string key = string.Join(",", lo.D.Select(d => d.Id)); if (key == shownKey && !pop) return; shownKey = key;
        model?.QueueFree(); model = MechModel.Build(modelRoot, lo);
        AfterRain.FinishModel(model, lo, true);
        int ps = over != null ? SlotFor(over) : slot;
        if (pop && ps >= 0)
        {   // 갈아 끼우는 연출: 부품이 위에서 내려와 끼워진다
            var g = MechModel.SlotNode(model, ps); g.Position = new Vector3(0, 0, -.6f);   // 앞에서 밀려 들어와 끼워진다
            var tw = g.CreateTween(); tw.TweenProperty(g, "position", Vector3.Zero, .28f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
    }

    public override void _Process(double d)
    {
        if (cam == null) return; float k = Mathf.Min(1, (float)d * 6);
        modelRoot.Rotation = new Vector3(0, Mathf.LerpAngle(modelRoot.Rotation.Y, page == 0 ? spin : 0, k), 0);
        if (page == 0 && slot >= 0) { var wp = modelRoot.ToGlobal(PickBoxes[slot][0].c); wp.X *= .4f; wp.Z = 0; camLook = wp; camPos = wp + new Vector3(0, .1f, -3.5f); }
        else { camPos = HomePos; camLook = HomeLook; }
        cam.Position = cam.Position.Lerp(camPos, k); curLook = curLook.Lerp(camLook, k);
        // 화면 오른쪽은 UI가 덮으므로, 보는 지점을 옮겨 캐릭터가 왼쪽에 오게 한다
        cam.LookAt(curLook, Vector3.Up); cam.HOffset = page == 0 ? cam.Position.DistanceTo(curLook) * .02f : cam.Position.DistanceTo(curLook) * .17f;
        for (int s = 0; s < Db.NS; s++)
        {
            bool on = page == 0 && (s == slot || s == hoverSlot);
            foreach (var a in picks) if (a.GetMeta("slot").AsInt32() == s) a.GetChild<MeshInstance3D>(1).Visible = on;
            labels[s].Visible = false;   // 이름은 왼쪽 목록에 있다(3D 글자는 서로 겹쳐서 끈다)
            labels[s].Modulate = on ? new Color(1, .9f, .3f) : Colors.White;
        }
        if (page == 0) ShowModel(preview);
    }
    public override void _PhysicsProcess(double d)
    {
        hoverSlot = -1; if (page != 0 || cam == null) return;
        var mp = cam.GetViewport().GetMousePosition(); var vs = cam.GetViewport().GetVisibleRect().Size; if (mp.X < vs.X * LeftW || mp.X > vs.X * RightX) return;
        var from = cam.ProjectRayOrigin(mp); var q = PhysicsRayQueryParameters3D.Create(from, from + cam.ProjectRayNormal(mp) * 20, PickLayer); q.CollideWithAreas = true; q.CollideWithBodies = false;
        var r = cam.GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (r.Count > 0) hoverSlot = r["collider"].As<Node>().GetMeta("slot").AsInt32();
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if (page != 0) return;
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) { if (hoverSlot >= 0 || slot < 0) { slot = hoverSlot; preview = null; Refresh(); } }
        // 우클릭 끌기: 캐릭터를 돌려 본다. 끌지 않고 떼면 전체 보기로 돌아간다
        if (e is InputEventMouseButton rb && rb.ButtonIndex == MouseButton.Right)
        {
            if (rb.Pressed) { dragging = true; dragged = false; }
            else { dragging = false; if (!dragged && slot >= 0) { slot = -1; preview = null; Refresh(); } }
        }
        if (e is InputEventMouseMotion mm && dragging) { spin += mm.Relative.X * .01f; if (Mathf.Abs(mm.Relative.X) > 1) dragged = true; }
    }

    static Label L(Node p, string t, int size = 16, Color? c = null) { var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart }; l.AddThemeFontSizeOverride("font_size", size); if (c.HasValue) l.AddThemeColorOverride("font_color", c.Value); p.AddChild(l); return l; }
    static Button B(Node p, string t, Action a, bool disabled = false) { var b = new Button { Text = t, Disabled = disabled }; b.Pressed += a; p.AddChild(b); return b; }
    void Changed() { Main.S.Write(); Refresh(); }
    string CostText(List<(int item, int n)> cost, int credits = 0) => (credits > 0 ? $"{credits} 크레딧, " : "") + string.Join(", ", cost.Select(c => $"{Items.Name(new Stack { Item = c.item })} {Main.S.StashGrid.Count(c.item)}/{c.n}"));
    bool CanPay(List<(int item, int n)> cost, int credits = 0) => Main.S.Credits >= credits && cost.All(c => Main.S.StashGrid.Count(c.item) >= c.n);
    void Upgrade(Stack p, int basicSlot = -1) { Main.S.Credits -= Items.UpgradeCredits(p); var sg = Main.S.StashGrid; foreach (var c in Items.UpgradeCost(p)) sg.Take(c.item, c.n); p.Lv++; if (basicSlot >= 0) Main.S.BasicLv[basicSlot] = p.Lv; shownKey = ""; Changed(); }

    // 장착: 창고의 부품(fromStash) 또는 기본 부품(basicId)을 자리 s에 끼운다. 빼낸 부품은 창고로
    void Equip(int s, Stack fromStash, int basicId = -1)
    {
        var S = Main.S; var cur = S.Equip[s]; var stash = S.StashGrid;
        bool test = fromStash == null && Db.Parts[basicId].Price > 0;   // 시험 모드로 공짜 장착
        var nw = fromStash != null ? new Stack { Item = fromStash.Item, Lv = fromStash.Lv } : new Stack { Item = 100 + basicId, Lv = test ? 0 : S.BasicLv[s] };
        if (fromStash != null) stash.Remove(fromStash);
        if (!S.IsBasic(s) && stash.Add(new Stack { Item = cur.Item, Lv = cur.Lv }) > 0) { if (fromStash != null) stash.L.Add(fromStash); popupMsg = "창고에 빼낸 부품을 둘 자리가 없습니다"; Refresh(); return; }
        S.Equip[s] = nw; S.TestSlot[s] = test; preview = null; S.Write(); ShowModel(null, true); Refresh();
    }
    string popupMsg = "";

    // ----- 부품 그림 -----
    // 부품 하나만 따로 찍은 그림(only=true) 또는 몸 전체를 어둡게 두고 그 부위만 밝힌 그림(붙는 자리)
    Control Thumb(Loadout lo, int s, int px, bool only)
    {
        var vp = new SubViewport { Size = new Vector2I(px, px), OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0, 0, 0, 0), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.75f, .77f, .85f), AmbientLightEnergy = 1 };
        vp.AddChild(new WorldEnvironment { Environment = env });
        var sun = new DirectionalLight3D { LightEnergy = .9f }; vp.AddChild(sun); sun.RotationDegrees = new Vector3(-40, 150, 0);
        var root = new Node3D(); vp.AddChild(root); var m = MechModel.Build(root, lo);
        var ghost = M.Mat(new Color(.4f, .43f, .5f));
        foreach (var ch in MechModel.Groups(m))
        {
            if (ch.Name == "Slot" + s) continue;
            if (only) ch.Visible = false;
            else foreach (var mi in ch.FindChildren("*", "MeshInstance3D", true, false)) ((MeshInstance3D)mi).MaterialOverride = ghost;
        }
        Vector3 mn = new(9, 9, 9), mx = new(-9, -9, -9);
        if (only) foreach (var (bc, bs) in PickBoxes[s]) { mn = mn.Min(bc - bs / 2); mx = mx.Max(bc + bs / 2); } else { mn = new Vector3(-.6f, 0, -.5f); mx = new Vector3(.6f, 1.95f, .5f); }
        var cen = (mn + mx) / 2; float ext = (mx - mn).Length() / 2;
        var cam2 = new Camera3D { Fov = 30 }; vp.AddChild(cam2); var dir = (only ? new Vector3(-.75f, .35f, -1) : new Vector3(-.45f, .12f, -1)).Normalized();
        cam2.Position = cen + dir * ext / Mathf.Tan(Mathf.DegToRad(15)) * 1.08f; cam2.LookAtFromPosition(cam2.Position, cen, Vector3.Up); cam2.Current = true;
        var tr = new TextureRect { Texture = vp.GetTexture(), CustomMinimumSize = new Vector2(px, px), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
        tr.AddChild(vp); return tr;
    }
    // 그림 카드: 부품 그림 + 이름. 글 목록 대신 이것을 고른다
    Button Card(Node parent, Stack st, int s, string top, bool equipped, Action click)
    {
        var d = Items.Part(st.Item); var rc = Items.RarCol[Items.Rar(st.Item)];
        var b = new Button { CustomMinimumSize = new Vector2(172, 178), ClipContents = true }; b.Pressed += click; parent.AddChild(b);
        var bg = new ColorRect { Color = new Color(rc.R * .16f, rc.G * .16f, rc.B * .2f, .9f), MouseFilter = Control.MouseFilterEnum.Ignore }; bg.SetAnchorsPreset(Control.LayoutPreset.FullRect); bg.OffsetLeft = 3; bg.OffsetTop = 3; bg.OffsetRight = -3; bg.OffsetBottom = -3; b.AddChild(bg);
        var img = new IconRect { Part = st.Item - 100, CustomMinimumSize = new Vector2(128, 128), Size = new Vector2(128, 128), Position = new Vector2(22, 20) }; b.AddChild(img);
        var bar = new ColorRect { Color = equipped ? new Color(1, .85f, .3f) : rc, MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(3, 3), Size = new Vector2(166, equipped ? 5 : 3) }; b.AddChild(bar);
        var tl = new Label { Text = top, Position = new Vector2(8, 8), MouseFilter = Control.MouseFilterEnum.Ignore }; tl.AddThemeFontSizeOverride("font_size", 12); tl.AddThemeColorOverride("font_color", equipped ? new Color(1, .9f, .4f) : new Color(.8f, .8f, .8f)); b.AddChild(tl);
        var nl = new Label { Text = Items.Name(st), Position = new Vector2(4, 150), Size = new Vector2(164, 22), HorizontalAlignment = HorizontalAlignment.Center, ClipText = true, MouseFilter = Control.MouseFilterEnum.Ignore }; nl.AddThemeFontSizeOverride("font_size", 14); nl.AddThemeColorOverride("font_color", rc); b.AddChild(nl);
        return b;
    }
    // 목록 한 줄: 작은 그림 + 위 작은 글씨(자리·출처) + 부품 이름 + 오른쪽 무게
    Button Row(Node parent, Stack st, string tag, string right, bool sel, Action click)
    {
        var rc = Items.RarCol[Items.Rar(st.Item)]; bool empty = Items.Part(st.Item).Id == 0 && Items.Name(st) == "비어 있음";
        var b = new Button { CustomMinimumSize = new Vector2(0, 54), ClipContents = true, FocusMode = Control.FocusModeEnum.None }; b.Pressed += click; parent.AddChild(b);
        var sb = new StyleBoxFlat { BgColor = sel ? new Color(.32f, .27f, .1f, .95f) : new Color(.09f, .1f, .13f, .92f), BorderColor = sel ? new Color(1, .85f, .3f) : rc with { A = .8f } }; sb.BorderWidthLeft = 4; if (sel) sb.SetBorderWidthAll(2);
        var sh = (StyleBoxFlat)sb.Duplicate(); sh.BgColor = new Color(.18f, .2f, .26f, .95f);
        b.AddThemeStyleboxOverride("normal", sb); b.AddThemeStyleboxOverride("hover", sh); b.AddThemeStyleboxOverride("pressed", sh);
        var img = new IconRect { Part = st.Item - 100, Size = new Vector2(46, 46), Position = new Vector2(8, 4) }; b.AddChild(img);
        var tl = new Label { Text = tag, Position = new Vector2(62, 4), MouseFilter = Control.MouseFilterEnum.Ignore }; tl.AddThemeFontSizeOverride("font_size", 12); tl.AddThemeColorOverride("font_color", sel ? new Color(1, .9f, .4f) : new Color(.6f, .65f, .72f)); b.AddChild(tl);
        var nl = new Label { Text = Items.Name(st) + (st.Lv > 0 ? $" +{st.Lv}" : ""), MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true }; nl.AddThemeFontSizeOverride("font_size", 16); nl.AddThemeColorOverride("font_color", rc); b.AddChild(nl);
        nl.SetAnchorsPreset(Control.LayoutPreset.TopWide); nl.OffsetLeft = 62; nl.OffsetRight = -8; nl.OffsetTop = 22; nl.OffsetBottom = 46;
        var rl = new Label { Text = right, MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right }; rl.AddThemeFontSizeOverride("font_size", 12); rl.AddThemeColorOverride("font_color", new Color(.6f, .65f, .72f)); b.AddChild(rl);
        rl.SetAnchorsPreset(Control.LayoutPreset.TopRight); rl.OffsetLeft = -110; rl.OffsetRight = -8; rl.OffsetTop = 4;
        return b;
    }
    static Control Section(Node p, string t)
    {
        var h = new HBoxContainer(); p.AddChild(h); var l = L(h, t, 13, new Color(1, .8f, .35f)); l.AutowrapMode = TextServer.AutowrapMode.Off;
        var line = new ColorRect { Color = new Color(1, .8f, .35f, .35f), CustomMinimumSize = new Vector2(0, 1), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; h.AddChild(line); return h;
    }
    static VBoxContainer Panel(Control ui, float l, float r, int top, int bottom)
    {
        var panel = new PanelContainer(); ui.AddChild(panel);
        var sb = new StyleBoxFlat { BgColor = new Color(.05f, .06f, .08f, .88f), BorderColor = new Color(1, .8f, .35f, .25f) }; sb.BorderWidthTop = 2; panel.AddThemeStyleboxOverride("panel", sb);
        panel.AnchorLeft = l; panel.AnchorRight = r; panel.AnchorTop = 0; panel.AnchorBottom = 1; panel.OffsetLeft = l == 0 ? 20 : 0; panel.OffsetRight = r == 1 ? -20 : 0; panel.OffsetTop = top; panel.OffsetBottom = bottom;
        var margin = new MarginContainer(); foreach (var s in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) margin.AddThemeConstantOverride(s, 12); panel.AddChild(margin);
        var sc = new ScrollContainer(); margin.AddChild(sc); sc.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", 6); sc.AddChild(v); return v;
    }
    // 비교 팝업: 붙는 자리 그림, 능력, 끼우면 오르는 값(초록)과 내리는 값(빨강)
    Control popup;
    void HidePopup() { if (popup != null && IsInstanceValid(popup)) popup.QueueFree(); popup = null; }
    void ShowPopup(Stack st, int s, bool compare)
    {
        HidePopup(); var d = Items.Part(st.Item); var rc = Items.RarCol[Items.Rar(st.Item)];
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 40 }; popup = p; ui.AddChild(p);
        var sb = new StyleBoxFlat { BgColor = new Color(.04f, .05f, .07f, .97f), BorderColor = rc }; sb.SetBorderWidthAll(2); sb.SetContentMarginAll(12); p.AddThemeStyleboxOverride("panel", sb);
        p.AnchorLeft = LeftW; p.AnchorRight = LeftW; p.AnchorTop = 0; p.OffsetLeft = 10; p.OffsetRight = 400; p.OffsetTop = 84;
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; p.AddChild(v);
        L(v, Items.Name(st), 21, rc).MouseFilter = Control.MouseFilterEnum.Ignore;
        var h = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; v.AddChild(h);
        h.AddChild(Thumb(Lo(st), s, 150, false));
        var hv = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore }; h.AddChild(hv);
        L(hv, "붙는 자리", 12, new Color(.65f, .7f, .8f)); L(hv, d.Cat == Cat.Hand ? "오른손·왼손 어디든" : d.Cat == Cat.Shoulder ? "오른어깨·왼어깨 어디든" : Db.SlotNames[s], 19, new Color(1, .9f, .4f));
        L(hv, "능력", 12, new Color(.65f, .7f, .8f)); L(hv, d.Desc, 14);
        L(hv, $"무게 {d.Weight:0.#}   내구 {d.Ap:0}" + (st.Lv > 0 ? $"   강화 +{st.Lv}" : ""), 13, new Color(.8f, .8f, .8f));
        if (d.Wpn != Wpn.None) L(v, W.Info(d.Wpn), 12, new Color(.75f, .9f, 1f));
        v.AddChild(new HSeparator());
        if (!compare) { L(v, "지금 장착 중인 부품입니다. 클릭하면 갈아 끼울 부품을 고릅니다.", 13, new Color(.8f, .8f, .8f)); return; }
        L(v, "클릭하면 장착. 바뀌는 값은 오른쪽 능력치에 초록(좋아짐)·빨강(나빠짐)으로 나옵니다.", 13, new Color(1, .9f, .5f));
        var lo2 = Lo(st); if (lo2.Overweight) L(v, $"과적: 부품 무게 {lo2.Weight:0} > 적재 {lo2.Load:0}. 이대로는 출격할 수 없습니다.", 14, new Color(1, .42f, .38f));
    }
    void Hover(Button b, Stack st, int s, bool compare)
    {
        b.MouseEntered += () => { if (compare) { preview = st; if (bars != null) bars.Pre = Lo(st); } ShowPopup(st, s, compare); };
        b.MouseExited += () => { if (preview == st) { preview = null; if (bars != null) bars.Pre = null; } HidePopup(); };
    }

    public void BotPop() { var st = Main.S.Stash.FirstOrDefault(x => x != null && Items.IsPart(x.Item) && slot >= 0 && Db.Fits(Items.Part(x.Item), slot)); if (st != null) { preview = st; if (bars != null) bars.Pre = Lo(st); ShowPopup(st, slot, true); } }
    public void BotSet(int pg, int sl) { page = pg; slot = sl; Refresh(); }
    public void Refresh()
    {
        if (ui == null) { CallDeferred(MethodName.Refresh); return; }
        var S = Main.S; var net = Main.Net; var lo = Lo();
        foreach (var c in ui.GetChildren()) c.QueueFree(); popup = null;
        for (int s = 0; s < Db.NS; s++) labels[s].Text = $"{Db.SlotNames[s]}{(Db.SlotKeys[s] != "" ? " (" + Db.SlotKeys[s] + ")" : "")}\n{Items.Name(S.Equip[s])}";
        if (page != 0) { preview = null; ShowModel(null); }
        // 위쪽 메뉴
        var tbg = new ColorRect { Color = new Color(.03f, .035f, .05f, .92f), MouseFilter = Control.MouseFilterEnum.Ignore }; ui.AddChild(tbg); tbg.AnchorLeft = 0; tbg.AnchorRight = 1; tbg.AnchorTop = 0; tbg.AnchorBottom = 0; tbg.OffsetLeft = 0; tbg.OffsetRight = 0; tbg.OffsetTop = 0; tbg.OffsetBottom = 70; tbg.CallDeferred("set", "size", new Vector2(4000, 70));
        var tline = new ColorRect { Color = new Color(1, .8f, .35f, .35f), MouseFilter = Control.MouseFilterEnum.Ignore }; ui.AddChild(tline); tline.SetAnchorsPreset(Control.LayoutPreset.TopWide); tline.OffsetTop = 70; tline.OffsetBottom = 71;
        var top = new HBoxContainer { Position = new Vector2(24, 13) }; ui.AddChild(top); top.MouseFilter = Control.MouseFilterEnum.Pass;
        string[] pages = { "정비대", "창고", "상점", "협동" };
        for (int i = 0; i < 4; i++) { int pi = i; var b = B(top, pages[i], () => { page = pi; slot = -1; stashSel = null; Refresh(); }); b.CustomMinimumSize = new Vector2(120, 44); b.AddThemeFontSizeOverride("font_size", 20); if (i == page) b.Modulate = new Color(1, .9f, .4f); }
        L(top, $"     크레딧 {S.Credits}     출격 {S.Raids} / 탈출 {S.Extracts}", 18).AutowrapMode = TextServer.AutowrapMode.Off;
        tip = new Tip(); VBoxContainer v;
        if (page == 0)
        {
            var lv = Panel(ui, 0, LeftW, 76, -20); var rv = Panel(ui, RightX, 1, 76, -100); v = rv;
            if (slot < 0)
            {
                L(lv, "조립", 24); L(lv, "부위를 고르면 갈아 끼울 부품이 나옵니다. 기체를 직접 클릭해도 됩니다.", 13, new Color(.7f, .72f, .78f));
                foreach (var (gn, ss) in SlotGroups)
                {
                    Section(lv, gn);
                    foreach (int s0 in ss) { int s = s0; string key = Db.SlotKeys[s] != "" ? $"  [{Db.SlotKeys[s]}]" : ""; var b = Row(lv, S.Equip[s], Db.SlotNames[s] + key + (S.TestSlot[s] ? "  · 시험" : ""), $"무게 {Items.Part(S.Equip[s].Item).Weight:0.#}", s == hoverSlot, () => { slot = s; preview = null; Refresh(); }); Hover(b, S.Equip[s], s, false); }
                }
            }
            else
            {
                int s = slot; var h = new HBoxContainer(); lv.AddChild(h);
                var back = B(h, "◀", () => { slot = -1; preview = null; Refresh(); }); back.CustomMinimumSize = new Vector2(40, 0);
                L(h, Db.SlotNames[s] + " 교체", 22).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                var cur = S.Equip[s]; var cost = Items.UpgradeCost(cur);
                Section(lv, "장착 중");
                Hover(Row(lv, cur, S.TestSlot[s] ? "시험 부품" : S.IsBasic(s) ? "기본 부품" : "내 부품", $"무게 {Items.Part(cur.Item).Weight:0.#}", true, () => { }), cur, s, false);
                if (!S.TestSlot[s]) B(lv, cur.Lv >= 5 ? "강화 최대" : $"강화 +{cur.Lv + 1} (성능 +10%)  {CostText(cost, Items.UpgradeCredits(cur))}", () => Upgrade(cur, S.IsBasic(s) ? s : -1), cur.Lv >= 5 || !CanPay(cost, Items.UpgradeCredits(cur)));
                // 후보: 이 자리에 맞는 기본 부품(몇 번이든) + 창고 부품(+ 시험 모드면 모든 부품)
                var cands = new List<(int basic, Stack st)>();
                foreach (var x in S.Stash) if (Items.IsPart(x.Item) && Db.Fits(Items.Part(x.Item), s)) cands.Add((-1, x));
                foreach (var d in Db.Parts) if ((d.Price == 0 || S.TestAll) && Db.Fits(d, s) && cur.Item != 100 + d.Id) cands.Add((d.Id, new Stack { Item = 100 + d.Id, Lv = d.Price == 0 ? S.BasicLv[s] : 0 }));
                Section(lv, $"갈아 끼울 부품 {cands.Count}");
                if (cands.Count == 0) L(lv, "창고에 이 부위의 부품이 없습니다. 상점에서 사거나 출격해서 적에게서 뜯어 오세요.", 13, new Color(.7f, .7f, .7f));
                foreach (var (basic, st) in cands)
                {
                    var d = Items.Part(st.Item); string tag = (basic >= 0 ? (d.Price == 0 ? "기본" : "시험") : "창고") + "  ·  " + Db.CatNames[(int)d.Cat];
                    var b = Row(lv, st, tag, $"무게 {d.Weight:0.#}", false, () => Equip(s, basic >= 0 ? null : st, basic)); Hover(b, st, s, true);
                }
                if (popupMsg != "") { L(lv, popupMsg, 14, new Color(1, .45f, .4f)); popupMsg = ""; }
            }
            L(rv, "기체 능력치", 20); L(rv, preview != null ? "올려 둔 부품으로 바꾸면: 초록 좋아짐 · 빨강 나빠짐" : "부품에 마우스를 올리면 바뀌는 값이 표시됩니다.", 12, new Color(.6f, .65f, .72f));
            bars = new StatBars { Cur = lo }; rv.AddChild(bars);
            if (slot < 0)
            {
                Section(rv, "작전 지역");
                var mg = new GridContainer { Columns = 2 }; rv.AddChild(mg);
                for (int m = 0; m < City.MapNames.Length; m++) { int mm = m; var mb = B(mg, City.MapNames[m], () => { S.MapSel = mm; Changed(); }); mb.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; if (S.MapSel == m) mb.Modulate = new Color(1, .9f, .4f); }
                L(rv, City.MapDesc[Mathf.Clamp(S.MapSel, 0, City.MapNames.Length - 1)], 12, new Color(.75f, .78f, .85f));
                Section(rv, "출격 준비");
                var hs = new HBoxContainer(); rv.AddChild(hs); L(hs, "안전 소켓(죽어도 남는 부위) ", 13).AutowrapMode = TextServer.AutowrapMode.Off;
                var so = new OptionButton(); hs.AddChild(so); foreach (var n in Db.SlotNames) so.AddItem(n); so.Selected = S.SafeSlot; so.ItemSelected += k => { S.SafeSlot = (int)k; Changed(); };
                var hkit = new HBoxContainer(); rv.AddChild(hkit); L(hkit, $"추가 수리 키트 (창고 {S.StashGrid.Count(Items.Kit)}) ", 13).AutowrapMode = TextServer.AutowrapMode.Off;
                for (int k = 0; k <= 3; k++) { int kk = k; var kb = B(hkit, $" {k} ", () => { S.KitCarry = kk; Changed(); }); if (S.KitCarry == k) kb.Modulate = new Color(1, .9f, .4f); }
                int insCost = S.InsCost();
                B(rv, S.Insured ? $"출격 보험 켜짐 ({insCost} 크레딧)" : $"출격 보험 꺼짐: 켜면 {insCost} 크레딧, 죽어도 부품 회수", () => { S.Insured = !S.Insured; Changed(); }, !S.Insured && S.Credits < insCost);
                if (Main.I.LastResult != "") { Section(rv, "지난 출격"); L(rv, Main.I.LastResult, 12, new Color(.75f, .75f, .75f)); }
            }
        }
        else
        {
        v = Panel(ui, .3f, 1, 76, -100);
        if (page == 1)
        {
            L(v, "창고", 26); L(v, "탈출해서 가져온 전리품이 쌓입니다. 칸을 고르면 팔거나 강화할 수 있습니다. 수리 키트는 출격 때 3개까지 자동으로 챙깁니다.", 14, new Color(.8f, .8f, .8f));
            var grid = new GridView { Src = () => S.StashGrid, Cell = 50, Title = "", Tip = tip, Selected = stashSel, Changed = () => { S.Write(); }, Clicked = (st, b) => { stashSel = b == MouseButton.Left ? st : stashSel; Refresh(); } }; v.AddChild(grid);
            L(v, "끌어서 옮기기, 끄는 중 R: 돌리기, 같은 재료 위에 놓으면 쌓입니다.", 13, new Color(.7f, .7f, .7f));
            var h = new HBoxContainer(); v.AddChild(h);
            var st = stashSel != null && S.Stash.Contains(stashSel) ? stashSel : null;
            if (st != null)
            {
                L(h, $"{Items.Name(st)} x{st.N}   ", 17, Items.RarCol[Items.Rar(st.Item)]).AutowrapMode = TextServer.AutowrapMode.Off;
                B(h, $"1개 판매 +{Items.Val(st)}", () => { S.Credits += Items.Val(st); st.N--; if (st.N <= 0) { S.Stash.Remove(st); stashSel = null; } Changed(); });
                if (st.N > 1) B(h, $"전부 판매 +{Items.Val(st) * st.N}", () => { S.Credits += Items.Val(st) * st.N; S.Stash.Remove(st); stashSel = null; Changed(); });
                if (Items.IsPart(st.Item)) { var cost = Items.UpgradeCost(st); B(h, st.Lv >= 5 ? "강화 최대" : $"강화 +{st.Lv + 1}  ({CostText(cost, Items.UpgradeCredits(st))})", () => Upgrade(st), st.Lv >= 5 || !CanPay(cost, Items.UpgradeCredits(st))); }
            }
            bool Junk(Stack x) => x.Item == Items.Wire || x.Item == Items.Rubber || x.Item == Items.Drive || x.Item == Items.Gold;
            int junk = S.Stash.Where(Junk).Sum(x => Items.Val(x) * x.N);
            B(v, $"판매 전용 전리품 모두 팔기 +{junk}", () => { foreach (var x in S.Stash.Where(Junk).ToList()) { S.Credits += Items.Val(x) * x.N; S.Stash.Remove(x); } stashSel = null; Changed(); }, junk == 0);
        }
        else if (page == 2)
        {
            L(v, "상점", 26);
            var hk = new HBoxContainer(); v.AddChild(hk); L(hk, "수리 키트: 출격 중 T로 AP 50% 회복").SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            B(hk, "구매 150", () => { if (S.StashGrid.Add(new Stack { Item = Items.Kit }) == 0) S.Credits -= 150; else popupMsg = "창고에 자리가 없습니다"; Changed(); }, S.Credits < 150);
            L(v, "부품은 적에게서 뜯은 재료를 납품해야 판매가 열립니다. 어디서 무엇을 잡아야 하는지가 다음 출격의 목표가 됩니다.", 14, new Color(.8f, .8f, .8f));
            if (popupMsg != "") { L(v, popupMsg, 14, new Color(1, .45f, .4f)); popupMsg = ""; }
            var sg = new GridContainer { Columns = 3 }; v.AddChild(sg);
            foreach (var d in Db.Parts.Where(p => p.Price > 0))
            {
                bool open = S.Unlocked.Contains(d.Id) || !Db.Unlock.ContainsKey(d.Id); var st = new Stack { Item = 100 + d.Id };
                var col = new VBoxContainer(); sg.AddChild(col);
                var card = Card(col, st, (int)d.Slot, Db.CatNames[(int)d.Cat] + $"  {Items.Size(st.Item).w}x{Items.Size(st.Item).h}", false, () => { }); Hover(card, st, (int)d.Slot, true);
                if (!open) { card.Modulate = new Color(.45f, .45f, .5f); var lk = new Label { Text = "잠김", Position = new Vector2(120, 6), MouseFilter = Control.MouseFilterEnum.Ignore }; lk.AddThemeColorOverride("font_color", new Color(1, .5f, .4f)); card.AddChild(lk); }
                if (open) B(col, $"구매 {d.Price}", () => { if (S.StashGrid.Add(new Stack { Item = 100 + d.Id }) == 0) S.Credits -= d.Price; else popupMsg = "창고에 자리가 없습니다"; Changed(); }, S.Credits < d.Price);
                else { var (it, n) = Db.Unlock[d.Id]; int have = S.StashGrid.Count(it); B(col, $"납품 {Items.Name(new Stack { Item = it })} {have}/{n}", () => { S.StashGrid.Take(it, n); S.Unlocked.Add(d.Id); Changed(); }, have < n); }
            }
        }
        else
        {
            L(v, "협동", 26);
            var hn = new HBoxContainer(); v.AddChild(hn); L(hn, "이름 ").AutowrapMode = TextServer.AutowrapMode.Off;
            var ne = new LineEdit { Text = S.Name, CustomMinimumSize = new Vector2(200, 0) }; hn.AddChild(ne);
            ne.TextChanged += s => { S.Name = s; if (!net.Online) net.Players[1] = s; }; ne.FocusExited += () => S.Write();
            B(v, "방 만들기 (내가 호스트)", () => { net.Host(); Refresh(); }, net.Online);
            var hj = new HBoxContainer(); v.AddChild(hj);
            var ie = new LineEdit { Text = ip, CustomMinimumSize = new Vector2(200, 0), PlaceholderText = "호스트 IP" }; hj.AddChild(ie); ie.TextChanged += s => ip = s;
            B(hj, "참가", () => { net.Join(ip); Refresh(); }, net.Online);
            B(v, "연결 끊기", () => net.GoOffline(), !net.Online);
            L(v, "상태: " + net.Status); L(v, "참가자: " + string.Join(", ", net.Players.Values));
            L(v, $"최대 4명. 호스트는 UDP 포트 {T.Port}을 열어야 합니다(같은 공유기면 내부 IP, 아니면 포트포워딩이나 가상 랜).", 14);
        }
        }
        // 출격
        bool over = lo.Overweight;
        var go = new Button { Text = over ? $"과적: 부품 무게 {lo.Weight:0} > 적재 {lo.Load:0}. 다리를 바꾸거나 가벼운 부품으로" : net.IsHost ? (net.Online ? $"출격 ({net.Players.Count}명) · {City.MapNames[S.MapSel]}" : $"출격 (솔로) · {City.MapNames[S.MapSel]}") : "호스트의 출격을 기다리는 중...", Disabled = !net.IsHost || over };
        go.AnchorLeft = RightX; go.AnchorRight = 1; go.AnchorTop = 1; go.AnchorBottom = 1; go.OffsetLeft = 0; go.OffsetRight = -20; go.OffsetTop = -88; go.OffsetBottom = -20; go.AddThemeFontSizeOverride("font_size", 26);
        go.AddThemeFontSizeOverride("font_size", over ? 16 : 26); go.Pressed += () => net.HostStartRaid(); ui.AddChild(go);
        ui.AddChild(tip); tip.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    }
}

// 부품 3D 그림 칸: 그림이 준비되면 채운다
public partial class IconRect : TextureRect
{
    public int Part;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; StretchMode = StretchModeEnum.KeepAspectCentered; ExpandMode = ExpandModeEnum.IgnoreSize; }
    public override void _Process(double d) { if (Texture == null) Texture = IconCache.Get(Part); }
}
