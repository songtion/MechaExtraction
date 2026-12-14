using Godot;
using System;
using System.Collections.Generic;

// Factory-built survey machines. One cached indexed surface per detachable
// part. Transforms, damage, crouching and replication remain on Enemy.
internal static class RainMachine
{
    static readonly Dictionary<(int type, int kind), ArrayMesh> parts = new();
    static ShaderMaterial finish;

    internal static void Attach(Area3D area, int type, int kind, Vector3 position, Vector3 size)
    {
        // Left and right modules share the same tooling, including their LODs.
        if (!parts.TryGetValue((type,kind), out var mesh))
        {
            if (finish == null)
            {
                finish = new ShaderMaterial { Shader = GD.Load<Shader>("res://scripts/afterrain/machine.gdshader") };
                AfterRain.BindSurface(finish, "alloy");
            }
            mesh = new Press().Build(type, kind, size);
            mesh.SurfaceSetMaterial(0, finish);
            parts.Add((type,kind), mesh);
        }
        var shell = new MeshInstance3D {
            Name = $"Machine_{type}_{kind}", Mesh = mesh,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled
        };
        if ((kind == 1 || kind == 2) && position.X < 0)
            shell.Scale = new Vector3(-1,1,1);
        area.AddChild(shell);
    }

    sealed class Press
    {
        static readonly Vector3 U = Vector3.Up, F = Vector3.Forward, X = Vector3.Right, O = Vector3.Zero;
        static readonly Color
            Bone = new(.57f,.48f,.338f,1), Slate = new(.166f,.206f,.188f,1),
            Red = new(.42f,.079f,.024f,1), Ochre = new(.714f,.327f,.04f,1),
            Steel = new(.29f,.26f,.212f,.75f), Brass = new(.39f,.229f,.073f,.75f),
            Iron = new(.069f,.059f,.054f,.5f), Seal = new(.016f,.014f,.013f,.25f),
            Ember = new(1,.037f,.005f,0), Beacon = new(1,.31f,.014f,0);
        readonly List<Vector3> points = new(), normals = new();
        readonly List<Color> colors = new();
        readonly List<Vector2> uv = new(), wear = new();
        List<int> index;
        int lod;
        bool Near => lod == 0;
        bool Far => lod == 2;

        public ArrayMesh Build(int type, int kind, Vector3 size)
        {
            var levels = new int[3][];
            for (lod = 0; lod < 3; lod++)
            {
                index = new();
                if (kind == 0)
                {
                    switch (type)
                    {
                        case 0: case 1: case 2: Hull(type, size); break;
                        case 3: Sentinel(); break;
                        case 4: Hauler(); break;
                        case 5: Carrier(); break;
                        case 6: Walker(); break;
                    }
                }
                else if (type == 6) Head();
                else if (kind == 1) Fan(size, type);
                else if (kind == 2) Strut(size, type);
                else Cell(size, type);
                levels[lod] = index.ToArray();
            }
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = wear.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = levels[0];
            float scale = type == 5 ? 6 : type == 4 ? 2 : 1;
            using var lower = new Godot.Collections.Dictionary {
                [.024f * scale] = levels[1], [.068f * scale] = levels[2]
            };
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, lower);
            return mesh;
        }

