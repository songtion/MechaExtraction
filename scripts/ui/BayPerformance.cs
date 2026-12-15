using Godot;

// Additive acting on top of the equipment stance. All times are in seconds.
// A newly bound comparison model picks up the current performance mid-frame.
public sealed partial class BayPose
{
    readonly record struct Gesture(Vector3 Spine, Vector3 Head, Vector2 Eyes,
        float Right = 0, float Left = 0, float Spread = 0, float Shift = 0, float Fold = 0)
    {
        public Gesture Blend(Gesture b, float t) => new(
            Spine.Lerp(b.Spine,t),Head.Lerp(b.Head,t),Eyes.Lerp(b.Eyes,t),
            Mathf.Lerp(Right,b.Right,t),Mathf.Lerp(Left,b.Left,t),Mathf.Lerp(Spread,b.Spread,t),
            Mathf.Lerp(Shift,b.Shift,t),Mathf.Lerp(Fold,b.Fold,t));
    }

    Gesture acting;
    Vector3 style, hairFollow;
    Vector2 attention;
    float blink, wink, smile, surprise, podClear;
    public float RimEnergy { get; private set; } = 1.48f;
    public Color RimColor => new Color(.57f,.92f,1).Lerp(new Color(1,.58f,.21f),style.Y)
        .Lerp(new Color(1,.43f,.69f),style.Z);
    static Vector3 Mood(int pilot) => pilot switch { 0 => Vector3.Right, 1 => Vector3.Up, _ => Vector3.Back };
    static float Pulse(float t, float start, float rise, float hold, float end)
        => Ease(t,start,rise)-Ease(t,hold,end);

    public void Attend(Vector2 offset)
    {
        attention = new(Mathf.Clamp(offset.X/125,-4,4), Mathf.Clamp(-offset.Y/96,-3,3));
    }

    // Wind up against the direction of travel. The shoulder, elbow and hand
    // peak at different points of the path, even if both end poses are similar.
    Stance FollowThrough(Stance p,float t)
    {
        float wind = preparation*Pulse(t,0,.147f,.16f,.34f);
        float drive = Pulse(t,.14f,.381f,.395f,.605f)*(.76f+.24f*preparation);
        float plant = Pulse(t,.338f,.543f,.56f,.762f);
        float tip = Pulse(t,.26f,.48f,.50f,.741f);
        float recover = Pulse(t,.552f,.72f,.74f,.97f);
        float follow = Pulse(t,.62f,.79f,.81f,1);
        float power = Pilot switch { 0 => .87f, 1 => 1.06f, _ => 1 };
        float side = cue.Side;
        float twist = turnSign*(-22*wind+34*drive-9*recover);
        var axis = new Vector3(-10*wind-14*plant+5*recover,twist,side*(7*wind-11*drive+5*recover));
        var neck = new Vector3(-12*drive+8*recover,turnSign*(23*wind-19*tip+6*follow),
            side*(12*drive-7*recover));
        var front = p.Right;
        var back = p.Left;
        if (side < 0) (front,back) = (back.Mirror(),front.Mirror());
        Arm Swing(Arm a,Vector3 rotation,float bend,float roll) => new(a.Shoulder+rotation*power,
            Mathf.Clamp(a.Bend+bend*power,18,129),a.Roll+roll*power);
        float wings;
        switch (cue.Group)
        {
            case 1: // Draw in at the ribs, sweep out, present across the open side.
                axis += new Vector3(9*drive-9*plant,side*(14*drive-11*plant),-6*side*plant);
                front = Swing(front,new(-29*wind+37*drive-10*recover,-24*tip,54*drive-9*recover),
                    18*wind-30*drive+17*tip-9*follow,-47*tip+19*follow);
                back = Swing(back,new(23*wind-33*drive+8*recover,22*tip,-32*plant),
                    10*wind-29*tip+9*follow,31*tip);
                wings = -.2f*wind+.6f*tip-.14f*follow;
                break;
            case 2: // Lead with the far elbow, then let the wings unfold past it.
                axis += new Vector3(-11*drive,19*turnSign*plant,9*drive);
                front = Swing(front,new(-24*drive+16*plant,-18*tip,37*plant),-23*tip,25*plant);
                back = Swing(back,new(31*drive-21*plant,27*drive,-55*drive),-24*plant,-34*tip);
                neck.Y -= 21*recover;
                wings = -.36f*drive+.54f*plant-.12f*follow;
                break;
            case 3: // Tuck into a low turn, open the shoulders and find the lens.
                axis += new Vector3(-9*plant,turnSign*14*tip,11*turnSign*plant);
                neck += new Vector3(-8*drive,0,-7*turnSign*recover);
                front = Swing(front,new(26*wind-25*plant,-9*drive,42*tip),12*drive-19*plant,53*tip);
                back = Swing(back,new(8*wind+33*drive-21*plant,22*drive,-48*tip),-31*tip,-45*tip);
                wings = -.18f*drive+.55f*plant;
                break;
            default: // Stow each arm in turn and release the weight onto the heel.
                axis += new Vector3(-6*wind,12*drive,7*plant);
                front = Swing(front,new(34*drive-9*recover,-27*drive,41*drive),8*drive-31*tip,-55*tip);
                back = Swing(back,new(-17*drive+14*plant,11*drive,-26*plant),-13*tip,24*follow);
                wings = .48f*drive-.1f*follow;
                break;
        }
        if (Pilot == 0) neck.X -= 8*plant;
        if (Pilot == 1) axis.X += 8*recover;
        if (Pilot == 2) neck.Z += 11*plant-8*follow;
        if (side < 0) (front,back) = (back.Mirror(),front.Mirror());
        // Long modules take a higher outside arc as the hips drop. The
        // forearm folds in advance of the landing instead of snapping at it.
        Arm Carry(Arm arm,int s)
        {
            if (equipment.D[s>0?5:6].Wpn is not (Wpn.Lance or Wpn.WaveBlade)) return arm;
            float tuck = Pulse(t,.26f,.48f,.58f,.79f);
            return arm with { Bend=Mathf.Lerp(arm.Bend,Mathf.Max(arm.Bend,95),tuck),
                Shoulder=arm.Shoulder+new Vector3(8*plant,0,13*s*tuck) };
        }
        front = Carry(front,1);
        back = Carry(back,-1);
        return p with { Spine=p.Spine+axis*power,Head=p.Head+neck*power,
            Right=front,Left=back,Wings=p.Wings+wings };
    }

