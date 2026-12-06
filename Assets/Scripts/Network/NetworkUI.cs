using System;
using System.IO;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

// Platzhalter-Menü: Spiel hosten oder mit Code beitreten (über Unity Relay).
public class NetworkUI : MonoBehaviour
{
    public static NetworkUI Instance { get; private set; }

    public GameObject lobbyCamera;
    public int maxPlayers = 4;

    [Tooltip("Nur im Editor: Virtuelle Spieler (Multiplayer Play Mode) treten dem Host automatisch bei.")]
    public bool devAutoJoin = true;

    ISession session;
    string joinCode = "";
    string status = "Melde an...";
    bool ready;
    bool busy;

    void Awake()
    {
        Instance = this;
        if (GetComponent<VoiceChat>() == null) gameObject.AddComponent<VoiceChat>();
    }

    async void Start()
    {
        try
        {
            await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            ready = true;
            status = "Bereit";
#if UNITY_EDITOR
            if (devAutoJoin && !DevIsClone) TryDeleteDevCode();
#endif
        }
        catch (Exception e)
        {
            status = "Anmeldung fehlgeschlagen: " + e.Message;
            Debug.LogException(e);
        }
    }

    public void SetLobbyCamera(bool active)
    {
        if (lobbyCamera != null) lobbyCamera.SetActive(active);
    }

    public async void Host()
    {
        busy = true;
        status = "Erstelle Spiel...";
        try
        {
            var options = new SessionOptions { MaxPlayers = maxPlayers }.WithRelayNetwork();
            session = await MultiplayerService.Instance.CreateSessionAsync(options);
            status = "Hoste";
            VoiceChat.Instance?.JoinSession(session.Id);
            Debug.Log("Brew The Potion: Join-Code " + session.Code);
#if UNITY_EDITOR
            if (devAutoJoin) WriteDevCode(session.Code);
#endif
        }
        catch (Exception e)
        {
            status = "Hosten fehlgeschlagen: " + e.Message;
            Debug.LogException(e);
        }
        busy = false;
    }

    public async void Join(string code)
    {
        busy = true;
        status = "Trete bei...";
        try
        {
            session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
            status = "Verbunden";
            VoiceChat.Instance?.JoinSession(session.Id);
        }
        catch (Exception e)
        {
            status = "Beitreten fehlgeschlagen: " + e.Message;
            Debug.LogException(e);
        }
        busy = false;
    }

    public async void Leave()
    {
        if (session == null) return;
        busy = true;
        VoiceChat.Instance?.LeaveSession();
        try { await session.LeaveAsync(); }
        catch (Exception e) { Debug.LogException(e); }
        session = null;
        SetLobbyCamera(true);
        status = "Bereit";
        busy = false;
    }

    public string JoinCode => session?.Code;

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
        if (!devAutoJoin || !DevIsClone || !ready || busy || session != null) return;
        if (Time.unscaledTime < nextDevCheck) return;
        nextDevCheck = Time.unscaledTime + 1f;
        try
        {
            if (!File.Exists(DevCodeFile)) return;
            if ((DateTime.Now - File.GetLastWriteTime(DevCodeFile)).TotalMinutes > 5) return;
            string code = File.ReadAllText(DevCodeFile).Trim();
            if (code.Length == 0 || code == lastDevCode) return;
            lastDevCode = code;
            joinCode = code;
            Join(code);
        }
        catch { }
    }
#endif

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnGUI()
    {
        GUI.skin.label.fontSize = 18;
        GUI.skin.button.fontSize = 18;
        GUI.skin.textField.fontSize = 18;

        if (session == null)
        {
            GUILayout.BeginArea(new Rect(20, 20, 320, 220), GUI.skin.box);
            GUILayout.Label("Brew The Potion");
            GUILayout.Label(status);
            GUI.enabled = ready && !busy;
            if (GUILayout.Button("Spiel hosten", GUILayout.Height(36))) Host();
            GUILayout.Space(8);
            GUILayout.Label("Code:");
            joinCode = GUILayout.TextField(joinCode, 12, GUILayout.Height(30));
            if (GUILayout.Button("Beitreten", GUILayout.Height(36)) && joinCode.Trim().Length > 0) Join(joinCode);
            GUI.enabled = true;
            GUILayout.EndArea();
        }
        else
        {
            GUILayout.BeginArea(new Rect(20, Screen.height - 100, 260, 90));
            GUILayout.Label("Code: " + session.Code);
            if (Cursor.lockState != CursorLockMode.Locked && GUILayout.Button("Verlassen")) Leave();
            GUILayout.EndArea();
        }
    }
}
