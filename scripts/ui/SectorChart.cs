using Godot;

// Schematic district hatching stays underneath gameplay markers. Both maps use the
// same world projection for the sector bounds, central landmark, scale and exits.
public static class SectorChart
{
    static readonly Color[] Ink = { new("72c7bd"), new("91d998"), new("e5a167"), new("92bfec") };
    public static void Base(CanvasItem c, Vector2 center, float k, int region, bool briefing)
    {
        var ink = Ink[region];
        float half = City.Half * k;
        var map = new Rect2(center - Vector2.One*half, Vector2.One*half*2);
        c.DrawRect(map, new Color("0a151c"));
        var frame = map.Grow(13);
        c.DrawRect(frame, Wing.Rule, false);
        foreach (int i in new[]{ -1, 1 })
        {
            Vector2 corner = center + Vector2.One * (half+13)*i;
            c.DrawLine(corner, corner-Vector2.Right*24*i, Wing.Mint, 1.5f);
            c.DrawLine(corner, corner-Vector2.Down*24*i, Wing.Mint, 1.5f);
        }
        for (int i = 1; i < 20; i++)
        {
            float p = half*i/10;
            c.DrawLine(map.Position + Vector2.Right*p, map.End - Vector2.Right*(2*half-p), Wing.Rule with { A = .09f });
            c.DrawLine(map.Position + Vector2.Down*p, map.End - Vector2.Down*(2*half-p), Wing.Rule with { A = .09f });
        }
        // Each block represents a pair of 40 m cells. This is a sector overview,
        // not a prediction of the procedurally placed cover in a particular run.
        int tiles = region == 2 ? 10 : 12;
        float cell = half*2 / tiles;
        for (int i = 0; i < tiles; i++)
        for (int j = 0; j < tiles; j++)
        {
            var p = map.Position + new Vector2(i,j)*cell;
            var world = (p + Vector2.One*cell/2 - center)/k;
            if (world.Length() < City.CraterR) continue;
            int n = (i*13 + j*23 + i*j*7 + region) % 17;
            bool zone = City.Tower.HasPoint(world) || City.Roofs.HasPoint(world) || City.Sewer.HasPoint(world);
            if (!zone && (!briefing || n < 5)) continue;
            Color col = ink with { A = (zone ? .22f : .14f) * (briefing ? 1 : .37f) };
            var block = new Rect2(p, Vector2.One*cell).Grow(-3);
            if (region == 1 && !zone) { c.DrawCircle(block.GetCenter(),cell*.36f,col); continue; }
            c.DrawRect(block, col);
            float w = block.Size.X;
            var roof = new Rect2(block.Position, new Vector2(w*(n%3+2)/5, w*.58f));
            if (n%2 == 0) roof.Position += block.Size - roof.Size;
            c.DrawRect(roof, col);
            if (n%3 == 0)
                c.DrawRect(new Rect2(block.GetCenter()-new Vector2(3,7), new Vector2(6,14)), new Color("02121860"));
        }
        foreach (var zone in new[] { City.Tower, City.Roofs, City.Sewer })
            c.DrawRect(new Rect2(center+zone.Position*k, zone.Size*k), ink with { A = .38f }, false);
        if (briefing)
        {
            var nightBlue = new Color("09131a");
            // Trace the service corridors alongside the fixed district boundaries.
            void Lane(float x, float y, float u, float v, Color color, float width)
            {
                var a = center+new Vector2(x,y)*k;
                var b = center+new Vector2(u,v)*k;
                c.DrawLine(a,b,nightBlue,width+4,true);
                c.DrawLine(a,b,color with { A = .26f },width,true);
                c.DrawLine(a,b,nightBlue with { A = .48f },1,true);
            }
            float left = City.Tower.End.X+26, right = City.Roofs.Position.X-26;
            Lane(left,-City.Half,left,150,ink,10);
            Lane(right,-City.Half,right,City.Half,ink,10);
            Lane(-City.Half,left,left,left,ink,10);
            Lane(-City.Half,150,City.Half,150,new Color("5fbbff"),16);
            Lane(left,left,right,right,ink,8);
            Lane(right,-190,-30,0,ink,8);
        }
        float radius = City.CraterR*k;
        c.DrawCircle(center, radius, new Color("0d2024"));
        c.DrawArc(center, radius, 0, Mathf.Tau, 64, ink, 1.5f, true);
        c.DrawArc(center, radius*.84f, 0, Mathf.Tau, 64, ink with { A = .45f }, 1, true);
        if (!briefing) return;
        Wing.Mark(c, "wings", center.X-17, center.Y-16, 34, Wing.Mint);
        Wing.Label(c, "N", map.End.X-23, map.Position.Y+19, 15, Wing.Mint);
        var a = new Vector2(map.Position.X+14,map.End.Y-16);
        c.DrawRect(new Rect2(a-new Vector2(7,25),new Vector2(68,32)), Wing.Night);
        c.DrawLine(a,a+Vector2.Right*100*k, Wing.Mint, 2);
        Wing.Label(c, "100 m", a.X+2,a.Y-7,13,Wing.Text);
        for (int i = 0; i < 3; ++i)
        {
            var pos = City.ExitAnchor(i);
            Exit(c, center+new Vector2(pos.X,pos.Z)*k, i, Wing.Mint, false);
        }
    }
    public static void Exit(CanvasItem c, Vector2 p, int index, Color color, bool active)
    {
        Vector2[] v = { p+Vector2.Up*20, p+Vector2.Right*20, p+Vector2.Down*20, p+Vector2.Left*20, p+Vector2.Up*20 };
        c.DrawColoredPolygon(v[..4], active ? color : Wing.Night);
        c.DrawPolyline(v, color, 2, true);
        Wing.Label(c, ((char)('A'+index)).ToString(),p.X-15,p.Y+6,18,active ? Wing.Night : color,30,Wing.Mid);
    }
}