    void React(float dt)
    {
        reactionTime += dt;
        // A short draw and a long turn reach the pose at different times.
        // Key the eyes to the step, then let the idle reaction run in seconds.
        float t = cue.Steps ? phase+Mathf.Max(0,reactionTime-1/speed)/cue.Tempo : reactionTime/cue.Tempo;
        float mix = 1-Mathf.Exp(-21*dt);
        bool portrait = cue.Action == BayAction.Pilot;
        bool close = cue.Portrait && cue.Action is BayAction.Inspect or BayAction.Repeat or BayAction.Pilot;
        bool flourish = cue.WideTurn || portrait;
        bool repeat = cue.Action == BayAction.Repeat;
        bool details = cue.Action == BayAction.Details;
        float side = cue.Side;
        float wind = Pulse(t,0,.105f,.115f,.29f);
        float sweep = Pulse(t,.095f,.36f,.4f,.69f);
        float lift = Pulse(t,.31f,.57f,.63f,.96f);
        float hold = Pulse(t,.34f,.71f,1.21f,2.02f);
        float answer = Pulse(t,.43f,.72f,.87f,1.31f);
        float echo = Pulse(t,.78f,.93f,1.01f,1.4f);
        float handover = portrait ? Pulse(t,.06f,.5f,.99f,1.63f) : 0;
        float hide = Pulse(t,.13f,.24f,.34f,.42f);

        // Eyes move before the shoulders. Weight transfers through the hips,
        // with a delayed turn of the neck and a counter-swing of the free arm.
        var g = new Gesture();
        float feeling = 0, joy = 0, open = 0, shut = 0, tease = 0;
        if (cue.Steps)
        {
            // The eyes cut across the turn before the chin comes back up.
            g = new(default,default,new(6*turnSign*(wind-sweep),-3*sweep+2*lift));
            shut = cue.Group switch
            {
                1 => Pulse(phase,.21f,.3f,.34f,.47f),
                2 => Pulse(phase,.28f,.38f,.49f,.62f),
                3 => Pulse(phase,.34f,.46f,.57f,.7f),
                _ => Pulse(phase,.25f,.36f,.4f,.55f)
            };
            joy = .58f*hold;
            feeling = .48f*hold;
        }
        else if (flourish)
        {
            float turn = cue.Group == 2 ? -1 : side;
            float reach = cue.Group == 1 ? 21 : 12;
            float beat = sweep*.76f-lift*.25f;
            float arm = -8*wind+reach*beat;
            g = new(new(-8*sweep+3*lift,turn*(9*wind-20*beat),turn*(5*sweep-3*lift)),
                new(-12*sweep+5*lift,turn*(10*wind-19*sweep+6*lift),turn*(6*wind-7*lift)),
                new(6*turn*(wind-sweep),-4*sweep+2*lift),
                turn > 0 ? arm : -arm*.6f,turn > 0 ? -arm*.6f : arm,
                10*sweep-3*lift,.032f*beat*turn,.47f*beat);
            shut = Pulse(t,.30f,.405f,.51f,.64f);
            joy = .58f*hold;
            feeling = .48f*hold;
            // Keep the face visible even when called from the power unit view.
            if (portrait)
            {
                float sign = selected == 10 ? 1 : -1;
                bool back = rear || selected is 4 or 10 || (selected < 0 && cue.Group == 2);
                var body = back ? new Vector3(1,40*sign,-3) : Pilot switch
                {
                    1 => new Vector3(4,23,-9),
                    2 => new Vector3(-8,-6,8),
                    _ => new Vector3(-6,11,-6)
                };
                var headTurn = back ? new Vector3(3,57*sign,5) : Pilot switch
                {
                    1 => new Vector3(-28,10,5),
                    2 => new Vector3(24,15,-16),
                    _ => new Vector3(27,7,9)
                };
                g = g with { Spine=g.Spine+(body-now.Spine)*handover, Head=g.Head+(headTurn-now.Head)*handover,
                    Eyes=g.Eyes-now.Gaze*handover };
                feeling = hold;
                shut = Mathf.Max(shut,hide);
            }
        }
        else if (cue.Confirm)
        {
            // Fit the part, check it, then acknowledge the player.
            float fit = Pulse(t,0,.16f,.2f,.39f);
            float check = Pulse(t,.15f,.31f,.36f,.64f);
            float nod = Pulse(t,.38f,.49f,.52f,.77f);
            g = new(new(-6*fit+3*check,side*5*fit,0),new(-13*fit+9*check-9*nod,-5*side*fit,0),
                new(-4*side*fit,-5*fit+2*check),side>0 ? 13*fit : -5*fit,side<0 ? 13*fit : -5*fit,
                5*check,0,.31f*check);
            joy = Pulse(t,.22f,.45f,.8f,1.18f);
            shut = Pulse(t,.35f,.44f,.5f,.59f);
            feeling = .69f*joy;
        }
        else if (details)
        {
            float check = Pulse(t,0,.21f,.62f,.96f);
            g = new(default,new(-4*check,12*check,-3*check),new(6*check,-check));
        }
        else
        {
            float level = repeat ? 1.3f : .74f;
            float arm = selected is 2 or 5 or 6 or 7 or 8 ? level*(10*lift-11*wind) : 0;
            g = new(new(-3*sweep,side*(5*wind-5*sweep),-3*side*sweep),
                new(-8*sweep+3*lift,side*(10*wind-7*sweep),side*3*lift),
                new(5*side*wind,-4*sweep),side>0 ? arm : 0,side<0 ? arm : 0,5*sweep,0,.19f*sweep);
            feeling = (repeat ? .85f : .31f)*hold;
            shut = Pulse(t,.24f,.33f,.36f,.48f);
            joy = .4f*hold;
        }

        if (close)
        {
            feeling = Pulse(t,.26f,.67f,1.36f,2.36f);
            open = Pulse(t,.18f,.31f,.53f,.8f);
        }

        // Signature beats: a late sideways peek, a chin-up nod, or a two-beat
        // bounce. Keep the selected item visible throughout all three.
        float accent = (close || portrait || repeat ? 1 : flourish ? .73f : cue.Confirm ? .54f : .28f);
        float reaction = accent*answer, recovery = accent*echo;
        if (Pilot == 0)
        {
            g = g with { Head=g.Head+new Vector3(-6*reaction+6*recovery,7*reaction-13*recovery,3*reaction),
                Eyes=g.Eyes+new Vector2(7*recovery,-2*reaction+4*recovery),Spread=g.Spread-4*reaction };
            if (!cue.Steps) shut = Mathf.Max(shut,accent*Pulse(t,.52f,.62f,.69f,.84f));
            if (close) joy = .24f*echo;
        }
        else if (Pilot == 1)
        {
            g = g with { Head=g.Head+new Vector3(-9*recovery,5*reaction,-3*reaction),
                Left=g.Left-9*reaction, Spread=g.Spread+4*reaction };
            joy = Mathf.Max(joy,.65f*feeling);
        }
        else
        {
            g = g with { Spine=g.Spine+new Vector3(4*recovery,0,-6*reaction+5*recovery),
                Head=g.Head+new Vector3(5*reaction,0,10*recovery), Right=g.Right+9*reaction,
                Shift=g.Shift+.016f*(reaction-recovery), Fold=g.Fold+.33f*reaction };
            tease = (portrait || close || repeat || cue.Confirm || cue.Group == 3)
                ? Pulse(t,.64f,.74f,.91f,1.04f) : 0;
            open = Mathf.Max(open,.72f*reaction);
            joy = Mathf.Max(joy,feeling);
        }
        float idle = Ease(t,1.65f,2.4f);
        float drift = Mathf.Sin(time*1.14f+Pilot)*idle;
        float listen = Pulse(time%7.9f,3.7f,4.3f,4.92f,5.9f)*idle;
        g = g with { Head=g.Head+new Vector3(1.2f*drift,2.5f*drift,listen*(Pilot==2?-7:3)),
            Eyes=g.Eyes+attention*idle, Shift=g.Shift+.004f*drift };
        acting = acting.Blend(g,mix);
        if (!portrait || t>.2f) style = style.Lerp(Mood(Pilot),mix);
        expression = expression.Lerp(Mood(Pilot)*feeling,mix);
        bool rearView = rear || (selected < 0 && cue.Group == 2);
        lookBack = Mathf.Lerp(lookBack,rearView ? 1 : 0,1-Mathf.Exp(-8*dt));
        podClear = Mathf.Lerp(podClear,selected < 0 && cue.Group == 1 ? 1 : 0,1-Mathf.Exp(-9*dt));
        RimEnergy = Mathf.Lerp(RimEnergy,1.48f+(flourish ? .95f : .45f)*sweep,mix);
        blink = Mathf.Lerp(blink,Mathf.Max(shut,idle*Pulse(time%4.54f,3.4f,3.49f,3.55f,3.67f)),1-Mathf.Exp(-43*dt));
        wink = Mathf.Lerp(wink,tease,mix);
        surprise = Mathf.Lerp(surprise,open,mix);
        smile = Mathf.Lerp(smile,joy,mix);
    }

