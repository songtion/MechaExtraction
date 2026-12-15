using Godot;

// The animation state belongs to the bay, not the disposable preview mesh.
// Angles below are authored in degrees in the rig's own joint space.
public sealed partial class BayPose
{
    readonly record struct Arm(Vector3 Shoulder, float Bend, float Roll = 0)
    {
        public Arm Mirror() => new(Flip(Shoulder), Bend, -Roll);
        public Arm Blend(Arm other, float shoulder, float elbow) => new(
            Shoulder.Lerp(other.Shoulder, shoulder), Mathf.Lerp(Bend, other.Bend, elbow),
            Mathf.Lerp(Roll, other.Roll, elbow));
    }

    readonly record struct Stance(Vector3 Spine, Vector3 Head, Vector2 Gaze, Arm Right, Arm Left,
        float Wings = 0, float RightMount = 0, float LeftMount = 0, float Step = 0, float Shift = 0)
    {
        public Stance Mirror() => new(Flip(Spine), Flip(Head), new(-Gaze.X,Gaze.Y), Left.Mirror(),
            Right.Mirror(), Wings, LeftMount, RightMount, -Step, -Shift);
    }
    static Vector3 Flip(Vector3 angles) => new(angles.X,-angles.Y,-angles.Z);
    static readonly Arm RestR = new(new(-10,-13,10),66);
    static readonly Arm RestL = new(new(-7,16,-8),57);
    static readonly Stance Rest = new(default, default, default, RestR, RestL);
    static Stance Tab(BayCue beat)
    {
        // Different resting silhouettes remain legible after the action ends.
        if (beat.Group == 0)
            return beat.Pilot switch
            {
                1 => Rest with { Spine=new(5,17,-6), Head=new(-6,5,6), Right=new(new(-9,-4,19),62), Left=new(new(-16,15,-22),62), Shift=-.03f },
                2 => Rest with { Spine=new(-5,6,7), Head=new(1,13,-13), Right=new(new(-6,11,15),76), Left=new(new(2,9,-24),71), Shift=.031f },
                _ => Rest with { Spine=new(-3,-7,4), Head=new(-4,23,3), Right=new(new(-6,2,13),64), Left=new(new(-10,12,-19),53), Shift=.024f }
            };
        if (beat.Group == 2)
            return new(new(-11,-34,-10),new(31,-72,16),new(7,2),
                new(new(17,-21,32),75),new(new(-24,21,-28),47), Wings:1.05f, Step:-.68f, Shift:.036f);
        if (beat.Group == 3)
            return beat.Pilot switch
            {
                1 => new(new(13,44,-15),new(-23,-17,6),new(2,-1),
                    new(new(-27,-23,25),40),new(new(6,15,-24),86),Wings:.58f, Step:.8f, Shift:-.04f),
                2 => new(new(-14,-17,14),new(23,26,-20),new(-2,2),
                    new(new(12,-15,29),86),new(new(-16,17,-32),56),Wings:.4f, Step:-.76f, Shift:.034f),
                _ => new(new(-12,4,-8),new(30,15,6),new(-1,2),
                    new(new(-11,-18,13),48),new(new(10,14,-14),85),Wings:.2f,Step:.65f, Shift:-.018f)
            };

        Stance present = beat.Pilot switch
        {
            1 => new(new(9,22,-11),new(-17,-42,7),new(4,0),
                new(new(14,-4,27),63,24),new(new(-16,16,-25),46),Step:.78f,Shift:-.03f),
            2 => new(new(-8,17,-12),new(-2,-42,14),new(3,1),
                new(new(10,6,29),82,24),new(new(-4,24,-27),50),Step:-.73f,Shift:.02f),
            _ => new(new(5,13,9),new(-12,-34,-12),new(2,-1),
                new(new(6,6,21),70,20),new(new(-16,22,-23),54),Step:.38f,Shift:-.015f)
        };
        if (!beat.Reverse) return present;
        var reverse = present.Mirror();
        var show = beat.Pilot switch
        {
            1 => new Arm(new(22,-5,-20),94,-22),
            2 => new Arm(new(29,-8,-20),103,-21),
            _ => new Arm(new(21,-5,-20),96,-23)
        };
        float lean = beat.Pilot == 2 ? 3 : 13;
        return reverse with { Left=show, Spine=reverse.Spine+new Vector3(-lean,0,4),
            Head=reverse.Head+new Vector3(lean+13,0,-4) };
    }

