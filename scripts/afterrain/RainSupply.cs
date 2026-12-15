using Godot;
using System.Collections.Generic;

// Preserve the old silhouette, tier coding and material override on empty.
// One shared surface for all supply cases. Feet, latches and stiffening
// ribs use the same pass as the shell and disappear at the first LOD.
internal static class RainSupply
{
    static ArrayMesh body;

    internal static MeshInstance3D Place(Node parent, Vector3 p, Vector3 size, Color tier)
    {
        body ??= Build();
        var district = parent.GetNode<Node>("AfterRain");
        var key = "supply_" + tier.ToHtml();
        var material = district.HasMeta(key) ? district.GetMeta(key).As<ShaderMaterial>() : null;
        if (material == null)
        {
            material = new ShaderMaterial { Shader = new Shader { Code = Paint } };
            AfterRain.BindSurface(material, "alloy");
            material.SetShaderParameter("tier",tier);
            district.SetMeta(key, material);
            district.Call("bind_weather",material);
        }
        var node = new MeshInstance3D { Mesh = body, MaterialOverride = material,
            Position = p, Scale = size, GIMode = GeometryInstance3D.GIModeEnum.Disabled };
        parent.AddChild(node);
        return node;
    }

    static ArrayMesh Build()
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var coords = new List<Vector2>();
        var faces = new List<int>();
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int part)
        {
            var normal = (d-a).Cross(b-a).Normalized();
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int j=0; j<4; j++) { normals.Add(normal); coords.Add(new Vector2(part,0)); }
            faces.Add(i); faces.Add(i+1); faces.Add(i+2);
            faces.Add(i); faces.Add(i+2); faces.Add(i+3);
        }
        void Band(float lo, float hi, float w, float d, int part, float bevel)
        {
            Vector3[] rim = { new(-w+bevel,lo,-d),new(w-bevel,lo,-d),new(w,lo,-d+bevel),
                new(w,lo,d-bevel),new(w-bevel,lo,d),new(-w+bevel,lo,d),new(-w,lo,d-bevel),new(-w,lo,-d+bevel) };
            var up = Vector3.Up * (hi-lo);
            for(int i=0;i<8;i++)
            {
                var a=rim[i]; var b=rim[(i+1)%8];
                Face(a,b,b+up,a+up,part);
            }
            for (int i=1;i<7;i+=2)
            {
                Face(rim[0]+up,rim[i]+up,rim[i+1]+up,rim[i+2]+up,part);
                Face(rim[0],rim[i+2],rim[i+1],rim[i],part);
            }
        }
        void Rib(Vector3 p, Vector3 x, Vector3 y, Vector3 z, int part)
        {
            var a=p-x-y+z; var b=a+2*x; var c=b+2*y; var d=a+2*y;
            Face(a,b,c,d,part);
            Face(a,a-2*z,b-2*z,b,part); Face(c,c-2*z,d-2*z,d,part);
            Face(b,b-2*z,c-2*z,c,part); Face(d,d-2*z,a-2*z,a,part);
        }
        Band(-.483f,.204f,.47f,.454f,0,.064f);
        Band(.204f,.277f,.469f,.452f,1,.064f);
        Band(.277f,.466f,.49f,.472f,2,.071f);
        using var lods = new Godot.Collections.Dictionary { [.036f] = faces.ToArray() };
        Band(-.499f,-.395f,.49f,.475f,2,.067f);
        foreach (int s in new[]{-1,1})
        {
            var up=Vector3.Up; var right=Vector3.Right*s; var front=Vector3.Forward*s;
            foreach(int k in new[]{-1,1})
            {
                var offset=right*(k*.334f);
                Rib(offset+front*.45f-up*.12f,right*.036f,up*.273f,front*.034f,2);
                Rib(offset+front*.47f+up*.304f,right*.046f,up*.141f,front*.029f,3);
            }
            Rib(right*.335f+up*.466f,right*.052f,-front*.4f,up*.033f,2);
            Rib(front*.456f-up*.109f,right*.19f,up*.085f,front*.022f,3);
            Rib(front*.481f-up*.109f,right*.132f,up*.023f,front*.006f,1);
            Rib(right*.473f-up*.086f,-front*.186f,up*.047f,right*.026f,3);
        }
        // The lid is only a few pixels at the far end of a block.
        // Move the tier stripe to the shader and keep one closed hull.
        var detailed = faces.ToArray();
        faces.Clear();
        var x = Vector3.Right*.48f;
        var y = Vector3.Up*.48f;
        var z = Vector3.Forward*.47f;
        Rib(Vector3.Zero,x,y,z,4);
        Face(-x-y-z,-x+y-z,x+y-z,x-y-z,4);
        lods.Add(.072f, faces.ToArray());
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        data[(int)Mesh.ArrayType.TexUV2] = coords.ToArray();
        data[(int)Mesh.ArrayType.Index] = detailed;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data, null, lods);
        return mesh;
    }

    const string Paint = """
shader_type spatial;
#include "res://scripts/afterrain/exposure.gdshaderinc"
uniform vec4 tier : source_color;
uniform sampler2D alloy_orm : repeat_enable, filter_linear_mipmap;
uniform sampler2D alloy_normal : hint_normal, repeat_enable, filter_linear_mipmap;
varying vec3 local;
varying vec3 axis;
void vertex() { local=VERTEX; axis=NORMAL; }
void fragment() {
    vec2 uv = abs(axis.y)>.71 ? local.xz : vec2(abs(axis.z)>.71?local.x:local.z,-local.y);
    vec3 finish = texture(alloy_orm,uv).rgb;
    vec2 tooth = texture(alloy_normal,uv).rg*2.-1.;
    vec3 tilt = abs(axis.y)>.71 ? vec3(tooth.x,0.,-tooth.y) : (abs(axis.z)>.71 ? vec3(tooth,0.) : vec3(0.,tooth.y,tooth.x));
    NORMAL=normalize(NORMAL+mat3(VIEW_MATRIX)*tilt*.53);
    float token=1.-step(.4,abs(UV2.x-1.));
    vec3 body=mix(vec3(.113,.142,.123),tier.rgb,.13);
    vec3 col = UV2.x>2.5 ? vec3(.044,.039,.035) : (UV2.x>1.5 ? vec3(.254,.225,.167) : body);
    if (UV2.x>3.5) {
        float span=max(.01,fwidth(local.y));
        token=(1.-smoothstep(.024,.053+span,abs(local.y-.24)))*min(1.,.102/span);
        col=mix(body,vec3(.254,.225,.167),step(.277,local.y));
    }
    ALBEDO = mix(col*(.57+.43*finish.b),tier.rgb,token);
    METALLIC = finish.b*.63*(1.-token);
    ROUGHNESS = finish.g;
    vec3 at=(INV_VIEW_MATRIX*vec4(VERTEX,1.)).xyz;
    vec3 coat=weather_layer(at,mat3(INV_VIEW_MATRIX)*NORMAL,.1,TIME);
    weather_finish(coat,at,ALBEDO,ROUGHNESS);
    METALLIC*=1.-coat.y;
    AO = finish.r;
    EMISSION=tier.rgb*(token*2.2+.033);
}
""";
}
