using Godot;

internal sealed partial class EquipmentMesh
{
    // Secondary armour is fitted around Mantle's continuous suit. Right-side
    // geometry is reflected at the joint for the paired limb.
    void Frame(int id,string group)
    {
        switch(group)
        {
            case "Crown":
                Face(new(0,187,-143),180);
                if(id==26)
                {
                    Plate(Dark,6,28,new(-133,-15),new(-84,49),new(84,49),new(133,-15),new(0,-32));
                    Plate(White,22,12,new(-88,41),new(88,41),new(34,-9),new(-34,-9));
                    Block(Clay,0,20,32,55,49,12,0,18);
                    Block(Fire,0,13,40,33,7,6);
                }
                else
                {
                    Block(White,0,0,4,86,31,15);
                    Jewel(0,0,14,id==9?31:19,id==9?Arc:Fire);
                }
                for(int s=-1;s<=1;s+=2)
                {
                    Face(new(150*s,125,0),90*s);
                    Jewel(0,0,9,42,id==26?Fire:Mint);
                    if(id==9)
                    {
                        Block(Blue,51*s,-7,5,112,38,24,7*s);
                        Block(Gold,93*s,9,18,17,48,10);
                        Face(new(131*s,130,-128),180);
                        Jewel(0,0,0,33,Arc);
                    }
                    if(id==26) Block(Clay,0,-52,2,106,37,23,7*s);
                }
                break;
            case "Breastplate":
                Face(new(0,1195,-117),180);
                for(int s=-1;s<=1;s+=2)
                {
                    if(id==10)
                    {
                        Block(Dark,s*112,-11,-6,92,154,53,-s*17);
                        Block(Ember,s*113,22,20,81,76,24,-s*17);
                        for(int i=0;i<3;i++) Block(i==1?Fire:Metal,s*(104-i*6),-29-16*i,24,53,10,10,11*s);
                    }
                    else if(id==27)
                    {
                        Plate(Clay,4,49,new(33*s,-68),new(81*s,66),new(165*s,49),new(146*s,-49),new(80*s,-108));
                        Block(White,s*109,16,32,72,80,18,15*s);
                        Block(Gold,s*103,-32,34,72,11,12,15*s);
                    }
                    else if(id==11)
                    {
                        Plate(Sea,29,27,new(39*s,-43),new(122*s,62),new(102*s,-26));
                        Block(Mint,s*80,-14,46,8,72,8,-s*48);
                    }
                    else Block(Gold,s*82,-48,10,38,12,13,16*s);
                    Block(Metal,s*62,-85,-2,31,14,17);
                }
                break;
            case "Pauldron":
                Face(new(id==12?155:137,-17,0),90);
                if(id==12)
                {
                    Block(Dark,0,0,0,229,163,78,0,39);
                    Block(Clay,0,7,38,214,114,25,0,28);
                    for(int i=0;i<3;i++) Block(White,-60+i*58,6,57,39,81,13,-16);
                    Block(Fire,0,-56,41,99,10,12);
                }
                else if(id==13)
                {
                    Plate(Blue,0,26,new(-166,13),new(-1,48),new(85,11),new(-41,-33));
                    Jewel(0,4,18,42,Arc);
                }
                else if(id==28)
                {
                    for(int i=0;i<3;i++) Block(i==0?Gold:Clay,-39+i*49,-2,8,52,165-i*20,35,-33);
                    Jewel(0,0,32,42,Fire);
                }
                else Jewel(0,0,13,46,Mint);
                Face(new(55,7,-104),180);
                Bars(-18,0,15,4);
                break;
            case "Cuff":
                Face(new(0,-131,-69),180);
                if(id==12) Block(Clay,0,4,0,148,134,42,0,27);
                if(id==28) for(int i=-1;i<=1;i++) Block(Clay,i*33,-36,8,25,152,25,-8);
                Block(Dark,0,0,19,57,107,15);
                Block(id==13?Arc:id==28?Rose:Mint,0,5,29,19,id==13?119:63,10);
                Block(Gold,0,-58,23,68,11,13);
                break;
            case "Wing":
                Face(new(112,0,223));
                Jewel(0,5,14,48,id==17?Fire:id==32?Arc:Mint);
                if(id==17)
                {
                    Plate(Clay,-58,84,new(23,37),new(45,289),new(162,467),new(116,96));
                    Block(Fire,87,207,-10,10,212,8,-12);
                    for(int i=0;i<3;i++) Block(White,67,89+38*i,-9,77,23,16,12);
                }
                else if(id==31)
                {
                    Rim(Sea,18,151,-10,121,21,41,-145,294);
                    Rim(Mint,18,151,12,114,6,8,-140,280);
                    for(int i=0;i<3;i++) Block(White,42+i*29,238-37*i,0,14,123,22,-24);
                }
                else if(id==32)
                {
                    for(int i=0;i<3;i++)
                    {
                        Block(i==0?White:Blue,79+i*48,195-i*40,-52,34,354-34*i,66,-17);
                        Block(Arc,77+i*48,188-i*40,-16,9,222-24*i,11,-17);
                    }
                }
                else Bars(-31,68,16,4);
                break;
            case "Belt":
                Face(new(0,818,163));
                Block(Dark,0,0,0,288,124,73,0,29);
                for(int s=-1;s<=1;s+=2)
                {
                    Block(White,s*89,-9,36,101,141,26,s*12,21);
                    Block(id is 15 or 29?Ember:Sea,s*92,-37,50,75,38,15,s*12);
                    Block(Metal,s*94,21,51,61,13,9,s*12);
                }
                Jewel(0,19,38,35,Mint);
                break;
            case "Shin": Shin(id); Boot(id); break;
            case "Calf": Shin(id); break;
            case "Boot": Boot(id); break;
            case "Treads": Treads(); break;
            case "Rear":
                Face(new(72,0,0),90);
                Block(Dark,-135,-140,0,93,355,106,-37);
                Block(Violet,-158,-159,28,64,253,80,-37);
                Block(Metal,-228,-480,0,88,559,94,7);
                for(int i=0;i<4;i++) Block(Gold,-226,-395-i*44,45,103,13,24,9);
                Block(White,-218,-514,36,76,337,52,7);
                Block(Lilac,-220,-519,65,10,231,9,7);
                Jewel(-256,-271,54,62,Lilac);
                Block(Ink,-172,-756,0,225,83,130);
                Block(Violet,-194,-730,3,183,66,140);
                break;
        }
    }

