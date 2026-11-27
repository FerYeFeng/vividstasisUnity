using System;

namespace VividUnity
{
    public sealed class SongTimeline
    {
        double anchor, position;
        public double Rate { get; private set; } = 1;
        public double Read(double dsp) => position + Math.Max(0, dsp - anchor) * Rate;
        public void Reset(double dsp, double songPosition, double rate)
        {
            if (double.IsNaN(rate) || double.IsInfinity(rate) || rate < 0)
                throw new ArgumentOutOfRangeException(nameof(rate));
            anchor = dsp; position = songPosition; Rate = rate;
        }
        public void Seek(double dsp, double songPosition) => Reset(dsp, songPosition, Rate);
        public void SetRate(double dsp, double rate) => Reset(dsp, Read(dsp), rate);
        public double ScheduledStart(double dsp) => Rate > 0 ? dsp + Math.Max(0, -Read(dsp)) / Rate : double.PositiveInfinity;
    }

    public sealed class AudioTimeline
    {
        bool initialized;
        double previousDsp, previousRealtime, dspObservedAt, estimate;

        public void Reset() => initialized = false;

        public double Read(double dsp, double realtime)
        {
            if (!initialized)
            {
                initialized = true;
                previousDsp = estimate = dsp;
                previousRealtime = dspObservedAt = realtime;
                return estimate;
            }
            double elapsed = Math.Max(0, realtime - previousRealtime);
            estimate += elapsed;
            if (dsp != previousDsp)
            {
                double error = dsp - estimate;
                if (dsp < previousDsp || Math.Abs(error) > .1)
                    estimate = dsp;
                else
                {
                    // Follow audio drift without exposing buffer-sized steps to the playfield.
                    double limit = Math.Min(elapsed, Math.Max(0, realtime - dspObservedAt) * .02);
                    estimate += Math.Max(-limit, Math.Min(limit, error));
                }
                previousDsp = dsp;
                dspObservedAt = realtime;
            }
            previousRealtime = realtime;
            return estimate;
        }
    }
}
