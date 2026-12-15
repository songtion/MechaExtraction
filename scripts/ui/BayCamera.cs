using Godot;

// A turntable keeps the maintenance arms behind the pilot while the camera dollies,
// tilts and tracks the selected part. Pivots are in the rig's local coordinates.
// Span is the vertical field in metres at the focus plane, independent of resolution.
public sealed class BayCamera
{
    public const int StageWidth = 720;
    // ScreenX is the optical centre on the same 1600 x 900 canvas as the HUD.
    readonly record struct Shot(Vector3 Pivot, float Span, float Yaw, float Pitch, float Fov = 31,
        float Roll = 0, float ScreenX = StageWidth/2);
    const float FullHeight = 2.31f;
    static readonly Shot Home = new(new(0,.833f,0), FullHeight, 0, -3, 36);
    static Shot Category(BayCue cue) => cue.Group switch
    {
        // Approach from the previous shoulder. Put the near arm on the
        // opposite diagonal to the eyes instead of centring the chest.
        1 when cue.Reverse && cue.Pilot == 2 => new(new(-.09f,1.17f,-.28f),1.12f,-35,12,44,-9,365),
        1 when cue.Reverse => new(new(-.09f,1.215f,-.28f),1.10f,-35,21,44,-13,387),
        1 => new(new(.085f,1.224f,-.235f),1.105f,23,-7,45,13,335),
        2 => new(new(.05f,1.236f,.117f),1.18f,137,37,45,-17,306),
        3 => Portrait(cue.Pilot),
        _ => new(new(0,.821f,0),FullHeight,-20,-9,42,-5,364)
    };

    static Shot Portrait(int pilot) => pilot switch
    {
        1 => new(new(-.065f,1.322f,-.116f),.78f,-36,-19,43,17,405),
        2 => new(new(-.055f,1.298f,-.12f),.735f,-7,23,42,-9,416),
        _ => new(new(-.018f,1.321f,-.12f),.735f,-17,31,42,-12,397)
    };
    static readonly Shot[] Sockets = {
        new(new(0,1.405f,-.04f), .81f, -12, 4, 25),
        new(new(0,1.228f,-.09f), 1.13f, 18, 7),
        new(new(.26f,1.13f,-.12f), 1.29f, 39, 9),
        new(new(0,.43f,-.04f), 1.32f, -27, 6),
        new(new(0,1.36f,.23f), 1.39f, 176, 14),
        new(new(.22f,1.15f,-.46f), 1.53f, 48, 7, 33),
        new(new(-.21f,1.15f,-.5f), 1.66f, -45, 7, 33),
        new(new(.15f,1.44f,-.04f), .95f, 20, 8),
        new(new(-.15f,1.44f,-.04f), .98f, -18, 8),
        new(new(-.09f,1.465f,.02f), .79f, -22, 7, 25),
        new(new(0,1.04f,.23f), 1.09f, -151, 5),
        new(new(0,1.296f,-.14f), .995f, -8, 3, 26)
    };
    readonly Camera3D lens;
    readonly Node3D mount;
    readonly TextureRect backdrop;
    Shot from = Home, to = Home, current = Home;
    float elapsed, duration, arc, turn, tilt, zoom = 1, zoomGoal = 1;
    float direction;
    public float Direction => direction;
    BayCue cue;
    Shot portrait;
    bool preview, grabbed;
    public float Progress => Moving ? elapsed / duration : 1;
    public float Magnification => FullHeight / current.Span * zoom;
    public bool Manual => grabbed || Mathf.Abs(turn) > .2f || Mathf.Abs(tilt) > .2f || Mathf.Abs(zoomGoal-1) > .001f;
    public bool Moving => elapsed < duration;

    public BayCamera(Camera3D camera, Node3D turntable, TextureRect plate)
    {
        lens = camera;
        mount = turntable;
        backdrop = plate;
        Update(0);
    }

