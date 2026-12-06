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
    static readonly Color SpeakingColor = new Color(0.85f, 0.64f, 0.25f);

    void Awake()
    {
        var go = new GameObject("NameTag");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 2.2f, 0f);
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

        if (IsServer)
        {
            int index = NetworkManager.ConnectedClientsList.Count - 1;
            var spawn = GameObject.Find("SpawnPoint_" + (index % 4 + 1));
            Vector3 pos = spawn != null ? spawn.transform.position : new Vector3(index * 1.5f, 0f, 2.5f);
            Quaternion rot = Quaternion.Euler(0f, pos.z >= 0f ? 180f : 0f, 0f); // Blick zur Kücheninsel
            TeleportRpc(pos, rot);
        }
    }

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
        bool speaking = VoiceChat.Instance != null && VoiceChat.Instance.IsSpeaking(voiceId.Value.ToString());
        nameTag.color = speaking ? SpeakingColor : Color.white;
        var cam = Camera.main;
        if (cam != null) nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - cam.transform.position);
    }

    [Rpc(SendTo.Owner)]
    void TeleportRpc(Vector3 position, Quaternion rotation)
    {
        var cc = GetComponent<CharacterController>();
        cc.enabled = false;
        GetComponent<NetworkTransform>().Teleport(position, rotation, transform.localScale);
        cc.enabled = true;
    }
}
