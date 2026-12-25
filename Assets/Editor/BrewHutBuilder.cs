using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Menü: Brew The Potion > Hütte einrichten
// Stellt die Modelle aus Assets/BrewHut über die Greybox (deren Collider und Stationen bleiben),
// baut Materialien, Licht und Nachbearbeitung und gibt Zutaten und Flaschen ihr Aussehen.
// Nochmal ausführen ersetzt alles Alte.
public static class BrewHutBuilder
{
    const string Folder = "Assets/BrewHut";
    const string ModelFolder = Folder + "/Models";
    const string TextureFolder = Folder + "/Textures";
    const string MaterialFolder = Folder + "/Materials";
    const string DataPath = Folder + "/hut.json";
    const string RootName = "Huette_Optik";
    const string FontPath = "Assets/UI/Fonts/IMFellEnglishSC_400Regular.ttf";
    const string IconFolder = "Assets/Resources/Icons";

    internal static readonly Color Cream = new Color(0.91f, 0.89f, 0.81f);

    // ----- Daten aus hut.json -----
    [Serializable] public class HutData { public ModelData[] models; public MaterialData[] materials; public PlacementData[] placements; public LightData[] lights; public CameraData[] cameras; }
    [Serializable] public class ModelData { public string name; public float[] min; public float[] max; public int tris; public string[] materials; }
    [Serializable] public class MaterialData { public string name, tex, normal, color, tint, emit; public float rough, metal, power, nstrength, alpha; public bool emitTex; }
    [Serializable] public class PlacementData { public string model, kind; public float[] pos; public float rz; public bool front, solid, shadow; }
    [Serializable] public class LightData { public string name; public float[] pos; public string color; public float watts, flicker; public bool shadows, area; }
    [Serializable] public class CameraData { public string name; public float[] pos, target; public float fov; public bool overview; }

    public static HutData LoadData() => File.Exists(DataPath) ? JsonUtility.FromJson<HutData>(File.ReadAllText(DataPath)) : null;

    [MenuItem("Brew The Potion/Hütte einrichten")]
    public static void Build()
    {
        var data = LoadData();
        if (data == null) { Debug.LogError("Brew The Potion: " + DataPath + " fehlt."); return; }
        var greybox = GameObject.Find("Level1_Greybox");
        if (greybox == null) { Debug.LogError("Brew The Potion: Zuerst 'Greybox Level 1 bauen' ausführen."); return; }

        ImportTextures(data);
        var materials = CreateMaterials(data);
        ImportModels(data, materials);

        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(RootName);

        var solids = PlaceModels(data, root);
        HideGreybox(greybox);
        Colliders(root, solids);
        Boards(data, root);
        Lights(data, root, greybox);
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        var textMat = TextMaterial(font);
        Texts(data, root, font, textMat);
        Kettles(root, font, textMat);
        Items();
        LiquidMaterial();
        Ambient();
        PostProcessing(root);
        Cameras();
        BrewMapBuilder.LinkHut();

        var scene = root.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Brew The Potion: Hütte eingerichtet (" + data.placements.Length + " Objekte).");
    }

    // Für die anderen Einrichtungs-Menüs: danach wieder die neue Optik drüberlegen
    public static void ApplyIfPresent()
    {
        if (File.Exists(DataPath)) Build();
    }

    // ---------- Import ----------
    internal static void ImportTextures(HutData data)
    {
        var normals = new HashSet<string>(data.materials.Select(m => m.normal).Where(n => !string.IsNullOrEmpty(n)));
        var files = data.materials.SelectMany(m => new[] { m.tex, m.normal }).Where(n => !string.IsNullOrEmpty(n)).Distinct();
        foreach (var file in files)
        {
            var imp = AssetImporter.GetAtPath(TextureFolder + "/" + file) as TextureImporter;
            if (imp == null) { Debug.LogWarning("Brew The Potion: Textur fehlt: " + file); continue; }
            var type = normals.Contains(file) ? TextureImporterType.NormalMap : TextureImporterType.Default;
            int size = file.StartsWith("himmel") ? 4096 : file.StartsWith("eis_see") ? 2048 : 1024;
            var wrap = file.StartsWith("portal") ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;
            var wrapV = file.StartsWith("himmel") ? TextureWrapMode.Clamp : wrap;
            if (imp.textureType == type && imp.anisoLevel == 8 && imp.maxTextureSize == size &&
                imp.wrapModeU == wrap && imp.wrapModeV == wrapV) continue;
            imp.textureType = type;
            imp.anisoLevel = 8;
            imp.maxTextureSize = size;
            imp.wrapModeU = wrap;
            imp.wrapModeV = wrapV;
            imp.SaveAndReimport();
        }
    }

