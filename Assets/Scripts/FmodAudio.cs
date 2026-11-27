using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VividUnity
{
    public static class FmodAudio
    {
        static FmodAudioCore core;
        static readonly Dictionary<AudioSource, FmodAudioSource> sources = new Dictionary<AudioSource, FmodAudioSource>();
        static readonly Dictionary<string, FmodClip> originals = new Dictionary<string, FmodClip>();
        static bool shuttingDown;
        public static bool IsShuttingDown => shuttingDown;
        public static FmodAudioCore Core
        {
            get
            {
                if (shuttingDown) throw new InvalidOperationException("FMOD is shutting down.");
                if (core == null) Initialize();
                return core;
            }
        }
        public static double DspTime => Core.DspTime;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
#if UNITY_EDITOR
            RegisterEditorCleanup();
#endif
            Shutdown();
            shuttingDown = false;
        }
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void RegisterEditorCleanup()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= PlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += PlayModeChanged;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Shutdown;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
            UnityEditor.EditorApplication.quitting -= Shutdown;
            UnityEditor.EditorApplication.quitting += Shutdown;
        }
        static void PlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode ||
                state == UnityEditor.PlayModeStateChange.EnteredEditMode) Shutdown();
        }
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            if (shuttingDown || core != null) return;
            if(!Directory.Exists(Path.Combine(ContentFiles.Root,"OriginalAudio"))) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var fmod=new AndroidJavaClass("org.fmod.FMOD"))
                fmod.CallStatic("init",activity);
