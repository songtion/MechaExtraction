using Godot;
using System;
using System.Collections.Generic;

// Cosmetic history only. Read the actual poses after prediction, animation
// and network interpolation. No collision bodies or gameplay scripts are copied.
public partial class MotionTrace : Node3D
{
    const int MaxActors = 8, Samples = 14, MaxEchoes = 6, Pieces = 18;
    const float Tail = .205f, Interval = .056f, EchoTime = .148f;
    static readonly Color Ice = new(.22f,.72f,1f), Copper = new(1f,.42f,.105f);
    static readonly StringName Rush = "travel";
    readonly Dictionary<Node3D,Track> tracks = new();
    readonly List<Node3D> stale = new();
    readonly List<Node3D> near = new(MaxActors+1);
    readonly List<float> distances = new(MaxActors+1);
    readonly ImmediateMesh ribbons = new();
    readonly Echo[] ghosts = new Echo[MaxEchoes];
    ShaderMaterial film;
    ShaderMaterial echoMaterial;
    MeshInstance3D wake;
    Raid raid;
    float time, sampleTime, scanAt;
    Vector3 velocity;
    Vector2 flow;
    bool started, test;
    public int EchoCount { get; private set; }
    public int TrailCount { get; private set; }

    readonly record struct Sample(Vector3 A, Vector3 B, float Weight, float At);
    sealed class Track
    {
        public readonly Sample[] Trail = new Sample[Samples];
        public int Count, Head;
        public Vector3 Last, Smooth, Side;
        public float Next, LastTime;
        public bool Seen;
        public readonly List<MeshInstance3D> Parts = new();
        public Node3D Root;
        public Track(Vector3 start,float now) { Last=start; LastTime=now; }
        public Sample Ago(int i) => Trail[(Head+Samples-i)%Samples];
    }
    sealed class Echo
    {
        public readonly MeshInstance3D[] Draws = new MeshInstance3D[Pieces];
        public Node3D Actor;
        public float End;
        public int Count;
        public void Clear()
        {
            for(int i=0;i<Count;i++) Draws[i].Visible=false;
            Count=0;
            Actor=null;
        }
    }

    public override void _Ready()
    {
        raid=(Raid)GetParent();
        ProcessPriority=110;
        test=Array.IndexOf(OS.GetCmdlineUserArgs(),"--rain-velocity")>=0;
        var district=raid.GetNodeOrNull<Node>("AfterRain") ?? raid.GetNodeOrNull<Node>("Foundry");
        if(district!=null) film=district.Get("film").As<ShaderMaterial>();
        var line=new ShaderMaterial {Shader=GD.Load<Shader>("res://scripts/afterrain/fx/wake.gdshader"),RenderPriority=3};
        echoMaterial=new ShaderMaterial {Shader=GD.Load<Shader>("res://scripts/afterrain/fx/echo.gdshader"),RenderPriority=1};
        wake=NewDraw(line);
        wake.Mesh=ribbons;
        for(int i=0;i<MaxEchoes;i++) ghosts[i]=new();
    }

    MeshInstance3D NewDraw(Material surface)
    {
        var part=new MeshInstance3D {Visible=false,MaterialOverride=surface,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,GIMode=GeometryInstance3D.GIModeEnum.Disabled};
        AddChild(part);
        return part;
    }

    // Keep the nearest moving subjects. Retain a history only while a
    // subject is close, with a small margin for entering the frame.
    void Candidate(Node3D n, Vector3 eye)
    {
        if(n==null || !IsInstanceValid(n)) return;
        float d=eye.DistanceSquaredTo(n.GlobalPosition);
        if(d>54*54 || !n.IsVisibleInTree()) return;
        int i=0;
        while(i<near.Count && distances[i]<=d) i++;
        if(i>=MaxActors-1) return;
        near.Insert(i,n); distances.Insert(i,d);
        if(near.Count>=MaxActors) { near.RemoveAt(MaxActors-1); distances.RemoveAt(MaxActors-1); }
    }

