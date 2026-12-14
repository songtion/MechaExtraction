using Godot;
using System;
using System.Collections.Generic;

// A deterministic corner cut shared by the Godot collision boxes and the
// outer skin. Local X and Z both point from the exposed core to the street.
public sealed class RainFracture
{
    internal readonly Vector3 Direction;
    internal readonly float Width, Depth, Base;
    readonly Vector3 pivot, x, z;
    readonly float height;
    readonly int seed;
    readonly List<Aabb> solids = new();
    // A deck is an L in plan. U and V are measured along the local normal
    // and tangent, which can trade places at each successive break.
    readonly record struct Deck(float Y, Vector3 N, Vector3 T, float U, float V, float Wing, float Run);
    readonly record struct Remnant(Vector3 Start, Vector3 N, Vector3 T, float Span, float H);
    readonly List<Deck> plates = new();
    readonly List<Remnant> fragments = new();
    readonly List<(Vector3 foot,float length,bool hanging)> tears = new();
    readonly float pier;

    internal IReadOnlyList<Aabb> Pieces => solids;
    internal Vector3 Corner => pivot;

    internal static RainFracture Plan(Vector3 c, Vector3 s)
    {
        // Keep playable low roofs, towers and nonstandard floor plates intact.
        if (s.Y < 10 || s.Y > 33 || s.X < 23 || s.X > 30 || Mathf.Abs(s.X-s.Z) > .01f) return null;
        float bottom = c.Y - s.Y*.5f;
        if (Mathf.Abs(bottom) > .02f && Mathf.Abs(bottom-4.2f) > .02f) return null;
        int key = unchecked((int)(c.X*4)*1237919 ^ (int)(c.Z*4)*8740927 ^ (int)(s.Y*101)*379);
        var r = new Random(key);
        bool avenue = Mathf.Abs(c.X+38) < 25 && c.Z < -302;
        if (!avenue && r.NextSingle() > .29f) return null;
        float sx = avenue ? (c.X < -38 ? 1 : -1) : (r.Next(2)==0 ? -1 : 1);
        float sz = avenue ? (c.Z < -418 ? 1 : -1) : (r.Next(2)==0 ? -1 : 1);
        // Opposing walls break at different ends of the nearest block.
        if (avenue && c.X > -38 && Mathf.Abs(c.Z+418) < 28) sz = -sz;
        return new RainFracture(c,s,key,r,sx,sz);
    }