#endif
            core = new FmodAudioCore();
            var host = new GameObject("FMOD Audio");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<FmodAudioDriver>().Bind(core);
            // Original effects are loaded on first use. Preloading every small OGG
            // here creates a large native-memory spike immediately after content import.
        }
        public static FmodAudioSource For(AudioSource source)
        {
            if (shuttingDown) throw new InvalidOperationException("FMOD is shutting down.");
            if (!sources.TryGetValue(source, out var player))
                sources.Add(source, player = new FmodAudioSource(source, Core));
            return player;
        }
        internal static FmodClip Original(string name)
        {
            if (!originals.TryGetValue(name, out var clip))
            {
                string path = Path.Combine(ContentFiles.Root, "OriginalAudio", name + ".ogg");
                clip = Core.Load(path, new FileInfo(path).Length >= 512 * 1024);
                clip.cached = true;
                originals.Add(name, clip);
            }
            return clip;
        }
        internal static FmodClip FileClip(string path)
        {
            string key = "file:" + Path.GetFullPath(path);
            if (!originals.TryGetValue(key, out var clip)) {
                clip = Core.Load(path, false); clip.cached = true; originals.Add(key, clip);
            }
            return clip;
        }
        internal static void ReleaseFiles(string folder)
        {
            string prefix = "file:" + Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var keys = new List<string>();
            foreach (var pair in originals)
                if (pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) keys.Add(pair.Key);
            foreach (string key in keys) {
                var clip = originals[key];
                clip.cached = false;
                clip.Dispose();
                originals.Remove(key);
            }
        }
        internal static void Update() { if (!shuttingDown) core?.Update(); }
        internal static void Shutdown()
        {
            shuttingDown = true;
            var previous = core;
            core = null;
            try
            {
                foreach (var source in sources.Values) source.ReleaseHandles();
                previous?.Dispose();
            }
            finally
            {
                sources.Clear();
                originals.Clear();
            }
        }
        internal static void Shutdown(FmodAudioCore owner)
        {
            if (owner != null && ReferenceEquals(core, owner)) Shutdown();
        }
        public static void Stop(AudioSource source)
        {
            if (!shuttingDown && source != null && sources.TryGetValue(source, out var player)) player.Stop();
        }
        public static void StopAll(AudioSource source)
        {
            if (!shuttingDown && source != null && sources.TryGetValue(source, out var player)) player.StopAll();
        }
    }

    public sealed class FmodAudioSource
    {
        readonly AudioSource binding;
        readonly FmodAudioCore core;
        FMOD.ChannelGroup group;
        FMOD.Channel channel;
        FmodClip current;
        bool looping, paused;
        float playbackPitch = 1, startPosition;
        double scheduled;
        public FmodAudioSource(AudioSource binding, FmodAudioCore core)
        {
            this.binding = binding; this.core = core;
            binding.Stop(); binding.playOnAwake = false; binding.enabled = false;
            group = core.CreateGroup(binding.name);
            FmodAudioCore.Check(group.setVolume(binding.volume));
        }
        public FmodClip clip
        {
            get => current;
            set
            {
                if (current == value) return;
                Stop();
                current?.Dispose(); current = value;
                startPosition = 0;
            }
        }
        public void SetClip(AudioClip asset)
        {
            var next = asset == null ? null : FmodAudio.Original(asset.name);
            clip = next;
        }
        public float volume
        {
            get => binding.volume;
            set { binding.volume = value; group.setVolume(value); }
        }
        public bool loop
        {
            get => looping;
            set { looping = value; if (channel.hasHandle()) channel.setMode(value ? FMOD.MODE.LOOP_NORMAL : FMOD.MODE.LOOP_OFF); }
        }
        public float pitch
        {
            get => playbackPitch;
            set { playbackPitch = Mathf.Max(.01f, value); if (channel.hasHandle()) channel.setPitch(playbackPitch); }
        }
        public bool isPlaying => channel.hasHandle() && !paused && core.DspTime >= scheduled &&
            channel.isPlaying(out bool playing) == FMOD.RESULT.OK && playing;
        public int timeSamples
        {
            get => channel.hasHandle() && channel.getPosition(out uint frames, FMOD.TIMEUNIT.PCM) == FMOD.RESULT.OK ?
                (int)frames : (int)(startPosition * (current?.frequency ?? 48000));
        }
        public float time
        {
            get => current == null ? 0 : timeSamples / (float)current.frequency;
            set
            {
                startPosition = Mathf.Clamp(value, 0, current == null ? 0 : current.length);
                if (channel.hasHandle()) channel.setPosition((uint)(startPosition * current.frequency), FMOD.TIMEUNIT.PCM);
            }
        }
        public void Play() => PlayScheduled(core.DspTime);
        public void PlayScheduled(double dsp)
        {
            float position = startPosition;
            Stop();
            startPosition = position;
            if (current == null) return;
            FmodAudioCore.Check(group.setVolume(binding.volume));
            scheduled = dsp;
            channel = core.Play(current, group, looping, 1, playbackPitch, dsp, startPosition);
            paused = false;
        }
        public void Stop()
        {
            if (channel.hasHandle()) { channel.stop(); channel.clearHandle(); }
            paused = false;
            startPosition = 0;
        }
        internal void ReleaseHandles()
        {
            channel.clearHandle();
            group.clearHandle();
            current = null;
            paused = false;
            startPosition = 0;
            scheduled = 0;
        }
        public void StopAll()
        {
            group.stop();
            Stop();
        }
        public void Pause()
        {
            if (channel.hasHandle()) channel.setPaused(true);
            paused = true;
        }
        public void UnPause()
        {
            if (channel.hasHandle()) channel.setPaused(false);
            paused = false;
        }
        public void PlayOneShot(AudioClip asset, float scale = 1)
        {
            if (asset == null) return;
            PlayOriginal(asset.name, scale);
        }
        public void PlayOriginal(string name, float scale = 1, float pitch = 1)
        {
            FmodAudioCore.Check(group.setVolume(binding.volume));
            var sound = FmodAudio.Original(name);
            core.Play(sound, group, false, scale, pitch);
        }
        public void PlayFile(string path, float scale = 1)
        {
            FmodAudioCore.Check(group.setVolume(binding.volume));
            core.Play(FmodAudio.FileClip(path), group, false, scale, 1);
        }
    }
}
