using System;
using System.Collections.Generic;
using Unity.Services.Authentication;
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
    readonly Dictionary<string, VivoxParticipant> participants = new Dictionary<string, VivoxParticipant>();

    public bool IsReady => subscribed && VivoxService.Instance.IsLoggedIn;

    void Awake() => Instance = this;

    // Nach der Anmeldung schon im Menü aufrufen, damit Mikrofone auswählbar sind.
    public async void Prepare()
    {
        try
        {
            await EnsureLoggedIn();
            ApplyVolume(GameSettings.Volume);
            await ApplySavedMic();
        }
        catch (Exception e) { Debug.LogWarning("Voice vorbereiten: " + e.Message); }
    }

    public void ApplyVolume(float volume01)
    {
        if (!IsReady) return;
        VivoxService.Instance.SetOutputDeviceVolume(Mathf.RoundToInt(Mathf.Lerp(-50f, 0f, volume01)));
    }

    public IReadOnlyList<VivoxInputDevice> InputDevices =>
        IsReady ? (IReadOnlyList<VivoxInputDevice>)VivoxService.Instance.AvailableInputDevices : Array.Empty<VivoxInputDevice>();

    public string ActiveInputDeviceName => IsReady && VivoxService.Instance.ActiveInputDevice != null
        ? VivoxService.Instance.ActiveInputDevice.DeviceName : "";

    public async void SetInputDevice(VivoxInputDevice device)
    {
        if (!IsReady || device == null) return;
        try
        {
            await VivoxService.Instance.SetActiveInputDeviceAsync(device);
            GameSettings.MicDevice = device.DeviceName;
        }
        catch (Exception e) { Debug.LogWarning("Mikrofon wechseln: " + e.Message); }
    }

    async System.Threading.Tasks.Task ApplySavedMic()
    {
        string saved = GameSettings.MicDevice;
        if (string.IsNullOrEmpty(saved)) return;
        foreach (var d in VivoxService.Instance.AvailableInputDevices)
            if (d.DeviceName == saved) { await VivoxService.Instance.SetActiveInputDeviceAsync(d); return; }
    }

    public bool IsSpeaking(string voiceId) =>
        !string.IsNullOrEmpty(voiceId) && participants.TryGetValue(voiceId, out var p) && p.SpeechDetected;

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
            VivoxService.Instance.ParticipantAddedToChannel += OnParticipantAdded;
            VivoxService.Instance.ParticipantRemovedFromChannel += OnParticipantRemoved;
            subscribed = true;
        }
        if (!VivoxService.Instance.IsLoggedIn)
            await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = AuthenticationService.Instance.PlayerId });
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
        participants.Clear();
    }

    void OnParticipantAdded(VivoxParticipant p)
    {
        if (p.ChannelName == channel) participants[p.DisplayName] = p;
    }

    void OnParticipantRemoved(VivoxParticipant p)
    {
        if (participants.TryGetValue(p.DisplayName, out var existing) && existing == p) participants.Remove(p.DisplayName);
    }

    void Update()
    {
        if (!subscribed) return;

        var kb = Keyboard.current;
        if (joined && kb != null && kb.mKey.wasPressedThisFrame && !MenuController.IsOpen && Cursor.lockState == CursorLockMode.Locked) userMuted = !userMuted;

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
            VivoxService.Instance.ParticipantAddedToChannel -= OnParticipantAdded;
            VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipantRemoved;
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
        if (!subscribed || MenuController.IsOpen || string.IsNullOrEmpty(channel)) return;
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
