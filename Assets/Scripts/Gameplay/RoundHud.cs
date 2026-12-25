using UnityEngine;
using UnityEngine.UIElements;

// Anzeige im Spiel: Holzschild oben (Tränke mit Sternen, Zeit, Verpasst), Zettel vor der Runde, Meldungen,
// Sterne am Rundenende und unten Fadenkreuz, Hinweis und was man in der Hand hat.
// Läuft über UI Toolkit wie das Menü. Aussehen: Assets/UI/Menu/Hud.uss
public class RoundHud
{
    const float FirstStar = 0.7f, StarGap = 0.45f, PopTime = 0.35f;
    static readonly string[] Titles = { "Zeit um!", "Nicht schlecht!", "Gut gebraut!", "Geschafft!" };

    readonly GameObject host;
    readonly VisualElement root;

    // oben
    readonly VisualElement sign, gaugeFill, clock;
    readonly VisualElement[] gaugeStars = new VisualElement[3];
    readonly Label count, missed, minutes, tens, ones;
    readonly float[] gaugePop = new float[3];
    int gaugeReached;

    // vor der Runde
    readonly VisualElement lobby;
    readonly Label lobbyTitle, lobbyHint, lobbySolo, lobbyStart;
    readonly Label[] goalTexts = new Label[3];

    // Meldung
    readonly VisualElement toast;
    readonly Label toastText;
    float toastUntil, toastSince;

    // Ergebnis
    readonly VisualElement end, endPanel;
    readonly VisualElement[] endGold = new VisualElement[3];
    readonly Label endTitle, endDelivered, endMissed, endNext, endKeys;
    float endSince = -1f;
    int endSounds;

    // unten
    readonly VisualElement crosshair, effectsBox, heldBox, heldIcon;
    readonly Label hint, effectsText, heldText;

    // Finsternis (Strafe des Nachttranks): nur ein Lichtkreis bleibt
    readonly VisualElement darkness;
    Texture2D darkTexture;

    // Was nur auf dieser Map vorkommt, und was am Rundenende freigeschaltet wurde
    readonly Label lobbyNews, endNote;

    // Nutzt dieselben Panel-Einstellungen wie das Menü; ohne Menü gibt es keine Anzeige
    public static RoundHud Create()
    {
        var menu = Object.FindAnyObjectByType<MenuController>();
        return menu != null ? new RoundHud(menu.GetComponent<UIDocument>().panelSettings) : null;
    }

