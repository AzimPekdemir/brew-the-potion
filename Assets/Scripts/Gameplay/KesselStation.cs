using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Kessel: Zutaten hineinwerfen oder ablegen. Sobald alle drin sind, braut er.
// Fertigen Trank mit leerer Flasche abfüllen. Matsch oder falsche Zutaten mit leerer Hand auskippen.
public class KesselStation : NetworkBehaviour
{
    public enum KesselState : byte { Leer, Braut, Fertig }

    public Transform pot;
    public TextMesh label;
    public float brewTime = 5f;
    public int maxIngredients = 3;

    public readonly NetworkList<int> contents = new NetworkList<int>();
    public readonly NetworkVariable<KesselState> kesselState = new NetworkVariable<KesselState>(KesselState.Leer);
    public readonly NetworkVariable<double> brewDone = new NetworkVariable<double>(0);
    public readonly NetworkVariable<int> result = new NetworkVariable<int>(PotionBottle.Empty);

    KesselIcons icons;

    void Awake()
    {
        if (GetComponent<KesselFeedback>() == null) gameObject.AddComponent<KesselFeedback>();
    }

    public bool IsReady => kesselState.Value == KesselState.Fertig && result.Value >= 0;
    public bool IsMatsch => kesselState.Value == KesselState.Fertig && result.Value < 0;

    // Mit leerer Hand auskippen: Matsch, oder Zutaten, die zu keinem Rezept mehr passen
    public bool CanEmpty => IsMatsch ||
        (kesselState.Value == KesselState.Leer && contents.Count > 0 && !Recipes.CanStillMatch(ContentList(), RecipeCount));

    static int RecipeCount => Recipes.Count(Maps.Current);

    List<int> ContentList()
    {
        var list = new List<int>();
        foreach (var c in contents) list.Add(c);
        return list;
    }

    void Update()
    {
        if (!IsSpawned)
        {
            // Im Hauptmenü bleibt die Kessel-Anzeige leer
            if (label != null && label.text.Length > 0) label.text = "";
            if (icons != null) icons.Show(contents, false);
            return;
        }
        if (IsServer) ServerTick();
        if (label == null) return;
        if (icons == null) icons = KesselIcons.On(label);
        label.text = BuildLabel();
        icons.Show(contents, kesselState.Value != KesselState.Fertig);
    }

    void ServerTick()
    {
        if (kesselState.Value == KesselState.Leer && contents.Count < maxIngredients && pot != null)
        {
            Vector3 center = pot.position + Vector3.up * 0.45f;
            foreach (var col in Physics.OverlapSphere(center, 0.55f, ~0, QueryTriggerInteraction.Ignore))
            {
                var p = col.GetComponentInParent<Pickupable>();
                if (p == null || !p.IsSpawned || p.IsHeld || !p.IsIngredient) continue;
                contents.Add(p.IngredientCode);
                p.NetworkObject.Despawn(true);
                if (contents.Count >= maxIngredients)
                {
                    kesselState.Value = KesselState.Braut;
                    brewDone.Value = NetworkManager.ServerTime.Time + brewTime;
                    break;
                }
            }
        }

        if (kesselState.Value == KesselState.Braut && NetworkManager.ServerTime.Time >= brewDone.Value)
        {
            result.Value = Recipes.Match(ContentList(), RecipeCount);
            kesselState.Value = KesselState.Fertig;
        }
    }

    [Rpc(SendTo.Server)]
    public void FillBottleRpc(NetworkObjectReference bottleRef)
    {
        if (!IsReady) return;
        if (!bottleRef.TryGet(out NetworkObject no)) return;
        var bottle = no.GetComponent<PotionBottle>();
        if (bottle == null || bottle.recipe.Value != PotionBottle.Empty) return;
        bottle.recipe.Value = result.Value;
        ServerReset();
    }

    [Rpc(SendTo.Server)]
    public void EmptyRpc()
    {
        if (CanEmpty) ServerReset();
    }

    public void ServerReset()
    {
        contents.Clear();
        kesselState.Value = KesselState.Leer;
        result.Value = PotionBottle.Empty;
    }

    string BuildLabel()
    {
        switch (kesselState.Value)
        {
            case KesselState.Braut:
                double left = brewDone.Value - NetworkManager.ServerTime.Time;
                return "Braut... " + Mathf.CeilToInt((float)System.Math.Max(0, left)) + "s";
            case KesselState.Fertig:
                return result.Value >= 0
                    ? Recipes.Name(result.Value) + "\nmit Flasche abfüllen"
                    : "Matsch!\nmit leerer Hand auskippen";
            default:
                if (contents.Count == 0) return "Kessel 0/" + maxIngredients;
                string text = "Kessel " + contents.Count + "/" + maxIngredients;
                if (!Recipes.CanStillMatch(ContentList(), RecipeCount)) text += "\npasst zu keinem Rezept!\nmit leerer Hand auskippen";
                return text;
        }
    }
}
