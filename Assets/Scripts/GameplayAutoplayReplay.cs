using System;

namespace VividUnity
{
    // Replays the original events instead of retaining future tweens and CG state.
    public sealed class GameplayAutoplayReplay
    {
        readonly EffectDirector director;
        readonly PlaySession session;
        readonly double target, timingOffset, startTime;
        long frame;
        public double Time { get; private set; }
        public bool Complete { get; private set; }
        public double SimulationMilliseconds { get; private set; }
        public double DrawingMilliseconds { get; private set; }

        public GameplayAutoplayReplay(EffectDirector director, PlaySession session,
            double target, double timingOffset, double startTime = -1)
        {
            this.director = director;
            this.session = session;
            this.target = Math.Max(0,target);
            this.timingOffset = timingOffset;
            this.startTime = startTime;
            Time = Math.Max(0,startTime);
            Complete = startTime >= 0 && startTime >= this.target;
        }

        public void Advance()
        {
            if(Complete) return;
            long began=System.Diagnostics.Stopwatch.GetTimestamp();
            Time = Math.Min(target,startTime >= 0 ? startTime + ++frame / 60d : frame++ / 60d);
            director.runtime.SyncInput(session.AutoplayHeldMask,director.mirror);
            director.Tick(Time);
            double rate=GmlRuntime.Number(GmlRuntime.Member(director.runtime.cc,"song_speed"));
            session.Update(Time-timingOffset*rate,0,0,true);
            director.SyncLaneInput(session.AutoplayHeldMask);
            director.runtime.SyncPlay(session,director.mirror);
            Complete = Time >= target;
            long simulated=System.Diagnostics.Stopwatch.GetTimestamp();
            director.runtime.Draw(!Complete);
            long drawn=System.Diagnostics.Stopwatch.GetTimestamp();
            SimulationMilliseconds+=(simulated-began)*1000d/System.Diagnostics.Stopwatch.Frequency;
            DrawingMilliseconds+=(drawn-simulated)*1000d/System.Diagnostics.Stopwatch.Frequency;
        }
    }
}
