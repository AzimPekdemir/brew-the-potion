using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menü: Brew The Potion > Greybox Level 1 bauen
// Baut die Hexenhütte aus Würfeln. Nochmal klicken = alte Greybox wird ersetzt. Strg/Cmd+Z macht es rückgängig.
public static class BrewGreyboxBuilder
{
    const string RootName = "Level1_Greybox";
    const string MatFolder = "Assets/Greybox/Materials";

    const float RoomX = 14f;   // Innenbreite
    const float RoomZ = 10f;   // Innentiefe
    const float WallH = 3f;
    const float WallT = 0.3f;
    const float CounterH = 0.9f;

    static Material mBoden, mWand, mTheke, mHerd, mBrett, mKessel, mFeuer, mKiste, mRegal, mAbgabe, mMuell, mTafel;
    static Font font;

    [MenuItem("Brew The Potion/Greybox Level 1 bauen")]
    public static void Build()
    {
        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        LoadMaterials();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Greybox Level 1 bauen");

        var huette = Group(root, "Huette");
        var stationen = Group(root, "Stationen");
        var spawns = Group(root, "Spawns");

        BuildRoom(huette);
        BuildStations(stationen);

        Empty(spawns, "SpawnPoint_1", new Vector3(0f, 0f, 2.5f));
        Empty(spawns, "SpawnPoint_2", new Vector3(0f, 0f, -2.5f));

        var lightGo = new GameObject("Kerzenlicht");
        lightGo.transform.SetParent(root.transform);
        lightGo.transform.localPosition = new Vector3(0f, 2.6f, 0f);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.75f, 0.45f);
        l.range = 14f;
        l.intensity = 3f;
        l.shadows = LightShadows.Soft;

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Brew The Potion: Greybox Level 1 gebaut.");
        BrewHutBuilder.ApplyIfPresent();
    }

    // ---------- Raum ----------
    static void BuildRoom(GameObject p)
    {
        float hx = RoomX / 2f, hz = RoomZ / 2f;
        float outerX = RoomX + WallT * 2f;

        Box(p, "Boden", new Vector3(0f, -0.1f, 0f), new Vector3(outerX, 0.2f, RoomZ + WallT * 2f), mBoden);

        // Rückwand, linke und rechte Wand
        Box(p, "Wand_Hinten", new Vector3(0f, WallH / 2f, hz + WallT / 2f), new Vector3(outerX, WallH, WallT), mWand);
        Box(p, "Wand_Links", new Vector3(-hx - WallT / 2f, WallH / 2f, 0f), new Vector3(WallT, WallH, RoomZ), mWand);
        Box(p, "Wand_Rechts", new Vector3(hx + WallT / 2f, WallH / 2f, 0f), new Vector3(WallT, WallH, RoomZ), mWand);

        // Vorderwand mit Abgabe-Fenster (x 3.5 bis 5.5, Höhe 0.9 bis 2.1)
        float z = -hz - WallT / 2f;
        float winL = 3.5f, winR = 5.5f, winB = 0.9f, winT = 2.1f;
        float left = -hx - WallT, right = hx + WallT;
        Box(p, "Wand_Vorne_L", new Vector3((left + winL) / 2f, WallH / 2f, z), new Vector3(winL - left, WallH, WallT), mWand);
        Box(p, "Wand_Vorne_R", new Vector3((winR + right) / 2f, WallH / 2f, z), new Vector3(right - winR, WallH, WallT), mWand);
        Box(p, "Wand_Vorne_Unten", new Vector3((winL + winR) / 2f, winB / 2f, z), new Vector3(winR - winL, winB, WallT), mWand);
        Box(p, "Wand_Vorne_Oben", new Vector3((winL + winR) / 2f, (winT + WallH) / 2f, z), new Vector3(winR - winL, WallH - winT, WallT), mWand);

        // Bestelltafel an der linken Wand (vorne)
        var tafel = Box(p, "Bestelltafel", new Vector3(-hx + 0.03f, 1.8f, -2.2f), new Vector3(0.05f, 1.2f, 2.4f), mTafel);
        Label(tafel.transform.parent.gameObject, "BESTELLUNGEN", new Vector3(-hx + 0.1f, 2.6f, -2.2f));
    }

    // ---------- Stationen ----------
    // Layout: Die Kücheninsel in der Mitte teilt die Hütte.
    // Hinten: Zutaten, Herde, Schneidebretter. Vorne: Kessel, Flaschen, Abgabe.
    // Außen herum laufen dauert -> über die Insel werfen/übergeben ist schneller.
    static void BuildStations(GameObject p)
    {
        float hx = RoomX / 2f, hz = RoomZ / 2f;

        // Zutatenkisten an der linken Wand (hinten)
        Kiste(p, "Pilze", new Vector3(-hx + 0.6f, 0f, 3.8f));
        Kiste(p, "Kraeuter", new Vector3(-hx + 0.6f, 0f, 2.5f));
        Kiste(p, "Kristalle", new Vector3(-hx + 0.6f, 0f, 1.2f));

        // Hintere Theke: Herd, Herd, Ablage, Brett, Brett
        float bz = hz - 0.45f;
        Herd(p, "Herd_1", new Vector3(-3f, 0f, bz));
        Herd(p, "Herd_2", new Vector3(-1.8f, 0f, bz));
        Station(p, "Ablage_Hinten", StationType.Ablage, new Vector3(-0.6f, 0f, bz), new Vector2(1.2f, 0.9f), mTheke, "Ablage");
        Brett(p, "Schneidebrett_1", new Vector3(0.6f, 0f, bz));
        Brett(p, "Schneidebrett_2", new Vector3(1.8f, 0f, bz));

        // Kücheninsel in der Mitte (Ablage, über die man übergibt)
        Station(p, "Kuecheninsel", StationType.Ablage, new Vector3(0f, 0f, 0f), new Vector2(9f, 1.0f), mTheke, "Kuecheninsel");

        // Vorne: zwei Kessel
        Kessel(p, "Kessel_1", new Vector3(-4f, 0f, -hz + 0.8f));
        Kessel(p, "Kessel_2", new Vector3(-2.2f, 0f, -hz + 0.8f));

        // Flaschenregal an der rechten Wand
        var regal = Box(p, "Flaschenregal", new Vector3(hx - 0.3f, 1f, -1.8f), new Vector3(0.6f, 2f, 1.6f), mRegal);
        Mark(regal, StationType.Flaschenregal);
        Label(p, "Flaschen", new Vector3(hx - 0.3f, 2.4f, -1.8f));

        // Abgabe am Fenster
        var abgabe = Box(p, "Abgabe", new Vector3(4.5f, CounterH + 0.05f, -hz + 0.3f), new Vector3(2f, 0.1f, 0.6f), mAbgabe);
        Mark(abgabe, StationType.Abgabe);
        Box(abgabe.transform.parent.gameObject, "Abgabe_Unterbau", new Vector3(4.5f, CounterH / 2f, -hz + 0.3f), new Vector3(2f, CounterH, 0.6f), mTheke);
        Label(p, "ABGABE", new Vector3(4.5f, 2.3f, -hz + 0.35f));

        // Mülleimer vorne links in der Ecke
        var muell = Cylinder(p, "Muelleimer", new Vector3(-hx + 0.5f, 0.45f, -hz + 0.5f), 0.6f, 0.9f, mMuell);
        Mark(muell, StationType.Muelleimer);
        Label(p, "Muell", new Vector3(-hx + 0.5f, 1.4f, -hz + 0.5f));
    }

    static void Kiste(GameObject p, string zutat, Vector3 pos)
    {
        var go = Box(p, "Kiste_" + zutat, pos + Vector3.up * 0.45f, new Vector3(0.9f, 0.9f, 0.9f), mKiste);
        var m = Mark(go, StationType.Zutatenkiste);
        m.zutat = zutat;
        Label(p, zutat, pos + Vector3.up * 1.3f);
    }

    static void Herd(GameObject p, string name, Vector3 pos)
    {
        Station(p, name, StationType.Herd, pos, new Vector2(1.2f, 0.9f), mHerd, "Herd");
        var pfanne = Cylinder(p, name + "_Pfanne", pos + Vector3.up * (CounterH + 0.04f), 0.5f, 0.08f, mKessel);
        Object.DestroyImmediate(pfanne.GetComponent<Collider>());
    }

    static void Brett(GameObject p, string name, Vector3 pos)
    {
        Station(p, name, StationType.Schneidebrett, pos, new Vector2(1.2f, 0.9f), mTheke, "Brett");
        var b = Box(p, name + "_Brett", pos + Vector3.up * (CounterH + 0.02f), new Vector3(0.7f, 0.04f, 0.45f), mBrett);
        Object.DestroyImmediate(b.GetComponent<Collider>());
    }

    static void Kessel(GameObject p, string name, Vector3 pos)
    {
        var parent = Group(p, name);
        Box(parent, "Feuer", pos + Vector3.up * 0.1f, new Vector3(1.1f, 0.2f, 1.1f), mFeuer);
        Cylinder(parent, "Topf", pos + Vector3.up * 0.6f, 1f, 0.8f, mKessel);
        Mark(parent, StationType.Kessel);
        Label(p, "Kessel", pos + Vector3.up * 1.5f);
    }

    static GameObject Station(GameObject p, string name, StationType type, Vector3 pos, Vector2 sizeXZ, Material mat, string label)
    {
        var go = Box(p, name, pos + Vector3.up * (CounterH / 2f), new Vector3(sizeXZ.x, CounterH, sizeXZ.y), mat);
        Mark(go, type);
        if (type != StationType.Ablage) Label(p, label, pos + Vector3.up * (CounterH + 0.6f));
        return go;
    }

    // ---------- Helfer ----------
    static GameObject Group(GameObject parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go;
    }

    static GameObject Empty(GameObject parent, string name, Vector3 pos)
    {
        var go = Group(parent, name);
        go.transform.position = pos;
        return go;
    }

    static GameObject Box(GameObject parent, string name, Vector3 center, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.position = center;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = true;
        return go;
    }

    static GameObject Cylinder(GameObject parent, string name, Vector3 center, float diameter, float height, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.position = center;
        go.transform.localScale = new Vector3(diameter, height / 2f, diameter);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = true;
        return go;
    }

    static StationMarker Mark(GameObject go, StationType type)
    {
        var m = go.AddComponent<StationMarker>();
        m.type = type;
        return m;
    }

    static void Label(GameObject parent, string text, Vector3 pos)
    {
        var go = new GameObject("Label_" + text);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = pos;
        // Schrift zeigt zur Raummitte, damit man sie von innen lesen kann
        var dir = new Vector3(pos.x, 0f, pos.z);
        if (dir.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(dir.normalized);
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = 0.04f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    static void LoadMaterials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Greybox")) AssetDatabase.CreateFolder("Assets", "Greybox");
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Greybox", "Materials");

        mBoden  = Mat("Boden",  new Color(0.36f, 0.28f, 0.22f));
        mWand   = Mat("Wand",   new Color(0.55f, 0.52f, 0.48f));
        mTheke  = Mat("Theke",  new Color(0.62f, 0.45f, 0.30f));
        mHerd   = Mat("Herd",   new Color(0.30f, 0.30f, 0.32f));
        mBrett  = Mat("Brett",  new Color(0.85f, 0.70f, 0.45f));
        mKessel = Mat("Kessel", new Color(0.12f, 0.12f, 0.14f));
        mFeuer  = Mat("Feuer",  new Color(0.95f, 0.45f, 0.10f));
        mKiste  = Mat("Kiste",  new Color(0.45f, 0.65f, 0.30f));
        mRegal  = Mat("Regal",  new Color(0.35f, 0.55f, 0.75f));
        mAbgabe = Mat("Abgabe", new Color(0.95f, 0.80f, 0.20f));
        mMuell  = Mat("Muell",  new Color(0.70f, 0.20f, 0.20f));
        mTafel  = Mat("Tafel",  new Color(0.10f, 0.14f, 0.12f));
        AssetDatabase.SaveAssets();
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
}