        // Revolve an axial section, in metres. Each ring carries its own
        // abrasion value. A partial sweep makes an open armour plate.
        void Turn(Vector3 origin, Vector3 axis, Color tint, int sides, float stretch, float sweep,
            params (float at, float radius, float scuff)[] profile)
        {
            var dir = axis.Normalized();
            var right = (Math.Abs(dir.X) < .9f ? X : F);
            var back = dir.Cross(right).Normalized();
            right = back.Cross(dir);
            int n = Near ? sides : Math.Max(Far ? 5 : 6, sides / (Far ? 4 : 2));
            int start = points.Count;
            float span = 0;
            foreach (var ring in profile) span = Math.Max(span, ring.radius);
            var uv0 = new Vector2(origin.X + origin.Z * .67f, origin.Y + origin.Z * .31f);
            float v = 0;
            for (int i = 0; i < profile.Length; ++i)
            {
                var (h,r,w) = profile[i];
                var prev = profile[Math.Max(i-1,0)];
                var next = profile[Math.Min(i+1,profile.Length-1)];
                var left = new Vector2(h-prev.at,r-prev.radius);
                var slope = left.Normalized() + new Vector2(next.at-h,next.radius-r).Normalized();
                v += left.Length();
                for (int j = 0; j <= n; j++)
                {
                    float t = (float)j/n, a = Mathf.Pi*.5f + (t-.5f)*sweep;
                    var b = back * Mathf.Sin(a);
                    var x = right * Mathf.Cos(a);
                    points.Add(origin + dir*h + (x+b*stretch)*r);
                    normals.Add(((x+b/stretch)*slope.X-dir*slope.Y).Normalized());
                    colors.Add(tint);
                    uv.Add(uv0 + new Vector2(t*sweep*span,v));
                    wear.Add(new Vector2(w,tint.A == 0 ? r/span : 0));
                    if (j == n || i == 0) continue;
                    int a0 = start + (i-1)*(n+1)+j, a1 = a0+n+1;
                    if (r > 0) { index.Add(a0); index.Add(a1); index.Add(a1+1); }
                    if (prev.radius > 0) { index.Add(a0); index.Add(a1+1); index.Add(a0+1); }
                }
            }
        }

        // Drawn steel tube, plus a rolled edge for larger castings.
        void Tube(Vector3 a, Vector3 b, float radius, Color c, int n = 10, float stretch = 1)
        {
            var dir = b-a;
            float h = dir.Length(), e = Math.Min(radius*.14f,h*.23f);
            if (Near && n >= 12 && c.A > 0)
                Turn(a,dir,c,n,stretch,Mathf.Tau,(0,0,0),(0,.87f*radius,.51f),(e,radius,.94f),
                    (h-e,radius,.12f),(h,.87f*radius,.91f),(h,0,0));
            else Turn(a,dir,c,n,stretch,Mathf.Tau,(0,0,0),(0,radius,.34f),(h,radius,.55f),(h,0,0));
        }

        // A pressed shell has clipped corners, a tapered top and a short chamfer
        // around its rim. The silhouette survives the mid-distance mesh.
        void Stamp(Vector3 c, Vector3 dimensions, Color paint, float taper=.11f,
            float pitch=0, float roll=0, float yaw=0)
        {
            var axis = Basis.FromEuler(new Vector3(pitch,yaw,roll));
            Vector3 d = dimensions * .5f;
            float lip = Math.Min(.29f*d.Y,.124f*Math.Min(d.X,d.Z));
            float clip = .44f*Math.Min(d.X,d.Z);
            bool rim = Near && lip > .004f && paint.A>0;
            int n = Far ? 4 : 8;
            var shift = new Vector2(c.X+c.Z*.53f,c.Y+c.Z*.79f);
            Vector3 P(int i, float y, float scale, float inset)
            {
                float x = d.X*scale-inset, z = d.Z*scale-inset;
                float k = clip*scale;
                if (Far) return new Vector3(i is 0 or 3 ? -x:x,y,i<2 ? -z:z);
                return i switch {
                    0 => new(-x+k,y,-z), 1 => new(x-k,y,-z), 2 => new(x,y,-z+k), 3 => new(x,y,z-k),
                    4 => new(x-k,y,z), 5 => new(-x+k,y,z), 6 => new(-x,y,z-k), _ => new(-x,y,-z+k)
                };
            }
            void V(Vector3 p, Vector3 normal, Vector2 tex, float w)
            {
                points.Add(c+axis*p); normals.Add(axis*normal);
                colors.Add(paint); uv.Add(shift+tex); wear.Add(new Vector2(w,0));
            }
            void Belt(float y0, float s0, float y1, float s1, float inset, bool bevel)
            {
                float u=0;
                for (int i=0;i<n;i++)
                {
                    int j=(i+1)%n;
                    var a=P(i,y0,s0,0); var b=P(j,y0,s0,0);
                    var e=P(j,y1,s1,inset); var f=P(i,y1,s1,inset);
                    var norm=(f-a).Cross(b-a).Normalized();
                    float next=u+a.DistanceTo(b);
                    int t=points.Count;
                    V(a,norm,new(u,y0),bevel ? .83f:.23f);
                    V(b,norm,new(next,y0),bevel ? .83f:.23f);
                    V(e,norm,new(next,y1),bevel ? .97f:.54f);
                    V(f,norm,new(u,y1),bevel ? .97f:.54f);
                    index.Add(t);index.Add(t+1);index.Add(t+2);
                    index.Add(t);index.Add(t+2);index.Add(t+3);
                    u=next;
                }
            }
            Belt(-d.Y,1,d.Y-(rim?lip:0),1-taper,0,false);
            if (rim) Belt(d.Y-lip,1-taper,d.Y,1-taper,lip,true);
            for (int side=-1;side<=1;side+=2)
            {
                int t=points.Count;
                for (int i=0;i<n;i++)
                {
                    var p=P(side>0 ? i:n-i-1,d.Y*side,side>0 ? 1-taper:1,side>0 && rim ? lip:0);
                    V(p,U*side,new(p.X,p.Z),.15f);
                    if (i>1) { index.Add(t);index.Add(t+i-1);index.Add(t+i); }
                }
            }
        }