    void FaceAndHair(float dt,Vector3 angles,float sway,float breath)
    {
        float shy=expression.X, proud=expression.Y, playful=expression.Z;
        var gaze = now.Gaze+acting.Eyes+new Vector2(.24f*sway-5*shy+2*playful,-1.8f*gesture-2*shy+3*proud);
        face?.SetShaderParameter("bay_style",style);
        face?.SetShaderParameter("bay_gaze",gaze.Clamp(new Vector2(-8,-7),new Vector2(8,7)));
        face?.SetShaderParameter("bay_emote",new Vector4(shy,proud,playful,wink));
        face?.SetShaderParameter("bay_face",new Vector4(blink,smile,surprise,1));
        // Tip lag is independent of the head pose and survives model swaps.
        var goalAngles = angles + acting.Spine + now.Spine;
        hairFollow = hairFollow.Lerp(goalAngles,1-Mathf.Exp(-7.2f*dt));
        var lag = (hairFollow-goalAngles).Clamp(Vector3.One*-22,Vector3.One*22);
        float pitch = -1.4f*breath+gesture*4+.47f*lag.X;
        float roll = .46f*lag.Z-.39f*lag.Y;
        tailR.RotationDegrees = new(pitch,lag.Y*.51f,4+2*sway+roll);
        tailL.RotationDegrees = new(pitch,lag.Y*.51f,-4+2*sway+roll);
    }
}