    int focused = -1;
    bool reflected, guard, straight;
    static Shot Inspect(int slot, PartDef part, bool mirror, bool rear)
    {
        if (rear) return new(new(0,1.115f,.077f),1.47f,126,12,34,-5,332);
        float s=slot is 6 or 8 ? -1 : 1;
        var shot = part.Wpn switch
        {
            Wpn.Lance or Wpn.WaveBlade => new Shot(new(.22f*s,1.2f,-.59f),1.94f,43*s,6),
            Wpn.Gatling or Wpn.Bazooka or Wpn.Coil or Wpn.Needle or Wpn.Laser =>
                new Shot(new(.22f*s,1.09f,-.49f),1.78f,44*s,9),
            Wpn.Handgun or Wpn.LaserPistol or Wpn.Smg =>
                new Shot(new(.23f*s,1.26f,-.285f),1.22f,54*s,6),
            Wpn.Cannon or Wpn.GCannon or Wpn.LaserCannon =>
                new Shot(new(.24f*s,1.535f,-.19f),1.39f,38*s,4),
            Wpn.Drone or Wpn.VMissile or Wpn.Missile8 =>
                new Shot(new(.18f*s,1.48f,-.03f),1.1f,25*s,8),
            _ => part.Id switch
            {
                14 or 16 => new Shot(new(0,.43f,-.03f),1.38f,-47,10),
                29 or 30 => new Shot(new(0,.45f,.07f),1.53f,-49,13),
                17 or 32 => new Shot(new(0,1.33f,.26f),1.82f,174,12),
                34 => new Shot(new(-.081f,1.47f,.01f),.86f,-28,11,25),
                _ => Sockets[slot]
            }
        };
        // Keep socket views flatter for comparisons, with the selected
        // shoulder inside the stage even when picking the opposite side.
        float bank = slot switch { 2 or 5 or 6 => 6*s, 7 or 8 => -4*s, 4 or 10 => -3, _ => 0 };
        shot = shot with { Roll = bank };
        return mirror ? shot with { Pivot = shot.Pivot with { X = -shot.Pivot.X }, Yaw = -shot.Yaw, Roll = -bank } : shot;
    }

    public void Preview(PartDef item)
    {
        if (focused < 0 || Manual) return;
        var shot = Inspect(focused,item,reflected,guard);
        if (shot.Pivot != to.Pivot || shot.Span != to.Span)
            Move(shot, true);
    }

    public float Frame(BayCue beat, bool front, PartDef item)
    {
        bool spinFromFrame = beat.Spin && cue.Group == 0 && focused < 0;
        cue = beat;
        straight = front;
        focused = beat.Slot; reflected = beat.Mirror; guard = beat.Rear;
        if (beat.Action == BayAction.Enter)
            current = new(new(0,1.34f,-.07f),1.02f,19,18,40,10,435);
        return Move(front ? Home : focused < 0 ? Category(beat)
            : Inspect(focused,item,reflected,guard), spin:spinFromFrame);
    }

    public void Accent(BayCue beat)
    {
        if (Manual || (Moving && cue.Steps && beat.Action == BayAction.Details)) return;
        cue = beat;
        Move(beat.Action == BayAction.Pilot && focused < 0 && !straight ? Category(beat) : to);
    }

    static float Shortest(float yaw) => Mathf.Wrap(yaw,-180f,180f);