        // Offset optical rail tucked under a steel brow. Short amber telltales
        // belong to the service side. The darkness behind the slot is solid.
        void ScanBar(Vector3 p, float width, Color trim, int side=1, bool weak=false)
        {
            var x=X*(width*side); var up=U*width; var front=F*width;
            Stamp(p,new(width,.293f*width,.214f*width),Seal,.04f);
            Stamp(p+front*.113f-x*.089f,new(.574f*width,(Far ? .118f:.066f)*width,.028f*width),
                weak ? Beacon:Ember,0);
            if (Far) return;
            Stamp(p+up*.151f+front*.037f,new(1.119f*width,.077f*width,.343f*width),trim,.09f,-.14f);
            Stamp(p+front*.113f+x*.303f,new(.058f*width,.058f*width,.03f*width),Beacon,0);
            if (!Near) return;
            for (int j=0;j<3;j++)
            {
                var t=p+front*.13f+x*(.226f+j*.096f);
                Tube(t-up*.119f,t+up*.124f+x*.021f,width*.012f,Steel,5);
            }
            Stamp(p-up*.14f+front*.079f,new(.86f*width,.043f*width,.138f*width),Iron,0);
        }

        // A recessed optical stack with a black gasket, metal lip and hot pupil.
        void Lens(Vector3 p, Vector3 axis, float r, bool alert = false)
        {
            var d = axis.Normalized()*r;
            if (!Far)
            {
                Tube(p-d*.4f,p+d*.44f,r*1.19f,Iron,16);
                Turn(p,axis,Brass,16,1,Mathf.Tau,(r*.3f,r,.07f),(r*.54f,r,.68f),
                    (r*.57f,r*.93f,.92f),(r*.57f,r*.71f,.31f),(r*.44f,r*.68f,0));
                if (Near) Tube(p+d*.417f,p+d*.462f,r*.7f,Seal,14);
            }
            if (Near && !alert)
                Turn(p,axis,Steel,20,1,Mathf.Tau,(r*.483f,r*.66f,.17f),(r*.61f,r*.65f,.95f),
                    (r*.61f,r*.593f,.78f),(r*.49f,r*.58f,.14f));
            Tube(p+d*.39f,p+d*.584f,r*(Far ? .88f : .59f),alert ? Beacon : Ember,alert ? 10 : 18);
        }

        void Joint(Vector3 p, Vector3 outwards, float r, Color cap)
        {
            var d = outwards * r;
            Tube(p-d*.73f,p+d*.81f,r,Iron,12);
            if (Far) return;
            Tube(p+d*.76f,p+d*.99f,r*.84f,cap,12);
            if (Near)
            {
                Tube(p+d*.99f,p+d*1.03f,r*.52f,Seal,10);
                Tube(p+d*1.03f,p+d*1.16f,r*.28f,Steel,6);
            }
        }

