using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

// Anzeige der Störenfriede bei jedem Spieler: die Katze (wo sie ist, sagt der Host, siehe GameManager.Chaos)
// und die fallenden Eiszapfen. Ob ein Zapfen trifft, prüft jeder für seinen eigenen Spieler.
public class Chaos : MonoBehaviour
{
    const float Warning = 1.7f, FallTime = 0.45f, FallHeight = 3.8f, HitRadius = 0.65f;

    static Chaos instance;
    static Texture2D shadowTexture;

    GameObject cat;
    Transform body, head, tail;
    readonly Transform[] legs = new Transform[4];
    BoxCollider catCollider;
    Vector3 bodyRest;
    float stride, age;
    GameManager.CatState shown = GameManager.CatState.Weg;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        shadowTexture = null;
    }

    public static Chaos Create() => instance = new GameObject("Stoerenfriede").AddComponent<Chaos>();

    // Schaut der Spieler auf die Katze, in Reichweite und ohne Wand dazwischen?
    public static bool CatUnderCursor(Camera cam, float reach)
    {
        if (instance == null || cam == null || instance.cat == null || !instance.cat.activeSelf) return false;
        var ray = new Ray(cam.transform.position, cam.transform.forward);
        if (!instance.catCollider.Raycast(ray, out var hit, reach)) return false;
        return !(Physics.Raycast(ray, out var block, hit.distance, ~0, QueryTriggerInteraction.Ignore)
                 && block.collider.GetComponentInParent<Pickupable>() == null
                 && block.collider.GetComponentInParent<PlayerNetwork>() == null);
    }

    public static void Icicle(Vector3 point)
    {
        if (instance != null) instance.StartCoroutine(instance.Fall(point));
    }

    public void Show(GameManager gm)
    {
        var state = gm != null && gm.IsSpawned ? gm.catState.Value : GameManager.CatState.Weg;
        if (state == GameManager.CatState.Weg)
        {
            if (cat != null && cat.activeSelf)
            {
                Puff(cat.transform.position);
                Sfx.Play("puff", cat.transform.position, 0.8f);
                cat.SetActive(false);
            }
            shown = state;
            return;
        }

        if (cat == null) Build();
        var target = gm.catPosition.Value;
        var facing = Quaternion.Euler(0f, gm.catYaw.Value, 0f);
        if (!cat.activeSelf)
        {
            cat.SetActive(true);
            cat.transform.SetPositionAndRotation(target, facing);
            Sfx.Play("miau", target + Vector3.up * 0.4f, 1f, 0.06f);
            Puff(target);
        }
        if (state == GameManager.CatState.Flieht && shown != state) Sfx.Play("miau", target + Vector3.up * 0.4f, 1f, 0.05f, 1.3f);
        shown = state;

        float dt = Time.deltaTime;
        var from = cat.transform.position;
        var to = Vector3.Distance(from, target) > 1.5f ? target : Vector3.Lerp(from, target, 1f - Mathf.Exp(-16f * dt));
        cat.transform.SetPositionAndRotation(to, Quaternion.Slerp(cat.transform.rotation, facing, 1f - Mathf.Exp(-12f * dt)));
        var moved = to - from;
        Animate(state, dt > 0f ? new Vector2(moved.x, moved.z).magnitude / dt : 0f, dt);
    }

    void Animate(GameManager.CatState state, float speed, float dt)
    {
        age += dt;
        float run = Mathf.Clamp01(speed / 1.2f);
        stride += dt * Mathf.Clamp(speed, 0.6f, 4f) * 6.5f;
        for (int i = 0; i < legs.Length; i++)
        {
            if (legs[i] == null) continue;
            // schräg gegenüberliegende Beine laufen zusammen: vorne rechts mit hinten links
            float side = i == 0 || i == 3 ? 0f : Mathf.PI;
            legs[i].localRotation = Quaternion.Euler(Mathf.Sin(stride + side) * 38f * run, 0f, 0f);
        }
        if (body != null) body.localPosition = bodyRest + Vector3.up * (Mathf.Abs(Mathf.Sin(stride)) * 0.025f * run);

        bool sniffs = state == GameManager.CatState.Schnuppert;
        if (head != null)
            head.localRotation = sniffs
                ? Quaternion.Euler(16f + Mathf.Sin(age * 11f) * 6f, Mathf.Sin(age * 3f) * 16f, 0f)
                : Quaternion.Euler(-6f, Mathf.Sin(age * 2f) * 6f, 0f);
        if (tail != null)
            tail.localRotation = Quaternion.Euler(run * 25f + Mathf.Sin(age * 2.3f) * 7f, Mathf.Sin(age * (sniffs ? 7f : 3f)) * 22f, 0f);
    }

    void Build()
    {
        var prefab = Resources.Load<GameObject>("Chaos/Katze");
        cat = prefab != null ? Instantiate(prefab, transform) : new GameObject("Katze");
        if (prefab == null) Debug.LogWarning("Brew The Potion: Katze fehlt (Brew The Potion > Kunden und Chaos einbauen)");
        cat.transform.SetParent(transform, false);
        body = cat.transform.Find("Koerper");
        if (body != null)
        {
            bodyRest = body.localPosition;
            head = body.Find("Kopf");
            tail = body.Find("Schwanz");
        }
        legs[0] = cat.transform.Find("Bein_VR");
        legs[1] = cat.transform.Find("Bein_VL");
        legs[2] = cat.transform.Find("Bein_HR");
        legs[3] = cat.transform.Find("Bein_HL");
        catCollider = cat.AddComponent<BoxCollider>();
        catCollider.isTrigger = true;
        catCollider.center = new Vector3(0f, 0.3f, 0.02f);
        catCollider.size = new Vector3(0.4f, 0.6f, 0.78f);
        cat.SetActive(false);
    }

    static void Puff(Vector3 at) =>
        Fx.Burst(at + Vector3.up * 0.25f, new Color(0.35f, 0.25f, 0.45f, 0.55f), 10, 0.6f, 0.28f, 0.8f, -0.05f, false, 0.15f);

    // ---------- Eiszapfen ----------
    // Erst zeigt ein Schatten am Boden, wo er einschlägt, dann fällt er
    IEnumerator Fall(Vector3 point)
    {
        var shadow = Shadow(point, out var material);
        Sfx.Play("knack", point + Vector3.up * 2.5f, 1f, 0.1f);
        Fx.Burst(point + Vector3.up * (FallHeight - 0.2f), new Color(0.85f, 0.95f, 1f, 0.8f), 8, 0.5f, 0.06f, 1.2f, 0.5f, false, 0.15f);
        for (float t = 0f; t < Warning; t += Time.deltaTime)
        {
            float k = t / Warning;
            shadow.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.15f, k);
            material.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.45f, 1f, k) * (0.85f + 0.15f * Mathf.Sin(t * 18f)));
            yield return null;
        }

        var prefab = Resources.Load<GameObject>("Chaos/Eiszapfen");
        var icicle = prefab != null ? Instantiate(prefab, transform) : new GameObject("Eiszapfen");
        for (float t = 0f; t < FallTime; t += Time.deltaTime)
        {
            float k = t / FallTime;
            icicle.transform.position = point + Vector3.up * (FallHeight * (1f - k * k)); // die Spitze zeigt nach unten
            yield return null;
        }

        Sfx.Play("klirr", point, 1f, 0.1f);
        Fx.Burst(point + Vector3.up * 0.1f, new Color(0.75f, 0.92f, 1f), 26, 2.6f, 0.09f, 0.9f, 1.3f, false, 0.12f);
        Destroy(icicle);
        Destroy(shadow);
        Destroy(material);
        Hit(point);
    }

    static void Hit(Vector3 point)
    {
        var gm = GameManager.Instance;
        var net = NetworkManager.Singleton;
        if (gm == null || !gm.IsSpawned || gm.phase.Value != GameManager.Phase.Laeuft || net == null || net.LocalClient == null) return;
        var player = net.LocalClient.PlayerObject;
        if (player == null) return;
        var d = player.transform.position - point;
        if (new Vector2(d.x, d.z).magnitude > HitRadius || Mathf.Abs(d.y) > 1.2f) return;
        if (player.TryGetComponent<PlayerEffects>(out var effects))
        {
            effects.Apply(PenaltyEffect.Langsamkeit, 2.5f);
            effects.Shake(0.6f);
        }
        if (player.TryGetComponent<PlayerInteractor>(out var interactor)) interactor.DropHeld();
        gm.LocalMessage("Autsch! Ein Eiszapfen!");
        Sfx.Play2D("getroffen", 0.9f);
    }

    GameObject Shadow(Vector3 point, out Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Zapfenschatten";
        DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(point + Vector3.up * 0.02f, Quaternion.Euler(90f, 0f, 0f));
        material = new Material(Shader.Find("BrewThePotion/Icon")) { mainTexture = ShadowTexture(), color = Color.white };
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go;
    }

    // Weicher dunkler Fleck mit Rand, einmal erzeugt
    static Texture2D ShadowTexture()
    {
        if (shadowTexture != null) return shadowTexture;
        const int size = 128;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude / (size / 2f);
                float disk = Mathf.Clamp01((1f - r) / 0.12f) * 0.45f;
                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.84f) / 0.09f) * 0.4f;
                pixels[y * size + x] = new Color32(14, 34, 70, (byte)(255f * Mathf.Clamp01(disk + ring)));
            }
        shadowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        shadowTexture.SetPixels32(pixels);
        shadowTexture.Apply();
        return shadowTexture;
    }
}
