using UnityEngine;

// Blubbern, Dampf, Spritzer, Funkeln, Glühen und sichtbarer Inhalt am Kessel. Liest nur den synchronisierten Zustand.
[RequireComponent(typeof(KesselStation))]
public class KesselFeedback : MonoBehaviour
{
    // Setzt "Hütte einrichten": der offene Kessel ist immer gefüllt, glüht und raucht in seiner eigenen Farbe.
    public bool alwaysFilled;
    public Color idleColor = new Color(0.35f, 0.42f, 0.3f);
    public Light glow;
    public float liquidHeight = 0.405f;   // über der Topfmitte
    public float liquidSize = 0.82f;

    const int BubbleCount = 9;

    KesselStation kessel;
    AudioSource bubbling;
    ParticleSystem steam, sparkle;
    Transform liquid;
    Material liquidMat;
    Vector3 top, liquidBase;
    Transform[] bubbles = new Transform[0];
    Color shown;
    float glowBase;

    bool initialized;
    int lastCount;
    KesselStation.KesselState lastState;
    int lastResult;

    static readonly Color Murky = new Color(0.35f, 0.42f, 0.3f);
    static readonly Color Brown = new Color(0.33f, 0.24f, 0.14f);

    void Start()
    {
        kessel = GetComponent<KesselStation>();
        if (kessel.pot == null) { enabled = false; return; }
        top = kessel.pot.position + Vector3.up * 0.42f;

        bubbling = Sfx.Loop("kessel_blubbern_loop", transform, top, 0f);
        steam = Fx.Emitter(top, new Color(1f, 1f, 1f, 0.35f), 0.6f, 0.35f, 2.2f, false, -0.05f, 2.5f);
        sparkle = Fx.Emitter(top, Color.white, 0.9f, 0.07f, 1.2f, true, -0.1f, 0.5f);

        liquidBase = kessel.pot.position + Vector3.up * liquidHeight;
        var go = Blob(PrimitiveType.Cylinder, "Inhalt", liquidBase, new Vector3(liquidSize, 0.01f, liquidSize));
        var baseMat = Resources.Load<Material>("Fx/Liquid");
        var r = go.GetComponent<MeshRenderer>();
        if (baseMat != null) r.sharedMaterial = liquidMat = new Material(baseMat);
        else liquidMat = r.material;
        liquid = go.transform;

        shown = alwaysFilled ? idleColor : Murky;
        liquidMat.SetColor("_BaseColor", shown);
        if (alwaysFilled)
        {
            liquidMat.EnableKeyword("_EMISSION");
            bubbles = new Transform[BubbleCount];
            for (int i = 0; i < BubbleCount; i++)
            {
                var b = Blob(PrimitiveType.Sphere, "Blase", liquidBase, Vector3.zero);
                b.GetComponent<MeshRenderer>().sharedMaterial = liquidMat;
                bubbles[i] = b.transform;
            }
        }
        if (glow != null) glowBase = glow.intensity;
        liquid.gameObject.SetActive(alwaysFilled);
    }

