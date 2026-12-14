using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// 칸 그리드: 가방·상자·창고가 모두 이걸 쓴다
public partial class InvGrid : Control
{
    public Func<Stack[]> Src; public int Cols = 4, Selected = -1, SafeIdx = -1, Hover = -1; public float Cell = 66; public string Title = "";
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
            bool safe = i == SafeIdx; var st = s[i];
            if (st != null && (Hidden?.Invoke(i) ?? false)) { DrawRect(r.Grow(-8), new Color(.2f, .2f, .22f)); DrawString(font, r.Position + new Vector2(0, Cell * .6f), "?", HorizontalAlignment.Center, r.Size.X, 24, new Color(.6f, .6f, .6f)); st = null; }
            else if (st != null)
            {
                var rc = Items.RarCol[Items.Rar(st.Item)];
                DrawRect(r, new Color(rc.R, rc.G, rc.B, .18f));
                var ic = r.Grow(-12); ic.Size = new Vector2(ic.Size.X, ic.Size.Y - 10);
                if (Items.IsPart(st.Item)) { DrawRect(ic, Items.Col(st.Item)); DrawRect(ic, new Color(0, 0, 0, .5f), false, 2); DrawString(font, ic.Position + new Vector2(2, 14), Db.SlotNames[(int)Items.Part(st.Item).Slot], HorizontalAlignment.Left, -1, 11, Colors.Black); }
                else DrawCircle(ic.GetCenter(), ic.Size.Y * .5f, Items.Col(st.Item));
                string nm = Items.Name(st); if (nm.Length > 6) nm = nm.Substring(0, 6);
                DrawString(font, new Vector2(r.Position.X + 2, r.End.Y - 3), nm, HorizontalAlignment.Left, r.Size.X - 4, 11, Colors.White);
                if (st.N > 1) DrawString(font, new Vector2(r.Position.X, r.Position.Y + 13), "x" + st.N, HorizontalAlignment.Right, r.Size.X - 3, 13, Colors.White);
                DrawRect(r, rc, false, 2);
            }
            else DrawRect(r, new Color(.3f, .3f, .33f, .6f), false, 1);
            if (safe) { DrawRect(r, new Color(1, .8f, .2f), false, 3); if (st == null) DrawString(font, r.Position + new Vector2(0, Cell * .55f), "안전", HorizontalAlignment.Center, r.Size.X, 13, new Color(1, .8f, .2f)); }
            if (i == Selected) DrawRect(r.Grow(2), Colors.White, false, 3);
            else if (i == Hover) DrawRect(r, new Color(1, 1, 1, .7f), false, 2);
        }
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
        if (Cur == null) return; var p = GetLocalMousePosition() + new Vector2(18, 10); var vs = GetViewportRect().Size;
        bool wp = Items.IsPart(Cur.Item) && Items.Part(Cur.Item).Wpn != Wpn.None; float th = wp ? 190 : 130, tw = wp ? 430 : 300;
        if (p.X + tw > vs.X) p.X -= tw + 30; if (p.Y + th > vs.Y) p.Y -= th + 10;
        int rar = Items.Rar(Cur.Item);
        DrawRect(new Rect2(p, new Vector2(tw, th)), new Color(.04f, .05f, .07f, .96f)); DrawRect(new Rect2(p, new Vector2(tw, th)), Items.RarCol[rar], false, 2);
        DrawString(font, p + new Vector2(10, 24), Items.Name(Cur), HorizontalAlignment.Left, 280, 18, Items.RarCol[rar]);
        DrawString(font, p + new Vector2(10, 46), $"{Items.RarName[rar]}   무게 {Items.Wt(Cur.Item) * Cur.N:0.0}   가치 {Items.Val(Cur) * Cur.N}", HorizontalAlignment.Left, 280, 14, Colors.White);
        DrawMultilineString(font, p + new Vector2(10, 68), Items.Desc(Cur.Item) + (Extra != "" ? "\n" + Extra : "") + (!Items.IsPart(Cur.Item) && Main.I.Raid == null ? $"\n창고 보유: {Main.S.StashInv.Count(Cur.Item)}개" : ""), HorizontalAlignment.Left, tw - 20, 13, 8, new Color(.8f, .8f, .8f));
    }
}