    static Stance Present(int slot) => slot switch
    {
        // Incline the visor, then return the gaze to the viewer.
        0 => Rest with { Spine=new(-3,-6,1), Head=new(5,15,-8), Gaze=new(-1,1), RightMount=.28f, LeftMount=.28f },
        // Draw back the shoulders and clear the core with both forearms.
        1 => new(new(5,-9,-3),new(-16,-3,4),new(0,-4),
            new(new(-18,-22,27),59,18),new(new(-16,22,-26),54,-18), Wings:.22f),
        2 => new(new(-3,16,-4),new(-19,-42,4),new(4,-4),
            new(new(12,-27,46),61,-68), new(new(-14,20,-13),51), Shift:-.024f),
        3 => Rest with { Spine=new(-7,-10,4), Head=new(-15,13,-3), Gaze=new(-2,-4), Step=1,
            Left=new(new(-17,18,-23),64), Right=new(new(-4,-20,21),60), Shift=.033f },
        4 => new(new(-12,5,0),new(5,-28,-4),new(4,0),
            new(new(-8,-19,24),57),new(new(-11,16,-25),62), Wings:1),
        // Present each forearm broadside, keeping the opposite arm lowered.
        5 => new(new(-3,12,-4),new(-13,-28,3),new(4,-4),
            new(new(26,3,14),77,21),new(new(-13,19,-13),41), Shift:-.023f),
        6 => new(new(-2,-10,5),new(-12,29,-4),new(-4,-4),
            new(new(-16,-16,14),49),new(new(23,-5,-14),87,-21), Shift:.024f),
        7 => new(new(-4,6,6),new(-8,-33,-6),new(4,-2),
            new(new(3,-12,26),59),RestL, RightMount:1, Shift:-.018f),
        8 => new(new(-4,-6,-6),new(-8,33,6),new(-4,-2),
            RestR,new(new(3,15,-27),61), LeftMount:1, Shift:.018f),
        9 => Rest with { Spine=new(-4,8,1), Head=new(-6,-17,10), Gaze=new(-3,3), LeftMount=.46f },
        10 => new(new(-14,-12,-4),new(6,32,3),new(-3,0),
            new(new(7,-9,20),67),new(new(8,9,-20),65), Wings:.84f, Shift:.016f),
        11 => new(new(-3,13,4),new(-12,-9,-5),new(0,-4),
            new(new(-18,-15,31),69,22),new(new(-22,16,-33),58,-21), Wings:.42f),
        _ => Rest
    };

    Node3D upper, head, visor, sensor, tailR, tailL, podR, podL, wingR, wingL;
    bool travel;
    float turnSign, preparation = 1;
    // Posed points in turntable space. Keep the camera independent of
    // scene nodes, which are replaced when previewing equipment.
    public readonly record struct Landmarks(Vector3 Chest, Vector3 Wrist, Vector3 Wing, Vector3 Eyes);
    public Landmarks Track { get; private set; }
    Node3D armR, armL, elbowR, elbowL, legR, legL, kneeR, kneeL;
    ShaderMaterial face;
    bool fixedBase;
    float podYawR, podYawL;
    Stance start = Rest, goal = Rest, now = Rest;
    Loadout equipment;
    BayCue cue = new(BayAction.Enter,0,0,-1);
    int selected => cue.Slot;
    bool rear => cue.Rear;
    float time, phase = 1, speed, gesture, wrist, reactionTime=5, lookBack;
    Vector3 expression;
    public int Pilot { get; private set; }

    public void ChangePilot(int index)
    {
        Pilot = Mathf.Clamp(index,0,2);
        face?.SetShaderParameter("pilot_style",Pilot);
        style = Mood(Pilot);
    }

    public void Bind(Node3D model, Loadout parts)
    {
        Node3D Joint(string name) => (Node3D)model.FindChild(name,true,false);
        upper = Joint("Upper"); head = Joint("Head");
        visor = Joint("Slot0").GetNode<Node3D>("P");
        sensor = Joint("Slot9");
        face = head.GetNodeOrNull<MeshInstance3D>("Mantle")?.MaterialOverride as ShaderMaterial;
        tailR = Joint("TailR"); tailL = Joint("TailL");
        podR = Joint("Slot7"); podL = Joint("Slot8");
        podYawR = MountAngle(parts.D[7].Wpn);
        podYawL = -MountAngle(parts.D[8].Wpn);
        wingR = Joint("WingR"); wingL = Joint("WingL");
        armR = Joint("ArmR"); armL = Joint("ArmL");
        elbowR = armR.GetNode<Node3D>("E"); elbowL = armL.GetNode<Node3D>("E");
        legR = Joint("LegR"); legL = Joint("LegL");
        kneeR = legR.GetNode<Node3D>("Knee"); kneeL = legL.GetNode<Node3D>("Knee");
        equipment = parts;
        fixedBase = parts.Tank || parts.Quad;
        BindFeet(model,parts);
        face?.SetShaderParameter("pilot_style",Pilot);
        // Re-target from the visible pose, even mid-transition. Passive previews
        // do not restart a pilot's reaction or settle animation on every hover.
        var target = Target();
        if (target != goal) Animate(target,.45f);
        Apply(0);
    }

