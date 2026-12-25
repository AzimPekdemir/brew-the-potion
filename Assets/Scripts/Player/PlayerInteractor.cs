using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

// Linksklick (oder E): aufheben / ablegen / aus Kiste oder Regal nehmen / hacken / Flasche füllen / Kessel auskippen.
// Rechtsklick (oder Q): werfen.
public class PlayerInteractor : NetworkBehaviour
{
    public Camera cam;
    public Transform holdPoint;
    public float reach = 2.5f;
    public float throwForce = 7f;
    public float throwUpForce = 2f;

    Pickupable held;
    string hint;
    GUIStyle style;

    void Update()
    {
        if (!IsSpawned || !IsOwner) return;
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (held != null && !held.IsSpawned) held = null; // z.B. vom Server entfernt
        if (MenuController.IsOpen || Cursor.lockState != CursorLockMode.Locked) { hint = null; return; }

        bool clickAllowed = Time.frameCount != FirstPersonController.LastLockFrame; // Klick, der nur die Maus einfängt, zählt nicht
        if (kb.eKey.wasPressedThisFrame || (clickAllowed && mouse.leftButton.wasPressedThisFrame)) Interact();
        if (held != null && (kb.qKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) Throw();
        hint = BuildHint();
    }

    public void Attach(Pickupable item)
    {
        if (held != null && held != item) return;
        held = item;
        item.LocalAttach(holdPoint);
    }

    bool Look(out RaycastHit hit)
    {
        var ray = new Ray(cam.transform.position, cam.transform.forward);
        return Physics.Raycast(ray, out hit, reach, ~0, QueryTriggerInteraction.Ignore);
    }

    void Interact()
    {
        bool hasHit = Look(out RaycastHit hit);

        if (held == null)
        {
            if (!hasHit) return;

            var item = hit.collider.GetComponentInParent<Pickupable>();
            if (item != null)
            {
                if (item.CanChopHere)
                {
                    item.ChopRpc();
                    if (TryGetComponent<PlayerAvatar>(out var figure)) figure.ChopRpc();
                }
                else item.RequestPickupRpc();
                return;
            }

            var station = hit.collider.GetComponentInParent<StationMarker>();
            if (station == null) return;
            if (station.type == StationType.Kessel)
            {
                var k = station.GetComponent<KesselStation>();
                if (k != null && k.CanEmpty) k.EmptyRpc();
                return;
            }
            Vector3 spawnPos = hit.collider.bounds.center + Vector3.up * (hit.collider.bounds.extents.y + 0.3f);
            if (station.type == StationType.Zutatenkiste) SpawnItemRpc(station.zutat, spawnPos);
            else if (station.type == StationType.Flaschenregal) SpawnItemRpc("Flasche", holdPoint.position);
            return;
        }

        if (hasHit)
        {
            var station = hit.collider.GetComponentInParent<StationMarker>();
            if (station != null)
            {
                switch (station.type)
                {
                    case StationType.Muelleimer:
                        LoseHeld();
                        return;
                    case StationType.Kessel:
                    {
                        var bottle = held.GetComponent<PotionBottle>();
                        var kessel = station.GetComponent<KesselStation>();
                        if (bottle != null)
                        {
                            if (kessel != null && kessel.IsReady && bottle.recipe.Value == PotionBottle.Empty)
                                kessel.FillBottleRpc(held.NetworkObject);
                            return; // Flaschen nicht in den Kessel legen
                        }
                        PlaceOn(hit, kessel != null && kessel.pot != null ? kessel.pot.GetComponent<Collider>() : hit.collider);
                        return;
                    }
                    case StationType.Zutatenkiste:
                    case StationType.Flaschenregal:
                        break; // dort nichts ablegen -> fallen lassen
                    default:
                        PlaceOn(hit, hit.collider);
                        return;
                }
            }
        }

        var dropped = held;
        held = null;
        dropped.LocalRelease(dropped.transform.position, dropped.transform.rotation, Vector3.zero);
    }

    void PlaceOn(RaycastHit hit, Collider surface)
    {
        var b = surface.bounds;
        float x = Mathf.Clamp(hit.point.x, b.min.x + 0.1f, b.max.x - 0.1f);
        float z = Mathf.Clamp(hit.point.z, b.min.z + 0.1f, b.max.z - 0.1f);
        if (surface != hit.collider) { x = b.center.x; z = b.center.z; }
        var item = held;
        held = null;
        var pos = new Vector3(x, b.max.y + item.HalfHeight + 0.01f, z);
        item.LocalRelease(pos, Quaternion.identity, Vector3.zero);
    }

    void Throw()
    {
        var item = held;
        held = null;
        Sfx.Play("werfen", cam.transform.position + cam.transform.forward * 0.5f, 0.5f, 0.1f);
        if (TryGetComponent<PlayerAvatar>(out var avatar)) avatar.ThrowRpc();
        item.LocalRelease(item.transform.position, item.transform.rotation,
            cam.transform.forward * throwForce + Vector3.up * throwUpForce);
    }

    // Weg mit dem, was in der Hand ist (Mülleimer, oder ins Wasser gefallen)
    public void LoseHeld()
    {
        if (held == null) return;
        var item = held;
        held = null;
        item.LocalRelease(item.transform.position, item.transform.rotation, Vector3.zero);
        item.DespawnRpc();
    }

    string BuildHint()
    {
        if (!Look(out RaycastHit hit)) return held != null ? "Klick: fallen lassen   Rechtsklick: werfen" : null;
        var item = hit.collider.GetComponentInParent<Pickupable>();
        var station = hit.collider.GetComponentInParent<StationMarker>();
        if (held == null)
        {
            if (item != null) return item.CanChopHere ? "Klick: hacken" : "Klick: " + item.DisplayName + " nehmen";
            if (station != null && station.type == StationType.Zutatenkiste) return "Klick: " + station.zutat + " nehmen";
            if (station != null && station.type == StationType.Flaschenregal) return "Klick: Flasche nehmen";
            if (station != null && station.type == StationType.Kessel)
            {
                var k = station.GetComponent<KesselStation>();
                if (k != null && k.CanEmpty) return "Klick: Kessel auskippen";
            }
            return null;
        }
        if (station != null)
        {
            if (station.type == StationType.Muelleimer) return "Klick: wegwerfen";
            if (station.type == StationType.Kessel)
            {
                var kessel = station.GetComponent<KesselStation>();
                if (held.GetComponent<PotionBottle>() != null)
                    return kessel != null && kessel.IsReady ? "Klick: Flasche fuellen" : "Kessel ist noch nicht fertig";
                return "Klick: in den Kessel   Rechtsklick: werfen";
            }
            if (station.type == StationType.Abgabe) return "Klick: abgeben";
            if (station.type != StationType.Zutatenkiste && station.type != StationType.Flaschenregal) return "Klick: ablegen   Rechtsklick: werfen";
        }
        return "Klick: fallen lassen   Rechtsklick: werfen";
    }

    [Rpc(SendTo.Server)]
    void SpawnItemRpc(string itemName, Vector3 position, RpcParams rpcParams = default)
    {
        GameObject prefab = null;
        foreach (var p in NetworkManager.NetworkConfig.Prefabs.Prefabs)
        {
            var pick = p.Prefab != null ? p.Prefab.GetComponent<Pickupable>() : null;
            if (pick != null && pick.itemName == itemName) { prefab = p.Prefab; break; }
        }
        if (prefab == null) { Debug.LogWarning("Kein Prefab für " + itemName); return; }

        ulong sender = rpcParams.Receive.SenderClientId;
        var go = Instantiate(prefab, position, Quaternion.identity);
        go.GetComponent<Pickupable>().holder.Value = sender; // vor dem Spawn setzen, damit es sofort in der Hand ist
        go.GetComponent<NetworkObject>().SpawnWithOwnership(sender);
    }

    void OnGUI()
    {
        if (!IsSpawned || !IsOwner || Cursor.lockState != CursorLockMode.Locked) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = Color.white;
        }

        float s = 6f;
        GUI.color = held != null ? Color.yellow : Color.white;
        GUI.DrawTexture(new Rect(Screen.width / 2f - s / 2f, Screen.height / 2f - s / 2f, s, s), Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (!string.IsNullOrEmpty(hint))
            GUI.Label(new Rect(0, Screen.height / 2f + 20, Screen.width, 30), hint, style);

        float y = Screen.height - 70;
        if (held != null) GUI.Label(new Rect(0, y, Screen.width, 30), "In der Hand: " + held.DisplayName, style);
        var fx = GetComponent<PlayerEffects>();
        if (fx != null && !string.IsNullOrEmpty(fx.ActiveText))
            GUI.Label(new Rect(0, y - 34, Screen.width, 30), fx.ActiveText, style);
    }
}
