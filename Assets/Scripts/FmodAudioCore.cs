using System;
using System.Collections.Generic;
using System.IO;

namespace VividUnity
{
    public sealed class FmodClip : IDisposable
    {
        internal FMOD.Sound sound;
        internal bool cached;
        public readonly string path;
        public float length { get; private set; }
        public int frequency { get; private set; }
        public int samples { get; private set; }
        public bool Ready
        {
            get
            {
                FmodAudioCore.Check(sound.getOpenState(out var state, out _, out _, out _));
                if (state == FMOD.OPENSTATE.ERROR) throw new IOException("FMOD could not decode " + path);
                if (state != FMOD.OPENSTATE.READY) return false;
                if (frequency == 0)
                {
                    FmodAudioCore.Check(sound.getLength(out uint frames, FMOD.TIMEUNIT.PCM));
                    FmodAudioCore.Check(sound.getDefaults(out float rate, out _));
                    samples = checked((int)frames);
                    frequency = (int)rate;
                    length = frames / rate;
                }
                return true;
            }
        }
        internal FmodClip(FMOD.Sound sound, string path) { this.sound = sound; this.path = path; }
        public void Dispose()
        {
            if (cached || !sound.hasHandle()) return;
            sound.release();
            sound.clearHandle();
        }
    }

    public sealed class FmodAudioCore : IDisposable
    {
        public const int SampleRate = 48000;
        public const uint BufferFrames = 128;
        public const int BufferCount = 4;
        public FMOD.System System { get; private set; }
        public FMOD.ChannelGroup Master { get; private set; }
        readonly List<FmodClip> clips = new List<FmodClip>();
        readonly List<FMOD.ChannelGroup> groups = new List<FMOD.ChannelGroup>();
        bool disposed;
        void EnsureAlive()
        {
            if (disposed) throw new ObjectDisposedException(nameof(FmodAudioCore));
        }
        public FmodAudioCore(bool silent = false)
        {
            Check(FMOD.Factory.System_Create(out var system));
            System = system;
            try
            {
                if (silent) Check(system.setOutput(FMOD.OUTPUTTYPE.NOSOUND_NRT));
                Check(system.setSoftwareFormat(SampleRate, FMOD.SPEAKERMODE.STEREO, 0));
                Check(system.setDSPBufferSize(BufferFrames, BufferCount));
                Check(system.init(128, FMOD.INITFLAGS.NORMAL, IntPtr.Zero));
                Check(system.getMasterChannelGroup(out var master));
                Master = master;
            }
            catch { system.release(); throw; }
        }
        public static void Check(FMOD.RESULT result)
        {
            if (result != FMOD.RESULT.OK) throw new InvalidOperationException("FMOD: " + result);
        }
        public ulong Clock
        {
            get { EnsureAlive(); Check(Master.getDSPClock(out ulong clock, out _)); return clock; }
        }
        public double DspTime => Clock / (double)SampleRate;
        public void Update() { EnsureAlive(); Check(System.update()); }
        public FmodClip Load(string path, bool stream, bool asynchronous = false)
        {
            EnsureAlive();
            var mode = FMOD.MODE._2D | FMOD.MODE.LOOP_OFF |
                (asynchronous ? FMOD.MODE.NONBLOCKING : FMOD.MODE.DEFAULT);
            FMOD.Sound sound;
            Check(stream ? System.createStream(path, mode, out sound) : System.createSound(path, mode, out sound));
            var clip = new FmodClip(sound, path);
            clips.RemoveAll(item => !item.sound.hasHandle());
            clips.Add(clip);
            if (!asynchronous && !clip.Ready) throw new IOException("FMOD audio is not ready: " + path);
            return clip;
        }
        public FMOD.ChannelGroup CreateGroup(string name)
        {
            EnsureAlive();
            Check(System.createChannelGroup(name, out var group));
            groups.Add(group);
            Check(Master.addGroup(group));
            return group;
        }
        public FMOD.Channel Play(FmodClip clip, FMOD.ChannelGroup group, bool loop, float volume, float pitch,
            double scheduledDsp = 0, float position = 0)
        {
            EnsureAlive();
            Check(System.playSound(clip.sound, group, true, out var channel));
            Check(channel.setMode(loop ? FMOD.MODE.LOOP_NORMAL : FMOD.MODE.LOOP_OFF));
            Check(channel.setVolume(volume));
            Check(channel.setPitch(pitch));
            if (position > 0) Check(channel.setPosition((uint)(position * clip.frequency), FMOD.TIMEUNIT.PCM));
            if (scheduledDsp > 0)
                Check(channel.setDelay((ulong)Math.Round(scheduledDsp * SampleRate), 0));
            Check(channel.setPaused(false));
            return channel;
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            var system = System;
            try
            {
                Master.stop();
                foreach (var group in groups) group.release();
                foreach (var clip in clips)
                {
                    clip.cached = false;
                    clip.Dispose();
                }
            }
            finally
            {
                try { system.close(); }
                finally
                {
                    try { system.release(); }
                    finally
                    {
                        groups.Clear();
                        clips.Clear();
                        System = default;
                        Master = default;
                    }
                }
            }
        }
    }
}