        void Head()
        {
            // Head pivot remains centred in the original sensor collider.
            var p=F*.015f-U*.028f;
            Stamp(p,new(.324f,.252f,.332f),Iron,.16f,-.18f);
            Stamp(p+U*.098f,new(.388f,.132f,.415f),Bone,.29f,-.24f);
            ScanBar(p+F*.159f,.318f,Steel,-1,true);
            if (Far) return;
            Stamp(p-U*.098f+F*.086f,new(.217f,.086f,.134f),Slate,.19f,.19f);
            Joint(p-X*.14f-U*.018f,-X,.070f,Brass);
            Stamp(p+X*.155f+F*.023f,new(.068f,.162f,.248f),Red,.12f,-.21f);
            Tube(p-X*.143f-F*.097f,p-X*.162f-F*.173f+U*.248f,.009f,Iron,6);
            if (!Near) return;
            for (int i=-2;i<=2;i++)
            {
                var a=p+X*(i*.034f)-F*.102f+U*.172f;
                Tube(a,a+F*.112f-U*.027f,.008f,Seal,5);
            }
            Tube(p+X*.15f-F*.032f,p+X*.21f-F*.092f-U*.106f,.016f,Steel,6);
            Tube(p+X*.21f-F*.092f-U*.106f,p+X*.097f-F*.148f-U*.20f,.016f,Seal,6);
        }

        void Walker()
        {
            // Dimensions relative to the existing torso part (95 cm above grade).
            Tube(O-U*.244f,U*.698f,.119f,Iron,10);
            Stamp(-U*.167f,new(.466f,.18f,.316f),Slate,.12f);
            Stamp(U*.329f,new(.556f,.417f,.436f),Iron,-.15f,.13f);
            Stamp(U*.418f+F*.038f,new(.69f,.248f,.467f),Bone,.175f,-.17f);
            Stamp(U*.339f+F*.23f-X*.132f,new(.274f,.275f,.137f),Slate,.09f,.21f,-.14f);
            Stamp(U*.364f+F*.236f+X*.164f,new(.227f,.20f,.101f),Bone,.15f,.22f,.11f);
            if (!Far)
            {
                Tube(U*.528f,U*.622f,.223f,Iron,16,.93f);
                Stamp(U*.366f+F*.299f-X*.161f,new(.16f,.045f,.037f),Red,0);
                Stamp(U*.314f+F*.277f+X*.131f,new(.162f,.063f,.057f),Seal,.1f,.22f);
                Tube(X*.273f+U*.219f-F*.13f,X*.273f+U*.70f-F*.14f,.06f,Steel,8);
                Tube(U*.117f,U*.158f,.254f,Steel,16,.844f);
                Tube(U*.014f,U*.079f,.179f,Seal,14);
                for(int j=0;j<3;j++) {
                    var a=X*(j*.041f+.09f)+F*.309f+U*.317f;
                    Tube(a-U*.023f,a+U*.023f,.007f,Brass,5);
                }
                // Fine ribs follow the taper of the chest instead of sitting on a flat decal.
                if (Near)
                {
                    for (int i=0;i<6;i++)
                    {
                        float y = .156f + i*.019f;
                        float r = .293f + i*.0055f;
                        Turn(O,U,Iron,12,.84f,1.71f,(y,r,.18f),(y+.01f,r+.0026f,.13f));
                    }
                    for (int i=0;i<3;i++)
                        Tube(U*(.624f+i*.024f),U*(.637f+i*.024f),.146f,Steel,9);
                }
                // Exposed heat exchanger on the back.
                for (int j=0;j<(Near ? 5 : 2);++j)
                {
                    float y = .192f+j*(Near ? .049f : .15f);
                    Tube(new(-.151f,y,.227f),new(.151f,y,.227f),.029f,Iron,6);
                }
            }
            foreach (int s in new[]{-1,1})
            {
                var x = X*s;
                var hip = x*.127f-U*.184f;
                var knee = x*.217f-U*.503f+F*(.111f+s*.087f);
                var ankle = x*.251f-U*.813f-F*(.07f-s*.146f);
                var shoulder = x*.367f+U*.418f;
                var elbow = x*.455f+U*(.059f+s*.022f)-F*.055f;
                var wrist = x*.368f-U*(.107f-s*.105f)+F*(.241f+s*.107f);
                Tube(hip,knee,.088f,Iron,10);
                Tube(knee,ankle,.079f,Slate,10);
                Stamp(ankle-U*.078f+F*.063f,new(.229f,.118f,.414f),Iron,.17f,0,0,-s*.11f);
                Tube(shoulder,elbow,.082f,Iron,10);
                Tube(elbow,wrist,.106f,s<0 ? Red : Slate,12);
                Tube(wrist,wrist+(wrist-elbow).Normalized()*.141f,.068f,Iron,8);
                Joint(shoulder,x,.139f,Slate);
                var guard=shoulder+U*(s<0 ? .103f:.065f);
                Stamp(guard,s<0 ? new(.284f,.181f,.388f):new(.219f,.144f,.31f),s<0 ? Red:Steel,.17f,-.053f,-s*.29f);
                if (Far) continue;
                Joint(knee,x,.118f,Steel);
                Joint(elbow,x,.095f,Brass);
                Stamp(hip.Lerp(knee,.51f),new(.196f,.187f,.199f),Slate,-.14f,-.145f,s*.22f);
                Stamp(knee.Lerp(ankle,.53f)+F*.06f,new(.163f,.213f,.146f),s>0 ? Bone:Slate,-.13f,-.46f,s*.09f);
                Stamp(ankle-U*.024f+F*.153f,new(.206f,.091f,.173f),Steel,.19f,-.2f);
                Joint(ankle,x,.077f,Steel);
                Tube(elbow.Lerp(wrist,.76f),wrist,.112f,Steel,10);
                Tube(shoulder.Lerp(elbow,.17f),shoulder.Lerp(elbow,.48f),.116f,Slate,10);
                Tube(shoulder+x*.093f,elbow+x*.059f,.028f,Steel,6);
                Stamp(elbow.Lerp(wrist,.47f)+x*.071f,new(.112f,.152f,.241f),Slate,.15f,-.32f);
                Tube(hip+x*.064f-F*.064f,knee+x*.059f-F*.088f,.031f,Steel,7);
                if (!Near) continue;
                Tube(knee-F*.074f,ankle-F*.052f,.027f,Steel,6);
                Tube(hip+F*.081f,knee+F*.068f,.019f,Brass,6);
                Tube(elbow-x*.054f-U*.057f,wrist-x*.074f-U*.046f,.023f,Steel,7);
                var line = x*.193f-F*.118f;
                Tube(line+U*.23f,line-U*.02f,.032f,Seal,7);
                Tube(line-U*.001f,x*.091f-U*.116f,.032f,Seal,7);
                Tube(x*.123f+U*.548f-F*.02f,x*.151f+U*.699f-F*.022f,.021f,Brass,7);
                var cuff = wrist+(wrist-elbow).Normalized()*.116f;
                for (int j=-1;j<=1;j++)
                {
                    var tip = cuff+x*(.036f*j);
                    Tube(tip,tip+F*.052f-U*.075f,.018f,Steel,6);
                    Tube(tip+F*.052f-U*.075f,tip+F*.008f-U*.104f,.017f,Iron,6);
                }
            }
        }

