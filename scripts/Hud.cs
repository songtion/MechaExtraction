using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// 부품 3D 그림: 부품마다 한 번만 따로 찍어 두고 상점·창고·가방이 같이 쓴다
public partial class IconCache : Node
{
    readonly record struct Icon(int Part, int Pilot);
    static IconCache inst;
    static readonly Dictionary<Icon, Texture2D> tex = new();
    static readonly Queue<Icon> queue = new();
    static readonly HashSet<Icon> queued = new();
    SubViewport vp; Icon cur; int wait;
    public static Texture2D Get(int partId)
    {
        var key = new Icon(partId, (int)Db.Parts[partId].Slot is >= 1 and <= 4 ? PorcelainPilot.Current : 0);
        if (tex.TryGetValue(key, out var t)) return t;
        if (inst == null || !IsInstanceValid(inst)) { inst = new IconCache { Name = "IconCache" }; Main.I.AddChild(inst); }
        if (queued.Add(key)) queue.Enqueue(key);
        return null;
    }
    public override void _Process(double d)
    {
        if (vp != null)
        {
            if (--wait > 0) return;
            var img = DisplayServer.GetName() == "headless" ? null : vp.GetTexture().GetImage(); if (img != null) tex[cur] = ImageTexture.CreateFromImage(img);
            vp.QueueFree(); vp = null;
        }
        if (queue.Count == 0) return;
        cur = queue.Dequeue(); wait = 3; vp = Render(cur, 224); AddChild(vp);
    }
    // 부품 하나만 보이게 기체를 만들고, 보이는 메시의 범위에 카메라를 맞춘다
    static SubViewport Render(Icon icon, int px)
    {
        int partId = icon.Part;
        var d = Db.Parts[partId]; int s = (int)d.Slot;
        var vp = new SubViewport { Size = new Vector2I(px, px), OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0, 0, 0, 0), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.75f, .77f, .85f), AmbientLightEnergy = 1 };
        vp.AddChild(new WorldEnvironment { Environment = env });
        var sun = new DirectionalLight3D { LightEnergy = .95f }; vp.AddChild(sun); sun.RotationDegrees = new Vector3(-40, 150, 0);
        var root = new Node3D(); vp.AddChild(root);
        var defs = Enumerable.Range(0, Db.NS).ToArray();
        defs[s] = partId;
        var loadout = Loadout.From(defs);
        var m = MechModel.Build(root, loadout);
        AfterRain.FinishModel(m, loadout, true, icon.Pilot);
        if (d.Cat == Cat.Hand) { var arm = (Node3D)m.FindChild("ArmR", true, false); arm.Rotation = new Vector3(1.57f, 0, -.06f); arm.GetNode<Node3D>("E").Rotation = Vector3.Zero; }   // 손 무기는 앞으로 뻗어 옆에서 보이게
        foreach (var g in MechModel.Groups(m)) g.Visible = g.Name == "Slot" + s;
        var cam = new Camera3D { Fov = 30 }; vp.AddChild(cam);
        Callable.From(() =>
        {   // 트리에 들어간 뒤 보이는 메시의 범위를 잰다
            Vector3 mn = new(99, 99, 99), mx = new(-99, -99, -99); bool any = false;
            foreach (var n in m.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n; if (!mi.IsVisibleInTree()) continue; var a = mi.GlobalTransform * mi.GetAabb();
                mn = mn.Min(a.Position); mx = mx.Max(a.End); any = true;
            }
            if (!any) { mn = new Vector3(-.3f, .8f, -.3f); mx = new Vector3(.3f, 1.4f, .3f); }
            var cen = (mn + mx) / 2; float ext = Mathf.Max(.08f, (mx - mn).Length() / 2);
            var dir = (d.Cat switch {
                Cat.Hand => new Vector3(1,.34f,-.27f),
                Cat.Fcs => new Vector3(-.87f,.27f,-.72f),
                Cat.Gen or Cat.Booster => new Vector3(.54f,.41f,1),
                Cat.Arms => new Vector3(1,.28f,-1),
                _ => new Vector3(.52f,.36f,-1)
            }).Normalized();
            cam.Position = cen + dir * ext / Mathf.Tan(Mathf.DegToRad(15)) * 1.02f;
            cam.LookAtFromPosition(cam.Position, cen, Vector3.Up);
            if (d.Cat == Cat.Hand) cam.RotateObjectLocal(Vector3.Back,Mathf.DegToRad(-31));
            cam.Current = true;
        }).CallDeferred();
        return vp;
    }
}

