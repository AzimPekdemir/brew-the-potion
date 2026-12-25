using UnityEngine;

// Gespeicherte Einstellungen (PlayerPrefs).
public static class GameSettings
{
    public static float MouseSensitivity
    {
        get => PlayerPrefs.GetFloat("mouseSensitivity", 0.1f);
        set { PlayerPrefs.SetFloat("mouseSensitivity", value); PlayerPrefs.Save(); }
    }

    public static float Volume
    {
        get => PlayerPrefs.GetFloat("volume", 1f);
        set { PlayerPrefs.SetFloat("volume", value); PlayerPrefs.Save(); Apply(); }
    }

    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat("musicVolume", 0.5f);
        set { PlayerPrefs.SetFloat("musicVolume", value); PlayerPrefs.Save(); }
    }

    public static string PlayerName
    {
        get
        {
            string n = PlayerPrefs.GetString("playerName", "");
            if (string.IsNullOrWhiteSpace(n))
            {
                n = "Hexe " + Random.Range(100, 1000);
                PlayerPrefs.SetString("playerName", n);
            }
            return n;
        }
        set { PlayerPrefs.SetString("playerName", value); PlayerPrefs.Save(); }
    }

    // Gewählte Map (0 = Hexenhütte)
    public static int Map
    {
        get => PlayerPrefs.GetInt("map", 0);
        set { PlayerPrefs.SetInt("map", value); PlayerPrefs.Save(); }
    }

    public static string MicDevice
    {
        get => PlayerPrefs.GetString("micDevice", "");
        set { PlayerPrefs.SetString("micDevice", value); PlayerPrefs.Save(); }
    }

    public static void Apply()
    {
        AudioListener.volume = Volume;
        if (VoiceChat.Instance != null) VoiceChat.Instance.ApplyVolume(Volume);
    }
}
