using UnityEngine;

// Hintergrundmusik: ruhig im Menü, vor und nach der Runde, beschwingt während der Runde und schneller in den
// letzten 30 Sekunden. Wird leiser, solange ein Mitspieler spricht. Regler: GameSettings.MusicVolume.
public class Music : MonoBehaviour
{
    const float Gain = 0.5f, FadeSeconds = 1.2f, DuckTo = 0.45f, HurrySeconds = 30f;
    static readonly string[] Names = { "musik_menue", "musik_runde", "musik_hektik" };

    readonly AudioSource[] sources = new AudioSource[3];
    readonly float[] levels = new float[3];
    float duck = 1f, nextVoiceCheck;
    bool speaking;

    void Awake()
    {
        for (int i = 0; i < Names.Length; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = Sfx.Clip(Names[i]);
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.priority = 0; // nie zugunsten von Geräuschen abschalten
            sources[i] = src;
        }
    }

    void Update()
    {
        var gm = GameManager.Instance;
        int wanted = 0;
        if (gm != null && gm.IsSpawned && gm.phase.Value == GameManager.Phase.Laeuft)
            wanted = gm.roundEnd.Value - gm.Now <= HurrySeconds ? 2 : 1;

        if (Time.unscaledTime >= nextVoiceCheck)
        {
            nextVoiceCheck = Time.unscaledTime + 0.25f;
            speaking = SomeoneElseSpeaks();
        }
        float dt = Time.unscaledDeltaTime;
        duck = Mathf.MoveTowards(duck, speaking ? DuckTo : 1f, dt * 2.5f);
        float volume = GameSettings.MusicVolume * Gain * duck;

        for (int i = 0; i < sources.Length; i++)
        {
            var src = sources[i];
            if (src == null || src.clip == null) continue;
            if (i == wanted && !src.isPlaying)
            {
                src.time = 0f; // Rundenmusik beginnt jedes Mal von vorn
                src.Play();
            }
            levels[i] = Mathf.MoveTowards(levels[i], i == wanted ? 1f : 0f, dt / FadeSeconds);
            src.volume = levels[i] * volume;
            if (i != wanted && levels[i] <= 0f && src.isPlaying) src.Stop();
        }
    }

    static bool SomeoneElseSpeaks()
    {
        var voice = VoiceChat.Instance;
        var gm = GameManager.Instance;
        if (voice == null || gm == null || !gm.IsSpawned) return false;
        foreach (var player in FindObjectsByType<PlayerNetwork>(FindObjectsSortMode.None))
            if (player.IsSpawned && !player.IsOwner && voice.IsSpeaking(player.voiceId.Value.ToString())) return true;
        return false;
    }
}
