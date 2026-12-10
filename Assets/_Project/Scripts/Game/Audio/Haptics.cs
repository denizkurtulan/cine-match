#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// Short taps on the phone: iOS through UIImpactFeedbackGenerator (Plugins/iOS/Match3Haptics.mm), Android through the
    /// system's predefined tick/click effects (Android 10+). Nothing in the editor. Only checkable on a real device.
    /// </summary>
    public static class Haptics
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void Match3Haptic(int style);
#endif

        public static void Play(HapticKind kind)
        {
            if (kind == HapticKind.None) return;
#if UNITY_IOS && !UNITY_EDITOR
            Match3Haptic((int)kind);
#elif UNITY_ANDROID && !UNITY_EDITOR
            PlayAndroid(kind);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private const int EffectClick = 0, EffectTick = 2, EffectHeavyClick = 5; // android.os.VibrationEffect
        private static AndroidJavaObject vibrator;
        private static int sdk;

        private static void PlayAndroid(HapticKind kind)
        {
            try
            {
                if (vibrator == null)
                {
                    using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        sdk = version.GetStatic<int>("SDK_INT");
                }
                if (sdk >= 29)
                {
                    var effect = kind == HapticKind.Light ? EffectTick : kind == HapticKind.Medium ? EffectClick : EffectHeavyClick;
                    using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var e = effects.CallStatic<AndroidJavaObject>("createPredefined", effect))
                        vibrator.Call("vibrate", e);
                }
                else if (kind == HapticKind.Heavy)
                {
                    Handheld.Vibrate(); // older phones only have the long buzz: keep it for the strongest moments
                }
            }
            catch (AndroidJavaException)
            {
                // no vibrator, or a vendor that refuses the effect: play on without it
            }
        }
#endif
    }
}