    float Move(Shot next, bool compare = false, bool spin = false)
    {
        preview = compare;
        from = current with { Span = current.Span / zoom, Yaw = current.Yaw + turn, Pitch = current.Pitch + tilt };
        float delta = Shortest(next.Yaw - from.Yaw);
        // Yuna carries a short front-to-front move through a full spin.
        // Never add the extra orbit to an interrupted transition.
        if (spin && !Moving && !Manual)
            delta += delta > 0 ? -360 : 360;
        direction = Mathf.Abs(delta) < 6 ? cue.Side : Mathf.Sign(delta);
        to = next with { Yaw = from.Yaw + delta };
        elapsed = turn = tilt = 0;
        grabbed = false;
        zoom = zoomGoal = 1;
        arc = Mathf.SmoothStep(48,155,Mathf.Abs(delta));
        current = from;
        // Pilot changes briefly hold on the new face, then hand the exact
        // selected framing back. Use an over-shoulder portrait from the rear.
        if (!compare && cue.Action == BayAction.Pilot)
        {
            float yaw = Shortest(to.Yaw);
            bool back = Mathf.Abs(yaw) > 95;
            var close = back ? new Shot(new(0,1.405f,.05f),1.03f,Mathf.Sign(yaw)*108,14,35,-6,312)
                : Portrait(cue.Pilot);
            portrait = close with { Yaw=to.Yaw+Shortest(close.Yaw-yaw) };
        }
        float seconds = cue.Action switch
        {
            BayAction.Enter => .97f,
            BayAction.Pilot => 1.65f,
            BayAction.Equip => .49f,
            BayAction.Protect or BayAction.Details => .35f,
            BayAction.Return => .835f,
            BayAction.Repeat => .48f,
            BayAction.Tab when Mathf.Abs(delta)>180 => 1.07f,
            BayAction.Tab => cue.Group switch
            {
                1 => cue.Reverse ? .81f : .735f,
                2 => .89f,
                3 => .82f,
                _ => .96f
            },
            _ => cue.Portrait ? .71f : .57f
        };
        duration = compare ? .31f : seconds * cue.Tempo + arc*(cue.Steps ? .087f : .19f);
        return duration;
    }

    void TakeControl()
    {
        if (!Moving) return;
        // Stop the authored move exactly where the player caught the lens.
        grabbed = true;
        elapsed = duration;
        from = to = current;
    }
    public void Orbit(Vector2 motion)
    {
        TakeControl();
        turn = Mathf.Wrap(turn + motion.X*.43f, -180f, 180f);
        tilt = Mathf.Clamp(tilt - motion.Y*.22f, -32-to.Pitch, 40-to.Pitch);
    }
    public void Zoom(float steps)
    {
        TakeControl();
        zoomGoal = Mathf.Clamp(zoomGoal * Mathf.Pow(1.13f,steps),
            to.Span/2.8f, Mathf.Min(2.4f,to.Span/.63f));
    }

    static Shot Between(Shot a, Shot b, float t) => new(a.Pivot.Lerp(b.Pivot,t),
        Mathf.Lerp(a.Span,b.Span,t),Mathf.Lerp(a.Yaw,b.Yaw,t),Mathf.Lerp(a.Pitch,b.Pitch,t),
        Mathf.Lerp(a.Fov,b.Fov,t),Mathf.Lerp(a.Roll,b.Roll,t),Mathf.Lerp(a.ScreenX,b.ScreenX,t));

    static float Peak(float t,float start,float apex,float end) =>
        Mathf.SmoothStep(start,apex,t)-Mathf.SmoothStep(apex,end,t);

    // All paths start on the caught frame and finish on the authored pose.
    // The moving targets fade out before idle, so the lens never chases breathing.
    Shot TabShot(float t,BayPose.Landmarks marks) => cue.Group switch
    {
        1 => FollowArm(t,marks),
        2 => CrossShoulder(t,marks),
        3 => FindEyes(t,marks),
        _ => RevealFrame(t,marks)
    };

    Shot FollowArm(float t,BayPose.Landmarks marks)
    {
        // A quick truck along the forearm. Coming back from the rear, clear
        // the shoulder first and meet the other wrist from above.
        bool reverse = cue.Reverse;
        float reach = Mathf.SmoothStep(.045f,reverse ? .68f : .54f,t);
        float wrist = Peak(t,.16f,.53f,.91f);
        float swing = Peak(t,0,.35f,.75f);
        float turn = Mathf.SmoothStep(reverse ? .01f : .10f,reverse ? .61f : .69f,t);
        float side = reverse ? -1 : 1;
        var shot = Between(from,to,.9f*reach+.1f*Mathf.SmoothStep(.53f,.96f,t));
        var aim = marks.Chest.Lerp(marks.Wrist,.35f);
        return shot with
        {
            Pivot = shot.Pivot.Lerp(aim,.69f*wrist),
            Yaw = Mathf.Lerp(from.Yaw,to.Yaw,turn)+direction*(9*swing-4*wrist),
            Pitch = shot.Pitch-side*10*swing,
            Roll = shot.Roll-side*11*swing,
            ScreenX = shot.ScreenX+side*((reverse ? 41 : 74)*swing-26*wrist)
        };
    }

