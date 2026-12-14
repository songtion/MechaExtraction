using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// 부품 3D 그림: 부품마다 한 번만 따로 찍어 두고 상점·창고·가방이 같이 쓴다
public partial class IconCache : Node
{
    static IconCache inst; static readonly Dictionary<int, Texture2D> tex = new(); static readonly Queue<int> queue = new(); static readonly HashSet<int> queued = new();
    SubViewport vp; int cur = -1, wait;
    public static Texture2D Get(int partId)
    {
        if (tex.TryGetValue(partId, out var t)) return t;
        if (inst == null || !IsInstanceValid(inst)) { inst = new IconCache { Name = "IconCache" }; Main.I.AddChild(inst); }
        if (queued.Add(partId)) queue.Enqueue(partId);
        return null;
    }
    public override void _Process(double d)
    {
        if (cur >= 0)
        {
            if (--wait > 0) return;
            var img = DisplayServer.GetName() == "headless" ? null : vp.GetTexture().GetImage(); if (img != null) tex[cur] = ImageTexture.CreateFromImage(img);
            vp.QueueFree(); vp = null; cur = -1;
        }
        if (queue.Count == 0) return;
        cur = queue.Dequeue(); wait = 3; vp = Render(cur, 160); AddChild(vp);
    }
    // 부품 하나만 보이게 기체를 만들고, 보이는 메시의 범위에 카메라를 맞춘다
    static SubViewport Render(int partId, int px)
    {
        var d = Db.Parts[partId]; int s = (int)d.Slot;
        var vp = new SubViewport { Size = new Vector2I(px, px), OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0, 0, 0, 0), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.75f, .77f, .85f), AmbientLightEnergy = 1 };
        vp.AddChild(new WorldEnvironment { Environment = env });
        var sun = new DirectionalLight3D { LightEnergy = .95f }; vp.AddChild(sun); sun.RotationDegrees = new Vector3(-40, 150, 0);
        var root = new Node3D(); vp.AddChild(root);
        var defs = Enumerable.Range(0, Db.NS).ToArray(); defs[s] = partId; var m = MechModel.Build(root, Loadout.From(defs));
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
            var dir = new Vector3(d.Cat == Cat.Hand ? -1f : -.75f, .45f, d.Cat == Cat.Hand ? -.35f : -1).Normalized();
            cam.Position = cen + dir * ext / Mathf.Tan(Mathf.DegToRad(15)) * 1.02f; cam.LookAtFromPosition(cam.Position, cen, Vector3.Up); cam.Current = true;
        }).CallDeferred();
        return vp;
    }
}

// 아이템 그림 그리기(가방·상자·창고 공용): 부품은 3D 그림, 재료는 색 도형
public static class ItemDraw
{
    public static void Draw(CanvasItem c, Rect2 r, Stack st, Font font, bool full = true)
    {
        var rc = Items.RarCol[Items.Rar(st.Item)];
        c.DrawRect(r, new Color(rc.R * .25f, rc.G * .25f, rc.B * .3f, .9f));
        var ic = r.Grow(-4); if (full) ic.Size = new Vector2(ic.Size.X, ic.Size.Y - 10);
        if (Items.IsPart(st.Item))
        {
            var t = IconCache.Get(st.Item - 100);
            if (t != null) { float k = Mathf.Min(ic.Size.X, ic.Size.Y); c.DrawTextureRect(t, new Rect2(ic.GetCenter() - new Vector2(k, k) / 2, new Vector2(k, k)), false); }
            else c.DrawRect(ic.Grow(-6), Items.Col(st.Item) with { A = .5f });
        }
        else Mat(c, ic, st.Item);
        if (full)
        {
            string nm = Items.Name(st); int maxc = Mathf.Max(3, (int)(r.Size.X / 11)); if (nm.Length > maxc) nm = nm.Substring(0, maxc);
            c.DrawString(font, new Vector2(r.Position.X + 3, r.End.Y - 3), nm, HorizontalAlignment.Left, r.Size.X - 4, 11, Colors.White);
        }
        if (st.N > 1) c.DrawString(font, new Vector2(r.Position.X, r.Position.Y + 13), "x" + st.N, HorizontalAlignment.Right, r.Size.X - 3, 13, Colors.White);
        c.DrawRect(r, rc, false, 2);
    }
    // 재료 그림: 종류마다 모양을 다르게(고철 조각, 전선 코일, 회로판, 렌즈, 셀, 금괴 ...)
    static void Mat(CanvasItem c, Rect2 r, int item)
    {
        var col = Items.Col(item); var cen = r.GetCenter(); float k = Mathf.Min(r.Size.X, r.Size.Y) * .42f; var dark = col.Darkened(.45f);
        switch (item)
        {
            case Items.Scrap: c.DrawColoredPolygon(new[] { cen + new Vector2(-k, -k * .3f), cen + new Vector2(-k * .2f, -k), cen + new Vector2(k, -k * .5f), cen + new Vector2(k * .6f, k * .8f), cen + new Vector2(-k * .7f, k) }, col); break;
            case Items.Wire: for (int i = 0; i < 3; i++) c.DrawArc(cen, k * (.5f + i * .22f), 0, Mathf.Tau, 18, col, 3); break;
            case Items.Rubber: c.DrawArc(cen, k * .75f, 0, Mathf.Tau, 18, col, k * .4f); break;
            case Items.Circuit: c.DrawRect(new Rect2(cen - new Vector2(k, k * .75f), new Vector2(k * 2, k * 1.5f)), col); for (int i = -1; i <= 1; i++) c.DrawLine(cen + new Vector2(-k * .7f, i * k * .4f), cen + new Vector2(k * .7f, i * k * .4f), new Color(.9f, .8f, .3f), 2); break;
            case Items.Motor: c.DrawCircle(cen, k * .8f, col); c.DrawCircle(cen, k * .3f, dark); c.DrawRect(new Rect2(cen + new Vector2(k * .6f, -k * .15f), new Vector2(k * .5f, k * .3f)), dark); break;
            case Items.Lens: c.DrawCircle(cen, k * .85f, dark); c.DrawCircle(cen, k * .6f, col); c.DrawCircle(cen - new Vector2(k * .2f, k * .2f), k * .15f, Colors.White); break;
            case Items.Cell: case Items.Kit:
                c.DrawRect(new Rect2(cen - new Vector2(k * .5f, k), new Vector2(k, k * 2)), col); c.DrawRect(new Rect2(cen - new Vector2(k * .25f, k * 1.15f), new Vector2(k * .5f, k * .2f)), dark);
                if (item == Items.Kit) { c.DrawRect(new Rect2(cen - new Vector2(k * .12f, k * .45f), new Vector2(k * .24f, k * .9f)), Colors.White); c.DrawRect(new Rect2(cen - new Vector2(k * .4f, k * .12f), new Vector2(k * .8f, k * .24f)), Colors.White); }
                break;
            case Items.Gold: c.DrawColoredPolygon(new[] { cen + new Vector2(-k, k * .5f), cen + new Vector2(-k * .6f, -k * .4f), cen + new Vector2(k * .6f, -k * .4f), cen + new Vector2(k, k * .5f) }, col); break;
            case Items.Drive: c.DrawRect(new Rect2(cen - new Vector2(k * .8f, k * .5f), new Vector2(k * 1.6f, k)), col); c.DrawRect(new Rect2(cen + new Vector2(k * .4f, -k * .3f), new Vector2(k * .3f, k * .6f)), dark); break;
            default: c.DrawCircle(cen, k * .8f, col); c.DrawCircle(cen, k * .4f, dark); c.DrawArc(cen, k * .8f, 0, Mathf.Tau, 16, Colors.White with { A = .4f }, 2); break;
        }
    }
}

