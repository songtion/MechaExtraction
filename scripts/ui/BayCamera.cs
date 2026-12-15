using Godot;

// A turntable keeps the maintenance arms behind the pilot while the camera dollies,
// tilts and tracks the selected part. Pivots are in the rig's local coordinates.
// Span is the vertical field in metres at the focus plane, independent of resolution.
public sealed class BayCamera
{
    readonly record struct Shot(Vector3 Pivot, float Span, float Yaw, float Pitch, float Fov = 31);
    const float FullHeight = 2.45f;
    static readonly Shot Home = new(new(0,.88f,0), FullHeight, -17, -3, 39);
    static readonly Shot[] Categories = {
        Home,
        new(new(0,1.01f,-.19f), 2.02f, 34, 6, 35),    // hands and shoulders
        new(new(0,1.23f,.18f), 1.61f, 152, 11, 34),    // power and mobility
        new(new(0,1.34f,-.09f), 1.26f, -24, 3)         // upper body
    };
    static readonly Shot[] Sockets = {
        new(new(0,1.405f,-.04f), .81f, -12, 4, 25),
        new(new(0,1.19f,-.09f), 1.08f, 18, 7),
        new(new(.24f,1.09f,-.05f), 1.16f, 62, 8),
        new(new(0,.44f,0), 1.26f, -27, 6),
        new(new(0,1.36f,.23f), 1.39f, 176, 14),
        new(new(.43f,.718f,-.36f), 1.23f, 52, 10, 32),
        new(new(-.43f,.644f,-.39f), 1.36f, -53, 9, 33),
        new(new(.21f,1.45f,0), .95f, 50, 14),
        new(new(-.21f,1.45f,0), .95f, -50, 14),
        new(new(-.09f,1.465f,.02f), .79f, -38, 14, 25),
        new(new(0,1.04f,.23f), 1.09f, -151, 5),
        new(new(0,1.29f,-.14f), .86f, -8, 3, 26)
    };
    readonly Camera3D lens;
    readonly Node3D mount;
    readonly TextureRect backdrop;
    Shot from = Home, to = Home, current = Home;
    float elapsed, duration, arc, turn, tilt, zoom = 1, zoomGoal = 1;
    public float Magnification => FullHeight / current.Span * zoom;
    public bool Manual => Mathf.Abs(turn) > .2f || Mathf.Abs(tilt) > .2f || Mathf.Abs(zoomGoal-1) > .001f;
    public bool Moving => elapsed < duration;

    public BayCamera(Camera3D camera, Node3D turntable, TextureRect plate)
    {
        lens = camera;
        mount = turntable;
        backdrop = plate;
        Update(0);
    }

    public void Frame(int category, int slot, bool front = false)
    {
        var next = front ? Home with { Yaw = 0 } : slot >= 0 ? Sockets[slot] : Categories[category];
        from = current with { Span = current.Span / zoom, Yaw = current.Yaw + turn, Pitch = current.Pitch + tilt };
        // Always start from the visible pose, even if the player interrupted a cut.
        float delta = Mathf.Wrap(next.Yaw - from.Yaw, -180f, 180f);
        to = next with { Yaw = from.Yaw + delta };
        elapsed = turn = tilt = 0;
        zoom = zoomGoal = 1;
        arc = Mathf.SmoothStep(55,160,Mathf.Abs(delta));
        duration = .42f + arc * .22f;
        current = from;
    }

    public void Orbit(Vector2 motion)
    {
        turn = Mathf.Wrap(turn + motion.X*.43f, -180f, 180f);
        tilt = Mathf.Clamp(tilt - motion.Y*.22f, -20-to.Pitch, 27-to.Pitch);
    }
    public void Zoom(float steps) => zoomGoal = Mathf.Clamp(zoomGoal * Mathf.Pow(1.13f,steps),
        to.Span/2.8f, Mathf.Min(2.4f,to.Span/.63f));

    public void Update(float dt)
    {
        if (Moving)
        {
            elapsed = Mathf.Min(duration, elapsed+dt);
            float t = elapsed / duration;
            float k = t*t*(3-2*t);
            // Pull back a little on large front-to-back moves so the silhouette
            // stays readable when coming around the shoulder.
            current = new(from.Pivot.Lerp(to.Pivot,k),
                Mathf.Lerp(from.Span,to.Span,k) + arc*1.8f*k*(1-k),
                Mathf.Lerp(from.Yaw,to.Yaw,k), Mathf.Lerp(from.Pitch,to.Pitch,k),
                Mathf.Lerp(from.Fov,to.Fov,k));
        }
        zoom = Mathf.Lerp(zoom,zoomGoal,1-Mathf.Exp(-16*dt));
        mount.RotationDegrees = new(0,current.Yaw+turn,0);
        Vector3 target = mount.ToGlobal(current.Pivot);
        float pitch = Mathf.DegToRad(Mathf.Clamp(current.Pitch+tilt,-20,27));
        float halfAngle = Mathf.Tan(Mathf.DegToRad(current.Fov*.5f));
        float span = current.Span/zoom;
        float distance = Mathf.Max(1.42f,span/(2*halfAngle));
        // Keep the camera above the platform, including while orbiting the legs.
        float rise = Mathf.Max(.19f-target.Y, distance*Mathf.Sin(pitch));
        lens.Position = target + new Vector3(0, rise, -Mathf.Sqrt(distance*distance-rise*rise));
        lens.LookAt(target,Vector3.Up);
        float extra = Mathf.Max(1,lens.GetViewport().GetVisibleRect().Size.Y/900f);
        lens.Fov = 2*Mathf.RadToDeg(Mathf.Atan(span*extra/(2*distance)));
        float close = Mathf.Clamp((FullHeight-span)/1.65f,0,1);
        backdrop.PivotOffset = backdrop.Size * new Vector2(.5f, .5f-(current.Pivot.Y-.88f)*.38f);
        backdrop.Scale = Vector2.One * (1 + close*.25f);
    }
}
