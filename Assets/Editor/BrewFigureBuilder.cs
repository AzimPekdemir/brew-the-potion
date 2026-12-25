using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Menü: Brew The Potion > Figuren einbauen
// Setzt Hexe und Hexenmeister (Assets/BrewHut/figuren.json) als Figuren ins Spieler-Prefab.
public static class BrewFigureBuilder
{
    const string DataPath = "Assets/BrewHut/figuren.json";
    const string PlayerPath = "Assets/Prefabs/Player.prefab";

    [System.Serializable] class FigureData
    {
        public BrewHutBuilder.ModelData[] models;
        public BrewHutBuilder.MaterialData[] materials;
        public Teil[] teile;
        public Variante[] varianten;
        public Karten[] extras;
    }
    [System.Serializable] class Karten { public string material, maske, leuchten; }
    [System.Serializable] class Teil { public string figur, teil, model; public float[] pos; }
    [System.Serializable] class Variante { public string figur; public string[] von, nach; }

    [MenuItem("Brew The Potion/Figuren einbauen")]
    public static void Build()
    {
        if (!File.Exists(DataPath) || !File.Exists(PlayerPath))
        {
            Debug.LogError("Brew The Potion: " + DataPath + " oder das Spieler-Prefab fehlt.");
            return;
        }
        AssetDatabase.Refresh();
        var data = JsonUtility.FromJson<FigureData>(File.ReadAllText(DataPath));
        var hut = new BrewHutBuilder.HutData { models = data.models, materials = data.materials };
        BrewHutBuilder.ImportTextures(hut);
        var materials = BrewHutBuilder.CreateMaterials(hut);
        Glanz(data, materials);
        BrewHutBuilder.ImportModels(hut, materials);

        var root = PrefabUtility.LoadPrefabContents(PlayerPath);
        foreach (var old in new[] { "Body", "Hut", "Nase", "Figuren" }) // Platzhalter und alter Stand
        {
            var t = root.transform.Find(old);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        var group = Child("Figuren", root.transform, Vector3.zero);
        var figures = data.varianten.Select((v, i) => Assemble(data, v, i, group, materials)).ToArray();

        var avatar = root.GetComponent<PlayerAvatar>();
        if (avatar == null) avatar = root.AddComponent<PlayerAvatar>();
        avatar.figuren = figures;
        root.GetComponent<PlayerNetwork>().bodyRenderers = group.GetComponentsInChildren<Renderer>(true);
        for (int i = 1; i < figures.Length; i++) figures[i].root.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Brew The Potion: " + figures.Length + " Figuren ins Spieler-Prefab eingebaut.");
    }

    // Kurzer Bericht: Sind alle Teile da und haben ihre Texturen?
    public static string Check()
    {
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
        var avatar = root != null ? root.GetComponent<PlayerAvatar>() : null;
        if (avatar == null || avatar.figuren == null) return "Figuren: fehlen im Spieler-Prefab\n";
        var log = new System.Text.StringBuilder();
        foreach (var figur in avatar.figuren)
        {
            var renderers = figur.root.GetComponentsInChildren<MeshRenderer>(true);
            var materials = renderers.SelectMany(r => r.sharedMaterials).ToArray();
            int ohne = materials.Count(m => m == null || !m.name.StartsWith("fig_") || m.GetTexture("_BaseMap") == null ||
                                            m.GetTexture("_MetallicGlossMap") == null);
            log.AppendLine("Figur " + figur.root.name + ": " + renderers.Length + " Teile, " + materials.Length +
                           " Materialien, davon " + ohne + " ohne Texturen");
        }
        return log.ToString();
    }

    // Je Material eine Karte für Metall (Rot) und Glätte (Alpha), dazu bei manchen eine Leuchtkarte
    static void Glanz(FigureData data, Dictionary<string, Material> materials)
    {
        if (data.extras == null) return;
        foreach (var e in data.extras)
        {
            if (!materials.TryGetValue(e.material, out var m)) continue;
            var mask = Karte(e.maske, false);
            if (mask != null)
            {
                m.SetTexture("_MetallicGlossMap", mask);
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            var glow = Karte(e.leuchten, true);
            if (glow != null) m.SetTexture("_EmissionMap", glow);
            EditorUtility.SetDirty(m);
        }
    }

    static Texture2D Karte(string file, bool farbe)
    {
        if (string.IsNullOrEmpty(file)) return null;
        var path = "Assets/BrewHut/Textures/" + file;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null)
        {
            Debug.LogWarning("Brew The Potion: Textur fehlt: " + file);
            return null;
        }
        if (imp.sRGBTexture != farbe || imp.anisoLevel != 8 || imp.maxTextureSize != 1024)
        {
            imp.sRGBTexture = farbe;
            imp.anisoLevel = 8;
            imp.maxTextureSize = 1024;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Transform Child(string name, Transform parent, Vector3 position)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = position;
        return t;
    }

    // Eine Figur: Körper mit Kopf und Armen, dazu die Beine; jedes Teil dreht sich um sein Gelenk
    static PlayerAvatar.Figur Assemble(FigureData data, Variante variant, int index, Transform group,
                                       Dictionary<string, Material> materials)
    {
        var parts = data.teile.Where(t => t.figur == variant.figur).ToDictionary(t => t.teil);
        var root = Child(index + "_" + variant.figur, group, Vector3.zero);
        Vector3 Joint(string key) => new Vector3(parts[key].pos[0], parts[key].pos[1], parts[key].pos[2]);

        Transform Add(string key, Transform parent, Vector3 parentJoint)
        {
            var pivot = Child(key, parent, Joint(key) - parentJoint);
            var model = BrewHutBuilder.AddModel(parts[key].model, pivot);
            if (model == null) return pivot;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    int swap = mats[k] != null ? System.Array.IndexOf(variant.von, mats[k].name) : -1;
                    if (swap >= 0) mats[k] = materials[variant.nach[swap]];
                }
                r.sharedMaterials = mats;
            }
            return pivot;
        }

        var body = Add("Koerper", root, Vector3.zero);
        return new PlayerAvatar.Figur
        {
            root = root.gameObject,
            koerper = body,
            ruhe = body.localPosition,
            kopf = Add("Kopf", body, Joint("Koerper")),
            armR = Add("Arm_R", body, Joint("Koerper")),
            armL = Add("Arm_L", body, Joint("Koerper")),
            beinR = Add("Bein_R", root, Vector3.zero),
            beinL = Add("Bein_L", root, Vector3.zero),
        };
    }
}
