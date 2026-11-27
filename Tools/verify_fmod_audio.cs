using System;
using System.IO;
using System.Reflection;
using System.Threading;
using VividUnity;

public static class FmodAudioVerification
{
    public static void Main(string[] args)
    {
        try { Check(args[0]); }
        catch (Exception error)
        {
            Console.WriteLine("FAIL: " + error.GetType().Name + ": " + error.Message);
            Environment.ExitCode = 1;
        }
    }
    static void Check(string project)
    {
        using (var audio = new FmodAudioCore(true))
        {
            FmodAudioCore.Check(audio.System.getVersion(out uint version));
            FmodAudioCore.Check(audio.System.getDSPBufferSize(out uint frames, out int count));
            Assert(version == FMOD.VERSION.number, "matching native FMOD version");
            Assert(frames == 128 && count == 4, "low latency buffer configuration");
            Console.WriteLine("PASS: FMOD " + version.ToString("X8") + ", 48000 Hz, 128 x 4 frames, silent output.");
            var group = audio.CreateGroup("verification");
            var music = audio.Load(Path.Combine(project, "Assets/StreamingAssets/Library/Audio/aleph.ogg"), true, true);
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!music.Ready)
            {
                Assert(DateTime.UtcNow < deadline, "asynchronous stream becomes ready");
                audio.Update(); Thread.Sleep(1);
            }
            Assert(music.frequency > 0 && music.samples > 0 && music.length > 10, "native OGG decoding");
            double start = audio.DspTime + 4096d / FmodAudioCore.SampleRate;
            var channel = audio.Play(music, group, false, 1, 1, start);
            while (audio.DspTime < start - 512d / FmodAudioCore.SampleRate) { audio.Update(); Thread.Sleep(1); }
            channel.getPosition(out uint beforeStart, FMOD.TIMEUNIT.PCM);
            Assert(beforeStart == 0, "DSP scheduled stream remains at sample zero before start");
            for (int i = 0; i < 48; i++) { audio.Update(); Thread.Sleep(1); }
            channel.getPosition(out uint position, FMOD.TIMEUNIT.PCM);
            double error = Math.Abs(position / (double)music.frequency - (audio.DspTime - start));
            Console.WriteLine("Stream position=" + (position / (double)music.frequency).ToString("F6") +
                ", DSP elapsed=" + (audio.DspTime - start).ToString("F6"));
            Assert(error < 4d * frames / FmodAudioCore.SampleRate, "stream follows the FMOD DSP clock");
            FmodAudioCore.Check(channel.setPaused(true));
            channel.getPosition(out uint paused, FMOD.TIMEUNIT.PCM);
            for (int i = 0; i < 32; i++) { audio.Update(); Thread.Sleep(1); }
            channel.getPosition(out uint stillPaused, FMOD.TIMEUNIT.PCM);
            Assert(paused == stillPaused, "pause freezes the sample position");
            FmodAudioCore.Check(channel.setPaused(false));
            for (int i = 0; i < 8; i++) { audio.Update(); Thread.Sleep(1); }
            channel.getPosition(out uint resumed, FMOD.TIMEUNIT.PCM);
            Assert(resumed > paused, "resume continues the stream");
            FmodAudioCore.Check(channel.setPosition((uint)(music.frequency * 10), FMOD.TIMEUNIT.PCM));
            channel.getPosition(out uint seeked, FMOD.TIMEUNIT.PCM);
            Assert(Math.Abs(seeked / (double)music.frequency - 10) < .01, "seek preserves chart timing");
            FmodAudioCore.Check(channel.setPitch(.75f));
            channel.getPitch(out float pitch);
            Assert(Math.Abs(pitch - .75) < .001, "chart audio speed control");
            channel.stop();
            Console.WriteLine("PASS: asynchronous stream, DSP scheduling, pause/resume, seek and pitch; DSP error " +
                (error * 1000).ToString("F3") + " ms.");
            var hit = audio.Load(Path.Combine(project, "Assets/StreamingAssets/OriginalAudio/notesnd_1.ogg"), false);
            var first = audio.Play(hit, group, false, 1, 1);
            var second = audio.Play(hit, group, false, .5f, 1);
            Assert(first.handle != second.handle, "overlapping hits use independent voices");
            for (int i = 0; i < 4; i++) audio.Update();
            first.getPosition(out uint hitPosition, FMOD.TIMEUNIT.PCM);
            Assert(hitPosition > 0, "preloaded hit starts without stream loading");
            group.setVolume(.25f); group.getVolume(out float volume);
            Assert(Math.Abs(volume - .25) < .001, "group volume controls active voices");
            group.stop();
            Console.WriteLine("PASS: preloaded overlapping hit sounds and group volume.");
            foreach (string path in Directory.GetFiles(Path.Combine(project, "Assets/StreamingAssets/OriginalAudio"), "*.ogg"))
                using (var original = audio.Load(path, true))
                    Assert(original.samples > 0, "all original menu/transition audio decodes");
            Console.WriteLine("PASS: all original menu, credits and transition audio decoded by FMOD.");
        }
        CheckShutdown(project);
    }
    static void CheckShutdown(string project)
    {
        var coreField = typeof(FmodAudio).GetField("core", BindingFlags.Static | BindingFlags.NonPublic);
        var clipsField = typeof(FmodAudio).GetField("originals", BindingFlags.Static | BindingFlags.NonPublic);
        var groupsField = typeof(FmodAudioCore).GetField("groups", BindingFlags.Instance | BindingFlags.NonPublic);
        var cachedClips = (System.Collections.Generic.Dictionary<string, FmodClip>)clipsField.GetValue(null);
        string path = Path.Combine(project, "Assets/StreamingAssets/OriginalAudio/notesnd_1.ogg");
        FmodAudioCore previous = null;
        for (int cycle = 0; cycle < 12; cycle++)
        {
            var audio = new FmodAudioCore(true);
            coreField.SetValue(null, audio);
            var group = audio.CreateGroup("shutdown-verification");
            var hit = audio.Load(path, false);
            hit.cached = true;
            cachedClips.Add("shutdown-verification", hit);
            var voice = audio.Play(hit, group, true, 1, 1);
            audio.Update();
            if (previous != null)
            {
                FmodAudio.Shutdown(previous);
                Assert(ReferenceEquals(coreField.GetValue(null), audio), "old driver cannot close a new system");
                audio.Update();
            }
            FmodAudio.Shutdown(audio);
            FmodAudio.Shutdown(audio);
            FmodAudio.Shutdown();
            audio.Dispose();
            Assert(coreField.GetValue(null) == null && cachedClips.Count == 0, "shutdown clears core and cache");
            Assert(!audio.System.hasHandle() && !audio.Master.hasHandle() && !hit.sound.hasHandle(),
                "shutdown clears system, master and cached sound handles");
            // FMOD handle copies point to freed native memory after system release.
            Assert(((System.Collections.ICollection)groupsField.GetValue(audio)).Count == 0,
                "shutdown clears owned groups");
            bool rejected = false;
            try { audio.Update(); }
            catch (ObjectDisposedException) { rejected = true; }
            Assert(rejected, "disposed core rejects native calls");
            rejected = false;
            try { var unused = FmodAudio.Core; }
            catch (InvalidOperationException) { rejected = true; }
            Assert(rejected, "shutdown callbacks cannot recreate FMOD");
            previous = audio;
        }
        Console.WriteLine("PASS: 12 silent shutdown/restart cycles, cached clips, groups, active voices, " +
            "repeated shutdown and stale driver ownership.");
    }
    static void Assert(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }
}
