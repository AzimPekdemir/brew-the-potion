using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Platzhalter-HUD: Zeit, Punkte, Bestellungen, Meldungen. Host startet die Runde mit Enter.
public class GameHUD : MonoBehaviour
{
    GUIStyle big, sub;
    OrderCards cards;
    bool alone;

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
        if (cards == null && gm != null && gm.IsSpawned) cards = OrderCards.Create();
        cards?.Show(gm);
        if (gm == null || !gm.IsSpawned) { tracking = false; return; }
        UpdateSounds(gm);
        alone = gm.phase.Value != GameManager.Phase.Laeuft && PlayerNetwork.Alone;
        if (!gm.IsServer) return;
        var kb = Keyboard.current;
        if (kb != null && kb.enterKey.wasPressedThisFrame && gm.phase.Value != GameManager.Phase.Laeuft)
            gm.StartRoundRpc();
    }

    void OnDestroy() => cards?.Destroy();

    void UpdateSounds(GameManager gm)
    {
        var phase = gm.phase.Value;
        if (!tracking)
        {
            tracking = true;
            lastPhase = phase;
            knownOrders.Clear();
            foreach (var o in gm.orders) knownOrders.Add(o.id);
            return;
        }

        if (phase != lastPhase)
        {
            if (phase == GameManager.Phase.Laeuft) { Sfx.Play2D("runde_start", 0.8f); knownOrders.Clear(); lastTickSecond = -1; }
            else if (phase == GameManager.Phase.Ende) Sfx.Play2D(gm.delivered.Value >= gm.target ? "runde_gewonnen" : "runde_verloren", 0.9f);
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

    void OnGUI()
    {
        DrawFlash();
        var gm = GameManager.Instance;
        if (gm == null || !gm.IsSpawned || MenuController.IsOpen) return; // Pausemenü bleibt frei
        InitStyles();

        float w = Screen.width;

        // Oben Mitte: Status
        string top;
        switch (gm.phase.Value)
        {
            case GameManager.Phase.Laeuft:
                double left = System.Math.Max(0, gm.roundEnd.Value - gm.Now);
                int s = Mathf.CeilToInt((float)left);
                top = $"{s / 60}:{s % 60:00}     Traenke {gm.delivered.Value}/{gm.target}     Verpasst {gm.missed.Value}";
                break;
            case GameManager.Phase.Ende:
                top = $"Ende: {gm.delivered.Value}/{gm.target} Traenke" + (gm.IsServer ? "   (Enter = nochmal)" : "");
                break;
            default:
                top = gm.IsServer ? "Enter = Runde starten" : "Warte auf den Host...";
                break;
        }
        GUI.Label(new Rect(0, 12, w, 40), top, big);

        // Darunter vor der Runde: welche Map und was ist hier anders
        var map = Maps.Current;
        if (map != null && gm.phase.Value != GameManager.Phase.Laeuft)
        {
            string line = map.title + ": " + map.hint;
            if (alone && !string.IsNullOrEmpty(map.soloHint)) line += "\n" + map.soloHint;
            GUI.Label(new Rect(w / 2f - 380, 50, 760, 70), line, sub);
        }

        // Mitte: Meldung
        if (!string.IsNullOrEmpty(gm.Message) && Time.time < gm.MessageUntil)
            GUI.Label(new Rect(0, Screen.height * 0.3f, w, 50), gm.Message, big);
    }

    static void DrawFlash()
    {
        if (Time.time >= flashUntil) return;
        float a = (flashUntil - Time.time) / flashDuration * 0.35f;
        var prev = GUI.color;
        GUI.color = new Color(flashColor.r, flashColor.g, flashColor.b, a);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = prev;
    }

    void InitStyles()
    {
        if (big != null) return;
        big = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        big.normal.textColor = Color.white;
        sub = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperCenter, wordWrap = true };
        sub.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
    }
}
