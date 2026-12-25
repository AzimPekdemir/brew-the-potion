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
// Jede Map ist ein Objekt mit GameMap. Die Hütte bleibt, wie sie ist; die anderen Maps werden aus
// ihren Dateien in Assets/BrewHut daneben gebaut (turm.json, sumpf.json, eis.json). Nochmal ausführen ersetzt alles.
public static class BrewMapBuilder
{
    const string Folder = "Assets/BrewHut";
    const string HutName = "Map_Huette";
    const string FontPath = "Assets/UI/Fonts/IMFellEnglishSC_400Regular.ttf";

    // Die weiteren Maps: woher sie kommen und wie sie nachbearbeitet werden
    class Source
    {
        public string file, root, prefix, profile, reflection;
        public int order;
        public float bloom, exposure, contrast, saturation, vignette;
        // Kundschaft: Standplätze hinter der Theke (ab Kartenmitte), Auftritt, Sprechblase, Größe
        public Vector3[] spots;
        public Vector3 entry, bubble;
        public float scale;
        public int recipes;
        public bool icicles;
    }

    static readonly Source[] Sources =
    {
        new Source { file = "turm.json", root = "Map_Turm", prefix = "T_", order = 1,
                     profile = "TurmProfile", reflection = "SpiegelungTurm",
                     bloom = 1f, exposure = 0.25f, contrast = 8f, saturation = 8f, vignette = 0.22f,
                     spots = new[] { new Vector3(0.72f, 0.4f, -7.15f), new Vector3(1.35f, 0.4f, -7.25f), new Vector3(1.98f, 0.4f, -7.15f) },
                     entry = new Vector3(0f, -1.2f, 0f), bubble = new Vector3(0f, 1.55f, 0.85f), scale = 0.85f, recipes = 5 },
        new Source { file = "sumpf.json", root = "Map_Sumpf", prefix = "S_", order = 2,
                     profile = "SumpfProfile", reflection = "SpiegelungSumpf",
                     bloom = 1.1f, exposure = 0.35f, contrast = 10f, saturation = 6f, vignette = 0.25f,
                     spots = new[] { new Vector3(-1.18f, 0f, -6.8f), new Vector3(0f, 0f, -6.75f), new Vector3(1.18f, 0f, -6.8f) },
                     entry = new Vector3(0f, 0f, -0.9f), bubble = new Vector3(0f, 1.55f, 0.4f), scale = 0.9f, recipes = 6 },
        new Source { file = "eis.json", root = "Map_Eis", prefix = "E_", order = 3,
                     profile = "EisProfile", reflection = "SpiegelungEis",
                     bloom = 0.9f, exposure = 0.15f, contrast = 10f, saturation = 6f, vignette = 0.24f,
                     spots = new[] { new Vector3(-1.25f, 0.08f, -6.65f), new Vector3(0f, 0.17f, -6.72f), new Vector3(1.2f, 0.12f, -6.65f) },
                     entry = new Vector3(0f, 0f, -1.3f), bubble = new Vector3(0f, 1.6f, 0.35f), scale = 0.95f, recipes = 7, icicles = true },
    };

