using Godot;
using System;
using static Wing;

// Read only from Player and Raid. No separate HUD copy of cooldowns or counts.
public partial class Hud
{
    public string Notice => warnT > 0 ? warn : "";
    public RaidPanels Panels { get; private set; }
    ColorRect scrim;
    public bool OverlayOpen => Bag.Visible || Panels.Visible;

    // Vector outlines from Wing Link 05. Every figure has a fixed 16-unit advance.
    static readonly Vector2[][] Figures = {
        new Vector2[]{new(3,1),new(9,1),new(11,3),new(11,15),new(9,17),new(3,17),new(1,15),new(1,3),new(3,1)},
        new Vector2[]{new(3,4),new(6,1),new(7,1),new(7,17)},
        new Vector2[]{new(1,3),new(3,1),new(9,1),new(11,3),new(11,7),new(9,9),new(3,9),new(1,11),new(1,17),new(11,17)},
        new Vector2[]{new(1,1),new(9,1),new(11,3),new(11,7),new(9,9),new(4,9),new(9,9),new(11,11),new(11,15),new(9,17),new(1,17)},
        new Vector2[]{new(9,17),new(9,1),new(8,1),new(1,10),new(1,12),new(11,12)},
        new Vector2[]{new(11,1),new(1,1),new(1,9),new(9,9),new(11,11),new(11,15),new(9,17),new(1,17)},
        new Vector2[]{new(10,1),new(4,1),new(1,4),new(1,15),new(3,17),new(9,17),new(11,15),new(11,11),new(9,9),new(1,9)},
        new Vector2[]{new(1,1),new(11,1),new(11,4),new(5,14),new(5,17)},
        new Vector2[]{new(3,9),new(1,7),new(1,3),new(3,1),new(9,1),new(11,3),new(11,7),new(9,9),new(3,9),new(1,11),new(1,15),new(3,17),new(9,17),new(11,15),new(11,11),new(9,9)},
        new Vector2[]{new(2,17),new(8,17),new(11,14),new(11,3),new(9,1),new(3,1),new(1,3),new(1,7),new(3,9),new(11,9)}
    };
    void Digits(string value, float x, float top, float height, Color ink)
    {
        float scale = height / 18;
        float stroke = height >= 26 ? 2.35f : 2.05f;
        foreach (char d in value)
        {
            DrawSetTransform(new(x,top), 0, Vector2.One*scale);
            if (d == ':')
            {
                DrawRect(new Rect2(1,4,2.4f,2.4f),ink);
                DrawRect(new Rect2(1,12,2.4f,2.4f),ink);
                x += 7*scale;
            }
            else if (d is >= '0' and <= '9')
            {
                var path = Figures[d-'0'];
                DrawPolyline(path, new Color("040c11a6"), stroke + 2.6f/scale, true);
                DrawPolyline(path, ink, stroke, true);
                x += 16*scale;
            }
        }
        DrawSetTransform(Vector2.Zero);
    }