// Shared inventory renderer. A short rarity stripe leaves the silhouette unobscured.
public static class ItemDraw
{
    public static void Draw(CanvasItem c, Rect2 r, Stack st, Font font)
    {
        var rc = Items.RarCol[Items.Rar(st.Item)];
        Wing.Fade(c, r, rc with { A = .15f }, new Color("aeced406"), true);
        Wing.Image(c, Wing.Art(st.Item), r.Grow(-3), null, st.Rot);
        c.DrawRect(new Rect2(r.Position.X, r.End.Y - 3, r.Size.X * .44f, 3), rc);
        if (st.N < 2 && st.Lv == 0) return;
        var count = st.N > 1 ? $"×{st.N}" : $"+{st.Lv}";
        c.DrawRect(new Rect2(r.End.X - 31, r.End.Y - 20, 31, 19), new Color("071117db"));
        c.DrawString(font, new Vector2(r.End.X - 31, r.End.Y - 5), count, Wing.Mid, 31, 14, Wing.Text);
    }
}

// 칸 목록(상자·잔해): 한 칸씩 클릭해서 담는다
public partial class InvGrid : Control
{
    public Func<Stack[]> Src; public int Cols = 4, Selected = -1, Hover = -1; public float Cell = 66; public string Title = "";
    public Func<int, bool> Unrevealed; public Action<int, MouseButton> Clicked; public Tip Tip; Font font;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Stop; font = Wing.Font; MouseExited += () => { Hover = -1; if (Tip != null) Tip.Cur = null; }; }
    public Vector2 Need() { int n = Src?.Invoke()?.Length ?? 0; return new Vector2(Cols * Cell, 30 + Mathf.CeilToInt(n / (float)Cols) * Cell); }
    public override void _Process(double d) { if (!IsVisibleInTree()) return; CustomMinimumSize = Need(); Size = CustomMinimumSize; QueueRedraw(); }
    int At(Vector2 p) { if (p.Y < 30 || p.X < 0 || p.X >= Cols * Cell) return -1; int i = (int)((p.Y - 30) / Cell) * Cols + (int)(p.X / Cell); var s = Src(); return i >= 0 && i < s.Length ? i : -1; }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) { Hover = At(mm.Position); var s = Src(); if (Tip != null) Tip.Cur = Hover >= 0 && s[Hover] != null && !(Unrevealed?.Invoke(Hover) ?? false) ? s[Hover] : null; }
        if (e is InputEventMouseButton mb && mb.Pressed) { int i = At(mb.Position); if (i >= 0) Clicked?.Invoke(i, mb.ButtonIndex); AcceptEvent(); }
    }
    public override void _Draw()
    {
        var s = Src?.Invoke(); if (s == null) return;
        DrawString(font, new Vector2(0, 20), Title, HorizontalAlignment.Left, -1, 18, Colors.White);
        for (int i = 0; i < s.Length; i++)
        {
            var r = new Rect2(i % Cols * Cell + 2, 30 + i / Cols * Cell + 2, Cell - 4, Cell - 4);
            DrawRect(r, new Color(.08f, .09f, .11f, .92f));
            var st = s[i];
            if (st != null && (Unrevealed?.Invoke(i) ?? false)) { DrawRect(r.Grow(-8), new Color(.2f, .2f, .22f)); DrawString(font, r.Position + new Vector2(0, Cell * .6f), "?", HorizontalAlignment.Center, r.Size.X, 24, new Color(.6f, .6f, .6f)); }
            else if (st != null) { ItemDraw.Draw(this, r, st, font); var (gw, gh) = Items.Size(st.Item); if (gw * gh > 1) DrawString(font, r.Position + new Vector2(3, 13), $"{gw}x{gh}", HorizontalAlignment.Left, -1, 11, new Color(.8f, .8f, .8f)); }
            else DrawRect(r, new Color(.3f, .3f, .33f, .6f), false, 1);
            if (i == Selected) DrawRect(r.Grow(2), Colors.White, false, 3);
            else if (i == Hover) DrawRect(r, new Color(1, 1, 1, .7f), false, 2);
        }
    }
}