    public override void _Process(double delta)
    {
        var cam=GetViewport().GetCamera3D();
        if(cam==null || raid.Me==null) return;
        float dt=(float)delta;
        time+=dt;
        sampleTime+=dt;
        var eye=cam.GlobalPosition;
        if(EchoCount>0) echoMaterial.SetShaderParameter("clock",time);
        EchoCount=0;
        foreach(var g in ghosts)
        {
            if(g.Actor==null) continue;
            if(!IsInstanceValid(g.Actor) || !g.Actor.IsVisibleInTree() || time>=g.End) g.Clear();
            else EchoCount++;
        }
        if(sampleTime>=.015f)
        {
            // Refresh the shortlist at 10 Hz. Sample those already in
            // range at up to 60 Hz, independent of the enemy population.
            if(time>=scanAt)
            {
                near.Clear(); distances.Clear();
                foreach(var a in raid.Avatars.Values) if(a.Active) Candidate(a,eye);
                foreach(var e in raid.Enemies.Values) if(!e.Dead && e.Type!=5) Candidate(e,eye);
                scanAt=time+.1f;
            }
            foreach(var t in tracks.Values) t.Seen=false;
            var player=raid.Me;
            velocity=Vector3.Zero;
            if(!player.InIntro && !player.Dead && !player.Downed && !player.Done && !raid.MapOpen)
                Observe(player,true,eye);
            foreach(var n in near)
                if(IsInstanceValid(n) && n.IsVisibleInTree() && n is not Avatar { Active:false }
                    && n is not Enemy { Dead:true }) Observe(n,false,eye);
            stale.Clear();
            foreach(var pair in tracks) if(!pair.Value.Seen) stale.Add(pair.Key);
            foreach(var n in stale) { Cancel(n); tracks.Remove(n); }
            sampleTime=0;
        }
        if(film!=null)
        {
            Vector3 view=cam.GlobalBasis.Inverse()*velocity;
            float gain=Mathf.SmoothStep(3.2f,18f,velocity.Length());
            if(raid.Me.Aiming || raid.MapOpen) gain=0;
            var dir=new Vector2(view.X,-view.Y)/Mathf.Max(7,velocity.Length());
            flow=flow.Lerp(dir,1-Mathf.Exp(-dt*14));
            float blend=Mathf.Lerp(filmStrength,gain,1-Mathf.Exp(-dt*(gain>filmStrength ? 18 : 23)));
            if(blend<.003f) blend=0;
            if(blend>0 || filmStrength>0) film.SetShaderParameter(Rush,new Vector3(flow.X,flow.Y,blend));
            filmStrength=blend;
        }
        if(started) ribbons.ClearSurfaces();
        started=false;
        TrailCount=0;
        foreach(var pair in tracks) Ribbon(pair.Value,eye,pair.Key is Enemy ? Copper : Ice);
        if(started) ribbons.SurfaceEnd();
        wake.Visible=started;
        if(test) SetMeta("trace",new Vector3(TrailCount,EchoCount,filmStrength));
    }
    float filmStrength;

    void Cancel(Node3D n)
    {
        foreach(var g in ghosts) if(g.Actor==n) { g.Clear(); EchoCount--; }
    }

