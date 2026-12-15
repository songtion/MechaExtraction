using Godot;
using System;

// Irregular, eroded profiles sampled around a tilted bedding plane. The crown
// and bevel share vertices, so both the silhouette and lighting stay curved.
internal sealed class WeatheredStone
{
    internal readonly Vector3[] Vertices, Normals;
    internal readonly int[] Indices;
    internal readonly float[] Light;

    internal WeatheredStone(int seed, Vector3 center, float radius, float height, int segments)
    {
        var rng = new Random(seed);
        float R(float lo,float hi) => lo+rng.NextSingle()*(hi-lo);
        var basis = new Basis(Vector3.Up,R(0,Mathf.Tau));
        float aspect=R(.51f,.92f), tilt=R(-.43f,.41f), skew=R(-.26f,.27f);
        float a=R(0,Mathf.Tau), b=R(0,Mathf.Tau);
        float block=R(.13f,.51f);
        var offset = basis.X*(radius*R(-.24f,.28f));
        ReadOnlySpan<float> widths = [.95f,1,.94f,.73f,.36f];
        ReadOnlySpan<float> levels = [-.16f,.22f,.57f,.81f,.949f];
        int peak=segments*widths.Length;
        Vertices=new Vector3[peak+1];
        Normals=new Vector3[peak+1];
        Light=new float[peak+1];
        Indices=new int[segments*(widths.Length*2-1)*3];
        Vertices[peak]=center+offset+Vector3.Up*height;
        Light[peak]=1;
        for(int j=0;j<segments;j++)
        {
            float angle=Mathf.Tau*(j+R(-.14f,.14f))/segments;
            float x=Mathf.Cos(angle), z=Mathf.Sin(angle);
            float rough=1+.135f*Mathf.Sin(angle*3+a)+.066f*Mathf.Sin(angle*5+b)+R(-.063f,.067f);
            // Vary squareness without introducing long, flat edges.
            float Shape(float v)=>Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),1-block);
            var d=(basis.X*Shape(x)+basis.Z*Shape(z)*aspect)*radius*rough;
            float fracture=tilt*x+skew*z+.093f*Mathf.Sin(angle*4+b);
            for(int i=0;i<widths.Length;i++)
            {
                int index=i*segments+j;
                float y=levels[i];
                float plane=y+(i>0 ? widths[i]*fracture*.62f+R(-.075f,.061f) : 0);
                Vertices[index]=center+d*(widths[i]*R(.936f,1.07f))+offset*y+Vector3.Up*(height*plane);
                Light[index]=Mathf.Clamp(.32f+.79f*plane,.18f,1.05f);
            }
        }

        int k=0;
        void Triangle(int i,int j,int l)
        {
            var n=(Vertices[l]-Vertices[i]).Cross(Vertices[j]-Vertices[i]).Normalized();
            Normals[i]+=n; Normals[j]+=n; Normals[l]+=n;
            Indices[k++]=i; Indices[k++]=j; Indices[k++]=l;
        }
        for(int i=0;i<peak;i++)
        {
            int next=(i+1)%segments==0 ? i+1-segments : i+1;
            if(i+segments>=peak)
                Triangle(i,next,peak);
            else
            {
                Triangle(i,next,i+segments);
                Triangle(i+segments,next,next+segments);
            }
        }
        for(int i=0;i<Normals.Length;i++) Normals[i]=Normals[i].Normalized();
    }
}
