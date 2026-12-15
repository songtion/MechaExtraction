using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

// One modal owner for the raid. Inventory, map and command menu share mouse capture.
// Menu navigation never pauses simulation or initiates a settlement.
public partial class RaidPanels : Control
{
    public Raid Raid;
    enum Screen { Closed, Menu, Map, Result }
    Screen mode;
    public bool Menu => mode == Screen.Menu;
    bool pMenu;
    int route = -1;
    Button back;
    Button[] routes;
    Stack[] recovered = Array.Empty<Stack>();
    bool success;
    string reason;
    public override void _Ready()
    {
        Wing.Center(this);
        Visible = false;
    }
    public void Record(bool extracted, Grid bag, Grid safe, string cause)
    {
        finishedAt = Raid.Time;
        success = extracted;
        reason = cause;
        recovered = (success ? bag.L.Concat(safe.L) : safe.L).Select(st => st.Clone()).ToArray();
    }
    public void UpdateState()
    {
        if (Raid.Me == null) return;
        if (Raid.Me.Done && mode != Screen.Result) Open(Screen.Result);
        if (!Visible) return;
        if (mode == Screen.Result)
        {
            back.Disabled = !Raid.AllDone;
            back.Text = Raid.AllDone ? "정비대로 돌아가기" : "동료 귀환 대기 중";
        }
        if (mode == Screen.Map)
        {
            int active = Destination();
            for (int i = 0; i < routes.Length; i++)
            {
                routes[i].Disabled = Raid.Exits[i].State == 3;
                routes[i].SelfModulate = i == active ? Wing.Mint : Wing.Text;
            }
        }
        QueueRedraw();
    }
    public void HandleKeys(bool bag, bool map, bool esc)
    {
        bool pressed = In.Key(Key.P), menu = pressed && !pMenu;
        pMenu = pressed;
        if (esc || menu)
        {
            if (Raid.Hud.Bag.Visible) Raid.Hud.Bag.Close();
            else if (Visible) Close();
            else Open(Screen.Menu);
        }
        else if (bag)
        {
            if (Raid.Hud.Bag.Visible) Raid.Hud.Bag.Close();
            else OpenBag();
        }
        else if (map)
        {
            if (mode == Screen.Map) Close();
            else Open(Screen.Map);
        }
        if (mode == Screen.Map)
        {
            if (In.Key(Key.Key1)) SelectRoute(0);
            if (In.Key(Key.Key2)) SelectRoute(1);
            if (In.Key(Key.Key3)) SelectRoute(2);
        }
    }
    void OpenBag() { Close(); Raid.Hud.Bag.Open(null); }
    public void Close()
    {
        if (!Visible || mode == Screen.Result) return;
        Visible = false; mode = Screen.Closed; Raid.MapOpen = false;
        if (!Raid.Me.Done) Input.MouseMode = Input.MouseModeEnum.Captured;
    }
    void Open(Screen next)
    {
        Raid.Hud.Bag.Close();
        foreach (Node c in GetChildren()) { c.QueueFree(); if (c is Control control) control.Hide(); }
        Input.MouseMode = Input.MouseModeEnum.Visible;
        mode = next; Visible = true; Raid.MapOpen = next == Screen.Map;
        Button first;
        if (mode == Screen.Menu)
        {
            first = Wing.At(this, new(115, 360, 370, 60), "작전 계속      P", Close, true, "route");
            Wing.At(this, new(115, 430, 370, 60), "인벤토리    Tab", OpenBag, false, "bag");
            Wing.At(this, new(115, 500, 370, 60), "작전 지도     M", () => Open(Screen.Map), false, "map");
        }
        else if (mode == Screen.Map)
        {
            routes = new Button[Raid.Exits.Count];
            for (int i = 0; i < routes.Length; i++)
            {
                int index = i;
                routes[i] = Wing.At(this, new(948, 208 + i * 92, 516, 84), "", () => SelectRoute(index));
                routes[i].Draw += () => DrawRoute(index);
                routes[i].TooltipText = Raid.Exits[i].Name;
            }
            first = Wing.At(this, new(1310, 828, 224, 52), "경로 확인     M", Close, true, "check");
        }
        else
        {
            first = back = Wing.At(this, new(1220, 828, 314, 52), "정비대로 돌아가기", () => { if (Raid.AllDone) Main.I.ShowHub(); }, true, "exit");
            var scroll = new ScrollContainer { Position = new(694, 206), Size = new(740, 550), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            AddChild(scroll);
            var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; scroll.AddChild(list);
            var grid = new GridContainer { Columns = 2 }; list.AddChild(grid);
            foreach (var item in recovered)
            {
                var row = new HBoxContainer { CustomMinimumSize = new(350, 84) };
                grid.AddChild(row);
                row.AddChild(new TextureRect { Texture = Wing.Art(item.Item), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new(78,78) });
                row.AddChild(new Label { Text = $"{Items.Name(item)}   ×{item.N}", SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            }
            foreach (var line in Main.I.LastResult.Split('\n').Skip(1))
                if (line.Length > 0 && !line.StartsWith("  ") && !line.StartsWith("안전 주머니:"))
                    list.AddChild(new Label { Text = line, Modulate = Wing.Dim, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        }
        first.GrabFocus();
    }
    void SelectRoute(int i)
    {
        if (i >= Raid.Exits.Count || Raid.Exits[i].State == 3) return;
        route = i;
        foreach (var b in routes) b.QueueRedraw();
    }
    public int Destination()
    {
        int best = -1;
        float nearest = float.MaxValue;
        for (int i = 0; i < Raid.Exits.Count; i++)
        {
            var exit = Raid.Exits[i];
            if (exit.State == 3) continue;
            float distance = exit.Pos.DistanceTo(Raid.Me.GlobalPosition);
            if (exit.State is 1 or 2 && distance < 60) return i;
            if (distance < nearest) { nearest = distance; best = i; }
        }
        return route >= 0 && route < Raid.Exits.Count && Raid.Exits[route].State != 3 ? route : best;
    }
    public static string ExitTime(Raid raid, Raid.Ex ex) => ex.State switch
    {
        3 => "마감", 2 => "탑승  " + Wing.Clock(ex.OpenLeft), 1 => "유도  " + Wing.Clock(Raid.ArriveSec - ex.Prog),
        _ => ex.ReadyAt > raid.Time ? "재호출  " + Wing.Clock(ex.ReadyAt - raid.Time) : Wing.Clock(ex.CloseAt - raid.Time)
    };
    void DrawRoute(int i)
    {
        var b = routes[i]; var ex = Raid.Exits[i];
        Color col = ex.State == 3 ? Wing.Red : Destination() == i ? Wing.Mint : Wing.Text;
        Wing.Label(b, $"{(char)('A'+i)}", 23, 52, 28, col);
        Wing.Label(b, ex.Name.Replace("탈출: ", ""), 72, 36, 20, col);
        Wing.Label(b, $"{ex.Pos.DistanceTo(Raid.Me.GlobalPosition):0} m", 72, 64, 16, Wing.Dim);
        Wing.Label(b, ExitTime(Raid, ex), 310, 49, 21, col, 182, Wing.End);
    }
    public override void _Draw()
    {
        var me = Raid.Me;
        string region = City.MapNames[City.Map];
        if (mode == Screen.Result)
        {
            Wing.Header(this, "작전 정산", "DEBRIEF", region);
            Wing.Label(this, "OPERATION    /    " + City.Map.ToString("00"), 125, 215, 16, Wing.Dim);
            Wing.Label(this, success ? "탈출 성공" : "귀환 실패", 122, 312, 64, success ? Wing.Mint : Wing.Red);
            Wing.Label(this, reason ?? "", 125, 362, 18, Wing.Dim, 466);
            Wing.Pair(this, 125, 443, 420, "작전 시간", Wing.Clock(finishedAt));
            Wing.Pair(this, 125, 503, 420, "회수 가치", $"{recovered.Sum(st => Items.Val(st) * st.N):N0}  CR", Wing.Gold);
            Wing.Pair(this, 125, 563, 420, "보유 크레딧", $"{Main.S.Credits:N0}  CR");
            Wing.Heading(this, 694, 163, 740, "회수 물품", recovered.Length.ToString("00"));
            if (!Raid.AllDone && me.Spectating != null) Wing.Label(this, $"관전 중    {Main.Net.Players.GetValueOrDefault(me.Spectating.Peer, "동료")}", 66, 858, 18, Wing.Mint);
            return;
        }
        if (mode == Screen.Menu)
        {
            Wing.Mark(this, "wings", 115, 116, 48, Wing.Mint);
            Wing.Label(this, Main.S.Name, 181, 150, 22, Wing.Mint);
            Wing.Label(this, "작전 메뉴", 112, 255, 54, Wing.Text);
            Wing.Label(this, region + "    /    " + Wing.Clock(T.RaidSeconds - Raid.Time), 115, 304, 21, Wing.Dim);
            Wing.Label(this, "메뉴에서도 작전 시간은 계속 흐릅니다.", 115, 627, 17, Wing.Gold);
            int dest = Destination();
            if (dest >= 0)
            {
                var ex = Raid.Exits[dest];
                Wing.Heading(this, 948, 437, 516, "탈출 지점    " + (char)('A' + dest), "EXTRACTION");
                Wing.Pair(this, 948, 511, 516, ex.Name.Replace("탈출: ", ""), ExitTime(Raid, ex));
            }
        }
        else
        {
            Wing.Header(this, "작전 지도", "NAVIGATION", Wing.Clock(T.RaidSeconds - Raid.Time));
            Wing.Heading(this, 135, 163, 628, region, "SECTOR    " + City.Map.ToString("00"));
            Wing.Heading(this, 948, 163, 516, "탈출 지점", "EXTRACTION");
            DrawMap(me);
            foreach (var b in routes) b.QueueRedraw();
            Wing.Label(this, "1 – 3   경로 선택      /      흰색   기체      민트   동료      하늘색   핑", 66, 862, 17, Wing.Dim);
        }
        Wing.Pair(this, 948, 568, 516, "위협 단계", ((int)(Raid.Time / Raid.HuntEvery)).ToString("00"));
        Wing.Pair(this, 948, 615, 516, "다음 추적대", Wing.Clock(Raid.HuntEvery - Raid.Time % Raid.HuntEvery));
        Wing.Pair(this, 948, 662, 516, "기체 가방", $"{me.Bag.Cells} / {me.Bag.W * me.Bag.H}");
        float weight = me.L.Weight + me.Bag.Weight + me.Safe.Weight;
        Wing.Pair(this, 948, 718, 516, "총 적재량", $"{weight:0.0} / {me.L.Load:0}");
        Wing.Meter(this, 948, 741, 516, 5, weight / me.L.Load, weight > me.L.Load ? Wing.Red : Wing.Mint);
    }
    float finishedAt;
    void DrawMap(Player me)
    {
        const float k = .58f;
        Vector2 P(float x, float z) => new(449 + x * k, 488 + z * k);
        SectorChart.Base(this, P(0,0), k, City.Map, false);
        (Rect2 r, Color c, int z)[] zones = { (City.Tower, Wing.Mint, 1), (City.Roofs, Wing.Gold, 2), (City.Sewer, new Color("95c6fc"), 3) };
        foreach (var (r, c, z) in zones)
        {
            var a = P(r.Position.X, r.Position.Y);
            DrawRect(new Rect2(a, r.Size*k), c with { A = .18f });
            DrawRect(new Rect2(a, r.Size*k), c, false, 1);
            Wing.Label(this, City.ZoneNames[z] + $"   {City.ZoneDanger[z]}/5", a.X+6, a.Y+23, 15, Wing.Text);
            Wing.Label(this, City.ZoneLoot[z], a.X+6, a.Y+44, 13, c, Mathf.Max(100, r.Size.X*k-10));
        }
        // World-space cover positions, projected at the same scale as exits and zones.
        foreach (var cover in City.Covers)
        {
            var pt = P(cover.P.X, cover.P.Z);
            var dir = new Vector2(Mathf.Cos(cover.Yaw), -Mathf.Sin(cover.Yaw)) * 2.3f;
            DrawLine(pt - dir, pt + dir, new Color("a1c4c436"), 1.6f);
        }
        Wing.Label(this, "N", 701, 231, 17, Wing.Text);
        DrawLine(new(178,753), new(236,753), Wing.Mint, 2);
        Wing.Label(this, "100 m", 184, 746, 14, Wing.Mint);
        DrawCircle(P(0,0), City.CraterR*k, Wing.Red with { A = .32f });
        Wing.Label(this, City.ZoneNames[4] + "  5/5", 370, 495, 15, Wing.Text, 158, Wing.Mid);
        var mp = P(me.GlobalPosition.X, me.GlobalPosition.Z);
        int dest = Destination();
        for (int i = 0; i < Raid.Exits.Count; i++)
        {
            var ex = Raid.Exits[i]; var p = P(ex.Pos.X, ex.Pos.Z);
            if (i == dest) DrawDashedLine(mp,p,Wing.Mint,2,6);
            var col = ex.State == 3 ? Wing.Red : i == dest ? Wing.Mint : Wing.Dim;
            SectorChart.Exit(this, p, i, col, i == dest);
        }
        foreach (var a in Raid.Avatars.Values) if (!a.Done) DrawCircle(P(a.GlobalPosition.X, a.GlobalPosition.Z), 5, Wing.Mint);
        if (Raid.Ping is { } ping && Raid.Time - ping.t < 12) DrawArc(P(ping.p.X,ping.p.Z), 8, 0, Mathf.Tau, 16, Colors.SkyBlue, 3);
        var f = new Vector2(-Mathf.Sin(me.Yaw), -Mathf.Cos(me.Yaw)); var rt = new Vector2(-f.Y, f.X);
        DrawColoredPolygon(new[] { mp + f*12, mp - f*6 + rt*7, mp - f*6 - rt*7 }, Colors.White);
    }
}
