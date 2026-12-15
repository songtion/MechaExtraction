using Godot;
using System;
using System.Linq;

// Field cargo stays live while open. Containers are server-owned slots, never
// moved directly into the local grid. Reveal timers also gate the detail view.
public partial class BagUi : Control
{
    public Raid Raid;
    public Raid.Cont Cont;
    GridView bag, safe;
    InvGrid cont;
    Button transfer, use, takeAll;
    Stack selected, module;
    readonly Tip tip = new();
    public override void _Ready()
    {
        Wing.Center(this);
        Visible = false;
        bag = new GridView { Src = () => Raid.Me.Bag, Tip = tip, Clicked = BagClick, Border = Wing.Rule };
        safe = new GridView { Src = () => Raid.Me.Safe, Cell = 66, Tip = tip, Clicked = BagClick,
            Accept = st => Items.SafeOk(st.Item), Border = Wing.Gold with { A = .44f } };
        cont = new InvGrid { Src = () => Cont?.Items ?? Array.Empty<Stack>(), Cols = 4, Tip = tip,
            Unrevealed = i => Cont == null || Cont.Reveal[i] > 0,
            Clicked = (i, b) => { if (b == MouseButton.Left && Cont != null) Raid.TryTake(Cont, i); } };
        AddChild(bag); AddChild(safe); AddChild(cont);
        Wing.At(this, new Rect2(1360, 828, 174, 50), "Esc    복귀", Close, false, "exit");
        takeAll = Wing.At(this, new Rect2(66, 695, 380, 52), "C     모두 담기", () => TakeAll(), true, "bag");
        transfer = Wing.At(this, new Rect2(1120, 720, 228, 52), "안전 주머니로", Transfer, true, "lock");
        use = Wing.At(this, new Rect2(1360, 720, 174, 52), "내려놓기", () => BagClick(selected, MouseButton.Right));
    }
    public void Open(Raid.Cont c)
    {
        Cont = c;
        Visible = true;
        tip.Cur = module = null;
        selected = Raid.Me.Bag.L.FirstOrDefault() ?? Raid.Me.Safe.L.FirstOrDefault();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (c != null && !c.Searched)
        {
            c.Searched = true;
            float acc = 0;
            for (int i = 0; i < c.Reveal.Length; i++)
            {
                if (c.Items[i] != null) acc += Items.SearchTime(c.Items[i].Item);
                c.Reveal[i] = acc;
            }
        }
        _Process(0);
    }
    public void Close()
    {
        if (!Visible) return;
        GridView.CancelDrag();
        Visible = false; Cont = null; tip.Cur = null;
        if (Raid.Me != null && !Raid.Me.Done) Input.MouseMode = Input.MouseModeEnum.Captured;
    }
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
    void Transfer()
    {
        if (selected == null) return;
        bool inBag = Raid.Me.Bag.L.Contains(selected);
        Grid src = inBag ? Raid.Me.Bag : Raid.Me.Safe, dst = inBag ? Raid.Me.Safe : Raid.Me.Bag;
        if (!src.L.Contains(selected) || (inBag && !Items.SafeOk(selected.Item))) return;
        if (!dst.CanAdd(selected)) { Raid.Hud.Warn("빈 공간이 부족합니다"); return; }
        int id = selected.Item;
        src.Remove(selected);
        dst.Add(selected);
        selected = dst.L.LastOrDefault(s => s.Item == id);
        tip.Cur = null;
    }
    void BagClick(Stack st, MouseButton b)
    {
        var me = Raid.Me;
        if (b == MouseButton.Left) { selected = st; return; }
        if (st == null || b != MouseButton.Right || (!me.Bag.L.Contains(st) && !me.Safe.L.Contains(st))) return;
        if (st.Item == Items.Kit)
        {
            if (!me.UseKit()) Raid.Hud.Warn("현재 수리할 수 없습니다");
        }
        else
        {
            Main.Net.ReqDrop(me.GlobalPosition, new[] { st.Item }, new[] { st.N });
            me.Bag.Remove(st); me.Safe.Remove(st);
            Raid.Hud.Warn($"{Items.Name(st)} ×{st.N} 내려놓음");
        }
        tip.Cur = null;
    }
    static readonly int[] Slots = { 5, 6, 7, 8, 11, -1 };
    static readonly string[] Keys = { "LMB", "F", "E", "Q", "G", "T" };
    static Rect2 SlotRect(int i) => new(66 + i % 2 * 196, 465 + i / 2 * 95, 186, 86);
    Stack Equipped(int i) => Slots[i] < 0 ? new Stack { Item = Items.Kit, N = Raid.Me.Bag.Count(Items.Kit) + Raid.Me.Safe.Count(Items.Kit) } : Main.S.Equip[Slots[i]];
    public override void _Process(double d)
    {
        if (!Visible) return;
        var me = Raid.Me;
        if (me.Done || me.Downed) { Close(); return; }
        if (Cont != null)
        {
            for (int i = 0; i < Cont.Reveal.Length; i++) if (Cont.Reveal[i] > 0) Cont.Reveal[i] -= (float)d;
            cont.Cell = Math.Min(95, 418f / Mathf.Max(1, Mathf.CeilToInt(Cont.Items.Length / 4f)));
        }
        cont.Position = new Vector2(66, 172);
        cont.Visible = takeAll.Visible = Cont != null;
        bag.Cell = Math.Min(96, 393f / me.Bag.H);
        bag.Position = new Vector2(536, 176);
        safe.Position = new Vector2(536, 598);
        if (selected == null || (!me.Bag.L.Contains(selected) && !me.Safe.L.Contains(selected)))
            selected = me.Bag.L.FirstOrDefault() ?? me.Safe.L.FirstOrDefault();
        bag.Selected = safe.Selected = selected;
        module = null;
        if (Cont == null)
            for (int i = 0; i < Slots.Length; i++)
                if (SlotRect(i).HasPoint(GetLocalMousePosition())) module = Equipped(i);
        transfer.Visible = use.Visible = selected != null;
        if (selected != null)
        {
            bool pocket = me.Safe.L.Contains(selected);
            transfer.Text = pocket ? "가방으로" : "안전 주머니로";
            transfer.Disabled = !pocket && !Items.SafeOk(selected.Item);
            use.Text = selected.Item == Items.Kit ? "수리" : "내려놓기";
            use.Disabled = selected.Item == Items.Kit && (me.Ap >= me.L.MaxAp || me.KitT >= 0);
        }
        QueueRedraw();
    }
    void Loadout(Player me)
    {
        Wing.Image(this, Wing.Texture("pilot.png"), new Rect2(66, 139, 126, 126));
        Wing.Label(this, "OPERATOR    /    01", 216, 183, 15, Wing.Dim);
        Wing.Label(this, Main.S.Name, 216, 230, 32, Wing.Text, 222);
        Wing.Pair(this, 66, 302, 380, "AP", $"{me.Ap:0} / {me.L.MaxAp:0}");
        Wing.Meter(this, 66, 319, 380, 5, me.Ap / me.L.MaxAp, Wing.Mint);
        Wing.Pair(this, 66, 363, 380, "EN", $"{me.En / me.L.EnMax:P0}");
        Wing.Meter(this, 66, 378, 380, 5, me.En / me.L.EnMax, Wing.Mint);
        Wing.Heading(this, 66, 430, 380, "장착 장비", "LOADOUT");
        for (int i = 0; i < Slots.Length; i++)
        {
            var st = Equipped(i); var r = SlotRect(i);
            DrawRect(r, Wing.Tile);
            Wing.Image(this, Wing.Art(st.Item), new Rect2(r.Position + new Vector2(6, 14), new Vector2(65, 65)));
            Wing.Label(this, Keys[i], r.Position.X + 78, r.Position.Y + 26, 14, Wing.Mint);
            DrawMultilineString(Wing.Font, r.Position + new Vector2(78, 49), Items.Name(st).Replace("기본 ", ""), HorizontalAlignment.Left, 104, 15, 2, Wing.Text);
        }
    }
    public override void _Draw()
    {
        var me = Raid.Me;
        Wing.Header(this, Cont == null ? "인벤토리" : "현장 수색", Cont == null ? "FIELD INVENTORY" : "SALVAGE", "RAID     " + Wing.Clock(T.RaidSeconds - Raid.Time));
        if (Cont == null) Loadout(me);
        else
        {
            Wing.Heading(this, 66, 163, 380, Raid.ContNames[Cont.Kind], Cont.Reveal.Any(r => r > 0) ? "수색 중" : "수색 완료");
            int value = Cont.Items.Where((st,i) => st != null && Cont.Reveal[i] <= 0).Sum(st => Items.Val(st) * st.N);
            Wing.Pair(this, 66, 663, 380, "확인된 가치", $"{value:N0}  CR", Wing.Gold);
        }
        Wing.Heading(this, 536, 163, 480, "기체 가방", $"{me.Bag.Cells} / {me.Bag.W * me.Bag.H}");
        Wing.Mark(this, "lock", 694, 617, 22, Wing.Gold);
        Wing.Label(this, $"안전 주머니    {me.Safe.Cells} / 4", 724, 636, 19, Wing.Gold);
        Wing.Label(this, "희귀 이하만 보관 · 귀환 실패 시 유지", 694, 671, 16, Wing.Dim);
        float weight = me.L.Weight + me.Bag.Weight + me.Safe.Weight;
        bool over = weight > me.L.Load;
        Wing.Pair(this, 694, 727, 322, over ? "과적" : "총 적재량", $"{weight:0.0} / {me.L.Load:0}", over ? Wing.Red : Wing.Text);
        Wing.Meter(this, 694, 747, 322, 5, weight / me.L.Load, over ? Wing.Red : Wing.Mint);
        DrawLine(new(1060, 140), new(1060, 770), Wing.Rule);
        Wing.Detail(this, module ?? tip.Cur ?? selected, 1120, 146, 414);
        Wing.Label(this, "드래그   이동       R   끄는 중 회전       우클릭   사용 / 내려놓기       Tab   닫기", 66, 862, 17, Wing.Dim);
        Wing.Label(this, Raid.Hud.Notice, 820, 862, 17, Wing.Gold, 510, Wing.End);
    }
}
