using Godot;

// Keep the optical axis identical to the player's look basis. Only the dolly
// and shoulder position have inertia. Use a swept volume large enough to
// protect the corners of the near plane, including the wider boost FOV.
internal sealed class ChaseCamera
{
    internal const float Field = 57f;
    readonly GodotObject rig;
    static readonly StringName FollowView = "follow", RestView = "rest";

    internal ChaseCamera()
    {
        if (!ClassDB.ClassExists("AfterRainCamera")) return;
        rig = GD.Load<GDScript>("res://scripts/afterrain/view_bridge.gd").New("AfterRainCamera").AsGodotObject();
        rig.Call("configure", new Vector3(Shoulder, Height, Reach), Field, T.LWorld);
    }

    // Only the stock editor needs the managed collision and follow path.
    const float Height = 1.29f, Reach = 4.06f, Shoulder = 1.31f;
    readonly PhysicsShapeQueryParameters3D probe = new()
    {
        Shape = new SphereShape3D { Radius = .175f }, CollisionMask = T.LWorld, Margin = .012f
    };
    readonly PhysicsRayQueryParameters3D ray = new() { CollisionMask = T.LWorld, HitFromInside = true };
    float distance = Reach, offset = Shoulder, height = Height, allowed = 1;
    Vector3 focus;
    bool initialized;

    internal Vector3 Rest(Camera3D camera, Vector3 at, Basis view)
    {
        if (rig != null) return rig.Call(RestView, camera, at, view).AsVector3();
        var pivot = at + Vector3.Up * Height;
        var arm = view * new Vector3(Shoulder, 0, Reach);
        allowed = Clearance(camera, pivot, arm);
        return pivot + arm * allowed;
    }

    float Clearance(Camera3D camera, Vector3 pivot, Vector3 arm)
    {
        var space = camera.GetWorld3D().DirectSpaceState;
        probe.Transform = new Transform3D(Basis.Identity, pivot);
        probe.Motion = arm;
        var sweep = space.CastMotion(probe);
        float safe = sweep.Length == 2 ? sweep[0] : 1;
        // The sweep ignores shapes overlapping the starting sphere.
        ray.From = pivot;
        ray.To = pivot + arm;
        var hit = space.IntersectRay(ray);
        if (hit.Count != 0)
            safe = Mathf.Min(safe, (pivot.DistanceTo(hit["position"].AsVector3()) - .18f) / arm.Length());
        return Mathf.Max(0, safe);
    }

    internal void Follow(Camera3D camera, Vector3 at, Vector3 velocity, Basis view, float dt,
                         bool aim = false, bool crouch = false, bool cover = false, bool orbit = false)
    {
        if (rig != null)
        {
            var mode = (aim ? 1 : 0) | (crouch ? 2 : 0) | (cover ? 4 : 0) | (orbit ? 8 : 0);
            float boost = Mathf.SmoothStep(T.Walk * 1.5f, T.AbSpeed, new Vector2(velocity.X, velocity.Z).Length());
            rig.Call(FollowView, camera, at, velocity, view, dt, boost, mode);
            return;
        }
        float Ease(float rate) => 1f - Mathf.Exp(-rate * dt);
        bool cut = !initialized || focus.DistanceSquaredTo(at) > 9f;
        initialized = true;
        var planar = new Vector2(velocity.X, velocity.Z);
        float rush = Mathf.SmoothStep(T.Walk * 1.5f, T.AbSpeed, planar.Length());
        float zoom = cut ? 1 : Ease(aim ? 16 : 10);
        float side = Mathf.Clamp(view.X.Dot(velocity) * .026f, -.22f, .22f);
        float goal = orbit ? 0 : aim ? .71f : cover ? .89f : Shoulder + side;
        offset = Mathf.Lerp(offset, goal, zoom);
        distance = Mathf.Lerp(distance, orbit ? 3f : aim ? 2.21f : cover ? 3.36f : Reach + rush * .32f, zoom);
        height = Mathf.Lerp(height, orbit ? .88f : crouch ? 1.06f : aim ? 1.46f : Height, zoom);
        camera.Fov = Mathf.Lerp(camera.Fov, aim ? 42f : Field + rush * 11f, zoom);

        // Absorb small vertical steps. Bound lag at speed and reset on teleport.
        if (cut) focus = at;
        var delta = focus - at;
        delta.X *= 1 - Ease(aim ? 44 : 23);
        delta.Z *= 1 - Ease(aim ? 44 : 23);
        delta.Y *= 1 - Ease(Mathf.Abs(delta.Y) < .12f ? 9 : 22);
        focus = at + delta.LimitLength(aim ? .08f : .29f);
        var pivot = at + Vector3.Up * height;
        var arm = view * new Vector3(offset, 0, distance) + focus - at;
        float safe = Clearance(camera, pivot, arm);
        allowed = cut ? safe : Mathf.Min(safe, Mathf.Lerp(allowed, safe, Ease(6.8f)));
        camera.GlobalTransform = new Transform3D(view, pivot + arm * allowed);
    }
}
