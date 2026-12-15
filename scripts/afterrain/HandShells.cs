using Godot;

// Stylized module shells. Longitudinal X becomes the forearm's local -Y.
// Both sides have a finished surface for the turntable and mirrored slots.
internal sealed partial class EquipmentMesh
{
    void Hand(Wpn kind)
    {
        var light = kind switch
        {
            Wpn.Plasma or Wpn.Slicer or Wpn.Coil => Lilac,
            Wpn.Needle or Wpn.Baton => Lime,
            Wpn.Lance or Wpn.Pulse or Wpn.LaserPistol => Mint,
            Wpn.Laser or Wpn.WaveBlade or Wpn.Handgun => Arc,
            Wpn.HeavyBlade or Wpn.Saw => Rose,
            _ => Fire
        };
        var trim = kind switch
        {
            Wpn.Plasma or Wpn.Slicer or Wpn.Coil => Violet,
            Wpn.Pulse or Wpn.Lance or Wpn.LaserPistol => Sea,
            Wpn.Laser or Wpn.WaveBlade or Wpn.Handgun or Wpn.BurstRifle => Blue,
            Wpn.Saw or Wpn.HeavyBlade or Wpn.Flamer or Wpn.Gatling => Clay,
            _ => Ember
        };
        // Swept saddle and the small wing insignia shared by all hand gear.
        Block(Ink,163,0,0,245,82,100,0,20);
        Plate(Metal,0,109,new(34,-27),new(86,-46),new(187,-47),new(137,30),new(46,35));
        Plate(trim,1,114,new(16,17),new(80,61),new(168,61),new(116,17));
        Block(Dark,150,-16,-60,160,46,14,-6);
        Block(Gold,134,-14,-68,70,6,6,-6);

        switch(kind)
        {
            case Wpn.Shotgun:
                Plate(Dark,0,101,new(162,18),new(305,109),new(537,88),new(602,0),new(552,-100),new(235,-84));
                foreach(int s in new[]{-1,1})
                {
                    Block(White,410,s*51,13,309,74,96,-s*3,30);
                    Block(trim,535,s*43,45,108,63,41,-s*3);
                    Block(Ink,408,s*50,64,195,23,8,-s*3);
                    Block(light,440,s*48,69,106,9,5,-s*3);
                }
                Bars(305,71,68,4);
                break;
            case Wpn.Gatling:
                Block(Dark,523,0,0,642,144,120,0,30);
                for(int i=-1;i<=1;i++)
                {
                    Block(i==0?Metal:White,566,i*50,53,493,34,34);
                    Block(Ink,596,i*50,72,331,15,6);
                    Block(light,699,i*50,76,89,6,4);
                }
                for(int i=0;i<3;i++) Block(i==0?trim:Dark,404+191*i,0,0,39,197,158,-6);
                Disc(trim,270,-14,1,128,159,12,15);
                Disc(Ink,270,-14,81,103,8);
                for(int i=0;i<8;i++) Rim(Metal,270,-14,90,94,19,10,45*i,34);
                Jewel(270,-14,90,61,Fire);
                break;
            case Wpn.HeavyBlade:
                Plate(Metal,0,72,new(193,71),new(422,69),new(729,-2),new(430,-60),new(190,-44));
                Plate(White,7,86,new(207,39),new(399,58),new(697,0),new(390,10));
                Block(Dark,316,-2,0,229,187,133,0,40);
                Block(trim,368,9,38,107,207,82,-12,25);
                for(int i=0;i<3;i++) Block(i==2?Gold:White,230+44*i,0,69,29,144,31,-12);
                Block(light,399,0,84,10,96,6,-12);
                break;
            case Wpn.Smg:
                Plate(White,0,112,new(180,-41),new(218,77),new(394,82),new(504,12),new(413,-45));
                Block(Dark,360,12,59,190,61,12,-9);
                Block(trim,240,-58,0,84,133,120,26);
                Block(Metal,218,-97,62,49,17,9,26);
                Bars(232,-36,64,2,.9f);
                Block(light,343,21,67,93,7,5,-9);
                Bars(357,-20,70,3);
                break;
            case Wpn.BurstRifle:
                Block(Dark,470,2,0,563,91,89);
                Plate(White,8,92,new(160,23),new(227,98),new(508,98),new(707,51),new(462,18));
                for(int i=0;i<3;i++)
                {
                    Block(trim,325+97*i,-3,56,79,130,25,-26,16);
                    Block(light,332+97*i,17,71,9,65,5,-26);
                }
                Block(Metal,631,-22,46,176,17,16,5);
                break;
            case Wpn.Handgun:
                Block(Dark,257,22,0,281,112,85,-6,22);
                Plate(White,4,104,new(142,51),new(192,94),new(398,71),new(436,31),new(305,16));
                Block(trim,234,-43,6,117,97,112,24);
                Jewel(290,15,58,53,Arc);
                Block(Arc,377,46,57,64,10,5,-7);
                Block(Ink,237,-54,58,56,20,9,23);
                Block(Gold,231,-52,65,34,8,7,23);
                Bars(204,68,56,4,.73f);
                break;
            case Wpn.Coil:
                Block(Ink,502,0,0,690,71,78);
                Block(Lilac,558,0,36,570,19,12);
                for(int i=0;i<7;i++)
                {
                    Face(new(305+i*73,0,0),90);
                    Rim(i%3==0?White:Violet,0,0,0,94-i*5,17,37);
                    Rim(Lilac,0,0,21,88-i*5,5,4);
                }
                Face();
                Plate(White,39,51,new(128,-38),new(157,66),new(219,106),new(347,103),new(286,-47));
                Bars(200,71,68,5);
                break;
            case Wpn.Laser:
            case Wpn.LaserPistol:
            case Wpn.Plasma:
            case Wpn.Needle:
                bool small = kind==Wpn.LaserPistol, orb=kind==Wpn.Plasma, thin=kind==Wpn.Needle;
                int tip = small?449:orb?648:thin?870:839;
                int h = small?60:orb?114:thin?50:82;
                Block(Dark,244,0,0,144,h*1.55f,121,-12);
                Block(light,(tip+243)*.5f,0,0,tip-215,thin?9:17,20);
                foreach(int s in new[]{1,-1})
                {
                    float end=tip-(s<0 && !orb?78:0);
                    Plate(s>0?White:trim,0,65,new(195,16*s),new(280,s*(h+18)),new(end-(small?56:126),s*h),
                        new(end,23*s),new(342,16*s));
                    Block(trim,308,s*h*.68f,35,101,25,14,8*s);
                    Block(light,(end+329)/2,s*26,34,end-339,7,5);
                }
                Block(White,235,0,61,67,96,12,-12);
                Jewel(251,0,72,30,light);
                Bars(196,-44,64,3,.7f);
                if(orb)
                {
                    Rim(Violet,484,0,26,137,27,56);
                    Rim(White,484,0,58,132,13,10,119,151);
                    Jewel(484,0,50,80,Lilac);
                }
                if(thin)
                    for(int i=0;i<4;i++) Block(Gold,355+57*i,47,12,17,70-i*5,73,-33);
                if(!small && !orb && !thin)
                    Plate(Blue,0,71,new(337,67),new(462,118),new(720,66),new(582,52));
                break;
            case Wpn.Pulse:
                Block(Sea,280,0,0,212,129,98);
                for(int i=0;i<3;i++)
                {
                    Rim(i==1?Metal:White,347+i*102,0,0,126-16*i,23,64,-111,222);
                    Rim(Mint,347+i*102,0,35,111-16*i,8,12,-109,218);
                }
                Disc(Dark,320,0,2,91,116);
                Jewel(320,0,60,80,Mint);
                break;
            case Wpn.Bazooka:
                Block(Dark,539,0,0,764,160,134,0,31);
                Block(White,615,0,14,515,146,127,0,27);
                Block(trim,845,0,0,124,207,164,0,33);
                Block(Ink,617,0,80,315,52,14);
                for(int i=0;i<8;i++) Block(i<5?Fire:Metal,510+31*i,0,90,21,25,10,19);
                Block(Metal,396,0,0,61,189,166,-18);
                Bars(816,0,85,5,1.36f);
                Block(White,267,4,69,121,109,19,-14,22);
                Jewel(265,6,84,44,Fire);
                break;
            case Wpn.Grenade:
                Block(Metal,415,36,0,388,105,122,0,40);
                Block(White,475,44,49,193,119,45,-5);
                Disc(Dark,306,-19,8,140,130,12,15);
                Disc(Ember,306,-19,73,117,14);
                for(int i=0;i<6;i++)
                {
                    var v=Vector2.FromAngle(i*Mathf.Pi/3)*80;
                    Disc(Ink,306+v.X,-19+v.Y,82,26,9,10);
                    Disc(Fire,306+v.X,-19+v.Y,87,13,6,10);
                }
                Jewel(306,-19,86,43,Fire);
                Block(Metal,480,44,75,115,59,18,-5);
                Bars(450,44,87,6,1.28f);
                break;
            case Wpn.Flamer:
                Block(Ink,355,0,0,392,140,118);
                Block(Clay,290,-40,13,199,142,115,8,31);
                for(int i=0;i<5;i++) Block(i%2==0?Ember:Gold,377+i*49,0,0,34,96+23*i,137,0,15);
                Plate(White,69,16,new(117,0),new(188,84),new(365,89),new(321,24));
                Block(Fire,282,-39,76,96,17,12);
                Bars(209,51,80,5);
                for(int i=0;i<3;i++) Block(White,437+i*47,0,74,17,88,10);
                break;
            case Wpn.HandMissile:
                Block(Dark,322,0,0,317,173,168,0,37);
                for(int i=-1;i<=1;i++)
                {
                    Block(i==0?White:Ember,335-i*i*24,i*72,5,333,58,176);
                    Block(Metal,404-i*i*24,i*72,95,118,21,7);
                    Block(Ink,253,i*72,95,58,21,8);
                    Block(Fire,253,i*72,100,34,8,4);
                }
                break;
            case Wpn.Slicer:
                Disc(Violet,343,0,0,95,112);
                for(int i=0;i<4;i++)
                {
                    Face(new(343,0,0),0,0,90*i+14);
                    Plate(Lilac,0,26,new(55,8),new(122,77),new(283,91),new(180,-4),new(65,-47));
                    Plate(White,0,48,new(40,-9),new(133,58),new(203,64),new(102,-23));
                }
                Face();
                Rim(Metal,343,0,16,183,10,27);
                Jewel(343,0,62,79,Lilac);
                break;
            case Wpn.Lance:
                Plate(Sea,0,65,new(167,0),new(331,71),new(1062,0),new(331,-71));
                Plate(Mint,34,9,new(298,-35),new(399,33),new(1186,0),new(416,-37));
                foreach(int s in new[]{-1,1})
                    Plate(White,0,91,new(101,133*s),new(330,72*s),new(552,11*s),new(254,28*s));
                Block(Gold,254,0,50,26,111,30,13);
                break;
            case Wpn.Saw:
                Block(Dark,459,0,0,610,142,79,0,58);
                for(int s=-1;s<=1;s+=2)
                    for(int i=0;i<11;i++)
                        Plate(Metal,0,47,new(243+i*43,s*53),new(300+i*43,s*93),new(283+i*43,s*46));
                Block(White,460,0,41,527,110,19,0,38);
                Block(Clay,492,0,54,384,62,11);
                Block(Rose,498,0,61,309,7,7);
                Jewel(700,0,56,36,Fire);
                break;
            case Wpn.Baton:
                Block(Ink,385,0,0,454,75,77);
                for(int i=0;i<7;i++) Block(i%2==0?Gold:Metal,271+42*i,0,0,24,98,94,9);
                Block(White,560,0,0,159,140,93,0,24);
                Block(Sea,564,0,48,150,81,13);
                Block(Dark,547,0,57,115,52,11);
                Block(Lime,581,0,64,136,19,8);
                foreach(int s in new[]{-1,1}) Block(Dark,613,s*56,0,152,37,99,-s*8);
                break;
            case Wpn.WaveBlade:
                Plate(Blue,0,73,new(162,-31),new(281,101),new(947,129),new(1079,95),new(717,-83),new(353,-111));
                Plate(White,40,24,new(221,1),new(308,104),new(947,132),new(715,49),new(397,36));
                Plate(Arc,8,64,new(225,-64),new(663,-43),new(1085,99),new(797,-88),new(335,-136));
                Plate(Mint,55,7,new(359,84),new(739,101),new(540,73));
                Block(Gold,238,0,5,42,282,112,-18);
                Jewel(273,0,61,47,Arc);
                Bars(374,66,58,5,1.3f);
                break;
            default: throw new System.ArgumentOutOfRangeException(nameof(kind));
        }
        Jewel(156,0,64,37,light);
        Bars(75,36,60,3,.76f);
    }
}
