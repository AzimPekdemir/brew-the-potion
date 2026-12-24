using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using static BrewHutBuilder;

// Menü: Brew The Potion > Maps einrichten
// Jede Map ist ein Objekt mit GameMap. Die Hütte bleibt, wie sie ist; der Portal-Turm wird aus
// Assets/BrewHut/turm.json daneben gebaut. Nochmal ausführen ersetzt alles.
public static class BrewMapBuilder
{
    const string Folder = "Assets/BrewHut";
    const string DataPath = Folder + "/turm.json";
    const string HutName = "Map_Huette";
    const string TowerName = "Map_Turm";
    const string FontPath = "Assets/UI/Fonts/IMFellEnglishSC_400Regular.ttf";

    // ----- Daten aus turm.json (Positionen relativ zur Turmmitte) -----
    [Serializable] public class TowerData
    {
        public string title, hint, soloHint;
        public float[] origin;
        public RuleData rules;
        public BoxData[] stations, blockers;
        public BoxData barrier;
        public KettleData[] kettles;
        public PortalData[] portals;
        public SpawnData[] spawns;
        public LampData[] lights;
        public TextData[] texts;
        public LobbyData lobby;
        public AmbientData ambient;
        public BrewHutBuilder.ModelData[] models;
        public BrewHutBuilder.MaterialData[] materials;
        public ObjectData[] placements;
    }
    [Serializable] public class RuleData { public float roundDuration, orderDuration; public int maxOrders, target; }
    [Serializable] public class BoxData { public string name, type, zutat; public float[] center, size; public float yaw; }
    [Serializable] public class KettleData { public string name, color; public float[] pos; }
    [Serializable] public class PortalData { public string name; public float[] pos; public float yaw; }
    [Serializable] public class SpawnData { public float[] pos; public float yaw; }
    [Serializable] public class LampData { public string name, type, color; public float[] pos, dir; public float intensity, flicker; public bool shadows; }
    [Serializable] public class TextData { public string name, kind, text; public float[] pos, facing; public float width, height; }
    [Serializable] public class LobbyData { public float[] pos, target; public float fov; }
    [Serializable] public class AmbientData { public string sky, equator, ground; }
    [Serializable] public class ObjectData { public string model; public float[] pos; public float rotY, scale; public bool shadow, floating; }

    static TowerData LoadTower() => File.Exists(DataPath) ? JsonUtility.FromJson<TowerData>(File.ReadAllText(DataPath)) : null;

    [MenuItem("Brew The Potion/Maps einrichten")]
    public static void Build()
    {
        var data = LoadTower();
        if (data == null) { Debug.LogError("Brew The Potion: " + DataPath + " fehlt."); return; }
        // Falls im Editor gerade eine andere Map gezeigt wird: erst wieder die Hütte zeigen
        Maps.Refresh();
        Maps.Apply(0);
        if (GameObject.Find("Level1_Greybox") == null || GameObject.Find("Huette_Optik") == null)
        {
            Debug.LogError("Brew The Potion: Zuerst 'Hütte einrichten' ausführen.");
            return;
        }

        BuildHut();
        BuildTower(data);
        Maps.Refresh();
        Maps.Apply(0); // gespeichert wird mit sichtbarer Hütte, der Turm wird erst bei Auswahl gezeigt

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        RefreshNetworkIds();
        Debug.Log("Brew The Potion: Maps eingerichtet (Hexenhütte und " + data.title + ").");
    }

