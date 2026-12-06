using UnityEngine;
using UnityEngine.InputSystem;

// Platzhalter-HUD: Zeit, Punkte, Bestellungen, Meldungen. Host startet die Runde mit Enter.
public class GameHUD : MonoBehaviour
{
    GUIStyle big, normal, small, box;

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null || !gm.IsSpawned || !gm.IsServer) return;
        var kb = Keyboard.current;
        if (kb != null && kb.enterKey.wasPressedThisFrame && gm.phase.Value != GameManager.Phase.Laeuft)
            gm.StartRoundRpc();
    }

    void OnGUI()
    {
        var gm = GameManager.Instance;
        if (gm == null || !gm.IsSpawned) return;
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

        // Rechts: Bestellungen
        if (gm.phase.Value == GameManager.Phase.Laeuft)
        {
            float y = 60;
            foreach (var o in gm.orders)
            {
                var r = Recipes.All[o.recipe];
                int secs = Mathf.CeilToInt((float)System.Math.Max(0, o.expires - gm.Now));
                var prev = GUI.color;
                GUI.color = secs <= 15 ? new Color(1f, 0.5f, 0.5f) : Color.white;
                GUI.Box(new Rect(w - 330, y, 310, 62), GUIContent.none, box);
                GUI.Label(new Rect(w - 320, y + 4, 290, 26), $"{r.name}   {secs}s", normal);
                GUI.Label(new Rect(w - 320, y + 32, 290, 24), r.IngredientList, small);
                GUI.color = prev;
                y += 68;
            }
        }

        // Mitte: Meldung
        if (!string.IsNullOrEmpty(gm.Message) && Time.time < gm.MessageUntil)
            GUI.Label(new Rect(0, Screen.height * 0.3f, w, 50), gm.Message, big);
    }

    void InitStyles()
    {
        if (big != null) return;
        big = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        big.normal.textColor = Color.white;
        normal = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
        normal.normal.textColor = Color.white;
        small = new GUIStyle(GUI.skin.label) { fontSize = 14 };
        small.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
        box = new GUIStyle(GUI.skin.box);
    }
}
