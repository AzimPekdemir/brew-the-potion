using UnityEngine;

// Bestes Ergebnis je Map und das Freischalten (PlayerPrefs, jeder Spieler für sich).
// Jede weitere Map braucht insgesamt zwei Sterne mehr; der Host wählt nur unter seinen freien Maps.
public static class Progress
{
    public static int Stars(int order) => PlayerPrefs.GetInt("stars_" + order, 0);
    public static int Best(int order) => PlayerPrefs.GetInt("best_" + order, 0);

    public static int Total
    {
        get
        {
            int total = 0;
            foreach (var map in Maps.All) total += Stars(map.order);
            return total;
        }
    }

    public static int Needed(int order) => order * 2;

    // Schalter in den Einstellungen, z. B. zum Ausprobieren
    public static bool AllOpen
    {
        get => PlayerPrefs.GetInt("allMapsOpen", 0) != 0;
        set { PlayerPrefs.SetInt("allMapsOpen", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static bool Unlocked(int order) => AllOpen || Total >= Needed(order);

    // Ergebnis einer Runde merken. true: so viele Tränke gab es hier noch nie
    public static bool Record(int order, int delivered, int stars)
    {
        bool record = delivered > Best(order);
        if (record) PlayerPrefs.SetInt("best_" + order, delivered);
        if (stars > Stars(order)) PlayerPrefs.SetInt("stars_" + order, stars);
        PlayerPrefs.Save();
        return record;
    }
}
