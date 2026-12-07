using UnityEngine;

/*
 * The player's settings: music volume, sound effects volume, and vibration on/off
 * Saved on the phone with PlayerPrefs (separate from the game save, so resetting the save doesn't reset these)
 * Anything can read them:  GameSettings.MusicVolume, GameSettings.SoundVolume, GameSettings.Haptics
 * Anything can buzz the phone:  GameSettings.Vibrate()  - does nothing if the player turned vibration off
*/

public static class GameSettings
{
    private const string MusicKey = "settings_music";
    private const string SoundKey = "settings_sound";
    private const string HapticsKey = "settings_haptics";

    // Runs whenever a setting changes, so the AudioManager can update the music straight away
    public static event System.Action Changed;

    // 0 to 1. Starts at full (the AudioManager's own volumes are multiplied by this)
    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicKey, 1f);
        set { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); Save(); }
    }

    public static float SoundVolume
    {
        get => PlayerPrefs.GetFloat(SoundKey, 1f);
        set { PlayerPrefs.SetFloat(SoundKey, Mathf.Clamp01(value)); Save(); }
    }

    public static bool Haptics
    {
        get => PlayerPrefs.GetInt(HapticsKey, 1) == 1;
        set { PlayerPrefs.SetInt(HapticsKey, value ? 1 : 0); Save(); }
    }

    private static void Save()
    {
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // A short buzz on phones - Nothing happens in the Editor or on PC
    public static void Vibrate()
    {
        if (!Haptics) return;
#if UNITY_ANDROID || UNITY_IOS
        Handheld.Vibrate();
#endif
    }
}