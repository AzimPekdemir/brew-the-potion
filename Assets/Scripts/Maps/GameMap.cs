using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// Eine Map in der Szene. Alle Maps stehen nebeneinander, gezeigt wird immer nur die gewählte.
// Angelegt von "Brew The Potion > Maps einrichten".
public class GameMap : MonoBehaviour
{
    public int order;
    public string title;
    public string hint;
    public string soloHint;

    [Header("Runde")]
    public float roundDuration = 180f;
    public float orderDuration = 60f;
    public int maxOrders = 4;
    public int target = 10;

    [Header("Ort")]
    public Transform[] spawnPoints;
    public Collider delivery;
    public GameObject[] visuals; // ausgeschaltet, solange eine andere Map gewählt ist

    [Header("Stimmung")]
    public Color ambientSky;
    public Color ambientEquator;
    public Color ambientGround;
    public Cubemap reflection;

    [Header("Kamera im Hauptmenü")]
    public Vector3 lobbyPosition;
    public Vector3 lobbyTarget;
    public float lobbyFov = 55f;

    [Header("Boden")]
    public bool water;        // wer unter die Oberfläche fällt, ist hineingefallen (Moor)
    public float waterLevel;  // Höhe der Wasseroberfläche in der Welt
    public bool softLanding;  // Zutaten bleiben beim Aufkommen liegen (schmale Stege, Schnee), statt weiterzurollen

    [Header("Kundschaft")]
    public Vector3[] customerSpots;      // Standplätze hinter der Theke (Welt), die Kunden schauen nach +z
    public Vector3 customerEntry;        // von dort kommen sie, gerechnet ab dem Standplatz
    public Vector3 customerBubble;       // Sprechblase über dem Kopf, gerechnet ab dem Standplatz
    public float customerScale = 1f;

    [Header("Besonderheiten")]
    public int recipes = 4;   // so viele Rezepte (vom Anfang der Liste) gibt es hier
    public bool icicles;      // Eiszapfen fallen von der Decke
}

// Welche Maps es gibt und welche gerade gilt
public static class Maps
{
    static GameMap[] all;

    public static int Index { get; private set; }

    public static IReadOnlyList<GameMap> All
    {
        get
        {
            if (all == null || all.Length == 0 || all[0] == null)
                all = Object.FindObjectsByType<GameMap>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                            .OrderBy(m => m.order).ToArray();
            return all;
        }
    }

    public static GameMap Current => All.Count > 0 ? All[Mathf.Clamp(Index, 0, All.Count - 1)] : null;

    public static void Apply(int index)
    {
        var list = All;
        if (list.Count == 0) return;
        Index = Mathf.Clamp(index, 0, list.Count - 1);
        var current = list[Index];

        foreach (var map in list)
            foreach (var visual in map.visuals)
                if (visual != null) visual.SetActive(map == current);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = current.ambientSky;
        RenderSettings.ambientEquatorColor = current.ambientEquator;
        RenderSettings.ambientGroundColor = current.ambientGround;
        if (current.reflection != null)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = current.reflection;
        }

        var lobby = NetworkUI.Instance != null ? NetworkUI.Instance.lobbyCamera : null;
        if (lobby == null) return;
        lobby.transform.SetPositionAndRotation(current.lobbyPosition,
            Quaternion.LookRotation(current.lobbyTarget - current.lobbyPosition));
        if (lobby.TryGetComponent<Camera>(out var cam)) cam.fieldOfView = current.lobbyFov;
    }

    // Für die Einrichtungs-Menüs, nachdem Objekte neu angelegt wurden
    public static void Refresh() => all = null;

    // Domain Reload ist aus: beim Start des Play-Modus zurücksetzen
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        all = null;
        Index = 0;
    }
}