    void DrawStatus(Player me, float width, float height)
    {
        float x = 54, y = height - 148;
        int kits = me.Bag.Count(Items.Kit) + me.Safe.Count(Items.Kit);
        bool critical = me.Ap < me.L.MaxAp * .25f;
        Color health = critical ? Red : Text;
        DrawLine(new(x, y), new(x + 31, y + 67), Mint, 10, true);
        DrawLine(new(x + 21, y + 5), new(x + 42, y + 48), Mint, 6, true);
        DrawLine(new(x - 1, y + 25), new(x + 17, y + 66), Gold, 4, true);
        Txt("AP", x + 58, y + 17, 17, health);
        Digits($"{Mathf.Max(0,me.Ap):0}", x + 96, y - 9, 28, health);
        Mark(this, "shield", x + 252, y - 1, 21, Mint);
        Digits($"{me.Shield:000}", x + 284, y + 1, 17, Mint);
        Meter(this, x + 54, y + 29, 280, 3, me.Shield / Mathf.Max(1, me.L.ShieldMax), me.ShieldHit > 0 ? Text : Mint);
        Meter(this, x + 58, y + 36, 278, 8, me.Ap / me.L.MaxAp, health, 10);
        Txt("EN", x + 68, y + 69, 16, Mint);
        Meter(this, x + 102, y + 60, 174, 5, me.En / me.L.EnMax, me.Exhausted ? Red : Mint);
        Txt($"{me.En / me.L.EnMax * 100:0}%", x + 276, y + 69, 16, Mint, End, 58);
        if (me.Imp > 0 || me.StaggerT > 0)
            Meter(this, x + 58, y - 21, 276, 4, me.StaggerT > 0 ? 1 : me.Imp / me.L.Stability, Gold, 12);
        string alarm = me.StaggerT > 0 ? "스태거" : me.Exhausted ? "EN 고갈   착지 후 회복" :
            me.BarrierHp > 0 ? $"장막  {me.BarrierHp:0}" : "";
        if (alarm.Length > 0) Txt(alarm, x + 58, y - 32, 17, Gold);
        if (critical && me.KitT < 0 && warnT <= 0)
            Txt(kits > 0 ? "내구도 위험     [T] 수리" : "내구도 위험     키트 없음", width / 2 - 150, height / 2 + 88, 18, Red, Mid, 300);
        Supply(x + 72, y + 100, "repair", "T", kits, 0);
        Supply(x + 218, y + 100, me.L.Expansion is 38 or 39 or 40 ? "shield" : "pulse", "G", me.PulseLeft, me.CdG);

        x = width - 334;
        var hand = me.Hands[0];
        Txt($"{me.Speed * 3.6f:0}", x - 12, y + 17, 24, Text, End, 55);
        Txt("km/h", x + 49, y + 17, 14, Dim);
        Mark(this, Glyph(me.L.Wp(0)), x + 110, y - 14, 41, Text);
        var stat = HandInfo(hand);
        if (hand.Gun && hand.W.HeatPer <= 0 && hand.ReloadT <= 0)
        {
            Digits($"{hand.Mag:00}", x + 157, y - 10, hand.Mag >= 100 ? 23 : 31, stat.color);
            DrawLine(new(x+216,y+21),new(x+227,y-8),Dim,1.7f,true);
            Digits($"{hand.W.Mag}", x + 233, y + 2, 18, Dim);
        }
        else Txt(stat.value, x + 162, y + 20, stat.value.Length > 4 ? 22 : 34, stat.color, End, 115);
        Meter(this, x + 111, y + 31, 168, 5, stat.fraction, stat.color, 15);
        var left = HandInfo(me.Hands[1]);
        Module(x, y + 52, "F", me.L.Wp(1), left.value, left.fraction, left.color);
        for (int k = 0; k < 2; k++)
        {
            var w = me.Shoulder(k);
            float cd = Mathf.Max(0, me.CdS[k]);
            string state = me.LcT[k] >= 0 ? "충전" : me.ShieldT[k] > 0 ? $"{me.ShieldT[k]:0.0}" :
                me.DroneT[k] > 0 ? $"{me.DroneT[k]:0}" : cd > 0 ? $"{cd:0.0}" : "";
            float fill = w == null ? 0 : 1 - cd / Mathf.Max(.01f, w.Cd);
            Module(x + (2 - k) * 96, y + 52, k == 0 ? "E" : "Q", me.L.Wp(2 + k), state, fill, cd > 0 ? Gold : Mint);
        }
    }
    static (string value, float fraction, Color color) HandInfo(HandSt hand)
    {
        if (hand.W == null) return ("", 0, Dim);
        if (hand.Charge > 0) return ("충전", hand.Charge / Mathf.Max(.01f, hand.W.ChargeTime), Mint);
        if (hand.ReloadT > 0) return ("장전", hand.ReloadP, Gold);
        if (hand.W.HeatPer > 0) return (hand.Overheat ? "과열" : $"{hand.Heat:0}%", 1 - hand.Heat / 100, hand.Overheat ? Red : Mint);
        if (hand.Blade) return hand.Cd > 0 ? ($"{hand.Cd:0.0}", 1 - hand.Cd / Mathf.Max(.01f, hand.W.Cd), Gold) : ("", 1, Mint);
        return ($"{hand.Mag:00} / {hand.W.Mag}", hand.Mag / Mathf.Max(1f, hand.W.Mag), hand.Mag <= hand.W.Mag / 4 ? Gold : Text);
    }
    void Supply(float x, float y, string id, string key, int count, float cd)
    {
        Mark(this, id, x, y - 17, 21, Text);
        Txt(key, x + 30, y, 15, Dim);
        if (cd > 0) Txt($"{cd:0.0}s", x + 57, y, 17, Gold);
        else
        {
            for (int i = 0; i < 3; i++)
                DrawLine(new(x + 54 + i * 11, y), new(x + 59 + i * 11, y - 11), i < count ? Mint : Rule, 6, true);
            Txt($"{count}", x + 95, y, 17, Text);
        }
    }
    void Module(float x, float y, string key, Wpn type, string value, float fill, Color col)
    {
        DrawColoredPolygon(new Vector2[] { new(x + 10,y), new(x + 95,y), new(x + 85,y+42), new(x,y+42) }, new Color("071116d1"));
        Txt(key, x + 14, y + 27, 15, Dim);
        Mark(this, Glyph(type), x + 33, y + 4, 33, type == Wpn.None ? Dim : Text);
        if (value.Length > 0)
        {
            float w = value.Length > 4 ? 71 : 38;
            DrawRect(new Rect2(x + 85 - w, y + 23, w, 19), new Color("071116ed"));
            Txt(value, x + 85 - w, y + 38, 14, col, Mid, w);
        }
        Meter(this, x, y + 43, 85, 3, fill, col);
    }
    void DrawNavigation(Player me, float width)
    {
        float cx = width / 2;
        float remaining = T.RaidSeconds - Raid.Time;
        Mark(this,"wings",54,44,34,Mint);
        Digits(Clock(remaining), 103, 50, 21, remaining < 180 ? Red : Text);
        Mark(this, "danger", 215, 51, 21, Gold);
        Txt($"{(int)(Raid.Time / Raid.HuntEvery):00}", 245, 69, 19, Gold);
        Txt("다음 추적대", 292, 69, 16, Text);
        Digits(Clock(Raid.HuntEvery - Raid.Time % Raid.HuntEvery), 389, 55, 14, Text);
        bool over = me.L.Ratio(me.Bag.Weight + me.Safe.Weight) > 1;
        Mark(this, "bag", width - 160, 46, 24, over ? Red : Text);
        Txt($"{me.Bag.Cells} / {me.Bag.W * me.Bag.H}", width - 129, 68, 22, over ? Red : Text, End, 75);
        if (over) Txt("과적    이동 성능 저하", width - 245, 98, 16, Red, End, 191);

        float heading = Mathf.PosMod(-me.Yaw / Mathf.Tau * 360, 360);
        for (int i = -17; i <= 17; i++)
        {
            int tick = Mathf.RoundToInt(heading / 5) + i;
            float x = cx + (tick * 5 - heading) * 2.1f;
            DrawLine(new(x, 54), new(x, tick % 6 == 0 ? 45 : 51), Dim, 1.3f);
            if (tick % 18 == 0) Txt("NESW"[(tick / 18 + 4) % 4].ToString(), x - 14, 38, 16, Mint, Mid, 28);
        }
        DrawLine(new(cx - 4,58),new(cx,63),Mint,2);
        DrawLine(new(cx,63),new(cx + 4,58),Mint,2);
        if (Raid.Ping is { } ping && Raid.Time - ping.t < 12)
        {
            float bearing = Bearing(me, ping.p);
            Txt("◆", cx + Mathf.Clamp(bearing * 120, -182, 182) - 10, 79, 15, Mint, Mid, 20);
            if (!me.Cam.IsPositionBehind(ping.p))
            {
                var p = me.Cam.UnprojectPosition(ping.p);
                DrawArc(p, 9, 0, Mathf.Tau, 20, Mint, 2);
                Txt($"핑 {ping.p.DistanceTo(me.GlobalPosition):0}m", p.X - 60, p.Y - 14, 15, Mint, Mid, 120);
            }
        }
        int focus = Panels.Destination();
        if (focus < 0) { Txt("탈출 지점 마감", cx - 130, 100, 17, Red, Mid, 260); return; }
        var ex = Raid.Exits[focus];
        float dist = ex.Pos.DistanceTo(me.GlobalPosition);
        if (ex.State == 1 && dist < 60)
        {
            bool near = dist < Raid.PadR;
            Txt(near ? $"탈출 패드 방어    {Raid.ArriveSec - ex.Prog:0}s" : "패드로 복귀", cx - 155, 95, 18, near ? Text : Red, Mid, 310);
            Meter(this, cx - 135, 107, 270, 5, ex.Prog / Raid.ArriveSec, near ? Mint : Red, 15);
            return;
        }
        Vector3 point = ex.Pos + Vector3.Up * 6;
        Vector2 mark = me.Cam.IsPositionBehind(point)
            ? new Vector2(Bearing(me, point) < 0 ? 60 : width - 64, Size.Y * .4f)
            : me.Cam.UnprojectPosition(point);
        float px = Mathf.Clamp(mark.X, 56, width - 56), py = Mathf.Clamp(mark.Y, 145, Size.Y - 224);
        if (Mathf.Abs(px - cx) < 185 && Mathf.Abs(py - Size.Y / 2) < 104) py = Size.Y / 2 - 120;
        float tx = px > width - 294 ? px - 246 : px + 29;
        string label = ex.Name.Replace("탈출: ", "");
        Color tint = ex.State == 2 ? Gold : Mint;
        Mark(this, "wings", px - 18, py - 2, 36, tint);
        Txt(((char)('A' + focus)).ToString(), px - 18, py - 7, 17, Text, Mid, 36);
        Txt(label, tx, py + 7, 16, Text);
        Txt($"{dist:0} m    /    {RaidPanels.ExitTime(Raid, ex)}", tx, py + 31, 16, tint);
    }
}