    Stance Target() => rear
        ? new(new(2,-43,-5),new(0,-62,5),new(4,0),new(new(27,-4,16),59,-9),
            new(new(-8,21,-15),44),Wings:1.16f,LeftMount:.4f,Shift:-.014f)
        : selected < 0 ? ReadyStance() : Inspection(selected,cue.Mirror);

    Stance ReadyStance()
    {
        var pose = Tab(cue);
        if (equipment == null) return pose;
        // Carry long modules higher on the free arm when crouching.
        Arm Carry(Arm arm, int side)
        {
            var item = equipment.D[side > 0 ? 5 : 6].Wpn;
            if (item is not (Wpn.Lance or Wpn.WaveBlade)) return arm;
            float lift = Mathf.Max(0,87-arm.Bend);
            return arm with { Shoulder=arm.Shoulder+new Vector3(0,0,side*lift*.29f), Bend=arm.Bend+lift };
        }
        return pose with { Right=Carry(pose.Right,1), Left=Carry(pose.Left,-1) };
    }

    public void Select(BayCue beat, float cameraSeconds, float direction)
    {
        cue = beat;
        reactionTime = 0;
        turnSign = direction;
        Animate(Target(), cameraSeconds,beat.Steps);
    }

    public void Accent(BayCue beat)
    {
        cue = beat;
        reactionTime = 0;
        if (beat.Action == BayAction.Pilot)
        {
            Pilot = beat.Pilot;
            Animate(Target(),.59f);
        }
    }

    void Animate(Stance target,float cameraSeconds,bool stepThrough = false)
    {
        start = now;
        goal = target;
        // A fast retarget has already loaded the support leg. Do not add
        // another wind-up on top of that pose, especially on repeated Q/E.
        preparation = travel ? Ease(phase,.28f,.78f) : 1;
        travel = stepThrough;
        PlanStep();
        float extra = selected >= 0 && equipment != null ? WeightTime(equipment.D[selected].Wpn) : 0;
        speed = 1 / (travel ? cameraSeconds : Mathf.Max(.58f,cameraSeconds+.15f+extra));
        phase = 0;
    }

    // The eyes lead the movement. The elbow and the booster hinges settle last.
    static float Ease(float t, float delay, float end)
    {
        float u = Mathf.Clamp((t-delay)/(end-delay),0,1);
        return u*u*(3-2*u);
    }
    void Advance(float dt)
    {
        time += dt;
        phase = Mathf.Min(1,phase+dt*speed);
        float eyes = Ease(phase,0,.28f), neck = Ease(phase,.025f,.69f);
        float torso = Ease(phase,.06f,.83f), shoulder = Ease(phase,.10f,.85f);
        float elbow = Ease(phase,.19f,.97f), panels = Ease(phase,.15f,1);
        if (travel)
        {
            // The planted leg initiates a turn. The arm continues past the
            // body and the wrist is the last joint to settle.
            float early = .29f*(1-preparation);
            torso = Ease(phase,.15f*preparation,.625f-early);
            neck = Ease(phase,.07f*preparation,.54f-early);
            shoulder = Ease(phase,.22f*preparation,.72f-early);
            elbow = Ease(phase,.31f*preparation,.86f-early);
            panels = Ease(phase,.24f*preparation,.77f-early);
        }
        AdvanceStep();
        // Brief down-glance and a soft return, also when inspecting the same slot again.
        float dip = Ease(phase,0,.32f)-Ease(phase,.32f,.92f);
        gesture = Mathf.Lerp(gesture,dip,1-Mathf.Exp(-23*dt));
        // Turn the selected wrist out as the camera settles, then ease back.
        float turn = Ease(phase,.34f,.73f)-Ease(phase,.73f,1);
        float side = selected == 5 ? 1 : selected == 6 ? -1 : 0;
        if (side != 0 && equipment != null)
        {
            // Heavy shells swing through a lower arc. Short modules lead with
            // a quick wrist flip. The other hand stays out of the inspection.
            turn *= equipment.D[selected].Wpn switch
            {
                Wpn.Gatling or Wpn.Bazooka or Wpn.HeavyBlade => -.51f,
                Wpn.Slicer or Wpn.Baton or Wpn.Handgun => 1.44f,
                Wpn.Lance or Wpn.WaveBlade => .35f,
                _ => 1
            };
        }
        wrist = Mathf.Lerp(wrist,side*turn,1-Mathf.Exp(-25*dt));
        now = new(start.Spine.Lerp(goal.Spine,torso),start.Head.Lerp(goal.Head,neck),
            start.Gaze.Lerp(goal.Gaze,eyes),start.Right.Blend(goal.Right,shoulder,elbow),
            start.Left.Blend(goal.Left,shoulder,elbow),Mathf.Lerp(start.Wings,goal.Wings,panels),
            Mathf.Lerp(start.RightMount,goal.RightMount,shoulder),Mathf.Lerp(start.LeftMount,goal.LeftMount,shoulder),
            goal.Step,Mathf.Lerp(start.Shift,goal.Shift,Ease(phase,0,.63f)));
        if (travel) now = FollowThrough(now,phase);
    }

