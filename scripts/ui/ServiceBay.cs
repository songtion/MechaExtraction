using Godot;
using System.Collections.Generic;

// The service cradle is world geometry. The equipped MechRig is the only subject.
public static class ServiceBay
{
    public static TextureRect Build(Node3D root, out OmniLight3D rim, out StandardMaterial3D strip)
    {
        // Render the empty bay below the live rig, keeping screen-space lighting
        // and the perspective of the distant structure stable during inspection.
        var backdrop = new CanvasLayer { Layer = -10 };
        root.AddChild(backdrop);
        var bay = new TextureRect { Texture = Wing.Texture("service_bay.png"),
            MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered };
        backdrop.AddChild(bay);
        bay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Canvas, BackgroundCanvasMaxLayer = -10,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("bdcfdf"),
            AmbientLightEnergy = .41f, TonemapMode = Godot.Environment.ToneMapper.Aces,
            SsaoEnabled = true, SsaoRadius = .45f, SsaoIntensity = 2.1f,
            GlowEnabled = true, GlowIntensity = .36f, GlowBloom = .012f
        };
        root.AddChild(new WorldEnvironment { Environment = env });
        var key = new DirectionalLight3D { LightColor = new Color("ffe8d6"), LightEnergy = .76f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 15 };
        root.AddChild(key); key.RotationDegrees = new(-42, 143, 0);
        OmniLight3D Fill(Vector3 p, string color, float power)
        {
            var light = new OmniLight3D { Position = p, LightColor = new Color(color), LightEnergy = power,
                OmniRange = 3.6f, OmniAttenuation = 1.5f };
            root.AddChild(light);
            return light;
        }
        rim = Fill(new(-1.1f, 1.8f, .8f), "91eae7", 1.48f);
        Fill(new(.72f, 2.48f, .52f), "ffcfac", 1.24f);
        Fill(new(0, 1.5f, -1.36f), "c9eaff", .18f);
        var paint = new Dictionary<string, StandardMaterial3D>();
        StandardMaterial3D Coat(string hex, float glow = 0)
        {
            if (paint.TryGetValue(hex, out var saved)) return saved;
            var color = new Color(hex);
            return paint[hex] = new StandardMaterial3D { AlbedoColor = color, Metallic = .46f, Roughness = .41f,
                EmissionEnabled = glow > 0, Emission = color, EmissionEnergyMultiplier = glow };
        }
        var steel = Coat("687483"); var slate = Coat("444653"); var iron = Coat("141d28");
        var black = Coat("080f17"); var mint = Coat("81e7d5", 1.45f); var amber = Coat("dd8c48", .55f);
        var unit = new BoxMesh();
        void Plank(Vector3 position, Vector3 span, Material m, float angle = 0)
        {
            root.AddChild(new MeshInstance3D { Mesh = unit, Position = position, Scale = span, Rotation = new(0,angle,0), MaterialOverride = m });
        }
        void Disk(float r, float top, float thick, Material mat)
        {
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r+.012f, Height = thick, RadialSegments = 96 },
                Position = new(0,top-thick/2,0), MaterialOverride = mat });
        }
        // Far service lights. The slanted breaks keep moving behind the
        // shoulder as the camera cranes from the floor to the overhead view.
        strip = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var frame = new Node3D { Position = new(.48f,1.42f,1.65f), RotationDegrees = new(0,0,-18) };
        root.AddChild(frame);
        void Rail(float x, float y, float z, float width, float length, Material coat)
        {
            frame.AddChild(new MeshInstance3D { Mesh = unit, Position = new(x,y,z),
                Scale = new(width,length,.025f), MaterialOverride = coat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        Rail(0,1.08f,0,.43f,4.1f,iron);
        Rail(.15f,1.15f,-.02f,.018f,3.88f,strip);
        Rail(-.185f,1.08f,-.02f,.012f,4.1f,steel);
        Rail(0,-.865f,-.021f,.39f,.03f,steel);
        for (int i=1; i<6; i++)
        {
            float y = i*.75f-1.12f;
            Rail(-.025f,y,-.026f,.224f,.69f,strip);
            Rail(.065f,y,-.044f,.009f,.69f,iron);
            for (int j=0; j<3; j++) Rail(-.092f,y-.31f+.034f*j,-.045f,.09f,.016f,iron);
        }
        Disk(1.15f,.061f,.06f,black);
        Disk(1.07f,.077f,.025f,slate);
        Disk(.974f,.091f,.02f,iron);
        Disk(.883f,.102f,.015f,steel);
        Disk(.86f,.112f,.017f,black);
        Disk(.837f,.12f,.011f,slate);
        Disk(.68f,.126f,.01f,iron);
        // Folded twin maintenance arms behind the turntable. The long bevels
        // echo the two blades of the Wing Link insignia.
        var alloy = Coat("89919d");
        var brushed = new Dictionary<Material,Material>();
        foreach (var mat in new[]{ steel, slate, iron, black, alloy })
            brushed[mat] = AfterRain.Enamel(mat.AlbedoColor, true);
        var rolled = new BoxMesh { SubdivideWidth = 2, SubdivideHeight = 2, SubdivideDepth = 2 };
        var pivot = new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = 1, RadialSegments = 16 };
        foreach (int s in new[]{ -1, 1 })
        {
            void Beam(float x, float y, float z, float width, float depth, float length,
                float tilt, Material material)
            {
                bool shell = brushed.TryGetValue(material, out Material enamel);
                var part = new MeshInstance3D { Mesh = shell ? rolled : unit, Position = new(x*s,y,z),
                    Scale = new(width,length,depth), Rotation = new(0,0,tilt*s),
                    MaterialOverride = shell ? enamel : material };
                root.AddChild(part);
            }
            void Cap(float x, float y, float z, float radius, float thickness, Material material)
            {
                root.AddChild(new MeshInstance3D { Mesh = pivot, Position = new(x*s,y,z),
                    Scale = new(radius,thickness,radius), Rotation = new(Mathf.Pi/2,0,0), MaterialOverride = material });
            }
            Beam(.55f,.235f,.58f,.21f,.18f,.27f,0,iron);
            Beam(.55f,.212f,.487f,.155f,.033f,.159f,0,slate);
            for (int j = 0; j < 4; j++)
                Beam(.55f,.176f+j*.025f,.47f,.107f,.012f,.011f,0,black);
            Beam(.55f,.267f,.462f,.052f,.01f,.01f,0,amber);
            Cap(.562f,.74f,.495f,.062f,.065f,iron);
            Cap(.562f,.74f,.458f,.038f,.022f,steel);
            Cap(.562f,.74f,.439f,.02f,.02f,black);
            Beam(.55f,.33f,.58f,.23f,.19f,.055f,0,steel);
            Beam(.55f,.569f,.58f,.082f,.09f,.43f,0,steel);
            Beam(.55f,.59f,.53f,.034f,.021f,.43f,0,black);
            Beam(.55f,.59f,.518f,.008f,.009f,.35f,0,mint);
            Beam(.67f,.935f,.565f,.09f,.12f,.545f,-.471f,iron);
            Beam(.697f,.962f,.5f,.054f,.027f,.415f,-.471f,alloy);
            Beam(.736f,.95f,.485f,.018f,.016f,.378f,-.471f,steel);
            Beam(.81f,1.21f,.54f,.163f,.199f,.185f,.12f,black);
            Cap(.812f,1.21f,.435f,.073f,.043f,steel);
            Cap(.812f,1.21f,.409f,.063f,.017f,iron);
            Cap(.812f,1.21f,.391f,.043f,.024f,slate);
            Cap(.812f,1.21f,.371f,.021f,.022f,amber);
            Beam(.895f,1.616f,.55f,.118f,.124f,.716f,-.245f,iron);
            Beam(.855f,1.635f,.481f,.052f,.07f,.696f,-.245f,steel);
            Beam(.862f,1.696f,.442f,.012f,.01f,.34f,-.245f,mint);
            Beam(.949f,1.674f,.47f,.044f,.069f,.553f,-.245f,alloy);
            Beam(1.004f,2.003f,.528f,.069f,.128f,.25f,-.49f,steel);
            Beam(1.052f,2.073f,.52f,.021f,.098f,.179f,-.49f,alloy);
            for (int i=0; i<3; i++)
                Beam(.871f+i*.008f,1.392f+i*.033f,.45f,.067f,.014f,.014f,-.245f,i==0?amber:steel);
        }
        Disk(.669f,.13f,.009f,slate);
        for (int j = 0; j < 64; j++)
        {
            float angle = Mathf.Tau * j / 64;
            var p = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
            Plank(p*.929f+Vector3.Up*.092f, new(.086f,.009f,.038f), j%16 is 0 or 1 or 15 ? mint : black, angle);
            if (j%4 == 0)
            {
                Plank(p*1.064f+Vector3.Up*.072f, new(.268f,.033f,.126f), iron, angle);
                Plank(p*1.072f+Vector3.Up*.089f, new(.156f,.005f,.039f), j%8 == 0 ? amber : steel, angle);
                Plank(p*.76f+Vector3.Up*.121f, new(.008f,.002f,.149f), black, angle);
            }
        }
        return bay;
    }
}
