using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Services.Authentication;
using UnityEngine;

// Schaltet Steuerung und Kamera nur für den eigenen Spieler ein, zeigt Namen über den Köpfen.
// Der Server vergibt den Startpunkt.
public class PlayerNetwork : NetworkBehaviour
{
    public GameObject cameraObject;
    public Renderer[] bodyRenderers;

    public readonly NetworkVariable<FixedString32Bytes> playerName = new NetworkVariable<FixedString32Bytes>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    public readonly NetworkVariable<FixedString64Bytes> voiceId = new NetworkVariable<FixedString64Bytes>(
        default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    TextMesh nameTag;
    Vector3 startPosition;
    Quaternion startRotation = Quaternion.identity;
    static readonly Color SpeakingColor = new Color(0.85f, 0.64f, 0.25f);

    void Awake()
    {
        var go = new GameObject("NameTag");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 2.38f, 0f); // über den Hutspitzen
        nameTag = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        nameTag.font = font;
        nameTag.fontSize = 48;
        nameTag.characterSize = 0.035f;
        nameTag.anchor = TextAnchor.MiddleCenter;
        nameTag.alignment = TextAlignment.Center;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            string n = GameSettings.PlayerName;
            if (n.Length > 28) n = n.Substring(0, 28);
            playerName.Value = n;
            if (AuthenticationService.Instance.IsSignedIn) voiceId.Value = AuthenticationService.Instance.PlayerId;

            cameraObject.SetActive(true);
            GetComponent<FirstPersonController>().enabled = true;
            foreach (var r in bodyRenderers) r.enabled = false; // eigenen Körper nicht sehen
            nameTag.gameObject.SetActive(false);
            if (NetworkUI.Instance != null) NetworkUI.Instance.SetLobbyCamera(false);
        }
        else
        {
            cameraObject.SetActive(false);
            GetComponent<FirstPersonController>().enabled = false;
        }

        if (IsServer) MoveToSpawn(NetworkManager.ConnectedClientsList.Count - 1);
    }

    // Server: an den Startpunkt der gewählten Map setzen
    public void MoveToSpawn(int index)
    {
        var map = Maps.Current;
        Vector3 pos = new Vector3(index * 1.5f, 0f, 2.5f);
        Quaternion rot = Quaternion.identity;
        if (map != null && map.spawnPoints != null && map.spawnPoints.Length > 0)
        {
            var point = map.spawnPoints[index % map.spawnPoints.Length];
            pos = point.position;
            rot = point.rotation;
        }
        TeleportRpc(pos, rot);
    }

    // True, solange nur ein Spieler da ist
    public static bool Alone => FindObjectsByType<PlayerNetwork>(FindObjectsSortMode.None).Length == 1;

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            if (NetworkUI.Instance != null) NetworkUI.Instance.SetLobbyCamera(true);
            FirstPersonController.LockCursor(false);
        }
    }

    void LateUpdate()
    {
        if (!IsSpawned || IsOwner || nameTag == null) return;
        nameTag.text = playerName.Value.ToString();
        bool tiny = TryGetComponent<PlayerAvatar>(out var avatar) && avatar.IsTiny;
        nameTag.transform.localPosition = new Vector3(0f, tiny ? 1.55f : 2.38f, 0f);
        bool speaking = VoiceChat.Instance != null && VoiceChat.Instance.IsSpeaking(voiceId.Value.ToString());
        nameTag.color = speaking ? SpeakingColor : Color.white;
        var cam = Camera.main;
        if (cam != null) nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - cam.transform.position);
    }

    [Rpc(SendTo.Owner)]
    void TeleportRpc(Vector3 position, Quaternion rotation)
    {
        startPosition = position;
        startRotation = rotation;
        Warp(position, rotation);
    }

    // Nur beim Besitzer: auf der Moor-Map ins Wasser gefallen?
    void Update()
    {
        if (!IsSpawned || !IsOwner) return;
        var map = Maps.Current;
        if (map != null && map.water && transform.position.y < map.waterLevel - 0.6f) FallIntoWater(map);
    }

    // Zurück zum Startpunkt: was in der Hand war, ist weg, und man ist kurz langsam
    void FallIntoWater(GameMap map)
    {
        var splash = new Vector3(transform.position.x, map.waterLevel, transform.position.z);
        if (TryGetComponent<PlayerInteractor>(out var interactor)) interactor.LoseHeld();
        Warp(startPosition, startRotation);
        if (TryGetComponent<PlayerEffects>(out var effects)) effects.Apply(PenaltyEffect.Langsamkeit, 3f);
        if (GameManager.Instance != null) GameManager.Instance.FellRpc(splash);
    }

    // Nur beim Besitzer: sofort an eine andere Stelle
    public void Warp(Vector3 position, Quaternion rotation)
    {
        var cc = GetComponent<CharacterController>();
        cc.enabled = false;
        GetComponent<NetworkTransform>().Teleport(position, rotation, transform.localScale);
        cc.enabled = true;
        if (TryGetComponent<FirstPersonController>(out var mover)) mover.StopFall();
    }
}