    // ---------- Hexenhütte ----------
    static void BuildHut()
    {
        var old = GameObject.Find(HutName);
        if (old != null) Object.DestroyImmediate(old);
        var map = new GameObject(HutName).AddComponent<GameMap>();
        map.order = 0;
        map.title = "Hexenhütte";
        map.hint = "Alle in einem Raum: Reicht euch die Zutaten über die Kücheninsel.";
        map.soloHint = "";
        map.roundDuration = 180f;
        map.orderDuration = 60f;
        map.maxOrders = 4;
        map.target = 10;
        map.ambientSky = Hex("#55465c");
        map.ambientEquator = Hex("#46352e");
        map.ambientGround = Hex("#2a1e15");
        map.reflection = AssetDatabase.LoadAssetAtPath<Cubemap>(Folder + "/Spiegelung.cubemap");
        map.lobbyPosition = new Vector3(0.9f, 1.9f, 0f);
        map.lobbyTarget = new Vector3(-1.5f, 0.85f, -4.6f);
        map.lobbyFov = 55f;
        LinkHut();
    }

    // Auch von "Hütte einrichten" aufgerufen: dort werden Optik und Greybox neu angelegt
    public static void LinkHut()
    {
        var go = GameObject.Find(HutName);
        var map = go != null ? go.GetComponent<GameMap>() : null;
        var greybox = GameObject.Find("Level1_Greybox");
        if (map == null || greybox == null) return;

        var spawns = greybox.transform.Find("Spawns");
        var positions = new[] { new Vector3(0f, 0f, 2.5f), new Vector3(0f, 0f, -2.5f), new Vector3(2f, 0f, 2.5f), new Vector3(2f, 0f, -2.5f) };
        var points = new List<Transform>();
        for (int i = 0; i < positions.Length; i++)
        {
            string name = "SpawnPoint_" + (i + 1);
            var point = spawns.Find(name);
            if (point == null)
            {
                point = new GameObject(name).transform;
                point.SetParent(spawns, false);
                point.position = positions[i];
            }
            point.rotation = Quaternion.Euler(0f, point.position.z >= 0f ? 180f : 0f, 0f); // Blick zur Kücheninsel
            points.Add(point);
        }
        map.spawnPoints = points.ToArray();

        var delivery = greybox.transform.Find("Stationen/Abgabe");
        map.delivery = delivery != null ? delivery.GetComponent<Collider>() : null;
        var look = GameObject.Find("Huette_Optik");
        map.visuals = look != null ? new[] { look } : new GameObject[0];
        EditorUtility.SetDirty(map);
    }

    // ---------- Portal-Turm ----------
    static void BuildTower(TowerData data)
    {
        var old = GameObject.Find(TowerName);
        if (old != null) Object.DestroyImmediate(old);

        var assets = new BrewHutBuilder.HutData { models = data.models, materials = data.materials };
        ImportTextures(assets);
        var materials = CreateMaterials(assets);
        ImportModels(assets, materials);

        var root = new GameObject(TowerName);
        root.transform.position = V(data.origin);
        var map = root.AddComponent<GameMap>();
        var look = Child(root, "Optik");       // nur sichtbar, wenn der Turm gewählt ist
        var logic = Child(root, "Logik");      // Collider und Stationen, immer da

        Place(data, look);

        // Stationen
        var stations = Child(logic, "Stationen");
        foreach (var s in data.stations)
        {
            var go = Box(stations, s);
            var marker = go.AddComponent<StationMarker>();
            marker.type = (StationType)Enum.Parse(typeof(StationType), s.type);
            marker.zutat = s.zutat;
            if (marker.type == StationType.Abgabe) map.delivery = go.GetComponent<Collider>();
        }

        var walls = Child(logic, "Waende");
        foreach (var b in data.blockers) Box(walls, b);
        Box(walls, data.barrier);
        Shimmer(data.barrier, look);
        Portals(data, logic);

        // Startpunkte
        var spawns = Child(logic, "Spawns");
        var points = new List<Transform>();
        for (int i = 0; i < data.spawns.Length; i++)
        {
            var go = Child(spawns, "Turm_Start_" + (i + 1));
            go.transform.localPosition = V(data.spawns[i].pos);
            go.transform.localRotation = Quaternion.Euler(0f, data.spawns[i].yaw, 0f);
            points.Add(go.transform);
        }

        var lights = Child(look, "Licht");
        Lights(data, root, lights);

        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        var textMaterial = TextMaterial(font);
        Kettles(data, root, lights, font, textMaterial);
        Texts(data, root, look, font, textMaterial);
        PostProcessing(look);

        map.order = 1;
        map.title = data.title;
        map.hint = data.hint;
        map.soloHint = data.soloHint;
        map.roundDuration = data.rules.roundDuration;
        map.orderDuration = data.rules.orderDuration;
        map.maxOrders = data.rules.maxOrders;
        map.target = data.rules.target;
        map.spawnPoints = points.ToArray();
        map.visuals = new[] { look };
        map.ambientSky = Hex(data.ambient.sky);
        map.ambientEquator = Hex(data.ambient.equator);
        map.ambientGround = Hex(data.ambient.ground);
        map.reflection = Reflection();
        map.lobbyPosition = root.transform.position + V(data.lobby.pos);
        map.lobbyTarget = root.transform.position + V(data.lobby.target);
        map.lobbyFov = data.lobby.fov;
    }

