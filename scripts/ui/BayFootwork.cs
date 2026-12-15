using Godot;

public sealed partial class BayPose
{
    // Rigid shoes are separate only on the live inspection rig. Mesh authors
    // still work in knee-local coordinates and combat uses the merged shell.
    public static void AddJoints(Node3D rig, Loadout parts)
    {
        if (parts.Tank || parts.Quad) return;
        var lower = rig.GetNode<Node3D>("Slot3");
        lower.AddChild(new Node3D { Name="Waist" });
        foreach (string side in new[] { "R", "L" })
            lower.GetNode<Node3D>("Leg"+side+"/Knee").AddChild(new Node3D { Name="Boot" });
    }

    static readonly Vector3 Hip = new(0,.84f,0);
    const float Thigh = .38f, Calf = .371f;
    readonly record struct Foot(Vector3 Sole, float Yaw, float Pitch = 0)
    {
        public Foot Travel(Foot to, float u, float lift)
        {
            float k = u;
            float air = 4*k*(1-k);
            return new(Sole.Lerp(to.Sole,k)+Vector3.Up*(lift*air),Mathf.Lerp(Yaw,to.Yaw,k),
                Mathf.Lerp(Pitch,to.Pitch,k)+air*lift*1.85f*(2*k-1));
        }
    }
    readonly record struct Weight(Vector3 Offset, Vector3 Angles);
    Foot right = Standing(1), left = Standing(-1), rightStart, leftStart, rightEnd, leftEnd;
    Weight weight, weightStart, weightEnd;
    Node3D lower, bootR, bootL;
    int lead;
    float soleDepth;
    static Foot Standing(int side) => new(new(.17f*side,0,-.03f*side),-.18f*side);

    void BindFeet(Node3D rig,Loadout parts)
    {
        lower = rig.GetNode<Node3D>("Slot3");
        bootR = kneeR.GetNodeOrNull<Node3D>("Boot");
        bootL = kneeL.GetNodeOrNull<Node3D>("Boot");
        soleDepth = parts.D[3].Id switch { 14 => .457f, 15 => .461f, _ => .46f };
    }

    // Latch both contacts at the instant of the click, including a foot that
    // was airborne. The other foot cannot lift until this one has landed.
    void PlanStep()
    {
        rightStart = right;
        leftStart = left;
        weightStart = weight;
        float step = Mathf.Abs(goal.Step);
        int side = goal.Step < 0 ? 1 : -1;
        float width = .17f+.033f*step;
        float stride = .18f*step;
        float trail = .035f*step;
        float twist = -side*8*step, bank = -side*2*step;
        float down = .011f*step;
        if (selected < 0)
        {
            float size = cue.Pilot switch { 0 => .89f, 1 => 1.12f, _ => 1f };
            side = cue.Side;
            (width,stride,trail,twist,bank,down) = cue.Group switch
            {
                1 => (.231f,.231f,.098f,18f*side,-5f*side,.058f),
                2 => (.208f,.148f,.132f,-23f,4.5f,.034f),
                3 => (.17f,.138f,.06f,14f,-5f,.021f),
                _ when cue.Pilot == 1 => (.215f,.135f,.075f,9f,-3f,.013f),
                _ when cue.Pilot == 2 => (.168f,.15f,.064f,-14f,4f,.018f),
                _ => (.158f,.116f,.041f,-9f,3f,.008f)
            };
            if (cue.Group == 2 || cue.Group == 0 && cue.Pilot != 1) side = -1;
            if (cue.Group != 0) { stride *= size; trail *= size; }
        }
        Foot End(int s)
        {
            if (selected >= 0 && s != side) return Standing(s);
            float depth = s == side ? -stride : trail;
            return new(new(width*s,0,depth),-.18f*s+Mathf.DegToRad(twist*.48f));
        }
        rightEnd = End(1);
        leftEnd = End(-1);
        weightEnd = new(new(0,-down,-stride*.32f),new(0,twist,bank));
        lead = right.Sole.Y > 0 ? 1 : left.Sole.Y > 0 ? -1 : side;
    }

