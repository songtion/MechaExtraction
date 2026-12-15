using Godot;

// Poses are authored for the right side, then reflected for the actual socket.
// Arm angle, forearm flexion and wrist roll are independent of the lens.
public sealed partial class BayPose
{
    static Stance Hand(Wpn kind)
    {
        Stance Lift(float turn, float raise, float open, float bend, float roll, float lean, float look)
            => new(new(lean,turn,-turn*.33f),new(look,-17-turn*.8f,3),new(4,-3),
                new(new(raise,3,open),bend,roll), new(new(-14,19,-14),42), Shift:-turn*.0015f);

        return kind switch
        {
            Wpn.Rifle => Present(5),
            Wpn.Blade => Present(6).Mirror(),
            Wpn.Shotgun => Lift(7,18,25,72,9,-6,-17),
            Wpn.Gatling => Lift(15,8,25,68,12,-8,-18) with { Step=.9f, Left=new(new(-9,15,-19),41) },
            Wpn.HeavyBlade => Lift(11,16,12,96,6,-7,-9),
            Wpn.Smg => Lift(12,24,17,81,5,1,-9),
            Wpn.BurstRifle => Lift(15,23,11,75,18,-2,-15),
            Wpn.Handgun => Lift(12,29,10,81,2,2,-3),
            Wpn.Coil => Lift(10,22,21,77,3,-1,-12),
            Wpn.Laser => Lift(12,23,9,80,20,-4,-12),
            Wpn.LaserPistol => Lift(14,31,10,77,9,2,-6),
            Wpn.Plasma => Lift(13,21,20,82,13,-5,-9),
            Wpn.Pulse => Lift(13,29,20,77,15,-3,-11),
            Wpn.Bazooka => Lift(12,7,24,74,11,-6,-21) with { Step=.76f, Left=new(new(-16,14,-22),43) },
            Wpn.Grenade => Lift(16,20,21,73,13,-5,-17),
            Wpn.Flamer => Lift(11,27,26,64,24,-5,-16),
            Wpn.Needle => Lift(7,24,14,80,11,-3,-9),
            Wpn.HandMissile => Lift(9,13,23,83,14,-8,-14),
            Wpn.Slicer => Lift(6,30,18,71,4,0,-12),
            Wpn.Lance => Lift(3,13,16,100,12,-2,-5) with { Step=-1, Shift=.026f },
            Wpn.Saw => Lift(19,12,18,79,14,-5,-15),
            Wpn.Baton => Lift(13,21,27,104,9,1,-3),
            Wpn.WaveBlade => Lift(8,10,18,107,8,-5,-6) with { Step=-.88f, Shift=.026f },
            _ => Rest
        };
    }

    static Stance Shoulder(Wpn kind)
    {
        Stance Tilt(float angle,float roll,float arm,float reveal,float wing=0)
            => new(new(-3,angle,roll),new(-8,-26-angle,-roll),new(4,-2),
                new(new(arm,-12,18+roll),58),RestL,wing,reveal,Shift:-.019f);
        return kind switch
        {
            Wpn.Missile4 => Present(7),
            Wpn.Shield => Tilt(3,7,24,1.16f,.28f),
            Wpn.Drone => Tilt(-6,2,32,1.23f,.56f),
            Wpn.Missile8 => Tilt(12,6,1,1.28f,.29f),
            Wpn.SplitMissile => Tilt(7,8,10,1.14f),
            Wpn.VMissile => Tilt(6,-3,-6,1.09f,.43f),
            Wpn.PlasmaMissile => Tilt(11,5,10,.95f,.28f),
            Wpn.Cannon => Tilt(17,2,-5,.84f,.37f),
            Wpn.GCannon => Tilt(14,4,-9,1.22f,.46f),
            Wpn.LaserCannon => Tilt(10,-4,7,.94f,.31f),
            _ => Tilt(14,7,-9,0)
        };
    }