// 격자 칸(타르코프식): 아이템을 끌어서 옮기고, 끄는 중에 R로 돌린다. 다른 격자(가방 ↔ 안전 주머니, 창고)로도 옮길 수 있다
public partial class GridView : Control
{
    public Func<Grid> Src; public float Cell = 52; public string Title = ""; public Tip Tip; public Color Border = new(.3f, .3f, .33f, .6f);
    public Func<Stack, bool> Accept;                 // 이 격자에 넣을 수 있는가(안전 주머니: 희귀 등급까지)
    public Action<Stack, MouseButton> Clicked;       // 끌지 않고 누른 것: 좌클릭 = 선택, 우클릭 = 사용/버리기
    public Action Changed; public Stack Selected;
    public Func<Stack, bool> Match;
    static readonly List<GridView> views = new();
    static Stack drag; static GridView dragFrom; static bool dragRot; static Vector2 pressAt; static Vector2I grab; static bool moved, pR;
    public static bool Dragging => drag != null;
    public static void CancelDrag() { drag = null; dragFrom = null; moved = false; }
    Font font; Vector2I hoverCell = new(-1, -1);
    public override void _Ready() { MouseFilter = MouseFilterEnum.Stop; font = Wing.Font; views.Add(this); TreeExiting += () => { views.Remove(this); if (dragFrom == this) CancelDrag(); }; MouseExited += () => { hoverCell = new(-1, -1); if (Tip != null && !Dragging) Tip.Cur = null; }; }
    public Vector2 Need() { var g = Src?.Invoke(); return g == null ? Vector2.Zero : new Vector2(g.W * Cell, 26 + g.H * Cell); }
    Vector2I CellAt(Vector2 p) => new((int)Mathf.Floor(p.X / Cell), (int)Mathf.Floor((p.Y - 26) / Cell));
    public override void _Process(double d)
    {
        if (!IsVisibleInTree()) return;
        CustomMinimumSize = Need(); Size = CustomMinimumSize; QueueRedraw();
        bool r = In.Key(Key.R); if (r && !pR && drag != null && dragFrom == this) { dragRot = !dragRot; var (w, h) = Items.Size(drag.Item); grab = new Vector2I(Math.Min(grab.Y, dragRot ? h - 1 : w - 1), Math.Min(grab.X, dragRot ? w - 1 : h - 1)); } if (dragFrom == this || drag == null) pR = r;
        if (drag != null && dragFrom == this && !In.Btn(MouseButton.Left)) Drop();
    }
    public override void _GuiInput(InputEvent e)
    {
        var g = Src?.Invoke(); if (g == null) return;
        if (e is InputEventMouseMotion mm)
        {
            hoverCell = CellAt(mm.Position);
            if (drag != null && dragFrom == this && (mm.GlobalPosition - pressAt).Length() > 5) moved = true;
            if (Tip != null && !Dragging) Tip.Cur = g.At(hoverCell.X, hoverCell.Y);
        }
        if (e is InputEventMouseButton mb && mb.Pressed)
        {
            var c = CellAt(mb.Position); var st = g.At(c.X, c.Y); AcceptEvent();
            if (st == null) { if (mb.ButtonIndex == MouseButton.Left) { Selected = null; Clicked?.Invoke(null, mb.ButtonIndex); } return; }
            if (mb.ButtonIndex == MouseButton.Left) { drag = st; dragFrom = this; dragRot = st.Rot; grab = new Vector2I(c.X - st.X, c.Y - st.Y); pressAt = mb.GlobalPosition; moved = false; if (Tip != null) Tip.Cur = null; }
            else Clicked?.Invoke(st, mb.ButtonIndex);
        }
    }
    void Drop()
    {
        var st = drag; drag = null; var src = Src();
        if (!moved) { Selected = st; Clicked?.Invoke(st, MouseButton.Left); return; }
        var mp = GetGlobalMousePosition();
        foreach (var v in views)
        {
            if (!v.IsVisibleInTree() || !v.GetGlobalRect().HasPoint(mp)) continue;
            var dst = v.Src(); var c = v.CellAt(mp - v.GlobalPosition) - grab; var (w, h) = Grid.Dim(st.Item, dragRot);
            if (v.Accept != null && !v.Accept(st)) { Main.I.Raid?.Hud.Warn("안전 주머니에는 희귀 등급까지만 넣을 수 있다"); return; }
            var under = dst.At(c.X + grab.X, c.Y + grab.Y);
            if (under != null && under != st && under.Item == st.Item && Items.Max(st.Item) > 1)
            {   // 같은 재료 위: 쌓는다
                int k = Math.Min(st.N, Items.Max(st.Item) - under.N); under.N += k; st.N -= k; if (st.N <= 0) src.Remove(st);
            }
            else if (dst.Free(c.X, c.Y, w, h, st)) { src.Remove(st); st.X = c.X; st.Y = c.Y; st.Rot = dragRot; dst.L.Add(st); }
            else return;
            Changed?.Invoke(); if (v != this) v.Changed?.Invoke(); return;
        }
    }
    public override void _Draw()
    {
        var g = Src?.Invoke(); if (g == null) return;
        DrawString(font, new Vector2(0, 19), Title, HorizontalAlignment.Left, -1, 16, Colors.White);
        for (int y = 0; y < g.H; y++) for (int x = 0; x < g.W; x++) { var r = new Rect2(x * Cell + 1, 26 + y * Cell + 1, Cell - 2, Cell - 2); DrawRect(r, new Color("12202a88")); DrawRect(r, Border, false, 1); }
        foreach (var st in g.L)
        {
            if (st == drag && moved) continue;
            var (w, h) = Grid.Dim(st); var r = new Rect2(st.X * Cell + 2, 26 + st.Y * Cell + 2, w * Cell - 4, h * Cell - 4);
            ItemDraw.Draw(this, r, st, font);
            if (Match != null && !Match(st)) DrawRect(r, new Color("071018c9"));
            if (st == Selected || st == Tip?.Cur)
            {
                DrawRect(r.Grow(1), Wing.Mint, false, 1.5f);
                var p = r.Position;
                DrawColoredPolygon(new Vector2[]{p,p+new Vector2(11,0),p+new Vector2(0,11)}, Wing.Mint);
            }
        }
        // 끄는 중: 놓일 자리를 초록/빨강으로, 아이템은 마우스를 따라간다
        if (drag != null && moved)
        {
            var mp = GetLocalMousePosition(); var (w, h) = Grid.Dim(drag.Item, dragRot);
            if (GetRect().HasPoint(mp + Position) || new Rect2(Vector2.Zero, Size).HasPoint(mp))
            {
                var c = CellAt(mp) - grab; bool ok = g.Free(c.X, c.Y, w, h, drag) && (Accept == null || Accept(drag));
                var under = g.At(c.X + grab.X, c.Y + grab.Y); if (under != null && under != drag && under.Item == drag.Item && under.N < Items.Max(drag.Item) && (Accept == null || Accept(drag))) ok = true;
                DrawRect(new Rect2(c.X * Cell, 26 + c.Y * Cell, w * Cell, h * Cell), ok ? new Color(.3f, 1, .4f, .3f) : new Color(1, .3f, .3f, .3f));
            }
            if (dragFrom == this)
            {
                var ghost = drag.Clone(); ghost.Rot = dragRot;
                var r = new Rect2(mp - new Vector2(grab.X + .5f, grab.Y + .5f) * Cell, new Vector2(w * Cell, h * Cell)); ZIndex = 30;
                DrawSetTransform(Vector2.Zero); ItemDraw.Draw(this, r, ghost, font); DrawString(font, r.Position + new Vector2(0, -6), "R: 돌리기", HorizontalAlignment.Left, -1, 13, new Color(1, 1, .6f));
            }
        }
        else if (ZIndex != 0) ZIndex = 0;
    }
}

