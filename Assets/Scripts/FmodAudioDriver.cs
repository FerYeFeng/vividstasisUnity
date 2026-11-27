using UnityEngine;

namespace VividUnity
{
    [DefaultExecutionOrder(-10000)]
    public sealed class FmodAudioDriver : MonoBehaviour
    {
        FmodAudioCore owner;
        internal void Bind(FmodAudioCore value) => owner = value;
        void Update() => FmodAudio.Update();
        void OnApplicationQuit() => FmodAudio.Shutdown(owner);
        void OnDestroy() => FmodAudio.Shutdown(owner);
    }
}
