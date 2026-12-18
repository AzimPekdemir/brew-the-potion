using Unity.Netcode;
using UnityEngine;

// Alles, was man aufheben, ablegen und werfen kann.
// Wer das Item hält, ist sein Owner und bewegt es (NetworkTransform im Owner-Modus).
// Der Server entscheidet, wer es aufheben darf (holder), und verarbeitet Zutaten (Braten, Hacken).
[RequireComponent(typeof(Rigidbody))]
public class Pickupable : NetworkBehaviour
{
    public const ulong NoHolder = ulong.MaxValue;

    public string itemName = "Zutat";
    public float fryTime = 4f;      // roh -> gebraten
    public float burnTime = 7f;     // gebraten -> verbrannt
    public float chopPerPress = 0.2f;

    public readonly NetworkVariable<ulong> holder = new NetworkVariable<ulong>(NoHolder);
    public readonly NetworkVariable<IngredientState> state = new NetworkVariable<IngredientState>(IngredientState.Roh);
    public readonly NetworkVariable<float> chopProgress = new NetworkVariable<float>(0f);

    public Rigidbody Body { get; private set; }
    public bool IsHeld => holder.Value != NoHolder;
    public bool IsLocallyHeld => IsOwner ? localHeld : IsHeld;
    public int Kind => Ingredients.KindIndex(itemName);
    public bool IsIngredient => Kind >= 0;
    public int IngredientCode => Ingredients.Code(Kind, state.Value);

    Collider[] colliders;
    Transform followTarget;
    bool localHeld;
    float cookTimer;
    Renderer rend;
    Color baseColor = Color.white;
    Vector3 baseScale;

    void Awake()
    {
        Body = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();
        rend = GetComponentInChildren<Renderer>();
        if (rend != null)
        {
            var m = rend.material;
            baseColor = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
        }
        baseScale = transform.localScale;
        if (GetComponent<ItemFeedback>() == null) gameObject.AddComponent<ItemFeedback>();
    }

    public override void OnNetworkSpawn()
    {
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
        holder.OnValueChanged -= OnHolderChanged;
        state.OnValueChanged -= OnVisualChanged;
        chopProgress.OnValueChanged -= OnChopChanged;
        if (IsServer && NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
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
        bool held = IsOwner ? localHeld : IsHeld;
        foreach (var c in colliders) c.enabled = !held;
        Body.isKinematic = held || !IsOwner;
    }

    void UpdateVisual()
    {
        if (!IsIngredient || rend == null) return;
        Color c = baseColor;
        if (state.Value == IngredientState.Gebraten) c = Color.Lerp(baseColor, new Color(0.45f, 0.22f, 0.05f), 0.6f);
        else if (state.Value == IngredientState.Verbrannt) c = new Color(0.08f, 0.07f, 0.06f);
        var m = rend.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;

        float f = state.Value == IngredientState.Geschnitten ? 0.4f : 1f - 0.5f * chopProgress.Value;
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
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.zero;
        }
        ReleaseRpc();
    }

    void LateUpdate()
    {
        if (IsOwner && localHeld && followTarget != null)
            transform.SetPositionAndRotation(followTarget.position, followTarget.rotation);
    }

    public float HalfHeight
    {
        get
        {
            var r = GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.extents.y : 0.1f;
        }
    }

    // ----- Server -----
    void FixedUpdate()
    {
        if (!IsSpawned || !IsServer || IsHeld || itemName != "Pilze") return;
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