    GameObject Blob(PrimitiveType type, string name, Vector3 position, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, true);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    void Update()
    {
        if (!kessel.IsSpawned) return;
        int count = kessel.contents.Count;
        var state = kessel.kesselState.Value;
        int result = kessel.result.Value;

        if (!initialized)
        {
            initialized = true;
            lastCount = count; lastState = state; lastResult = result;
        }

        Color recipeColor = result >= 0 && result < Recipes.All.Length ? Recipes.All[result].color : Brown;

        if (count > lastCount)
        {
            Sfx.Play("platsch", top, 0.8f);
            Fx.Burst(top, alwaysFilled ? shown : Murky, 12, 1.8f, 0.07f, 0.6f, 1.5f, false, 0.2f);
        }
        if (state != lastState && state == KesselStation.KesselState.Fertig)
        {
            if (result >= 0)
            {
                Sfx.Play("trank_fertig", top, 1f, 0f);
                Fx.Burst(top + Vector3.up * 0.1f, recipeColor, 25, 2f, 0.1f, 1f, -0.2f, true, 0.3f);
            }
            else
            {
                Sfx.Play("matsch", top, 1f, 0f);
                Fx.Burst(top, new Color(Brown.r, Brown.g, Brown.b, 0.8f), 15, 0.8f, 0.35f, 1.5f, -0.1f, false, 0.3f);
            }
        }
        bool emptiedMatsch = lastState == KesselStation.KesselState.Fertig && lastResult < 0 && count == 0;
        bool emptiedWrong = lastState == KesselStation.KesselState.Leer && state == KesselStation.KesselState.Leer && lastCount > 0 && count == 0;
        if (emptiedMatsch || emptiedWrong)
            Sfx.Play("platsch", top, 0.8f);

        lastCount = count; lastState = state; lastResult = result;

        // Dauerhafte Effekte
        bool empty = count == 0 && state == KesselStation.KesselState.Leer;
        bool brewing = state == KesselStation.KesselState.Braut;
        bool done = state == KesselStation.KesselState.Fertig;
        bool ready = done && result >= 0;

        float targetVolume = empty ? 0f : brewing ? 0.7f : done ? 0.45f : 0.3f;
        if (bubbling != null) bubbling.volume = Mathf.MoveTowards(bubbling.volume, targetVolume, Time.deltaTime * 1.5f);

        Color target;
        if (empty) target = idleColor;
        else if (done) target = result >= 0 ? recipeColor : Brown;
        else if (brewing) target = Color.Lerp(Murky, new Color(0.55f, 0.35f, 0.65f), Mathf.PingPong(Time.time * 0.8f, 1f));
        else target = Murky;
        shown = Color.Lerp(shown, target, Time.deltaTime * 4f);

        float steamRate = brewing ? 14f : done ? 6f : !empty ? 2.5f : alwaysFilled ? 2.5f : 0f;
        Fx.SetRate(steam, steamRate);
        if (alwaysFilled)
        {
            Color smoke = Color.Lerp(Color.white, shown, 0.7f);
            smoke.a = 0.28f;
            Fx.SetColor(steam, smoke);
        }
        Fx.SetRate(sparkle, ready ? 8f : alwaysFilled && empty ? 1.5f : 0f);
        Fx.SetColor(sparkle, ready ? recipeColor : shown);

        // Inhalt
        bool visible = alwaysFilled || count > 0;
        liquid.gameObject.SetActive(visible);
        if (visible)
        {
            float bob = brewing ? Mathf.Sin(Time.time * 7f) * 0.008f : 0f;
            liquid.position = liquidBase + Vector3.up * bob;
            liquidMat.SetColor("_BaseColor", alwaysFilled ? shown * 0.6f : shown);
            if (alwaysFilled)
            {
                float strength = ready ? 1.1f : brewing ? 0.8f : empty ? 0.45f : 0.25f;
                liquidMat.SetColor("_EmissionColor", shown.linear * strength);
            }
        }

        // Blasen: beim Brauen schneller und größer
        for (int i = 0; i < bubbles.Length; i++)
        {
            float speed = brewing ? 1.6f : 0.55f;
            float t = Mathf.Repeat(Time.time * speed * (0.8f + 0.05f * i) + i * 0.37f, 1f);
            float angle = i * 2.399963f + Mathf.Floor(Time.time * speed * (0.8f + 0.05f * i) + i * 0.37f) * 1.7f;
            float radius = liquidSize * 0.4f * Mathf.Sqrt((i + 0.5f) / bubbles.Length);
            float size = (brewing ? 0.11f : 0.065f) * Mathf.Sin(t * Mathf.PI);
            bubbles[i].position = liquidBase + new Vector3(Mathf.Cos(angle) * radius, 0.008f, Mathf.Sin(angle) * radius);
            bubbles[i].localScale = new Vector3(size, size * 0.7f, size);
        }

        if (glow != null)
        {
            glow.color = shown;
            glow.intensity = glowBase * (brewing ? 1.25f + 0.35f * Mathf.Sin(Time.time * 6f) : ready ? 1.5f : empty ? 1f : 0.8f);
        }
    }
}