    RoundHud(PanelSettings panel)
    {
        host = new GameObject("Spielanzeige");
        var doc = host.AddComponent<UIDocument>();
        doc.panelSettings = panel;
        doc.sortingOrder = -2; // unter den Bestellkarten und dem Menü
        root = doc.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.AddToClassList("hud");

        darkness = Box("hud-dark", root); // zuerst angelegt, liegt also unter allem anderen
        darkTexture = DarkTexture();
        darkness.style.backgroundImage = new StyleBackground(darkTexture);
        Display(darkness, false);

        // Schild oben
        sign = Box("hud-sign", root);
        var potions = Box("hud-col hud-col--potions", sign);
        var row = Box("hud-row", potions);
        Box("hud-flask", row);
        count = Text("hud-number", row);
        var gauge = Box("hud-gauge", potions);
        gaugeFill = Box("hud-gauge__fill", gauge);
        for (int i = 0; i < 3; i++)
        {
            gaugeStars[i] = Box("hud-gauge__star", gauge);
            gaugeStars[i].style.left = Length.Percent(50 + 25 * i);
        }
        var time = Box("hud-col hud-col--time", sign);
        Box("hud-glass", time);
        clock = Box("hud-clock", time);
        minutes = Text("hud-number hud-digit", clock);
        Text("hud-number hud-digit hud-colon", clock).text = ":";
        tens = Text("hud-number hud-digit", clock);
        ones = Text("hud-number hud-digit", clock);
        var right = Box("hud-col hud-col--missed", sign);
        Text("hud-caption", right).text = "Verpasst";
        missed = Text("hud-number hud-missed", right);

        // Zettel vor der Runde
        lobby = Box("hud-lobby", root);
        lobbyTitle = Text("hud-title", lobby);
        lobbyHint = Text("hud-text", lobby);
        lobbySolo = Text("hud-text hud-text--red", lobby);
        lobbyNews = Text("hud-text hud-news", lobby);
        var goals = Box("hud-goals", lobby);
        for (int i = 0; i < 3; i++)
        {
            var goal = Box("hud-goal", goals);
            var stars = Box("hud-goal__stars", goal);
            for (int s = 0; s <= i; s++) Box("hud-goal__star", stars);
            goalTexts[i] = Text("hud-text", goal);
        }
        lobbyStart = Text("hud-text hud-text--red hud-start", lobby);

        // Ergebnis
        end = Box("hud-end", root);
        endPanel = Box("scroll hud-end__scroll", end);
        endTitle = Text("hud-title hud-end__title", endPanel);
        var row3 = Box("hud-stars", endPanel);
        string[] places = { "hud-star hud-star--left", "hud-star hud-star--middle", "hud-star hud-star--right" };
        for (int i = 0; i < 3; i++) endGold[i] = Box("hud-star__gold", Box(places[i], row3));
        endDelivered = Line("Abgegeben", endPanel);
        endMissed = Line("Verpasst", endPanel);
        endNote = Text("hud-text hud-text--red hud-note", endPanel);
        endNext = Text("hud-text hud-next", endPanel);
        endKeys = Text("hud-text hud-keys", endPanel);

        // Meldung (nach dem Ergebnis angelegt, liegt also darüber)
        toast = Box("hud-toast", root);
        toastText = Text("hud-toast__text", Box("hud-toast__slip", toast));

        // Unten
        crosshair = Box("hud-crosshair", root);
        hint = Text("hud-hint", root);
        var bottom = Box("hud-bottom", root);
        effectsBox = Box("hud-effects", bottom);
        effectsText = Text("hud-effects__text", effectsBox);
        heldBox = Box("hud-held", bottom);
        heldIcon = Box("hud-held__icon", heldBox);
        heldText = Text("hud-held__text", heldBox);

        Display(root, false);
    }

    // z. B. "Neuer Rekord!", leer = nichts
    public void SetEndNote(string note)
    {
        endNote.text = note ?? "";
        Display(endNote, !string.IsNullOrEmpty(note));
    }

    public void Show(GameManager gm, bool alone)
    {
        bool playing = gm != null && gm.IsSpawned;
        var phase = playing ? gm.phase.Value : GameManager.Phase.Warten;
        if (phase != GameManager.Phase.Ende) endSince = -1f;
        if (phase != GameManager.Phase.Laeuft) gaugeReached = 0;

        bool visible = playing && !MenuController.IsOpen; // das Pausemenü bleibt frei
        Display(root, visible);
        if (!visible) return;

        Display(sign, phase == GameManager.Phase.Laeuft);
        Display(lobby, phase == GameManager.Phase.Warten);
        Display(end, phase == GameManager.Phase.Ende);
        if (phase == GameManager.Phase.Laeuft) UpdateSign(gm);
        else if (phase == GameManager.Phase.Ende) UpdateEnd(gm);
        else UpdateLobby(gm, alone);
        UpdateToast(gm, phase);
        UpdatePlayer(gm, phase);
    }

    public void Destroy()
    {
        if (host != null) Object.Destroy(host);
        if (darkTexture != null) Object.Destroy(darkTexture);
    }

