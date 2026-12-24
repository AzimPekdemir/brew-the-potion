using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Hauptmenü, Pausemenü (Esc) und Einstellungen.
[RequireComponent(typeof(UIDocument))]
public class MenuController : MonoBehaviour
{
    // True, solange im Spiel das Pause- oder Einstellungsmenü offen ist
    public static bool IsOpen { get; private set; }

    VisualElement mainMenu, pauseMenu, settingsMenu;
    TextField nameField, codeField;
    Label statusLabel, codeLabel, micLabel, sensitivityValue, volumeValue, mapLabel, mapHint, pauseMapLabel, pauseMapHint;
    Button hostButton, joinButton, copyButton, mapPrev, mapNext, pauseMapPrev, pauseMapNext;
    VisualElement pauseMapBox;
    Slider sensitivitySlider, volumeSlider;

    enum Screen { Main, Pause, Settings, None }
    Screen current = Screen.Main;
    Screen settingsReturn = Screen.Main;
    bool wasInSession;

    void OnEnable()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;
        mainMenu = root.Q("mainMenu");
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
            hostButton.SetEnabled(canAct);
            joinButton.SetEnabled(canAct);
        }

        var kb = Keyboard.current;
        if (inSession && kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (current == Screen.Settings) Show(Screen.Pause);
            else if (current == Screen.Pause) Show(Screen.None);
            else Show(Screen.Pause);
        }

        UpdateMapRows(net, inSession);
        sensitivityValue.text = (GameSettings.MouseSensitivity * 10f).ToString("0.0");
        volumeValue.text = Mathf.RoundToInt(GameSettings.Volume * 100f) + " %";
        if (current == Screen.Settings) micLabel.text = MicText();
    }

    void Show(Screen screen)
    {
        current = screen;
        Toggle(mainMenu, screen == Screen.Main);
        Toggle(pauseMenu, screen == Screen.Pause);
        Toggle(settingsMenu, screen == Screen.Settings);

        bool inSession = NetworkUI.Instance != null && NetworkUI.Instance.InSession;
        IsOpen = inSession && screen != Screen.None;
        if (inSession) FirstPersonController.LockCursor(screen == Screen.None);
        else FirstPersonController.LockCursor(false);

        if (screen == Screen.Pause)
        {
            codeLabel.text = NetworkUI.Instance?.JoinCode ?? "------";
            copyButton.text = "Kopieren";
        }
    }

    static void Toggle(VisualElement e, bool visible)
    {
        if (visible) e.RemoveFromClassList("hidden");
        else e.AddToClassList("hidden");
    }

    void OpenSettings(Screen returnTo)
    {
        settingsReturn = returnTo;
        Show(Screen.Settings);
    }

    void Join() => NetworkUI.Instance?.Join(codeField.value);

    // Im Hauptmenü wählt man die Map zum Hosten, im Pausemenü wechselt sie der Host für alle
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
    }

    static void CycleMap(int dir)
    {
        int count = Maps.All.Count;
        if (count < 2) return;
        var gm = GameManager.Instance;
        bool spawned = gm != null && gm.IsSpawned;
        if (spawned && (!gm.IsServer || gm.phase.Value == GameManager.Phase.Laeuft)) return;
        int index = (Maps.Index + dir + count) % count;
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
        string n = vc.ActiveInputDeviceName;
        return string.IsNullOrEmpty(n) ? "Standard" : n;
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
