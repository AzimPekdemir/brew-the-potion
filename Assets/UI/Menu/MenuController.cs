using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Hauptmenü (mit Hosten und Beitreten), Pausemenü (Esc) und Einstellungen.
// Das Hauptmenü ist ein Ladenschild. Jede Unterseite ist eine Rolle an Ketten:
// Hosten und Beitreten links, Pause und Einstellungen in der Mitte.
[RequireComponent(typeof(UIDocument))]
public class MenuController : MonoBehaviour
{
    // True, solange im Spiel das Pause- oder Einstellungsmenü offen ist
    public static bool IsOpen { get; private set; }

    const float Sway = 0.35f; // Grad, so weit pendelt das Schild

    VisualElement column, sign, scrim, dim, nameTag, hang, hangSpacer;
    VisualElement mainMenu, hostMenu, joinMenu, pauseMenu, settingsMenu, pauseMapBox;
    TextField nameField, codeField;
    Label statusLabel, codeLabel, micLabel, sensitivityValue, volumeValue, mapLabel, mapHint, pauseMapLabel, pauseMapHint;
    Button hostButton, joinButton, copyButton, mapPrev, mapNext, pauseMapPrev, pauseMapNext, allMapsButton;
    Slider sensitivitySlider, volumeSlider, musicSlider;
    VisualElement mapProgress;
    readonly VisualElement[] mapStars = new VisualElement[3];
    Label mapRecord, musicValue;

    enum Screen { Main, Host, Join, Pause, Settings, None }
    Screen current = Screen.Main;
    Screen settingsReturn = Screen.Main;
    bool wasInSession;

    void OnEnable()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;
        column = root.Q("column");
        sign = root.Q("sign");
        scrim = root.Q("scrim");
        dim = root.Q("dim");
        nameTag = root.Q("nameTag");
        hang = root.Q("hang");
        hangSpacer = root.Q("hangSpacer");
        mainMenu = root.Q("mainMenu");
        hostMenu = root.Q("hostMenu");
        joinMenu = root.Q("joinMenu");
        pauseMenu = root.Q("pauseMenu");
        settingsMenu = root.Q("settingsMenu");

        nameField = root.Q<TextField>("nameField");
        codeField = root.Q<TextField>("codeField");
        statusLabel = root.Q<Label>("statusLabel");
        codeLabel = root.Q<Label>("codeLabel");
        micLabel = root.Q<Label>("micLabel");
        sensitivityValue = root.Q<Label>("sensitivityValue");
        volumeValue = root.Q<Label>("volumeValue");
        hostButton = root.Q<Button>("hostButton");
        joinButton = root.Q<Button>("joinButton");
        copyButton = root.Q<Button>("copyButton");
        sensitivitySlider = root.Q<Slider>("sensitivitySlider");
        volumeSlider = root.Q<Slider>("volumeSlider");
        musicSlider = root.Q<Slider>("musicSlider");
        musicValue = root.Q<Label>("musicValue");
        allMapsButton = root.Q<Button>("allMapsButton");
        mapProgress = root.Q("mapProgress");
        mapRecord = root.Q<Label>("mapRecord");
        for (int i = 0; i < 3; i++) mapStars[i] = root.Q("mapStar" + (i + 1));
        mapLabel = root.Q<Label>("mapLabel");
        mapHint = root.Q<Label>("mapHint");
        mapPrev = root.Q<Button>("mapPrevButton");
        mapNext = root.Q<Button>("mapNextButton");
        pauseMapBox = root.Q("pauseMapBox");
        pauseMapLabel = root.Q<Label>("pauseMapLabel");
        pauseMapHint = root.Q<Label>("pauseMapHint");
        pauseMapPrev = root.Q<Button>("pauseMapPrevButton");
        pauseMapNext = root.Q<Button>("pauseMapNextButton");
        mapPrev.clicked += () => CycleMap(-1);
        mapNext.clicked += () => CycleMap(1);
        pauseMapPrev.clicked += () => CycleMap(-1);
        pauseMapNext.clicked += () => CycleMap(1);

