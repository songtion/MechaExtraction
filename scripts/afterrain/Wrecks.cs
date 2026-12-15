using Godot;
using System.Collections.Generic;

// Static shells registered at the original axle midpoint projected to the road.
// Both types share the same weathering pass and retain City's collision boxes.
public sealed class RainWrecks
{
    const float Cell = 96f;
    readonly Dictionary<(int X, int Z, bool Bus), List<(Transform3D Pose, Color Paint)>> fleet = new();

    public void Car(Transform3D pose, Color paint, bool bus)
    {
        var p = pose.Origin;
        var key = (Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Z / Cell), bus);
        if (!fleet.TryGetValue(key, out var entries)) fleet[key] = entries = new();
        entries.Add((pose, paint));
    }

    public void Emit(Node3D root)
    {
        if (fleet.Count == 0) return;
        var shader = new ShaderMaterial { Shader = new Shader { Code = Weather } };
        AfterRain.BindSurface(shader, "alloy");
        AfterRain.BindSurface(shader, "patina");
        root.Call("bind_weather", shader);
        const string atlas = "res://scripts/afterrain/patina.png";
        if (ResourceLoader.Exists(atlas) && GD.Load<Texture2D>(atlas) is { } oxide)
        {
            shader.SetShaderParameter("oxide", oxide);
            shader.SetShaderParameter("painted", true);
        }
        var sedan = new Coach(false).Make();
        var transit = new Coach(true).Make();
        var contact = new ShaderMaterial { Shader = new Shader { Code = Contact }, RenderPriority = -16 };
        var small = new PlaneMesh { Size = new Vector2(3.08f, 5.59f) };
        var large = new PlaneMesh { Size = new Vector2(3.84f, 11.9f) };
        foreach (var (key, entries) in fleet)
        {
            var center = new Vector3((key.X + .5f) * Cell, 0, (key.Z + .5f) * Cell);
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = key.Bus ? transit : sedan, UseCustomData = true, InstanceCount = entries.Count };
            var shade = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = key.Bus ? large : small, UseCustomData = true, InstanceCount = entries.Count };
            for (int i = 0; i < entries.Count; i++)
            {
                var (pose, color) = entries[i];
                // Preserve the bus body's roll, but seat its high tire on the
                // road. The contact sheet follows road height, including pits.
                float settle = key.Bus ? Mathf.Abs(pose.Basis.X.Y) * 1.16f : 0f;
                mm.SetInstanceTransform(i, pose.Translated(-center - Vector3.Up * settle));
                color.A = key.Bus ? 1 : 0;
                mm.SetInstanceCustomData(i, color);
                var flat = new Basis(Vector3.Up, Mathf.Atan2(pose.Basis.Z.X, pose.Basis.Z.Z));
                shade.SetInstanceTransform(i, new Transform3D(flat, pose.Origin - center + Vector3.Up * .012f));
                shade.SetInstanceCustomData(i, color);
            }
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = shader,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled, Position = center,
                VisibilityRangeEnd = key.Bus ? 195 : 160, VisibilityRangeEndMargin = 8 });
            root.AddChild(new MultiMeshInstance3D { Multimesh = shade, MaterialOverride = contact,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled, Position = center,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = 120, VisibilityRangeEndMargin = 6 });
        }
        fleet.Clear();
    }

    // One indexed surface per vehicle. UV2 assigns the finish, UV addresses
    // details in the local pane, wheel hub, lamp or grille.
    enum Finish { Body, Rubber, Steel, Glass, Hub, Grille, Lamp, Stop, Signal, Ivory, Black, Plate }
    sealed class Coach(bool bus)
    {
        static readonly Vector3 X = Vector3.Right, Y = Vector3.Up, Z = Vector3.Back;
        readonly List<Vector3> p = new(), n = new();
        readonly List<Vector2> uv = new(), parts = new();
        readonly List<int> indices = new();
        int pane;
        bool coarse;
        readonly float w = bus ? 1.28f : .93f, len = bus ? 5.18f : 2.364f;
        readonly float radius = bus ? .464f : .354f, axle = bus ? 3.32f : 1.426f;
        readonly float belt = bus ? 1.13f : .819f, bottom = bus ? .235f : .147f;
        readonly float bend = bus ? .242f : .363f;

        // Move painted panels, glazing and trim together. The nose rolls down
        // into the bumper. One lamp corner and the hatch have folded inward.
        Vector3 Shape(Vector3 a)
        {
            if (bus) return a;
            float x = a.X, z = a.Z;
            // The shoulder rises towards the boot. Bend the entire front
            // quarter together, so the seals and lamp surrounds meet the skin.
            float nose = Mathf.SmoothStep(1.88f,2.387f,-z);
            float crush = Mathf.SmoothStep(.14f,.86f,x)*nose;
            float top = Mathf.SmoothStep(.48f,.939f,a.Y);
            float slope = Mathf.SmoothStep(.795f,1.33f,a.Y);
            a.Y += top*(.018f*z-.046f*nose) - .107f*crush - .028f*slope*x*x;
            a.Z += crush*(.141f+.061f*Mathf.Sin(a.Y*8f));
            a.Z -= Mathf.SmoothStep(1.99f,2.38f,z)*Mathf.SmoothStep(.08f,.89f,-x)*.133f;
            a.X *= 1 - .086f*Mathf.SmoothStep(1.9f,2.41f,Mathf.Abs(z));
            a.X *= .954f+.046f*Mathf.SmoothStep(.13f,.353f,a.Y);
            return a;
        }

        void Vertex(Vector3 a, Vector3 norm, Vector2 coord, Finish id)
        {
            // Compress the last tread segment into a small flat contact patch.
            if (id == Finish.Rubber && a.Y < radius * .11f) a.Y = 0;
            if (!bus && id == Finish.Body && a.Y > 1.324f && norm.Y > .12f)
            {
                var curve = new Vector3(a.X*.56f,1f,(a.Z-.31f)*.32f).Normalized();
                norm = norm.Lerp(curve,.57f).Normalized();
            }
            p.Add(a); n.Add(norm); uv.Add(coord); parts.Add(new Vector2((int)id, id == Finish.Glass ? pane : 0));
        }

        void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Finish id)
        {
            if (!bus && (id != Finish.Rubber || Mathf.Abs(a.Z)>1.8f) && id != Finish.Hub)
            {
                a = Shape(a); b = Shape(b); c = Shape(c); d = Shape(d);
            }
            int k = p.Count;
            var norm = (c - a).Cross(d - b).Normalized();
            bool flip = norm.Dot(outward) > 0;
            if (!flip) norm = -norm;
            Vertex(a, norm, Vector2.Down, id);
            Vertex(b, norm, Vector2.One, id);
            Vertex(c, norm, Vector2.Right, id);
            Vertex(d, norm, Vector2.Zero, id);
            int j = flip ? k + 3 : k + 1, l = flip ? k + 1 : k + 3;
            indices.Add(k); indices.Add(j); indices.Add(k + 2);
            indices.Add(k); indices.Add(k + 2); indices.Add(l);
        }

        void Patch(Vector3 center, Vector3 across, Vector3 up, Vector3 normal, Finish id)
        {
            var a = center - (across + up) * .5f;
            Q(a, a + across, a + across + up, a + up, normal, id);
        }

        static Vector3[] Ring(float x, float y, float front, float rear, float r) =>
        [
            new(-x+r,y,front), new(x-r,y,front), new(x-r*.26f,y,front+r*.26f),
            new(x,y,front+r), new(x,y,rear-r), new(x-r*.26f,y,rear-r*.26f),
            new(x-r,y,rear), new(-x+r,y,rear), new(-x+r*.26f,y,rear-r*.26f),
            new(-x,y,rear-r), new(-x,y,front+r), new(-x+r*.26f,y,front+r*.26f)
        ];

        void Belt(Vector3[] a, Vector3[] b, Finish id, bool cut = false)
        {
            for (int j = 0; j < 12; j++)
            {
                if (cut && (j == 3 || j == 9)) continue;
                int m = (j + 1) % 12;
                var normal = (a[m] - a[j]).Cross(Y);
                Q(a[j], a[m], b[m], b[j], -normal, id);
            }
        }

        void Lid(Vector3[] a, Finish id)
        {
            for (int j = 1; j < 11; j += 2) Q(a[0], a[j], a[j + 1], a[j + 2], Y, id);
        }

        void Wheel(Vector3 o, Vector3 outward)
        {
            // Hollow wheel opening, folded fender lip and recessed liner.
            float r = radius, opening = r + .051f;
            int segments = coarse ? 6 : 12;
            for (int j = 0; j < segments; j++)
            {
                Vector3 Arch(float a, float b) => o + (Y * Mathf.Sin(a) + Z * Mathf.Cos(a)) * b;
                float t = Mathf.Pi * j / segments, u = Mathf.Pi * (j + 1) / segments;
                var a = Arch(t, opening);
                var b = Arch(u, opening);
                var c = Arch(t, opening + .045f);
                var d = Arch(u, opening + .045f);
                var e = a + outward * .026f;
                var f = b + outward * .026f;
                Q(e, f, d, c, outward, Finish.Body);
                Q(c, d, d + Y * (belt - d.Y), c + Y * (belt - c.Y), outward, Finish.Body);
                Q(e, f, b - outward * .218f, a - outward * .218f, o - (a + b) * .5f, Finish.Black);
            }
            for (int s = -1; s <= 1; s += 2)
                Patch(o + Z * (s * (opening + .0225f)) - Y * ((radius - bottom) / 2),
                    Z * .045f, Y * (radius - bottom), outward, Finish.Body);

            int spokes = coarse ? 10 : 20;
            for (int j = 0; j < spokes; j++)
            {
                Vector3 Rad(int i) => Y * Mathf.Cos(Mathf.Tau * i / spokes) + Z * Mathf.Sin(Mathf.Tau * i / spokes);
                var a = Rad(j);
                var b = Rad(j + 1);
                var lip = o + outward * .017f;
                var hub = o - outward * (coarse ? 0 : .041f);
                Q(o + a * r - outward * .232f, o + b * r - outward * .232f, o + b * r, o + a * r, a + b, Finish.Rubber);
                if (coarse)
                    Q(o + a * r, o + b * r, hub + b * (r * .61f), hub + a * (r * .61f), outward, Finish.Rubber);
                else
                {
                    var edge = o + outward * .009f;
                    Q(o + a*r,o + b*r,lip + b*(r*.86f),lip + a*(r*.86f),outward,Finish.Rubber);
                    Q(lip+a*(r*.86f),lip+b*(r*.86f),edge+b*(r*.63f),edge+a*(r*.63f),outward,Finish.Rubber);
                    Q(edge+a*(r*.63f),edge+b*(r*.63f),hub+b*(r*.54f),hub+a*(r*.54f),outward,Finish.Steel);
                }
                int k = p.Count;
                Vertex(hub + outward*.022f, outward, Vector2.Zero, Finish.Hub);
                Vertex(hub + a * (r * (coarse ? .61f : .54f)), outward, new Vector2(a.Y, a.Z), Finish.Hub);
                Vertex(hub + b * (r * (coarse ? .61f : .54f)), outward, new Vector2(b.Y, b.Z), Finish.Hub);
                indices.Add(k);
                indices.Add(outward.X > 0 ? k + 2 : k + 1);
                indices.Add(outward.X > 0 ? k + 1 : k + 2);
            }
        }

        void Sides(Vector3 outward)
        {
            float gap = radius + .096f;
            var at = outward * w;
            void Fill(float start, float end)
            {
                float h = belt - bottom;
                Patch(at + Z * ((start + end) * .5f) + Y * (bottom + h * .5f),
                    Z * (end - start), Y * h, outward, Finish.Body);
            }
            Fill(-len + bend, -axle - gap);
            Fill(-axle + gap, axle - gap);
            Fill(axle + gap, len - bend);
            Patch(at + Y * (bottom + .041f) + outward * .009f, Z * (2 * (axle - gap)), Y * .083f, outward, Finish.Black);
            foreach (float z in new[] { -axle, axle })
            {
                var o = at + Y * radius + Z * z;
                Wheel(o, outward);
                Patch(o - outward * .219f + Y * .093f, Z * (gap * 2), Y * (2 * radius - .06f), outward, Finish.Black);
            }
            if (coarse) return;
            if (!bus)
            {
                // Folded rocker, concave swage and one surviving door mirror.
                var origin = at+outward*.003f;
                var l = origin-Z*.965f; var r = origin+Z*.965f;
                Q(l+Y*.282f,r+Y*.282f,r+Y*.421f+outward*.024f,l+Y*.374f+outward*.024f,outward,Finish.Body);
                Q(l+Y*.374f+outward*.024f,r+Y*.421f+outward*.024f,r+Y*.51f,l+Y*.44f,outward,Finish.Body);
                if (outward.X < 0)
                {
                    var a = at - Z*.797f + Y*.948f;
                    Patch(a-outward*.035f,outward*.152f,Y*.057f,Z,Finish.Black);
                    Patch(a+outward*.052f+Y*.055f,outward*.175f,Y*.113f,Z,Finish.Black);
                    Patch(a+outward*.05f+Y*.055f+Z*.009f,outward*.156f,Y*.087f,Z,Finish.Steel);
                    Patch(a+outward*.052f+Y*.111f-Z*.047f,outward*.175f,Z*.095f,Y,Finish.Body);
                    Patch(a+outward*.052f+Y*.055f-Z*.095f,outward*.175f,Y*.113f,-Z,Finish.Body);
                }
            }
            int doors = bus ? 5 : 2;
            float edge = axle - gap;
            for (int i = 0; i <= doors; i++)
            {
                float z = Mathf.Lerp(-edge, edge, (float)i / doors);
                var atDoor = at + outward * (bus ? .006f : .028f) + Z * z;
                Patch(atDoor + Y * ((belt + bottom) * .5f), Z * .014f, Y * (belt - bottom), outward, Finish.Black);
                if (i == 0) continue;
                Patch(atDoor - Z * .19f + Y * (belt - .057f) + outward * .007f, Z * .167f, Y * .044f, outward, Finish.Black);
                Patch(atDoor - Z * .19f + Y * (belt - .051f) + outward * .013f, Z * .141f, Y * .018f, outward, Finish.Steel);
            }
            Patch(at + outward * .01f + Y * (belt - .013f), Z * (len - bend) * 2, Y * .019f, outward, Finish.Steel);
            if (bus)
                Patch(at + outward * .01f + Y * (belt - .072f), Z * (len - bend) * 2, Y * .086f, outward, Finish.Ivory);
        }

        void Cabin()
        {
            float h = bus ? 1.243f : .902f, top = bus ? 2.525f : 1.312f;
            float side = bus ? 1.237f : .864f, head = bus ? 1.205f : .7f;
            float start = bus ? -5.11f : -1.082f, end = bus ? 5.11f : 1.767f;
            var sill = Ring(side, h, start, end, .119f);
            var roof = Ring(head, top, bus ? -4.938f : -.246f, bus ? 5.046f : 1.113f, .135f);
            var lip = Ring(head - .055f, top + (bus ? .062f : .036f), roof[0].Z + .115f, roof[6].Z - .098f, .184f);
            var cap = Ring(head - .173f, bus ? 2.7f : 1.385f, lip[0].Z + .133f, lip[6].Z - .097f, .152f);
            // The pillars are the only solid portions of the window band.
            for (int j = 0; j < 12; ++j)
            {
                if (j%3 == 0) continue;
                int m = (j+1)%12;
                Q(sill[j],sill[m],roof[m],roof[j],Y.Cross(sill[m]-sill[j]),Finish.Body);
            }
            Belt(roof, lip, Finish.Body);
            Belt(lip, cap, bus ? Finish.Ivory : Finish.Body);
            Lid(cap, bus ? Finish.Ivory : Finish.Body);

            foreach (int j in new[] { 0, 3, 6, 9 })
            {
                var normal = Y.Cross(sill[j + 1] - sill[j]).Normalized();
                int panes = j % 2 == 0 ? 1 : (bus ? 8 : 2);
                // Keep the centre post nearly vertical through the rake of
                // the roof, unlike a cross-section interpolated trapezoid.
                Vector3 P(float u, float v)
                {
                    var a = sill[j].Lerp(sill[j+1],u);
                    var b = roof[j].Lerp(roof[j+1],u);
                    if (!bus && j%2==1)
                    {
                        a.Z -= .188f*4*u*(1-u);
                        b.Z -= .251f*4*u*(1-u);
                    }
                    return a.Lerp(b,v);
                }
                for (int k = 0; k < panes; k++)
                {
                    float x0 = (float)k/panes, x1 = (float)(k+1)/panes;
                    float pad = (bus ? .035f : .026f)/panes;
                    float topEdge = bus && j==0 ? .797f : .926f;
                    var hull = new[] {P(x0,0),P(x1,0),P(x1,1),P(x0,1)};
                    var rim = new[] {P(x0+pad,.061f),P(x1-pad,.061f),P(x1-pad,topEdge),P(x0+pad,topEdge)};
                    var inside = new[] {P(x0+pad*1.49f,.108f),P(x1-pad*1.49f,.108f),P(x1-pad*1.49f,topEdge-.039f),P(x0+pad*1.49f,topEdge-.039f)};
                    for (int i=0;i<4;i++) inside[i]-=normal*(bus ? .039f : .016f);
                    for (int i=0;i<4;i++)
                    {
                        int m = (i+1)%4;
                        if (!coarse) Q(hull[i],hull[m],rim[m],rim[i],normal,Finish.Body);
                        var frame = coarse ? hull : rim;
                        Q(frame[i],frame[m],inside[m],inside[i],normal,Finish.Black);
                    }
                    pane=j*8+k;
                    Q(inside[0],inside[1],inside[2],inside[3],normal,Finish.Glass);
                    if (!bus && !coarse)
                    {
                        var edge = normal*.003f;
                        Q(P(x0,.016f)+edge,P(x1,.016f)+edge,P(x1,.045f)+edge,P(x0,.045f)+edge,normal,Finish.Steel);
                    }
                    if (bus && j==0)
                        Q(P(.27f,.834f)+normal*.009f,P(.73f,.834f)+normal*.009f,P(.73f,.96f)+normal*.009f,P(.27f,.96f)+normal*.009f,normal,Finish.Plate);
                }
            }
        }

        void Lights(Vector3 normal)
        {
            bool front = normal.Z < 0;
            Vector3 offset = normal * (len + .007f);
            float y = belt - (bus ? .13f : .103f);
            if (!bus)
            {
                // Recessed plate panel and wraparound, stepped lamps. The boot
                // sits clear of the rear glass, with an independent lower valance.
                Vector3 P(float x, float height, float depth=0)
                {
                    float t = Mathf.Abs(x);
                    float taper = Mathf.Max(0,t-.567f)*.35f + Mathf.Max(0,t-.836f)*2.23f;
                    return normal*(len+depth-taper) + X*x+Y*height;
                }
                void Panel(float left,float right,float lo,float hi,float depth,Finish mat)
                {
                    Q(P(left,lo,depth),P(right,lo,depth),P(right,hi,depth),P(left,hi,depth),normal,mat);
                }
                Panel(-.582f,.582f,.186f,.29f,.044f,Finish.Black);
                Panel(-.555f,.555f,.474f,.744f,.014f,front ? Finish.Grille : Finish.Black);
                Panel(-.514f,.514f,.485f,.633f,.019f,front ? Finish.Grille : Finish.Body);
                Panel(-.303f,.303f,.49f,.646f,.029f,Finish.Black);
                Panel(-.25f,.25f,.506f,.63f,.035f,Finish.Plate);
                Panel(-.565f,.565f,.758f,.78f,.019f,Finish.Steel);
                if (front)
                {
                    Panel(-.61f,.61f,.294f,.428f,.069f,Finish.Grille);
                    Panel(-.498f,.498f,.642f,.757f,.024f,Finish.Grille);
                    if (!coarse) for (int i=0;i<3;i++)
                        Panel(-.429f,.429f,.656f+.037f*i,.662f+.037f*i,.03f,Finish.Steel);
                }
                else
                {
                    Panel(-.521f,.521f,.651f,.736f,.025f,Finish.Stop);
                    Panel(-.075f,.075f,.657f,.741f,.035f,Finish.Black);
                    Panel(-.039f,.039f,.675f,.726f,.043f,Finish.Steel);
                    Panel(-.589f,.589f,.437f,.46f,.062f,Finish.Black);
                    Panel(-.578f,.578f,.36f,.38f,.066f,Finish.Steel);
                    Panel(-.628f,-.438f,.178f,.248f,.065f,Finish.Grille);
                }
                foreach (float sign in new[] {-1f,1f})
                {
                    bool lost = front && sign > 0;
                    Vector3 Lens(float u, float v, float relief)
                    {
                        float x = Mathf.Lerp(front ? .433f : .355f,.876f,u);
                        return P(x*sign,(front ? .681f : .69f)+.024f*u+v*(.078f+.018f*u),
                            .046f+relief-.018f*u);
                    }
                    void Strip(float a,float b,float lo,float hi,float depth,Finish mat)
                    {
                        Q(Lens(a,lo,depth),Lens(b,lo,depth),Lens(b,hi,depth),Lens(a,hi,depth),normal+X*(sign*b),mat);
                    }
                    for (int i=0;i<4;i++)
                    {
                        float a=i*.25f,b=(i+1)*.25f;
                        Strip(a,b,-1.07f,1.04f,0,Finish.Black);
                        var mat=lost ? Finish.Grille : (front ? Finish.Lamp : Finish.Stop);
                        Strip(a,b,-.83f,.88f,.005f,mat);
                        if (coarse) continue;
                        Strip(a,b,-.54f,-.21f,.011f,lost ? Finish.Black : (i>1 ? Finish.Signal : Finish.Lamp));
                        Strip(a,b,-.18f,-.089f,.012f,Finish.Black);
                    }
                    Panel(.601f*sign,.772f*sign,.312f,.361f,.076f,front ? Finish.Black : Finish.Stop);
                    if (!coarse && !front)
                        Panel(.478f*sign,.497f*sign,.454f,.64f,.061f,Finish.Black);
                }
                return;
            }
            Patch(offset + Y * y, X * (w - bend) * 2, Y * .232f, normal, Finish.Black);
            Patch(offset + normal * .018f + Y * y, X * w * .84f, Y * .169f, normal, front ? Finish.Grille : Finish.Body);
            foreach (int s in new[] { -1, 1 })
            {
                var pos = offset + normal * .013f + Y * y + X * (w * .583f * s);
                Patch(pos, X * (w * .29f), Y * .15f, normal, front ? Finish.Lamp : Finish.Stop);
                Patch(pos + X * (s * w * .179f), X * (w * .052f), Y * .15f, normal, Finish.Signal);
            }
            Patch(offset + Y * .383f + normal * .041f, X * w * .87f, Y * .12f, normal, Finish.Grille);
            Patch(offset + Y * .459f + normal * .049f, X * .387f, Y * .11f, normal, Finish.Plate);
        }

        void Assemble()
        {
            var floor = Ring(w, bottom, -len, len, bend);
            var line = Ring(w, belt, -len, len, bend);
            var shoulder = Ring(w - .017f, belt + (bus ? .078f : .046f), -len + .028f, len - .024f, bend);
            var deck = Ring(w - .062f, bus ? 1.243f : .89f, -len + .138f, len - .119f, bend);
            Belt(floor, line, Finish.Body, true);
            Belt(line, shoulder, Finish.Body);
            Belt(shoulder, deck, Finish.Body);
            if (!bus)
            {
                var hood = Ring(w-.066f,.903f,-2.169f,2.216f,.154f);
                Belt(deck, hood, Finish.Body);
                if (coarse) Lid(hood, Finish.Body);
                else
                {
                    // Crown the bonnet along two ridge lines, collapse the
                    // passenger-side metal and leave a visible shut line.
                    Vector3 Deck(float u, float v)
                    {
                        float flutes = Mathf.Exp(-124*(Mathf.Abs(u)-.788f)*(Mathf.Abs(u)-.788f));
                        float dent = Mathf.Exp(-19*(u-.55f)*(u-.55f)-12*(v-.22f)*(v-.22f));
                        return new Vector3(u*.711f,.903f+(1-u*u)*(.023f+.048f*v-.231f*dent+.048f*flutes),
                            Mathf.Lerp(-2.169f,-1.075f,v));
                    }
                    for (int i=0;i<10;i++)
                    {
                        float u=i/5f-1, t=(i+1)/5f-1;
                        for (int j=0;j<4;j++)
                            Q(Deck(u,j/4f),Deck(t,j/4f),Deck(t,(j+1)/4f),Deck(u,(j+1)/4f),Y,Finish.Body);
                        Q(Deck(u,1),Deck(t,1),new(t*.711f,.903f,-1.046f),new(u*.711f,.903f,-1.046f),Y,Finish.Black);
                        var a = X*(u*.711f); var b = X*(t*.711f);
                        Vector3 Boot(Vector3 x, float z) => x+Y*(.903f+.03f*(1-Mathf.Pow(x.X/.711f,2))*(z-1.71f)*1.95f)+Z*z;
                        Q(Boot(a,1.71f),Boot(b,1.71f),Boot(b,2.218f),Boot(a,2.218f),Y,Finish.Body);
                        Q(Boot(a,2.218f),Boot(b,2.218f),b+Z*2.218f+Y*.894f,a+Z*2.218f+Y*.894f,Z,Finish.Black);
                    }
                    Patch(Y*.903f+Z*.346f,X*1.422f,Z*2.79f,Y,Finish.Body);
                    foreach(int side in new[]{-1,1})
                    {
                        var a = X*(side*.711f)+Y*.903f;
                        var b = X*(side*.864f)+Y*.903f;
                        Q(a-Z*2.169f,b-Z*2.015f,b+Z*2.062f,a+Z*2.216f,Y,Finish.Body);
                        Patch(a+Y*.004f-Z*1.622f,X*.009f,Z*1.067f,Y,Finish.Black);
                        Patch(a+Y*.008f+Z*1.964f,X*.011f,Z*.504f,Y,Finish.Black);
                    }
                }
            }
            else Lid(deck, Finish.Body);
            var bumper = Ring(w + .008f, .311f, -len - .046f, len + .046f, bend + .05f);
            var ridge = Ring(w + .016f, .538f, -len - .05f, len + .05f, bend + .05f);
            for (int i = 0; i < 12; i++)
            {
                if (i is 3 or 9) continue;
                int j = (i + 1) % 12;
                var dir = Y.Cross(bumper[j] - bumper[i]);
                Q(bumper[i], bumper[j], ridge[j], ridge[i], dir, Finish.Rubber);
                Q(ridge[i], ridge[j], line[j].Lerp(floor[j], .36f), line[i].Lerp(floor[i], .36f), dir, Finish.Steel);
            }
            Patch(Y * bottom, X * (w - .22f) * 2, Z * (len - bend) * 2, -Y, Finish.Black);
            Sides(X); Sides(-X);
            Cabin();
            Lights(-Z); Lights(Z);
        }

        public ArrayMesh Make()
        {
            Assemble();
            int[] near = indices.ToArray();
            indices.Clear();
            coarse = true;
            Assemble();
            using var lods = new Godot.Collections.Dictionary();
            lods.Add(.062f, indices.ToArray());
            using var a = new Godot.Collections.Array();
            a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = p.ToArray();
            a[(int)Mesh.ArrayType.Normal] = n.ToArray();
            a[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            a[(int)Mesh.ArrayType.TexUV2] = parts.ToArray();
            a[(int)Mesh.ArrayType.Index] = near;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, lods);
            return mesh;
        }
    }

    // Two triangles per vehicle. A rounded undertray and four independent
    // tread footprints attenuate wet asphalt without painting a dark halo.
    const string Contact = """
shader_type spatial;
render_mode unshaded, depth_draw_never, blend_mix;
varying vec2 local_pos;
varying float bus;
void vertex() {
    local_pos=VERTEX.xz;
    bus=INSTANCE_CUSTOM.a;
}
void fragment() {
    vec2 p=abs(local_pos);
    vec2 half_size=mix(vec2(.89,2.25),vec2(1.24,5.12),bus);
    vec2 d=p-half_size+vec2(.32);
    float sd=length(max(d,vec2(0.)))+min(max(d.x,d.y),0.)-.32;
    float body=1.-smoothstep(-.24,.49,sd);
    vec2 wheel=p-mix(vec2(.815,1.426),vec2(1.165,3.32),bus);
    vec2 pad=max(abs(wheel)-vec2(.103,.107),vec2(0.));
    float tire=1.-smoothstep(.008,.265,length(pad*vec2(1.08,.84)));
    float shade=mix(.82*body,.972,tire);
    ALBEDO=vec3(.009,.008,.016);
    ALPHA=shade*(1.-smoothstep(42.,84.,length(VERTEX)));
}
""";

    const string Weather = """
shader_type spatial;
#include "res://scripts/afterrain/exposure.gdshaderinc"
render_mode cull_disabled, diffuse_lambert_wrap;
uniform sampler2D oxide : filter_linear_mipmap, repeat_enable;
uniform sampler2D patina_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D patina_orm : filter_linear_mipmap, repeat_enable;
uniform sampler2D alloy_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D alloy_orm : filter_linear_mipmap, repeat_enable;
uniform bool painted = false;
varying vec3 coord;
varying vec3 axis;
varying vec4 livery;
varying float seed;

float hatch(vec2 v) {
    vec3 q = fract(v.xyx * vec3(.1093,.1137,.1491));
    q += dot(q, q.zyx+31.73);
    return fract((q.x+q.y)*q.z);
}

void vertex() {
    coord=VERTEX;
    axis=abs(NORMAL);
    livery=INSTANCE_CUSTOM;
    seed=floor(hatch(MODEL_MATRIX[3].xz)*128.)/128.;
    if (livery.a<.5) {
        // All cuts are made above the same sill; glass and rubber follow.
        float top=smoothstep(.912,1.338,coord.y);
        float rear=smoothstep(.12,1.03,coord.z);
        float estate=step(.48,seed)*(1.-step(.68,seed));
        float crushed=1.-step(.31,seed);
        VERTEX.z+=top*(estate*.431*rear+.116*(seed-.5));
        VERTEX.y+=top*(estate*.054-crushed*(.126+.115*coord.x+.067*rear));
        VERTEX.x+=top*crushed*.101;
        float lean=(fract(seed*317.)-.5)*.076;
        VERTEX.y-=.021+.039*crushed+lean*VERTEX.x;
        coord=VERTEX;
    }
}

void fragment() {
    vec2 q=axis.y>max(axis.x,axis.z) ? coord.xz : vec2(axis.x>axis.z ? coord.z : coord.x,coord.y);
    vec2 at=q*vec2(.4,.46)+seed*5.17;
    vec3 fleck=painted ? texture(oxide,at).rgb : vec3(.44);
    float roughness=.74;
    float metal=.13;
    float glass=0.;
    float part=UV2.x;
    vec3 metal_data=texture(alloy_orm,at).rgb;
    vec2 flake=texture(alloy_normal,at).rg*2.-1.;
    vec3 finish=texture(patina_orm,at).rgb;
    flake+=(texture(patina_normal,at).rg*2.-1.)*.72;
    float fine=mix(hatch(floor(q*151.)),.5,smoothstep(.002,.011,length(fwidth(q))));
    float grime=dot(fleck,vec3(.21,.63,.16));
    float weather=smoothstep(.11,.48,.35-grime+fine*.075+seed*.16);
    vec3 c=vec3(.027,.022,.025);
    if (part<.5) {
        vec3 paint=pow(max(livery.rgb,vec3(.003)),vec3(1.38));
        if(livery.a>.5 && coord.y>1.24) paint=mix(paint,vec3(.46,.43,.36),.84);
        c=mix(paint,vec3(.28,.245,.208),.13);
        float lip=smoothstep(.0,.035,min(UV.y,1.-UV.y));
        if (axis.y>.65 && livery.a<.5) lip=1.;
        float lower=1.-smoothstep(.29,1.02,coord.y);
        float streak=painted ? texture(oxide,q*vec2(1.31,.13)-seed*3.47).r : .45;
        float pit=.63-grime*.86-streak*.28+fine*.074+lower*.084+(1.-lip)*.121;
        float rust=smoothstep(.163,.324,pit+seed*.052);
        weather=max(weather,rust);
        c*=.56+.33*grime+.105*lip;
        c=mix(c,mix(vec3(.072,.032,.019),vec3(.237,.078,.026),streak),weather*.91);
        c*=1.-.28*lower;
        float wheel_dirt=length(vec2(abs(coord.z)-mix(1.426,3.32,livery.a),coord.y-mix(.354,.464,livery.a)));
        c*=1.-.42*axis.x*(1.-smoothstep(.14,.38,wheel_dirt-mix(.354,.464,livery.a)))*(.53+.47*weather);
        c=mix(c,vec3(.108,.113,.052),axis.y*smoothstep(.38,.64,fleck.g-fleck.r*.36)*.71);
        roughness=mix(.37+.36*weather,metal_data.g,.44);
        metal=metal_data.b*(.16+.54*lip)*(1.-weather);
    } else if (part<1.5) {
        float ribs=axis.x<.54 ? .15*step(.8,fract(UV.y*4.)) : 0.;
        c=vec3(.033,.032,.034)*(.47+grime+ribs);
        roughness=.97;
    } else if (part<2.5) {
        c=mix(vec3(.31,.295,.266),vec3(.17,.058,.026),weather);
        metal=metal_data.b*(1.-.58*weather);
        roughness=metal_data.g;
    } else if (part<3.5) {
        float pane_id=floor(UV2.y+.5);
        float key=floor(seed*128.+.5)/128.;
        float crack=hatch(vec2(pane_id+1.,key*21.));
        float chip=hatch(vec2(key*49.,pane_id+3.));
        float side=floor(pane_id/8.);
        float active_pane=step(.5,hatch(vec2(side+4.,key*8.)));
        float damaged=step(.62,crack);
        if (livery.a<.5 && mod(side,2.)>.5)
            damaged=step(.29,hatch(vec2(key*13.,side)))*(1.-abs(active_pane-mod(pane_id,2.)));
        vec2 p=UV-vec2(.15+.69*chip,.18+.63*crack);
        p.x*=mix(1.27,2.16,axis.z);
        // Intersect the shattered opening with a skewed polygon. Each glass
        // shard has a different split angle and stops at a different depth.
        vec2 g=vec2(p.x+p.y*.39,p.y-p.x*.22);
        float a=atan(g.y,g.x+.00001)/6.283185+chip;
        float l=length(g);
        float sector=floor(a*13.);
        vec2 dice=vec2(hatch(vec2(sector,key)),hatch(vec2(sector,chip)));
        float split=fract(a*13.)-.18-.63*dice.x;
        float fracture=abs(split+.038*sin(l*96.+sector)+.16*(dice.y-.5)*l)*l;
        float pixel=min(.016,length(fwidth(g))*.47);
        float star=(1.-smoothstep(.0007,.002+pixel,fracture))*step(l,.1+dice.y*.574);
        float cut=max(max(abs(g.x-.026),abs(g.y)*1.25),abs(g.y+g.x)*.68);
        float torn=.057+.133*chip+.037*(dice.x-.5)+.024*(fine-.5);
        float broken=1.-smoothstep(torn-.004,torn+pixel,cut);
        broken=max(broken,step(.67,chip)*(1.-smoothstep(.81,.86,UV.y+.05*hatch(vec2(floor(32.*UV.x),key))+.054*grime)));
        c=mix(vec3(.009,.015,.026),vec3(.099,.166,.191),.88-.68*UV.y);
        c+=damaged*vec3(.168,.173,.184)*star*(1.-smoothstep(.19,.62,l));
        c=mix(c,vec3(.008,.009,.014),broken*damaged);
        c*=.66+grime*.56;
        float shade=1.-smoothstep(.023,.136,min(min(UV.y,1.-UV.y),min(UV.x,1.-UV.x)));
        float seal=1.-smoothstep(.016,.036,min(min(UV.y,1.-UV.y),min(UV.x,1.-UV.x)));
        c*=1.-.37*shade-.32*seal;
        c*=1.-.53*damaged*broken;
        // Slightly tilted slivers catch the sky individually. Keep the
        // aperture opaque and dark to avoid an extra transparent sort.
        float intact=(1.-damaged*broken)*(1.-seal);
        float rake=clamp(dot(NORMAL,VIEW),0.,1.);
        float sky=(mat3(INV_VIEW_MATRIX)*reflect(-VIEW,NORMAL)).y;
        float edge_light=smoothstep(.07,.49,sky+(dice.y-.5)*damaged*.09);
        c+=vec3(.083,.096,.118)*intact*edge_light*(.26+.74*pow(1.-rake,3.));
        c+=vec3(.21,.255,.27)*intact*star*damaged*step(.81,dice.x)*edge_light;
        if (livery.a<.5 && side==6.) {
            float strip=abs(fract(UV.y*8.)-.5);
            c*=1.-.56*(1.-smoothstep(.004,.03,strip))*(1.-smoothstep(.004,.02,fwidth(UV.y)));
        }
        roughness=.32+grime*.31+broken*damaged*.23;
        metal=0.;
        glass=.119;
    } else if (part<4.5) {
        float r=length(UV);
        float a=atan(UV.y,UV.x);
        float vents=1.-smoothstep(.111,.134,length(vec2(.64*sin(6.*a),r-.697)));
        float stud=step(length(vec2(abs(sin(2.5*a))*.28,r-.29)),.052);
        c=mix(vec3(.21,.196,.174),vec3(.079,.064,.054),step(.20,r));
        c+=vec3(.174)*step(.415,r);
        c*=1.-.44*smoothstep(.88,.97,r);
        c=mix(c,vec3(.016,.013,.02),vents);
        c+=vec3(.27)*stud;
        c*=.55+.51*grime;
        metal=.56;
    } else if (part<5.5) {
        c=vec3(.014,.016,.019)+vec3(.084)*step(.76,fract(UV.y*6.));
    } else if (part<8.5) {
        c=part<6.5 ? vec3(.65,.614,.526) : (part<7.5 ? vec3(.436,.031,.018) : vec3(.66,.196,.037));
        float optic=length(vec2(fract(UV.x*2.)-.5,UV.y-.5));
        c*=.43+.087*sin(UV.x*53.)+.21*grime+.36*(1.-smoothstep(.28,.44,optic));
        if (part<6.5) c*=.63+.39*smoothstep(.28,.38,optic);
        roughness=.36;
        glass=.115;
    } else if (part<9.5) {
        c=vec3(.7,.62,.43)*(.35+.46*grime);
    } else if (part<10.5) {
        c=vec3(.012,.012,.018);
    } else {
        c=vec3(.63,.55,.412)*(.58+.41*grime);
        if (UV.y>.21 && UV.y<.79 && abs(UV.x-.5)<.387 && fract(8.*UV.x)>.29) c*=.23;
    }
    if (part<.5 || (part>1.5 && part<2.5)) {
        vec3 slope=axis.y>max(axis.x,axis.z) ? vec3(flake.x,0.,-flake.y) :
            (axis.x>axis.z ? vec3(0.,-flake.y,flake.x) : vec3(flake.x,-flake.y,0.));
        vec3 v=mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX)*slope;
        NORMAL=normalize(NORMAL+(v-NORMAL*dot(v,NORMAL))*(.24+.54*weather));
        AO=metal_data.r*finish.r;
        metal*=mix(.32,1.,finish.b);
        roughness=mix(roughness,finish.g,.43);
    }
    c*=.54+.46*smoothstep(.13,.81,coord.y);
    vec3 world=(INV_VIEW_MATRIX*vec4(VERTEX,1.)).xyz;
    vec3 coat=weather_layer(world,mat3(INV_VIEW_MATRIX)*NORMAL,.1,TIME);
    weather_finish(coat,world,c,roughness);
    metal*=1.-coat.y;
    ALBEDO=c;
    EMISSION=c*(.084+glass);
    METALLIC=metal;
    ROUGHNESS=roughness;
}
""";
}
