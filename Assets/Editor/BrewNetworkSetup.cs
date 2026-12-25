using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menü: Brew The Potion > Multiplayer einrichten
// Erstellt Spieler- und Zutaten-Prefabs, NetworkManager und das Host/Join-Menü in der offenen Szene.
public static class BrewNetworkSetup
{
    const string PrefabFolder = "Assets/Prefabs";
    const string MatFolder = "Assets/Greybox/Materials";

    [MenuItem("Brew The Potion/Multiplayer einrichten")]
    public static void Setup()
    {
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder(PrefabFolder, "Items");
        EnsureFolder("Assets", "Greybox");
        EnsureFolder("Assets/Greybox", "Materials");

        // Zutaten
        var pilz = CreateItem("Pilze", PrimitiveType.Sphere, new Vector3(0.25f, 0.18f, 0.25f), new Color(0.55f, 0.35f, 0.2f));
        var kraut = CreateItem("Kraeuter", PrimitiveType.Cube, new Vector3(0.12f, 0.25f, 0.12f), new Color(0.3f, 0.75f, 0.3f));
        var kristall = CreateItem("Kristalle", PrimitiveType.Capsule, new Vector3(0.12f, 0.15f, 0.12f), new Color(0.4f, 0.6f, 1f));

        // Prefab-Liste
        string listPath = PrefabFolder + "/NetworkPrefabs.asset";
        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(listPath);
        if (list == null)
        {
            list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(list, listPath);
        }
        foreach (var go in new[] { pilz, kraut, kristall })
        {
            if (!list.Contains(go)) list.Add(new NetworkPrefab { Prefab = go });
        }
        EditorUtility.SetDirty(list);

        // Spieler
        var player = CreatePlayer();

        // Szene
        var oldPlayer = GameObject.Find("Player");
        if (oldPlayer != null && PrefabUtility.GetPrefabAssetType(oldPlayer) == PrefabAssetType.NotAPrefab)
            Undo.DestroyObjectImmediate(oldPlayer);

        GameObject lobbyCam = null;
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.gameObject.name == "Main Camera" || c.gameObject.name == "LobbyCamera")
            {
                lobbyCam = c.gameObject;
                lobbyCam.name = "LobbyCamera";
                lobbyCam.SetActive(true);
                lobbyCam.transform.SetPositionAndRotation(new Vector3(0f, 8f, -9f), Quaternion.Euler(45f, 0f, 0f));
            }
        }

        var nmGo = GameObject.Find("NetworkManager");
        if (nmGo == null)
        {
            nmGo = new GameObject("NetworkManager");
            Undo.RegisterCreatedObjectUndo(nmGo, "NetworkManager");
        }
        var transport = nmGo.GetComponent<UnityTransport>();
        if (transport == null) transport = nmGo.AddComponent<UnityTransport>();
        var nm = nmGo.GetComponent<NetworkManager>();
        if (nm == null) nm = nmGo.AddComponent<NetworkManager>();
        if (nm.NetworkConfig == null) nm.NetworkConfig = new NetworkConfig();
        nm.NetworkConfig.NetworkTransport = transport;
        nm.NetworkConfig.PlayerPrefab = player;
        if (!nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(list))
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
        // Nur unsere Liste verwenden, sonst sind Prefabs doppelt registriert
        nm.NetworkConfig.Prefabs.NetworkPrefabsLists.RemoveAll(l => l != list);
        EditorUtility.SetDirty(nm);

        var uiGo = GameObject.Find("NetworkUI");
        if (uiGo == null)
        {
            uiGo = new GameObject("NetworkUI");
            Undo.RegisterCreatedObjectUndo(uiGo, "NetworkUI");
        }
        var ui = uiGo.GetComponent<NetworkUI>();
        if (ui == null) ui = uiGo.AddComponent<NetworkUI>();
        ui.lobbyCamera = lobbyCam;
        EditorUtility.SetDirty(ui);

        PlayerSettings.runInBackground = true; // nötig für Tests mit mehreren Fenstern

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(nmGo.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("Brew The Potion: Multiplayer eingerichtet.");
        BrewHutBuilder.ApplyIfPresent();
    }

    [MenuItem("Brew The Potion/Netzwerk-Prefabs aufräumen")]
    public static void CleanPrefabLists()
    {
        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabFolder + "/NetworkPrefabs.asset");
        var nm = Object.FindFirstObjectByType<NetworkManager>();
        if (list == null || nm == null) return;
        int removed = nm.NetworkConfig.Prefabs.NetworkPrefabsLists.RemoveAll(l => l != list);
        EditorUtility.SetDirty(nm);
        EditorSceneManager.MarkSceneDirty(nm.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("Brew The Potion: " + removed + " doppelte Prefab-Liste(n) entfernt.");
    }

    static GameObject CreateItem(string name, PrimitiveType shape, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = name;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat("Item_" + name, color);

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var no = go.AddComponent<NetworkObject>();
        no.DontDestroyWithOwner = true;

        var nt = go.AddComponent<NetworkTransform>();
        nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
        nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;

        var p = go.AddComponent<Pickupable>();
        p.itemName = name;

        string path = PrefabFolder + "/Items/" + name + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject CreatePlayer()
    {
        var root = new GameObject("Player");

        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);

        root.AddComponent<NetworkObject>();
        var nt = root.AddComponent<NetworkTransform>();
        nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
        nt.SyncRotAngleX = false;
        nt.SyncRotAngleZ = false;
        nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;

        // Körper (für die anderen sichtbar)
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<MeshRenderer>().sharedMaterial = Mat("Spieler", new Color(0.5f, 0.3f, 0.7f));

        var hat = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // Hexenhut-Platzhalter, zeigt auch die Blickrichtung
        hat.name = "Hut";
        hat.transform.SetParent(root.transform, false);
        hat.transform.localPosition = new Vector3(0f, 1.85f, 0.05f);
        hat.transform.localScale = new Vector3(0.6f, 0.03f, 0.6f);
        Object.DestroyImmediate(hat.GetComponent<Collider>());
        hat.GetComponent<MeshRenderer>().sharedMaterial = Mat("Hut", new Color(0.1f, 0.1f, 0.12f));

        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "Nase";
        nose.transform.SetParent(root.transform, false);
        nose.transform.localPosition = new Vector3(0f, 1.55f, 0.35f);
        nose.transform.localScale = new Vector3(0.08f, 0.08f, 0.15f);
        Object.DestroyImmediate(nose.GetComponent<Collider>());
        nose.GetComponent<MeshRenderer>().sharedMaterial = Mat("Hut", new Color(0.1f, 0.1f, 0.12f));

        // Kamera (nur beim eigenen Spieler aktiv)
        var camGo = new GameObject("PlayerCamera");
        camGo.transform.SetParent(root.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        var cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 75f;
        camGo.AddComponent<AudioListener>();
        camGo.tag = "MainCamera";
        var hold = new GameObject("HoldPoint");
        hold.transform.SetParent(camGo.transform, false);
        hold.transform.localPosition = new Vector3(0.3f, -0.25f, 0.6f);
        camGo.SetActive(false);

        var fpc = root.AddComponent<FirstPersonController>();
        fpc.cameraRoot = camGo.transform;
        fpc.enabled = false;

        var inter = root.AddComponent<PlayerInteractor>();
        inter.cam = cam;
        inter.holdPoint = hold.transform;

        var pn = root.AddComponent<PlayerNetwork>();
        pn.cameraObject = camGo;
        pn.bodyRenderers = new Renderer[]
        {
            body.GetComponent<Renderer>(), hat.GetComponent<Renderer>(), nose.GetComponent<Renderer>()
        };

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/Player.prefab");
        Object.DestroyImmediate(root);
        BrewFigureBuilder.Build(); // Platzhalter durch Hexe und Hexenmeister ersetzen
        return prefab;
    }

    static Material Mat(string name, Color color)
    {
        string path = MatFolder + "/GB_" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        else mat.color = color;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }
}
