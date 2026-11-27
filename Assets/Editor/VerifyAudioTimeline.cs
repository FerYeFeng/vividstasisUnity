using System;
using System.IO;
using UnityEngine;
using VividUnity;

public static class VerifyAudioTimeline
{
    public static void Run()
    {
        var clock = new AudioTimeline();
        const double buffer = 1024.0 / 48000;
        double previous = clock.Read(0, 0);
        int changes = 0;
        for (int frame = 1; frame <= 2400; frame++)
        {
            double realtime = frame / 240.0;
            double dsp = Math.Floor(realtime / buffer) * buffer;
            double current = clock.Read(dsp, realtime);
            if (current <= previous)
                throw new Exception("Audio timeline stalled or moved backwards between render frames");
            if (Math.Abs(current - dsp) > buffer + .002)
                throw new Exception("Audio timeline drift exceeds one audio buffer");
            previous = current;
            changes++;
        }
        clock.Reset();
        if (clock.Read(12, 15) != 12)
            throw new Exception("Pause/resume reset must reanchor to audio");
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/audio-timeline.txt",
            "PASS: 2400 continuous render steps, buffered DSP alignment and pause/resume reanchoring.");
        Debug.Log("VIVID_AUDIO_TIMELINE_PASS " + changes);
    }
}
