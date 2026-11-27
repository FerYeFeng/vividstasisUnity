using System;
using VividUnity;

public static class HoldSoundVerification
{
    public static void Main()
    {
        Check(false, false);
        Check(true, false);
        Check(false, true);
        Check(true, true);
        CheckAutoplayPress();
    }
    static void CheckAutoplayPress()
    {
        var notes=new[] {
            new Note {index=0,lane=0,kind=0,time=1},
            new Note {index=1,lane=2,kind=1,time=1},
            new Note {index=2,lane=1,kind=2,time=2,end=3,tick=.5,parts=1},
            new Note {index=3,lane=3,kind=6,time=4}
        };
        var session=new PlaySession(new Chart {notes=notes,total=6});
        session.Update(.9,0,0,true);
        Assert(session.AutoplayHeldMask==0,"Autoplay must not press future notes.");
        session.Update(1,0,0,true);
        Assert(session.AutoplayHeldMask==13,"Autoplay taps and LR press their corresponding columns.");
        session.Update(1.09,0,0,true);
        Assert(session.AutoplayHeldMask==13,"Tap pulses persist long enough to animate.");
        session.Update(1.11,0,0,true);
        Assert(session.AutoplayHeldMask==0,"Tap pulses release.");
        session.Update(2,0,0,true);
        session.Update(2.5,0,0,true);
        Assert(session.AutoplayHeldMask==2&&session.HoldHeld(2),"Autoplay holds keep their column pressed.");
        session.Update(3,0,0,true);
        Assert(session.AutoplayHeldMask==0,"Hold tails release the simulated press.");
        session.Update(4.1,0,0,true);
        Assert(session.AutoplayHeldMask==0,"Autoplay avoids simulated mine presses.");
        session=new PlaySession(new Chart {notes=new[] {notes[0]},total=1});
        session.Update(1,0,0,true);
        session.Update(1.01,0,0,false);
        Assert(session.AutoplayHeldMask==0,"Disabling autoplay clears simulated input.");
        Console.WriteLine("PASS: autoplay tap/LR/hold/mine visual input and toggle cleanup.");
    }
    static void Assert(bool condition,string message)
    {
        if(!condition) throw new Exception(message);
    }
    static void Check(bool autoplay, bool releaseEarly)
    {
        var note = new Note { index = 0, lane = 0, kind = 2, time = 1, end = 2, tick = .25, parts = 3 };
        var session = new PlaySession(new Chart { notes = new[] { note }, total = 5 });
        int sounds = 0, events = 0;
        session.onJudge = (n, j, timing, sound) => { events++; if (sound) sounds++; };
        session.Update(1, 1, 1, autoplay);
        session.Update(1.25, 1, 0, autoplay);
        session.Update(1.5, releaseEarly ? 0 : 1, 0, autoplay);
        session.Update(1.75, releaseEarly ? 0 : 1, 0, autoplay);
        session.Update(2, releaseEarly ? 0 : 1, 0, autoplay);
        session.Update(2.5, 0, 0, autoplay);
        if (sounds != 1 || events != 5 || !session.Complete)
            throw new Exception("Hold sound or scoring regression: sounds=" + sounds + ", events=" + events);
        Console.WriteLine("PASS: autoplay=" + autoplay + ", early release=" + releaseEarly + ": one sound, five judgements.");
    }
}