        void Hull(int type, Vector3 size)
        {
            float r=size.X*.5f,h=size.Y*.5f,d=size.Z*.5f;
            bool runner=type==2;
            var color=type==0 ? Slate : type==1 ? Bone : Red;
            // Narrow central spine, independent quarter panels and split cowling.
            Stamp(-U*h*.16f,new(r*1.55f,h*1.16f,d*1.83f),Iron,.13f);
            Stamp(-U*h*.74f+F*d*.055f,new(r*1.23f,h*.46f,d*1.21f),Slate,-.18f,.072f);
            Stamp(U*h*.48f-F*d*.07f,new(r*1.73f,h*.67f,d*1.47f),color,.26f,runner ? -.162f:-.072f);
            float slot=type==0 ? .89f:type==1 ? .66f:1.13f;
            ScanBar(F*d*.91f-U*h*.168f+X*r*(type==1 ? .157f:-.113f),slot*r,color,type==1 ? -1:1);
            foreach(int s in new[]{-1,1})
            {
                var x=X*s;
                var cheek=x*r*.693f;
                var shoulder=cheek-U*h*.17f-F*d*(type==0 ? .25f:0);
                Tube(shoulder-x*r*.24f,shoulder+x*r*.411f,h*.42f,Steel,8);
                var cap=cheek+U*h*(s<0 ? .463f:.284f);
                Stamp(cap+F*d*(runner ? .32f:.04f),new(r*.562f,h*.72f,d*(runner ? 1.33f:1.21f)),
                    s<0 ? color:Slate,.24f,runner ? -.19f:-.104f,-s*.284f,-s*.106f);
                if (runner)
                {
                    var rail=cheek+F*d*.48f;
                    Stamp(rail-U*h*.182f,new(.384f*r,.643f*h,.81f*d),Iron,.22f,.14f,-s*.21f,-s*.241f);
                    Tube(rail+U*h*.37f,rail+F*d*.432f-U*h*.58f,r*.074f,Steel,6);
                }
                if (Far) continue;
                var hinge=shoulder+x*r*.209f;
                Joint(hinge,x,h*.48f,Iron);
                var edge=cap+F*d*(runner ? .56f:.29f);
                Stamp(edge+U*h*.219f,new(.312f*r,.265f*h,.622f*d),s<0 ? Steel:color,.08f,-.191f,-s*.19f);
                Tube(cheek-x*r*.156f-F*d*.82f,cheek+x*r*.272f-F*d*.228f-U*h*.28f,r*.053f,Steel,7);
                if (!Near) continue;
                var railBase=cheek+x*r*.131f+U*h*.187f;
                Tube(railBase-F*d*.61f,railBase+F*d*.121f,r*.034f,Seal,6);
                for (int j=0;j<4;j++)
                {
                    var vent=cheek-x*r*.221f+U*h*.196f-F*d*(.471f+.083f*j);
                    Tube(vent+x*r*.192f,vent-x*r*.137f,r*.029f,Iron,6);
                }
            }
            if (Far) return;
            // Asymmetric service ridge and protected cooler.
            Stamp(-F*d*.31f+U*h*.793f+X*r*.23f,new(r*.434f,h*.313f,d*.742f),Iron,.122f,-.081f);
            var rack=U*h*.834f-X*r*.189f-F*d*.28f;
            int ribs=Near?6:3;
            for (int j=0;j<ribs;j++)
                Stamp(rack+F*d*(j*.59f/ribs-.184f),new(r*.526f,h*.174f,d*.069f),Steel,.103f,-.227f);
        }