    Shot CrossShoulder(float t,BayPose.Landmarks marks)
    {
        // The lens beats the unfolding wing to the high side, then rides
        // its hinge as the head turns back. Keep the shoulder in foreground.
        float rise = Mathf.SmoothStep(0,.47f,t);
        float orbit = Mathf.SmoothStep(.075f,.71f,t);
        float crest = Peak(t,.06f,.41f,.86f);
        float wing = Peak(t,.25f,.54f,.91f);
        var shot = Between(from,to,Mathf.SmoothStep(.02f,.77f,t));
        return shot with
        {
            Pivot = shot.Pivot.Lerp(marks.Chest.Lerp(marks.Wing,.43f),.72f*wing),
            Yaw = Mathf.Lerp(from.Yaw,to.Yaw,orbit)+direction*(15*crest+4*wing),
            Pitch = Mathf.Lerp(from.Pitch,to.Pitch,rise)+3*crest,
            Roll = Mathf.Lerp(from.Roll,to.Roll,orbit)+direction*12*crest,
            ScreenX = shot.ScreenX+direction*(92*crest-31*wing)
        };
    }

    Shot FindEyes(float t,BayPose.Landmarks marks)
    {
        // Stay close through the turn. Follow the head down on the weight
        // transfer and only finish the push when the chin comes back up.
        bool spin = Mathf.Abs(to.Yaw-from.Yaw)>180;
        float turn = Mathf.SmoothStep(spin ? .065f : .14f,spin ? .77f : .68f,t);
        float lean = Peak(t,0,.39f,.81f);
        float face = Peak(t,.22f,.58f,.96f);
        float lift = Mathf.SmoothStep(.41f,.93f,t);
        float push = .66f*Mathf.SmoothStep(0,.47f,t)+.34f*lift;
        var shot = Between(from,to,push);
        var aim = marks.Chest.Lerp(marks.Eyes,.52f);
        return shot with
        {
            Pivot = shot.Pivot.Lerp(aim,.86f*face),
            Yaw = Mathf.Lerp(from.Yaw,to.Yaw,turn)+direction*(spin ? 15 : -8)*lean,
            Pitch = Mathf.Lerp(from.Pitch,to.Pitch,.24f*turn+.76f*lift)
                + (to.Pitch>0 ? -10 : 13)*lean,
            Roll = shot.Roll+direction*(9*lean-5*face),
            ScreenX = shot.ScreenX-direction*66*lean
        };
    }

    Shot RevealFrame(float t,BayPose.Landmarks marks)
    {
        // Let the torso turn first. Back away in one move until the
        // trailing boot lands, keeping the settling hips in the frame.
        float open = Mathf.SmoothStep(.12f,.96f,t);
        float turn = Mathf.SmoothStep(.02f,.69f,t);
        float plant = Peak(t,.08f,.51f,.94f);
        var shot = Between(from,to,open);
        return shot with
        {
            Pivot = shot.Pivot+(marks.Chest-new Vector3(0,1.24f,0))*(.42f*plant),
            Yaw = Mathf.Lerp(from.Yaw,to.Yaw,turn)+direction*7*plant,
            Pitch = Mathf.Lerp(from.Pitch,to.Pitch,turn),
            Roll = Mathf.Lerp(from.Roll,to.Roll,turn),
            ScreenX = shot.ScreenX-direction*43*plant
        };
    }