    static Basis Rotation(Vector3 degrees) => Basis.FromEuler(degrees * (Mathf.Pi/180f));
    public void Apply(float dt)
    {
        Advance(dt);
        React(dt);
        float shy=expression.X, proud=expression.Y, playful=expression.Z;
        float breath = Mathf.Sin(time*1.96f), sway = Mathf.Sin(time*1.28f);
        Vector3 hips = PlaceFeet();
        Vector3 pivot = new(0,.89f,0);
        var body = Rotation(now.Spine + acting.Spine + new Vector3(.45f*breath-2*gesture-6*shy+4*proud,5*shy-6*proud,.42f*sway+3*playful));
        upper.Transform = new(body,pivot-body*pivot+hips+Vector3.Up*(.003f*breath));
        var glance = new Vector3((rear?-4:-10)*shy+14*proud+4*playful, (rear?8:24)*shy-7*proud, 8*shy-3*proud-14*playful);
        var headAngles = now.Head+glance+acting.Head+new Vector3(-5*gesture+.5f*sway,.85f*sway,.63f*breath);
        var neck = Rotation(headAngles);
        head.Basis = visor.Basis = neck;
        sensor.Transform = new(neck, head.Position-neck*head.Position);
        FaceAndHair(dt, headAngles, sway, breath);
        PoseSide(1,now.Right,armR,elbowR,podR,wingR,now.RightMount,breath);
        PoseSide(-1,now.Left,armL,elbowL,podL,wingL,now.LeftMount,breath);

        if (travel && phase < 1)
        {
            var arm = cue.Reverse ? armL : armR;
            var elbow = cue.Reverse ? elbowL : elbowR;
            var chest = upper.Transform;
            Track = new(chest * new Vector3(0,1.24f,0),
                chest * arm.Transform * elbow.Transform * new Vector3(0,-.255f,0),
                chest * wingR.Transform * new Vector3(.11f,.19f,.08f),
                chest * head.Transform * new Vector3(0,.12f,-.10f));
        }
    }

    void PoseSide(int s, Arm pose, Node3D shoulder, Node3D elbow, Node3D pod, Node3D wing, float reveal, float breath)
    {
        float display = Mathf.Max(0,s*wrist);
        float tuck=expression.X, open=expression.Y;
        float arm = s > 0 ? acting.Right : acting.Left;
        shoulder.RotationDegrees = pose.Shoulder + new Vector3(arm,0,s*acting.Spread) + new Vector3(-2*gesture+18*tuck-4*open,0,
            s*(2.8f*gesture+.4f*breath+6*display-15*tuck+7*open));
        elbow.Basis = Rotation(new(pose.Bend+gesture*6+4*display+arm*.48f,0,0))*Rotation(new(0,pose.Roll-17*s*display,0));
        var unit = equipment.D[s>0?7:8].Wpn;
        bool longPod = unit is Wpn.Cannon or Wpn.GCannon or Wpn.LaserCannon;
        float floatHeight = unit==Wpn.Drone ? reveal*(.031f+.018f*Mathf.Sin(time*4+s)) : 0;
        float clear = (s>0 ? lookBack : 0) + .25f*acting.Fold;
        float elevation = longPod ? 32 : 7;
        pod.Position = new(s*(.2f+.061f*reveal+.044f*podClear),1.42f+(longPod ? .113f : .025f)*reveal-.09f*clear+floatHeight,
            .06f-.083f*reveal+.174f*clear-floatHeight+.094f*podClear);
        pod.RotationDegrees = new(elevation*reveal,(s > 0 ? podYawR : podYawL)*reveal,-s*8*reveal);
        float spread = now.Wings+acting.Fold;
        wing.RotationDegrees = new(-7-16*spread,s*(26-19*spread),-s*(30+37*spread+3*gesture+.5f*breath));
    }
}