    void Observe(Node3D n,bool local,Vector3 eye)
    {
        var pos=n.GlobalPosition;
        if(!tracks.TryGetValue(n,out var t)) tracks[n]=t=new Track(pos,time);
        t.Seen=true;
        float dt=time-t.LastTime;
        if(dt<=0) return;
        var step=pos-t.Last;
        t.Last=pos; t.LastTime=time;
        if(dt>.12f || step.Length()>Mathf.Max(2f,dt*68f))
        {
            t.Count=0; t.Smooth=Vector3.Zero; Cancel(n); return;
        }
        var v=local ? raid.Me.Velocity : step/dt;
        t.Smooth=t.Smooth.Lerp(v,1-Mathf.Exp(-dt*31));
        if(local) velocity=t.Smooth;
        float speed=t.Smooth.Length();
        float strength=Mathf.SmoothStep(3.1f,15f,speed);
        if(strength<.014f && (t.Count==0 || time-t.Ago(0).At>Tail)) { t.Count=0; return; }
        float h=n is Enemy e ? Mathf.Clamp(e.CenterY,.37f,2.7f) : 1.21f;
        float span=n is Enemy unit ? Mathf.Clamp(unit.Radius*.55f,.23f,.84f) : .39f;
        var side=t.Smooth.Cross(Vector3.Up);
        if(side.LengthSquared()<.01f) side=n.GlobalBasis.X;
        side=side.Normalized();
        if(side.Dot(t.Side)<0) side=-side;
        t.Side=side;
        var center=pos+Vector3.Up*h;
        if(strength>.014f)
        {
            if(t.Count>0 && time-t.Ago(0).At>.065f) t.Count=0;
            var tip=side*span;
            t.Head=(t.Head+1)%Samples;
            t.Count=Math.Min(t.Count+1,Samples);
            t.Trail[t.Head]=new Sample(center-tip,center+tip,strength,time);
        }
        if(speed<8.4f || time<t.Next || eye.DistanceSquaredTo(pos)>32*32) return;
        Echo slot=null;
        int active=0;
        foreach(var g in ghosts)
        {
            if(g.Actor==n) active++;
            if(g.Actor==null) slot??=g;
        }
        if(slot==null || active>=2) return;
        t.Next=time+Interval;
        var model=n.GetNodeOrNull<Node3D>("Model") ?? n;
        if(model!=t.Root || t.Parts.Count==0 || !IsInstanceValid(t.Parts[0]))
        {
            t.Parts.Clear();
            t.Root=model;
            foreach(var child in model.FindChildren("*","MeshInstance3D",true,false))
            {
                var part=(MeshInstance3D)child;
                if(part.Mesh!=null && part.IsVisibleInTree()) t.Parts.Add(part);
            }
            float Extent(MeshInstance3D m) => (m.Mesh.GetAabb().Size*m.GlobalBasis.Scale).LengthSquared();
            t.Parts.Sort((a,b)=>Extent(b).CompareTo(Extent(a)));
        }
        // At a head-on angle the previous pose projects over the live body.
        // Keep the contour stronger on a lateral pass, legible from the rear.
        float alignment=Mathf.Abs(t.Smooth.Normalized().Dot((eye-center).Normalized()));
        float opacity=strength*(1-.82f*Mathf.SmoothStep(.57f,.985f,alignment));
        echoMaterial.SetShaderParameter("clock",time);
        slot.Actor=n;
        slot.End=time+EchoTime;
        foreach(var part in t.Parts)
        {
            if(!IsInstanceValid(part) || !part.IsVisibleInTree()) continue;
            int i=slot.Count++;
            var draw=slot.Draws[i] ??= NewDraw(echoMaterial);
            draw.Mesh=part.Mesh;
            draw.GlobalTransform=part.GlobalTransform;
            draw.SetInstanceShaderParameter("echo",new Vector4(time,opacity,n is Enemy ? 1 : 0,EchoTime));
            draw.Visible=true;
            if(slot.Count>=Pieces) break;
        }
        if(slot.Count>0) EchoCount++;
        else slot.Clear();
    }

    void Ribbon(Track t,Vector3 eye,Color tint)
    {
        if(t.Count<2) return;
        int count=0;
        while(count<t.Count && time-t.Ago(count).At<Tail) count++;
        if(count<2) return;
        if(!started) { ribbons.SurfaceBegin(Mesh.PrimitiveType.Triangles); started=true; }
        TrailCount++;
        for(int side=0;side<2;side++)
        {
            Vector3 prev=default,edge=default;
            float alpha=0;
            for(int j=0;j<count;j++)
            {
                var q=t.Ago(j);
                float age=(time-q.At)/Tail;
                float fade=(1-age)*(1-age)*q.Weight;
                var p=side==0?q.A:q.B;
                p.Y+=age*(.054f*Mathf.Sin(q.At*28+side*4)-.094f);
                var v=t.Ago(Math.Min(j+1,count-1));
                var tangent=j+1==count ? p-prev : (side==0?v.A:v.B)-p;
                var width=(eye-p).Cross(tangent).Normalized()*(.017f+.051f*fade);
                if(edge.Dot(width)<0) width=-width;
                if(j>0)
                {
                    Point(prev-edge,0,alpha); Point(prev+edge,1,alpha); Point(p-width,0,fade);
                    Point(p-width,0,fade); Point(prev+edge,1,alpha); Point(p+width,1,fade);
                }
                prev=p; edge=width; alpha=fade;
            }
        }
        void Point(Vector3 pos,float x,float a)
        {
            ribbons.SurfaceSetUV(new Vector2(x,a));
            ribbons.SurfaceSetColor(tint);
            ribbons.SurfaceAddVertex(pos);
        }
    }
}
