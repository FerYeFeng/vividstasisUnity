using System;

namespace VividUnity
{
    public sealed class AutoplayWheelSeek
    {
        public const double SecondsPerNotch = .25;
        public const double SettleSeconds = .12;
        public const double SmoothSeconds = .18;
        double from, lastInput;
        public double Target { get; private set; }
        public bool Active { get; private set; }
        public bool Pending { get; private set; }
        public void Add(double delta,double current,double duration,double clock)
        {
            from=Active?Preview(clock):current;
            Target=Math.Max(0,Math.Min(duration,(Active?Target:current)+delta*SecondsPerNotch));
            lastInput=clock;
            Active=Pending=true;
        }
        public double Preview(double clock)
        {
            double t=Math.Max(0,Math.Min(1,(clock-lastInput)/SmoothSeconds));
            return from+(Target-from)*(t*t*(3-2*t));
        }
        public bool Ready(double clock) => Pending && clock-lastInput>=SettleSeconds;
        public double Take() {Pending=false;return Target;}
        public void Reset() {Active=Pending=false;}
    }
}