        void Fan(Vector3 size, int type)
        {
            float r = size.X*.49f, d = size.Z*.5f;
            Tube(-F*d,F*d,r*.87f,Iron,12);
            Stamp(U*r*.767f-F*d*.139f,new(1.416f*r,.582f*r,1.533f*d),Slate,.186f,-.149f);
            Stamp(-U*r*.652f-F*d*.337f,new(1.271f*r,.66f*r,1.147f*d),Iron,.23f,.19f);
            Tube(-F*d*.59f,F*d*.66f,r,type==0 ? Ochre : Red,16);
            Lens(-F*d,-F,r*.493f,true);
            if (Far) return;
            Tube(F*d*.69f,F*d*.92f,r*.966f,Steel,16);
            Tube(F*d*.92f,F*d*1.02f,r*.766f,Seal,16);
            Tube(F*d,F*d*1.08f,r*.353f,Brass,8);
            if (Near)
                for (int i=0;i<9;i++)
                {
                    float a = i*Mathf.Tau/9;
                    var p = (X*Mathf.Cos(a)+U*Mathf.Sin(a))*r;
                    Tube(F*d*1.025f+p*.29f,F*d*1.025f+p*.81f,.059f*r,Steel,5);
                }
        }

        void Cell(Vector3 size, int type)
        {
            float r = size.X*.48f, h = size.Y*.5f;
            float k = size.Z/size.X;
            Tube(-U*h,U*h,r*.87f,Iron,12,k);
            Tube(-U*h*.67f,U*h*.68f,r,Ochre,14,k);
            Lens(-U*h,-U,r*.6f,true);
            if (Far) return;
            for (int j=0;j<6;j++)
            {
                var off = new Vector3(Mathf.Cos(Mathf.Tau*j/6),0,Mathf.Sin(Mathf.Tau*j/6)*k)*r;
                Tube(off-U*h*.67f,off+U*h*.68f,r*.069f,Steel,6);
            }
            Lens(-F*r*k,-F,r*.28f,true);
            Tube(U*h*.63f,U*h*.82f,r*1.04f,Steel,14,k);
            Tube(-U*h*.84f,-U*h*.65f,r*1.04f,Steel,14,k);
            if (type == 5) Tube(-U*h*.17f,U*h*.17f,r*1.04f,Beacon,16);
        }

