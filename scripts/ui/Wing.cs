using Godot;
using System;
using System.Collections.Generic;

// Shared canvas styling for the AfterRain .NET client. Positions use the project's
// 1600 x 900 logical units. Expanded viewports keep controls inside the central safe area.
public static class Wing
{
    public static readonly Color Mint = new("98efde"), Text = new("f1f6f5"), Dim = new("b4c4cd"),
        Gold = new("f6bc70"), Red = new("ff8776"), Night = new("0c131b"), Tile = new("a7cdd418"),
        Rule = new("accbd437");
    public const HorizontalAlignment Mid = HorizontalAlignment.Center, End = HorizontalAlignment.Right;
    static readonly Dictionary<string, Texture2D> Cache = new();
    static Theme shared;
    public static Font Font => Skin.DefaultFont;
    public static Theme Skin => shared ??= CreateTheme();
    static SystemFont Face(int weight) => new() { FontNames = new[] {
        "Noto Sans KR", "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Bahnschrift" }, FontWeight = weight };
    public static readonly Font Strong = Face(700);
    public static readonly Font Code = new FontVariation { BaseFont = new SystemFont {
        FontNames = new[] { "Bahnschrift", "DIN Alternate", "Inter" }, FontWeight = 550 }, SpacingGlyph = 2 };
    public static void Fade(CanvasItem c, Rect2 r, Color from, Color to, bool vertical = false)
    {
        var a = r.Position; var b = r.End;
        c.DrawPolygon(new Vector2[] { a, new(b.X,a.Y), b, new(a.X,b.Y) },
            new[] { from, vertical ? from : to, to, vertical ? to : from });
    }
    public static void Caption(CanvasItem c, string text, float x, float y, int size = 14)
        => c.DrawString(Code, new(x,y), text, HorizontalAlignment.Left, -1, size, Dim);
    public static StyleBoxFlat Box(Color fill, Color edge, int border = 0)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = edge };
        box.SetBorderWidthAll(border);
        box.ContentMarginLeft = box.ContentMarginRight = 12;
        box.ContentMarginTop = box.ContentMarginBottom = 6;
        return box;
    }
    static Theme CreateTheme()
    {
        var theme = new Theme
        {
            DefaultFont = Face(450),
            DefaultFontSize = 17
        };
        foreach (string type in new[] { "Button", "OptionButton", "LineEdit" })
        {
            theme.SetStylebox("normal", type, Box(type == "Button" ? Tile : new Color("19242c"), Rule, 1));
            theme.SetStylebox("hover", type, Box(new Color("294648d9"), Mint, 1));
            theme.SetStylebox("pressed", type, Box(new Color("294844"), Mint, 1));
            theme.SetStylebox("disabled", type, Box(new Color("849faa09"), Rule, 1));
            var focus = Box(Colors.Transparent, Mint);
            focus.BorderWidthBottom = 2;
            theme.SetStylebox("focus", type, focus);
            theme.SetFont("font", type, Strong);
            theme.SetColor("font_color", type, Text);
            theme.SetColor("font_hover_color", type, Mint);
            theme.SetColor("font_pressed_color", type, Mint);
            theme.SetColor("font_disabled_color", type, new Color("77838c"));
            theme.SetConstant("h_separation", type, 12);
        }
        theme.SetColor("font_color", "Label", Text);
        return theme;
    }

    public static Texture2D Texture(string name)
    {
        if (!Cache.TryGetValue(name, out var t))
        {
            string path = "res://scripts/ui/" + name;
            t = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
            Cache[name] = t;
        }
        return t;
    }
    public static Texture2D Icon(string name) => Texture("icons/" + name + ".svg");
    public static string Glyph(Wpn w) => w switch
    {
        Wpn.None => "empty",
        Wpn.Shield => "shield",
        Wpn.Blade or Wpn.HeavyBlade or Wpn.Slicer or Wpn.Lance or Wpn.Saw or Wpn.Baton or Wpn.WaveBlade => "blade",
        Wpn.Missile4 or Wpn.Missile8 or Wpn.VMissile or Wpn.SplitMissile or Wpn.PlasmaMissile or Wpn.HandMissile => "array",
        Wpn.Drone => "drone",
        Wpn.Laser or Wpn.LaserCannon or Wpn.LaserPistol or Wpn.Plasma or Wpn.Pulse => "pulse",
        _ => "burst"
    };
    static readonly string[] Materials = { "scrap", "wire", "rubber", "circuit", "motor", "lens", "cell", "wasp",
        "rocket", "joint", "sentinel", "bastion", "mother", "drive", "gold", "repair" };

    public static Texture2D Art(int item)
    {
        string file = !Items.IsPart(item) ? Materials[item] : (item - 100) switch
        {
            1 => "frame", 5 => "burst", 6 => "blade", 7 => "array", 10 => "heavy", 11 => "light",
            25 => "pulse", 64 => "shield", _ => null
        };
        if (item == 108) return Icon("empty");
        if (file != null) return Texture("items/" + file + ".png");
        return IconCache.Get(item - 100);
    }
    public static void Image(CanvasItem c, Texture2D texture, Rect2 r, Color? tint = null, bool rotate = false)
    {
        if (texture == null) return;
        var dims = texture.GetSize();
        var bounds = rotate ? new Vector2(r.Size.Y, r.Size.X) : r.Size;
        dims *= Mathf.Min(bounds.X / dims.X, bounds.Y / dims.Y);
        if (rotate) c.DrawSetTransform(r.GetCenter(), Mathf.Pi / 2);
        c.DrawTextureRect(texture, new Rect2((rotate ? Vector2.Zero : r.GetCenter()) - dims / 2, dims), false, tint ?? Colors.White);
        if (rotate) c.DrawSetTransform(Vector2.Zero);
    }
    public static void Mark(CanvasItem c, string id, float x, float y, float size, Color color)
        => Image(c, Icon(id), new Rect2(x, y, size, size), color);
    public static void Label(CanvasItem c, string text, float x, float y, int size, Color col,
        float width = -1, HorizontalAlignment align = HorizontalAlignment.Left)
        => c.DrawString(size >= 18 ? Strong : Font, new Vector2(x, y), text, align, width, size, col);
    public static string Clock(float seconds)
    {
        int t = (int)Mathf.Max(0, seconds);
        return $"{t / 60:00}:{t % 60:00}";
    }
    public static void Meter(CanvasItem c, float x, float y, float width, float height, float fraction, Color col, int steps = 1)
    {
        float cell = width / steps, value = Mathf.Clamp(fraction, 0, 1) * steps;
        for (int i = 0; i < steps; i++)
        {
            var r = new Rect2(x + cell * i, y, cell - (steps == 1 ? 0 : 2), height);
            c.DrawRect(r, new Color("6f868c70"));
            if (i < value) c.DrawRect(new Rect2(r.Position, new Vector2(r.Size.X * Mathf.Min(value - i, 1), height)), col);
        }
    }
    public static void Heading(CanvasItem c, float x, float y, float w, string text, string caption = "")
    {
        c.DrawLine(new(x + 2, y), new(x + 9, y - 17), Mint, 6, true);
        Label(c, text, x + 22, y, 22, Text);
        Label(c, caption, x, y, 16, Mint, w, End);
        c.DrawLine(new(x, y + 17), new(x + w, y + 17), Rule);
    }
    public static void Pair(CanvasItem c, float x, float y, float w, string caption, string value, Color? col = null)
    {
        Label(c, caption, x, y, 17, Dim);
        Label(c, value, x, y, 19, col ?? Text, w, End);
    }
    public static void Header(CanvasItem c, string title, string code, string status)
    {
        Mark(c, "wings", 66, 30, 42, Mint);
        Label(c, title, 130, 63, 33, Text);
        Label(c, code, 324, 61, 16, Dim);
        Label(c, status, 1000, 62, 23, Mint, 532, End);
        c.DrawLine(new(66, 102), new(1534, 102), Rule);
        c.DrawLine(new(66, 809), new(1534, 809), Rule);
    }
    public static void Detail(CanvasItem c, Stack st, float x, float y, float w)
    {
        if (st == null)
        {
            Mark(c, "bag", x + w / 2 - 35, y + 172, 70, Rule);
            Label(c, "물품을 선택하세요", x, y + 288, 19, Dim, w, Mid);
            return;
        }
        int id = st.Item, rank = Items.Rar(id);
        var (a, b) = Grid.Dim(st);
        string cat = Items.IsPart(id) ? Db.CatNames[(int)Items.Part(id).Cat] :
            id == Items.Kit ? "소모품" : id is Items.Drive or Items.Gold ? "귀중품" : "회수 재료";
        Pair(c, x, y + 15, w, cat, Items.RarName[rank], Items.RarCol[rank]);
        for (int i = 0; i <= 12; i++) c.DrawLine(new(x + w * i / 12, y + 44), new(x + w * i / 12, y + 266), new Color("99bac60b"));
        for (int i = 0; i <= 7; i++) c.DrawLine(new(x, y + 44 + 31 * i), new(x + w, y + 44 + 31 * i), new Color("99bac60b"));
        Caption(c, id.ToString("000"), x + 12, y + 252, 12);
        Image(c, Art(id), new Rect2(x, y + 32, w, 234));
        string title = Items.Name(st);
        Label(c, title, x, y + 312, title.Length > 13 ? 23 : 30, Text, w);
        c.DrawMultilineString(Font, new Vector2(x, y + 348), Items.Desc(id), HorizontalAlignment.Left, w, 16, 4, Dim);
        c.DrawLine(new(x, y + 435), new(x + w, y + 435), Rule);
        Pair(c, x, y + 465, w, "수량  /  크기", $"{st.N} 개          {a} × {b}");
        Pair(c, x, y + 501, w, "중량", $"{Items.Wt(id) * st.N:0.0}");
        Pair(c, x, y + 537, w, "판매 가치", $"{Items.Val(st) * st.N:N0}  CR", Gold);
    }
    public static Button Action(Node parent, string text, System.Action onClick, bool primary = false, string icon = null)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, 44) };
        if (icon != null) { b.Icon = Icon(icon); b.AddThemeConstantOverride("icon_max_width", 22); }
        if (primary)
        {
            var box = Box(Mint, Mint);
            box.CornerDetail = 1;
            box.CornerRadiusTopLeft = box.CornerRadiusBottomRight = 12;
            b.IconAlignment = HorizontalAlignment.Right;
            var hot = Box(new Color("c4fff4"), Mint);
            hot.CornerDetail = 1;
            hot.CornerRadiusTopLeft = hot.CornerRadiusBottomRight = 12;
            b.AddThemeStyleboxOverride("hover", hot);
            b.AddThemeColorOverride("font_hover_color", Night);
            b.AddThemeColorOverride("icon_hover_color", Night);
            b.AddThemeStyleboxOverride("normal", box);
            b.AddThemeColorOverride("font_color", Night);
            b.AddThemeColorOverride("icon_normal_color", Night);
            b.AddThemeColorOverride("font_focus_color", Night);
            var focus = Box(Colors.Transparent, Colors.White, 2);
            focus.CornerDetail = 1;
            focus.CornerRadiusTopLeft = focus.CornerRadiusBottomRight = 12;
            b.AddThemeStyleboxOverride("focus", focus);
        }
        if (onClick != null) b.Pressed += onClick;
        parent.AddChild(b);
        return b;
    }
    public static Button At(Control owner, Rect2 bounds, string text, System.Action action, bool primary = false, string icon = null)
    {
        var b = Action(owner, text, action, primary, icon);
        b.Position = bounds.Position;
        b.Size = bounds.Size;
        return b;
    }
    public static void Tab(Button b, bool active)
    {
        var style = Box(Colors.Transparent, Mint);
        style.BorderWidthBottom = active ? 3 : 0;
        b.AddThemeStyleboxOverride("normal", style);
        b.AddThemeStyleboxOverride("hover", Box(new Color("98efde19"), Mint));
        b.AddThemeColorOverride("font_color", active ? Mint : Dim);
        b.AddThemeColorOverride("font_focus_color", Mint);
        if (active)
            b.Draw += () => Fade(b, new(Vector2.Zero,b.Size), new Color("98efde00"), new Color("98efde18"), true);
    }
    public static void ListStyle(Button b, bool selected, bool tile = false)
    {
        var style = Box(tile ? new Color("bfced411") : Colors.Transparent, Rule);
        style.BorderWidthBottom = tile ? 0 : 1;
        style.ContentMarginLeft = 18;
        b.AddThemeStyleboxOverride("normal", style);
        if (!selected) return;
        b.Draw += () => {
            Fade(b, new(Vector2.Zero,b.Size), new Color("98efde2c"), new Color("98efde0a"));
            b.DrawRect(new Rect2(0,0,3,b.Size.Y), Mint);
        };
        b.AddThemeColorOverride("font_color", Mint);
    }
    public static void Highlight(Button b)
    {
        var box = Box(new Color("98efde23"), Mint);
        box.BorderWidthLeft = 4;
        b.AddThemeStyleboxOverride("normal", box);
        b.AddThemeColorOverride("font_color", Mint);
        b.AddThemeColorOverride("icon_normal_color", Mint);
    }
    public static void Center(Control c)
    {
        c.Theme = Skin;
        c.AnchorLeft = c.AnchorRight = c.AnchorTop = c.AnchorBottom = .5f;
        c.OffsetLeft = -800;
        c.OffsetRight = 800;
        c.OffsetTop = -450;
        c.OffsetBottom = 450;
    }
    public static ColorRect Shade(Control parent, Color color)
    {
        var shade = new ColorRect { Color = color, MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return shade;
    }
}

public partial class WingCanvas : Control
{
    public Action<WingCanvas> Paint;
    public override void _Draw() => Paint?.Invoke(this);
}