    static void Place(TowerData data, GameObject look)
    {
        var group = Child(look, "Modelle");
        var count = new Dictionary<string, int>();
        foreach (var p in data.placements)
        {
            count[p.model] = count.TryGetValue(p.model, out var n) ? n + 1 : 1;
            // "T_" davor, damit die Namen nicht mit denen der Hütte zusammenfallen
            var holder = Child(group, "T_" + p.model + "_" + count[p.model]);
            holder.transform.localPosition = V(p.pos);
            holder.transform.localRotation = Quaternion.Euler(0f, p.rotY, 0f);
            holder.transform.localScale = Vector3.one * p.scale;
            var model = AddModel(p.model, holder.transform);
            if (model == null) continue;
            if (!p.shadow)
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            if (p.floating) holder.AddComponent<Floating>();
        }
    }

    static GameObject Box(GameObject parent, BoxData b)
    {
        var go = Child(parent, b.name);
        go.transform.localPosition = V(b.center);
        go.transform.localRotation = Quaternion.Euler(0f, b.yaw, 0f);
        go.AddComponent<BoxCollider>().size = V(b.size);
        return go;
    }

    // Sichtbarer Teil der Barriere: eine Fläche mit aufsteigenden Schlieren
    static void Shimmer(BoxData barrier, GameObject look)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Barriere_Schimmer";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(look.transform, false);
        quad.transform.localPosition = new Vector3(barrier.center[0], 1.73f, barrier.center[2]);
        quad.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        quad.transform.localScale = new Vector3(barrier.size[2] - 0.3f, 3.33f, 1f);
        var renderer = quad.GetComponent<MeshRenderer>();
        var material = GetMaterial(Folder + "/Materials/Barriere.mat", Shader.Find("BrewThePotion/Barrier"));
        EditorUtility.SetDirty(material);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static void Portals(TowerData data, GameObject logic)
    {
        var group = Child(logic, "Portale");
        var made = new List<Portal>();
        foreach (var p in data.portals)
        {
            var go = Child(group, p.name);
            go.transform.localPosition = V(p.pos);
            go.transform.localRotation = Quaternion.Euler(0f, p.yaw, 0f);
            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.1f, 0.2f);
            trigger.size = new Vector3(1.6f, 2.1f, 0.5f);
            made.Add(go.AddComponent<Portal>());
        }
        for (int i = 0; i < made.Count; i++) made[i].partner = made[(i + 1) % made.Count];
    }

    static void Lights(TowerData data, GameObject root, GameObject group)
    {
        foreach (var d in data.lights)
        {
            var light = PointLight(group, d.name, root.transform.position + V(d.pos), Hex(d.color, Color.white), d.intensity);
            if (d.type == "sun")
            {
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.LookRotation(V(d.dir));
            }
            if (d.shadows) light.shadows = LightShadows.Soft;
            if (d.flicker > 0f) light.gameObject.AddComponent<Flicker>().amount = d.flicker;
        }
    }

    // Wie in der Greybox (unsichtbare Collider "Feuer" und "Topf"), mit Netzwerk und Anzeige
    static void Kettles(TowerData data, GameObject root, GameObject lights, Font font, Material textMaterial)
    {
        foreach (var k in data.kettles)
        {
            var kettle = Child(root, k.name);
            kettle.transform.localPosition = V(k.pos);
            Hidden(kettle, "Feuer", PrimitiveType.Cube, new Vector3(0f, 0.1f, 0f), new Vector3(1.1f, 0.2f, 1.1f));
            var pot = Hidden(kettle, "Topf", PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0f), new Vector3(1f, 0.4f, 1f));
            kettle.AddComponent<StationMarker>().type = StationType.Kessel;
            kettle.AddComponent<NetworkObject>();
            var station = kettle.AddComponent<KesselStation>();
            station.pot = pot.transform;

            var label = Child(kettle, "KesselStatus");
            label.transform.position = pot.transform.position + Vector3.up * 0.95f;
            var away = new Vector3(k.pos[0], 0f, k.pos[2]).normalized; // Schrift zur Turmmitte
            label.transform.rotation = Quaternion.LookRotation(away);
            station.label = Write(label, font, textMaterial, "Kessel 0/3", 0.022f, Cream);

            var color = Hex(k.color);
            var feedback = kettle.AddComponent<KesselFeedback>();
            feedback.alwaysFilled = true;
            feedback.idleColor = color;
            feedback.liquidHeight = 0.34f;
            feedback.liquidSize = 0.76f;
            feedback.glow = PointLight(lights, k.name + "_Glut", pot.transform.position + Vector3.up * 0.65f, color, 1.4f);
        }
    }

    static GameObject Hidden(GameObject parent, string name, PrimitiveType type, Vector3 local, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().enabled = false;
        return go;
    }

    static void Texts(TowerData data, GameObject root, GameObject look, Font font, Material material)
    {
        var group = Child(look, "Schrift");
        foreach (var t in data.texts)
        {
            var go = Child(group, t.name);
            go.transform.SetPositionAndRotation(root.transform.position + V(t.pos), Quaternion.LookRotation(-V(t.facing)));
            if (t.kind == "rezepte") RecipeBoard(go, font, material, t.width, t.height);
            else Write(go, font, material, t.text, 0.022f, Cream);
        }
    }

    static void PostProcessing(GameObject look)
    {
        string path = Folder + "/TurmProfile.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = Effect<Bloom>(profile);
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(1f);
        bloom.scatter.Override(0.68f);
        Effect<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
        var color = Effect<ColorAdjustments>(profile);
        color.postExposure.Override(0.25f);
        color.contrast.Override(8f);
        color.saturation.Override(8f);
        var vignette = Effect<Vignette>(profile);
        vignette.intensity.Override(0.22f);
        vignette.smoothness.Override(0.5f);
        EditorUtility.SetDirty(profile);

        var volume = Child(look, "Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;
    }

    // Kühle Nacht für Spiegelungen auf Metall, Kristall und Glas
    static Cubemap Reflection()
    {
        string path = Folder + "/SpiegelungTurm.cubemap";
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
                pixels[i] = face == (int)CubemapFace.PositiveY ? Hex("#2e2c6a")
                          : face == (int)CubemapFace.NegativeY ? Hex("#17151f")
                          : Color.Lerp(Hex("#3c3c7c"), Hex("#1c1b2e"), t);
            }
            cube.SetPixels(pixels, (CubemapFace)face);
        }
        cube.Apply(true);
        AssetDatabase.CreateAsset(cube, path);
        return cube;
    }

    // Szenen-Objekte mit NetworkObject brauchen eine gespeicherte, eindeutige Kennung
    static void RefreshNetworkIds()
    {
        var validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var no in Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            validate?.Invoke(no, null);
            EditorUtility.SetDirty(no);
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // ---------- Kontrolle ----------
    public static string Check()
    {
        var report = new StringBuilder();
        Maps.Refresh();
        foreach (var map in Maps.All)
            report.AppendLine("Map " + map.order + " " + map.title + ": Starts " + (map.spawnPoints?.Length ?? 0) +
                              ", Abgabe " + (map.delivery != null ? map.delivery.name : "FEHLT") +
                              ", Optik " + map.visuals.Count(v => v != null));

        var ids = new List<string>();
        var hashes = new HashSet<uint>();
        int doubled = 0;
        foreach (var no in Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var property = new SerializedObject(no).FindProperty("GlobalObjectIdHash");
            uint hash = property != null ? property.uintValue : 0;
            if (hash == 0 || !hashes.Add(hash)) doubled++;
            ids.Add(no.name + "=" + hash);
        }
        report.AppendLine("Netzwerk-Objekte: " + string.Join(", ", ids) + (doubled > 0 ? "  FEHLER: " + doubled + " doppelt/leer" : ""));

        var root = GameObject.Find(TowerName);
        var data = LoadTower();
        if (root == null || data == null) return report + "Turm nicht aufgebaut";
        var models = root.transform.Find("Optik/Modelle");
        long triangles = 0;
        int empty = 0;
        var foreign = new HashSet<string>();
        foreach (Transform holder in models)
        {
            var renderers = holder.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) { empty++; report.AppendLine("leer: " + holder.name); }
            foreach (var r in renderers)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int s = 0; s < mesh.subMeshCount; s++) triangles += mesh.GetIndexCount(s) / 3;
                foreach (var m in r.sharedMaterials)
                    if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(Folder + "/Materials"))
                        foreign.Add(holder.name + ":" + (m == null ? "leer" : m.name));
            }
        }
        report.AppendLine("Turm: " + models.childCount + "/" + data.placements.Length + " Objekte, " + empty + " leer, Dreiecke " + triangles);
        report.AppendLine("fremde Materialien: " + (foreign.Count == 0 ? "keine" : string.Join(", ", foreign.Take(20))));

        // Maße der neuen Modelle gegen Blender
        float worst = 0f;
        string worstName = "";
        var info = data.models.ToDictionary(m => m.name);
        var count = new Dictionary<string, int>();
        foreach (var p in data.placements)
        {
            count[p.model] = count.TryGetValue(p.model, out var n) ? n + 1 : 1;
            if (!info.TryGetValue(p.model, out var model)) continue;
            var holder = models.Find("T_" + p.model + "_" + count[p.model]);
            var renderers = holder != null ? holder.GetComponentsInChildren<MeshRenderer>() : new MeshRenderer[0];
            if (renderers.Length == 0) continue;
            var actual = renderers[0].bounds;
            foreach (var r in renderers) actual.Encapsulate(r.bounds);
            var rotation = Quaternion.Euler(0f, p.rotY, 0f);
            var expected = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) == 0 ? model.min[0] : model.max[0];
                float y = (i & 2) == 0 ? model.min[1] : model.max[1];
                float z = (i & 4) == 0 ? model.min[2] : model.max[2];
                var corner = root.transform.position + V(p.pos) + rotation * (new Vector3(-x, z, -y) * p.scale);
                if (i == 0) expected = new Bounds(corner, Vector3.zero); else expected.Encapsulate(corner);
            }
            // Gedrehte Netze haben eine größere Hülle als die Eckpunkte vermuten lassen: nur Mitte vergleichen
            float off = (actual.center - expected.center).magnitude;
            if (off > worst) { worst = off; worstName = holder.name; }
        }
        report.AppendLine("größte Abweichung der Mitte " + worst.ToString("0.000") + " m " + (worst > 0.05f ? worstName : ""));
        return report.ToString();
    }
}