    // ----- Daten aus den Map-Dateien (Positionen relativ zur Kartenmitte) -----
    [Serializable] public class MapData
    {
        public string title, hint, soloHint;
        public float[] origin;
        public RuleData rules;
        public BoxData[] stations, blockers, ice;
        public BoxData barrier;
        public KettleData[] kettles;
        public PortalData[] portals;
        public SpawnData[] spawns;
        public LampData[] lights;
        public TextData[] texts;
        public LobbyData lobby;
        public AmbientData ambient;
        public WaterData water;
        public bool softLanding;
        public string environment; // Rundumbild für die Spiegelungen (Höhle); ohne: der Himmel
        public ParticleData[] particles;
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
    [Serializable] public class WaterData { public bool on; public float level; }
    [Serializable] public class ParticleData { public string name, kind, color; public float[] pos, size; public float rate; }
    [Serializable] public class ObjectData { public string model; public float[] pos; public float rotY, scale; public bool shadow, floating; }

    static MapData Load(Source source)
    {
        string path = Folder + "/" + source.file;
        return File.Exists(path) ? JsonUtility.FromJson<MapData>(File.ReadAllText(path)) : null;
    }

    [MenuItem("Brew The Potion/Maps einrichten")]
    public static void Build()
    {
        // Falls im Editor gerade eine andere Map gezeigt wird: erst wieder die Hütte zeigen
        Maps.Refresh();
        Maps.Apply(0);
        if (GameObject.Find("Level1_Greybox") == null || GameObject.Find("Huette_Optik") == null)
        {
            Debug.LogError("Brew The Potion: Zuerst 'Hütte einrichten' ausführen.");
            return;
        }

        BuildHut();
        var built = new List<string> { "Hexenhütte" };
        foreach (var source in Sources)
        {
            var data = Load(source);
            if (data == null) { Debug.LogError("Brew The Potion: " + Folder + "/" + source.file + " fehlt."); continue; }
            BuildMap(source, data);
            built.Add(data.title);
        }
        Maps.Refresh();
        Maps.Apply(0); // gespeichert wird mit sichtbarer Hütte, die anderen werden erst bei Auswahl gezeigt

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        RefreshNetworkIds();
        Debug.Log("Brew The Potion: Maps eingerichtet (" + string.Join(", ", built) + ").");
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
        map.customerSpots = new[] { new Vector3(3.8f, 0.45f, -5.17f), new Vector3(4.27f, 0.45f, -5.25f),
                                    new Vector3(4.73f, 0.45f, -5.17f), new Vector3(5.2f, 0.45f, -5.25f) };
        map.customerEntry = new Vector3(0f, -1.1f, 0f);
        map.customerBubble = new Vector3(0f, 1.45f, 0.3f);
        map.customerScale = 0.72f;
        map.recipes = Recipes.Basis;
        LinkHut();
        UpdateRecipeNames();
    }

    // Die Tafeln der Hütte sind fertig gebaut: hier bekommen sie die aktuellen Trank-Namen
    static void UpdateRecipeNames()
    {
        var look = GameObject.Find("Huette_Optik");
        if (look == null) return;
        foreach (var text in look.GetComponentsInChildren<TextMesh>(true))
            if (text.name.StartsWith("Trank_") && int.TryParse(text.name.Substring(6), out int n) && n >= 1 && n <= Recipes.All.Length)
            {
                text.text = Recipes.All[n - 1].name;
                EditorUtility.SetDirty(text);
            }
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

    // ---------- Weitere Maps ----------
    static void BuildMap(Source source, MapData data)
    {
        var old = GameObject.Find(source.root);
        if (old != null) Object.DestroyImmediate(old);

        var assets = new BrewHutBuilder.HutData { models = data.models, materials = data.materials };
        ImportTextures(assets);
        var materials = CreateMaterials(assets);
        ImportModels(assets, materials);

        var root = new GameObject(source.root);
        root.transform.position = V(data.origin);
        var map = root.AddComponent<GameMap>();
        var look = Child(root, "Optik");       // nur sichtbar, wenn die Map gewählt ist
        var logic = Child(root, "Logik");      // Collider und Stationen, immer da

        Place(source, data, look);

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
        if (data.ice != null && data.ice.Length > 0)
        {
            var ice = Child(logic, "Eis");
            foreach (var b in data.ice) Box(ice, b).AddComponent<Slippery>();
        }
        // Barriere und Portale gibt es nicht auf jeder Map (fehlende Angaben kommen leer an)
        if (data.barrier?.center != null && data.barrier.center.Length == 3)
        {
            Box(walls, data.barrier);
            Shimmer(data.barrier, look);
        }
        if (data.portals != null && data.portals.Length > 0) Portals(data, logic);

        // Startpunkte
        var spawns = Child(logic, "Spawns");
        var points = new List<Transform>();
        for (int i = 0; i < data.spawns.Length; i++)
        {
            var go = Child(spawns, source.root.Substring(4) + "_Start_" + (i + 1));
            go.transform.localPosition = V(data.spawns[i].pos);
            go.transform.localRotation = Quaternion.Euler(0f, data.spawns[i].yaw, 0f);
            points.Add(go.transform);
        }

        var lights = Child(look, "Licht");
        Lights(data, root, lights);
        Particles(data, look);

        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        var textMaterial = TextMaterial(font);
        Kettles(data, root, lights, font, textMaterial);
        Texts(data, root, look, font, textMaterial, source.recipes);
        PostProcessing(source, look);

        map.order = source.order;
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
        map.reflection = Reflection(source, data);
        map.lobbyPosition = root.transform.position + V(data.lobby.pos);
        map.lobbyTarget = root.transform.position + V(data.lobby.target);
        map.lobbyFov = data.lobby.fov;
        map.water = data.water != null && data.water.on;
        map.waterLevel = map.water ? root.transform.position.y + data.water.level : 0f;
        map.softLanding = data.softLanding;
        map.customerSpots = source.spots.Select(p => root.transform.position + p).ToArray();
        map.customerEntry = source.entry;
        map.customerBubble = source.bubble;
        map.customerScale = source.scale;
        map.recipes = source.recipes;
        map.icicles = source.icicles;
    }

    static void Place(Source source, MapData data, GameObject look)
    {
        var group = Child(look, "Modelle");
        var count = new Dictionary<string, int>();
        foreach (var p in data.placements)
        {
            count[p.model] = count.TryGetValue(p.model, out var n) ? n + 1 : 1;
            // Kürzel davor, damit die Namen nicht mit denen der Hütte zusammenfallen
            var holder = Child(group, source.prefix + p.model + "_" + count[p.model]);
            holder.transform.localPosition = V(p.pos);
            holder.transform.localRotation = Quaternion.Euler(0f, p.rotY, 0f);
            holder.transform.localScale = Vector3.one * p.scale;
            var model = AddModel(p.model, holder.transform);
            if (model == null) continue;
            if (!p.shadow)
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            if (p.floating) holder.AddComponent<Floating>();
            if (p.model.EndsWith("_Wasser")) holder.AddComponent<WaterScroll>();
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

    static void Portals(MapData data, GameObject logic)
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

    static void Lights(MapData data, GameObject root, GameObject group)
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

    // Glühwürmchen, Blasen auf dem Wasser, Schnee und Eisfunkeln
    static void Particles(MapData data, GameObject look)
    {
        if (data.particles == null) return;
        foreach (var d in data.particles)
        {
            bool bubbles = d.kind == "blasen", snow = d.kind == "schnee", sparks = d.kind == "funkeln";
            var go = Child(look, d.name);
            go.transform.localPosition = V(d.pos);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Resources.Load<Material>(bubbles || snow ? "Fx/ParticleAlpha" : "Fx/ParticleAdd");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.prewarm = true;
            main.duration = snow ? 14f : 8f;
            main.startSpeed = 0f;
            main.maxParticles = snow ? 400 : 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = bubbles ? new ParticleSystem.MinMaxCurve(0.6f, 1.4f)
                               : snow ? new ParticleSystem.MinMaxCurve(11f, 15f)
                               : sparks ? new ParticleSystem.MinMaxCurve(1.5f, 3.5f)
                               : new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = bubbles ? new ParticleSystem.MinMaxCurve(0.04f, 0.11f)
                           : snow ? new ParticleSystem.MinMaxCurve(0.018f, 0.04f)
                           : sparks ? new ParticleSystem.MinMaxCurve(0.015f, 0.045f)
                           : new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
            var tint = bubbles ? new Color(0.55f, 0.85f, 0.7f, 0.5f) : Hex(string.IsNullOrEmpty(d.color) ? "#dcff86" : d.color);
            if (snow) tint.a = 0.85f;
            main.startColor = tint;

            var emission = ps.emission;
            emission.rateOverTime = d.rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = V(d.size);

            // Einblenden und Ausblenden; Schnee ist fast die ganze Zeit zu sehen
            float inTime = snow ? 0.07f : 0.25f, outTime = snow ? 0.92f : 0.7f;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inTime), new GradientAlphaKey(1f, outTime), new GradientAlphaKey(0f, 1f) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            if (bubbles)
            {
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1f));
                continue;
            }
            if (snow)
            {
                var fall = ps.velocityOverLifetime;
                fall.enabled = true;
                fall.space = ParticleSystemSimulationSpace.World;
                fall.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
                fall.y = new ParticleSystem.MinMaxCurve(-0.52f, -0.36f);
                fall.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            }
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = snow ? 0.12f : sparks ? 0.08f : 0.35f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;
        }
    }

    // Wie in der Greybox (unsichtbare Collider "Feuer" und "Topf"), mit Netzwerk und Anzeige
    static void Kettles(MapData data, GameObject root, GameObject lights, Font font, Material textMaterial)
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
            var away = new Vector3(k.pos[0], 0f, k.pos[2]).normalized; // Schrift zur Kartenmitte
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

    static void Texts(MapData data, GameObject root, GameObject look, Font font, Material material, int recipes)
    {
        var group = Child(look, "Schrift");
        foreach (var t in data.texts)
        {
            var go = Child(group, t.name);
            go.transform.SetPositionAndRotation(root.transform.position + V(t.pos), Quaternion.LookRotation(-V(t.facing)));
            if (t.kind == "rezepte") RecipeBoard(go, font, material, t.width, t.height, recipes);
            else Write(go, font, material, t.text, 0.022f, Cream);
        }
    }

    static void PostProcessing(Source source, GameObject look)
    {
        string path = Folder + "/" + source.profile + ".asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }

        var bloom = Setting<Bloom>(profile);
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(source.bloom);
        bloom.scatter.Override(0.68f);
        Setting<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
        var color = Setting<ColorAdjustments>(profile);
        color.postExposure.Override(source.exposure);
        color.contrast.Override(source.contrast);
        color.saturation.Override(source.saturation);
        var vignette = Setting<Vignette>(profile);
        vignette.intensity.Override(source.vignette);
        vignette.smoothness.Override(0.5f);
        EditorUtility.SetDirty(profile);

        var volume = Child(look, "Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;
    }

    static T Setting<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet<T>(out var found)) found = Effect<T>(profile);
        EditorUtility.SetDirty(found);
        return found;
    }

