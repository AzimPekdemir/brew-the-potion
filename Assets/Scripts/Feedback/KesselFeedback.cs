using UnityEngine;

// Blubbern, Dampf, Spritzer, Funkeln und sichtbarer Inhalt am Kessel. Liest nur den synchronisierten Zustand.
[RequireComponent(typeof(KesselStation))]
public class KesselFeedback : MonoBehaviour
{
    KesselStation kessel;
    AudioSource bubbling;
    ParticleSystem steam, sparkle;
    Transform liquid;
    Material liquidMat;
    Vector3 top, liquidBase;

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

        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Inhalt";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, true);
        liquidBase = kessel.pot.position + Vector3.up * 0.405f;
        go.transform.position = liquidBase;
        go.transform.localScale = new Vector3(0.82f, 0.01f, 0.82f);
        var baseMat = Resources.Load<Material>("Fx/Liquid");
        var r = go.GetComponent<MeshRenderer>();
        if (baseMat != null) r.sharedMaterial = liquidMat = new Material(baseMat);
        else liquidMat = r.material;
        liquid = go.transform;
        go.SetActive(false);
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
            Fx.Burst(top, Murky, 12, 1.8f, 0.07f, 0.6f, 1.5f, false, 0.2f);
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
        float targetVolume = count == 0 ? 0f : state == KesselStation.KesselState.Braut ? 0.7f : state == KesselStation.KesselState.Fertig ? 0.45f : 0.3f;
        if (bubbling != null) bubbling.volume = Mathf.MoveTowards(bubbling.volume, targetVolume, Time.deltaTime * 1.5f);
        Fx.SetRate(steam, count == 0 ? 0f : state == KesselStation.KesselState.Braut ? 14f : state == KesselStation.KesselState.Fertig ? 6f : 2f);
        bool ready = state == KesselStation.KesselState.Fertig && result >= 0;
        Fx.SetRate(sparkle, ready ? 8f : 0f);
        if (ready) Fx.SetColor(sparkle, recipeColor);

        // Inhalt
        liquid.gameObject.SetActive(count > 0);
        if (count > 0)
        {
            Color target;
            if (state == KesselStation.KesselState.Fertig) target = result >= 0 ? recipeColor : Brown;
            else if (state == KesselStation.KesselState.Braut) target = Color.Lerp(Murky, new Color(0.55f, 0.35f, 0.65f), Mathf.PingPong(Time.time * 0.8f, 1f));
            else target = Murky;
            var current = liquidMat.HasProperty("_BaseColor") ? liquidMat.GetColor("_BaseColor") : liquidMat.color;
            var c = Color.Lerp(current, target, Time.deltaTime * 4f);
            if (liquidMat.HasProperty("_BaseColor")) liquidMat.SetColor("_BaseColor", c); else liquidMat.color = c;
            float bob = state == KesselStation.KesselState.Braut ? Mathf.Sin(Time.time * 7f) * 0.008f : 0f;
            liquid.position = liquidBase + Vector3.up * bob;
        }
    }
}