        void Strut(Vector3 size, int type)
        {
            float h=size.Y*.5f, r=size.X*.5f, d=size.Z*.5f;
            var hip=U*h*.911f-X*r*.43f-F*d*.371f;
            var knee=U*h*.079f+F*d*.38f;
            var ankle=-U*(h-r*.461f)-F*d*.218f;
            var accent=type==5 ? Slate:Ochre;
            // Retain the separate knee collider and signal; the linkages sit
            // behind it so the silhouette stays readable when a limb detaches.
            Tube(hip,knee,r*.571f,Iron,8);
            Tube(knee,ankle,r*.42f,Steel,8);
            Joint(knee,X,r*.961f,accent);
            Stamp(-U*(h-r*.205f),new(r*1.81f,r*.41f,d*2.07f),Iron,.18f);
            Stamp(knee+F*r*.598f,new(1.24f*r,1.16f*r,.688f*r),Slate,.14f,-.15f);
            Stamp(knee+F*r*.968f,new(.842f*r,.228f*r,.142f*r),Beacon,.06f);
            if (Far) return;
            Joint(ankle,X,r*.55f,Steel);
            Joint(hip,X,r*.676f,Iron);
            Stamp(hip.Lerp(knee,.38f),new(1.57f*r,.49f*h,1.24f*r),type==2 ? Red:Bone,.18f,-.23f,.18f);
            Stamp(ankle+F*d*.504f,new(1.51f*r,.41f*r,1.019f*d),Slate,.23f,-.241f);
            var plate=knee.Lerp(ankle,.612f)+F*r*.212f;
            Stamp(plate+X*r*.246f,new(r*.942f,h*.497f,r*.828f),Slate,-.081f,-.24f);
            var rear=knee-F*r*.76f;
            Tube(rear,ankle-F*r*.45f,.19f*r,Steel,7);
            Tube(rear,rear.Lerp(ankle-F*r*.45f,.51f),.301f*r,Iron,7);
            Tube(knee-X*r*.68f,ankle-X*r*.411f,.143f*r,Steel,6);
            Tube(hip+X*r*.753f,knee+X*r*.582f,.176f*r,Iron,7);
            if (!Near) return;
            for (int j=0;j<3;j++)
                Stamp(ankle+F*d*(.371f+j*.171f)+U*r*(.237f-j*.052f),new(r*1.084f,r*.126f,d*.072f),Steel,.14f);
            var hose=hip+X*r*.56f-F*r*.38f;
            Tube(hose,rear+X*r*.364f,r*.107f,Seal,6);
            Tube(rear+X*r*.364f,knee+X*r*.728f,r*.107f,Seal,6);
        }

        void Sentinel()
        {
            Stamp(-U*.738f,new(1.52f,.324f,1.47f),Iron,.128f);
            Tube(-U*.62f,U*.24f,.442f,Slate,12);
            Stamp(U*.25f,new(1.373f,.57f,1.36f),Iron,.11f);
            Stamp(U*.572f-F*.074f,new(1.56f,.472f,1.345f),Bone,.25f,-.137f);
            ScanBar(U*.25f+F*.69f-X*.108f,.842f,Slate);
            Stamp(X*.588f+U*.38f,new(.362f,.703f,1.006f),Slate,.14f,-.16f,-.116f);
            if (Far) return;
            Tube(-U*.556f,-U*.38f,.543f,Steel,12);
            Tube(-U*.07f,U*.037f,.54f,Brass,14);
            Stamp(U*.32f-F*.646f,new(.63f,.47f,.589f),Iron,.12f);
            Joint(-X*.63f+U*.341f,-X,.198f,Brass);
            for (int i=0;i<6;i++)
            {
                var v=X*Mathf.Cos(i*Mathf.Tau/6)+F*Mathf.Sin(i*Mathf.Tau/6);
                Tube(-U*.666f+v*.684f,U*.121f+v*.455f,.071f,Steel,6);
            }
            if (!Near) return;
            for (int i=0;i<5;i++)
                Stamp(X*.634f+F*.526f+U*(.164f+i*.094f),new(.207f,.058f,.119f),Iron,.04f,.176f);
        }

