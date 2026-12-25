using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Störenfriede während der Runde (nur der Host entscheidet, alle sehen dasselbe):
// Die Hexenkatze schnappt sich ab und zu eine lose Zutat oder Flasche und läuft damit weg.
// Wer ihr nahe kommt oder sie anklickt, verscheucht sie, dann lässt sie los.
// In der Eishöhle fallen außerdem Eiszapfen von der Decke (GameMap.icicles).
public partial class GameManager
{
    public enum CatState : byte { Weg, Schnuppert, Laeuft, Flieht }

    public readonly NetworkVariable<CatState> catState = new NetworkVariable<CatState>(CatState.Weg);
    public readonly NetworkVariable<Vector3> catPosition = new NetworkVariable<Vector3>();
    public readonly NetworkVariable<float> catYaw = new NetworkVariable<float>();

    const float CatFirst = 25f, CatPause = 30f, CatPauseMore = 15f, SniffTime = 1.6f, RunTime = 7f, FleeTime = 1.3f;
    const float CatSpeed = 2.4f, FleeSpeed = 4.5f, ScareDistance = 0.9f;
    const float IcicleFirst = 15f, IcicleMin = 8f, IcicleMax = 14f;

    double catNext, catUntil, icicleNext;
    Pickupable catItem;
    string catLoot;
    Vector3 catTarget, hopFrom;
    float hop = 1f; // Sprung von der Theke auf den Boden, 1 = fertig

    void ResetChaos()
    {
        Release(); // was die Katze noch trägt, bleibt liegen
        catState.Value = CatState.Weg;
        catItem = null;
        catNext = Now + CatFirst;
        icicleNext = Now + IcicleFirst;
    }

    void UpdateChaos()
    {
        var current = Maps.Current;
        if (current != null && current.icicles && Now >= icicleNext) DropIcicle();

        switch (catState.Value)
        {
            case CatState.Weg:
                if (Now >= catNext) CatAppears();
                break;
            case CatState.Schnuppert:
                if (ScaredByPlayer()) Flee();
                else if (!StillThere(catItem)) Flee();
                else if (Now >= catUntil) Grab();
                break;
            case CatState.Laeuft:
                if (ScaredByPlayer()) Flee();
                else if (catItem == null || !catItem.IsSpawned || catItem.holder.Value != Pickupable.CatHolder) Flee();
                else if (Now >= catUntil) Escape();
                else Walk(CatSpeed);
                break;
            case CatState.Flieht:
                if (Now >= catUntil) Gone();
                else Walk(FleeSpeed);
                break;
        }
        CarryItem();
    }

    [Rpc(SendTo.Server)]
    public void ShooCatRpc()
    {
        if (catState.Value == CatState.Schnuppert || catState.Value == CatState.Laeuft) Flee();
    }

    // ----- Katze -----
    static bool StillThere(Pickupable item) => item != null && item.IsSpawned && !item.IsHeld;

    // Lose Zutaten und volle Flaschen, an denen gerade niemand steht
    void CatAppears()
    {
        var candidates = new List<Pickupable>();
        var players = PlayerPositions();
        foreach (var item in FindObjectsByType<Pickupable>(FindObjectsSortMode.None))
        {
            if (!StillThere(item)) continue;
            if (!SurfaceBelow(item.transform.position, item.HalfHeight + 0.12f, out _)) continue;
            var bottle = item.GetComponent<PotionBottle>();
            if (bottle != null ? bottle.recipe.Value == PotionBottle.Empty : !item.IsIngredient) continue;
            if (Near(players, item.transform.position, 1.7f)) continue;
            candidates.Add(item);
        }
        if (candidates.Count == 0)
        {
            catNext = Now + 4f;
            return;
        }
        catItem = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        var at = catItem.transform.position;

        // Neben die Sache setzen (auf derselben Fläche), mit Blick darauf
        var spot = new Vector3(at.x, at.y - catItem.HalfHeight, at.z);
        float start = UnityEngine.Random.Range(0f, 360f);
        for (int i = 0; i < 8; i++)
        {
            var side = Quaternion.Euler(0f, start + i * 45f, 0f) * Vector3.forward * 0.42f;
            if (!SurfaceBelow(at + side + Vector3.up * 0.3f, 1f, out var hit) || Mathf.Abs(hit.y - spot.y) > 0.12f) continue;
            spot = hit;
            break;
        }
        var look = at - spot;
        catPosition.Value = spot;
        catYaw.Value = look.sqrMagnitude > 0.01f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : start;
        catState.Value = CatState.Schnuppert;
        catUntil = Now + SniffTime;
        MessageRpc("Die Katze! Verscheucht sie!");
    }

