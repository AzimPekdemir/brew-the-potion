using UnityEngine;

// Lässt das Moorwasser langsam ziehen: Grundmuster und feine Wellen in verschiedene Richtungen
public class WaterScroll : MonoBehaviour
{
    public Vector2 drift = new Vector2(0.006f, 0.004f);    // Kacheln pro Sekunde
    public Vector2 ripple = new Vector2(-0.022f, 0.017f);

    Material material;

    void Awake()
    {
        var surface = GetComponentInChildren<Renderer>();
        if (surface == null) enabled = false;
        else material = surface.material; // eigene Kopie, die Datei bleibt unverändert
    }

    void Update()
    {
        material.SetTextureOffset("_BaseMap", drift * Time.time);
        material.SetTextureOffset("_DetailAlbedoMap", ripple * Time.time);
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
