using UnityEngine;

// Trank-Strafen für den eigenen Spieler. Strafen stapeln sich nicht, sie werden nur verlängert.
public class PlayerEffects : MonoBehaviour
{
    const float TinyHeight = 0.7f, DarkFade = 0.6f;

    FirstPersonController fpc;
    PlayerAvatar avatar;
    float slowUntil, drunkUntil, hopUntil, invertUntil, darkUntil, tinyUntil, shakeUntil;
    float darkness;

    void Awake()
    {
        fpc = GetComponent<FirstPersonController>();
        avatar = GetComponent<PlayerAvatar>();
    }

    // Wie dunkel die Sicht gerade ist (0 bis 1), für die Anzeige
    public float Darkness => darkness;

    public void Apply(PenaltyEffect effect, float duration)
    {
        float until = Time.time + duration;
        switch (effect)
        {
            case PenaltyEffect.Langsamkeit: slowUntil = Mathf.Max(slowUntil, until); break;
            case PenaltyEffect.Betrunken: drunkUntil = Mathf.Max(drunkUntil, until); break;
            case PenaltyEffect.Huepfen: hopUntil = Mathf.Max(hopUntil, until); break;
            case PenaltyEffect.Stumm: if (VoiceChat.Instance != null) VoiceChat.Instance.ForceMute(duration); break;
            case PenaltyEffect.Verdreht: invertUntil = Mathf.Max(invertUntil, until); break;
            case PenaltyEffect.Dunkel: darkUntil = Mathf.Max(darkUntil, until); break;
            case PenaltyEffect.Winzig: tinyUntil = Mathf.Max(tinyUntil, until); break;
        }
    }

    // Kurzes Wackeln der Sicht, z. B. wenn ein Eiszapfen trifft
    public void Shake(float duration) => shakeUntil = Mathf.Max(shakeUntil, Time.time + duration);

    void Update()
    {
        float now = Time.time;
        darkness = Mathf.MoveTowards(darkness, now < darkUntil ? 1f : 0f, Time.deltaTime / DarkFade);
        if (fpc == null) return;
        fpc.speedMultiplier = now < slowUntil ? 0.45f : 1f;

        bool drunk = now < drunkUntil;
        float shake = now < shakeUntil ? Mathf.Sin(now * 55f) * 4f * Mathf.Clamp01((shakeUntil - now) / 0.4f) : 0f;
        fpc.cameraRoll = (drunk ? Mathf.Sin(now * 1.7f) * 12f : 0f) + shake;
        fpc.inputDrift = drunk ? new Vector2(Mathf.Sin(now * 1.3f), Mathf.Cos(now * 0.9f)) * 0.6f : Vector2.zero;

        fpc.autoJump = now < hopUntil;
        fpc.inverted = now < invertUntil;

        bool tiny = now < tinyUntil;
        fpc.heightFactor = tiny ? TinyHeight : 1f;
        if (avatar != null) avatar.SetTiny(tiny);
    }

    public string ActiveText
    {
        get
        {
            float now = Time.time;
            string t = "";
            void Add(string name, float until)
            {
                if (now < until) t += $"{name} {Mathf.CeilToInt(until - now)} s    ";
            }
            Add("Langsam", slowUntil);
            Add("Betrunken", drunkUntil);
            Add("Hüpfen", hopUntil);
            Add("Verdreht", invertUntil);
            Add("Finsternis", darkUntil);
            Add("Winzig", tinyUntil);
            return t.TrimEnd();
        }
    }
}
