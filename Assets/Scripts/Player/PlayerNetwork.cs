using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

// Schaltet Steuerung und Kamera nur für den eigenen Spieler ein. Der Server vergibt den Startpunkt.
public class PlayerNetwork : NetworkBehaviour
{
    public GameObject cameraObject;
    public Renderer[] bodyRenderers;

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            cameraObject.SetActive(true);
            GetComponent<FirstPersonController>().enabled = true;
            foreach (var r in bodyRenderers) r.enabled = false; // eigenen Körper nicht sehen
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
        if (IsOwner && NetworkUI.Instance != null) NetworkUI.Instance.SetLobbyCamera(true);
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
