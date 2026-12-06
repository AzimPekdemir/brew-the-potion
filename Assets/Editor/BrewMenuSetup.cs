using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

// Menü: Brew The Potion > Menü einrichten
public static class BrewMenuSetup
{
    [MenuItem("Brew The Potion/Menü einrichten")]
    public static void Setup()
    {
        const string panelPath = "Assets/UI/PanelSettings.asset";
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
        if (panel == null)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(panel, panelPath);
        }
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/Menu/MenuTheme.tss");
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1920, 1080);
        panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panel.match = 0.5f;
        EditorUtility.SetDirty(panel);

        var go = GameObject.Find("Menu");
        if (go == null)
        {
            go = new GameObject("Menu");
            Undo.RegisterCreatedObjectUndo(go, "Menu");
        }
        var doc = go.GetComponent<UIDocument>();
        if (doc == null) doc = go.AddComponent<UIDocument>();
        doc.panelSettings = panel;
        doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Menu/Menu.uxml");
        if (go.GetComponent<MenuController>() == null) go.AddComponent<MenuController>();
        EditorUtility.SetDirty(doc);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("Brew The Potion: Menü eingerichtet.");
    }
}
