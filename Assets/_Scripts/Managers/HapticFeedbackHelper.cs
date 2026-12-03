using UnityEngine;

/// <summary>
/// Helper per la gestione del feedback aptico su dispositivi mobili (Android / iOS).
/// Esegue un impulso tattile secco e mirato (evitando vibrazioni prolungate e fastidiose).
/// </summary>
public static class HapticFeedbackHelper
{
    public static void TriggerImpactPulse(long durationMs = 40, int amplitude = 180)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var vibrator = currentActivity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
            {
                if (vibrator != null && vibrator.Call<bool>("hasVibrator"))
                {
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    {
                        int sdkInt = version.GetStatic<int>("SDK_INT");
                        if (sdkInt >= 26) // Android 8.0+ (Oreo) supporta VibrationEffect
                        {
                            using (var vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                            {
                                int safeAmp = Mathf.Clamp(amplitude, 1, 255);
                                using (var effect = vibrationEffectClass.CallStatic<AndroidJavaObject>("createOneShot", durationMs, safeAmp))
                                {
                                    vibrator.Call("vibrate", effect);
                                    return;
                                }
                            }
                        }
                        else
                        {
                            vibrator.Call("vibrate", durationMs);
                            return;
                        }
                    }
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[HapticFeedbackHelper] Fallback a Handheld.Vibrate(): {ex.Message}");
        }
#endif

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }
}