// Non-owning hover state shared by cargo, cache and the detail panel.
public sealed class Tip
{
    public Stack Cur;
}

public partial class Hud : Control
{
    public Raid Raid; public BagUi Bag; readonly List<(string s, float t)> msgs = new(); readonly List<(Stack st, float t)> picks = new();
    readonly List<(Vector3 p, string s, Color c, float t)> nums = new();
    readonly List<(Vector3 p, float t)> hurts = new();
    public void HurtFrom(Vector3 src) { hurts.Add((src, .9f)); if (hurts.Count > 8) hurts.RemoveAt(0); }
    float hitT, kick, age, warnT, bannerT; bool hitWeak; string warn = "", banner = "", bannerSub = ""; Font font;
    public void Msg(string s) { msgs.Add((s, 4.5f)); if (msgs.Count > 6) msgs.RemoveAt(0); }
    public void Warn(string s) { warn = s; warnT = 1.6f; }
    public void ZoneBanner(string name, string sub) { banner = name; bannerSub = sub; bannerT = 4; }
    public void Pickup(Stack st) { picks.Add((st, 4)); if (picks.Count > 6) picks.RemoveAt(0); }
    public void HitMark(bool weak = false) { hitT = .14f; hitWeak = weak; }
    public void DmgNum(Vector3 p, float dmg, bool weak, bool stag, bool rico = false)
    { nums.Add((p + new Vector3(GD.Randf() - .5f, GD.Randf() * .5f, GD.Randf() - .5f), rico ? $"도탄 {dmg:0}" : $"{dmg:0}", rico ? new Color(.55f, .55f, .55f) : stag ? Colors.White : weak ? new Color(1, .8f, .2f) : new Color(.9f, .9f, .9f), .7f)); if (nums.Count > 40) nums.RemoveAt(0); }
    public void Kick(float k) => kick = Mathf.Max(kick, k);
    float dodgeT; public void Dodged() { dodgeT = .6f; Kick(.3f); }
    float arT; bool arOk; public void ActiveReload(bool ok) { arT = .7f; arOk = ok; if (ok) Kick(.15f); }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore; Theme = Wing.Skin; font = Wing.Font;
        scrim = Wing.Shade(this, new Color("09131af7"));
        scrim.Visible = false;
        Bag = new BagUi { Raid = Raid }; AddChild(Bag);
        Panels = new RaidPanels { Raid = Raid }; AddChild(Panels);
    }
    public override void _Process(double d)
    {
        float dt = (float)d; age += dt; hitT -= dt; dodgeT -= dt; arT -= dt; warnT -= dt; bannerT -= dt; kick = Mathf.Max(0, kick - dt * 3);
        for (int i = msgs.Count - 1; i >= 0; i--) { msgs[i] = (msgs[i].s, msgs[i].t - dt); if (msgs[i].t <= 0) msgs.RemoveAt(i); }
        for (int i = hurts.Count - 1; i >= 0; i--) { hurts[i] = (hurts[i].p, hurts[i].t - dt); if (hurts[i].t <= 0) hurts.RemoveAt(i); }
        for (int i = picks.Count - 1; i >= 0; i--) { picks[i] = (picks[i].st, picks[i].t - dt); if (picks[i].t <= 0) picks.RemoveAt(i); }
        for (int i = nums.Count - 1; i >= 0; i--) { var n = nums[i]; nums[i] = (n.p + Vector3.Up * dt * 1.5f, n.s, n.c, n.t - dt); if (n.t <= 0) nums.RemoveAt(i); }
        Panels.UpdateState();
        scrim.Visible = OverlayOpen;
        scrim.Color = Panels.Menu ? new Color("09131abe") : new Color("0b151ceb");
        QueueRedraw();
    }
    void Txt(string s, float x, float y, int size, Color c, HorizontalAlignment al = HorizontalAlignment.Left, float w = -1)
    {
        var p = new Vector2(x, y);
        var face = size >= 16 ? Wing.Strong : font;
        DrawStringOutline(face, p, s, al, w, size, 4, new Color(.01f,.04f,.06f,.7f * c.A));
        DrawString(face, p, s, al, w, size, c);
    }
    void Bar(float x, float y, float w, float h, float f, Color c)
    { DrawRect(new Rect2(x - 2, y - 2, w + 4, h + 4), new Color(0, 0, 0, .55f)); DrawRect(new Rect2(x, y, w * Mathf.Clamp(f, 0, 1), h), c); }

    // 화면 중앙 고리 위에 '어느 쪽에서 오는가'를 그린다
    float Bearing(Player me, Vector3 world)
    { var to = world - me.GlobalPosition; float a = Mathf.Atan2(to.X, -to.Z) - Mathf.Atan2(-Mathf.Sin(me.Yaw), Mathf.Cos(me.Yaw)); return Mathf.Wrap(a, -Mathf.Pi, Mathf.Pi); }
    void DirArc(Player me, Vector3 world, float r, Color c, float w, float half = .22f)
    { var vs = GetViewportRect().Size; float a = -Mathf.Pi / 2 + Bearing(me, world); DrawArc(vs / 2, r, a - half, a + half, 10, c, w); }
    public override void _Draw()
    {
        var me = Raid.Me; if (me == null || me.Cam == null) return;
        if (OverlayOpen) return;
        var vs = GetViewportRect().Size; float W = vs.X, H = vs.Y, cx = W / 2, cy = H / 2; var cam = me.Cam; var white = Colors.White;
        // Edge-only contrast wash keeps the 3D play area clear.
        var dark = new Color("06101ab8"); var clear = dark with { A = 0 };
        DrawPolygon(new Vector2[] { new(0,0), new(W,0), new(W,139), new(0,139) }, new[] { dark, dark, clear, clear });
        DrawPolygon(new Vector2[] { new(0,H-240), new(W,H-240), new(W,H), new(0,H) }, new[] { clear, clear, dark, dark });
        if (me.HurtT > 0) DrawRect(new Rect2(0, 0, W, H), new Color(1, 0, 0, me.HurtT * .5f));
        float sp = me.Speed; if (sp > 12)
        {   // 속도선
            var rnd = new Random((int)(age * 30)); int n = (int)((sp - 12) * 3f);
            for (int i = 0; i < n; i++)
            {
                double a = rnd.NextDouble() * Math.PI * 2; float r0 = (float)(.55 + rnd.NextDouble() * .4) * W * .6f, len = 30 + sp;
                var dir = new Vector2((float)Math.Cos(a), (float)Math.Sin(a)); DrawLine(new Vector2(cx, cy) + dir * r0, new Vector2(cx, cy) + dir * (r0 + len), new Color(1, 1, 1, .18f), 1.5f);
            }
        }
        foreach (var n in nums) if (!cam.IsPositionBehind(n.p)) { var p = cam.UnprojectPosition(n.p); Txt(n.s, p.X - 30, p.Y, 18, new Color(n.c.R, n.c.G, n.c.B, Mathf.Min(1, n.t * 3)), HorizontalAlignment.Center, 60); }
        if (!me.Done)
        {
            // 조준점: 조준(우클릭) 중엔 좁아진다
            float g = (me.Aiming ? 3 : 9) + kick * 12 + (me.Aiming ? 0 : Mathf.Min(10, sp * .2f)); var cc = hitT > 0 ? (hitWeak ? new Color(1, .8f, .2f) : new Color(1, .3f, .2f)) : white;
            DrawPolyline(new Vector2[] { new(cx-g-19,cy-6), new(cx-g-8,cy), new(cx-g,cy) }, cc, 2, true);
            DrawPolyline(new Vector2[] { new(cx+g+19,cy-6), new(cx+g+8,cy), new(cx+g,cy) }, cc, 2, true);
            DrawPolyline(new Vector2[] { new(cx-9,cy+g+4), new(cx,cy+g+9), new(cx+9,cy+g+4) }, Wing.Mint, 2, true);
            DrawCircle(new Vector2(cx, cy), 1.5f, cc);
            if (hitT > 0) { float h = 10; foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) DrawLine(new Vector2(cx + sx * h, cy + sy * h), new Vector2(cx + sx * (h + 7), cy + sy * (h + 7)), cc, 2.5f); }
            if (me.CdK > 0) Wing.Meter(this, cx - 14, cy + 26, 28, 2, 1 - me.CdK / T.KickCd, Wing.Gold);
            // 위협 고리: 빨강 = 30m 안의 유도 미사일, 노랑 = 나를 겨눈 레이저·주포, 붉은 쐐기 = 방금 맞은 방향
            bool aimed = false;
            foreach (var p in Raid.EProjs)
            {
                if (p.Homing && p.TargetPeer == Main.Net.MyId) { float dd = p.GlobalPosition.DistanceTo(me.Center); if (dd < 30) DirArc(me, p.GlobalPosition, 120, new Color(1, .2f, .2f, .9f), dd < 12 ? 8 : 4, .16f); }
                else if (p.Aimed) { aimed = true; DirArc(me, p.GlobalPosition, 132, new Color(1, .9f, .2f, .5f + .5f * Mathf.Sin(age * 30)), 5, .3f); }
            }
            if (aimed) Txt("조준당함: 선이 굵어지는 순간 Ctrl", cx - 200, cy - 170, 18, new Color(1, .9f, .2f), HorizontalAlignment.Center, 400);
            foreach (var h in hurts) DirArc(me, h.p, 108, new Color(1, .1f, .1f, Mathf.Min(1, h.t * 1.5f)), 7, .28f);
            if (me.KitT >= 0) { Bar(cx - 80, cy + 60, 160, 7, me.KitT / T.KitCast, new Color(.3f, .9f, .5f)); Txt("수리 중", cx - 80, cy + 84, 14, new Color(.6f, 1, .7f), HorizontalAlignment.Center, 160); }
            // 조준선에 걸린 적 정보(락온 없음: 직접 겨눠야 뜬다)
            var t = me.Target;
            if (t != null && IsInstanceValid(t) && !t.Dead && me.TargetT > 0)
            {
                float bw = 320, by = 146;
                Txt($"{Enemy.Names[t.Type]}   {t.Aim.DistanceTo(me.Center):0}m", cx - bw / 2, by - 8, 17, white, HorizontalAlignment.Center, bw);
                Bar(cx - bw / 2, by, bw, 9, t.Hp / t.MaxHp, new Color(.9f, .2f, .2f));
                Bar(cx - bw / 2, by + 14, bw, 5, t.Staggered ? 1 : t.Imp / t.MaxImp, t.Staggered ? white : new Color(1, .7f, .1f));
                var weak = t.Parts.Where(p => p.Kind != 0 && !p.Broken).Select(p => p.Name).Distinct().ToArray();
                Txt(t.Staggered ? "스태거! 직격 보정: 지금 근접(F)" : weak.Length > 0 ? "약점: " + string.Join(", ", weak) : "", cx - bw / 2, by + 40, 14, t.Staggered ? white : new Color(1, .8f, .2f), HorizontalAlignment.Center, bw);
                foreach (var p in t.Parts) if (p.Kind != 0 && !p.Broken && !cam.IsPositionBehind(p.Area.GlobalPosition)) DrawArc(cam.UnprojectPosition(p.Area.GlobalPosition), 7, 0, Mathf.Tau, 12, new Color(1, .8f, .2f, .8f), 1.5f);
            }
            DrawStatus(me, W, H);
            if (me.Aiming) { var wd = me.Hands[0].Gun ? me.Hands[0].W : me.Hands[1].Gun ? me.Hands[1].W : null; float dist = me.Target != null && me.TargetT > 2.3f ? me.Target.Aim.DistanceTo(me.Center) : -1; if (dist > 0 && wd != null) { float k = me.L.AimRange / 140f; Txt(dist <= wd.Ideal * k ? $"{dist:0}m 이상 거리" : dist <= wd.Eff * k ? $"{dist:0}m 유효" : $"{dist:0}m 도탄", cx - 60, cy - 30, 14, dist <= wd.Ideal * k ? new Color(.5f, 1, .6f) : dist <= wd.Eff * k ? new Color(1, .9f, .4f) : new Color(.6f, .6f, .6f), HorizontalAlignment.Center, 120); } }
            // 무기 칸이 붙는 조준점 옆 탄수·과열·장전 표시
            for (int h = 0; h < 2; h++)
            {
                var hs = me.Hands[h]; if (!hs.Gun) continue; float bx = h == 0 ? cx - 100 : cx + 40;
                if (hs.W.HeatPer > 0) Bar(bx, cy + 34, 60, 4, hs.Heat / 100, hs.Overheat ? new Color(1, .2f, .2f) : new Color(1, .7f, .2f));
                else if (hs.ReloadT > 0)
                {   // 액티브 장전 막대: 밝은 구간에서 R을 누르면 바로 장전
                    float rx = cx - 90, ry = cy + 56 + h * 16, rw = 180;
                    DrawRect(new Rect2(rx - 2, ry - 2, rw + 4, 12), new Color(0, 0, 0, .6f));
                    if (hs.ArState == 0) DrawRect(new Rect2(rx + rw * hs.ArZone, ry, rw * HandSt.ArWidth, 8), new Color(1, 1, 1, .85f));
                    DrawRect(new Rect2(rx, ry, rw * hs.ReloadP, 8), hs.ArState == 2 ? new Color(1, .3f, .2f, .8f) : new Color(1, .8f, .4f, .8f));
                    DrawRect(new Rect2(rx + rw * hs.ReloadP - 1.5f, ry - 3, 3, 14), Colors.White);
                    if (h == 0 || !me.Hands[0].Gun || me.Hands[0].ReloadT <= 0) Txt(hs.ArState == 2 ? "걸림!" : "R: 흰 구간에서 바로 장전", rx, ry + 26, 13, hs.ArState == 2 ? new Color(1, .4f, .3f) : new Color(1, 1, 1, .8f), HorizontalAlignment.Center, rw);
                }
            }
            if (me.ChargeHand >= 0) Bar(cx - 30, cy + 34, 60, 4, me.ChargeT / me.Hands[me.ChargeHand].W.ChargeTime, new Color(.4f, 1, .9f));
            if (arT > 0) Txt(arOk ? "완벽 장전!" : "장전 실패", cx - 100, cy - 90, 24, (arOk ? new Color(1, .9f, .3f) : new Color(1, .4f, .3f)) with { A = Mathf.Min(1, arT * 3) }, HorizontalAlignment.Center, 200);
            if (dodgeT > 0) Txt("회피!", cx - 100, cy - 60, 26, new Color(.5f, 1, 1, Mathf.Min(1, dodgeT * 3)), HorizontalAlignment.Center, 200);
            for (int i = 0; i < picks.Count; i++) { var st = picks[i].st; Txt($"+ {Items.Name(st)} x{st.N}", W - 300, H - 160 - i * 22, 16, Items.RarCol[Items.Rar(st.Item)] with { A = Mathf.Min(1, picks[i].t) }); }
            if (Raid.PromptAt is Vector3 pa && !Bag.Visible && !cam.IsPositionBehind(pa))
            {   // 상호작용할 수 있는 물건 위에 [C] 딱지
                var sp2 = cam.UnprojectPosition(pa); float pulse = .85f + Mathf.Sin(age * 6) * .15f;
                DrawRect(new Rect2(sp2 - new Vector2(15, 15) * pulse, new Vector2(30, 30) * pulse), new Color(.95f, .78f, .25f));
                Txt("C", sp2.X - 15, sp2.Y + 7, 20, new Color(.1f, .08f, .05f), HorizontalAlignment.Center, 30);
                Txt(Raid.PromptKey, sp2.X - 90, sp2.Y + 36, 16, white, HorizontalAlignment.Center, 180);
            }
            if (Raid.Prompt != "" && !Bag.Visible) { Txt(Raid.Prompt, cx - 300, H - 218, 20, new Color(1, 1, .6f), HorizontalAlignment.Center, 600); if (Raid.Progress > 0) Bar(cx - 100, H - 206, 200, 6, Raid.Progress, new Color(1, 1, .6f)); }
            if (me.InCover) Txt(me.CoverLow ? "엄폐 중  |  우클릭: 일어서서 조준   W+Ctrl: 넘기   S: 나가기" : me.AtEdge ? "엄폐 중(모서리)  |  우클릭: 몸을 내밀어 조준   S: 나가기" : "엄폐 중  |  A·D로 모서리까지 이동   S: 나가기", cx - 300, H - 245, 15, new Color(.6f, 1, .9f), HorizontalAlignment.Center, 600);
            else if (me.CoverAhead && Raid.Prompt == "") Txt("엄폐물 쪽으로 Ctrl: 엄폐", cx - 150, H - 245, 16, new Color(.6f, 1, .9f), HorizontalAlignment.Center, 300);
            if (warnT > 0) Txt(warn, cx - 300, cy + 90, 22, new Color(1, .35f, .3f, Mathf.Min(1, warnT * 2)), HorizontalAlignment.Center, 600);
            if (City.Map == 1 && me.GlobalPosition.Y > City.FlakY - 6) Txt(me.FlakT > 1.2f ? "대공 포대 사격! 수관층 아래로 내려가라" : "수관층 위: 대공 포대가 조준한다", cx - 300, cy + 60, 22, me.FlakT > 1.2f ? new Color(1, .35f, .7f) : new Color(1, .7f, .85f), HorizontalAlignment.Center, 600);
            if (City.Map == 3)
            {
                var wd = City.Wind(Raid.Time, Raid.Seed, out int wph);
                if (wph > 0) { float b = Bearing(me, me.GlobalPosition - wd * 10); string side = Mathf.Abs(b) < .6f ? "앞" : Mathf.Abs(b) > 2.5f ? "뒤" : b > 0 ? "오른쪽" : "왼쪽"; Txt(wph == 1 ? $"돌풍 예고: 곧 {side}에서 분다" : $"돌풍! {side}에서 밀어낸다. 공중에선 버텨라", cx - 300, 140, 20, wph == 2 ? new Color(1, .3f, .3f) : new Color(1, .85f, .5f), HorizontalAlignment.Center, 600); }
            }
            if (City.Map != 3 && City.Zone(me.GlobalPosition) == 2 && me.GlobalPosition.Y < City.HazeY - 1) Txt(City.Map == 1 ? "오염 포자! 캣워크 위로 올라가라" : City.Map == 2 ? "용융 금속! 캣워크 위로 올라가라" : "부식 안개! 지붕 위로 올라가라", cx - 300, cy + 60, 24, new Color(.9f, 1, .3f), HorizontalAlignment.Center, 600);
            if (me.Downed) Txt($"쓰러짐: 동료가 C로 소생시킬 수 있다 ({me.DownT:0}초)", cx - 300, cy - 80, 26, new Color(1, .5f, .4f), HorizontalAlignment.Center, 600);
            if (bannerT > 0 && !Bag.Visible) { float a = Mathf.Min(1, bannerT); DrawRect(new Rect2(0, H * .22f - 40, W, 80), new Color(0, 0, 0, .45f * a)); Txt(banner, cx - 400, H * .22f, 36, new Color(1, 1, 1, a), HorizontalAlignment.Center, 800); Txt(bannerSub, cx - 400, H * .22f + 30, 17, new Color(1, .9f, .6f, a), HorizontalAlignment.Center, 800); }
            bool helpOn = In.Key(Key.F1) && !Bag.Visible;
            if (!helpOn && age < 15) Txt("F1  조작법     P  메뉴", 55, H - 16, 13, Wing.Dim);
            if (helpOn)
            {
                DrawRect(new Rect2(cx - 420, H * .2f - 40, 840, 6 * 30 + 64), new Color(.02f, .03f, .05f, .9f));
                DrawRect(new Rect2(cx - 420, H * .2f - 40, 840, 3), new Color(1, .8f, .35f));
                Txt("조작법", cx - 400, H * .2f - 8, 20, new Color(1, .85f, .4f));
                string[] help = { "WASD 걷기 / Ctrl 짧게: 회피(누른 직후 0.2초 무적) / Ctrl 길게: 360도 부스트", "엄폐물 쪽으로 가며 Ctrl: 엄폐 (A·D 이동, S 나가기, W+Ctrl 넘기)", "엄폐 중 우클릭: 몸을 내밀어 조준 / 쏘기만 하면: 눈먼 사격", "Space 점프, 계속 누르면 상승 (4족: 공중에서 길게 = 호버) / Shift 그라운드 부스트 / X 퀵 턴", "좌클릭 오른손 / F 왼손 / E 오른어깨 / Q 왼어깨 (칼: 이어 누르면 연속, 길게: 찌르기)", "R 장전 / T 수리 / G 확장 기능 / C 수색·탈출 호출 / Tab 가방 / M 지도 / V 핑" };
                for (int i = 0; i < help.Length; i++) Txt(help[i], cx - 400, H * .2f + 26 + i * 30, 17, new Color(.85f, .92f, 1));
            }
        }
        DrawNavigation(me, W);
        float ty = 106;
        foreach (var a in Raid.Avatars.Values)
        { Txt($"{Main.Net.Players.GetValueOrDefault(a.Peer, "동료")}  {(a.Done ? "종료" : a.Downed ? "쓰러짐!" : $"{a.GlobalPosition.DistanceTo(me.GlobalPosition):0}m")}", 24, ty, 16, a.Downed ? new Color(1, .5f, .4f) : new Color(.6f, 1, .7f)); ty += 22; }
        for (int i = 0; i < msgs.Count; i++) Txt(msgs[i].s, cx - 300, H * .3f + i * 24, 17, new Color(1, 1, 1, Mathf.Min(1, msgs[i].t)), HorizontalAlignment.Center, 600);
    }
}