    void Grab()
    {
        catLoot = catItem.DisplayName;
        if (catItem.NetworkObject.OwnerClientId != NetworkManager.ServerClientId)
            catItem.NetworkObject.ChangeOwnership(NetworkManager.ServerClientId);
        catItem.holder.Value = Pickupable.CatHolder;
        catState.Value = CatState.Laeuft;
        catUntil = Now + RunTime;
        NewTarget(true);
    }

    void Flee()
    {
        Release();
        catState.Value = CatState.Flieht;
        catUntil = Now + FleeTime;
        NewTarget(catPosition.Value.y > FloorHeight + 0.4f);
    }

    // Die Beute bleibt liegen, wo die Katze gerade ist
    void Release()
    {
        if (catItem != null && catItem.IsSpawned && catItem.holder.Value == Pickupable.CatHolder)
        {
            catItem.transform.position = catPosition.Value + Vector3.up * 0.3f;
            catItem.holder.Value = Pickupable.NoHolder;
        }
        catItem = null;
    }

    void Escape()
    {
        if (catItem != null && catItem.IsSpawned) catItem.NetworkObject.Despawn(true);
        catItem = null;
        MessageRpc("Die Katze ist mit " + catLoot + " abgehauen!");
        Gone();
    }

    void Gone()
    {
        catState.Value = CatState.Weg;
        catItem = null;
        catNext = Now + CatPause + UnityEngine.Random.Range(0f, CatPauseMore);
    }

    void CarryItem()
    {
        if (catState.Value != CatState.Laeuft || catItem == null || !catItem.IsSpawned) return;
        var turn = Quaternion.Euler(0f, catYaw.Value, 0f);
        catItem.transform.SetPositionAndRotation(catPosition.Value + turn * new Vector3(0f, 0.32f, 0.42f), turn); // im Maul
    }

    bool ScaredByPlayer() => Near(PlayerPositions(), catPosition.Value, ScareDistance);

    // Läuft zum Ziel; der erste Schritt von der Theke ist ein Sprung
    void Walk(float speed)
    {
        var pos = catPosition.Value;
        if (hop < 1f)
        {
            hop = Mathf.Min(1f, hop + Time.deltaTime / 0.45f);
            pos = Vector3.Lerp(hopFrom, catTarget, hop) + Vector3.up * (Mathf.Sin(hop * Mathf.PI) * 0.35f);
        }
        else
        {
            var to = catTarget - pos;
            to.y = 0f;
            if (to.magnitude < 0.15f) NewTarget(pos.y > FloorHeight + 0.4f); // oben: erst wieder runterspringen
            else
            {
                var step = to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
                var next = pos + step;
                if (SurfaceBelow(next + Vector3.up * 0.8f, 1.4f, out var floor) && IsFloor(floor.y)) next.y = floor.y;
                pos = next;
            }
        }
        var heading = pos - catPosition.Value;
        heading.y = 0f;
        if (heading.sqrMagnitude > 1e-6f)
            catYaw.Value = Mathf.MoveTowardsAngle(catYaw.Value, Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg,
                                                  720f * Time.deltaTime);
        catPosition.Value = pos;
    }

    float FloorHeight => Maps.Current != null ? Maps.Current.transform.position.y : 0f;

    bool IsFloor(float y) => y > FloorHeight - 0.25f && y < FloorHeight + 0.35f;

