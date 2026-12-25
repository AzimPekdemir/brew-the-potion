using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

// Alles, was man aufheben, ablegen und werfen kann.
// Wer das Item hält, ist sein Owner und bewegt es (NetworkTransform im Owner-Modus).
// Der Server entscheidet, wer es aufheben darf (holder), und verarbeitet Zutaten (Braten, Hacken).
[RequireComponent(typeof(Rigidbody))]
public class Pickupable : NetworkBehaviour
{
    public const ulong NoHolder = ulong.MaxValue;
    public const ulong CatHolder = ulong.MaxValue - 1; // die Katze trägt es (GameManager.Chaos)

    public string itemName = "Zutat";
    public float fryTime = 4f;      // roh -> gebraten
    public float burnTime = 7f;     // gebraten -> verbrannt
    public float chopPerPress = 0.2f;

    // Setzt "Hütte einrichten": Modell ganz und gehackt
    public GameObject wholeVisual;
    public GameObject choppedVisual;

    public readonly NetworkVariable<ulong> holder = new NetworkVariable<ulong>(NoHolder);
    public readonly NetworkVariable<IngredientState> state = new NetworkVariable<IngredientState>(IngredientState.Roh);
    public readonly NetworkVariable<float> chopProgress = new NetworkVariable<float>(0f);

    static readonly List<Pickupable> spawned = new List<Pickupable>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => spawned.Clear();

    // Was dieser Spieler gerade trägt (oder null)
    public static Pickupable HeldBy(ulong client)
    {
        foreach (var p in spawned)
            if (p != null && p.IsSpawned && p.holder.Value == client) return p;
        return null;
    }

    public Rigidbody Body { get; private set; }
    public bool IsHeld => holder.Value != NoHolder;
    public bool IsLocallyHeld => holder.Value == CatHolder || (IsOwner ? localHeld : IsHeld);
    public int Kind => Ingredients.KindIndex(itemName);
    public bool IsIngredient => Kind >= 0;
    public int IngredientCode => Ingredients.Code(Kind, state.Value);

    Collider[] colliders;
    Transform followTarget;
    bool localHeld;
    float cookTimer;
    float portalReady;
    float baseAngularDamping;
    readonly List<Material> tinted = new List<Material>();
    readonly List<Color> tintedBase = new List<Color>();
    Vector3 baseScale;

