using System;
using System.Text;
using Unity.Netcode;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

// Proximity Voice mit Vivox: Je näher, desto lauter. M schaltet das eigene Mikro stumm.
// Wird beim Hosten/Beitreten von NetworkUI gestartet.
public class VoiceChat : MonoBehaviour
{
    public static VoiceChat Instance { get; private set; }

    [Tooltip("Ab dieser Entfernung (Meter) hört man niemanden mehr.")]
    public int audibleDistance = 12;
    [Tooltip("Bis zu dieser Entfernung volle Lautstärke.")]
    public int conversationalDistance = 2;
    public float fadeIntensity = 1f;

    public string Status { get; private set; } = "";

    string channel;
    bool subscribed;
    bool joined;
    bool userMuted;
    float forcedMuteUntil;
    float nextPositionUpdate;
    GUIStyle style;

    void Awake() => Instance = this;

    public async void JoinSession(string sessionId)
    {
        try
        {
            Status = "Voice verbindet...";
            await EnsureLoggedIn();
            channel = "brew_" + Sanitize(sessionId);
            var props = new Channel3DProperties(audibleDistance, conversationalDistance, fadeIntensity, AudioFadeModel.InverseByDistance);
            await VivoxService.Instance.JoinPositionalChannelAsync(channel, ChatCapability.AudioOnly, props);
        }
        catch (Exception e)
        {
            Status = "Voice nicht verfuegbar";
            Debug.LogException(e);
        }
    }

    public async void LeaveSession()
    {
        if (string.IsNullOrEmpty(channel)) return;
        string c = channel;
        channel = null;
        joined = false;
        try { await VivoxService.Instance.LeaveChannelAsync(c); }
        catch (Exception e) { Debug.LogWarning("Voice verlassen: " + e.Message); }
        Status = "";
    }

    public void ForceMute(float seconds) => forcedMuteUntil = Mathf.Max(forcedMuteUntil, Time.time + seconds);
    public float ForcedMuteLeft => Mathf.Max(0f, forcedMuteUntil - Time.time);

    async System.Threading.Tasks.Task EnsureLoggedIn()
    {
        if (!subscribed)
        {
            try { await VivoxService.Instance.InitializeAsync(); }
            catch (Exception e) { Debug.Log("Vivox war schon initialisiert: " + e.Message); }
            VivoxService.Instance.ChannelJoined += OnChannelJoined;
            VivoxService.Instance.ChannelLeft += OnChannelLeft;
            subscribed = true;
        }
        if (!VivoxService.Instance.IsLoggedIn)
            await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = "Hexe" });
    }

    void OnChannelJoined(string name)
    {
        if (name != channel) return;
        joined = true;
        Status = "";
    }

    void OnChannelLeft(string name)
    {
        if (name == channel) joined = false;
    }

    void Update()
    {
        if (!subscribed) return;

        var kb = Keyboard.current;
        if (joined && kb != null && kb.mKey.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked) userMuted = !userMuted;

        bool shouldMute = userMuted || Time.time < forcedMuteUntil;
        if (shouldMute != VivoxService.Instance.IsInputDeviceMuted)
        {
            if (shouldMute) VivoxService.Instance.MuteInputDevice();
            else VivoxService.Instance.UnmuteInputDevice();
        }

        if (!joined || Time.time < nextPositionUpdate) return;
        nextPositionUpdate = Time.time + 0.1f;
        var player = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClient?.PlayerObject : null;
        if (player == null) return;
        var pn = player.GetComponent<PlayerNetwork>();
        if (pn != null && pn.cameraObject != null)
            VivoxService.Instance.Set3DPosition(pn.cameraObject, channel);
    }

    void OnDestroy()
    {
        if (subscribed && VivoxService.Instance != null)
        {
            VivoxService.Instance.ChannelJoined -= OnChannelJoined;
            VivoxService.Instance.ChannelLeft -= OnChannelLeft;
        }
        if (Instance == this) Instance = null;
    }

    static string Sanitize(string s)
    {
        var sb = new StringBuilder();
        foreach (char ch in s) if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-') sb.Append(ch);
        return sb.ToString();
    }

    void OnGUI()
    {
        if (!subscribed || (string.IsNullOrEmpty(channel) && string.IsNullOrEmpty(Status))) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.LowerRight };
            style.normal.textColor = Color.white;
        }
        string text;
        if (!string.IsNullOrEmpty(Status)) text = Status;
        else if (Time.time < forcedMuteUntil) text = $"Stumm (Strafe {Mathf.CeilToInt(ForcedMuteLeft)}s)";
        else text = userMuted ? "Mikro aus (M)" : "Mikro an (M)";
        GUI.Label(new Rect(Screen.width - 320, Screen.height - 40, 300, 30), text, style);
    }
}