    void Shin(int id)
    {
        Face(default,90);
        if(id==14)
        {
            Block(Dark,-78,-107,0,122,304,126,-37);
            Block(Sea,-88,-111,44,99,201,59,-37);
            Block(White,-88,-329,0,81,252,98,32);
            Block(Gold,-94,-329,46,32,157,13,32);
            Jewel(-168,-218,65,65,Mint);
        }
        else if(id==29)
        {
            Block(Dark,0,-59,0,166,196,150);
            Block(Gold,0,-83,0,176,26,155);
        }
        else if(id==15 || id==16)
        {
            bool heavy=id==15;
            Block(Ink,0,-208,0,165,392,133);
            Block(White,0,-194,0,heavy?222:171,331,heavy?187:146,-5,37);
            Block(heavy?Clay:Blue,8,-165,77,heavy?205:112,260,59,-7,29);
            for(int i=0;i<4;i++) Block(i==0?Gold:Dark,7,-108-i*38,109,96,17,13,-9);
        }
        else
        {
            Block(id==30?Violet:Dark,22,-181,78,52,224,16,7);
            Block(id==30?Lilac:Mint,21,-173,88,12,139,10,7);
        }
        if(id==14)
        {
            Face(new(0,-116,19),180,-37);
            Block(Sea,0,0,4,96,172,18,0,26);
            Block(Mint,0,0,15,16,109,7);
            Face(new(0,-328,30),180,32);
            Block(Dark,0,0,0,68,149,46);
            Block(Gold,0,5,25,19,88,12);
        }
        if(id==15 || id==16)
        {
            bool heavy=id==15;
            Face(new(0,-196,heavy?-114:-87),180,5);
            Plate(heavy?Clay:Blue,5,27,new(-68,124),new(68,124),new(41,-76),new(0,-131),new(-41,-76));
            Block(Ink,0,41,22,68,112,17,0,16);
            Block(heavy?Fire:Arc,0,47,35,14,61,9);
            for(int j=0;j<3;j++) Block(j==0?Gold:Metal,0,-33-j*18,22,56-j*8,9,11);
        }
        if (id is not (15 or 16)) Jewel(0,-2,81,55,Mint);
        Face(new(0,0,-92),180);
        Block(id==15?Clay:Metal,0,0,0,id==15?187:115,101,43,0,24);
        Block(Gold,0,-7,24,56,10,9);
    }

    // Use a separate surface at the ankle only on articulated previews.
    void Boot(int id)
    {
        Face(default,90);
        if (id==14)
        {
            for(int i=-1;i<=1;i++) Block(i==0?White:Metal,55,-426,i*46,254,45,38,-4);
        }
        else if (id is 15 or 16)
        {
            bool heavy=id==15;
            Block(Dark,39,heavy?-410:-373,0,heavy?351:293,heavy?92:67,184,0,31);
            if(!heavy)
            {
                foreach(int x in new[]{-66,133})
                {
                    Disc(Ink,x,-406,0,54,170);
                    Jewel(x,-406,85,44,Arc);
                }
            }
            else Block(Clay,91,-392,14,205,108,191,-9,31);
            Face(new(0,heavy?-401:-379,heavy?-181:-173),180);
            Block(Dark,0,0,5,132,61,28,0,19);
            for(int i=-1;i<=1;i++) Block(Metal,35*i,0,21,19,33,11);
            Jewel(0,-2,heavy?101:81,55,heavy?Fire:Mint);
        }
    }

    void Treads()
    {
        Block(Dark,0,365,0,374,234,463,0,43);
        Face(new(0,378,-232),180);
        Block(Metal,0,0,0,291,141,64,0,28);
        Block(Ink,0,0,31,250,114,29);
        for(int i=-3;i<=3;i++) Block(i==0?Gold:Dark,i*31,0,49,15,86,26,18);
        Block(Mint,0,0,63,90,10,8);
        for(int s=-1;s<=1;s+=2)
        {
            Face(new(244*s,0,0),90*s);
            Block(Ink,0,160,0,710,308,171,0,76);
            for(int i=0;i<12;i++)
            {
                Block(Metal,-298+i*54,18,0,41,25,185);
                Block(Dark,-294+i*53,287,0,38,33,175);
            }
            Block(Sea,0,341,0,727,81,202,0,29);
            for(int j=-3;j<=3;j++) Block(j==0?Gold:Metal,91*j,378,0,70,17,146);
            Block(Gold,0,344,106,229,11,14);
            Block(White,0,313,100,508,52,36);
            for(int i=0;i<4;i++)
            {
                Disc(Dark,-243+i*162,146,87,78,35,16);
                Jewel(-243+i*162,146,106,61,i==0?Fire:Mint);
            }
            Face(new(250*s,212,-338),180);
            Block(Sea,0,0,0,163,143,69);
            Block(White,0,17,31,139,59,25);
            Block(Fire,0,15,49,89,15,14);
        }
    }
}
