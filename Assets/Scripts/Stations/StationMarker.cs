using UnityEngine;

public enum StationType
{
    Zutatenkiste,
    Herd,
    Schneidebrett,
    Kessel,
    Flaschenregal,
    Ablage,
    Abgabe,
    Muelleimer
}

// Markiert ein Objekt als Station. Wird später durch echte Stations-Logik ersetzt/erweitert.
public class StationMarker : MonoBehaviour
{
    public StationType type;
    public string zutat; // nur für Zutatenkisten, z.B. "Pilz"
}
