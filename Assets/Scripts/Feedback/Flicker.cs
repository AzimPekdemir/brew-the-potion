using UnityEngine;

// Lässt Kerzen- und Feuerlicht leicht flackern.
[RequireComponent(typeof(Light))]
public class Flicker : MonoBehaviour
{
    public float amount = 0.12f;
    public float speed = 6f;

    Light source;
    float baseIntensity, seed;

    void Awake()
    {
        source = GetComponent<Light>();
        baseIntensity = source.intensity;
        seed = Random.value * 100f;
    }

    void Update() => source.intensity = baseIntensity * (1f + amount * 2f * (Mathf.PerlinNoise(seed, Time.time * speed) - 0.5f));
}
