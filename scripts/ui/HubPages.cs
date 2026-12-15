using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class Hub
{
    static int Category(Stack st)
    {
        if (!Items.IsPart(st.Item))
            return st.Item is Items.Drive or Items.Gold ? 2 : st.Item == Items.Kit ? 3 : 1;
        return Items.Part(st.Item).Cat switch
        {
            Cat.Hand => 5, Cat.Shoulder => 6,
            Cat.Booster or Cat.Fcs or Cat.Gen or Cat.Exp => 7,
            _ => 4
        };
    }
    void Title(VBoxContainer v, string title, string code)
    {
        L(v, code, 15, Wing.Dim).AddThemeFontOverride("font", Wing.Code);
        L(v, title, 38);
        v.AddChild(new Control { CustomMinimumSize = new(0,18) });
    }
    void Warehouse()
    {
        var s = Main.S;
        bool Match(Stack st) => filter == 0 || Category(st) == filter;
        if (stashSel == null || !Match(stashSel)) stashSel = s.Stash.FirstOrDefault(Match);
        var v = Panel(ui, .034f, .27f, 108, -107);
        Title(v, "보관 창고", "STORAGE    /    01");
        Section(v, $"사용 중인 칸      {s.StashGrid.Cells} / {Save.StashW * Save.StashH}");
        for (int i = 0; i < filters.Length; i++)
        {
            int current = i, count = s.Stash.Count(st => current == 0 || Category(st) == current);
            var b = B(v, filters[i], () => { filter = current; stashSel = null; Refresh(); });
            b.Alignment = HorizontalAlignment.Left;
            Wing.ListStyle(b, current == filter);
            Line(b, count.ToString("00"), 94, 7, 16, current == filter ? Wing.Mint : Wing.Dim, true, 18);
        }
        L(v, $"총 판매 가치      {s.Stash.Sum(x => Items.Val(x) * x.N):N0}  CR", 19, Wing.Gold);
        bool Junk(Stack x) => x.Item is Items.Wire or Items.Rubber or Items.Drive or Items.Gold;
        int junk = s.Stash.Where(Junk).Sum(x => Items.Val(x) * x.N);
        B(v, $"판매 전용 물품 일괄 판매    +{junk:N0}", () =>
        {
            foreach (var x in s.Stash.Where(Junk).ToList()) { s.Credits += Items.Val(x) * x.N; s.Stash.Remove(x); }
            stashSel = null; Changed();
        }, junk == 0);
        var grid = new GridView
        {
            Src = () => s.StashGrid, Cell = 46, Position = new(491,94), Tip = tip, Selected = stashSel,
            Border = Wing.Rule, Match = Match, Changed = Changed,
            Clicked = (st, b) => { if (b == MouseButton.Left && st != null) { stashSel = st; filter = Match(st) ? filter : 0; Refresh(); } }
        };
        ui.AddChild(grid);
        if (stashSel == null) return;
        var item = stashSel;
        void Sell(int n)
        {
            if (!s.Stash.Contains(item) || item.N < n) return;
            s.Credits += Items.Val(item) * n;
            item.N -= n;
            if (item.N == 0) { s.Stash.Remove(item); stashSel = null; }
            Changed();
        }
        Wing.At(ui, new(1070,705,215,52), $"1개 판매  +{Items.Val(item):N0}", () => Sell(1), true);
        if (item.N > 1) Wing.At(ui, new(1296,705,228,52), $"묶음 판매  +{Items.Val(item)*item.N:N0}", () => Sell(item.N));
        if (Items.IsPart(item.Item))
        {
            var cost = Items.UpgradeCost(item);
            var upgrade = Wing.At(ui, new(1296,705,228,52), item.Lv >= 5 ? "강화 최대" : $"강화 +{item.Lv + 1}", () => Upgrade(item));
            upgrade.Disabled = item.Lv >= 5 || !CanPay(cost, Items.UpgradeCredits(item));
            var note = new Label { Text = CostText(cost, Items.UpgradeCredits(item)), Position = new(1070,766), Size = new(460,40), AutowrapMode = TextServer.AutowrapMode.WordSmart };
            note.AddThemeFontSizeOverride("font_size", 13); ui.AddChild(note);
        }
    }
    void Shop()
    {
        var s = Main.S;
        var goods = new List<Stack> { new() { Item = Items.Kit } };
        // Feature the kit, shield and both alternative cores first, then the rest of the catalogue.
        goods.AddRange(Db.Parts.Where(d => d.Price > 0)
            .OrderBy(d => d.Id switch { 64 => 0, 11 => 1, 10 => 2, _ => 3 })
            .Select(d => new Stack { Item = d.Id + 100 }));
        bool Match(Stack x) => shopCategory == 0 || Category(x) == shopCategory;
        int tab = 0;
        foreach (int i in new[] { 0, 3, 4, 5, 6, 7 })
        {
            var b = Wing.At(ui, new(66 + tab++*151,175,148,48), filters[i],
                () => { shopCategory = i; shopY = 0; Refresh(); });
            Wing.Tab(b, i == shopCategory);
        }
        if (!Match(offer)) offer = goods.First(Match);
        var scroll = new ScrollContainer { Position = new(66,239), Size = new(930,529),
            FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        ui.AddChild(scroll);
        var list = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("h_separation", 14);
        list.AddThemeConstantOverride("v_separation", 14);
        scroll.AddChild(list);
        bool Available(int id) => s.Unlocked.Contains(id) || !Db.Unlock.ContainsKey(id);
        int Price(Stack st) => st.Item == Items.Kit ? 150 : Items.Part(st.Item).Price;
        foreach (var item in goods.Where(Match))
        {
            bool locked = !Available(item.Item - 100);
            bool active = offer.Item == item.Item;
            var card = Wing.Action(list, "", () =>
            {
                shopY = scroll.ScrollVertical;
                offer = item;
                Refresh();
            });
            card.CustomMinimumSize = new(0, 250);
            card.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            Wing.ListStyle(card, active, true);
            card.AddChild(new IconRect { Item = item.Item, Size = new(187,187), Position = new(13,31) });
            string name = Items.Name(item);
            Line(card, filters[Category(item)], 212, 65, 15, Wing.Dim);
            Line(card, name, 212, 92, name.Length > 11 ? 17 : 20, active ? Wing.Mint : Wing.Text);
            Line(card, $"{Price(item):N0}  CR", 212, 146, 21, Wing.Gold);
            if (locked)
            {
                Line(card, "재료 납품", 237, 198, 14, Wing.Dim);
                card.Draw += () => Wing.Mark(card, "lock", 212, 200, 19, Wing.Dim);
            }
        }
        supplyCount = list.GetChildCount();
        scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, shopY);
        int id = offer.Item - 100, price = Price(offer);
        if (Available(id))
        {
            Wing.At(ui, new(1070,705,454,52), $"구매       {price:N0}  CR", () =>
            {
                if (s.Credits < price) return;
                shopY = scroll.ScrollVertical;
                if (s.StashGrid.Add(offer.Clone()) == 0) { s.Credits -= price; popupMsg = "구매 완료   " + Items.Name(offer); }
                else popupMsg = "창고에 빈 공간이 부족합니다";
                Changed();
            }, true, "store").Disabled = s.Credits < price;
        }
        else
        {
            var (mat, n) = Db.Unlock[id];
            int have = s.StashGrid.Count(mat);
            Wing.At(ui, new(1070,705,454,52), $"납품    {Items.Name(new Stack { Item = mat })}     {have}/{n}", () =>
            {
                shopY = scroll.ScrollVertical;
                if (!s.Unlocked.Contains(id) && s.StashGrid.Take(mat, n)) { s.Unlocked.Add(id); Changed(); }
            }, true, "lock").Disabled = have < n;
        }
    }
    int supplyCount, shopY;
    void Squad()
    {
        var s = Main.S; var net = Main.Net;
        var roster = Panel(ui, .032f, .265f, 128, -110);
        Title(roster, "협동 출격", "LINK    /    04");
        Section(roster, $"분대원      {net.Players.Count} / 4");
        for (int i = 0; i < 4; i++)
        {
            var pair = net.Players.ElementAtOrDefault(i);
            bool present = i < net.Players.Count;
            string role = present ? pair.Key == 1 ? "HOST" : "LINK" : (i+1).ToString("00");
            var line = new WingCanvas { CustomMinimumSize = new(0,74), Paint = c =>
            {
                if (present) Wing.Fade(c, new(Vector2.Zero,c.Size), new Color("98efde28"), new Color("98efde03"));
                c.DrawLine(new(0,73),new(c.Size.X,73), Wing.Rule);
                Wing.Caption(c, role, 18, 42);
                Wing.Label(c, present ? pair.Value : "빈 슬롯", 97, 44, 19, present ? Wing.Mint : Wing.Dim, c.Size.X-104);
            }};
            roster.AddChild(line);
        }
        var v = Panel(ui, .715f, .966f, 128, -110);
        v.AddThemeConstantOverride("separation", 12);
        Title(v, "세션", "SESSION");
        L(v, net.Status, 17, Wing.Mint);
        L(v, "파일럿 이름", 15, Wing.Dim);
        var name = new LineEdit { Text = s.Name, Editable = !net.Online, MaxLength = 24 };
        name.CustomMinimumSize = new(0,46);
        v.AddChild(name);
        name.TextChanged += value => { s.Name = value; if (!net.Online) net.Players[1] = value; };
        name.FocusExited += s.Write;
        Wing.Action(v, "방 만들기", () => { net.Host(); Refresh(); }, true, "team").Disabled = net.Online;
        L(v, "호스트 IP", 15, Wing.Dim);
        var address = new LineEdit { Text = ip, PlaceholderText = "호스트 IP", Editable = !net.Online };
        address.CustomMinimumSize = new(0,46);
        v.AddChild(address); address.TextChanged += text => ip = text;
        B(v, "참가", () => { net.Join(ip); Refresh(); }, net.Online);
        B(v, "연결 끊기", () => net.GoOffline(), !net.Online);
        L(v, $"UDP    /    {T.Port}", 14, Wing.Dim);
    }
    void Preflight()
    {
        var s = Main.S;
        var v = Panel(ui, .034f, .245f, 151, -110);
        Title(v, "작전 지역", "OPERATION    /    " + s.MapSel.ToString("00"));
        for (int i = 0; i < City.MapNames.Length; i++)
        {
            int map = i;
            var b = B(v, $"{map:00}       {City.MapNames[i]}", () => { s.MapSel = map; Changed(); }, !Main.Net.IsHost);
            b.Alignment = HorizontalAlignment.Left;
            b.CustomMinimumSize = new(0,68);
            Wing.ListStyle(b, s.MapSel == i);
        }
        v.AddChild(new Control { CustomMinimumSize = new(0,14) });
        L(v, City.MapDesc[s.MapSel], 17, Wing.Dim);
        if (!Main.Net.IsHost) L(v, "출격 시 호스트가 선택한 지역을 사용합니다.", 17, Wing.Gold);
        var prep = Panel(ui, .715f, .966f, 126, -106);
        prep.AddThemeConstantOverride("separation", 10);
        Title(prep, "출격 준비", "PREFLIGHT");
        Section(prep, "안전 소켓");
        var slotPicker = new OptionButton { CustomMinimumSize = new(0,50) };
        prep.AddChild(slotPicker);
        foreach (var slotName in Db.SlotNames) slotPicker.AddItem(slotName);
        slotPicker.Selected = s.SafeSlot;
        slotPicker.ItemSelected += i => { s.SafeSlot = (int)i; Changed(); };
        L(prep, Items.Name(s.Equip[s.SafeSlot]), 18, Wing.Mint);
        int count = s.StashGrid.Count(Items.Kit);
        Section(prep, $"추가 수리 키트     보유 {count}개");
        var quantities = new HBoxContainer(); prep.AddChild(quantities);
        for (int i = 0; i <= 3; i++)
        {
            int k = i;
            var button = B(quantities, $"{k}", () => { s.KitCarry = k; Changed(); });
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            if (k == s.KitCarry) Wing.Highlight(button);
        }
        L(prep, $"기본 2개 포함    총 {2 + Math.Min(count, s.KitCarry)}개 휴대", 16, Wing.Dim);
        Section(prep, "보험");
        int cost = s.InsCost();
        var ins = B(prep, $"출격 보험     {cost:N0} CR      {(s.Insured ? "ON" : "OFF")}", () => { s.Insured = !s.Insured; Changed(); }, !s.Insured && s.Credits < cost);
        if (s.Insured) Wing.Highlight(ins);
        L(prep, s.Credits < cost ? "크레딧이 부족해 보험을 적용할 수 없습니다." : "보험료는 출격 시 지불합니다. 장착한 부품을 귀환 실패 시에도 회수합니다.", 16, Wing.Dim);
        if (Lo().Overweight) L(prep, "적재 한계를 초과했습니다. 정비대에서 부품 무게를 줄이세요.", 17, Wing.Red);
    }
}
