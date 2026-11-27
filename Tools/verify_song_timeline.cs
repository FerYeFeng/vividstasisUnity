using System;
using VividUnity;

public static class VerifySongTimeline
{
    static int assertions;
    static void Check(bool ok, string message)
    {
        assertions++;
        if (!ok) throw new Exception(message);
    }
    static void Near(double actual, double expected, string message) =>
        Check(Math.Abs(actual - expected) < 1e-9, message);
    public static void Main()
    {
        try {
            var clock = new SongTimeline();
            foreach (double rate in new[] {1d, 1.1, 1.25, 1.5, 1.75, 2d}) {
                clock.Reset(100, -1.5 * rate, rate);
                Near(clock.ScheduledStart(100), 101.5, "Original count-in must retain its real-time duration.");
                Near(clock.Read(101.5), 0, "Audio and chart zero do not meet at scheduled start.");
                Near(clock.Read(103.5), 2 * rate, "Chart time did not follow audio pitch.");
                double position = clock.Read(103.5);
                clock.SetRate(103.5, .75);
                Near(clock.Read(103.5), position, "Changing rate jumped chart time.");
                Near(clock.Read(104.5), position + .75, "Changed rate was not integrated.");
                clock.SetRate(104.5, 0);
                Near(clock.Read(114.5), position + .75, "Scripted pause did not freeze chart time.");
                clock.SetRate(114.5, rate);
                Near(clock.Read(115.5), position + .75 + rate, "Scripted pause resume advanced through pause duration.");
                clock.Seek(115.5, -rate);
                Near(clock.ScheduledStart(115.5), 116.5, "Negative seek scheduled audio at the wrong rate.");
                double paused = clock.Read(116);
                clock.Seek(120, paused);
                Near(clock.Read(120), paused, "User pause resume lost the captured song position.");
                Near(clock.ScheduledStart(120), 120.5, "Paused count-in rescheduled incorrectly.");
                clock.Seek(121, 42);
                Near(clock.Read(122), 42 + rate, "Positive seek discarded playback rate.");
            }
            var smooth = new AudioTimeline();
            clock.Reset(0, -1.5, 1.75);
            const double buffer = 1024d / 48000;
            double previous = clock.Read(smooth.Read(0, 0));
            for (int frame = 1; frame <= 2400; frame++) {
                double realtime = frame / 240d;
                double dsp = Math.Floor(realtime / buffer) * buffer;
                double current = clock.Read(smooth.Read(dsp, realtime));
                Check(current > previous, "Buffered DSP caused a stuck or backwards playfield frame.");
                Check(Math.Abs(current - (-1.5 + realtime * 1.75)) < (buffer + .002) * 1.75,
                    "Accelerated song timeline drift exceeds one audio buffer.");
                previous = current;
            }
            foreach (double invalid in new[] {double.NaN, double.PositiveInfinity, -1d}) {
                bool rejected = false;
                double before = clock.Read(10);
                try { clock.SetRate(10, invalid); }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                Check(rejected, "Invalid playback rate was accepted.");
                Near(clock.Read(10), before, "Rejected rate changed timeline state.");
            }
            Console.WriteLine("PASS: " + assertions + " accelerated song clock, count-in, seek, pause and buffered DSP assertions.");
        }
        catch (Exception error) { Console.WriteLine("FAIL: " + error); Environment.ExitCode = 1; }
    }
}