    static float MountAngle(Wpn kind) => kind switch
    {
        Wpn.Shield => 22,
        Wpn.Cannon or Wpn.GCannon or Wpn.LaserCannon => 9,
        Wpn.Drone => -8,
        _ => -18
    };

    Stance Inspection(int slot,bool reflected)
    {
        Stance p = Present(slot);
        if(equipment==null) return reflected ? p.Mirror() : p;
        var item=equipment.D[slot];
        if (slot is 5 or 6) return slot==5 ? Hand(item.Wpn) : Hand(item.Wpn).Mirror();
        if (slot is 7 or 8) return slot==7 ? Shoulder(item.Wpn) : Shoulder(item.Wpn).Mirror();
        p = item.Id switch
        {
            9 => p with { Head=new(-6,-23,6), Gaze=new(3,1), Spine=new(-5,11,1) },
            26 => p with { Head=new(3,22,-2), Spine=new(4,-12,-1), RightMount=.6f },
            10 => p with { Spine=new(6,11,2), Right=new(new(-21,-11,32),65), Head=new(-14,-15,-2) },
            11 => p with { Spine=new(-2,-16,-4), Left=new(new(6,9,-24),59), Head=new(-9,24,6) },
            27 => p with { Spine=new(7,4,0), Head=new(-17,-5,0), Wings=.53f },
            12 => p with { Right=new(new(4,-22,55),76,-56), Spine=new(-4,21,-7) },
            13 => p with { Right=new(new(23,-22,25),59,-34), Head=new(-19,-29,6) },
            28 => p with { Right=new(new(6,-39,53),63,-69), Spine=new(-4,27,-4) },
            14 => p with { Step=.67f, Shift=.042f, Spine=new(-10,-15,4) },
            15 => p with { Step=.91f, Shift=.025f, Left=new(new(-21,12,-35),47) },
            16 => p with { Step=.84f, Shift=.046f, Spine=new(-13,-17,7) },
            29 => p with { Step=0, Wings=.55f, Spine=new(-9,15,0) },
            30 => p with { Step=0, Wings=.76f, Spine=new(-11,-21,-2) },
            17 => p with { Spine=new(-15,-12,-6), Wings=.87f, Head=new(6,35,5) },
            31 => p with { Spine=new(-7,9,4), Wings=.71f, Head=new(3,-27,-5) },
            32 => p with { Spine=new(-16,0,0), Wings=1.16f, Head=new(9,1,0) },
            33 => p with { Head=new(-9,12,-3), Spine=new(-4,14,-1) },
            34 => p with { Head=new(4,-19,5), Spine=new(1,11,3), LeftMount=.71f },
            35 => p with { Spine=new(-9,4,4), Wings=1.06f, Head=new(4,-33,2) },
            36 => p with { Spine=new(-17,-9,6), Wings=.59f, Head=new(9,27,-4) },
            37 => p with { Spine=new(-18,13,-2), Wings=.97f, Head=new(8,-28,1) },
            38 => p with { Spine=new(3,-7,1), Head=new(-14,10,-2), Wings=.61f },
            39 => p with { Spine=new(4,6,-4), Head=new(-11,-5,7), Right=new(new(-8,-14,17),63) },
            40 => p with { Spine=new(5,2,0), Head=new(-17,-2,0), Wings=.82f },
            _ => p
        };
        if (slot==3) p = p with { Left=new(new(24,12,-24),80,-16),Right=new(new(17,-10,20),77,10) };
        return reflected ? p.Mirror() : p;
    }

    static float WeightTime(Wpn kind) => kind switch
    {
        Wpn.Gatling or Wpn.Bazooka or Wpn.HeavyBlade or Wpn.WaveBlade or Wpn.Cannon or Wpn.GCannon => .19f,
        Wpn.Handgun or Wpn.Baton or Wpn.LaserPistol or Wpn.Smg => -.09f,
        _ => 0
    };
}