    RainFracture(Vector3 c, Vector3 s, int key, Random rng, float sx, float sz)
    {
        seed = key;
        x = Vector3.Right*sx; z = Vector3.Back*sz; Direction = x+z;
        Width = s.X*(.29f+.102f*rng.NextSingle());
        Depth = s.Z*(.24f+.15f*rng.NextSingle());
        Base = 3.7f*Math.Max(1,Mathf.FloorToInt(s.Y*(.24f+.22f*rng.NextSingle())/3.7f));
        height = s.Y-Base;
        pivot = c + x*(s.X*.5f-Width) + z*(s.Z*.5f-Depth) + Vector3.Up*(Base-s.Y*.5f);
        void Add(float u,float y,float v,float w,float h,float d)
        {
            var a = At(u,y,v); var b = At(u+w,y+h,v+d);
            solids.Add(new Aabb(a.Min(b),(a-b).Abs()));
        }
        // The full ground footprint remains one collider, including the
        // existing clear space beneath any elevated piloti block.
        Add(Width-s.X,-Base,Depth-s.Z,s.X,Base,s.Z);
        Add(Width-s.X,0,Depth-s.Z,s.X-Width,height,s.Z);
        Add(0,0,Depth-s.Z,Width,height,s.Z-Depth);
        float R(float a,float b) => a+(b-a)*rng.NextSingle();
        float last = 0, px = Width*R(.235f,.457f), pz = Depth*R(.244f,.449f);
        pier=R(.46f,.72f);
        // Remaining party walls are real obstructions, not painted panels.
        // Each fits entirely on a supported strip of the floor below it.
        void ReturnWall(float y,bool swap,float edge,float available,float ceiling)
        {
            float span = Math.Min(available*.74f,R(1.28f,3.31f));
            float start = rng.NextSingle()<.67f ? 0 : (available-span)*R(.51f,.89f);
            float h = Math.Min(ceiling-.48f,R(.78f,2.87f));
            if (h < .44f) return;
            float outer = edge-.087f;
            if (swap) Add(start,y,outer-.27f,span,h,.27f);
            else Add(outer-.27f,y,start,.27f,h,span);
            fragments.Add(new Remnant(swap ? At(start,y,outer) : At(outer,y,start),
                swap ? z : x,swap ? x : z,span,h));
        }
        bool side = rng.Next(2)==0;
        ReturnWall(0,side,side ? Depth : Width,side ? Width : Depth,Math.Min(3.12f,height));
        int snapped = rng.Next(5);
        for (float y=3.7f; y < height-.72f; y+=3.7f)
        {
            if (rng.NextSingle()<.68f) side=!side;
            float span = side ? Depth : Width, across = side ? Width : Depth;
            float u = Math.Max((side ? pz : px)+pier+.24f,span*R(.53f,.78f));
            float v = Math.Max((side ? px : pz)+pier+.24f,across*R(.59f,.94f));
            float wing = (span-u)*R(.55f,.98f), run = v*R(.32f,.75f);
            Add(0,y-.36f,0,side ? v : u,.36f,side ? u : v);
            if (side) Add(0,y-.36f,u,run,.36f,wing);
            else Add(u,y-.36f,0,wing,.36f,run);
            if (plates.Count == snapped)
            {
                // Interrupted pier. Both halves bear on a slab or beam.
                float lo = R(.44f,1.59f), hi = R(.39f,.91f);
                Add(px,last,pz,pier,lo,pier);
                Add(px,y-.64f-hi,pz,pier,hi,pier);
                tears.Add((At(px,last+lo,pz),lo,false));
                tears.Add((At(px,y-.64f-hi,pz),hi,true));
            }
            else Add(px,last,pz,pier,y-last-.64f,pier);
            if (side) Add(px,y-.64f,0,pier,.28f,u);
            else Add(0,y-.64f,pz,u,.28f,pier);
            plates.Add(new Deck(y,side ? z : x,side ? x : z,u,v,wing,run));
            float room=Math.Min(3.06f,height-y);
            if (rng.NextSingle()<.76f) ReturnWall(y,side,u+wing,run,room);
            if (rng.NextSingle()<.43f) ReturnWall(y,!side,v,u,room);
            last = y;
        }
        float stub = Math.Min(height-last,R(.56f,1.94f));
        Add(px,last,pz,pier,stub,pier);
        tears.Add((At(px,last+stub,pz),stub,false));
    }

    Vector3 At(float u,float y,float v) => pivot + x*u + Vector3.Up*y + z*v;

    internal void Dress(Action<Vector3,Vector3,Vector3,Vector3,Vector3,Color> wall,
        Action<Vector3,Vector3,Vector3,Vector3,Vector3,Color> detail)
    {
        var r = new Random(seed ^ 37913);
        float R(float a,float b) => a+(b-a)*r.NextSingle();
        var up = Vector3.Up;
        var oxide = new Color(.162f,.073f,.039f);
        var concrete = new Color(.32f,.282f,.253f);
        var ash = new Color(.064f,.059f,.063f);
        var wire = new Color(.019f,.018f,.023f);
        var quad = wall;
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 toward,Color col)
        {
            var normal = (d-a).Cross(b-a).Normalized();
            if (normal.Dot(toward)<0) { (b,d)=(d,b); normal=-normal; }
            quad(a,b,c,d,normal,col);
        }
        void Bar(Vector3 a,Vector3 b,float width,Color col)
        {
            var dir = (b-a).Normalized();
            var cross = dir.Cross(Direction);
            if (cross.LengthSquared()<.015f) cross=dir.Cross(up);
            var offset = cross.Normalized()*width;
            var other = dir.Cross(offset);
            Face(a-offset,a+offset,b+offset,b-offset,other,col);
            Face(a-offset,a+offset,b+offset,b-offset,-other,col);
        }