        void Hauler()
        {
            // Suspended cab above a recessed radiator. The side skirts, side
            // service gantry and support booms are part of the torsion frame.
            Stamp(-U*.433f,new(2.95f,1.94f,2.956f),Iron,-.05f);
            Stamp(-U*1.115f,new(2.81f,.67f,2.83f),Slate,-.092f,.04f);
            Stamp(U*.704f-F*.052f,new(2.618f,.998f,2.486f),Slate,.11f);
            Stamp(U*1.13f-F*.069f,new(2.791f,.649f,2.608f),Bone,.198f,-.143f,-.061f);
            ScanBar(U*.691f+F*1.238f-X*.407f,1.273f,Steel,-1);
            Stamp(X*.749f+U*.923f+F*1.166f,new(.693f,.961f,.551f),Red,.14f,-.219f);
            Stamp(-U*.188f+F*1.481f,new(1.455f,1.082f,.211f),Seal,.047f);
            int slats=Far ? 3:Near ? 9:6;
            for (int j=0;j<slats;j++)
                Stamp(F*1.597f+U*(-.59f+j*.855f/slats),new(1.43f,.345f/slats,.129f),Slate,0,.37f);
            foreach(int s in new[]{-1,1})
            {
                var x=X*s;
                Joint(x*1.257f-U*.756f,x,.543f,Iron);
                var skirt=x*1.257f-U*.17f+F*1.085f;
                Stamp(skirt,new(.733f,1.45f,.934f),s<0 ? Bone:Slate,.107f,.137f,s*.054f,-s*.377f);
                Stamp(x*1.322f+U*.48f-F*.24f,new(.664f,1.16f,1.88f),Slate,.173f,-.223f,-s*.11f);
                if (Far) continue;
                Stamp(skirt+F*.382f+U*.393f,new(.532f,.446f,.226f),Steel,.132f,-.11f,0,-s*.363f);
                var a=x*1.468f-U*.664f-F*.863f;
                Tube(a,a+U*1.758f-F*.219f,.155f,Steel,8);
                Tube(a,a+U*.93f-F*.125f,.246f,Iron,10);
                Joint(x*1.44f+U*.486f+F*.394f,x,.29f,Steel);
                Tube(x*.817f+F*1.599f-U*.831f,x*.817f+F*1.498f+U*.388f,.081f,Steel,8);
                if (!Near) continue;
                for (int j=0;j<3;j++)
                {
                    var hose=x*(1.042f+.119f*j)+F*1.597f-U*.10f;
                    Tube(hose,hose+U*.59f-F*.12f,.039f,Seal,6);
                    Tube(hose,hose-U*.603f-F*.123f,.039f,Iron,6);
                }
                for (int i=0;i<5;i++)
                    Stamp(x*1.586f+U*.505f-F*(i*.17f),new(.138f,.613f,.092f),Steel,.12f,-.209f);
            }
        }

        void Carrier()
        {
            Tube(-U*3.5f,U*1.6f,6.56f,Iron,32);
            Turn(O,U,Bone,36,1,Mathf.Tau,(.57f,6.43f,.3f),(.72f,7.12f,.9f),
                (1.77f,6.91f,.12f),(3.41f,4.54f,.27f),(3.61f,0,0));
            Stamp(U*4.113f,new(7.772f,1.736f,7.613f),Slate,.22f);
            for (int i=0;i<10;i++)
            {
                float angle=i*Mathf.Tau/10;
                var normal=F.Rotated(U,angle);
                Stamp(normal*5.741f+U*1.739f,new(3.19f,1.079f,2.347f),i%3==0 ? Slate:Bone,.189f,-.447f,0,angle);
                if (!Far) Stamp(normal*6.52f-U*.936f,new(2.08f,2.368f,.71f),Iron,.071f,.09f,0,angle);
            }
            for (int i=0;i<4;i++)
            {
                float a = (i+.5f)*Mathf.Pi*.5f;
                var d = X*Mathf.Cos(a)+F*Mathf.Sin(a);
                Tube(d*5.14f,d*10.679f-U*2.48f,1.432f,Steel,16);
                Joint(d*10.6f-U*2.558f,d,1.464f,Red);
            }
            if (Far) return;
            Tube(-U*2.961f,-U*2.468f,6.83f,Brass,28);
            for (int j=0;j<20;j++)
            {
                var d = X*Mathf.Cos(j*Mathf.Tau/20)+F*Mathf.Sin(j*Mathf.Tau/20);
                Tube(d*6.408f-U*2.43f,d*6.67f+U*.68f,.467f,Slate,8);
                if (j%2==1) {
                    var side=U.Cross(d);
                    var led=d*6.889f-U*.514f;
                    Tube(led-side*.318f,led+side*.318f,.083f,Ember,6);
                }
            }
        }
    }
}

