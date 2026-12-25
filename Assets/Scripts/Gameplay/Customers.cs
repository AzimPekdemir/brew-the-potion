using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Kundschaft hinter der Theke: zu jeder Bestellung wartet ein Wesen mit Sprechblase (Flasche in der Trankfarbe
// und Geduldsbalken). Wird es beliefert, hüpft es vor Freude, läuft die Zeit ab, stapft es sauer davon.
// Reine Anzeige bei jedem Spieler; die Bestellungen verwaltet der GameManager.
public class Customers : MonoBehaviour
{
    const float ArriveTime = 0.8f, HappyTime = 1.6f, AngryTime = 1.9f, NeutralTime = 0.8f, ReasonWait = 0.5f;
    // Frosch, Gespenst, Kürbis, Kobold (Resources/Customers/Kunde_0..3) und ihre Stimmhöhe
    const int Kinds = 4;
    static readonly float[] Pitch = { 0.85f, 1.25f, 0.7f, 1.45f };

    class Guest
    {
        public int id, slot, kind, recipe;
        public double expires;
        public GameObject root, bubble;
        public Transform body, head, armR, armL, fill;
        public Material fillMaterial;
        public readonly List<Material> materials = new List<Material>();
        public Vector3 spot, bodyRest;
        public float age, delay, missing, leave = -1f, full, seed;
        public bool happy, angry;
    }

    static readonly Dictionary<int, bool> reasons = new Dictionary<int, bool>();
    static Mesh quad;

    readonly Dictionary<int, Guest> guests = new Dictionary<int, Guest>();
    readonly List<int> finished = new List<int>();
    readonly HashSet<int> present = new HashSet<int>();
    GameMap shownMap;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        reasons.Clear();
        quad = null;
    }

    public static Customers Create() => new GameObject("Kundschaft").AddComponent<Customers>();

    // Vom GameManager: die Bestellung wurde beliefert (true) oder ist abgelaufen
    public static void Gone(int id, bool delivered) => reasons[id] = delivered;

    public void Show(GameManager gm)
    {
        var map = Maps.Current;
        bool on = gm != null && gm.IsSpawned && map != null && map.customerSpots != null && map.customerSpots.Length > 0;
        if (!on || map != shownMap) Clear();
        shownMap = on ? map : null;
        if (!on) return;

        present.Clear();
        if (gm.phase.Value == GameManager.Phase.Laeuft)
            foreach (var order in gm.orders)
            {
                present.Add(order.id);
                if (!guests.ContainsKey(order.id)) guests[order.id] = Arrive(map, order, gm.Now);
            }

        float dt = Time.deltaTime;
        finished.Clear();
        foreach (var guest in guests.Values)
        {
            if (guest.leave < 0f && !present.Contains(guest.id)) Depart(guest, dt);
            if (!Animate(map, guest, gm.Now, dt)) finished.Add(guest.id);
        }
        foreach (var id in finished)
        {
            Remove(guests[id]);
            guests.Remove(id);
        }
    }

    // Die Bestellung ist weg: kurz auf den Grund warten (er kommt als eigene Nachricht)
    void Depart(Guest guest, float dt)
    {
        bool known = reasons.TryGetValue(guest.id, out bool delivered);
        guest.missing += dt;
        if (!known && guest.missing < ReasonWait) return;
        guest.leave = 0f;
        guest.happy = known && delivered;
        guest.angry = known && !delivered;
        reasons.Remove(guest.id);
        if (guest.bubble != null) guest.bubble.SetActive(false);
        if (guest.delay > 0f) return; // war noch gar nicht da

        var head = guest.spot + Vector3.up * (1.3f * guest.root.transform.localScale.y);
        if (guest.happy)
        {
            Sfx.Play("kunde_froh", head, 1f, 0.02f, 0.75f + 0.25f * Pitch[guest.kind]);
            Fx.Burst(head, new Color(1f, 0.85f, 0.35f), 18, 1.4f, 0.06f, 1f, -0.05f, true, 0.25f);
        }
        else if (guest.angry)
        {
            Sfx.Play("kunde_sauer", head, 1f, 0.03f, Pitch[guest.kind]);
            var color = Recipes.All[guest.recipe].color;
            Fx.Burst(head + Vector3.up * 0.2f, color, 16, 1.5f, 0.1f, 0.8f, 0.5f, false, 0.15f);
            Fx.Burst(head + Vector3.up * 0.3f, new Color(0.25f, 0.2f, 0.22f, 0.6f), 8, 0.4f, 0.28f, 1.1f, -0.1f, false, 0.2f);
        }
    }

    Guest Arrive(GameMap map, OrderNet order, double now)
    {
        var guest = new Guest
        {
            id = order.id,
            slot = order.slot,
            kind = ((order.id % Kinds) + Kinds) % Kinds,
            recipe = Mathf.Clamp(order.recipe, 0, Recipes.All.Length - 1),
            expires = order.expires,
            full = Mathf.Max(1f, (float)(order.expires - now)),
            spot = map.customerSpots[order.slot % map.customerSpots.Length],
            seed = order.id * 1.7f
        };
        // Wartet noch jemand auf seinem Abgang an diesem Platz, erst danach auftauchen
        foreach (var other in guests.Values)
            if (other.slot == guest.slot) guest.delay = 1.2f;

        var prefab = Resources.Load<GameObject>("Customers/Kunde_" + guest.kind);
        guest.root = prefab != null ? Instantiate(prefab, transform) : new GameObject("Kunde");
        if (prefab == null) Debug.LogWarning("Brew The Potion: Kunde fehlt (Brew The Potion > Kunden und Chaos einbauen)");
        guest.root.transform.localScale = Vector3.one * map.customerScale;
        guest.body = guest.root.transform.Find("Koerper");
        if (guest.body != null)
        {
            guest.bodyRest = guest.body.localPosition;
            guest.head = guest.body.Find("Kopf");
            guest.armR = guest.body.Find("Arm_R");
            guest.armL = guest.body.Find("Arm_L");
        }
        guest.bubble = Bubble(guest, map.customerScale);
        guest.bubble.transform.position = guest.spot + map.customerBubble;
        guest.root.SetActive(false);
        guest.bubble.SetActive(false);
        return guest;
    }

    // false: ist gegangen und kann weg
    bool Animate(GameMap map, Guest guest, double now, float dt)
    {
        if (guest.delay > 0f)
        {
            guest.delay -= dt;
            if (guest.leave >= 0f) return false;
            if (guest.delay > 0f) return true;
            var puffAt = guest.spot + Vector3.up * 0.7f;
            if (Mathf.Abs(map.customerEntry.y) < 0.5f)
                Fx.Burst(puffAt, new Color(0.85f, 0.8f, 0.95f, 0.5f), 9, 0.5f, 0.35f, 0.8f, -0.05f, false, 0.2f);
            Sfx.Play("puff", puffAt, 0.45f, 0.1f, 1.3f);
        }
        if (!guest.root.activeSelf)
        {
            guest.root.SetActive(true);
            if (guest.leave < 0f) guest.bubble.SetActive(true);
        }

        guest.age += dt;
        float t = guest.age, s = guest.seed;
        float left = (float)(guest.expires - now);
        bool walks = Mathf.Abs(map.customerEntry.y) < 0.5f; // sonst taucht es von unten auf

        float away = 1f - Mathf.SmoothStep(0f, 1f, guest.age / ArriveTime); // 1 = draußen, 0 = am Platz
        float hop = Mathf.Abs(Mathf.Sin(guest.age / ArriveTime * Mathf.PI * 3f)) * 0.07f * away;
        float yaw = 0f, lean = 0f, roll = 0f;
        var headTurn = new Vector3(0f, Mathf.Sin(t * 0.7f + s) * 8f, Mathf.Sin(t * 0.9f + s) * 3f);
        float breath = Mathf.Sin(t * 2.1f + s);
        var armR = new Vector3(breath * 3f, 0f, 3f + breath * 2f);
        var armL = new Vector3(-breath * 3f, 0f, -3f - breath * 2f);

        var cam = Camera.main;
        if (cam != null)
        {
            var to = cam.transform.position - guest.spot;
            headTurn.y += Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -35f, 35f);
        }

        if (guest.leave < 0f)
        {
            if (left <= 20f && Mathf.Repeat(t + s, 3f) < 0.9f)
            {
                headTurn.y += Mathf.Sin(t * 11f) * 14f;                       // Kopfschütteln
                armR = new Vector3(-65f + Mathf.Sin(t * 15f) * 16f, 0f, 6f);  // ungeduldiges Klopfen
            }
            if (left <= 10f)
            {
                roll = Mathf.Sin(t * 26f) * 3f;
                lean = 7f;
                armR = new Vector3(-75f + Mathf.Sin(t * 19f) * 25f, 0f, 14f);
                armL = new Vector3(-75f - Mathf.Sin(t * 19f) * 25f, 0f, -14f);
            }
        }
        else
        {
            guest.leave += dt;
            float length = guest.happy ? HappyTime : guest.angry ? AngryTime : NeutralTime;
            float u = guest.leave / length;
            if (u >= 1f) return false;
            float exit = Mathf.Clamp01((u - 0.55f) / 0.45f);
            away = Mathf.Max(away, exit * exit);
            if (guest.happy && u < 0.55f)
            {
                hop = Mathf.Abs(Mathf.Sin(u / 0.55f * Mathf.PI * 2f)) * 0.22f;
                armR = new Vector3(0f, 0f, 145f + Mathf.Sin(t * 16f) * 12f);
                armL = new Vector3(0f, 0f, -145f - Mathf.Sin(t * 16f) * 12f);
                headTurn.x = -14f;
            }
            else if (guest.angry && u < 0.55f)
            {
                hop = Mathf.Abs(Mathf.Sin(u / 0.55f * Mathf.PI * 4f)) * 0.07f; // stampfen
                lean = 16f;
                headTurn.y += Mathf.Sin(t * 20f) * 22f;
                headTurn.x = 12f;
                armR = new Vector3(-95f + Mathf.Sin(t * 30f) * 28f, 0f, 20f);
                armL = new Vector3(-95f - Mathf.Sin(t * 30f) * 28f, 0f, -20f);
            }
            if (walks) yaw = 180f * Mathf.Clamp01((u - 0.5f) / 0.2f); // umdrehen und gehen
        }

        guest.root.transform.SetPositionAndRotation(
            guest.spot + map.customerEntry * away + Vector3.up * hop, Quaternion.Euler(0f, yaw, 0f));
        if (guest.body != null)
        {
            guest.body.localPosition = guest.bodyRest + Vector3.up * (breath * 0.008f);
            guest.body.localRotation = Quaternion.Euler(lean, 0f, roll);
        }
        Turn(guest.head, Quaternion.Euler(headTurn.x, headTurn.y, headTurn.z), 12f, dt);
        Turn(guest.armR, Quaternion.Euler(armR), 18f, dt);
        Turn(guest.armL, Quaternion.Euler(armL), 18f, dt);
        UpdateBubble(guest, left, cam);
        return true;
    }

    static void Turn(Transform part, Quaternion target, float speed, float dt)
    {
        if (part != null) part.localRotation = Quaternion.Slerp(part.localRotation, target, 1f - Mathf.Exp(-speed * dt));
    }

    // ---------- Sprechblase ----------
    GameObject Bubble(Guest guest, float scale)
    {
        var bubble = new GameObject("Blase");
        bubble.transform.SetParent(transform, false);
        bubble.transform.localScale = Vector3.one * (0.06f + 0.36f * scale);
        var color = Recipes.All[guest.recipe].color;
        Layer(guest, bubble.transform, "blase", Color.white, 0, Vector3.zero, Vector2.one);
        Layer(guest, bubble.transform, "trank", color, 1, new Vector3(0f, 0.05f, -0.002f), Vector2.one * 0.66f);
        Layer(guest, bubble.transform, "flasche", Color.white, 2, new Vector3(0f, 0.05f, -0.004f), Vector2.one * 0.66f);
        Layer(guest, bubble.transform, "balken", new Color(0.25f, 0.14f, 0.07f), 3,
              new Vector3(0f, -0.205f, -0.006f), new Vector2(0.5f, 0.078f));
        var fill = Layer(guest, bubble.transform, "balken", Color.green, 4, new Vector3(0f, -0.205f, -0.008f),
                         new Vector2(0.47f, 0.056f));
        guest.fill = fill.transform;
        guest.fillMaterial = fill.sharedMaterial;
        return bubble;
    }

    static MeshRenderer Layer(Guest guest, Transform parent, string texture, Color color, int order, Vector3 at, Vector2 size)
    {
        var go = new GameObject(texture);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        go.AddComponent<MeshFilter>().sharedMesh = Quad();
        var material = new Material(Shader.Find("BrewThePotion/Icon"))
        {
            mainTexture = Resources.Load<Texture2D>("Customers/" + texture),
            color = color,
            renderQueue = 3060 + order // die Schichten immer in dieser Reihenfolge
        };
        guest.materials.Add(material);
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    static Mesh Quad()
    {
        if (quad != null) return quad;
        quad = new Mesh { name = "Blasenflaeche" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.RecalculateBounds();
        return quad;
    }

    static void UpdateBubble(Guest guest, float left, Camera cam)
    {
        if (!guest.bubble.activeSelf || cam == null) return;
        guest.bubble.transform.rotation = cam.transform.rotation; // immer zur Kamera
        float part = Mathf.Clamp01(left / guest.full);
        guest.fill.localScale = new Vector3(0.47f * part, 0.056f, 1f);
        guest.fill.localPosition = new Vector3(-0.235f * (1f - part), -0.205f, -0.008f);
        var color = part > 0.5f ? Color.Lerp(new Color(0.95f, 0.75f, 0.15f), new Color(0.35f, 0.7f, 0.2f), (part - 0.5f) * 2f)
                                : Color.Lerp(new Color(0.85f, 0.15f, 0.1f), new Color(0.95f, 0.75f, 0.15f), part * 2f);
        if (left <= 10f && Mathf.Repeat(Time.time, 0.5f) < 0.25f) color = new Color(1f, 0.95f, 0.8f);
        guest.fillMaterial.color = color;
    }

    void Remove(Guest guest)
    {
        if (guest.root != null) Destroy(guest.root);
        if (guest.bubble != null) Destroy(guest.bubble);
        foreach (var material in guest.materials) Destroy(material);
    }

    void Clear()
    {
        foreach (var guest in guests.Values) Remove(guest);
        guests.Clear();
        reasons.Clear();
    }

    void OnDestroy() => Clear();
}