    // Ein neues Ziel auf dem Boden, weg von den Spielern und auf freiem Weg
    void NewTarget(bool jumpDown)
    {
        var from = catPosition.Value;
        var players = PlayerPositions();
        Vector3 best = from;
        float bestScore = float.MinValue;
        for (int i = 0; i < 40; i++)
        {
            var offset = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) *
                         Vector3.forward * UnityEngine.Random.Range(jumpDown ? 0.6f : 1.2f, jumpDown ? 2f : 4f);
            var probe = new Vector3(from.x + offset.x, FloorHeight + 1.6f, from.z + offset.z);
            if (!SurfaceBelow(probe, 2f, out var hit) || !IsFloor(hit.y) || !WayFree(from, hit, jumpDown)) continue;
            float nearest = 99f;
            foreach (var p in players) nearest = Mathf.Min(nearest, Flat(p - hit));
            float score = Mathf.Min(nearest, 3f) + UnityEngine.Random.value;
            if (score <= bestScore) continue;
            bestScore = score;
            best = hit;
        }
        catTarget = best;
        hopFrom = from;
        hop = jumpDown && bestScore > float.MinValue ? 0f : 1f;
    }

    // Keine Wand dazwischen und überall Boden darunter (Moor, Lücken zwischen Stegen)
    bool WayFree(Vector3 from, Vector3 to, bool jumpDown)
    {
        float height = jumpDown ? Mathf.Max(from.y, to.y) + 0.35f : FloorHeight + 0.3f;
        var a = new Vector3(from.x, height, from.z);
        var b = new Vector3(to.x, height, to.z);
        var dir = b - a;
        foreach (var hit in Physics.SphereCastAll(a, 0.12f, dir.normalized, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (hit.distance > 0f && Solid(hit.collider)) return false;
        if (jumpDown) return true;
        int steps = Mathf.CeilToInt(dir.magnitude / 0.25f);
        for (int i = 1; i < steps; i++)
        {
            var probe = Vector3.Lerp(a, b, (float)i / steps);
            probe.y = FloorHeight + 1f;
            if (!SurfaceBelow(probe, 1.6f, out var floor) || !IsFloor(floor.y)) return false;
        }
        return true;
    }

    // Die oberste feste Fläche unter einem Punkt (ohne Spieler und lose Sachen)
    static bool SurfaceBelow(Vector3 from, float distance, out Vector3 point)
    {
        point = default;
        float best = float.MaxValue;
        foreach (var hit in Physics.RaycastAll(from, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= best || !Solid(hit.collider)) continue;
            best = hit.distance;
            point = hit.point;
        }
        return best < float.MaxValue;
    }

    static bool Solid(Collider col) =>
        col.GetComponentInParent<Pickupable>() == null && col.GetComponentInParent<PlayerNetwork>() == null;

    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    static bool Near(List<Vector3> players, Vector3 point, float distance)
    {
        foreach (var p in players)
            if (Flat(p - point) < distance && Mathf.Abs(p.y - point.y) < 1.5f) return true;
        return false;
    }

    List<Vector3> PlayerPositions()
    {
        var list = new List<Vector3>();
        foreach (var client in NetworkManager.ConnectedClientsList)
            if (client.PlayerObject != null) list.Add(client.PlayerObject.transform.position);
        return list;
    }

    // ----- Eiszapfen -----
    void DropIcicle()
    {
        icicleNext = Now + UnityEngine.Random.Range(IcicleMin, IcicleMax);
        var players = PlayerPositions();
        if (players.Count == 0) return;
        var player = players[UnityEngine.Random.Range(0, players.Count)];
        var around = UnityEngine.Random.insideUnitCircle * 0.5f;
        var probe = player + new Vector3(around.x, 1.5f, around.y);
        if (SurfaceBelow(probe, 3f, out var floor)) IcicleRpc(floor);
    }

    [Rpc(SendTo.Everyone)]
    void IcicleRpc(Vector3 point) => Chaos.Icicle(point);

    // Meldung nur beim eigenen Spieler
    public void LocalMessage(string message) => ShowMessage(message);
}