// 칸 목록(상자·잔해): 한 칸씩 클릭해서 담는다
public partial class InvGrid : Control
{
    public Func<Stack[]> Src; public int Cols = 4, Selected = -1, Hover = -1; public float Cell = 66; public string Title = "";
    public Func<int, bool> Hidden; public Action<int, MouseButton> Clicked; public Tip Tip; Font font;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Stop; font = ThemeDB.FallbackFont; MouseExited += () => { Hover = -1; if (Tip != null) Tip.Cur = null; }; }
    public Vector2 Need() { int n = Src?.Invoke()?.Length ?? 0; return new Vector2(Cols * Cell, 30 + Mathf.CeilToInt(n / (float)Cols) * Cell); }
    public override void _Process(double d) { Size = Need(); CustomMinimumSize = Size; QueueRedraw(); }
    int At(Vector2 p) { if (p.Y < 30 || p.X < 0 || p.X >= Cols * Cell) return -1; int i = (int)((p.Y - 30) / Cell) * Cols + (int)(p.X / Cell); var s = Src(); return i >= 0 && i < s.Length ? i : -1; }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) { Hover = At(mm.Position); var s = Src(); if (Tip != null) Tip.Cur = Hover >= 0 && s[Hover] != null && !(Hidden?.Invoke(Hover) ?? false) ? s[Hover] : null; }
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
            if (st != null && (Hidden?.Invoke(i) ?? false)) { DrawRect(r.Grow(-8), new Color(.2f, .2f, .22f)); DrawString(font, r.Position + new Vector2(0, Cell * .6f), "?", HorizontalAlignment.Center, r.Size.X, 24, new Color(.6f, .6f, .6f)); }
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
    static readonly List<GridView> views = new();
    static Stack drag; static GridView dragFrom; static bool dragRot; static Vector2 pressAt; static Vector2I grab; static bool moved, pR;
    public static bool Dragging => drag != null;
    Font font; Vector2I hoverCell = new(-1, -1);
    public override void _Ready() { MouseFilter = MouseFilterEnum.Stop; font = ThemeDB.FallbackFont; views.Add(this); TreeExiting += () => { views.Remove(this); if (dragFrom == this) drag = null; }; MouseExited += () => { hoverCell = new(-1, -1); if (Tip != null && !Dragging) Tip.Cur = null; }; }
    public Vector2 Need() { var g = Src?.Invoke(); return g == null ? Vector2.Zero : new Vector2(g.W * Cell, 26 + g.H * Cell); }
    Vector2I CellAt(Vector2 p) => new((int)Mathf.Floor(p.X / Cell), (int)Mathf.Floor((p.Y - 26) / Cell));
    public override void _Process(double d)
    {
        Size = Need(); CustomMinimumSize = Size; QueueRedraw();
        bool r = Input.IsKeyPressed(Key.R); if (r && !pR && drag != null && dragFrom == this) { dragRot = !dragRot; var (w, h) = Items.Size(drag.Item); grab = new Vector2I(Math.Min(grab.Y, dragRot ? h - 1 : w - 1), Math.Min(grab.X, dragRot ? w - 1 : h - 1)); } if (dragFrom == this || drag == null) pR = r;
        if (drag != null && dragFrom == this && !Input.IsMouseButtonPressed(MouseButton.Left)) Drop();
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
        for (int y = 0; y < g.H; y++) for (int x = 0; x < g.W; x++) { var r = new Rect2(x * Cell + 1, 26 + y * Cell + 1, Cell - 2, Cell - 2); DrawRect(r, new Color(.08f, .09f, .11f, .92f)); DrawRect(r, Border, false, 1); }
        foreach (var st in g.L)
        {
            if (st == drag && moved) continue;
            var (w, h) = Grid.Dim(st); var r = new Rect2(st.X * Cell + 2, 26 + st.Y * Cell + 2, w * Cell - 4, h * Cell - 4);
            ItemDraw.Draw(this, r, st, font);
            if (st == Selected) DrawRect(r.Grow(2), Colors.White, false, 3);
        }
        // 끄는 중: 놓일 자리를 초록/빨강으로, 아이템은 마우스를 따라간다
        if (drag != null && moved)
        {
            var mp = GetLocalMousePosition(); var (w, h) = Grid.Dim(drag.Item, dragRot);
            if (GetRect().HasPoint(mp + Position) || new Rect2(Vector2.Zero, Size).HasPoint(mp))
            {
                var c = CellAt(mp) - grab; bool ok = g.Free(c.X, c.Y, w, h, drag) && (Accept == null || Accept(drag));
                var under = g.At(c.X + grab.X, c.Y + grab.Y); if (under != null && under != drag && under.Item == drag.Item && Items.Max(drag.Item) > 1) ok = true;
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

// 아이템 설명 풍선
public partial class Tip : Control
{
    public Stack Cur; public string Extra = ""; Font font;
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; font = ThemeDB.FallbackFont; ZIndex = 50; }
    public override void _Process(double d) => QueueRedraw();
    public override void _Draw()
    {
        if (Cur == null || GridView.Dragging) return; var p = GetLocalMousePosition() + new Vector2(18, 10); var vs = GetViewportRect().Size;
        bool wp = Items.IsPart(Cur.Item) && Items.Part(Cur.Item).Wpn != Wpn.None; float th = wp ? 190 : 130, tw = wp ? 430 : 300;
        if (p.X + tw > vs.X) p.X -= tw + 30; if (p.Y + th > vs.Y) p.Y -= th + 10;
        int rar = Items.Rar(Cur.Item); var (gw, gh) = Items.Size(Cur.Item);
        DrawRect(new Rect2(p, new Vector2(tw, th)), new Color(.04f, .05f, .07f, .96f)); DrawRect(new Rect2(p, new Vector2(tw, th)), Items.RarCol[rar], false, 2);
        DrawString(font, p + new Vector2(10, 24), Items.Name(Cur), HorizontalAlignment.Left, 280, 18, Items.RarCol[rar]);
        DrawString(font, p + new Vector2(10, 46), $"{Items.RarName[rar]}   크기 {gw}x{gh}   무게 {Items.Wt(Cur.Item) * Cur.N:0.0}   가치 {Items.Val(Cur) * Cur.N}", HorizontalAlignment.Left, tw - 20, 14, Colors.White);
        DrawMultilineString(font, p + new Vector2(10, 68), Items.Desc(Cur.Item) + (Extra != "" ? "\n" + Extra : "") + (!Items.IsPart(Cur.Item) && Main.I.Raid == null ? $"\n창고 보유: {Main.S.StashGrid.Count(Cur.Item)}개" : ""), HorizontalAlignment.Left, tw - 20, 13, 8, new Color(.8f, .8f, .8f));
    }
}

// 출격 중 가방/수색 화면. 열려 있는 동안에도 세상은 멈추지 않는다
public partial class BagUi : Control
{
    public Raid Raid; public Raid.Cont Cont; GridView bag, safe; InvGrid cont; Tip tip; Font font;
    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Visible = false; font = ThemeDB.FallbackFont;
        tip = new Tip();
        bag = new GridView { Src = () => Raid.Me.Bag, Cell = 56, Title = "가방", Tip = tip, Clicked = BagClick };
        safe = new GridView { Src = () => Raid.Me.Safe, Cell = 56, Title = "안전 주머니", Tip = tip, Clicked = BagClick, Accept = st => Items.SafeOk(st.Item), Border = new Color(1, .8f, .2f, .8f) };
        cont = new InvGrid { Src = () => Cont?.Items ?? Array.Empty<Stack>(), Cols = 4, Tip = tip, Hidden = i => Cont != null && Cont.Reveal[i] > 0, Clicked = (i, b) => { if (b == MouseButton.Left && Cont != null) Raid.TryTake(Cont, i); } };
        AddChild(bag); AddChild(safe); AddChild(cont); AddChild(tip); tip.SetAnchorsPreset(LayoutPreset.FullRect);
    }
    public void Open(Raid.Cont c)
    {
        Cont = c; Visible = true; bag.Selected = safe.Selected = null; Input.MouseMode = Input.MouseModeEnum.Visible;
        if (c != null && !c.Searched) { c.Searched = true; float acc = 0; for (int i = 0; i < c.Reveal.Length; i++) { if (c.Items[i] != null) acc += Items.SearchTime(c.Items[i].Item); c.Reveal[i] = acc; } }   // 귀한 것일수록 찾는 데 오래 걸린다
    }
    public void Close() { if (!Visible) return; Visible = false; Cont = null; tip.Cur = null; if (Raid.Me != null && !Raid.Me.Done) Input.MouseMode = Input.MouseModeEnum.Captured; }
    public bool TakeAll()   // 하나라도 담으려 했으면 true
    {
        var c = Cont; if (c == null) return false; bool any = false; var sim = Raid.Me.Bag.Clone(); var simS = Raid.Me.Safe.Clone();
        for (int i = 0; i < c.Items.Length; i++)
        {
            var st = c.Items[i]; if (st == null || c.Reveal[i] > 0) continue;
            int left = sim.Add(st.Clone()); if (left > 0 && Items.SafeOk(st.Item)) left = simS.Add(new Stack { Item = st.Item, N = left, Lv = st.Lv });
            if (left > 0) { Raid.Hud.Warn("가방에 자리가 없다"); continue; }
            Main.Net.ReqTake(c.Id, i); any = true;
        }
        return any;
    }
    void BagClick(Stack st, MouseButton b)
    {
        if (st == null || b != MouseButton.Right) return; var me = Raid.Me;
        if (st.Item == Items.Kit) me.UseKit();
        else { Raid.Hud.Msg($"내려놓음: {Items.Name(st)} x{st.N}"); Main.Net.ReqDrop(me.GlobalPosition, new[] { st.Item }, new[] { st.N }); me.Bag.Remove(st); me.Safe.Remove(st); }   // 버린 것은 바닥에 남는다
        tip.Cur = null;
    }
    public override void _Process(double d)
    {
        if (!Visible) return; var vs = GetViewportRect().Size;
        if (Cont != null) { for (int i = 0; i < Cont.Reveal.Length; i++) if (Cont.Reveal[i] > 0) Cont.Reveal[i] -= (float)d; cont.Title = Raid.ContNames[Cont.Kind] + (Cont.Reveal.Any(r => r > 0) ? "  수색 중..." : ""); }
        cont.Visible = Cont != null;
        bag.Position = new Vector2(vs.X * .53f, vs.Y * .2f); safe.Position = bag.Position + new Vector2(bag.Need().X + 24, 0); cont.Position = new Vector2(vs.X * .47f - cont.Need().X, vs.Y * .2f);
        QueueRedraw();
    }
    public override void _Draw()
    {
        var vs = GetViewportRect().Size; var me = Raid.Me;
        DrawRect(new Rect2(vs.X * .16f, vs.Y * .13f, vs.X * .68f, vs.Y * .7f), new Color(.02f, .03f, .04f, .82f));
        float bw = me.Bag.Weight + me.Safe.Weight, r = me.L.Ratio(bw);
        DrawString(font, new Vector2(vs.X * .53f, vs.Y * .2f - 12), $"무게 {me.L.Weight + bw:0.0} / 적재 {me.L.Load:0}   칸 {me.Bag.Cells}/{me.Bag.W * me.Bag.H}   {(r > 1 ? "과적: 느려지고 EN을 더 먹는다" : "")}", HorizontalAlignment.Left, -1, 14, r > 1 ? new Color(1, .4f, .3f) : new Color(.8f, .8f, .8f));
        string hint = Cont != null ? "상자: 좌클릭 한 칸씩 담기   C: 모두 담기, 한 번 더 C: 닫기   |   가방: 끌어서 옮기기(끄는 중 R 회전)   Tab/Esc: 닫기" : "끌어서 옮기기(끄는 중 R: 돌리기, 같은 재료 위에 놓으면 쌓임)   우클릭: 사용/내려놓기   금색 = 죽어도 남는 안전 주머니   Tab·C: 닫기";
        DrawString(font, new Vector2(vs.X * .16f, vs.Y * .83f - 14), hint, HorizontalAlignment.Center, vs.X * .68f, 15, new Color(1, 1, .7f));
    }
}

public partial class Hud : Control
{
    public Raid Raid; public BagUi Bag; readonly List<(string s, float t)> msgs = new(); readonly List<(Stack st, float t)> picks = new();
    readonly List<(Vector3 p, string s, Color c, float t)> nums = new();
    readonly List<(Vector3 p, float t)> hurts = new();
    public void HurtFrom(Vector3 src) { hurts.Add((src, .9f)); if (hurts.Count > 8) hurts.RemoveAt(0); }
    float hitT, kick, age, warnT, bannerT; bool hitWeak; string warn = "", banner = "", bannerSub = ""; Button back; Font font;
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
        SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; font = ThemeDB.FallbackFont;
        Bag = new BagUi { Raid = Raid }; AddChild(Bag);
        back = new Button { Text = "대기실로 돌아가기", Visible = false, CustomMinimumSize = new Vector2(320, 60) };
        back.AddThemeFontSizeOverride("font_size", 24); AddChild(back);
        back.Pressed += () => Main.I.ShowHub();
    }
    public override void _Process(double d)
    {
        float dt = (float)d; age += dt; hitT -= dt; dodgeT -= dt; arT -= dt; warnT -= dt; bannerT -= dt; kick = Mathf.Max(0, kick - dt * 3);
        for (int i = msgs.Count - 1; i >= 0; i--) { msgs[i] = (msgs[i].s, msgs[i].t - dt); if (msgs[i].t <= 0) msgs.RemoveAt(i); }
        for (int i = hurts.Count - 1; i >= 0; i--) { hurts[i] = (hurts[i].p, hurts[i].t - dt); if (hurts[i].t <= 0) hurts.RemoveAt(i); }
        for (int i = picks.Count - 1; i >= 0; i--) { picks[i] = (picks[i].st, picks[i].t - dt); if (picks[i].t <= 0) picks.RemoveAt(i); }
        for (int i = nums.Count - 1; i >= 0; i--) { var n = nums[i]; nums[i] = (n.p + Vector3.Up * dt * 1.5f, n.s, n.c, n.t - dt); if (n.t <= 0) nums.RemoveAt(i); }
        var me = Raid.Me; bool showBack = me != null && me.Done && Raid.AllDone;
        var vs = GetViewportRect().Size; back.Visible = showBack; back.Position = new Vector2(vs.X / 2 - 160, vs.Y * .76f);
        QueueRedraw();
    }
    // 롤 스킬칸처럼 화면 아래 가운데에 무기·기술 칸을 늘어놓고, 칸마다 누를 키를 적는다
    void SkillBar(Player me, float cx, float H)
    {
        const float sz = 62, gap = 14, top = 112 + sz;   // 칸 윗변 = H - top
        var white = Colors.White; var dim = new Color(.55f, .55f, .55f);
        string Cdt(float c) => c >= 10 ? $"{c:0}" : $"{c:0.0}";
        var slots = new List<(string key, string name, int part, string sub, float cd, bool off)>();
        string[] hk = { "좌클릭", "F" };
        for (int h = 0; h < 2; h++)
        {
            var hs = me.Hands[h]; int pid = Array.IndexOf(Db.Parts, me.L.D[5 + h]);
            if (hs.W == null) { slots.Add((hk[h], "없음", -1, "", 0, true)); continue; }
            string sub = hs.Charge > 0 ? $"충전 {hs.Charge / hs.W.ChargeTime * 100:0}%" : hs.Gun || hs.W.Saw ? (hs.W.HeatPer > 0 ? (hs.Overheat ? "과열" : $"열 {hs.Heat:0}%") : hs.ReloadT > 0 ? "장전 중" : $"{hs.Mag}/{hs.W.Mag}") : "근접";
            slots.Add((hk[h], hs.W.Name, pid, sub, hs.Gun ? (hs.ReloadT > 0 ? hs.ReloadT : 0) : hs.Cd, hs.Overheat));
        }
        string[] sk = { "E", "Q" };
        for (int k = 0; k < 2; k++) { var w = me.Shoulder(k); int pid = Array.IndexOf(Db.Parts, me.L.D[7 + k]); string ss = me.LcT[k] >= 0 ? "충전" : me.ShieldT[k] > 0 ? $"방어 {me.ShieldT[k]:0.0}" : me.DroneT[k] > 0 ? $"드론 {me.DroneT[k]:0}" : ""; slots.Add((sk[k], w != null ? w.Name : "없음", w != null ? pid : -1, ss, w != null ? me.CdS[k] : 0, w == null)); }
        int kits = me.Bag.Count(Items.Kit) + me.Safe.Count(Items.Kit);
        bool passive = me.L.Expansion == 40;
        slots.Add(("G", Db.Parts[me.L.Expansion].Name, -2, passive ? (me.PulseLeft > 0 ? "대기" : "사용됨") : $"x{me.PulseLeft}", passive ? 0 : me.CdG, me.PulseLeft <= 0));
        slots.Add(("T", "수리 키트", -3, $"x{kits}", 0, kits <= 0));
        float total = slots.Count * sz + (slots.Count - 1) * gap + 14, x = cx - total / 2, y = H - top;
        DrawRect(new Rect2(x - 8, y - 22, total + 16, sz + 30), new Color(0, 0, 0, .45f));
        for (int i = 0; i < slots.Count; i++)
        {
            if (i == 4) x += 14;   // 무기 넷 | 기술 셋 사이를 조금 띄운다
            var (key, name, part, sub, cd, off) = slots[i]; var r = new Rect2(x, y, sz, sz);
            DrawRect(r, new Color(.08f, .1f, .13f, .9f));
            if (part >= 0) { var t = IconCache.Get(part); if (t != null) DrawTextureRect(t, r.Grow(-3), false, off ? new Color(1, 1, 1, .35f) : Colors.White); }
            else if (part == -2) { DrawArc(r.GetCenter(), 17, 0, Mathf.Tau, 24, new Color(.5f, .9f, 1), 3); DrawArc(r.GetCenter(), 8, 0, Mathf.Tau, 16, new Color(.5f, .9f, 1), 2); }
            else if (part == -3) { DrawRect(new Rect2(r.GetCenter() - new Vector2(5, 16), new Vector2(10, 32)), new Color(.3f, .9f, .5f)); DrawRect(new Rect2(r.GetCenter() - new Vector2(16, 5), new Vector2(32, 10)), new Color(.3f, .9f, .5f)); }
            else if (part == -4) { DrawArc(r.GetCenter(), 15, -.6f, 4.4f, 20, new Color(1, .85f, .5f), 3); DrawLine(r.GetCenter() + new Vector2(15, -9), r.GetCenter() + new Vector2(15, 2), new Color(1, .85f, .5f), 3); }
            if (cd > 0) { DrawRect(r, new Color(0, 0, 0, .6f)); Txt(Cdt(cd), x, y + sz / 2 + 8, 20, white, HorizontalAlignment.Center, sz); }
            DrawRect(r, off ? new Color(.3f, .3f, .3f) : cd > 0 ? new Color(.4f, .4f, .45f) : new Color(.55f, .75f, .9f), false, 2);
            // 키 이름: 칸 위 가운데 노란 딱지
            float kw = key.Length > 1 ? 44 : 22; DrawRect(new Rect2(x + sz / 2 - kw / 2, y - 18, kw, 17), new Color(.95f, .78f, .25f));
            Txt(key, x + sz / 2 - kw / 2, y - 4, 13, new Color(.1f, .08f, .05f), HorizontalAlignment.Center, kw);
            if (sub != "") Txt(sub, x + 2, y + sz - 4, 12, off ? new Color(1, .4f, .3f) : white, HorizontalAlignment.Right, sz - 6);
            string shortName = name.Contains(' ') ? name.Substring(name.LastIndexOf(' ') + 1) : name; Txt(shortName, x - 6, y + sz + 13, 12, off ? dim : new Color(.85f, .9f, 1), HorizontalAlignment.Center, sz + 12);
            x += sz + gap;
        }
    }

    void Txt(string s, float x, float y, int size, Color c, HorizontalAlignment al = HorizontalAlignment.Left, float w = -1)
    { DrawString(font, new Vector2(x + 1, y + 1), s, al, w, size, new Color(0, 0, 0, .7f * c.A)); DrawString(font, new Vector2(x, y), s, al, w, size, c); }
    void Bar(float x, float y, float w, float h, float f, Color c)
    { DrawRect(new Rect2(x - 2, y - 2, w + 4, h + 4), new Color(0, 0, 0, .55f)); DrawRect(new Rect2(x, y, w * Mathf.Clamp(f, 0, 1), h), c); }

    // 화면 중앙 고리 위에 '어느 쪽에서 오는가'를 그린다
    float Bearing(Player me, Vector3 world)
    { var to = world - me.GlobalPosition; float a = Mathf.Atan2(to.X, -to.Z) - Mathf.Atan2(-Mathf.Sin(me.Yaw), Mathf.Cos(me.Yaw)); return Mathf.Wrap(a, -Mathf.Pi, Mathf.Pi); }
    void DirArc(Player me, Vector3 world, float r, Color c, float w, float half = .22f)
    { var vs = GetViewportRect().Size; float a = -Mathf.Pi / 2 + Bearing(me, world); DrawArc(vs / 2, r, a - half, a + half, 10, c, w); }
    void DrawMap(Player me, float W, float H)
    {
        float s = Mathf.Min(W, H) * .72f, x0 = W / 2 - s / 2, y0 = H / 2 - s / 2, k = s / 1000f; Vector2 P(float x, float z) => new Vector2(x0 + (x + 500) * k, y0 + (z + 500) * k);
        DrawRect(new Rect2(x0 - 10, y0 - 40, s + 20, s + 90), new Color(.02f, .03f, .05f, .92f));
        Txt("작전 지도   (M: 닫기)", x0, y0 - 14, 20, Colors.White);
        (Rect2 r, Color c, int z)[] zs = { (City.Tower, new Color(.3f, .5f, .7f), 1), (City.Roofs, new Color(.6f, .6f, .25f), 2), (City.Sewer, new Color(.3f, .6f, .45f), 3) };
        DrawRect(new Rect2(x0, y0, s, s), new Color(.2f, .2f, .2f, .6f));
        foreach (var (r, c, z) in zs)
        {
            var a = P(r.Position.X, r.Position.Y); var sz = r.Size * k; DrawRect(new Rect2(a, sz), c with { A = .35f }); DrawRect(new Rect2(a, sz), c, false, 2);
            Txt($"{City.ZoneNames[z]}  위험 {City.ZoneDanger[z]}/5", a.X + 6, a.Y + 20, 15, Colors.White); Txt(City.ZoneLoot[z], a.X + 6, a.Y + 38, 12, new Color(1, .9f, .6f), HorizontalAlignment.Left, sz.X - 10);
        }
        DrawCircle(P(0, 0), City.CraterR * k, new Color(.7f, .2f, .2f, .4f)); Txt("모함 분화구  위험 5/5", P(0, 0).X - 80, P(0, 0).Y, 14, Colors.White, HorizontalAlignment.Center, 160);
        foreach (var ex in Raid.Exits)
        {
            var c = ex.State == 3 ? new Color(.5f, .3f, .3f) : ex.State == 2 ? new Color(1, 1, .3f) : ex.State == 1 ? new Color(1, .6f, .2f) : new Color(.4f, 1, .5f); var p = P(ex.Pos.X, ex.Pos.Z);
            DrawRect(new Rect2(p - new Vector2(6, 6), new Vector2(12, 12)), c); Txt(ex.Name.Replace("탈출: ", "") + (ex.State == 3 ? " 마감" : ex.State == 0 ? $" {Mathf.Max(0, ex.CloseAt - Raid.Time) / 60:0.0}분" : ""), p.X + 10, p.Y + 19, 13, c);
        }
        foreach (var a in Raid.Avatars.Values) if (!a.Done) DrawCircle(P(a.GlobalPosition.X, a.GlobalPosition.Z), 5, new Color(.5f, 1, .7f));
        if (Raid.Ping.HasValue && Raid.Time - Raid.Ping.Value.t < 12) { var p = P(Raid.Ping.Value.p.X, Raid.Ping.Value.p.Z); DrawArc(p, 8, 0, Mathf.Tau, 12, new Color(.3f, .9f, 1), 2.5f); }
        var mp = P(me.GlobalPosition.X, me.GlobalPosition.Z); var f = new Vector2(-Mathf.Sin(me.Yaw), -Mathf.Cos(me.Yaw)); var rt = new Vector2(-f.Y, f.X);
        DrawColoredPolygon(new[] { mp + f * 12, mp - f * 6 + rt * 7, mp - f * 6 - rt * 7 }, Colors.White);
        Txt("흰 화살표: 나   초록 점: 동료   네모: 탈출 지점(남은 호출 시간)   하늘색 고리: 핑(V)", x0, y0 + s + 26, 14, new Color(.8f, .8f, .8f));
    }

    public override void _Draw()
    {
        var me = Raid.Me; if (me == null || me.Cam == null) return;
        var vs = GetViewportRect().Size; float W = vs.X, H = vs.Y, cx = W / 2, cy = H / 2; var cam = me.Cam; var white = Colors.White;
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
            DrawLine(new Vector2(cx - g - 8, cy), new Vector2(cx - g, cy), cc, 2); DrawLine(new Vector2(cx + g, cy), new Vector2(cx + g + 8, cy), cc, 2);
            DrawLine(new Vector2(cx, cy - g - 8), new Vector2(cx, cy - g), cc, 2); DrawLine(new Vector2(cx, cy + g), new Vector2(cx, cy + g + 8), cc, 2);
            DrawCircle(new Vector2(cx, cy), 1.5f, cc);
            if (hitT > 0) { float h = 10; foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) DrawLine(new Vector2(cx + sx * h, cy + sy * h), new Vector2(cx + sx * (h + 7), cy + sy * (h + 7)), cc, 2.5f); }
            // 조준점 둘레 고리: 왼쪽 = 좌클릭 손(오른손), 오른쪽 = F 손(왼손), 아래 = 부스트 킥. 총이면 남은 탄, 칼이면 재사용
            var cen = new Vector2(cx, cy);
            float HandFrac(HandSt hs, out bool ready)
            {
                ready = true; if (hs.W == null) return 0;
                if (hs.Blade) { ready = hs.Cd <= 0; return hs.Cd > 0 ? 1 - Mathf.Clamp(hs.Cd / hs.W.Cd, 0, 1) : 1; }
                if (hs.ReloadT > 0) { ready = false; return hs.ReloadP; }
                if (hs.W.HeatPer > 0) { ready = !hs.Overheat; return 1 - hs.Heat / 100; }
                return (float)hs.Mag / hs.W.Mag;
            }
            for (int h = 0; h < 2; h++)
            {
                var hs = me.Hands[h]; if (hs.W == null) continue;
                float fr = HandFrac(hs, out bool rd), a0 = h == 0 ? Mathf.Pi * .72f : -Mathf.Pi * .28f, a1 = h == 0 ? Mathf.Pi * 1.28f : Mathf.Pi * .28f;
                var col = !rd ? new Color(.6f, .6f, .6f) : hs.Blade ? new Color(.4f, 1, .9f) : new Color(1, .8f, .3f);
                DrawArc(cen, 30, a0, a1, 14, new Color(0, 0, 0, .4f), 4);
                if (fr > 0) { if (h == 0) DrawArc(cen, 30, a1 - (a1 - a0) * fr, a1, 14, col, 3); else DrawArc(cen, 30, a0, a0 + (a1 - a0) * fr, 14, col, 3); }
                Txt(h == 0 ? "L" : "F", h == 0 ? cx - 44 : cx + 36, cy + 5, 11, col with { A = .8f });
            }
            float fk = me.CdK > 0 ? 1 - Mathf.Clamp(me.CdK / T.KickCd, 0, 1) : 1;
            if (fk < 1) DrawArc(cen, 30, Mathf.Pi * .5f - .35f, Mathf.Pi * .5f - .35f + .7f * fk, 8, new Color(1, .6f, .3f), 3);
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
            // AP / EN
            Bar(cx - 220, H - 88, 440, 5, me.StaggerT > 0 ? 1 : me.Imp / me.L.Stability, me.StaggerT > 0 ? white : new Color(1, .7f, .1f));
            if (me.StaggerT > 0) Txt("스태거", cx - 100, H - 222, 18, white, HorizontalAlignment.Center, 200);
            Bar(cx - 220, H - 74, 440, 16, me.Ap / me.L.MaxAp, new Color(.3f, .85f, .5f)); Txt($"AP {me.Ap:0}", cx - 216, H - 61, 14, white);
            // 재생 쉴드: AP 막대 위에 겹쳐 그린다(맞으면 번쩍, 다 깎이면 빈 테두리)
            if (me.Shield > 0) DrawRect(new Rect2(cx - 220, H - 74, 440 * me.Shield / me.L.ShieldMax, 16), me.ShieldHit > 0 ? new Color(1, 1, 1, .75f) : new Color(.35f, .8f, 1, .55f));
            else DrawRect(new Rect2(cx - 220, H - 74, 440, 16), new Color(.35f, .8f, 1, .25f + .2f * Mathf.Sin(age * 10)), false, 2);
            Txt($"쉴드 {me.Shield:0}" + (me.BarrierHp > 0 ? $"   장막 {me.BarrierHp:0}" : ""), cx + 60, H - 61, 14, new Color(.6f, .9f, 1), HorizontalAlignment.Right, 156);
            Bar(cx - 220, H - 50, 440, 10, me.En / me.L.EnMax, me.Exhausted ? new Color(.9f, .2f, .2f) : new Color(.3f, .7f, 1f));
            if (me.Exhausted) Txt("EN 고갈: 착지해서 회복", cx - 100, H - 222, 16, new Color(1, .4f, .3f), HorizontalAlignment.Center, 200);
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
                else Txt($"{hs.Mag}", bx, cy + 44, 15, hs.Mag <= hs.W.Mag / 4 ? new Color(1, .5f, .3f) : white);
            }
            if (me.ChargeHand >= 0) Bar(cx - 30, cy + 34, 60, 4, me.ChargeT / me.Hands[me.ChargeHand].W.ChargeTime, new Color(.4f, 1, .9f));
            SkillBar(me, cx, H);
            if (arT > 0) Txt(arOk ? "완벽 장전!" : "장전 실패", cx - 100, cy - 90, 24, (arOk ? new Color(1, .9f, .3f) : new Color(1, .4f, .3f)) with { A = Mathf.Min(1, arT * 3) }, HorizontalAlignment.Center, 200);
            if (dodgeT > 0) Txt("회피!", cx - 100, cy - 60, 26, new Color(.5f, 1, 1, Mathf.Min(1, dodgeT * 3)), HorizontalAlignment.Center, 200);
            float ratio = me.L.Ratio(me.Bag.Weight + me.Safe.Weight); int used = me.Bag.Cells, cap = me.Bag.W * me.Bag.H;
            Txt($"{sp * 3.6f:0} km/h", W - 220, H - 110, 26, white);
            Txt($"적재 {me.L.Weight + me.Bag.Weight + me.Safe.Weight:0.0} / {me.L.Load:0}", W - 220, H - 82, 16, ratio > 1 ? new Color(1, .4f, .3f) : white);
            Txt($"가방 {used}/{cap}칸  (Tab)", W - 220, H - 60, 16, used >= cap ? new Color(1, .4f, .3f) : white);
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
            bool helpOn = Input.IsKeyPressed(Key.F1) && !Bag.Visible;
            if (!helpOn && !Bag.Visible) Txt("F1 꾹: 조작법", 24, H - 30, 14, new Color(.8f, .9f, 1, age < 20 ? .9f : .45f));
            if (helpOn)
            {
                DrawRect(new Rect2(cx - 420, H * .2f - 40, 840, 6 * 30 + 64), new Color(.02f, .03f, .05f, .9f));
                DrawRect(new Rect2(cx - 420, H * .2f - 40, 840, 3), new Color(1, .8f, .35f));
                Txt("조작법", cx - 400, H * .2f - 8, 20, new Color(1, .85f, .4f));
                string[] help = { "WASD 걷기 / Ctrl 짧게: 회피(누른 직후 0.2초 무적) / Ctrl 길게: 360도 부스트", "엄폐물 쪽으로 가며 Ctrl: 엄폐 (A·D 이동, S 나가기, W+Ctrl 넘기)", "엄폐 중 우클릭: 몸을 내밀어 조준 / 쏘기만 하면: 눈먼 사격", "Space 점프, 계속 누르면 상승 (4족: 공중에서 길게 = 호버) / Shift 그라운드 부스트 / X 퀵 턴", "좌클릭 오른손 / F 왼손 / E 오른어깨 / Q 왼어깨 (칼: 이어 누르면 연속, 길게: 찌르기)", "R 장전 / T 수리 / G 확장 기능 / C 수색·탈출 호출 / Tab 가방 / M 지도 / V 핑" };
                for (int i = 0; i < help.Length; i++) Txt(help[i], cx - 400, H * .2f + 26 + i * 30, 17, new Color(.85f, .92f, 1));
            }
        }
        float left = Mathf.Max(0, T.RaidSeconds - Raid.Time);
        Txt($"{(int)left / 60:00}:{(int)left % 60:00}", cx - 60, 36, 28, left < 180 ? new Color(1, .4f, .3f) : white, HorizontalAlignment.Center, 120);
        Txt(City.RoomAt(me.GlobalPosition) is string rm ? $"{City.ZoneNames[1]} · {rm}" : City.ZoneNames[City.Zone(me.GlobalPosition)], cx - 150, 58, 15, new Color(.8f, .8f, .8f), HorizontalAlignment.Center, 300);
        float ey = 30;
        DrawRect(new Rect2(W - 382, 10, 370, Raid.Exits.Count * 20 + 28), new Color(0, 0, 0, .45f)); Txt("탈출 지점", W - 370, 24, 12, new Color(.6f, .65f, .72f)); ey = 46;
        foreach (var ex in Raid.Exits)
        {
            int st = Raid.ExState(ex); float dist = ex.Pos.DistanceTo(me.GlobalPosition);
            float cl = Mathf.Max(0, ex.CloseAt - Raid.Time); string state = st == 0 ? (Raid.Time < ex.ReadyAt ? $"재호출 {ex.ReadyAt - Raid.Time:0}초" : $"호출 마감 {(int)cl / 60}:{(int)cl % 60:00}") : st == 1 ? $"유도 {ex.Prog:0}/{Raid.ArriveSec:0}초" : st == 2 ? $"탑승 가능! {ex.OpenLeft:0}초" : "마감";
            if (st == 1 && dist < 60) { Bar(cx - 160, 212, 320, 10, ex.Prog / Raid.ArriveSec, dist < Raid.PadR ? new Color(1, .8f, .3f) : new Color(.6f, .3f, .3f)); Txt(dist < Raid.PadR ? $"수송기 유도 중  {ex.Prog:0}/{Raid.ArriveSec:0}초" : "패드로 돌아가라! 유도가 멈췄다", cx - 200, 242, 16, new Color(1, .9f, .5f), HorizontalAlignment.Center, 400); }
            var c = st == 3 ? new Color(.6f, .4f, .4f) : st == 2 ? new Color(1, 1, .3f) : new Color(.5f, 1, .6f);
            Txt($"{ex.Name.Replace("탈출: ", "")}  {dist:0}m  {state}", W - 370, ey, 15, c); ey += 20;
            var wp = ex.Pos + Vector3.Up * 6;
            if (st != 3 && !cam.IsPositionBehind(wp)) { var p = cam.UnprojectPosition(wp); DrawCircle(p, 5, c); Txt($"{dist:0}m", p.X - 60, p.Y - 10, 14, c, HorizontalAlignment.Center, 120); }
        }
        // 나침반 띠 + 위협 단계
        {
            float cw = 520, cy0 = 68; DrawRect(new Rect2(cx - cw / 2, cy0, cw, 16), new Color(0, 0, 0, .4f));
            void Mark(float bearing, string s, Color c, int size = 13) { if (Mathf.Abs(bearing) > 1.5f) return; Txt(s, cx + bearing / 1.5f * cw / 2 - 40, cy0 + 13, size, c, HorizontalAlignment.Center, 80); }
            string[] card = { "북", "동", "남", "서" }; Vector3[] cd = { new(0, 0, -1), new(1, 0, 0), new(0, 0, 1), new(-1, 0, 0) };
            for (int i = 0; i < 4; i++) Mark(Bearing(me, me.GlobalPosition + cd[i] * 10), card[i], new Color(.8f, .8f, .8f));
            foreach (var ex in Raid.Exits) if (ex.State != 3) Mark(Bearing(me, ex.Pos), "▼", ex.State == 2 ? new Color(1, 1, .3f) : new Color(.4f, 1, .5f), 15);
            if (Raid.Ping.HasValue && Raid.Time - Raid.Ping.Value.t < 12)
            {
                var pp = Raid.Ping.Value.p; Mark(Bearing(me, pp), "◆", new Color(.3f, .9f, 1), 15);
                if (!cam.IsPositionBehind(pp)) { var sp2 = cam.UnprojectPosition(pp); DrawArc(sp2, 9, 0, Mathf.Tau, 12, new Color(.3f, .9f, 1), 2.5f); Txt($"핑 {pp.DistanceTo(me.GlobalPosition):0}m", sp2.X - 60, sp2.Y - 14, 14, new Color(.3f, .9f, 1), HorizontalAlignment.Center, 120); }
            }
            int th = (int)(Raid.Time / Raid.HuntEvery); float nh = Raid.HuntEvery - Raid.Time % Raid.HuntEvery;
            Txt($"위협 단계 {th}   다음 추적대 {(int)nh / 60}:{(int)nh % 60:00}", cx - 150, 104, 13, th >= 3 ? new Color(1, .5f, .4f) : new Color(.8f, .8f, .8f), HorizontalAlignment.Center, 300);
        }
        if (me.Done && me.Spectating != null && !Raid.AllDone) Txt($"관전 중: {Main.Net.Players.GetValueOrDefault(me.Spectating.Peer, "동료")}", cx - 200, H - 60, 22, new Color(.6f, 1, .7f), HorizontalAlignment.Center, 400);
        if (Raid.MapOpen && !me.Done) DrawMap(me, W, H);
        float ty = 30;
        foreach (var a in Raid.Avatars.Values)
        { Txt($"{Main.Net.Players.GetValueOrDefault(a.Peer, "동료")}  {(a.Done ? "종료" : a.Downed ? "쓰러짐!" : $"{a.GlobalPosition.DistanceTo(me.GlobalPosition):0}m")}", 24, ty, 16, a.Downed ? new Color(1, .5f, .4f) : new Color(.6f, 1, .7f)); ty += 22; }
        for (int i = 0; i < msgs.Count; i++) Txt(msgs[i].s, cx - 300, H * .3f + i * 24, 17, new Color(1, 1, 1, Mathf.Min(1, msgs[i].t)), HorizontalAlignment.Center, 600);
        if (me.Done)
        {
            DrawRect(new Rect2(cx - 380, H * .14f, 760, H * .6f), new Color(0, 0, 0, .8f));
            var lines = Main.I.LastResult.Split('\n');
            for (int i = 0; i < lines.Length && i < 18; i++) Txt(lines[i].TrimEnd(), cx - 340, H * .14f + 56 + i * 26, i == 0 ? 30 : 17, i == 0 ? new Color(1, 1, .6f) : white);
            if (!Raid.AllDone) Txt("동료의 귀환을 기다리는 중...", cx - 300, H * .76f + 30, 20, white, HorizontalAlignment.Center, 600);
        }
    }
}