        // The actual shear core remains solid. Irregular courses of paint,
        // soot and exposed blockwork break up the long interior planes.
        for (int face=0;face<2;face++)
        {
            var n = face==0 ? x : z;
            var along = face==0 ? z : x;
            float span = face==0 ? Depth : Width;
            var inset = pivot+n*.031f;
            var tint = r.Next(3) switch { 0=>new Color(.112f,.161f,.132f),
                1=>new Color(.159f,.099f,.066f), _=>new Color(.108f,.132f,.159f) };
            void Sheet(float lo,float hi,float left,float right,float d,Color col)
            {
                var a=inset+along*left+up*lo+n*d;
                var b=inset+along*right+up*lo+n*d;
                Face(a,a+up*(hi-lo),b+up*(hi-lo),b,n,col);
            }
            Sheet(0,height,0,span,0,ash*R(1.24f,2.19f));
            for (float floor=0;floor+1.25f<height;floor+=3.7f)
            {
                float h=Math.Min(3.34f,height-floor);
                var foot=inset+up*floor+n*.016f;
                var left=foot+along*R(.08f,span*.28f);
                var right=foot+along*(span-R(.07f,.47f));
                Face(left,right,right+up*R(.15f,.99f),left+up*R(.71f,1.21f),n,tint);
                if (h<2.72f) continue;
                if (r.NextSingle()<.45f)
                {
                    float a=span*R(.16f,.52f), b=a+R(.86f,1.77f);
                    Sheet(floor,floor+2.36f,a,b,.032f,ash*.27f);
                    Sheet(floor+2.36f,floor+2.51f,a-.12f,b+.095f,.047f,oxide);
                    Sheet(floor,floor+2.36f,a-.078f,a,.041f,ash*.51f);
                }
                else
                {
                    var start=foot+up*h+n*.014f;
                    Face(start,start+along*span,start+along*span-up*.21f,
                        start+along*(span*.28f)-up*R(.42f,1.66f),n,ash*.62f);
                }
            }
        }

        // Only detailed edges and wreckage use the short-range trim batch.
        quad=detail;
        void Rod(Vector3 foot,Vector3 direction,Vector3 end)
        {
            var knee=foot+direction;
            Bar(foot,knee,.031f,oxide);
            Bar(knee,knee+end,.024f,oxide*.63f);
        }

        // Chips wrap top, exposed edge and underside. The layer touches the
        // structural face along its two boundaries instead of covering it.
        void Lip(Vector3 start,Vector3 t,Vector3 n,float length)
        {
            int count=Math.Clamp(Mathf.CeilToInt(length/.89f),2,9);
            var at=start;
            var top=start+n*.026f-up*.022f;
            var low=start+n*.029f-up*.316f;
            for (int i=0;i<count;i++)
            {
                var to=start+t*(length*((i+1f)/count));
                float reach=i==count-1 ? .031f : R(.054f,.42f);
                var tip=to+n*reach-up*R(.009f,.163f);
                var baseTip=to+n*(reach*R(.39f,1.14f))-up*R(.29f,.51f);
                Face(top,tip,baseTip,low,n,concrete*R(.38f,.91f));
                Face(at,to,tip,top,up,concrete*R(.65f,1.15f));
                Face(at-up*.36f,low,baseTip,to-up*.36f,-up,ash*R(.77f,1.71f));
                if (r.NextSingle()<.2f)
                    Rod((at+to)*.5f-up*.16f-n*.05f,n*R(.5f,1.08f)-up*R(.02f,.41f),
                        t*R(-.39f,.39f)-up*R(.14f,1.09f));
                at=to; top=tip; low=baseTip;
            }
        }

        // An asymmetric stone shard with the bottom embedded in a load-bearing
        // surface. The same construction forms broken tops on the piers.
        void Shard(Vector3 p,Vector3 a,Vector3 b,Vector3 lift,Color tint)
        {
            var f=p-a-b; var g=p+a-b; var h=p+a+b; var i=p-a+b;
            var j=p-a*.66f-b*.78f+lift*R(.52f,.91f);
            var k=p+a*.54f-b*.87f+lift*R(.85f,1.14f);
            var l=p+a*.87f+b*.47f+lift*R(.26f,.73f);
            var m=p-a*.91f+b*.79f+lift*R(.24f,.64f);
            Face(f,g,k,j,-b,tint*.62f);
            Face(g,h,l,k,a,tint*.94f);
            Face(h,i,m,l,b,tint*.55f);
            Face(i,f,j,m,-a,tint*.79f);
            Face(j,k,l,m,lift,tint);
        }

