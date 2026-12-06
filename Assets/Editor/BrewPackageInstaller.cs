using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

// Menü: Brew The Potion > Multiplayer-Pakete installieren
public static class BrewPackageInstaller
{
    static AddAndRemoveRequest request;

    [MenuItem("Brew The Potion/Multiplayer-Pakete installieren")]
    public static void Install()
    {
        request = Client.AddAndRemove(new[]
        {
            "com.unity.netcode.gameobjects",
            "com.unity.services.multiplayer",
            "com.unity.multiplayer.playmode"
        }, null);
        EditorApplication.update += Progress;
        Debug.Log("Brew The Potion: Installiere Multiplayer-Pakete...");
    }

    [MenuItem("Brew The Potion/Vivox installieren")]
    public static void InstallVivox()
    {
        request = Client.AddAndRemove(new[] { "com.unity.services.vivox" }, null);
        EditorApplication.update += Progress;
        Debug.Log("Brew The Potion: Installiere Vivox...");
    }

    static void Progress()
    {
        if (!request.IsCompleted) return;
        EditorApplication.update -= Progress;
        if (request.Status == StatusCode.Success)
            foreach (var p in request.Result) Debug.Log("Paket: " + p.name + " " + p.version);
        else
            Debug.LogError("Paket-Installation fehlgeschlagen: " + request.Error.message);
    }
}