    internal static Dictionary<string, Material> CreateMaterials(HutData data)
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var flame = Shader.Find("BrewThePotion/Flame");
        var portal = Shader.Find("BrewThePotion/Portal");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var mist = Shader.Find("BrewThePotion/Mist");
        var result = new Dictionary<string, Material>();
        foreach (var d in data.materials)
        {
            bool isFire = d.name.StartsWith("fire");
            bool isSky = d.name.StartsWith("himmel");
            var shader = isFire ? flame : d.name == "portal" ? portal : isSky ? unlit : d.name == "nebel" ? mist : lit;
            var m = GetMaterial(MaterialFolder + "/" + d.name + ".mat", shader);
            if (isFire) SetupFlame(m, d.name);
            else if (d.name == "portal" || isSky) m.SetTexture("_BaseMap", TextureAsset(d.tex));
            else if (d.name == "nebel") m.SetColor("_Color", Hex(d.color, Color.white));
            else SetupLit(m, d);
            if (d.name == "wasser") SetupWater(m);
            if (d.name == "eis_see") SetupIce(m);
            if (isSky)
            {
                m.SetColor("_BaseColor", Color.white * 1.1f);
                m.SetFloat("_Cull", (float)CullMode.Off);
            }
            EditorUtility.SetDirty(m);
            result[d.name] = m;
        }
        return result;
    }

    static Texture2D TextureAsset(string file) =>
        string.IsNullOrEmpty(file) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + file);

    // Farbige Flammen (Turm); "fire" behält die Vorgaben des Shaders
    static void SetupFlame(Material m, string name)
    {
        if (name == "fire_violett") FlameColors(m, "#d9b8ff", "#8c46ff", "#3010b4");
        else if (name == "fire_gruen") FlameColors(m, "#c4ffd2", "#1fe27a", "#045a3e");
    }

    static void FlameColors(Material m, string bottom, string mid, string top)
    {
        m.SetColor("_Bottom", Hex(bottom));
        m.SetColor("_Mid", Hex(mid));
        m.SetColor("_Top", Hex(top));
    }

    internal static Material GetMaterial(string path, Shader shader)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        return m;
    }

    static void SetupLit(Material m, MaterialData d)
    {
        var tex = string.IsNullOrEmpty(d.tex) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + d.tex);
        var normal = string.IsNullOrEmpty(d.normal) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + d.normal);

        var baseColor = tex != null ? Hex(d.tint, Color.white) : Hex(d.color, Color.white);
        if (d.emitTex) baseColor = Color.black; // leuchtet nur (Nachthimmel)
        baseColor.a = d.alpha;
        m.SetColor("_BaseColor", baseColor);
        m.SetTexture("_BaseMap", d.emitTex ? null : tex);

        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", d.nstrength);
        Keyword(m, "_NORMALMAP", normal != null);
        m.SetFloat("_Smoothness", 1f - d.rough);
        m.SetFloat("_Metallic", d.metal);

        bool emissive = d.emitTex || !string.IsNullOrEmpty(d.emit);
        Keyword(m, "_EMISSION", emissive);
        m.globalIlluminationFlags = emissive ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        m.SetTexture("_EmissionMap", d.emitTex ? tex : null);
        var glow = d.emitTex ? Color.white : Hex(d.emit, Color.black);
        m.SetColor("_EmissionColor", emissive ? glow.linear * d.power : Color.black);

        bool twoSided = d.name.StartsWith("leaf") || d.name.StartsWith("flame") || d.name == "web" ||
                        d.name == "curtain" || d.name == "parchment" || d.name == "string";
        m.SetFloat("_Cull", twoSided ? (float)CullMode.Off : (float)CullMode.Back);
        m.doubleSidedGI = twoSided;

        // Durchsichtig (Glas, Spinnweben): wie URP "Transparent / Alpha" mit erhaltenen Glanzlichtern
        bool see = d.alpha < 0.99f;
        m.SetFloat("_Surface", see ? 1f : 0f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 1f);
        m.SetFloat("_SrcBlend", (float)BlendMode.One);
        m.SetFloat("_DstBlend", (float)(see ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)(see ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_ZWrite", see ? 0f : 1f);
        m.SetOverrideTag("RenderType", see ? "Transparent" : "Opaque");
        Keyword(m, "_SURFACE_TYPE_TRANSPARENT", see);
        Keyword(m, "_ALPHAPREMULTIPLY_ON", see);
        m.SetShaderPassEnabled("ShadowCaster", !see);
        m.renderQueue = see ? (int)RenderQueue.Transparent : -1;
    }

    // Moorwasser: Glätte aus dem Alphakanal der Farbtextur (Entengrütze bleibt matt),
    // dazu eine zweite, feinere Wellenlage, die WaterScroll gegen die erste verschiebt
    static void SetupWater(Material m)
    {
        var normal = m.GetTexture("_BumpMap");
        m.SetFloat("_SmoothnessTextureChannel", 1f);
        Keyword(m, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", true);
        m.SetFloat("_Smoothness", 0.93f);
        m.SetFloat("_BumpScale", 0.45f);
        m.SetTexture("_DetailNormalMap", normal);
        m.SetFloat("_DetailNormalMapScale", 0.4f);
        m.SetTextureScale("_DetailAlbedoMap", new Vector2(2f, 2f));
        Keyword(m, "_DETAIL_MULX2", normal != null);
    }

    // Zugefrorener See: blankes Eis spiegelt, Reif bleibt matt (Glätte aus dem Alphakanal der Farbtextur)
    static void SetupIce(Material m)
    {
        m.SetFloat("_SmoothnessTextureChannel", 1f);
        Keyword(m, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", true);
        m.SetFloat("_Smoothness", 0.92f);
    }

    static void Keyword(Material m, string keyword, bool on)
    {
        if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
    }

    internal static Color Hex(string hex, Color fallback = default) =>
        !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;

    internal static void ImportModels(HutData data, Dictionary<string, Material> materials)
    {
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var model in data.models)
            {
                var path = ModelFolder + "/" + model.name + ".fbx";
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) { Debug.LogWarning("Brew The Potion: Modell fehlt: " + path); continue; }

                var map = imp.GetExternalObjectMap();
                bool done = !imp.importCameras && !imp.importLights && !imp.importAnimation &&
                    model.materials.All(n => !materials.ContainsKey(n) ||
                        (map.TryGetValue(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), out var o) && o == materials[n]));
                if (done) continue;

                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importBlendShapes = false;
                imp.addCollider = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                foreach (var name in model.materials)
                    if (materials.TryGetValue(name, out var mat))
                        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
                imp.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
    }

    internal static GameObject AddModel(string model, Transform parent)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + model + ".fbx");
        if (asset == null) { Debug.LogWarning("Brew The Potion: Modell fehlt: " + model); return null; }
        return (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
    }

    // ---------- Raum ----------
    static List<Bounds> PlaceModels(HutData data, GameObject root)
    {
        var group = Child(root, "Modelle");
        var solids = new List<Bounds>();
        var count = new Dictionary<string, int>();
        foreach (var p in data.placements)
        {
            count[p.model] = count.TryGetValue(p.model, out var n) ? n + 1 : 1;
            var holder = Child(group, p.model + "_" + count[p.model]);
            holder.transform.SetPositionAndRotation(V(p.pos), Quaternion.Euler(0f, 180f - p.rz, 0f));
            var model = AddModel(p.model, holder.transform);
            if (model == null) continue;
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (!p.shadow)
                foreach (var r in renderers) r.shadowCastingMode = ShadowCastingMode.Off;
            if (p.solid && renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                solids.Add(b);
            }
        }
        return solids;
    }

    // Die Würfel werden unsichtbar, ihre Collider und Stationen bleiben
    static void HideGreybox(GameObject greybox)
    {
        foreach (var r in greybox.GetComponentsInChildren<MeshRenderer>(true))
            if (r.GetComponent<TextMesh>() == null) r.enabled = false;
        foreach (var t in greybox.GetComponentsInChildren<TextMesh>(true))
            if (t.name.StartsWith("Label_")) t.gameObject.SetActive(false);

        var abgabe = greybox.transform.Find("Stationen/Abgabe");
        if (abgabe != null && abgabe.TryGetComponent<BoxCollider>(out var box))
        {
            // Oberkante auf die sichtbare Theke (0,98 m) legen
            box.center = new Vector3(0f, -0.1f, 0f);
            box.size = new Vector3(1f, 0.8f, 1f);
        }
    }

    static void Colliders(GameObject root, List<Bounds> solids)
    {
        var group = Child(root, "Collider");
        for (int i = 0; i < solids.Count; i++) Box(group, "Deko_" + i, solids[i].center, solids[i].size);
        Box(group, "Decke", new Vector3(0f, 3.1f, 0f), new Vector3(14.6f, 0.2f, 10.6f));
        Box(group, "Fenster_hinten", new Vector3(4.5f, 1.5f, -5.4f), new Vector3(2.4f, 1.6f, 0.1f));
    }

    // Die Bretter liegen 4,5 cm über der Theke: eigene Ablagefläche, damit nichts im Holz steckt
    static void Boards(HutData data, GameObject root)
    {
        var group = root.transform.Find("Collider").gameObject;
        int number = 0;
        foreach (var p in data.placements)
        {
            if (p.model != "Schneidebrett") continue;
            var rotation = Quaternion.Euler(0f, 180f - p.rz, 0f);
            var go = Child(group, "Brett_" + (++number));
            go.transform.SetPositionAndRotation(V(p.pos) + rotation * new Vector3(0.04f, 0.9225f, 0.04f), rotation);
            go.AddComponent<BoxCollider>().size = new Vector3(0.56f, 0.045f, 0.4f);
            go.AddComponent<StationMarker>().type = StationType.Schneidebrett;
        }
    }

    static void Box(GameObject parent, string name, Vector3 center, Vector3 size)
    {
        var go = Child(parent, name);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    static void Lights(HutData data, GameObject root, GameObject greybox)
    {
        var candle = greybox.transform.Find("Kerzenlicht");
        if (candle != null) candle.gameObject.SetActive(false);
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l.type == LightType.Directional && l.GetComponentInParent<GameMap>(true) == null)
                l.gameObject.SetActive(false);

        var group = Child(root, "Licht");
        foreach (var d in data.lights)
        {
            var light = PointLight(group, d.name, V(d.pos), Hex(d.color, Color.white), d.watts / (d.area ? 15f : 39.5f));
            if (d.area)
            {
                // Flächenlichter strahlen nur nach unten, sonst entsteht ein Fleck an der Decke
                light.type = LightType.Spot;
                light.spotAngle = 165f;
                light.innerSpotAngle = 80f;
                light.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            if (d.shadows)
            {
                light.shadows = LightShadows.Soft;
                // Der Setter von URP geht nur im Play-Modus, deshalb direkt ins gespeicherte Feld
                var extra = new SerializedObject(light.GetUniversalAdditionalLightData());
                extra.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue =
                    d.name.StartsWith("Kamin") ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium
                                               : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
                extra.ApplyModifiedPropertiesWithoutUndo();
            }
            if (d.flicker > 0f) light.gameObject.AddComponent<Flicker>().amount = d.flicker;
        }
    }

    internal static Light PointLight(GameObject parent, string name, Vector3 position, Color color, float intensity)
    {
        var go = Child(parent, name);
        go.transform.position = position;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = Mathf.Clamp(10f * Mathf.Sqrt(intensity), 3f, 14f);
        light.shadows = LightShadows.None;
        return light;
    }

    // ---------- Schrift ----------
    internal static Material TextMaterial(Font font)
    {
        var m = GetMaterial(MaterialFolder + "/Schrift3D.mat", Shader.Find("BrewThePotion/Text3D"));
        m.mainTexture = font.material.mainTexture;
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static TextMesh Write(GameObject go, Font font, Material material, string text, float size, Color color)
    {
        var tm = go.GetComponent<TextMesh>();
        if (tm == null) tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        tm.text = text;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.enabled = true;
        var sync = go.GetComponent<FontAtlasSync>();
        if (sync == null) sync = go.AddComponent<FontAtlasSync>();
        sync.font = font;
        sync.material = material;
        EditorUtility.SetDirty(tm);
        return tm;
    }

    static void Texts(HutData data, GameObject root, Font font, Material material)
    {
        var group = Child(root, "Schrift");

        var window = Child(group, "Abgabe");
        window.transform.SetPositionAndRotation(new Vector3(4.5f, 2.2f, -4.87f), Quaternion.Euler(0f, 180f, 0f));
        Write(window, font, material, "ABGABE", 0.022f, Cream);

        foreach (var p in data.placements)
        {
            var front = Quaternion.Euler(0f, 180f - p.rz, 0f) * Vector3.forward;
            if (p.model == "Schild")
            {
                var sign = Child(group, "Muell");
                sign.transform.SetPositionAndRotation(V(p.pos) + front * 0.037f, Quaternion.LookRotation(-front));
                Write(sign, font, material, "Müll", 0.018f, Cream);
            }
            else if (p.model == "Bestelltafel")
            {
                var board = GameObject.Find("Rezepte_Text");
                if (board == null) board = Child(group, "Rezepte_Text");
                board.transform.SetPositionAndRotation(V(p.pos) + front * 0.032f, Quaternion.LookRotation(-front));
                RecipeBoard(board, font, material, 1.42f, 1f, Recipes.Basis);
            }
        }
    }

    // Die Rezepte der Map auf der freien Fläche zwischen den Zetteln: links der Trank, rechts die Zutaten als Bilder
    internal static void RecipeBoard(GameObject board, Font font, Material material, float width, float height, int count)
    {
        // Alten Inhalt weg (früher eine einzige Textfläche auf der Tafel selbst)
        if (board.TryGetComponent<TextMesh>(out var oldText)) Object.DestroyImmediate(oldText);
        if (board.TryGetComponent<FontAtlasSync>(out var oldSync)) Object.DestroyImmediate(oldSync);
        if (board.TryGetComponent<MeshRenderer>(out var oldRenderer)) Object.DestroyImmediate(oldRenderer);
        for (int i = board.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(board.transform.GetChild(i).gameObject);

        float titleHeight = height * 0.15f;
        float row = (height - titleHeight) / count;
        float icon = Mathf.Min(row * 0.95f, width * 0.14f);
        float step = icon * 1.04f;
        float iconsLeft = width / 2f - 3f * step;

        var title = Child(board, "Titel");
        title.transform.localPosition = new Vector3(0f, height / 2f - titleHeight / 2f, 0f);
        Fit(Write(title, font, material, "Rezepte", 0.019f, Cream), width, titleHeight);

        for (int r = 0; r < count; r++)
        {
            var recipe = Recipes.All[r];
            float y = height / 2f - titleHeight - row * (r + 0.5f);
            var name = Child(board, "Trank_" + (r + 1));
            name.transform.localPosition = new Vector3(-width / 2f, y, 0f);
            var text = Write(name, font, material, recipe.name, 0.0135f, Cream);
            text.anchor = TextAnchor.MiddleLeft;
            Fit(text, iconsLeft + width / 2f - icon * 0.2f, row);

            for (int i = 0; i < recipe.codes.Length; i++)
                Picture(board, recipe.codes[i], new Vector3(iconsLeft + step * (i + 0.5f), y, 0f), icon);
        }
    }

    // Schrift verkleinern, falls sie nicht in das Feld passt
    static void Fit(TextMesh text, float width, float height)
    {
        var size = text.GetComponent<MeshRenderer>().localBounds.size;
        if (size.x > 0f && size.y > 0f) text.characterSize *= Mathf.Min(1f, width / size.x, height / size.y);
    }

    static void Picture(GameObject parent, int code, Vector3 local, float size)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = IngredientIcons.Name(code);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = local;
        go.transform.localScale = new Vector3(size, size, 1f);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = IconMaterial(code);
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // Bild und Material zu einer Zutat; das Bild wird dabei passend importiert
    static Material IconMaterial(int code)
    {
        string path = IconFolder + "/" + IngredientIcons.Name(code);
        var imp = AssetImporter.GetAtPath(path + ".png") as TextureImporter;
        if (imp == null) { Debug.LogWarning("Brew The Potion: Bild fehlt: " + path + ".png"); return null; }
        if (!imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp || imp.maxTextureSize != 256 ||
            imp.textureCompression != TextureImporterCompression.CompressedHQ)
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Trilinear;
            imp.maxTextureSize = 256;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }
        var m = GetMaterial(path + ".mat", Shader.Find("BrewThePotion/Icon"));
        m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path + ".png");
        EditorUtility.SetDirty(m);
        return m;
    }

    // Nur die Rezepttafeln aller Maps neu, ohne Hütte und Maps neu aufzubauen
    [MenuItem("Brew The Potion/Rezepttafeln neu aufbauen")]
    public static int RebuildRecipeBoards()
    {
        // Auch die Bilder, die nur am Kessel vorkommen (roh, verbrannt), brauchen ein Material
        foreach (var code in IngredientIcons.Codes) IconMaterial(code);
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        var material = TextMaterial(font);
        int done = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            var size = t.name == "Rezepte_Text" ? new Vector2(1.42f, 1f)
                     : t.name.StartsWith("Turm_Rezepte") ? new Vector2(1.3f, 0.92f)
                     : t.name.StartsWith("Sumpf_Rezepte") || t.name.StartsWith("Eis_Rezepte") ? new Vector2(1.27f, 0.9f)
                     : Vector2.zero;
            if (size == Vector2.zero) continue;
            RecipeBoard(t.gameObject, font, material, size.x, size.y, Recipes.Count(t.GetComponentInParent<GameMap>(true)));
            done++;
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Brew The Potion: " + done + " Rezepttafeln mit Bildern.");
        return done;
    }

    // ---------- Kessel ----------
    static void Kettles(GameObject root, Font font, Material textMat)
    {
        var lights = root.transform.Find("Licht").gameObject;
        foreach (var (name, hex) in new[] { ("Kessel_1", "#cc14a4"), ("Kessel_2", "#1cb83a") })
        {
            var k = GameObject.Find("Level1_Greybox/Stationen/" + name);
            var station = k != null ? k.GetComponent<KesselStation>() : null;
            if (station == null || station.pot == null)
            {
                Debug.LogWarning("Brew The Potion: " + name + " – erst 'Gameplay einrichten' ausführen.");
                continue;
            }
            var color = Hex(hex);
            var feedback = k.GetComponent<KesselFeedback>();
            if (feedback == null) feedback = k.AddComponent<KesselFeedback>();
            feedback.alwaysFilled = true;
            feedback.idleColor = color;
            feedback.liquidHeight = 0.34f;
            feedback.liquidSize = 0.76f;
            feedback.glow = PointLight(lights, name + "_Glut", station.pot.position + Vector3.up * 0.65f, color, 1.2f);
            EditorUtility.SetDirty(feedback);
            if (station.label == null) continue;
            // Tiefer als bisher, damit die Schrift nicht im Wandregal hängt
            station.label.transform.position = station.pot.position + Vector3.up * 0.95f;
            Write(station.label.gameObject, font, textMat, "Kessel 0/3", 0.022f, Cream);
        }
    }

    // ---------- Zutaten und Flaschen ----------
    static void Items()
    {
        ItemPrefab("Pilze", "Item_Pilz", 1.2f, (root, pick) => root.AddComponent<SphereCollider>().radius = 0.105f);

        ItemPrefab("Kraeuter", "Item_Kraut", 1f, (root, pick) =>
        {
            root.AddComponent<BoxCollider>().size = new Vector3(0.28f, 0.095f, 0.15f);
            var chopped = Visual(root, "Item_Kraut_geschnitten", "Visual_geschnitten", 1f);
            chopped.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            chopped.SetActive(false);
            pick.choppedVisual = chopped;
        });

        ItemPrefab("Kristalle", "Item_Kristall", 1f, (root, pick) => root.AddComponent<SphereCollider>().radius = 0.1f);

        ItemPrefab("Flasche", "Item_Flasche", 1.1f, (root, pick) =>
        {
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 0.085f;
            capsule.height = 0.27f;
            var liquid = Visual(root, "Item_Flasche_Inhalt", "Inhalt", 1.1f);
            var renderer = liquid.GetComponentInChildren<MeshRenderer>();
            var m = GetMaterial(MaterialFolder + "/Flascheninhalt.mat", Shader.Find("Universal Render Pipeline/Lit"));
            Emissive(m, 0.85f);
            renderer.sharedMaterial = m;
            renderer.enabled = false;
            root.GetComponent<PotionBottle>().liquid = renderer;
        });
    }

    static void ItemPrefab(string item, string model, float scale, Action<GameObject, Pickupable> extra)
    {
        string path = "Assets/Prefabs/Items/" + item + ".prefab";
        if (!File.Exists(path)) { Debug.LogWarning("Brew The Potion: Prefab fehlt: " + path); return; }
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (var name in new[] { "Visual", "Visual_geschnitten", "Inhalt" })
            {
                var t = root.transform.Find(name);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            if (root.TryGetComponent<MeshRenderer>(out var mr)) Object.DestroyImmediate(mr);
            if (root.TryGetComponent<MeshFilter>(out var mf)) Object.DestroyImmediate(mf);
            foreach (var c in root.GetComponents<Collider>()) Object.DestroyImmediate(c);
            root.transform.localScale = Vector3.one;

            var pick = root.GetComponent<Pickupable>();
            pick.wholeVisual = Visual(root, model, "Visual", scale);
            pick.choppedVisual = null;
            extra(root, pick);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static GameObject Visual(GameObject root, string model, string name, float scale)
    {
        var holder = new GameObject(name);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(holder, root.scene);
        holder.transform.SetParent(root.transform, false);
        holder.transform.localScale = Vector3.one * scale;
        AddModel(model, holder.transform);
        return holder;
    }

    // Glüht erst, wenn das Spiel eine Farbe setzt; das Schlüsselwort muss dafür im Material stehen
    static void Emissive(Material m, float smoothness)
    {
        m.SetFloat("_Smoothness", smoothness);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", Color.black);
        EditorUtility.SetDirty(m);
    }

    static void LiquidMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Fx/Liquid.mat");
        if (m != null) Emissive(m, 0.85f);
    }

    // ---------- Stimmung ----------
    static void Ambient()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("#55465c");
        RenderSettings.ambientEquatorColor = Hex("#46352e");
        RenderSettings.ambientGroundColor = Hex("#2a1e15");
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = ReflectionCube();
        RenderSettings.fog = false;
    }

    // Dunkle, warme Umgebung für Spiegelungen auf Metall und Glas (statt blauem Himmel)
    static Cubemap ReflectionCube()
    {
        string path = Folder + "/Spiegelung.cubemap";
        var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (cube != null) return cube;
        const int size = 16;
        cube = new Cubemap(size, TextureFormat.RGBA32, true);
        for (int face = 0; face < 6; face++)
        {
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float t = (i / size) / (size - 1f);
                pixels[i] = face == (int)CubemapFace.PositiveY ? Hex("#3a2c34")
                          : face == (int)CubemapFace.NegativeY ? Hex("#2a1a10")
                          : Color.Lerp(Hex("#5c3a1e"), Hex("#2a1e24"), t);
            }
            cube.SetPixels(pixels, (CubemapFace)face);
        }
        cube.Apply(true);
        AssetDatabase.CreateAsset(cube, path);
        return cube;
    }

    static void PostProcessing(GameObject root)
    {
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (v.gameObject.name == "Global Volume") v.gameObject.SetActive(false);

        string path = Folder + "/HuetteProfile.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = Effect<Bloom>(profile);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.8f);
        bloom.scatter.Override(0.65f);
        Effect<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
        var color = Effect<ColorAdjustments>(profile);
        color.postExposure.Override(0.1f);
        color.contrast.Override(8f);
        color.saturation.Override(6f);
        var vignette = Effect<Vignette>(profile);
        vignette.intensity.Override(0.24f);
        vignette.smoothness.Override(0.5f);
        EditorUtility.SetDirty(profile);

        var volume = Child(root, "Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;
    }

    internal static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var c = profile.Add<T>(false);
        c.name = typeof(T).Name;
        c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    // ---------- Kameras ----------
    static void Cameras()
    {
        const string playerPath = "Assets/Prefabs/Player.prefab";
        var player = PrefabUtility.LoadPrefabContents(playerPath);
        foreach (var cam in player.GetComponentsInChildren<Camera>(true)) Dress(cam);
        PrefabUtility.SaveAsPrefabAsset(player, playerPath);
        PrefabUtility.UnloadPrefabContents(player);

        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Dress(cam);
            if (cam.gameObject.name != "LobbyCamera") continue;
            // Menü-Hintergrund: Blick auf die Kessel, links bleibt Platz für das Menü
            var from = new Vector3(0.9f, 1.9f, 0f);
            var to = new Vector3(-1.5f, 0.85f, -4.6f);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            cam.fieldOfView = 55f;
            EditorUtility.SetDirty(cam.transform);
        }
    }

    public static void Dress(Camera cam)
    {
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.05f, 0.06f);
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        EditorUtility.SetDirty(cam);
        EditorUtility.SetDirty(data);
    }

    // ---------- Helfer ----------
    internal static GameObject Child(GameObject parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go;
    }

    public static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

    // ---------- Kontrolle ----------
    // Vergleicht die importierten Modelle mit den Maßen aus Blender
    public static string Check()
    {
        var data = LoadData();
        var root = GameObject.Find(RootName);
        if (data == null || root == null) return "nicht aufgebaut";
        var report = new StringBuilder();
        var models = data.models.ToDictionary(m => m.name);
        var count = new Dictionary<string, int>();
        float worst = 0f;
        string worstName = "";
        long triangles = 0;
        var foreign = new HashSet<string>();
        foreach (var p in data.placements)
        {
            count[p.model] = count.TryGetValue(p.model, out var n) ? n + 1 : 1;
            var holder = root.transform.Find("Modelle/" + p.model + "_" + count[p.model]);
            var renderers = holder != null ? holder.GetComponentsInChildren<MeshRenderer>() : new MeshRenderer[0];
            if (renderers.Length == 0) { report.AppendLine("leer: " + p.model); continue; }
            var actual = renderers[0].bounds;
            foreach (var r in renderers)
            {
                actual.Encapsulate(r.bounds);
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int s = 0; s < mesh.subMeshCount; s++) triangles += mesh.GetIndexCount(s) / 3;
                foreach (var m in r.sharedMaterials)
                    if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(MaterialFolder))
                        foreign.Add(p.model + ":" + (m == null ? "leer" : m.name));
            }
            var model = models[p.model];
            var rotation = Quaternion.Euler(0f, 180f - p.rz, 0f);
            var expected = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) == 0 ? model.min[0] : model.max[0];
                float y = (i & 2) == 0 ? model.min[1] : model.max[1];
                float z = (i & 4) == 0 ? model.min[2] : model.max[2];
                var corner = V(p.pos) + rotation * new Vector3(-x, z, -y);
                if (i == 0) expected = new Bounds(corner, Vector3.zero); else expected.Encapsulate(corner);
            }
            float off = Mathf.Max((actual.min - expected.min).magnitude, (actual.max - expected.max).magnitude);
            if (off > worst) { worst = off; worstName = p.model + " soll " + expected.min + expected.max + " ist " + actual.min + actual.max; }
        }
        report.AppendLine("Objekte " + data.placements.Length + ", Dreiecke " + triangles);
        report.AppendLine("größte Abweichung " + worst.ToString("0.000") + " m " + (worst > 0.02f ? worstName : ""));
        report.AppendLine("fremde Materialien: " + (foreign.Count == 0 ? "keine" : string.Join(", ", foreign.Take(20))));
        foreach (var item in new[] { "Pilze", "Kraeuter", "Kristalle", "Flasche" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Items/" + item + ".prefab");
            var rs = prefab.GetComponentsInChildren<MeshRenderer>(true);
            var text = item + ": " + rs.Length + " Renderer";
            foreach (var r in rs)
                text += " | " + r.transform.parent.name + " " + r.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            var no = new SerializedObject(prefab.GetComponent<NetworkObject>()).FindProperty("GlobalObjectIdHash");
            report.AppendLine(text + " | Hash " + (no != null ? no.uintValue.ToString() : "?"));
        }
        return report.ToString();
    }
}
