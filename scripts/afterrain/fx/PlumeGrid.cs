using Godot;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Shared static broad phase for all three GPU pools. The first section of
// the RGBA32F texture is the 4 m XZ grid, followed by solid records and
// packed lists of record offsets. Every integer is exact in float32.
internal sealed class PlumeGrid
{
    const int Side=272, Width=1024;
    const float Cell=4, Margin=1.7f;
    readonly List<int>[] cells=new List<int>[Side*Side];
    readonly List<Vector4> texels=new();
    int boxes, pipes;

    static int Slot(float x) => Mathf.Clamp(Mathf.FloorToInt(x/Cell)+Side/2,0,Side-1);

    void Stamp(Transform3D frame,Vector3 size,bool cylinder=false)
    {
        var half=size*.5f;
        var bounds=(frame*new Aabb(-half,size)).Grow(Margin);
        var p=frame.Origin;
        var q=frame.Basis.GetRotationQuaternion();
        int index=texels.Count;
        texels.Add(new Vector4(p.X,p.Y,p.Z,cylinder ? 1:0));
        texels.Add(new Vector4(half.X,half.Y,half.Z,bounds.Size.Y*.5f));
        texels.Add(new Vector4(q.X,q.Y,q.Z,q.W));
        if(cylinder) pipes++; else boxes++;
        for(int z=Slot(bounds.Position.Z);z<=Slot(bounds.End.Z);z++)
        for(int x=Slot(bounds.Position.X);x<=Slot(bounds.End.X);x++)
            (cells[z*Side+x]??=new()).Add(index);
    }

    void Gantry(Node hall)
    {
        // The walk-blocking collider covers the entire bank including
        // air between the pipes. Use the rendered struts instead.
        foreach (MultiMeshInstance3D part in hall.FindChildren("*","MultiMeshInstance3D",true,false))
        {
            var multi=part.Multimesh;
            if (multi?.Mesh is not (BoxMesh or CylinderMesh)) continue;
            bool pipe=multi.Mesh is CylinderMesh;
            for(int i=0;i<multi.InstanceCount;i++)
            {
                var pose=part.GlobalTransform*multi.GetInstanceTransform(i);
                var size=pose.Basis.Scale.Abs();
                if (size.Y<.21f || size.X<.097f) continue;
                Stamp(pose.Orthonormalized(),size,pipe);
            }
        }
    }

    public static ImageTexture Bake(Node raid)
    {
        var grid=new PlumeGrid();
        grid.texels.AddRange(new Vector4[Side*Side]);
        var hall=raid.GetNodeOrNull<Node>("Foundry");
        foreach(CollisionShape3D shape in raid.FindChildren("*","CollisionShape3D",true,false))
        {
            if(shape.Disabled || shape.Shape is not BoxShape3D box ||
                shape.GetParent() is not StaticBody3D body || (body.CollisionLayer&1)==0) continue;
            if(hall!=null && body.GetParent()==hall) continue;
            var pose=shape.GlobalTransform;
            if (body.HasMeta("load_bearing")) body.SetMeta("plume_offset",grid.texels.Count);
            if (shape.HasMeta("map_member")) shape.SetMeta("plume_offset",grid.texels.Count);
            grid.Stamp(pose.Orthonormalized(),box.Size*pose.Basis.Scale.Abs());
        }
        if(hall!=null) grid.Gantry(hall);
        return grid.Upload();
    }

    ImageTexture Upload()
    {
        for (int i=0;i<cells.Length;i++)
        {
            var records=cells[i];
            if(records==null) continue;
            texels[i]=new Vector4(texels.Count,records.Count,0,0);
            for(int j=0;j<records.Count;j+=4)
            {
                var packed=Vector4.Zero;
                for(int k=0;k<4 && j+k<records.Count;k++) packed[k]=records[j+k];
                texels.Add(packed);
            }
        }
        int height=(texels.Count+Width-1)/Width;
        texels.AddRange(new Vector4[height*Width-texels.Count]);
        var bytes=MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(texels)).ToArray();
        using var image=Image.CreateFromData(Width,height,false,Image.Format.Rgbaf,bytes);
        GD.Print($"PLUME_GRID boxes={boxes} cylinders={pipes} bytes={bytes.Length}");
        return ImageTexture.CreateFromImage(image);
    }
}
