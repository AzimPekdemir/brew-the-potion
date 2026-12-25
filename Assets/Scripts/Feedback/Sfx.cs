using System.Collections.Generic;
using UnityEngine;

// Sounds aus Resources/Audio abspielen: einmalig (3D oder 2D) oder als Schleife.
public static class Sfx
{
    static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

    public static AudioClip Clip(string name)
    {
        if (!cache.TryGetValue(name, out var clip))
        {
            clip = Resources.Load<AudioClip>("Audio/" + name);
            if (clip == null) Debug.LogWarning("Sound fehlt: " + name);
            cache[name] = clip;
        }
        return clip;
    }

    public static void Play(string name, Vector3 position, float volume = 1f, float pitchVariation = 0.08f, float pitch = 1f)
    {
        var src = Create(name, position, null, volume, false);
        if (src == null) return;
        src.pitch = pitch + Random.Range(-pitchVariation, pitchVariation);
        src.Play();
        Object.Destroy(src.gameObject, src.clip.length / src.pitch + 0.1f);
    }

    // Ohne Raumklang, z. B. für Rundenstart oder Strafen
    public static void Play2D(string name, float volume = 1f, float pitch = 1f)
    {
        var src = Create(name, Vector3.zero, null, volume, false);
        if (src == null) return;
        src.spatialBlend = 0f;
        src.pitch = pitch;
        src.Play();
        Object.Destroy(src.gameObject, src.clip.length / pitch + 0.1f);
    }

    public static AudioSource Loop(string name, Transform parent, Vector3 position, float volume)
    {
        var src = Create(name, position, parent, volume, true);
        if (src == null) return null;
        src.time = Random.Range(0f, src.clip.length); // nicht alle Schleifen gleichzeitig
        src.Play();
        return src;
    }

    static AudioSource Create(string name, Vector3 position, Transform parent, float volume, bool loop)
    {
        var clip = Clip(name);
        if (clip == null) return null;
        var go = new GameObject("Sfx_" + name);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = position;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.loop = loop;
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 1.5f;
        src.maxDistance = 18f;
        src.dopplerLevel = 0f;
        return src;
    }
}