    // Spiegelungen auf Metall, Kristall, Glas, Wasser und Eis
    static Cubemap Reflection(Source source, MapData data)
    {
        string path = Folder + "/" + source.reflection + ".cubemap";
        var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (cube != null) return cube;

        // In der Höhle spiegelt sich die Umgebung selbst, sonst der Himmel
        var sky = data.materials.FirstOrDefault(m => m.name.StartsWith("himmel_"));
        bool around = !string.IsNullOrEmpty(data.environment);
        string file = around ? data.environment : sky?.tex;
        Texture2D image = null;
        if (file != null)
        {
            image = new Texture2D(2, 2);
            image.LoadImage(File.ReadAllBytes(Folder + "/Textures/" + file));
        }

        int size = around ? 256 : image != null ? 128 : 16;
        // Das Himmelsbild ist sRGB: die Spiegelung muss es auch sein, sonst spiegelt das Wasser viel zu hell
        cube = image != null
            ? new Cubemap(size, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB,
                          UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain)
            : new Cubemap(size, TextureFormat.RGBA32, true);
        for (int face = 0; face < 6; face++)
        {
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                if (image != null)
                {
                    // Würfelfläche -> Richtung -> Stelle im Himmelsbild (wie die Himmelskuppel)
                    var d = FaceDirection((CubemapFace)face, 2f * (i % size + 0.5f) / size - 1f,
                                          2f * (i / size + 0.5f) / size - 1f).normalized;
                    float u = Mathf.Repeat(Mathf.Atan2(d.z, d.x) / (2f * Mathf.PI), 1f);
                    float v = Mathf.Asin(d.y) / Mathf.PI + 0.5f;
                    if (!around) v = Mathf.Max(v, 0.39f); // unter dem Horizont hat das Himmelsbild nichts
                    pixels[i] = image.GetPixelBilinear(u, v);
                }
                else
                {
                    // kühle Nacht als Verlauf
                    float t = (i / size) / (size - 1f);
                    pixels[i] = face == (int)CubemapFace.PositiveY ? Hex("#2e2c6a")
                              : face == (int)CubemapFace.NegativeY ? Hex("#17151f")
                              : Color.Lerp(Hex("#3c3c7c"), Hex("#1c1b2e"), t);
                }
            }
            cube.SetPixels(pixels, (CubemapFace)face);
        }
        if (image != null) Object.DestroyImmediate(image);
        cube.Apply(true);
        AssetDatabase.CreateAsset(cube, path);
        return cube;
    }

    static Vector3 FaceDirection(CubemapFace face, float u, float v)
    {
        switch (face)
        {
            case CubemapFace.PositiveX: return new Vector3(1f, -v, -u);
            case CubemapFace.NegativeX: return new Vector3(-1f, -v, u);
            case CubemapFace.PositiveY: return new Vector3(u, 1f, v);
            case CubemapFace.NegativeY: return new Vector3(u, -1f, -v);
            case CubemapFace.PositiveZ: return new Vector3(u, -v, 1f);
            default: return new Vector3(-u, -v, -1f);
        }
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
                              ", Optik " + map.visuals.Count(v => v != null) +
                              ", Kundenplätze " + (map.customerSpots?.Length ?? 0) + "/" + map.maxOrders +
                              ", Rezepte " + map.recipes + (map.icicles ? ", Eiszapfen" : "") +
                              (map.water ? ", Wasser bei " + map.waterLevel : "") +
                              (map.GetComponentsInChildren<Slippery>(true).Length > 0
                                  ? ", Eisflächen " + map.GetComponentsInChildren<Slippery>(true).Length : ""));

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

        foreach (var source in Sources) CheckMap(source, report);
        return report.ToString();
    }

    static void CheckMap(Source source, StringBuilder report)
    {
        var root = GameObject.Find(source.root);
        var data = Load(source);
        if (root == null || data == null) { report.AppendLine(source.root + " nicht aufgebaut"); return; }
        var look = root.transform.Find("Optik").gameObject;
        bool shown = look.activeSelf;
        look.SetActive(true); // zum Messen kurz einblenden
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
        report.AppendLine(source.root + ": " + models.childCount + "/" + data.placements.Length + " Objekte, " + empty + " leer, Dreiecke " + triangles);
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
            var holder = models.Find(source.prefix + p.model + "_" + count[p.model]);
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
        look.SetActive(shown);
    }
}
