using Godot;

internal sealed partial class EquipmentMesh
{
    // Front-facing group on the shoulder. Longer units also carry side armour.
    void Shoulder(Wpn kind)
    {
        switch(kind)
        {
            case Wpn.Missile8:
            case Wpn.SplitMissile:
            case Wpn.PlasmaMissile:
            case Wpn.VMissile:
                bool tall=kind==Wpn.VMissile, split=kind==Wpn.SplitMissile, ion=kind==Wpn.PlasmaMissile;
                Color foil=tall?Blue:split?Clay:ion?Violet:Ember;
                float h=tall?278:ion?210:235;
                Block(Dark,0,0,-12,169,h,174,0,27);
                Block(White,0,0,-63,198,h+6,94,0,22);
                Block(foil,0,0,10,202,h-21,97,0,22);
                Block(Ink,0,0,66,175,h-22,37,0,17);
                if(ion)
                {
                    Jewel(0,0,87,78,Lilac);
                    foreach(int sign in new[]{1,-1}) Block(Mint,0,sign*83,87,81,7,8);
                }
                else
                {
                    int rows=tall?3:split?2:4;
                    int step=tall?78:split?97:49;
                    for(int i=0;i<rows;i++)
                    foreach(int s in new[]{-1,1})
                    {
                        float x=s*(split?48:37),y=(i-(rows-1)*.5f)*step;
                        Disc(Metal,x,y,86,step*.44f,9,10);
                        Disc(Ink,x,y,92,step*.36f,8,12);
                        Disc(tall?Arc:Fire,x,y,97,step*.22f,7,10);
                    }
                }
                for(int s=-1;s<=1;s+=2)
                {
                    Face();
                    if(split) Block(Clay,s*92,0,18,32,212,184,-s*12);
                    if(tall) Plate(Blue,0,85,new(s*59,94),new(s*125,208),new(s*95,32));
                    Face(new(99*s,0,0),90*s);
                    for(int i=-2;i<=2;i++) Block(i==2?Gold:Dark,0,i*25,4,83,15,15,10);
                }
                break;
            case Wpn.Drone:
                Block(Dark,0,-55,-59,112,78,62);
                foreach(int s in new[]{-1,1})
                {
                    Face(new(0,30+s*73,0),s*22,0,12*s);
                    Rim(White,0,0,0,81,23,64);
                    Rim(Sea,0,0,31,81,9,13);
                    Rim(Mint,0,0,36,69,5,8);
                    Block(Metal,0,0,0,142,14,28,39);
                    Jewel(0,0,9,40,Mint);
                    Plate(White,-6,30,new(50*s,37),new(134*s,102),new(91*s,-16),new(50*s,-29));
                }
                break;
            case Wpn.Cannon:
            case Wpn.LaserCannon:
            case Wpn.GCannon:
                bool beam=kind==Wpn.LaserCannon, drum=kind==Wpn.GCannon;
                int length=beam?572:drum?276:484;
                Block(White,0,0,-13,151,151,212,0,36);
                Block(Ink,0,0,length/2,102,99,length+54);
                for(int s=-1;s<=1;s+=2)
                {
                    Face(new(0,0,0),90*s);
                    if(beam)
                    {
                        foreach(int sign in new[]{-1,1})
                            Plate(sign>0?White:Blue,53,27,new(-s*54,7*sign),new(-s*130,85*sign),
                                new(-s*length,37*sign),new(-s*(length-47),12*sign));
                        Block(Arc,-s*322,0,57,504,10,14);
                    }
                    else if(drum)
                    {
                        Disc(Clay,-s*124,0,53,112,96,12,15);
                        Jewel(-s*124,0,107,82,Fire);
                    }
                    else
                    {
                        Block(Metal,-s*266,0,55,356,47,12);
                        for(int i=0;i<4;i++) Block(Ember,-s*(118+i*27),0,53,18,102,27,-s*16);
                        Block(Gold,-s*389,0,63,111,11,6);
                    }
                    Jewel(0,0,76,55,beam?Arc:Fire);
                }
                Face();
                Block(beam?Blue:Dark,0,0,length,132,124,67,0,25);
                Jewel(0,0,length+34,54,beam?Arc:Fire);
                break;
            default: throw new System.ArgumentOutOfRangeException(nameof(kind));
        }
    }

    void Emblem(int id)
    {
        Color energy=id==38?Arc:id==39?Mint:Rose;
        int n=id==38?3:id==39?6:4;
        Disc(Dark,0,0,0,64,27,n==3?9:n,90);
        Disc(Metal,0,0,12,54,12,12);
        for(int i=0;i<n;i++)
        {
            Face(default,0,0,i*360f/n);
            Rim(id==40?Clay:White,0,0,21,62,18,11,9,360f/n-18);
            Rim(energy,0,0,27,55,5,4,14,360f/n-28);
            if(id==40) Block(Gold,0,57,25,14,34,12);
        }
        Face();
        if(id==39) Jewel(0,0,23,34,energy);
        else
        {
            Disc(Ink,0,0,20,36,14);
            Disc(energy,0,0,28,26,7,n,90);
            Disc(Gold,0,0,33,12,5,n,90);
        }
    }

    void Sensor(int id)
    {
        Block(Dark,0,0,0,49,68,71,-8);
        Jewel(0,5,36,24,id==33?Fire:Mint);
        if(id==23)
        {
            Block(Metal,7,95,0,14,164,24,-5);
            Block(Gold,14,148,0,24,47,32,-5);
            Block(Mint,17,184,0,13,26,18,-5);
        }
        else if(id==33)
        {
            Plate(Clay,0,33,new(-17,15),new(8,130),new(53,173),new(28,38),new(4,6));
            Block(Fire,17,90,18,6,92,7,-18);
            Block(White,38,61,-8,20,121,26,-31);
        }
        else
        {
            Block(White,0,75,0,17,133,26);
            Disc(Dark,0,126,0,61,24,12);
            Jewel(0,126,16,50,Arc);
            Block(Blue,0,195,0,12,50,20);
            Block(Arc,0,222,0,9,13,14);
        }
    }

    void Power(int id)
    {
        int width=id==35?235:184;
        Color light=id==35?Fire:id==36?Lime:id==37?Lilac:Mint;
        Block(Dark,0,0,0,width,101,132,0,21);
        Block(Metal,0,0,65,width+5,90,22);
        Block(Ink,0,0,79,width-16,71,16);
        if(id==37)
        {
            for(int i=-1;i<=1;i++) Jewel(i*51,0,87,i==0?41:24,light);
            Rim(Gold,0,0,94,49,6,9,-154,125);
        }
        else
        {
            int n=id==35?7:id==36?3:5;
            int step=id==36?46:27;
            for(int i=0;i<n;i++)
            {
                int x=(i-n/2)*step;
                Block(id==35?Ember:Metal,x,0,89,step-6,59,11,id==36?-18:0);
                Block(light,x,0,96,step-15,35,6,id==36?-18:0);
            }
        }
        foreach(int s in new[]{-1,1})
        {
            Block(White,width*.5f*s,0,11,21,107,136);
            Block(Gold,s*(width*.5f-9),-37,87,14,19,14);
        }
    }
}