        foreach (var floor in plates)
        {
            var (y,n,t,u,v,wing,run)=floor;
            var o=pivot+up*y;
            Lip(o+n*(u+wing),t,n,run);
            Lip(o+n*u+t*run,n,t,wing);
            Lip(o+n*u+t*run,t,n,v-run);
            Lip(o+t*v,n,t,u);

            // Deposits follow a real ledge, with a larger slab at the break
            // and gravel trailing away from its heel.
            var pile=o+n*(u-.69f)+t*(v-.62f);
            float angle=R(-.56f,.56f);
            var longAxis=n.Rotated(up,angle);
            var shortAxis=t.Rotated(up,angle);
            Shard(pile-up*.043f,longAxis*R(.43f,.68f),shortAxis*R(.23f,.4f),
                up*R(.24f,.53f),concrete*R(.67f,1.13f));
            for (int j=0;j<3;j++)
            {
                float scale=R(.088f,.24f);
                var p=pile-n*R(.51f,1.34f)+t*R(-.57f,.27f);
                Shard(p-up*.025f,shortAxis*scale,longAxis*(scale*.68f),up*scale,concrete*R(.46f,.92f));
            }

            if (r.NextSingle()<.63f)
            {
                bool outer=r.Next(2)==0;
                var axis=outer ? t : n;
                var normal=outer ? n : t;
                float len=outer ? v-run : u;
                var a=o+n*u+t*v-up*.208f-axis*(len*.09f);
                float sag=R(.85f,2.45f);
                var from=a;
                for (int j=1;j<=7;j++)
                {
                    float f=j/7f;
                    var to=a-axis*(len*.82f*f)+(normal*.39f-up*sag)*(4*f*(1-f));
                    Bar(from,to,.034f,wire);
                    if (j==2 && sag<1.6f)
                        Bar(to,to-up*R(.46f,1.31f)+axis*.18f,.024f,wire);
                    from=to;
                }
            }
        }
        foreach (var remnant in fragments)
        {
            var (basePoint,n,t,len,h)=remnant;
            var crest=basePoint+up*h;
            var back=n*.308f;
            // Unbonded caps and displaced courses leave a stepped, broken
            // silhouette around the opening. Their solid backing is in Pieces.
            int count=Math.Clamp(Mathf.CeilToInt(len/.63f),2,5);
            var left=crest+n*.019f+up*R(.14f,.43f);
            for (int j=0;j<count;j++)
            {
                float off=(j+1f)/count;
                var right=crest+t*(len*off)+n*.019f+up*R(.021f,.43f)*(1-.51f*off);
                var low=crest+t*(len*j/count)+n*.019f-up*R(.09f,.31f);
                var end=crest+t*(len*off)+n*.019f-up*R(.06f,.25f);
                Face(low,left,right,end,n,concrete*R(.41f,.98f));
                Face(left,right,right-back,left-back,up,concrete*1.08f);
                Face(low-back,left-back,right-back,end-back,-n,concrete*.63f);
                if(j==0) Face(left,left-back,low-back,low,-t,ash);
                if(j==count-1) Face(right,end,end-back,right-back,t,ash);
                left=right;
            }
            if (r.NextSingle()<.62f)
                Rod(crest+t*(len*.65f)-n*.13f-up*.1f,up*R(.48f,.84f),t*.31f+n*.23f);
            var foot=basePoint+t*(len*.45f)+n*.035f;
            Face(foot-t*(len*.45f),foot+t*(len*.52f),foot+t*(len*.41f)+up*(h*.21f),
                foot-t*(len*.45f)+up*(h*.76f),n,ash*1.89f);
        }

        foreach (var (foot,h,inverted) in tears)
        {
            var axis=inverted ? -up : up;
            var center=foot+(x+z)*(pier*.5f);
            Shard(center-axis*.046f,x*(pier*.53f),z*(pier*.52f),axis*R(.17f,.34f),concrete);
            for (int j=0;j<3;j++)
            {
                var p=foot+(x*(j==0 ? .21f : .78f)+z*(j==1 ? .16f : .84f))*pier-axis*.103f;
                Rod(p,axis*R(.41f,.94f),x*R(-.39f,.51f)+axis*.22f+z*R(-.32f,.24f));
            }
            // Split skin exposes dark aggregate near each sheared end.
            foreach (var n in new[] {x,z})
            {
                var t=n==x ? z : x;
                var a=foot+n*(pier+.018f);
                var b=a+t*pier;
                var high=b-axis*(h*.15f)+n*.058f;
                var low=a-axis*(h*.82f);
                Face(a,low,high,b,n,concrete*.47f);
                Face(low,high,b-axis*(h*.47f),a-axis*(h*.96f),n,concrete*.76f);
            }
        }
    }
}
