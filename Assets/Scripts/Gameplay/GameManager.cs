using System;
using Unity.Netcode;
using UnityEngine;

public struct OrderNet : INetworkSerializable, IEquatable<OrderNet>
{
    public int id;
    public int recipe;
    public double expires;
    public byte slot; // Platz des Kunden an der Theke

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref id);
        serializer.SerializeValue(ref recipe);
        serializer.SerializeValue(ref expires);
        serializer.SerializeValue(ref slot);
    }

    public bool Equals(OrderNet other) =>
        id == other.id && recipe == other.recipe && expires.Equals(other.expires) && slot == other.slot;
}

// Runde, Bestellungen, Abgabe und Strafen. Läuft auf dem Host, alle sehen den Stand.
public partial class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum Phase : byte { Warten, Laeuft, Ende }

    public float roundDuration = 180f;
    public float orderDuration = 60f;
    public int maxOrders = 4;
    public int target = 10;
    public Vector2 orderInterval = new Vector2(12f, 20f);

    public readonly NetworkVariable<Phase> phase = new NetworkVariable<Phase>(Phase.Warten);
    public readonly NetworkVariable<double> roundEnd = new NetworkVariable<double>(0);
    public readonly NetworkVariable<int> delivered = new NetworkVariable<int>(0);
    public readonly NetworkVariable<int> missed = new NetworkVariable<int>(0);
    public readonly NetworkList<OrderNet> orders = new NetworkList<OrderNet>();
    public readonly NetworkVariable<int> map = new NetworkVariable<int>(0);

    public string Message { get; private set; }
    public float MessageUntil { get; private set; }

    double nextOrder;
    int nextId;
    Collider abgabe;

    public double Now => NetworkManager.ServerTime.Time;

    void Awake() => Instance = this;

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    // Sterne am Rundenende: 3 = Ziel der Map erreicht, 2 = 80 %, 1 = 60 %
    public static int StarGoal(int star, int target) =>
        star >= 3 ? target : Mathf.Max(star, (target * (star == 2 ? 4 : 3) + 4) / 5);

    public static int Stars(int delivered, int target)
    {
        int stars = 0;
        while (stars < 3 && delivered >= StarGoal(stars + 1, target)) stars++;
        return stars;
    }

    public override void OnNetworkSpawn()
    {
        map.OnValueChanged += OnMapChanged;
        if (IsServer)
        {
            map.Value = Maps.Index; // die Wahl des Hosts aus dem Menü
            ResetChaos();
        }
        UseMap(map.Value);
    }

    public override void OnNetworkDespawn()
    {
        map.OnValueChanged -= OnMapChanged;
        if (gameObject.scene.isLoaded) Maps.Apply(GameSettings.Map); // im Menü wieder die eigene Wahl
    }

    void OnMapChanged(int before, int now) => UseMap(now);

    // Regeln und Abgabe der Map übernehmen (bei allen Spielern)
    void UseMap(int index)
    {
        Maps.Apply(index);
        var current = Maps.Current;
        if (current == null)
        {
            foreach (var m in FindObjectsByType<StationMarker>(FindObjectsSortMode.None))
                if (m.type == StationType.Abgabe) abgabe = m.GetComponent<Collider>();
            return;
        }
        roundDuration = current.roundDuration;
        orderDuration = current.orderDuration;
        maxOrders = current.maxOrders;
        target = current.target;
        abgabe = current.delivery;
    }

    // Nur der Host: andere Map laden und alle an deren Startpunkte setzen
    public void SetMap(int index)
    {
        if (!IsSpawned || !IsServer || index == map.Value || phase.Value == Phase.Laeuft) return;
        ResetChaos();
        ClearTables();
        orders.Clear();
        delivered.Value = 0;
        missed.Value = 0;
        phase.Value = Phase.Warten;
        map.Value = index;
        int i = 0;
        foreach (var client in NetworkManager.ConnectedClientsList)
            if (client.PlayerObject != null && client.PlayerObject.TryGetComponent<PlayerNetwork>(out var player))
                player.MoveToSpawn(i++);
    }

    // Lose Sachen wegräumen, Kessel leeren
    void ClearTables()
    {
        foreach (var p in FindObjectsByType<Pickupable>(FindObjectsSortMode.None))
            if (p.IsSpawned) p.NetworkObject.Despawn(true);
        foreach (var k in FindObjectsByType<KesselStation>(FindObjectsSortMode.None))
            if (k.IsSpawned) k.ServerReset();
    }

    void Update()
    {
        if (!IsSpawned || !IsServer || phase.Value != Phase.Laeuft) return;

        if (Now >= roundEnd.Value)
        {
            phase.Value = Phase.Ende;
            orders.Clear();
            ResetChaos();
            return; // das Ergebnis mit Sternen zeigt die Anzeige (RoundHud)
        }

        for (int i = orders.Count - 1; i >= 0; i--)
        {
            if (Now < orders[i].expires) continue;
            int recipe = orders[i].recipe;
            OrderGoneRpc(orders[i].id, false);
            orders.RemoveAt(i);
            missed.Value++;
            PenaltyRpc(recipe);
        }

        if (orders.Count < maxOrders && Now >= nextOrder)
        {
            AddOrder();
            nextOrder = Now + UnityEngine.Random.Range(orderInterval.x, orderInterval.y);
        }

        CheckDelivery();
        UpdateChaos();
    }

    void AddOrder()
    {
        orders.Add(new OrderNet
        {
            id = nextId++,
            recipe = UnityEngine.Random.Range(0, Recipes.Count(Maps.Current)),
            expires = Now + orderDuration,
            slot = FreeSlot()
        });
    }

    // Der erste Platz an der Theke, an dem gerade niemand wartet
    byte FreeSlot()
    {
        for (byte slot = 0; ; slot++)
        {
            bool used = false;
            foreach (var order in orders)
                if (order.slot == slot) { used = true; break; }
            if (!used) return slot;
        }
    }

    void CheckDelivery()
    {
        if (abgabe == null) return;
        var b = abgabe.bounds;
        var center = b.center + Vector3.up * (b.extents.y + 0.3f);
        var half = new Vector3(b.extents.x, 0.3f, b.extents.z);
        foreach (var col in Physics.OverlapBox(center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            var bottle = col.GetComponentInParent<PotionBottle>();
            if (bottle == null || !bottle.IsSpawned) continue;
            var pick = bottle.GetComponent<Pickupable>();
            if (pick != null && pick.IsHeld) continue;
            if (bottle.recipe.Value == PotionBottle.Empty) continue;

            int idx = -1;
            for (int i = 0; i < orders.Count; i++)
                if (orders[i].recipe == bottle.recipe.Value) { idx = i; break; }

            if (idx >= 0)
            {
                OrderGoneRpc(orders[idx].id, true);
                orders.RemoveAt(idx);
                delivered.Value++;
                MessageRpc(Recipes.Name(bottle.recipe.Value) + " abgegeben!");
                DeliveryFxRpc(true, bottle.transform.position);
            }
            else
            {
                MessageRpc("Falscher Trank!");
                DeliveryFxRpc(false, bottle.transform.position);
            }
            bottle.NetworkObject.Despawn(true);
        }
    }

    [Rpc(SendTo.Server)]
    public void StartRoundRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;
        if (phase.Value == Phase.Laeuft) return;

        ResetChaos();
        ClearTables();
        orders.Clear();
        delivered.Value = 0;
        missed.Value = 0;
        roundEnd.Value = Now + roundDuration;
        phase.Value = Phase.Laeuft;
        AddOrder();
        AddOrder();
        nextOrder = Now + UnityEngine.Random.Range(orderInterval.x, orderInterval.y);
        MessageRpc("Los geht's!");
    }

    [Rpc(SendTo.Everyone)]
    void PenaltyRpc(int recipe)
    {
        var r = Recipes.All[recipe];
        ShowMessage("Zu spät! Strafe: " + r.penaltyName);
        Sfx.Play2D("strafe", 0.9f);
        GameHUD.Flash(r.color, 1.2f);
        var player = NetworkManager.LocalClient?.PlayerObject;
        if (player == null) return;
        var effects = player.GetComponent<PlayerEffects>();
        if (effects != null) effects.Apply(r.penalty, r.penaltyDuration);
    }

    [Rpc(SendTo.Everyone)]
    void MessageRpc(string message) => ShowMessage(message);

    // Warum eine Bestellung verschwindet: der Kunde freut sich oder geht sauer
    [Rpc(SendTo.Everyone)]
    void OrderGoneRpc(int id, bool delivered) => Customers.Gone(id, delivered);

    [Rpc(SendTo.Everyone)]
    void DeliveryFxRpc(bool correct, Vector3 position)
    {
        if (correct)
        {
            Sfx.Play("abgabe_richtig", position, 1f, 0f);
            Fx.Confetti(position + Vector3.up * 0.2f);
        }
        else
        {
            Sfx.Play("abgabe_falsch", position, 1f, 0f);
            Fx.Burst(position, new Color(0.3f, 0.3f, 0.3f, 0.7f), 10, 0.6f, 0.3f, 1.2f, -0.1f);
        }
    }

    // ----- Moor -----
    // Server: eine Zutat oder Flasche ist ins Wasser gefallen
    public void Splash(Vector3 position)
    {
        if (IsServer) SplashRpc(position, "");
    }

    // Ein Spieler meldet, dass er selbst hineingefallen ist
    [Rpc(SendTo.Server)]
    public void FellRpc(Vector3 position, RpcParams rpcParams = default)
    {
        string who = "";
        if (NetworkManager.ConnectedClients.TryGetValue(rpcParams.Receive.SenderClientId, out var client) &&
            client.PlayerObject != null && client.PlayerObject.TryGetComponent<PlayerNetwork>(out var player))
            who = player.playerName.Value.ToString();
        SplashRpc(position, string.IsNullOrEmpty(who) ? "Jemand" : who);
    }

    [Rpc(SendTo.Everyone)]
    void SplashRpc(Vector3 position, string who)
    {
        bool player = who.Length > 0;
        Sfx.Play("platsch", position, player ? 1f : 0.7f, 0.15f);
        Fx.Burst(position + Vector3.up * 0.05f, new Color(0.7f, 0.92f, 0.85f, 0.9f), player ? 40 : 18, player ? 3.4f : 2.4f,
            0.09f, 0.7f, 1f, false, 0.2f);
        Fx.Burst(position, new Color(0.55f, 0.75f, 0.68f, 0.45f), player ? 10 : 5, 0.5f, player ? 0.7f : 0.45f, 0.9f,
            0f, false, 0.25f);
        if (player) ShowMessage(who + " ist ins Moor gefallen!");
    }

    void ShowMessage(string message)
    {
        Message = message;
        MessageUntil = Time.time + 3f;
    }
}
