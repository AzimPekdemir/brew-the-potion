using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Verbindet die Anzeige (RoundHud, OrderCards), die Kunden und die Störenfriede mit der Runde, spielt die
// Rundentöne, merkt sich das Ergebnis und färbt bei Strafen kurz den Bildschirm.
// Der Host startet die Runde mit Enter.
public class GameHUD : MonoBehaviour
{
    OrderCards cards;
    RoundHud hud;
    Customers customers;
    Chaos chaos;

    static Color flashColor;
    static float flashUntil, flashDuration = 1f;

    bool tracking;
    GameManager.Phase lastPhase;
    int lastTickSecond = -1;
    readonly HashSet<int> knownOrders = new HashSet<int>();

    // Bildschirm kurz einfärben, z. B. bei einer Strafe
    public static void Flash(Color color, float duration)
    {
        flashColor = color;
        flashDuration = duration;
        flashUntil = Time.time + duration;
    }

    // Ohne Domain Reload bliebe der Blitz sonst im Editor bis in den nächsten Start hängen
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => flashUntil = 0f;

    void Update()
    {
        var gm = GameManager.Instance;
        bool running = gm != null && gm.IsSpawned;
        if (running && cards == null) cards = OrderCards.Create();
        if (running && hud == null) hud = RoundHud.Create();
        if (running && customers == null) customers = Customers.Create();
        if (running && chaos == null) chaos = Chaos.Create();
        cards?.Show(gm);
        if (customers != null) customers.Show(gm);
        if (chaos != null) chaos.Show(gm);
        hud?.Show(gm, running && gm.phase.Value == GameManager.Phase.Warten && PlayerNetwork.Alone);
        if (!running) { tracking = false; return; }
        UpdateSounds(gm);
        if (!gm.IsServer) return;
        var kb = Keyboard.current;
        if (kb != null && kb.enterKey.wasPressedThisFrame && gm.phase.Value != GameManager.Phase.Laeuft && !MenuController.IsOpen)
            gm.StartRoundRpc();
    }

    void OnDestroy()
    {
        cards?.Destroy();
        hud?.Destroy();
        if (customers != null) Destroy(customers.gameObject);
        if (chaos != null) Destroy(chaos.gameObject);
    }

    // Sterne und Rekord speichern (bei jedem Spieler für sich), dazu der Zettel-Hinweis
    void Record(GameManager gm)
    {
        var map = Maps.Current;
        if (map == null) return;
        var locked = new List<GameMap>();
        foreach (var m in Maps.All)
            if (!Progress.Unlocked(m.order)) locked.Add(m);

        int delivered = gm.delivered.Value;
        bool record = Progress.Record(map.order, delivered, GameManager.Stars(delivered, gm.target));
        string note = record && delivered > 0 ? "Neuer Rekord!" : "";
        foreach (var m in locked)
            if (Progress.Unlocked(m.order)) { note = m.title + " ist freigeschaltet!"; break; }
        hud?.SetEndNote(note);
    }

    void UpdateSounds(GameManager gm)
    {
        var phase = gm.phase.Value;
        if (!tracking)
        {
            tracking = true;
            lastPhase = phase;
            hud?.SetEndNote("");
            knownOrders.Clear();
            foreach (var o in gm.orders) knownOrders.Add(o.id);
            return;
        }

        if (phase != lastPhase)
        {
            if (phase == GameManager.Phase.Laeuft) { Sfx.Play2D("runde_start", 0.8f); knownOrders.Clear(); lastTickSecond = -1; }
            else if (phase == GameManager.Phase.Ende)
            {
                Record(gm);
                Sfx.Play2D(GameManager.Stars(gm.delivered.Value, gm.target) > 0 ? "runde_gewonnen" : "runde_verloren", 0.9f);
            }
            lastPhase = phase;
        }
        if (phase != GameManager.Phase.Laeuft) return;

        bool newOrder = false;
        foreach (var o in gm.orders)
            if (knownOrders.Add(o.id)) newOrder = true;
        if (newOrder) Sfx.Play2D("neue_bestellung", 0.7f);

        int left = Mathf.CeilToInt((float)System.Math.Max(0, gm.roundEnd.Value - gm.Now));
        if (left <= 10 && left > 0 && left != lastTickSecond)
        {
            Sfx.Play2D("uhr_ticken", left <= 5 ? 0.9f : 0.6f);
            lastTickSecond = left;
        }
    }

    // Strafen-Blitz über allem, auch über der Anzeige
    void OnGUI()
    {
        if (Time.time >= flashUntil) return;
        float a = (flashUntil - Time.time) / flashDuration * 0.35f;
        var prev = GUI.color;
        GUI.color = new Color(flashColor.r, flashColor.g, flashColor.b, a);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = prev;
    }
}
