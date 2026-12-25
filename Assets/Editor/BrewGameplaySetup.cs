using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menü: Brew The Potion > Gameplay einrichten
// Nach "Greybox Level 1 bauen" und "Multiplayer einrichten" ausführen.
public static class BrewGameplaySetup
{
    [MenuItem("Brew The Potion/Gameplay einrichten")]
    public static void Setup()
    {
        // Flasche
        var flasche = CreateBottlePrefab();
        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/Prefabs/NetworkPrefabs.asset");
        if (list == null) { Debug.LogError("Zuerst 'Multiplayer einrichten' ausführen."); return; }
        if (!list.Contains(flasche)) list.Add(new NetworkPrefab { Prefab = flasche });
        EditorUtility.SetDirty(list);

        // Spieler-Prefab: Strafen-Komponente
        const string playerPath = "Assets/Prefabs/Player.prefab";
        var root = PrefabUtility.LoadPrefabContents(playerPath);
        if (root.GetComponent<PlayerEffects>() == null) root.AddComponent<PlayerEffects>();
        PrefabUtility.SaveAsPrefabAsset(root, playerPath);
        PrefabUtility.UnloadPrefabContents(root);

        // Kessel
        foreach (var name in new[] { "Kessel_1", "Kessel_2" })
        {
            var k = GameObject.Find("Level1_Greybox/Stationen/" + name);
            if (k == null) { Debug.LogWarning(name + " nicht gefunden"); continue; }
            if (k.GetComponent<NetworkObject>() == null) Undo.AddComponent<NetworkObject>(k);
            var ks = k.GetComponent<KesselStation>();
            if (ks == null) ks = Undo.AddComponent<KesselStation>(k);
            ks.pot = k.transform.Find("Topf");

            var labelTf = k.transform.Find("KesselStatus");
            if (labelTf == null)
            {
                var lgo = new GameObject("KesselStatus");
                Undo.RegisterCreatedObjectUndo(lgo, "KesselStatus");
                lgo.transform.SetParent(k.transform, false);
                labelTf = lgo.transform;
            }
            Vector3 p = ks.pot != null ? ks.pot.position : k.transform.position;
            labelTf.position = p + Vector3.up * 1.3f;
            var dir = new Vector3(labelTf.position.x, 0f, labelTf.position.z);
            if (dir.sqrMagnitude > 0.01f) labelTf.rotation = Quaternion.LookRotation(dir.normalized);
            ks.label = MakeText(labelTf.gameObject, "Kessel (leer)", 0.03f);
            EditorUtility.SetDirty(ks);
        }
        foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.gameObject.name == "Label_Kessel") Undo.DestroyObjectImmediate(t.gameObject);

        // Rezepttafel
        foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.gameObject.name == "Label_BESTELLUNGEN") t.text = "REZEPTE";
        var tafel = GameObject.Find("Level1_Greybox/Huette/Bestelltafel");
        if (tafel != null)
        {
            var rt = GameObject.Find("Rezepte_Text");
            if (rt == null)
            {
                rt = new GameObject("Rezepte_Text");
                Undo.RegisterCreatedObjectUndo(rt, "Rezepte");
                rt.transform.SetParent(tafel.transform.parent, false);
            }
            rt.transform.position = tafel.transform.position + new Vector3(0.08f, 0f, 0f);
            rt.transform.rotation = Quaternion.LookRotation(Vector3.left);
            if (rt.transform.childCount == 0) // sonst hängt dort schon die Tafel mit Bildern
            {
                string text = "";
                foreach (var r in Recipes.All) text += r.name + ":\n  " + r.IngredientList + "\n";
                var tm = MakeText(rt, text.TrimEnd(), 0.018f);
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Left;
            }
        }

        // GameManager
        var gmGo = GameObject.Find("GameManager");
        if (gmGo == null)
        {
            gmGo = new GameObject("GameManager");
            Undo.RegisterCreatedObjectUndo(gmGo, "GameManager");
        }
        if (gmGo.GetComponent<NetworkObject>() == null) gmGo.AddComponent<NetworkObject>();
        if (gmGo.GetComponent<GameManager>() == null) gmGo.AddComponent<GameManager>();
        if (gmGo.GetComponent<GameHUD>() == null) gmGo.AddComponent<GameHUD>();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(gmGo.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("Brew The Potion: Gameplay eingerichtet.");
        BrewHutBuilder.ApplyIfPresent();
    }

    static TextMesh MakeText(GameObject go, string text, float size)
    {
        var tm = go.GetComponent<TextMesh>();
        if (tm == null) tm = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        tm.text = text;
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return tm;
    }

    static GameObject CreateBottlePrefab()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Flasche";
        go.transform.localScale = new Vector3(0.14f, 0.13f, 0.14f);

        string matPath = "Assets/Greybox/Materials/GB_Flasche.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.8f, 0.9f, 1f));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.4f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var no = go.AddComponent<NetworkObject>();
        no.DontDestroyWithOwner = true;
        var nt = go.AddComponent<NetworkTransform>();
        nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
        nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;

        var p = go.AddComponent<Pickupable>();
        p.itemName = "Flasche";
        go.AddComponent<PotionBottle>();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Items/Flasche.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }
}