    Shot Sample(float t,BayPose.Landmarks track)
    {
        if (t >= 1) return to;
        if (preview) return Between(from,to,Mathf.SmoothStep(0,1,t));
        if (cue.Steps) return TabShot(t,track);
        if (cue.Action == BayAction.Pilot)
        {
            if (t < .36f) return Between(from,portrait,Mathf.SmoothStep(0,.36f,t));
            return Between(portrait,to,Mathf.SmoothStep(.59f,1,t));
        }
        float travel = Mathf.SmoothStep(0,.90f,t);
        float sweep = Mathf.SmoothStep(0,.77f,t);
        float settle = Mathf.SmoothStep(.50f,.76f,t) - Mathf.SmoothStep(.76f,1,t);
        float arcHeight = 4*sweep*(1-sweep);
        var frame = Between(from,to,travel);
        if (cue.Confirm || cue.Action is BayAction.Details or BayAction.Repeat)
        {
            float depth = cue.Confirm ? .065f : cue.Action == BayAction.Repeat ? .096f : .022f;
            return frame with { Span = frame.Span*(1-depth*arcHeight) };
        }
        // Rotate on the way out, let the vertical track and dolly arrive
        // a beat later. The visor and the wings pass across the foreground.
        float strength = cue.WideTurn ? 1 : cue.Portrait ? .66f : .44f;
        float settleYaw = direction*(2.8f*strength+1.5f*arc)*settle;
        float low = cue.Group == 1 && cue.Slot < 0 ? -1 : 1;
        float pan = cue.WideTurn ? 9*direction : 0;
        return frame with
        {
            Yaw = Mathf.Lerp(from.Yaw,to.Yaw,sweep) + pan*arcHeight + settleYaw,
            Pitch = frame.Pitch + low*arcHeight*(5*strength+arc*3),
            Pivot = frame.Pivot + Vector3.Up*(.085f*arcHeight*strength),
            Span = frame.Span + arc*.38f*arcHeight - to.Span*.049f*strength*settle,
            Roll = frame.Roll + direction*(3.5f*strength+1.7f*arc)*arcHeight
        };
    }

    // ProjectRayNormal in the fork assumes a symmetric frustum. Sample
    // the actual shifted near plane so arm/visor picking stays pixel aligned.
    public Vector3 Ray(Vector2 point)
    {
        Vector2 screen = lens.GetViewport().GetVisibleRect().Size;
        Vector2 xy = (point-screen*.5f)*(lens.Size/screen.Y);
        Vector2 near = new Vector2(xy.X,-xy.Y)+lens.FrustumOffset;
        return (lens.GlobalBasis*new Vector3(near.X,near.Y,-lens.Near)).Normalized();
    }

    public void Update(float dt,BayPose.Landmarks track = default,bool inspection = true)
    {
        if (Moving)
        {
            elapsed = Mathf.Min(duration,elapsed+dt);
            current = Sample(Progress,track);
        }
        if (Manual)
            current = current with { Roll = current.Roll * Mathf.Exp(-9*dt) };
        zoom = Mathf.Lerp(zoom,zoomGoal,1-Mathf.Exp(-16*dt));
        mount.RotationDegrees = new(0,current.Yaw+turn,0);
        Vector3 target = mount.ToGlobal(current.Pivot);
        float pitch = Mathf.DegToRad(Mathf.Clamp(current.Pitch+tilt,-32,40));
        float halfAngle = Mathf.Tan(Mathf.DegToRad(current.Fov*.5f));
        float span = current.Span/zoom;
        float distance = Mathf.Max(.93f,span/(2*halfAngle));
        // Keep the camera above the platform, including while orbiting the legs.
        float rise = Mathf.Max(.19f-target.Y, distance*Mathf.Sin(pitch));
        lens.Position = target + new Vector3(0, rise, -Mathf.Sqrt(distance*distance-rise*rise));
        lens.LookAt(target,Vector3.Up);
        lens.RotateObjectLocal(Vector3.Back,Mathf.DegToRad(current.Roll));
        // Shift the film gate so a close hand still projects
        // toward the pilot's vanishing point, independent of the menu width.
        Vector2 screen = lens.GetViewport().GetVisibleRect().Size;
        float offset = inspection ? 800-current.ScreenX : 0;
        float pixel = span*lens.Near/(900*distance);
        lens.SetFrustum(screen.Y*pixel,new Vector2(offset*pixel,0),lens.Near,lens.Far);
        float close = Mathf.Clamp((FullHeight-span)/1.65f,0,1);
        // A slower track on the distant bay gives the near gantry parallax.
        backdrop.PivotOffset = backdrop.Size*new Vector2(.5f,.5f-(current.Pivot.Y-.88f)*.38f);
        float scale = 1+close*.25f;
        backdrop.Scale = Vector2.One*scale;
        backdrop.Position = new(-Mathf.Min(offset*.5f,backdrop.Size.X*.5f*(scale-1)),0);
    }
}