    void AdvanceStep()
    {
        float t = phase;
        float k = Ease(t,0,.39f+.42f*preparation);
        weight = new(weightStart.Offset.Lerp(weightEnd.Offset,k),weightStart.Angles.Lerp(weightEnd.Angles,k));
        Foot Step(Foot a, Foot b, bool first)
        {
            float progress = first ? Ease(t,.11f,.515f) : Ease(t,.52f,.865f);
            float distance = (a.Sole-b.Sole).Length();
            float lift = Mathf.Min(.094f,distance*.48f);
            if (travel && first) lift = cue.Pilot switch { 0 => .123f, 1 => .153f, _ => .188f };
            if (a.Sole.Y > 0)
            {
                progress = Ease(t,0,.36f);
                lift = 0;
            }
            return a.Travel(b,progress,lift);
        }
        right = Step(rightStart,rightEnd,lead>0);
        left = Step(leftStart,leftEnd,lead<0);
        if (!travel) return;

        // Push from the planted side, absorb the landing with a second knee
        // compression, then let the rear foot catch up under the hips.
        float load = preparation*Pulse(t,0,.145f,.19f,.46f);
        float drive = Pulse(t,.16f,.355f,.38f,.585f);
        float land = Pulse(t,.375f,.55f,.56f,.775f);
        float catchUp = Pulse(t,.39f,.58f,.69f,.97f);
        float twist = -15*load+29*drive-8*land;
        float depth = cue.Group switch { 1 => .125f, 2 => .079f, 3 => .113f, _ => .063f };
        float gain = cue.Pilot switch { 0 => .86f, 1 => 1.08f, _ => 1f };
        var push = new Vector3(lead*(-.089f*load+.073f*catchUp),
            -.072f*load-depth*land+.009f*drive,.05f*load-.056f*land);
        weight = new(weight.Offset+push*gain,
            weight.Angles+new Vector3(-7*load+5*drive,turnSign*twist,lead*(6*load-7*land))*gain);
    }

    Vector3 PlaceFeet()
    {
        if (fixedBase) return Vector3.Zero;
        var hips = Rotation(weight.Angles);
        Vector3 delta = weight.Offset+Vector3.Right*(now.Shift+acting.Shift);
        const float floor = -.004f; // platform .126, turntable origin .13
        Vector3 Ankle(Foot contact) => contact.Sole+Vector3.Up*(floor+soleDepth-Calf);
        var hipAxis = hips * new Vector3(.09f,0,0);
        Vector3 a = Ankle(right), b = Ankle(left);
        // Limit pelvis height by the reach of both legs, including the
        // support leg during a lateral push. Never stretch the shin.
        float Limit(Vector3 axis,Vector3 ankle)
        {
            var d = Hip + delta + axis - ankle;
            const float reach = Thigh+Calf-.001f;
            return ankle.Y + Mathf.Sqrt(Mathf.Max(0,reach*reach-d.X*d.X-d.Z*d.Z))-Hip.Y-axis.Y;
        }
        delta.Y = Mathf.Min(delta.Y, Mathf.Min(Limit(hipAxis,a),Limit(-hipAxis,b)));
        lower.Transform = new(hips,Hip+delta-hips*Hip);
        SolveLeg(legR,kneeR,bootR,Hip+delta+hipAxis,a,right);
        SolveLeg(legL,kneeL,bootL,Hip+delta-hipAxis,b,left);
        return delta;
    }

    void SolveLeg(Node3D leg,Node3D knee,Node3D boot,Vector3 hip,Vector3 ankle,Foot contact)
    {
        var yaw = new Basis(Vector3.Up,contact.Yaw);
        var d = yaw.Transposed()*(ankle-hip);
        float roll = Mathf.Atan2(d.X,-d.Y);
        float bend = Mathf.Acos(Mathf.Clamp((d.LengthSquared()-Thigh*Thigh-Calf*Calf)/(2*Thigh*Calf),-1,1));
        float pitch = Mathf.Atan2(-d.Z,Mathf.Sqrt(d.X*d.X+d.Y*d.Y))
            + Mathf.Atan2(Calf*Mathf.Sin(bend),Thigh+Calf*Mathf.Cos(bend));
        var thigh = yaw * new Basis(Vector3.Back,roll) * new Basis(Vector3.Right,pitch);
        leg.Transform = lower.Transform.AffineInverse()*new Transform3D(thigh,hip);
        knee.Rotation = new(-bend,0,0);
        var sole = (thigh*knee.Basis).Transposed()*yaw*new Basis(Vector3.Right,contact.Pitch);
        var joint = Vector3.Down*Calf;
        boot.Transform = new(sole,joint-sole*joint);
    }
}
