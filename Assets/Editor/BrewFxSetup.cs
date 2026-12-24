using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Menü: Brew The Potion > Effekte einrichten
// Legt die Materialien für Partikel und Kessel-Inhalt in Resources/Fx an (damit sie auch im Build enthalten sind).
public static class BrewFxSetup
{
    const string Folder = "Assets/Resources/Fx";

    [MenuItem("Brew The Potion/Effekte einrichten")]
    public static void Setup()
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/soft.png");
        var importer = AssetImporter.GetAtPath(Folder + "/soft.png") as TextureImporter;
        if (importer != null && (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp))
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/soft.png");
        }

        ParticleMat("ParticleAlpha", tex, false);
        ParticleMat("ParticleAdd", tex, true);

        string liquidPath = Folder + "/Liquid.mat";
        var liquid = AssetDatabase.LoadAssetAtPath<Material>(liquidPath);
        if (liquid == null)
        {
            liquid = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(liquid, liquidPath);
        }
        liquid.SetColor("_BaseColor", new Color(0.35f, 0.42f, 0.3f));
        liquid.SetFloat("_Smoothness", 0.85f);
        liquid.EnableKeyword("_EMISSION"); // der Kessel setzt im Spiel eine Leuchtfarbe
        liquid.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        liquid.SetColor("_EmissionColor", Color.black);
        EditorUtility.SetDirty(liquid);

        AssetDatabase.SaveAssets();
        Debug.Log("Brew The Potion: Effekte eingerichtet.");
    }

    static void ParticleMat(string name, Texture2D tex, bool additive)
    {
        string path = Folder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 2f : 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) mat.EnableKeyword("_BLENDMODE_ADD"); else mat.DisableKeyword("_BLENDMODE_ADD");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
    }
}
