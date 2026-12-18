using UnityEngine;

// Sounds und Effekte für Zutaten und Flaschen. Läuft auf jedem Rechner und liest nur den synchronisierten Zustand.
[RequireComponent(typeof(Pickupable))]
public class ItemFeedback : MonoBehaviour
{
    Pickupable item;
    PotionBottle bottle;

    bool initialized;
    ulong lastHolder;
    IngredientState lastState;
    float lastChop;
    int lastRecipe;
    Vector3 lastPos;
    float lastSpeed;
    float nextImpact;
    float nextHerdCheck;

    AudioSource sizzle;
    ParticleSystem steam;

    void Awake()
    {
        item = GetComponent<Pickupable>();
        bottle = GetComponent<PotionBottle>();
    }

    void Update()
    {
        if (!item.IsSpawned) return;
        Vector3 pos = transform.position;

        if (!initialized)
        {
            initialized = true;
            lastHolder = item.holder.Value;
            lastState = item.state.Value;
            lastChop = item.chopProgress.Value;
            lastRecipe = bottle != null ? bottle.recipe.Value : PotionBottle.Empty;
            lastPos = pos;
            if (lastHolder != Pickupable.NoHolder) Sfx.Play(bottle != null ? "flasche" : "aufheben", pos, 0.6f);
            return;
        }

        // Aufheben
        ulong holder = item.holder.Value;
        if (holder != lastHolder)
        {
            if (holder != Pickupable.NoHolder) Sfx.Play(bottle != null ? "flasche" : "aufheben", pos, 0.6f);
            lastHolder = holder;
        }

        // Braten / Anbrennen
        var state = item.state.Value;
        if (state != lastState)
        {
            if (state == IngredientState.Gebraten)
                Fx.Burst(pos, new Color(1f, 0.7f, 0.3f), 8, 1.2f, 0.05f, 0.5f, 0f, true);
            else if (state == IngredientState.Verbrannt)
            {
                Sfx.Play("pilz_verbrannt", pos, 0.8f);
                Fx.Burst(pos + Vector3.up * 0.1f, new Color(0.15f, 0.13f, 0.12f, 0.8f), 14, 0.6f, 0.35f, 1.8f, -0.15f);
            }
            lastState = state;
        }

        // Hacken
        float chop = item.chopProgress.Value;
        if (chop > lastChop + 0.01f)
        {
            Sfx.Play("hacken", pos, 0.8f, 0.12f);
            Fx.Burst(pos, new Color(0.35f, 0.75f, 0.3f), 6, 1.5f, 0.04f, 0.5f, 1.5f);
        }
        lastChop = chop;

        // Flasche gefüllt
        if (bottle != null)
        {
            int recipe = bottle.recipe.Value;
            if (recipe != lastRecipe && lastRecipe == PotionBottle.Empty && recipe != PotionBottle.Empty)
            {
                Sfx.Play("abfuellen", pos, 0.8f);
                Color c = recipe >= 0 && recipe < Recipes.All.Length ? Recipes.All[recipe].color : new Color(0.4f, 0.3f, 0.2f);
                Fx.Burst(pos, c, 14, 1f, 0.06f, 0.8f, -0.2f, true);
            }
            lastRecipe = recipe;
        }

        // Aufprall / Ablegen: schnelle Bewegung, die plötzlich stoppt
        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            bool held = item.IsLocallyHeld;
            float speed = (pos - lastPos).magnitude / dt;
            if (!held && lastSpeed > 2.5f && speed < 0.8f && Time.time > nextImpact)
            {
                Sfx.Play("ablegen", pos, 0.25f + Mathf.Clamp01(lastSpeed / 8f) * 0.6f, 0.15f);
                nextImpact = Time.time + 0.15f;
            }
            lastSpeed = held ? 0f : speed;
            lastPos = pos;
        }

        // Brutzeln auf dem Herd
        if (Time.time >= nextHerdCheck)
        {
            nextHerdCheck = Time.time + 0.2f;
            bool frying = item.itemName == "Pilze" && !item.IsLocallyHeld &&
                          (state == IngredientState.Roh || state == IngredientState.Gebraten) && OnHerd();
            SetFrying(frying);
        }
        if (steam != null) steam.transform.position = pos + Vector3.up * 0.05f;
    }

    bool OnHerd()
    {
        var st = item.StationBelow();
        return st != null && st.type == StationType.Herd;
    }

    void SetFrying(bool on)
    {
        if (on && sizzle == null)
        {
            sizzle = Sfx.Loop("herd_brutzeln_loop", transform, transform.position, 0.55f);
            steam = Fx.Emitter(transform.position, new Color(1f, 1f, 1f, 0.3f), 0.4f, 0.15f, 1.2f, false, -0.05f, 2.5f);
            Fx.SetRate(steam, 6f);
        }
        else if (!on && sizzle != null)
        {
            Destroy(sizzle.gameObject);
            sizzle = null;
            StopSteam();
        }
    }

    void StopSteam()
    {
        if (steam == null) return;
        steam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(steam.gameObject, 2f);
        steam = null;
    }

    void OnDestroy() => StopSteam();
}
