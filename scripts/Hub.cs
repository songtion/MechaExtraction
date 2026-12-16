using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// 스탯 비교 막대: 지금 장착과 미리 보는 부품의 차이를 초록/빨강으로 보여 준다
public partial class StatBars : Control
{
    public Loadout Cur;
    public bool Details;
    Loadout preview;
    public Loadout Pre { get => preview; set { preview = value; QueueRedraw(); } }
    static readonly int[] Summary = { 0, 5, 6, 9 };
    public static (string n, float a, float b, float max, bool lowGood)[] Rows(Loadout a, Loadout b)
    {
        var l = new List<(string n, float a, float b, float max, bool lowGood)>
        {
            ("최대 AP", a.MaxAp, b.MaxAp, 6500, false), ("재생 실드", a.ShieldMax, b.ShieldMax, 800, false), ("자세 안정", a.Stability, b.Stability, 2700, false),
            ("이동 속도", a.SpeedMult(0) * 100, b.SpeedMult(0) * 100, 130, false), ("회피 횟수", a.QbCount, b.QbCount, 20, false),
            ("EN 용량", a.EnMax, b.EnMax, 2600, false), ("초당 EN 회복", a.EnRegen, b.EnRegen, 800, false),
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
    public override void _Draw()
    {
        if (Cur == null) return;
        var p = Pre ?? Cur;
        var rows = Rows(Cur, p);
        float w = Size.X;
        bool detailed = Details || rows.Length > 10;
        if (!detailed && Pre != null)
            for (int i = 0; i < rows.Length; i++)
                if (!Summary.Contains(i) && Mathf.Abs(rows[i].b - rows[i].a) > .01f) detailed = true;
        int count = detailed ? rows.Length : Summary.Length;
        // Give differences in weapon-specific stats room without hiding the load limit.
        float pitch = detailed ? Mathf.Min(31, (Size.Y - 42) / count) : 65;
        for (int i = 0; i <= count; i++)
        {
            bool weight = i == count;
            var (name, a, b, max, lowGood) = weight
                ? ("기체 중량", Cur.Weight, p.Weight, Mathf.Max(p.Load, Mathf.Max(p.Weight, Cur.Weight)), true)
                : rows[detailed ? i : Summary[i]];
            bool changed = Mathf.Abs(b - a) > .01f;
            Color col = weight && b > p.Load ? Wing.Red : !changed ? Wing.Text :
                (b < a) == lowGood ? Wing.Mint : Wing.Red;
            string value = changed ? $"{a:N0}  →  {b:N0}" : $"{b:N0}";
            if (weight) value += $" / {p.Load:N0}";
            float y = i * pitch;
            bool small = detailed && !weight;
            float x = small ? 154 : 0;
            float width = small ? w - x - 115 : w;
            int font = small ? (pitch < 24 ? 14 : 15) : 18;
            Wing.Label(this, name, 0, y + 19, font, Wing.Dim);
            Wing.Label(this, value, 0, y + 19, small ? font : 20, col, w, Wing.End);
            float top = y + (small ? 10 : 34);
            float fa = Mathf.Clamp(a / max, 0, 1), fb = Mathf.Clamp(b / max, 0, 1);
            Wing.Meter(this, x, top, width, 5, fb, weight && b > p.Load ? Wing.Red : Wing.Mint);
            if (changed)
                DrawRect(new Rect2(x + width * Mathf.Min(fa,fb), top, width * Mathf.Abs(fb-fa), 5),
                    b > a && !lowGood ? Colors.White : col with { A = .7f });
            if (weight && max > p.Load)
                DrawRect(new Rect2(width * p.Load/max-1,top-4,2,13), Wing.Text);
        }
    }
}

// 장착한 3D 기체와 연결되는 정비대 및 출격 허브
public partial class Hub : Node
{
    Node3D stage, modelRoot, model; Camera3D cam; Control ui; int page, slot = -1, hoverSlot = -1; Stack stashSel; string ip = "127.0.0.1";
    Stack preview; string shownKey = ""; BayCamera view; StatBars bars; Tip tip;
    float hoverTime;
    Vector2 dragStart;
    bool dragging, dragged;
    Stack shown;
    Label comparison;
    int group;
    bool details;
    static readonly (string name, int[] slots)[] SlotGroups = { ("프레임", new[] { 0, 1, 2, 3 }), ("무기", new[] { 5, 6, 7, 8 }), ("내장", new[] { 4, 9, 10 }), ("확장", new[] { 11 }) };

    public override void _Ready()
    {
        stage = new Node3D(); AddChild(stage);
        var backdrop = ServiceBay.Build(stage, out rim, out strip);
        cam = new Camera3D { Near = .045f }; stage.AddChild(cam);
        modelRoot = new Node3D { Position = new Vector3(0, .13f, 0) }; stage.AddChild(modelRoot);
        view = new BayCamera(cam, modelRoot, backdrop);
        pose.ChangePilot(Main.S.PilotStyle);
        cam.MakeCurrent();
        var layer = new CanvasLayer(); AddChild(layer);
        ui = new WingCanvas { Name = "WingLink", MouseFilter = Control.MouseFilterEnum.Ignore, Paint = PaintHub };
        layer.AddChild(ui);
        Wing.Center(ui);
        Frame(BayAction.Enter);
    }

    // Use the posed, visible geometry. Empty space between a limb and the
    // torso shouldn't select either part, even after a manual orbit.
    readonly List<(MeshInstance3D node, Aabb bounds, int slot, bool mirror)> pickMeshes = new();
    void IndexParts(Node parent, int index = -1, bool mirror = false)
    {
        string name = parent.Name;
        if (name.StartsWith("Slot") && int.TryParse(name.AsSpan(4), out int socket)) index = socket;
        else if (name == "Head") index = 0;
        else if (name == "Body") index = 1;
        // Both arms share one inventory slot, as do both legs. Retain the
        // selected side even after rotating the preview through 180 degrees.
        if (name is "ArmL" or "LegR") mirror = true;
        if (parent is MeshInstance3D mesh && index >= 0 && mesh.Visible)
            pickMeshes.Add((mesh,mesh.GetAabb(),index,mirror && index is 2 or 3));
        foreach (var child in parent.GetChildren()) IndexParts(child,index,mirror);
    }
    static readonly Rect2 InspectionArea = new(0,80,BayCamera.StageWidth,729);
    static bool OnStage(Vector2 point) => point.X < InspectionArea.End.X
        && point.Y >= InspectionArea.Position.Y && point.Y < InspectionArea.End.Y;
    (int slot, bool mirror, bool rear) PickPart(Vector2 point)
    {
        var from = cam.ProjectRayOrigin(point);
        var direction = view.Ray(point);
        var closest = (-1, false, false);
        float distance = 12;
        foreach (var (mesh, bounds, index, mirror) in pickMeshes)
        {
            var world = mesh.GlobalTransform;
            var inverse = world.AffineInverse();
            Vector3 a = inverse*from, b = inverse*(from+direction*distance);
            if (!bounds.IntersectsSegment(a,b) || !mesh.IsVisibleInTree()) continue;
            var triangles = mesh.Mesh.GenerateTriangleMesh();
            if (triangles == null) continue;
            using var hit = triangles.IntersectSegment(a,b);
            if (hit.Count == 0) continue;
            distance = from.DistanceTo(world*hit["position"].AsVector3());
            var local = model.ToLocal(world * hit["position"].AsVector3());
            bool rearHit = index is 1 or 3 && local.Y is > .67f and < .94f && local.Z > .04f;
            closest = rearHit ? (3,false,true) : (index,mirror,false);
        }
        return closest;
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
        var lo = Lo(over); string key = PorcelainPilot.Current + ":" + string.Join(",", lo.D.Select(d => d.Id)); if (key == shownKey && !pop) return; shownKey = key;
        model?.QueueFree(); model = MechModel.Build(modelRoot, lo);
        BayPose.AddJoints(model,lo);
        AfterRain.FinishModel(model, lo, true);
        pose.Bind(model, lo);
        pickMeshes.Clear();
        IndexParts(model);
        if (slot >= 0) view.Preview(lo.D[slot]);
        if (pop && slot >= 0) Accent(BayAction.Equip);
    }

    readonly BayPose pose = new();
    OmniLight3D rim;
    StandardMaterial3D strip;
    bool mirrored, rearGuard;
    bool fromBack;
    BayCue Cue(BayAction action) => new(action, Main.S.PilotStyle, group, slot, mirrored, rearGuard, fromBack);
    void Frame(BayAction action = BayAction.Repeat, bool front = false)
    {
        if (slot < 0) mirrored = rearGuard = false;
        var beat = Cue(action);
        float seconds = view.Frame(beat, front, slot < 0 ? null : Lo().D[slot]);
        pose.Select(beat, seconds, view.Direction);
    }
    void Accent(BayAction action)
    {
        var beat = Cue(action);
        view.Accent(beat);
        pose.Accent(beat);
    }

    public override void _Process(double d)
    {
        if (cam == null) return;
        if (noticeTime > 0 && (noticeTime -= (float)d) <= 0) { popupMsg = ""; ui.QueueRedraw(); }
        if (hoverTime > 0) hoverTime -= (float)d;
        if (page == 1 || page == 2) ui.QueueRedraw();
        if (page == 0) ui.QueueRedraw();
        if (dragging && !GetWindow().HasFocus()) dragging = false;
        if (page == 0 && (shown != preview || shownKey.Length == 0))
        {
            ShowModel(preview);
            shown = preview;
        }
        if ((page == 0 || page == 3) && model is MechRig)
        {
            pose.Attend(!In.Bot && page == 0 && !dragging ? ui.GetLocalMousePosition()-InspectionArea.GetCenter() : Vector2.Zero);
            pose.Apply((float)d);
            rim.LightColor = pose.RimColor;
            rim.LightEnergy = pose.RimEnergy;
            strip.AlbedoColor = (pose.RimColor*(.34f*pose.RimEnergy)) with { A = 1 };
            view.Update((float)d,pose.Track,page == 0);
            if (page == 0 && hoverTime > 0 && !dragging && !view.Moving)
                hoverSlot = OnStage(ui.GetLocalMousePosition()) ? PickPart(GetViewport().GetMousePosition()).slot : -1;
        }
    }
    public override void _Input(InputEvent e)
    {
        // Finish a drag even if the pointer crossed a UI panel.
        if (!dragging) return;
        if (e is InputEventMouseMotion motion)
        {
            if (!dragged) dragged = motion.Position.DistanceTo(dragStart) > 4 || motion.Relative.Length() > 4;
            if (dragged) view.Orbit(motion.Relative);
            GetViewport().SetInputAsHandled();
        }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false })
        {
            dragging = false;
            if (!dragged) Overview();
            GetViewport().SetInputAsHandled();
        }
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Escape)
            {
                if (page != 0) Navigate(0);
                else if (slot >= 0) SelectSlot(-1);
                else Overview();
                return;
            }
            if (page == 0 && key.Keycode is Key.Q or Key.E) StepView(key.Keycode == Key.Q ? -1 : 1);
        }
        if (page != 0) return;
        if (e is InputEventMouseMotion mm && mm.Relative.LengthSquared() > 0) hoverTime = 1.6f;
        if (e is not InputEventMouseButton { Pressed: true } mb) return;
        if (!OnStage(ui.GetGlobalTransformWithCanvas().AffineInverse()*mb.Position)) return;
        switch (mb.ButtonIndex)
        {
            case MouseButton.Left:
                var picked = PickPart(mb.Position);
                if (picked.slot >= 0) SelectSlot(picked.slot, picked.mirror, picked.rear);
                break;
            case MouseButton.Right:
                dragStart = mb.Position;
                dragging = true; dragged = false;
                break;
            case MouseButton.WheelUp:
            case MouseButton.WheelDown:
                view.Zoom(mb.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
                break;
        }
    }

    static Label L(Node p, string t, int size = 16, Color? c = null)
    {
        var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeFontSizeOverride("font_size", size);
        if (size >= 18) l.AddThemeFontOverride("font", Wing.Strong);
        if (c.HasValue) l.AddThemeColorOverride("font_color", c.Value);
        p.AddChild(l);
        return l;
    }
    static Label Line(Control parent, string text, float x, float y, int size, Color color,
        bool right = false, float inset = 10)
    {
        var label = L(parent, text, size, color);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.ClipText = true;
        label.MouseFilter = Control.MouseFilterEnum.Ignore;
        label.HorizontalAlignment = right ? Wing.End : HorizontalAlignment.Left;
        label.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        label.OffsetLeft = x; label.OffsetRight = -inset;
        label.OffsetTop = y; label.OffsetBottom = y + size + 8;
        return label;
    }
    static Button Row(Node parent, Stack st, string tag, string right, bool selected, Action click)
    {
        var b = Wing.Action(parent, "", click);
        b.CustomMinimumSize = new(0, 87);
        b.TooltipText = Items.Desc(st.Item);
        Wing.ListStyle(b, selected);
        b.AddChild(new IconRect { Item = st.Item, Size = new(73,73), Position = new(10,7) });
        Line(b, Items.Name(st), 99, 13, 19, selected ? Wing.Mint : Wing.Text);
        Line(b, tag, 99, 46, 15, Wing.Dim);
        Line(b, right, 98, 46, 15, Wing.Dim, true, 16);
        return b;
    }
    void Overview(bool front = false)
    {
        group = 0; slot = -1;
        fromBack = false;
        Frame(BayAction.Return,front);
        Refresh();
    }
    void SelectGroup(int index)
    {
        bool replay = group == index && slot < 0;
        if (!replay) fromBack = group == 2 || rearGuard;
        group = index;
        slot = -1;
        Frame(replay ? BayAction.Repeat : BayAction.Tab);
        Refresh();
    }
    void SelectSlot(int index, bool mirror = false, bool rear = false)
    {
        bool replay = slot == index && mirrored == mirror && rearGuard == rear;
        slot = index;
        mirrored = mirror;
        rearGuard = rear;
        if (index >= 0)
        {
            int next = Array.FindIndex(SlotGroups, g => Array.IndexOf(g.slots, index) >= 0);
            if (group != next) fromBack = group == 2;
            group = next;
        }
        Frame(index < 0 ? BayAction.Return : replay ? BayAction.Repeat : BayAction.Inspect);
        Refresh();
    }
    void StepView(int step)
    {
        if (slot < 0) SelectGroup(Mathf.PosMod(group + step, SlotGroups.Length));
        else
        {
            int[] sequence = { 0, 1, 2, 3, 5, 6, 7, 8, 4, 9, 10, 11 };
            SelectSlot(sequence[Mathf.PosMod(Array.IndexOf(sequence,slot)+step,sequence.Length)]);
        }
    }

    static Button B(Node p, string t, Action a, bool disabled = false)
    {
        var b = Wing.Action(p, t, a);
        b.Disabled = disabled;
        return b;
    }
    void Changed() { Main.S.Write(); Refresh(); }
    string CostText(List<(int item, int n)> cost, int credits = 0) => (credits > 0 ? $"{credits} 크레딧, " : "") + string.Join(", ", cost.Select(c => $"{Items.Name(new Stack { Item = c.item })} {Main.S.StashGrid.Count(c.item)}/{c.n}"));
    bool CanPay(List<(int item, int n)> cost, int credits = 0) => Main.S.Credits >= credits && cost.All(c => Main.S.StashGrid.Count(c.item) >= c.n);
    void Upgrade(Stack p, int basicSlot = -1) { Main.S.Credits -= Items.UpgradeCredits(p); var sg = Main.S.StashGrid; foreach (var c in Items.UpgradeCost(p)) sg.Take(c.item, c.n); p.Lv++; if (basicSlot >= 0) Main.S.BasicLv[basicSlot] = p.Lv; shownKey = ""; Changed(); if (page == 0) Accent(BayAction.Equip); }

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
    float noticeTime;

    static Control Section(Node p, string t)
    {
        var h = new HBoxContainer(); p.AddChild(h); var l = L(h, t, 16, Wing.Mint); l.AutowrapMode = TextServer.AutowrapMode.Off;
        var line = new ColorRect { Color = Wing.Rule, CustomMinimumSize = new Vector2(0, 1), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; h.AddChild(line); return h;
    }
    static VBoxContainer Panel(Control ui, float l, float r, int top, int bottom)
    {
        var panel = new PanelContainer(); ui.AddChild(panel);
        panel.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        panel.AnchorLeft = l; panel.AnchorRight = r; panel.AnchorTop = 0; panel.AnchorBottom = 1; panel.OffsetLeft = l == 0 ? 20 : 0; panel.OffsetRight = r == 1 ? -20 : 0; panel.OffsetTop = top; panel.OffsetBottom = bottom;
        var margin = new MarginContainer(); foreach (var s in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) margin.AddThemeConstantOverride(s, 12); panel.AddChild(margin);
        var sc = new ScrollContainer { FollowFocus = true }; margin.AddChild(sc); sc.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", 6); sc.AddChild(v); return v;
    }
    // The preview swaps the live rig. Descriptions stay in the status column,
    // clear of the model and of the other selectable slots.
    void Preview(Stack st, bool compare)
    {
        preview = compare ? st : null;
        if (bars != null) bars.Pre = compare ? Lo(st) : null;
        if (comparison != null)
            comparison.Text = st == null ? Description() : Items.Name(st) + "\n" + Items.Desc(st.Item);
    }
    string Description() => slot < 0 ? Main.I.LastResult : Items.Desc(Main.S.Equip[slot].Item);
    void Hover(Button b, Stack st, bool compare)
    {
        b.MouseEntered += () => Preview(st, compare);
        b.MouseExited += () => Preview(null, false);
        b.FocusEntered += () => Preview(st, compare);
        b.FocusExited += () => Preview(null, false);
    }
    public void BotPop()
    {
        var st = Main.S.Stash.FirstOrDefault(x => x != null && Items.IsPart(x.Item) && slot >= 0 && Db.Fits(Items.Part(x.Item),slot));
        if (st != null) Preview(st,true);
    }
    public void BotSet(int pg, int sl)
    {
        if (pg == 0 && sl >= 0) { page = 0; SelectSlot(sl); }
        else Navigate(pg);
    }
    int filter, shopCategory;
    Stack offer = new() { Item = Items.Kit };
    readonly string[] pages = { "정비대", "창고", "상점", "협동", "출격" };
    readonly string[] filters = { "전체", "재료", "귀중품", "소모품", "프레임", "손 장비", "어깨 장비", "내장 · 확장" };
    void Navigate(int next)
    {
        page = next; slot = -1; group = 0; stashSel = null;
        fromBack = false;
        if (page == 0 || page == 3) Frame(BayAction.Return, page == 3);
        filter = shopCategory = shopY = 0; preview = null;
        Refresh();
    }
    void PaintHub(WingCanvas c)
    {
        var shade = new Color("0a1018");
        var clear = shade with { A = 0 };
        if (page == 0)
        {
            // Keep a continuous stage for the pilot, including the near arm.
            var margin = (GetViewport().GetVisibleRect().Size-c.Size)*.5f;
            const float edge = PartsX-16;
            float height = c.Size.Y+2*margin.Y;
            var panel = new Color("0a1119f7");
            Wing.Fade(c, new(edge-130,-margin.Y,130,height), clear, panel);
            c.DrawRect(new Rect2(edge,-margin.Y,c.Size.X-edge+margin.X,height),panel);
            Wing.Fade(c, new(edge,-margin.Y,470,height), new Color("1b333a5c"), clear);
            c.DrawLine(new(1140,148),new(1140,776),Wing.Rule);
            float width = c.Size.X+2*margin.X;
            Wing.Fade(c, new(-margin.X,0,width,162), shade, clear, true);
            Wing.Fade(c, new(-margin.X,725,width,175), clear, shade, true);
            Wing.Fade(c, new(-margin.X,0,width,93), shade, clear, true);
            Wing.Fade(c, new(-margin.X,793,width,107), clear, shade, true);
            if (margin.Y > 0)
            {
                c.DrawRect(new Rect2(-margin.X,-margin.Y,width,margin.Y),shade);
                c.DrawRect(new Rect2(-margin.X,900,width,margin.Y),shade);
            }
        }
        else if (page == 3)
        {
            Wing.Fade(c, new(0,0,581,900), shade, clear);
            Wing.Fade(c, new(1019,0,581,900), clear, shade);
            Wing.Fade(c, new(0,0,1600,146), shade, clear, true);
            Wing.Fade(c, new(0,735,1600,165), clear, shade, true);
        }
        else
        {
            c.DrawRect(new Rect2(0,0,1600,900), new Color("0d161de1"));
            Wing.Fade(c, new(0,0,550,900), new Color("0f181ffc"), clear);
            Wing.Fade(c, new(1050,0,550,900), clear, new Color("10191ffc"));
            if (page is 1 or 2)
                c.DrawLine(new(1034,136),new(1034,761), Wing.Rule);
        }
        c.DrawLine(new(66,80),new(1534,80),Wing.Rule);
        c.DrawLine(new(66,809),new(1534,809),Wing.Rule);
        Wing.Mark(c, "wings", 66, 19, 42, Wing.Mint);
        Wing.Label(c, $"출격  {Main.S.Raids}      탈출  {Main.S.Extracts}", 950, 48, 15, Wing.Dim, 330, Wing.End);
        Wing.Label(c, $"{Main.S.Credits:N0}", 1290, 48, 25, Wing.Text, 205, Wing.End);
        c.DrawString(Wing.Code, new(1508,48), "CR", HorizontalAlignment.Left, -1, 15, Wing.Gold);
        if (page == 0)
        {
            PaintInspection(c);
            Wing.Heading(c, 1156, 181, 378, "기체 성능");
            Wing.Heading(c, 1156, 593, 378, "장착 모듈");
        }
        if (page == 1) Wing.Detail(c, tip.Cur ?? stashSel, 1070, 120, 454);
        if (page == 2)
        {
            Wing.Heading(c, 66, 143, 930, "보급 상점", supplyCount.ToString("00") + " 종");
            Wing.Caption(c, "SUPPLY", 190, 141);
            Wing.Detail(c, offer, 1070, 120, 454);
        }
        if (page == 4)
        {
            SectorChart.Base(c, new(758,378), .456f, Main.S.MapSel, true);
            Wing.Heading(c, 474, 665, 568, City.MapNames[Main.S.MapSel], "SECTOR    " + Main.S.MapSel.ToString("00"));
            Wing.Pair(c, 474, 721, 270, "코어", Items.Name(Main.S.Equip[1]));
            Wing.Pair(c, 474, 762, 270, "가방", $"{Lo().BagSlots} 칸");
            Wing.Pair(c, 796, 721, 246, "편성", Main.Net.Online ? $"분대   {Main.Net.Players.Count} 명" : "솔로");
            Wing.Pair(c, 796, 762, 246, "작전 시간", Wing.Clock(T.RaidSeconds));
        }
        string hint = page switch
        {
            0 => "좌클릭 선택    우클릭 전신 · 드래그 회전    휠 줌",
            1 => "드래그   이동       R   끄는 중 회전       같은 재료 위에 놓으면 합쳐집니다.",
            2 => "구매한 물품은 창고에 보관됩니다.    잠긴 부품은 재료를 납품해 해금하세요.",
            3 => "분대 최대 4명     /     호스트가 작전 지역을 결정합니다.",
            _ => "안전 소켓의 부품은 귀환에 실패해도 유지됩니다."
        };
        var messageColor = popupMsg.StartsWith("구매 완료") ? Wing.Mint : Wing.Red;
        Wing.Label(c, popupMsg.Length > 0 ? popupMsg : hint, 66, 862, 17, popupMsg.Length > 0 ? messageColor : Wing.Dim, page == 0 ? 530 : 990);
    }
    public void Refresh()
    {
        if (popupMsg.Length > 0) noticeTime = 3;
        if (ui == null) { CallDeferred(MethodName.Refresh); return; }
        var S = Main.S; var net = Main.Net; var lo = Lo();
        foreach (Node c in ui.GetChildren()) { if (c is Control co) co.Hide(); c.QueueFree(); }
        bars = null; comparison = null; preview = null; shown = null; tip = new Tip();
        hoverTime = 0; dragging = false; hoverSlot = -1;
        if (stashSel != null && !S.Stash.Contains(stashSel)) stashSel = null;
        if (page == 0 || page == 3) ShowModel(null);
        stage.Visible = page is 0 or 3;
        var top = new HBoxContainer { Position = new Vector2(140, 0) }; ui.AddChild(top);
        for (int i = 0; i < pages.Length; i++)
        {
            int index = i;
            var b = Wing.Action(top, pages[i], () => Navigate(index));
            b.CustomMinimumSize = new Vector2(127, 79);
            b.AddThemeFontSizeOverride("font_size", 20);
            Wing.Tab(b, page == i);
            if (!In.Bot && page == i) b.CallDeferred(Control.MethodName.GrabFocus);
        }
        switch (page)
        {
            case 0: Maintenance(lo); break;
            case 1: Warehouse(); break;
            case 2: Shop(); break;
            case 3: Squad(); break;
            case 4: Preflight(); break;
        }
        if (page == 0)
            ViewControls();
        else
            Wing.At(ui, new(1084,828,174,52), page == 2 ? "창고" : "정비대", () => Navigate(page == 2 ? 1 : 0));
        if (page == 4)
        {
            string caption = !net.IsHost ? "호스트 출격 대기" : lo.Overweight ? "적재 한계 초과" : "출격";
            Wing.At(ui, new(1282,828,252,52), caption, net.HostStartRaid, true, "route").Disabled = !net.IsHost || lo.Overweight;
        }
        else Wing.At(ui, new(1282,828,252,52), "출격 준비", () => Navigate(4), true, "route");
        ui.QueueRedraw();
    }
    void Maintenance(Loadout lo)
    {
        var S = Main.S;
        bool upgrade = slot >= 0 && !S.TestSlot[slot];
        var lv = Panel(ui, (PartsX-12)/1600f, (PartsX+378+12)/1600f, 299, -218);
        lv.AddThemeConstantOverride("separation", 2);
        for (int i = 0; i < SlotGroups.Length; i++)
        {
            int g = i;
            var tab = Wing.At(ui, new(PartsX+i*95,244,91,52), SlotGroups[g].name, () => SelectGroup(g));
            Wing.Tab(tab, group == g);
        }
        if (slot < 0)
        {
            foreach (int index in SlotGroups[group].slots)
            {
                Stack item = S.Equip[index];
                var row = Row(lv, item, Db.SlotNames[index],
                    S.TestSlot[index] ? "시험" : Db.SlotKeys[index], false, () => SelectSlot(index));
                Hover(row, item, false);
                if (index == S.SafeSlot)
                    row.Draw += () => Wing.Mark(row, "lock", row.Size.X-32, 17, 16, Wing.Gold);
            }
            ExtractionStatus();
        }
        else
        {
            int s = slot;
            var back = Wing.At(ui, new(PartsX+268,146,108,50), "목록 복귀", () => SelectSlot(-1));
            Wing.ListStyle(back, false);
            var cur = S.Equip[s]; var cost = Items.UpgradeCost(cur);
            string status = S.TestSlot[s] ? "시험 장착" : S.IsBasic(s) ? "기본 부품" :
                S.SafeSlot == s || S.Insured && S.Credits >= S.InsCost() ? "귀환 보호" : "실패 시 분실";
            Hover(Row(lv, cur, "장착 중  ·  "+status, $"무게 {Items.Part(cur.Item).Weight:0.#}", true, () => Frame()), cur, false);
            // 후보: 이 자리에 맞는 기본 부품(몇 번이든) + 창고 부품(+ 시험 모드면 모든 부품)
            var cands = new List<(int basic, Stack st)>();
            foreach (var x in S.Stash) if (Items.IsPart(x.Item) && Db.Fits(Items.Part(x.Item), s)) cands.Add((-1, x));
            foreach (var d in Db.Parts) if ((d.Price == 0 || S.TestAll) && Db.Fits(d, s) && cur.Item != 100 + d.Id) cands.Add((d.Id, new Stack { Item = 100 + d.Id, Lv = d.Price == 0 ? S.BasicLv[s] : 0 }));
            if (cands.Count == 0) L(lv, "창고에 이 부위의 부품이 없습니다. 상점에서 사거나 출격해서 적에게서 뜯어 오세요.", 13, new Color(.7f, .7f, .7f));
            foreach (var (basic, st) in cands)
            {
                var d = Items.Part(st.Item); string tag = (basic >= 0 ? (d.Price == 0 ? "기본" : "시험") : "창고") + "  ·  " + Db.CatNames[(int)d.Cat];
                var b = Row(lv, st, tag, $"무게 {d.Weight:0.#}", false, () => Equip(s, basic >= 0 ? null : st, basic)); Hover(b, st, true);
            }
            if (upgrade)
            {
                if (cur.Lv < 5)
                {
                    var materials = L(ui, CostText(cost, Items.UpgradeCredits(cur)), 15, Wing.Dim);
                    materials.Position = new(PartsX,678);
                    materials.Size = new(378,46);
                }
                var button = Wing.At(ui, new(PartsX,730,212,50), cur.Lv >= 5 ? "강화 최대" : $"강화 +{cur.Lv + 1}    성능 +10%",
                    () => Upgrade(cur, S.IsBasic(s) ? s : -1));
                button.Disabled = cur.Lv >= 5 || !CanPay(cost, Items.UpgradeCredits(cur));
            }
            bool safe = S.SafeSlot == s;
            var protect = Wing.At(ui, new(PartsX+222,730,156,50), safe ? "안전 소켓" : "보호 지정", () =>
            {
                if (S.SafeSlot == s) return;
                S.SafeSlot = s;
                Accent(BayAction.Protect);
                Changed();
            }, false, "lock");
            protect.TooltipText = safe ? "귀환에 실패해도 이 부위는 보존됩니다." : $"안전 소켓을 {Db.SlotNames[S.SafeSlot]}에서 {Db.SlotNames[s]} 부위로 옮깁니다.";
            if (safe)
            {
                protect.AddThemeColorOverride("font_color", Wing.Gold);
                protect.AddThemeColorOverride("icon_normal_color", Wing.Gold);
            }
        }
        var toggle = Wing.At(ui, new(1435,146,99,44), details ? "요약" : "상세", null);
        toggle.Pressed += () =>
        {
            details = !details;
            Accent(BayAction.Details);
            bars.Details = details;
            bars.QueueRedraw();
            toggle.Text = details ? "요약" : "상세";
        };
        Wing.Tab(toggle, false);
        bars = new StatBars { Cur = lo, Details = details, Position = new(1156,224), Size = new(378,327) };
        ui.AddChild(bars);
        int column = 0;
        foreach (int s in new[] { 5, 6, 7, 8, 11 })
        {
            var button = Wing.At(ui, new(1156 + column++ * 77,630,70,92), "", () => SelectSlot(s));
            Wing.ListStyle(button, slot == s, true);
            button.TooltipText = Db.SlotNames[s] + "   " + Items.Name(S.Equip[s]);
            button.AddChild(new IconRect { Item = S.Equip[s].Item, Position = new(6,6), Size = new(58,58) });
            var key = Line(button, s == 5 ? "LMB" : Db.SlotKeys[s], 0, 64, 13, Wing.Text, inset: 0);
            key.HorizontalAlignment = Wing.Mid;
        }
        comparison = L(ui, Description(), 15, Wing.Dim);
        comparison.Position = new(1156,734);
        comparison.Size = new(378,67);
        comparison.MaxLinesVisible = 3;
        RevealRows(lv);
    }
}

// 부품 3D 그림 칸: 그림이 준비되면 채운다
public partial class IconRect : TextureRect
{
    public int Item;
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        StretchMode = StretchModeEnum.KeepAspectCentered;
        ExpandMode = ExpandModeEnum.IgnoreSize;
    }
    public override void _Process(double d)
    {
        if (!IsVisibleInTree()) return;
        Texture = Wing.Art(Item);
        if (Texture != null) SetProcess(false);
    }
}
