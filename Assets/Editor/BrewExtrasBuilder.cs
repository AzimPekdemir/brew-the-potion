using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Menü: Brew The Potion > Kunden und Chaos einbauen
// Macht aus Assets/BrewHut/kunden.json und chaos.json die Prefabs in Resources (Kunden, Katze, Eiszapfen)
// und stellt die Bilder der Sprechblasen und die Musik richtig ein. Nochmal ausführen ersetzt alles.
public static class BrewExtrasBuilder
{
    const string CustomersData = "Assets/BrewHut/kunden.json";
    const string ChaosData = "Assets/BrewHut/chaos.json";
    const string CustomersFolder = "Assets/Resources/Customers";
    const string ChaosFolder = "Assets/Resources/Chaos";
    const string AudioFolder = "Assets/Resources/Audio";

    [System.Serializable] class ExtraData
    {
        public BrewHutBuilder.ModelData[] models;
        public BrewHutBuilder.MaterialData[] materials;
        public Teil[] teile;
        public string[] namen;
    }
    [System.Serializable] class Teil { public string figur, teil, model; public float[] pos; }

    static readonly string[] Textures = { "blase", "trank", "flasche", "balken" };
    static readonly string[] Tracks = { "musik_menue", "musik_runde", "musik_hektik" };

    [MenuItem("Brew The Potion/Kunden und Chaos einbauen")]
    public static void Build()
    {
        if (!File.Exists(CustomersData) || !File.Exists(ChaosData))
        {
            Debug.LogError("Brew The Potion: " + CustomersData + " oder " + ChaosData + " fehlt.");
            return;
        }
        AssetDatabase.Refresh();
        EnsureFolder(CustomersFolder);
        EnsureFolder(ChaosFolder);

        var customers = Load(CustomersData);
        for (int i = 0; i < customers.namen.Length; i++)
        {
            var parts = customers.teile.Where(t => t.figur == customers.namen[i]).ToDictionary(t => t.teil);
            var root = new GameObject("Kunde_" + i);
            var body = Add(parts, "Koerper", root.transform, Vector3.zero);
            var joint = Joint(parts["Koerper"]);
            Add(parts, "Kopf", body, joint);
            Add(parts, "Arm_R", body, joint);
            Add(parts, "Arm_L", body, joint);
            Save(root, CustomersFolder + "/Kunde_" + i + ".prefab");
        }

        var chaos = Load(ChaosData);
        var catParts = chaos.teile.ToDictionary(t => t.teil);
        var cat = new GameObject("Katze");
        var catBody = Add(catParts, "Koerper", cat.transform, Vector3.zero);
        Add(catParts, "Kopf", catBody, Joint(catParts["Koerper"]));
        Add(catParts, "Schwanz", catBody, Joint(catParts["Koerper"]));
        foreach (var leg in new[] { "Bein_VR", "Bein_VL", "Bein_HR", "Bein_HL" }) Add(catParts, leg, cat.transform, Vector3.zero);
        Save(cat, ChaosFolder + "/Katze.prefab");

        var icicle = new GameObject("Eiszapfen");
        BrewHutBuilder.AddModel("Eiszapfen", icicle.transform);
        Save(icicle, ChaosFolder + "/Eiszapfen.prefab");

        foreach (var name in Textures) ImportPicture(CustomersFolder + "/" + name + ".png");
        foreach (var name in Tracks) ImportMusic(AudioFolder + "/" + name + ".ogg");
        AssetDatabase.SaveAssets();
        Debug.Log("Brew The Potion: " + customers.namen.Length + " Kunden, Katze, Eiszapfen und Musik eingebaut.");
    }

    // Texturen, Materialien und Modelle wie bei den Maps importieren
    static ExtraData Load(string path)
    {
        var data = JsonUtility.FromJson<ExtraData>(File.ReadAllText(path));
        var hut = new BrewHutBuilder.HutData { models = data.models, materials = data.materials };
        BrewHutBuilder.ImportTextures(hut);
        var materials = BrewHutBuilder.CreateMaterials(hut);
        BrewHutBuilder.ImportModels(hut, materials);
        return data;
    }

    static Vector3 Joint(Teil part) => new Vector3(part.pos[0], part.pos[1], part.pos[2]);

    // Ein Teil: Drehpunkt am Gelenk, das Modell hängt darunter
    static Transform Add(Dictionary<string, Teil> parts, string key, Transform parent, Vector3 parentJoint)
    {
        var pivot = new GameObject(key).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = Joint(parts[key]) - parentJoint;
        BrewHutBuilder.AddModel(parts[key].model, pivot);
        return pivot;
    }

    static void Save(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    static void EnsureFolder(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
    }

    static void ImportPicture(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogWarning("Brew The Potion: Bild fehlt: " + path); return; }
        if (imp.alphaIsTransparency && imp.wrapMode == TextureWrapMode.Clamp && imp.maxTextureSize == 256 &&
            imp.textureCompression == TextureImporterCompression.CompressedHQ) return;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.filterMode = FilterMode.Trilinear;
        imp.maxTextureSize = 256;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
    }

    // Lange Stücke bleiben komprimiert im Speicher
    static void ImportMusic(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as AudioImporter;
        if (imp == null) { Debug.LogWarning("Brew The Potion: Musik fehlt: " + path); return; }
        var settings = imp.defaultSampleSettings;
        if (settings.loadType == AudioClipLoadType.CompressedInMemory) return;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.7f;
        imp.defaultSampleSettings = settings;
        imp.SaveAndReimport();
    }

    // ---------- Kontrolle ----------
    public static string Check()
    {
        var report = new StringBuilder();
        var names = new List<string> { CustomersFolder + "/Kunde_0", CustomersFolder + "/Kunde_1", CustomersFolder + "/Kunde_2",
                                       CustomersFolder + "/Kunde_3", ChaosFolder + "/Katze", ChaosFolder + "/Eiszapfen" };
        foreach (var name in names)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(name + ".prefab");
            if (prefab == null) { report.AppendLine("FEHLER: " + name + " fehlt"); continue; }
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds();
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            report.AppendLine(Path.GetFileName(name) + ": " + renderers.Length + " Teile, " +
                              bounds.size.x.ToString("0.00") + " x " + bounds.size.y.ToString("0.00") + " x " +
                              bounds.size.z.ToString("0.00") + " m");
        }
        foreach (var name in Textures)
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(CustomersFolder + "/" + name + ".png") == null)
                report.AppendLine("FEHLER: Bild " + name + " fehlt");
        int clips = Tracks.Count(n => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "/" + n + ".ogg") != null);
        report.AppendLine("Musikstücke: " + clips + " von " + Tracks.Length);
        return report.ToString();
    }
}