        nameField.value = GameSettings.PlayerName;
        nameField.RegisterValueChangedCallback(e =>
        {
            if (!string.IsNullOrWhiteSpace(e.newValue)) GameSettings.PlayerName = e.newValue.Trim();
        });
        codeField.RegisterValueChangedCallback(e =>
        {
            string upper = e.newValue.ToUpperInvariant();
            if (upper != e.newValue) codeField.SetValueWithoutNotify(upper);
        });
        codeField.RegisterCallback<KeyDownEvent>(e =>
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Join();
        });

        root.Q<Button>("hostMenuButton").clicked += () => Show(Screen.Host);
        root.Q<Button>("joinMenuButton").clicked += () => Show(Screen.Join);
        root.Q<Button>("hostBackButton").clicked += () => Show(Screen.Main);
        root.Q<Button>("joinBackButton").clicked += () => Show(Screen.Main);
        hostButton.clicked += () => NetworkUI.Instance?.Host();
        joinButton.clicked += Join;
        root.Q<Button>("settingsButton").clicked += () => OpenSettings(Screen.Main);
        root.Q<Button>("quitButton").clicked += Quit;

        root.Q<Button>("resumeButton").clicked += () => Show(Screen.None);
        root.Q<Button>("pauseSettingsButton").clicked += () => OpenSettings(Screen.Pause);
        root.Q<Button>("leaveButton").clicked += () => { NetworkUI.Instance?.Leave(); Show(Screen.Main); };
        copyButton.clicked += () =>
        {
            var code = NetworkUI.Instance?.JoinCode;
            if (string.IsNullOrEmpty(code)) return;
            GUIUtility.systemCopyBuffer = code;
            copyButton.text = "Kopiert";
        };

        sensitivitySlider.value = GameSettings.MouseSensitivity;
        volumeSlider.value = GameSettings.Volume;
        AddFill(sensitivitySlider);
        AddFill(volumeSlider);
        musicSlider.value = GameSettings.MusicVolume;
        AddFill(musicSlider);
        musicSlider.RegisterValueChangedCallback(e => GameSettings.MusicVolume = e.newValue);
        allMapsButton.clicked += () => Progress.AllOpen = !Progress.AllOpen;
        sensitivitySlider.RegisterValueChangedCallback(e => GameSettings.MouseSensitivity = e.newValue);
        volumeSlider.RegisterValueChangedCallback(e => GameSettings.Volume = e.newValue);
        root.Q<Button>("micPrevButton").clicked += () => CycleMic(-1);
        root.Q<Button>("micNextButton").clicked += () => CycleMic(1);
        root.Q<Button>("backButton").clicked += () => Show(settingsReturn);

        Show(Screen.Main);
    }

    void Update()
    {
        var net = NetworkUI.Instance;
        bool inSession = net != null && net.InSession;

        // Session begonnen / beendet
        if (inSession && !wasInSession) Show(Screen.None);
        if (!inSession && wasInSession) Show(Screen.Main);
        wasInSession = inSession;

        if (net != null)
        {
            statusLabel.text = net.Status;
            bool canAct = net.Ready && !net.Busy && !inSession;
            var chosen = Maps.Current;
            hostButton.SetEnabled(canAct && (chosen == null || Progress.Unlocked(chosen.order)));
            joinButton.SetEnabled(canAct);
        }
        Toggle(statusLabel, current != Screen.None && !string.IsNullOrEmpty(statusLabel.text));

        // Esc: im Spiel das Pausemenü, im Hauptmenü eine Seite zurück
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (!inSession) Show(Screen.Main);
            else if (current == Screen.Settings) Show(Screen.Pause);
            else if (current == Screen.Pause) Show(Screen.None);
            else Show(Screen.Pause);
        }

        // Nur das Ladenschild pendelt ganz leicht, auf den Zetteln hält alles still
        float angle = current == Screen.Main ? Mathf.Sin(Time.unscaledTime * 1.1f) * Sway : 0f;
        column.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));

        UpdateMapRows(net, inSession);
        sensitivityValue.text = (GameSettings.MouseSensitivity * 10f).ToString("0.0").Replace('.', ',');
        volumeValue.text = Mathf.RoundToInt(GameSettings.Volume * 100f) + " %";
        musicValue.text = Mathf.RoundToInt(GameSettings.MusicVolume * 100f) + " %";
        allMapsButton.text = Progress.AllOpen ? "Ja" : "Nein";
        if (current == Screen.Settings) micLabel.text = MicText();
    }

    void Show(Screen screen)
    {
        current = screen;
        Toggle(mainMenu, screen == Screen.Main);
        Toggle(hostMenu, screen == Screen.Host);
        Toggle(joinMenu, screen == Screen.Join);
        Toggle(pauseMenu, screen == Screen.Pause);
        Toggle(settingsMenu, screen == Screen.Settings);

        bool inSession = NetworkUI.Instance != null && NetworkUI.Instance.InSession;
        bool open = screen != Screen.None;
        // Beim Verlassen läuft die Session noch kurz: das Hauptmenü sieht trotzdem gleich richtig aus
        bool centered = screen == Screen.Settings || (inSession && screen != Screen.Main);
        // Alles außer dem Hauptmenü ist ein Zettel an langen Ketten, ohne das große Schild
        bool side = screen == Screen.Host || screen == Screen.Join;
        bool hanging = centered || side;
        column.EnableInClassList("column--center", centered);
        column.EnableInClassList("column--hang", side && !centered);
        hang.EnableInClassList("hang--wide", screen == Screen.Settings || screen == Screen.Pause);
        hang.EnableInClassList("hang--side", side);
        Toggle(column, open);
        Toggle(sign, !hanging);
        Toggle(hang, hanging);
        Toggle(hangSpacer, hanging);
        Toggle(scrim, open && !centered);
        Toggle(dim, open && centered);
        Toggle(nameTag, open && !centered);
        IsOpen = inSession && open;
        FirstPersonController.LockCursor(inSession && !open);

        if (screen == Screen.Pause)
        {
            codeLabel.text = NetworkUI.Instance?.JoinCode ?? "------";
            copyButton.text = "Kopieren";
        }
        if (screen == Screen.Join) codeField.schedule.Execute(() => codeField.Focus());
    }

    static void Toggle(VisualElement e, bool visible) => e.EnableInClassList("hidden", !visible);

    // Roter Balken bis zum Knopf, damit man auf einen Blick sieht, wie hoch der Regler steht
    static void AddFill(Slider slider)
    {
        var fill = new VisualElement { pickingMode = PickingMode.Ignore };
        fill.AddToClassList("slider__fill");
        slider.Q(className: "unity-base-slider__tracker").Add(fill);
        void Set(float v) => fill.style.width = Length.Percent(100f * Mathf.InverseLerp(slider.lowValue, slider.highValue, v));
        Set(slider.value);
        slider.RegisterValueChangedCallback(e => Set(e.newValue));
    }

    void OpenSettings(Screen returnTo)
    {
        settingsReturn = returnTo;
        Show(Screen.Settings);
    }

    void Join() => NetworkUI.Instance?.Join(codeField.value);

    // Vor dem Hosten wählt man die Map, im Pausemenü wechselt sie der Host für alle
    void UpdateMapRows(NetworkUI net, bool inSession)
    {
        var map = Maps.Current;
        if (map != null)
        {
            mapLabel.text = pauseMapLabel.text = map.title;
            mapHint.text = map.hint;
        }
        bool free = Maps.All.Count > 1 && !inSession && (net == null || !net.Busy);
        mapPrev.SetEnabled(free);
        mapNext.SetEnabled(free);

        var gm = GameManager.Instance;
        bool host = inSession && gm != null && gm.IsSpawned && gm.IsServer;
        Toggle(pauseMapBox, host);
        bool running = host && gm.phase.Value == GameManager.Phase.Laeuft;
        pauseMapPrev.SetEnabled(!running && Maps.All.Count > 1);
        pauseMapNext.SetEnabled(!running && Maps.All.Count > 1);
        pauseMapHint.text = running ? "Wechseln geht nach der Runde." : "";
        Toggle(pauseMapHint, running);
        if (current == Screen.Host && map != null) UpdateProgress(map);
    }

    // Sterne und Rekord der gewählten Map, oder was zum Freischalten fehlt
    void UpdateProgress(GameMap map)
    {
        bool open = Progress.Unlocked(map.order);
        mapProgress.EnableInClassList("progress--locked", !open);
        if (!open)
        {
            int need = Progress.Needed(map.order) - Progress.Total;
            mapRecord.text = need == 1 ? "Gesperrt: noch 1 Stern" : "Gesperrt: noch " + need + " Sterne";
            return;
        }
        int stars = Progress.Stars(map.order), best = Progress.Best(map.order);
        for (int i = 0; i < 3; i++) mapStars[i].EnableInClassList("progress__star--on", i < stars);
        mapRecord.text = best > 0 ? "Rekord: " + best : "noch nicht gespielt";
    }

    static void CycleMap(int dir)
    {
        int count = Maps.All.Count;
        if (count < 2) return;
        var gm = GameManager.Instance;
        bool spawned = gm != null && gm.IsSpawned;
        if (spawned && (!gm.IsServer || gm.phase.Value == GameManager.Phase.Laeuft)) return;
        int index = (Maps.Index + dir + count) % count;
        // Im laufenden Spiel kommen nur freigeschaltete Maps (im Hauptmenü darf man alle ansehen)
        while (spawned && index != Maps.Index && !Progress.Unlocked(Maps.All[index].order)) index = (index + dir + count) % count;
        GameSettings.Map = index;
        if (spawned) gm.SetMap(index);
        else Maps.Apply(index);
    }

    void CycleMic(int dir)
    {
        var vc = VoiceChat.Instance;
        if (vc == null) return;
        var devices = vc.InputDevices;
        if (devices.Count == 0) return;
        int index = 0;
        for (int i = 0; i < devices.Count; i++)
            if (devices[i].DeviceName == vc.ActiveInputDeviceName) { index = i; break; }
        index = (index + dir + devices.Count) % devices.Count;
        vc.SetInputDevice(devices[index]);
    }

    static string MicText()
    {
        var vc = VoiceChat.Instance;
        if (vc == null || !vc.IsReady) return "Voice nicht bereit";
        if (vc.InputDevices.Count == 0) return "Kein Mikrofon gefunden";
        // Vivox nennt seine eigenen Einträge auf Englisch
        return vc.ActiveInputDeviceName switch
        {
            null or "" or "Default System Device" => "Standard (System)",
            "Default Communication Device" => "Standard (Anrufe)",
            "No Device" => "Kein Mikrofon",
            string name => name
        };
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnDisable() => IsOpen = false;
}
