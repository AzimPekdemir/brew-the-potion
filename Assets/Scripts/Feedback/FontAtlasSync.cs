using UnityEngine;

// Hält das Text-Material auf der aktuellen Schrift-Textur (dynamische Schriften bauen ihre Textur neu).
[ExecuteAlways]
public class FontAtlasSync : MonoBehaviour
{
    public Font font;
    public Material material;

    void OnEnable()
    {
        Font.textureRebuilt += Rebuilt;
        Rebuilt(font);
    }

    void OnDisable() => Font.textureRebuilt -= Rebuilt;

    void Rebuilt(Font changed)
    {
        if (changed != font || font == null || material == null || font.material == null) return;
        if (material.mainTexture != font.material.mainTexture) material.mainTexture = font.material.mainTexture;
    }
}
