using System;
using System.IO;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

// Spiel hosten oder mit Code beitreten (über Unity Relay). Die Oberfläche dazu ist der MenuController.
public class NetworkUI : MonoBehaviour
{
    public static NetworkUI Instance { get; private set; }

    public GameObject lobbyCamera;
    public int maxPlayers = 4;

    [Tooltip("Nur im Editor: Virtuelle Spieler (Multiplayer Play Mode) treten dem Host automatisch bei.")]
    public bool devAutoJoin = true;

    ISession session;

    public string Status { get; private set; } = "Melde an...";
    public bool Ready { get; private set; }
    public bool Busy { get; private set; }
    public bool InSession => session != null;
    public string JoinCode => session?.Code;

    void Awake()
    {
        Instance = this;
        if (GetComponent<VoiceChat>() == null) gameObject.AddComponent<VoiceChat>();
        if (GetComponent<Music>() == null) gameObject.AddComponent<Music>();
    }

    async void Start()
    {
        GameSettings.Apply();
        Maps.Apply(GameSettings.Map);
        try
        {
            await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            Ready = true;
            Status = "";
#if UNITY_EDITOR
            if (devAutoJoin && !DevIsClone) TryDeleteDevCode();
#endif
            VoiceChat.Instance?.Prepare();
        }
        catch (Exception e)
        {
            Status = "Anmeldung fehlgeschlagen. Internetverbindung prüfen.";
            Debug.LogException(e);
        }
    }

    public void SetLobbyCamera(bool active)
    {
        if (lobbyCamera != null) lobbyCamera.SetActive(active);
    }

    public async void Host()
    {
        if (!Ready || Busy || InSession) return;
        Busy = true;
        Status = "Erstelle Spiel...";
        try
        {
            var options = new SessionOptions { MaxPlayers = maxPlayers }.WithRelayNetwork();
            session = await MultiplayerService.Instance.CreateSessionAsync(options);
            Status = "";
            Debug.Log("Brew The Potion: Join-Code " + session.Code);
            VoiceChat.Instance?.JoinSession(session.Id);
#if UNITY_EDITOR
            if (devAutoJoin) WriteDevCode(session.Code);
#endif
        }
        catch (Exception e)
        {
            Status = "Hosten fehlgeschlagen: " + e.Message;
            Debug.LogException(e);
        }
        Busy = false;
    }

    public async void Join(string code)
    {
        if (!Ready || Busy || InSession || string.IsNullOrWhiteSpace(code)) return;
        Busy = true;
        Status = "Trete bei...";
        try
        {
            session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
            Status = "";
            VoiceChat.Instance?.JoinSession(session.Id);
        }
        catch (Exception e)
        {
            Status = "Beitreten fehlgeschlagen. Code prüfen.";
            Debug.LogException(e);
        }
        Busy = false;
    }

    public async void Leave()
    {
        if (session == null) return;
        Busy = true;
        VoiceChat.Instance?.LeaveSession();
        try { await session.LeaveAsync(); }
        catch (Exception e) { Debug.LogException(e); }
        session = null;
        SetLobbyCamera(true);
        Status = "";
        Busy = false;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

#if UNITY_EDITOR
    // ----- Nur Editor: automatisches Beitreten für Tests mit Multiplayer Play Mode -----
    static bool DevIsClone => Application.dataPath.Replace('\\', '/').Contains("/Library/VP/");

    static string DevCodeFile
    {
        get
        {
            string data = Application.dataPath.Replace('\\', '/');
            int vp = data.IndexOf("/Library/VP/", StringComparison.Ordinal);
            string root = vp >= 0 ? data.Substring(0, vp) : Directory.GetParent(data).FullName;
            return Path.Combine(root, "Temp", "brew_dev_joincode.txt");
        }
    }

    static void WriteDevCode(string code)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(DevCodeFile)); File.WriteAllText(DevCodeFile, code); }
        catch (Exception e) { Debug.LogWarning("Dev-Code konnte nicht geschrieben werden: " + e.Message); }
    }

    static void TryDeleteDevCode()
    {
        try { if (File.Exists(DevCodeFile)) File.Delete(DevCodeFile); } catch { }
    }

    float nextDevCheck;
    string lastDevCode;

    void Update()
    {
        if (!devAutoJoin || !DevIsClone || !Ready || Busy || InSession) return;
        if (Time.unscaledTime < nextDevCheck) return;
        nextDevCheck = Time.unscaledTime + 1f;
        try
        {
            if (!File.Exists(DevCodeFile)) return;
            if ((DateTime.Now - File.GetLastWriteTime(DevCodeFile)).TotalMinutes > 5) return;
            string code = File.ReadAllText(DevCodeFile).Trim();
            if (code.Length == 0 || code == lastDevCode) return;
            lastDevCode = code;
            Join(code);
        }
        catch { }
    }
#endif
}
