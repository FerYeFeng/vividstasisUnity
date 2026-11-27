using System;
using UnityEngine;

namespace VividUnity
{
    public static class FrameRatePolicy
    {
        public static int MobileTarget(int requested, double refreshRate)
        {
            if (requested <= 0 || double.IsNaN(refreshRate) || double.IsInfinity(refreshRate) || refreshRate < 1)
                return requested;
            // Android presents at integer refresh intervals. Pick the closest
            // available cadence rather than letting 120 on 144 Hz fall to 72.
            double ratio = refreshRate / requested;
            double faster = Math.Max(1, Math.Floor(ratio));
            double slower = Math.Max(1, Math.Ceiling(ratio));
            double interval = Math.Abs(refreshRate / faster - requested) <=
                Math.Abs(refreshRate / slower - requested) ? faster : slower;
            return (int)Math.Ceiling(refreshRate / interval);
        }
        public static int Target(int requested)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return MobileTarget(requested, Screen.currentResolution.refreshRateRatio.value);
#else
            return requested;
#endif
        }
        public static void Apply(int requested, bool vsync)
        {
            Application.targetFrameRate = Target(requested);
            QualitySettings.vSyncCount = vsync ? 1 : 0;
        }
    }
}