// 출격 중 가방/수색 화면. 열려 있는 동안에도 세상은 멈추지 않는다
public partial class BagUi : Control
{
    public Raid Raid; public Raid.Cont Cont; InvGrid bag, cont; Tip tip; Font font;
    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Visible = false; font = ThemeDB.FallbackFont;
        tip = new Tip();
        bag = new InvGrid { Src = () => Raid.Me.Bag.S, Cols = 4, SafeIdx = 0, Title = "가방", Tip = tip, Clicked = BagClick };
        cont = new InvGrid { Src = () => Cont?.Items ?? Array.Empty<Stack>(), Cols = 4, Tip = tip, Hidden = i => Cont != null && Cont.Reveal[i] > 0, Clicked = (i, b) => { if (b == MouseButton.Left && Cont != null) Raid.TryTake(Cont, i); } };
        AddChild(bag); AddChild(cont); AddChild(tip); tip.SetAnchorsPreset(LayoutPreset.FullRect);
    }
    public void Open(Raid.Cont c)
    {
        Cont = c; Visible = true; bag.Selected = -1; Input.MouseMode = Input.MouseModeEnum.Visible;
        if (c != null && !c.Searched) { c.Searched = true; float acc = 0; for (int i = 0; i < c.Reveal.Length; i++) { if (c.Items[i] != null) acc += Items.SearchTime(c.Items[i].Item); c.Reveal[i] = acc; } }   // 귀한 것일수록 찾는 데 오래 걸린다
    }
    public void Close() { if (!Visible) return; Visible = false; Cont = null; tip.Cur = null; if (Raid.Me != null && !Raid.Me.Done) Input.MouseMode = Input.MouseModeEnum.Captured; }
    public void TakeAll()
    {
        var c = Cont; if (c == null) return; var sim = new Inv(0) { S = Raid.Me.Bag.S.Select(s => s?.Clone()).ToArray() };
        for (int i = 0; i < c.Items.Length; i++)
        {
            var st = c.Items[i]; if (st == null || c.Reveal[i] > 0) continue;
            if (sim.Add(st.Clone(), 1) > 0) { Raid.Hud.Warn("가방이 가득 찼다"); break; }
            Main.Net.ReqTake(c.Id, i);
        }
        if (c.Empty) Close();
    }
    void BagClick(int i, MouseButton b)
    {
        var s = Raid.Me.Bag.S;
        if (b == MouseButton.Left)
        {
            if (bag.Selected < 0) { if (s[i] != null) bag.Selected = i; return; }
            int a = bag.Selected; bag.Selected = -1; if (a == i) return;
            if ((i == 0 && s[a] != null && !Items.SafeOk(s[a].Item)) || (a == 0 && s[i] != null && !Items.SafeOk(s[i].Item))) { Raid.Hud.Warn("안전 주머니에는 희귀 등급까지만 넣을 수 있다"); return; }
            if (s[a] != null && s[i] != null && s[a].Item == s[i].Item && Items.Max(s[i].Item) > 1) { int k = Math.Min(s[a].N, Items.Max(s[i].Item) - s[i].N); s[i].N += k; s[a].N -= k; if (s[a].N <= 0) s[a] = null; }
            else (s[a], s[i]) = (s[i], s[a]);
        }
        else if (b == MouseButton.Right && s[i] != null)
        {
            if (s[i].Item == Items.Kit) Raid.Me.UseKit();
            else { Raid.Hud.Msg($"내려놓음: {Items.Name(s[i])} x{s[i].N}"); Main.Net.ReqDrop(Raid.Me.GlobalPosition, new[] { s[i].Item }, new[] { s[i].N }); s[i] = null; }   // 버린 것은 바닥에 남는다
            bag.Selected = -1; tip.Cur = null;
        }
    }
    public override void _Process(double d)
    {
        if (!Visible) return; var vs = GetViewportRect().Size;
        if (Cont != null) { for (int i = 0; i < Cont.Reveal.Length; i++) if (Cont.Reveal[i] > 0) Cont.Reveal[i] -= (float)d; cont.Title = Raid.ContNames[Cont.Kind] + (Cont.Reveal.Any(r => r > 0) ? "  수색 중..." : ""); }
        cont.Visible = Cont != null;
        bag.Position = new Vector2(vs.X * .56f, vs.Y * .2f); cont.Position = new Vector2(vs.X * .44f - cont.Need().X, vs.Y * .2f);
        QueueRedraw();
    }
    public override void _Draw()
    {
        var vs = GetViewportRect().Size; var me = Raid.Me;
        DrawRect(new Rect2(vs.X * .2f, vs.Y * .13f, vs.X * .6f, vs.Y * .68f), new Color(.02f, .03f, .04f, .82f));
        float r = me.L.Ratio(me.Bag.Weight);
        DrawString(font, new Vector2(vs.X * .56f, vs.Y * .2f - 12), $"무게 {me.L.Weight + me.Bag.Weight:0.0} / 적재 {me.L.Load:0}   {(r > 1 ? "과적: 느려지고 EN을 더 먹는다" : "")}", HorizontalAlignment.Left, -1, 14, r > 1 ? new Color(1, .4f, .3f) : new Color(.8f, .8f, .8f));
        string hint = Cont != null ? "좌클릭: 한 칸씩 담기   F: 보이는 것 모두 담기   Tab/Esc: 닫기" : "좌클릭 두 번: 칸 옮기기(금색 칸 = 죽어도 남는 안전 주머니)   우클릭: 사용/내려놓기   Tab: 닫기";
        DrawString(font, new Vector2(vs.X * .2f, vs.Y * .81f - 14), hint, HorizontalAlignment.Center, vs.X * .6f, 15, new Color(1, 1, .7f));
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
        float dt = (float)d; age += dt; hitT -= dt; warnT -= dt; bannerT -= dt; kick = Mathf.Max(0, kick - dt * 3);
        for (int i = msgs.Count - 1; i >= 0; i--) { msgs[i] = (msgs[i].s, msgs[i].t - dt); if (msgs[i].t <= 0) msgs.RemoveAt(i); }
        for (int i = hurts.Count - 1; i >= 0; i--) { hurts[i] = (hurts[i].p, hurts[i].t - dt); if (hurts[i].t <= 0) hurts.RemoveAt(i); }
        for (int i = picks.Count - 1; i >= 0; i--) { picks[i] = (picks[i].st, picks[i].t - dt); if (picks[i].t <= 0) picks.RemoveAt(i); }
        for (int i = nums.Count - 1; i >= 0; i--) { var n = nums[i]; nums[i] = (n.p + Vector3.Up * dt * 1.5f, n.s, n.c, n.t - dt); if (n.t <= 0) nums.RemoveAt(i); }
        var me = Raid.Me; bool showBack = me != null && me.Done && Raid.AllDone;
        var vs = GetViewportRect().Size; back.Visible = showBack; back.Position = new Vector2(vs.X / 2 - 160, vs.Y * .76f);
        QueueRedraw();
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
            // 조준점 둘레의 재사용 고리: 왼쪽 = E 근접, 오른쪽 = Q 등 무기, 아래 = 부스트 킥
            var cen = new Vector2(cx, cy); float fe = me.CdL > 0 ? 1 - Mathf.Clamp(me.CdL / me.WL.Cd, 0, 1) : 1, fq = me.CdB > 0 ? 1 - Mathf.Clamp(me.CdB / me.WB.Cd, 0, 1) : 1, fk = me.CdK > 0 ? 1 - Mathf.Clamp(me.CdK / T.KickCd, 0, 1) : 1;
            DrawArc(cen, 30, Mathf.Pi * .72f, Mathf.Pi * 1.28f, 14, new Color(0, 0, 0, .4f), 4); DrawArc(cen, 30, Mathf.Pi * 1.28f - Mathf.Pi * .56f * fe, Mathf.Pi * 1.28f, 14, fe >= 1 ? new Color(.4f, 1, .9f) : new Color(.6f, .6f, .6f), 3);
            DrawArc(cen, 30, -Mathf.Pi * .28f, Mathf.Pi * .28f, 14, new Color(0, 0, 0, .4f), 4); DrawArc(cen, 30, Mathf.Pi * .28f - Mathf.Pi * .56f * fq, Mathf.Pi * .28f, 14, fq >= 1 ? new Color(1, .8f, .3f) : new Color(.6f, .6f, .6f), 3);
            if (fk < 1) DrawArc(cen, 30, Mathf.Pi * .5f - .35f, Mathf.Pi * .5f - .35f + .7f * fk, 8, new Color(1, .6f, .3f), 3);
            // 위협 고리: 빨강 = 30m 안의 유도 미사일, 노랑 = 나를 겨눈 레이저·주포, 붉은 쐐기 = 방금 맞은 방향
            bool aimed = false;
            foreach (var p in Raid.EProjs)
            {
                if (p.Homing && p.TargetPeer == Main.Net.MyId) { float dd = p.GlobalPosition.DistanceTo(me.Center); if (dd < 30) DirArc(me, p.GlobalPosition, 120, new Color(1, .2f, .2f, .9f), dd < 12 ? 8 : 4, .16f); }
                else if (p.Aimed) { aimed = true; DirArc(me, p.GlobalPosition, 132, new Color(1, .9f, .2f, .5f + .5f * Mathf.Sin(age * 30)), 5, .3f); }
            }
            if (aimed) Txt("조준당함: 선이 굵어지는 순간 Shift", cx - 200, cy - 170, 18, new Color(1, .9f, .2f), HorizontalAlignment.Center, 400);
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
                Txt(t.Staggered ? "스태거! 직격 보정: 지금 E 근접" : weak.Length > 0 ? "약점: " + string.Join(", ", weak) : "", cx - bw / 2, by + 40, 14, t.Staggered ? white : new Color(1, .8f, .2f), HorizontalAlignment.Center, bw);
                foreach (var p in t.Parts) if (p.Kind != 0 && !p.Broken && !cam.IsPositionBehind(p.Area.GlobalPosition)) DrawArc(cam.UnprojectPosition(p.Area.GlobalPosition), 7, 0, Mathf.Tau, 12, new Color(1, .8f, .2f, .8f), 1.5f);
            }
            // AP / EN
            Bar(cx - 220, H - 88, 440, 5, me.StaggerT > 0 ? 1 : me.Imp / me.L.Stability, me.StaggerT > 0 ? white : new Color(1, .7f, .1f));
            if (me.StaggerT > 0) Txt("스태거", cx - 100, H - 96, 18, white, HorizontalAlignment.Center, 200);
            Bar(cx - 220, H - 74, 440, 16, me.Ap / me.L.MaxAp, new Color(.3f, .85f, .5f)); Txt($"AP {me.Ap:0}", cx - 216, H - 61, 14, white);
            Bar(cx - 220, H - 50, 440, 10, me.En / me.L.EnMax, me.Exhausted ? new Color(.9f, .2f, .2f) : new Color(.3f, .7f, 1f));
            if (me.Exhausted) Txt("EN 고갈: 착지해서 회복", cx - 100, H - 104, 16, new Color(1, .4f, .3f), HorizontalAlignment.Center, 200);
            float y = H - 128;
            if (me.Aiming) { var wd = me.WR; float dist = me.Target != null && me.TargetT > 2.3f ? me.Target.Aim.DistanceTo(me.Center) : -1; if (dist > 0) { float k = me.L.AimRange / 140f; Txt(dist <= wd.Ideal * k ? $"{dist:0}m 이상 거리" : dist <= wd.Eff * k ? $"{dist:0}m 유효" : $"{dist:0}m 도탄", cx - 60, cy - 30, 14, dist <= wd.Ideal * k ? new Color(.5f, 1, .6f) : dist <= wd.Eff * k ? new Color(1, .9f, .4f) : new Color(.6f, .6f, .6f), HorizontalAlignment.Center, 120); } }
            string Cd(float c) => c > 0 ? $"  [{c:0.0}]" : "  준비";
            var wr = me.WR; string ammo = wr.HeatPer > 0 ? (me.Overheat ? "과열!" : $"열 {me.Heat:0}%") : me.ReloadT > 0 ? $"장전 {me.ReloadT:0.0}" : $"{me.Mag}/{wr.Mag}";
            Txt($"좌클릭  {wr.Name}   {ammo}", 24, y, 16, me.ReloadT > 0 || me.Overheat ? new Color(1, .6f, .3f) : white); y += 22;
            if (wr.HeatPer > 0) Bar(cx + 40, cy + 34, 60, 4, me.Heat / 100, me.Overheat ? new Color(1, .2f, .2f) : new Color(1, .7f, .2f));
            else if (me.ReloadT > 0) Bar(cx + 40, cy + 34, 60, 4, 1 - me.ReloadT / wr.Reload, new Color(1, .8f, .4f));
            else Txt($"{me.Mag}", cx + 40, cy + 44, 15, me.Mag <= wr.Mag / 4 ? new Color(1, .5f, .3f) : white);
            Txt($"E  {me.WL.Name}{Cd(me.CdL)}   (전진 {me.WL.Lunge:0.0}m)", 24, y, 16, me.CdL > 0 ? new Color(.6f, .6f, .6f) : white); y += 22;
            if (me.ChargeT > 0) Bar(cx - 30, cy + 34, 60, 4, me.ChargeT / me.WL.ChargeTime, new Color(.4f, 1, .9f));
            Txt($"Q  {me.WB.Name}{Cd(me.CdB)}", 24, y, 16, me.CdB > 0 ? new Color(.6f, .6f, .6f) : white); y += 22;
            Txt($"G  어설트 펄스{Cd(me.CdG)}", 24, y, 16, me.CdG > 0 ? new Color(.6f, .6f, .6f) : white); y += 22;
            Txt($"R  수리 키트 x{me.Bag.Count(Items.Kit)}", 24, y, 16, white);
            float ratio = me.L.Ratio(me.Bag.Weight); int used = me.Bag.S.Count(s => s != null);
            Txt($"{sp * 3.6f:0} km/h", W - 220, H - 110, 26, white);
            Txt($"적재 {me.L.Weight + me.Bag.Weight:0.0} / {me.L.Load:0}", W - 220, H - 82, 16, ratio > 1 ? new Color(1, .4f, .3f) : white);
            Txt($"가방 {used}/{me.Bag.S.Length}칸  (Tab)", W - 220, H - 60, 16, used >= me.Bag.S.Length ? new Color(1, .4f, .3f) : white);
            for (int i = 0; i < picks.Count; i++) { var st = picks[i].st; Txt($"+ {Items.Name(st)} x{st.N}", W - 300, H - 160 - i * 22, 16, Items.RarCol[Items.Rar(st.Item)] with { A = Mathf.Min(1, picks[i].t) }); }
            if (Raid.Prompt != "" && !Bag.Visible) { Txt(Raid.Prompt, cx - 300, H - 120, 20, new Color(1, 1, .6f), HorizontalAlignment.Center, 600); if (Raid.Progress > 0) Bar(cx - 100, H - 108, 200, 6, Raid.Progress, new Color(1, 1, .6f)); }
            if (me.InCover) Txt(me.CoverLow ? "엄폐 중  |  우클릭: 일어서서 조준   W+Space: 넘기   S: 나가기" : me.AtEdge ? "엄폐 중(모서리)  |  우클릭: 몸을 내밀어 조준   S: 나가기" : "엄폐 중  |  A·D로 모서리까지 이동   S: 나가기", cx - 300, H - 150, 15, new Color(.6f, 1, .9f), HorizontalAlignment.Center, 600);
            else if (me.CoverAhead && Raid.Prompt == "") Txt("Space: 엄폐", cx - 100, H - 150, 16, new Color(.6f, 1, .9f), HorizontalAlignment.Center, 200);
            if (warnT > 0) Txt(warn, cx - 300, cy + 90, 22, new Color(1, .35f, .3f, Mathf.Min(1, warnT * 2)), HorizontalAlignment.Center, 600);
            if (City.Zone(me.GlobalPosition) == 2 && me.GlobalPosition.Y < City.HazeY - 1) Txt("부식 안개! 지붕 위로 올라가라", cx - 300, cy + 60, 24, new Color(.9f, 1, .3f), HorizontalAlignment.Center, 600);
            if (me.Downed) Txt($"쓰러짐: 동료가 F로 소생시킬 수 있다 ({me.DownT:0}초)", cx - 300, cy - 80, 26, new Color(1, .5f, .4f), HorizontalAlignment.Center, 600);
            if (bannerT > 0 && !Bag.Visible) { float a = Mathf.Min(1, bannerT); Txt(banner, cx - 400, H * .22f, 36, new Color(1, 1, 1, a), HorizontalAlignment.Center, 800); Txt(bannerSub, cx - 400, H * .22f + 30, 17, new Color(1, .9f, .6f, a), HorizontalAlignment.Center, 800); }
            if (age < 25 && !Bag.Visible)
            {
                string[] help = { "WASD 걷기 / Shift 길게: 달리기 / Shift 짧게: 퀵 부스트(회피)", "엄폐물 쪽으로 가며 Space: 엄폐 (A·D 이동, S 나가기, W+Space 넘기)", "엄폐 중 우클릭: 몸을 내밀어 조준 / 좌클릭만: 눈먼 사격", "Space 점프, 공중에서 길게: 점프 부스터 / Ctrl+WASD 어설트 부스트(전방향)", "E 베기(이어 누르면 연속, 길게: 찌르기) / Q 등 무기 / G 펄스", "M 지도 / V 핑 / F 수색·탈출 호출 / Tab 가방 / R 수리" };
                for (int i = 0; i < help.Length; i++) Txt(help[i], 24, 150 + i * 22, 15, new Color(.8f, .9f, 1));
            }
        }
        float left = Mathf.Max(0, T.RaidSeconds - Raid.Time);
        Txt($"{(int)left / 60:00}:{(int)left % 60:00}", cx - 60, 36, 28, left < 180 ? new Color(1, .4f, .3f) : white, HorizontalAlignment.Center, 120);
        Txt(City.ZoneNames[City.Zone(me.GlobalPosition)], cx - 100, 58, 15, new Color(.8f, .8f, .8f), HorizontalAlignment.Center, 200);
        float ey = 30;
        foreach (var ex in Raid.Exits)
        {
            int st = Raid.ExState(ex); float dist = ex.Pos.DistanceTo(me.GlobalPosition);
            float cl = Mathf.Max(0, ex.CloseAt - Raid.Time); string state = st == 0 ? (Raid.Time < ex.ReadyAt ? $"재호출 {ex.ReadyAt - Raid.Time:0}초" : $"호출 마감 {(int)cl / 60}:{(int)cl % 60:00}") : st == 1 ? $"유도 {ex.Prog:0}/{Raid.ArriveSec:0}초" : st == 2 ? $"탑승 가능! {ex.OpenLeft:0}초" : "마감";
            if (st == 1 && dist < 60) { Bar(cx - 160, 212, 320, 10, ex.Prog / Raid.ArriveSec, dist < Raid.PadR ? new Color(1, .8f, .3f) : new Color(.6f, .3f, .3f)); Txt(dist < Raid.PadR ? $"수송기 유도 중  {ex.Prog:0}/{Raid.ArriveSec:0}초" : "패드로 돌아가라! 유도가 멈췄다", cx - 200, 242, 16, new Color(1, .9f, .5f), HorizontalAlignment.Center, 400); }
            var c = st == 3 ? new Color(.6f, .4f, .4f) : st == 2 ? new Color(1, 1, .3f) : new Color(.5f, 1, .6f);
            Txt($"{ex.Name}  {dist:0}m  {state}", W - 330, ey, 15, c); ey += 20;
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