    // Durchsichtige Mitte, außen fast schwarz
    static Texture2D DarkTexture()
    {
        const int size = 256;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude / size;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - 0.11f) / 0.23f));
                pixels[y * size + x] = new Color32(9, 5, 20, (byte)(249f * a));
            }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    void UpdateSign(GameManager gm)
    {
        float left = (float)System.Math.Max(0, gm.roundEnd.Value - gm.Now);
        int s = Mathf.CeilToInt(left);
        minutes.text = (s / 60).ToString();
        tens.text = (s % 60 / 10).ToString();
        ones.text = (s % 10).ToString();
        clock.EnableInClassList("hud-clock--hurry", s <= 30);
        // In den letzten 10 Sekunden pocht die Uhr bei jedem Schlag
        float beat = s > 0 && s <= 10 ? Mathf.Max(0f, 1f - (s - left) * 4f) : 0f;
        Grow(clock, 1f + 0.12f * beat);

        int delivered = gm.delivered.Value, target = gm.target;
        count.text = delivered + " / " + target;
        missed.text = gm.missed.Value.ToString();
        missed.EnableInClassList("hud-missed--some", gm.missed.Value > 0);
        gaugeFill.style.width = Length.Percent(GaugeFill(delivered, target) * 100f);

        int reached = GameManager.Stars(delivered, target);
        for (int i = 0; i < 3; i++)
        {
            bool on = i < reached;
            gaugeStars[i].EnableInClassList("hud-gauge__star--on", on);
            if (on && i >= gaugeReached) gaugePop[i] = Time.time;
            Grow(gaugeStars[i], on ? Pop(Time.time - gaugePop[i]) : 1f);
        }
        gaugeReached = reached;
    }

    // Füllstand so, dass die drei Sterne immer bei 50, 75 und 100 % sitzen
    static float GaugeFill(int delivered, int target)
    {
        int previous = 0;
        float from = 0f;
        for (int star = 1; star <= 3; star++)
        {
            int goal = GameManager.StarGoal(star, target);
            float to = 0.25f + 0.25f * star;
            if (delivered < goal) return from + (to - from) * (delivered - previous) / Mathf.Max(1, goal - previous);
            previous = goal;
            from = to;
        }
        return 1f;
    }

    void UpdateLobby(GameManager gm, bool alone)
    {
        var map = Maps.Current;
        lobbyTitle.text = map != null ? map.title : "Brew The Potion";
        lobbyHint.text = map != null ? map.hint : "";
        string solo = map != null && alone ? map.soloHint : "";
        lobbySolo.text = solo;
        Display(lobbySolo, !string.IsNullOrEmpty(solo));
        lobbyNews.text = News(map);
        for (int i = 0; i < 3; i++) goalTexts[i].text = "ab " + GameManager.StarGoal(i + 1, gm.target) + " Tränken";
        lobbyStart.text = gm.IsServer ? "Enter: Runde starten" : "Warte, bis der Host startet";
    }

    static string News(GameMap map)
    {
        string news = "Vorsicht, die Hexenkatze klaut Zutaten!";
        if (map == null) return news;
        int count = Recipes.Count(map);
        if (count > Recipes.Basis)
        {
            var added = Recipes.All[count - 1];
            news = "Neu hier: " + added.name + " (" + added.penaltyName + ")\n" + news;
        }
        if (map.icicles) news += "\nAchtung, von der Decke fallen Eiszapfen!";
        return news;
    }

    void UpdateEnd(GameManager gm)
    {
        if (endSince < 0f)
        {
            endSince = Time.time;
            endSounds = 0;
        }
        float t = Time.time - endSince;
        int delivered = gm.delivered.Value, target = gm.target;
        int stars = GameManager.Stars(delivered, target);

        float enter = Mathf.Clamp01(t / 0.25f);
        endPanel.style.opacity = enter;
        Grow(endPanel, 0.9f + 0.1f * enter);

        endTitle.text = Titles[stars];
        for (int i = 0; i < 3; i++) // die verdienten Sterne springen nacheinander auf
        {
            float age = t - (FirstStar + i * StarGap);
            bool lit = i < stars && age >= 0f;
            Display(endGold[i], lit);
            if (!lit) continue;
            Grow(endGold[i], Pop(age));
            if (endSounds <= i)
            {
                endSounds = i + 1;
                Sfx.Play2D("trank_fertig", 0.8f, 0.9f + 0.12f * i);
            }
        }

        endDelivered.text = delivered + " von " + target;
        endMissed.text = gm.missed.Value.ToString();
        if (stars < 3)
        {
            int need = GameManager.StarGoal(stars + 1, target) - delivered;
            endNext.text = need == 1 ? "Noch 1 Trank bis zum nächsten Stern" : "Noch " + need + " Tränke bis zum nächsten Stern";
        }
        else endNext.text = "Alle drei Sterne!";
        endKeys.text = gm.IsServer ? "Enter: nochmal spielen      Esc: andere Map" : "Der Host startet die nächste Runde";
    }

    void UpdateToast(GameManager gm, GameManager.Phase phase)
    {
        bool show = phase != GameManager.Phase.Ende && !string.IsNullOrEmpty(gm.Message) && Time.time < gm.MessageUntil;
        Display(toast, show);
        if (!show) return;
        if (gm.MessageUntil != toastUntil) // neue Meldung: kurz aufspringen
        {
            toastUntil = gm.MessageUntil;
            toastSince = Time.time;
        }
        toastText.text = gm.Message;
        toast.EnableInClassList("hud-toast--bad", gm.Message.StartsWith("Zu spät") || gm.Message.StartsWith("Falsch")
                                                || gm.Message.StartsWith("Die Katze ist") || gm.Message.StartsWith("Autsch"));
        Grow(toast, Mathf.Lerp(0.8f, 1f, (Time.time - toastSince) / 0.18f));
        toast.style.opacity = Mathf.Clamp01((gm.MessageUntil - Time.time) / 0.3f);
    }

    // Fadenkreuz, Hinweis, Strafen und was der eigene Spieler trägt
    void UpdatePlayer(GameManager gm, GameManager.Phase phase)
    {
        var client = gm.NetworkManager.LocalClient;
        var player = client != null ? client.PlayerObject : null;
        PlayerInteractor hands = null;
        if (player != null) player.TryGetComponent(out hands);
        bool aiming = hands != null && UnityEngine.Cursor.lockState == CursorLockMode.Locked && phase != GameManager.Phase.Ende;

        var item = aiming ? hands.Held : null;
        Display(crosshair, aiming);
        crosshair.EnableInClassList("hud-crosshair--full", item != null);
        string tip = aiming ? hands.Hint : null;
        hint.text = tip ?? "";
        Display(hint, !string.IsNullOrEmpty(tip));

        PlayerEffects effects = null;
        if (player != null) player.TryGetComponent(out effects);
        float dark = effects != null && phase == GameManager.Phase.Laeuft ? effects.Darkness : 0f;
        Display(darkness, dark > 0.001f);
        darkness.style.opacity = dark;

        string penalties = aiming && effects != null ? effects.ActiveText : "";
        effectsText.text = penalties;
        Display(effectsBox, !string.IsNullOrEmpty(penalties));

        Display(heldBox, item != null);
        if (item == null) return;
        heldText.text = item.DisplayName;
        bool bottle = item.GetComponent<PotionBottle>() != null;
        var picture = !bottle && item.IsIngredient ? IngredientIcons.Tex(item.IngredientCode) : null;
        heldIcon.EnableInClassList("hud-held__icon--flasche", bottle);
        heldIcon.style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.Null);
        Display(heldIcon, bottle || picture != null);
    }

    // Kurz größer und zurück, wenn etwas neu aufleuchtet
    static float Pop(float age)
    {
        if (age >= PopTime) return 1f;
        float rest = 1f - Mathf.Clamp01(age / PopTime);
        return 1f + 1.1f * rest * rest;
    }

    static void Grow(VisualElement element, float factor) => element.style.scale = new Scale(new Vector3(factor, factor, 1f));

    static void Display(VisualElement element, bool on) => element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

    static VisualElement Box(string classes, VisualElement parent)
    {
        var element = new VisualElement { pickingMode = PickingMode.Ignore };
        foreach (var name in classes.Split(' ')) element.AddToClassList(name);
        parent.Add(element);
        return element;
    }

    static Label Text(string classes, VisualElement parent)
    {
        var label = new Label { pickingMode = PickingMode.Ignore };
        foreach (var name in classes.Split(' ')) label.AddToClassList(name);
        parent.Add(label);
        return label;
    }

    static Label Line(string caption, VisualElement parent)
    {
        var line = Box("hud-line", parent);
        Text("hud-line__text", line).text = caption;
        return Text("hud-line__text", line);
    }
}
