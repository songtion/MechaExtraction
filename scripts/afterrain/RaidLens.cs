using Godot;

// The chase rig owns the view transform. Only drive the optics, after the
// view has settled. Focus queries are deliberately separate from combat.
public partial class RaidLens : Node
{
    readonly PhysicsRayQueryParameters3D probe = new()
    {
        CollisionMask = T.LWorld | T.LEnemy, CollideWithAreas = true, CollideWithBodies = true
    };
    readonly CameraAttributesPractical lens = new()
    {
        DofBlurNearEnabled = true, DofBlurFarEnabled = true, DofBlurAmount = .04f
    };
    GodotObject optics;
    static readonly StringName Sample = "sample", UpdateLens = "update";
    Camera3D camera;
    Player player;
    Vector3 sampledFrom, previous;
    float focus = 13f, hitDepth = 13f, nextProbe, aim, aperture;
    bool initialized;

    public override void _Ready()
    {
        if (ClassDB.ClassExists("AfterRainLens"))
            optics = GD.Load<GDScript>("res://scripts/afterrain/view_bridge.gd").New("AfterRainLens").AsGodotObject();
        ProcessPriority = 78;
        camera = (Camera3D)GetParent();
        player = (Player)camera.GetParent();
        camera.Attributes = lens;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (optics != null)
        {
            optics.Call(Sample, camera, delta, player.Aiming, T.LWorld | T.LEnemy);
            return;
        }
        nextProbe -= (float)delta;
        var eye = camera.GlobalPosition;
        if (nextProbe > 0 && sampledFrom.DistanceSquaredTo(eye) < 4) return;
        sampledFrom = eye;
        nextProbe = player.Aiming ? .033f : .066f;
        probe.From = eye;
        probe.To = eye - camera.GlobalBasis.Z * 130;
        var hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(probe);
        hitDepth = hit.Count == 0 ? 84f : Mathf.Max(.45f, eye.DistanceTo(hit["position"].AsVector3()));
    }

    public override void _Process(double delta)
    {
        if (optics != null)
        {
            optics.Call(UpdateLens, camera, player.GlobalPosition + Vector3.Up * 1.23f, delta,
                player.Aiming, player.InIntro || Player.DbgOrbit != 0, GetViewport().GetVisibleRect().Size.Y);
            return;
        }
        var eye = camera.GlobalPosition;
        bool cut = !initialized || previous.DistanceSquaredTo(eye) > 16;
        previous = eye;
        initialized = true;
        float Ease(float rate) => cut ? 1 : 1 - Mathf.Exp(-(float)delta * rate);
        aim = Mathf.Lerp(aim, player.Aiming ? 1 : 0, Ease(10));
        float actor = Mathf.Max(.5f,(eye-player.GlobalPosition-Vector3.Up*1.23f).Dot(camera.GlobalBasis.Z));
        bool framed = player.InIntro || Player.DbgOrbit != 0;
        float subject = framed ? actor : Mathf.Lerp(Mathf.Clamp(hitDepth,3.6f,23),hitDepth,aim);
        // Interpolate optical power rather than range to avoid distant hits
        // pulling the focal plane through a nearby subject in a single frame.
        focus = 1 / Mathf.Lerp(1 / focus, 1 / subject, Ease(8 + 6 * aim));
        float close = 1 - Mathf.SmoothStep(2.4f,8,focus);
        float blur = framed ? .131f : Mathf.Lerp(.034f,.072f,aim) + close * (.027f+.052f*aim);
        float scale = Mathf.Clamp(GetViewport().GetVisibleRect().Size.Y/1080f,.7f,1.8f);
        aperture = Mathf.Lerp(aperture,blur * scale,Ease(9));
        float near = Mathf.Clamp(focus * .5f,.28f,Mathf.Max(.3f,actor - .75f));
        // Keep the chase subject sharp even with the camera pushed against
        // cover. A distant view retains a deep, navigable middle ground.
        float far = framed ? focus + 1.2f : focus + Mathf.Lerp(6.7f,1.05f,aim);
        lens.DofBlurNearDistance = near;
        lens.DofBlurNearTransition = near * .87f;
        lens.DofBlurFarDistance = far;
        lens.DofBlurFarTransition = framed ? 13 : Mathf.Lerp(47,12,aim) + focus * .41f;
        lens.DofBlurAmount = aperture;
    }
}
