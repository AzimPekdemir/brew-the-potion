using UnityEngine;

// Trank-Strafen für den eigenen Spieler. Strafen stapeln sich nicht, sie werden nur verlängert.
public class PlayerEffects : MonoBehaviour
{
    FirstPersonController fpc;
    float slowUntil, drunkUntil, hopUntil;

    void Awake() => fpc = GetComponent<FirstPersonController>();

    public void Apply(PenaltyEffect effect, float duration)
    {
        float until = Time.time + duration;
        switch (effect)
        {
            case PenaltyEffect.Langsamkeit: slowUntil = Mathf.Max(slowUntil, until); break;
            case PenaltyEffect.Betrunken: drunkUntil = Mathf.Max(drunkUntil, until); break;
            case PenaltyEffect.Huepfen: hopUntil = Mathf.Max(hopUntil, until); break;
            case PenaltyEffect.Stumm: if (VoiceChat.Instance != null) VoiceChat.Instance.ForceMute(duration); break;
        }
    }

    void Update()
    {
        if (fpc == null) return;
        float now = Time.time;
        fpc.speedMultiplier = now < slowUntil ? 0.45f : 1f;

        bool drunk = now < drunkUntil;
        fpc.cameraRoll = drunk ? Mathf.Sin(now * 1.7f) * 12f : 0f;
        fpc.inputDrift = drunk ? new Vector2(Mathf.Sin(now * 1.3f), Mathf.Cos(now * 0.9f)) * 0.6f : Vector2.zero;

        fpc.autoJump = now < hopUntil;
    }

    public string ActiveText
    {
        get
        {
            float now = Time.time;
            string t = "";
            if (now < slowUntil) t += $"Langsam {Mathf.CeilToInt(slowUntil - now)} s    ";
            if (now < drunkUntil) t += $"Betrunken {Mathf.CeilToInt(drunkUntil - now)} s    ";
            if (now < hopUntil) t += $"Hüpfen {Mathf.CeilToInt(hopUntil - now)} s";
            return t.TrimEnd();
        }
    }
}