    void Awake()
    {
        Body = GetComponent<Rigidbody>();
        baseAngularDamping = Body.angularDamping;
        colliders = GetComponentsInChildren<Collider>();
        if (IsIngredient)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.materials)
                {
                    tinted.Add(m);
                    tintedBase.Add(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color);
                }
        }
        baseScale = transform.localScale;
        if (GetComponent<ItemFeedback>() == null) gameObject.AddComponent<ItemFeedback>();
    }

    public override void OnNetworkSpawn()
    {
        spawned.Add(this);
        holder.OnValueChanged += OnHolderChanged;
        state.OnValueChanged += OnVisualChanged;
        chopProgress.OnValueChanged += OnChopChanged;
        if (IsServer) NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
        TryAttachToLocalPlayer();
        Refresh();
        UpdateVisual();
    }

    public override void OnNetworkDespawn()
    {
        spawned.Remove(this);
        holder.OnValueChanged -= OnHolderChanged;
        state.OnValueChanged -= OnVisualChanged;
        chopProgress.OnValueChanged -= OnChopChanged;
        if (IsServer && NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
    }

    public override void OnDestroy()
    {
        foreach (var m in tinted) Destroy(m);
        base.OnDestroy();
    }

    public override void OnGainedOwnership() => Refresh();
    public override void OnLostOwnership() { localHeld = false; followTarget = null; Refresh(); }

    void OnHolderChanged(ulong oldValue, ulong newValue) { TryAttachToLocalPlayer(); Refresh(); }
    void OnVisualChanged(IngredientState a, IngredientState b) => UpdateVisual();
    void OnChopChanged(float a, float b) => UpdateVisual();

    void TryAttachToLocalPlayer()
    {
        if (holder.Value != NetworkManager.LocalClientId || localHeld) return;
        var playerObj = NetworkManager.LocalClient?.PlayerObject;
        if (playerObj == null) return;
        var interactor = playerObj.GetComponent<PlayerInteractor>();
        if (interactor != null) interactor.Attach(this);
    }

    void Refresh()
    {
        bool held = holder.Value == CatHolder || (IsOwner ? localHeld : IsHeld);
        foreach (var c in colliders) c.enabled = !held;
        Body.isKinematic = held || !IsOwner;
    }

    void UpdateVisual()
    {
        if (!IsIngredient) return;
        for (int i = 0; i < tinted.Count; i++)
        {
            Color c = tintedBase[i];
            if (state.Value == IngredientState.Gebraten) c = Color.Lerp(c, new Color(0.45f, 0.22f, 0.05f), 0.6f);
            else if (state.Value == IngredientState.Verbrannt) c = new Color(0.08f, 0.07f, 0.06f);
            var m = tinted[i];
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
        }

        bool chopped = state.Value == IngredientState.Geschnitten;
        bool swap = wholeVisual != null && choppedVisual != null;
        if (swap)
        {
            wholeVisual.SetActive(!chopped);
            choppedVisual.SetActive(chopped);
        }
        float f = chopped ? (swap ? 1f : 0.4f) : 1f - 0.5f * chopProgress.Value;
        transform.localScale = new Vector3(baseScale.x * (2f - f), baseScale.y * f, baseScale.z * (2f - f));
    }

    public string DisplayName
    {
        get
        {
            var bottle = GetComponent<PotionBottle>();
            if (bottle != null) return bottle.recipe.Value == PotionBottle.Empty ? "Leere Flasche" : "Flasche: " + Recipes.Name(bottle.recipe.Value);
            return IsIngredient ? Ingredients.Describe(IngredientCode) : itemName;
        }
    }

    public StationMarker StationBelow()
    {
        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 0.6f, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponentInParent<StationMarker>();
        return null;
    }

    public bool CanChopHere
    {
        get
        {
            if (IsHeld || itemName != "Kraeuter" || state.Value != IngredientState.Roh) return false;
            var st = StationBelow();
            return st != null && st.type == StationType.Schneidebrett;
        }
    }

    // ----- vom lokalen Spieler (Owner) aufgerufen -----
    public void LocalAttach(Transform holdPoint)
    {
        followTarget = holdPoint;
        localHeld = true;
        Refresh();
    }

    public void LocalRelease(Vector3 position, Quaternion rotation, Vector3 velocity)
    {
        localHeld = false;
        followTarget = null;
        transform.SetPositionAndRotation(position, rotation);
        Refresh();
        if (!Body.isKinematic)
        {
            Body.angularDamping = SoftLanding ? 5f : baseAngularDamping;
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.zero;
        }
        ReleaseRpc();
    }

    static bool SoftLanding => Maps.Current != null && Maps.Current.softLanding;

    // Beim Aufkommen abbremsen: auf schmalen Stegen (Sumpf), damit nicht alles ins Moor rollt,
    // und im Schnee (Eishöhle). Auf dem Eis selbst rutscht es weiter.
    void OnCollisionEnter(Collision collision)
    {
        if (!IsSpawned || !IsOwner || localHeld || Body.isKinematic || !SoftLanding) return;
        if (collision.collider.TryGetComponent<Slippery>(out _)) return;
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y < 0.7f) continue;
            var v = Body.linearVelocity;
            Body.linearVelocity = new Vector3(v.x * 0.2f, v.y, v.z * 0.2f);
            Body.angularVelocity *= 0.2f;
            return;
        }
    }

    // Durch ein Portal fliegen. Nur wer das Item gerade bewegt (Owner), setzt es um.
    public void TryPortal(Portal from)
    {
        if (!IsSpawned || !IsOwner || localHeld || Body.isKinematic || Time.time < portalReady) return;
        if (!from.Transfer(transform.position, Body.linearVelocity, out var position, out var velocity)) return;
        portalReady = Time.time + 0.5f;
        Vector3 entry = transform.position;
        Body.position = position;
        transform.position = position;
        GetComponent<NetworkTransform>().Teleport(position, transform.rotation, transform.localScale);
        Body.linearVelocity = velocity;
        PortalFxRpc(entry, position);
    }

    [Rpc(SendTo.Everyone)]
    void PortalFxRpc(Vector3 entry, Vector3 exit) => Portal.PlayFx(entry, exit);

    void LateUpdate()
    {
        if (IsOwner && localHeld && followTarget != null)
            transform.SetPositionAndRotation(followTarget.position, followTarget.rotation);
    }

    public float HalfHeight
    {
        get
        {
            float bottom = float.MaxValue;
            foreach (var r in GetComponentsInChildren<Renderer>())
                bottom = Mathf.Min(bottom, r.bounds.min.y);
            return bottom < float.MaxValue ? transform.position.y - bottom : 0.1f;
        }
    }

    // ----- Server -----
    void FixedUpdate()
    {
        if (!IsSpawned || !IsServer || IsHeld || SankInWater() || itemName != "Pilze") return;
        if (state.Value != IngredientState.Roh && state.Value != IngredientState.Gebraten) return;
        var st = StationBelow();
        if (st == null || st.type != StationType.Herd) return;

        cookTimer += Time.fixedDeltaTime;
        if (state.Value == IngredientState.Roh && cookTimer >= fryTime)
        {
            state.Value = IngredientState.Gebraten;
            cookTimer = 0f;
        }
        else if (state.Value == IngredientState.Gebraten && cookTimer >= burnTime)
        {
            state.Value = IngredientState.Verbrannt;
        }
    }

    // Ins Moor gefallen: weg damit
    bool SankInWater()
    {
        var map = Maps.Current;
        if (map == null || !map.water || transform.position.y > map.waterLevel - 0.15f) return false;
        if (GameManager.Instance != null)
            GameManager.Instance.Splash(new Vector3(transform.position.x, map.waterLevel, transform.position.z));
        NetworkObject.Despawn(true);
        return true;
    }

    [Rpc(SendTo.Server)]
    public void RequestPickupRpc(RpcParams rpcParams = default)
    {
        if (IsHeld) return;
        ulong sender = rpcParams.Receive.SenderClientId;
        if (NetworkObject.OwnerClientId != sender) NetworkObject.ChangeOwnership(sender);
        holder.Value = sender;
    }

    [Rpc(SendTo.Server)]
    void ReleaseRpc(RpcParams rpcParams = default)
    {
        if (holder.Value == rpcParams.Receive.SenderClientId) holder.Value = NoHolder;
    }

    [Rpc(SendTo.Server)]
    public void DespawnRpc(RpcParams rpcParams = default)
    {
        if (NetworkObject.OwnerClientId == rpcParams.Receive.SenderClientId) NetworkObject.Despawn(true);
    }

    [Rpc(SendTo.Server)]
    public void ChopRpc()
    {
        if (!CanChopHere) return;
        chopProgress.Value = Mathf.Min(1f, chopProgress.Value + chopPerPress);
        if (chopProgress.Value >= 1f) state.Value = IngredientState.Geschnitten;
    }

    void OnClientDisconnected(ulong clientId)
    {
        if (holder.Value == clientId) holder.Value = NoHolder;
    }
}
