using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>Short haptic taps. Android: VibrationEffect; iOS: UIImpactFeedbackGenerator (Plugins/iOS/NeonNative.mm).</summary>
    public static class Haptics
    {
        public enum Kind { Light, Medium, Heavy }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void NeonHaptic(int style);
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _vibrator;
        static int _sdk = -1;
#endif

        public static void Play(Kind kind)
        {
            if (!Settings.Haptics) return;
#if UNITY_IOS && !UNITY_EDITOR
            NeonHaptic((int)kind);
#elif UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (_vibrator == null)
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = version.GetStatic<int>("SDK_INT");
                }
                long ms = kind == Kind.Light ? 12 : kind == Kind.Medium ? 25 : 45;
                int amp = kind == Kind.Light ? 60 : kind == Kind.Medium ? 140 : 255;
                if (_sdk >= 26)
                    using (var fx = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var effect = fx.CallStatic<AndroidJavaObject>("createOneShot", ms, amp))
                        _vibrator.Call("vibrate", effect);
                else _vibrator.Call("vibrate", ms);
            }
            catch (Exception e) { Debug.LogWarning("[Haptics] " + e.Message); }
#endif
        }

        // Never called: makes Unity add the VIBRATE permission to the Android manifest.
        static void KeepPermission() => Handheld.Vibrate();
    }

    /// <summary>Opens the system share sheet with a text (and store link). Desktop: copies it to the clipboard.</summary>
    public static class Share
    {
        public const string StoreLink = "https://play.google.com/store/apps/details?id=com.neonshift.arena";

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void NeonShareText(string text);
#endif

        /// <returns>true if a share sheet opened, false if the text was copied to the clipboard instead.</returns>
        public static bool Text(string text)
        {
            text = text + "\n" + StoreLink;
#if UNITY_IOS && !UNITY_EDITOR
            NeonShareText(text);
            return true;
#elif UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text);
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "Neon Shift"))
                        activity.Call("startActivity", chooser);
                }
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[Share] " + e.Message); }
#endif
            GUIUtility.systemCopyBuffer = text;
            return false;
        }
    }
}
