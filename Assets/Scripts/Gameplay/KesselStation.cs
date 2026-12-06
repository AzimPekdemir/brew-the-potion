using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Kessel: Zutaten hineinwerfen oder ablegen -> braut -> mit leerer Flasche abfüllen.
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

    public bool IsReady => kesselState.Value == KesselState.Fertig;

    void Update()
    {
        if (!IsSpawned) return;
        if (IsServer) ServerTick();
        if (label != null) label.text = BuildLabel();
    }

    void ServerTick()
    {
        if (kesselState.Value != KesselState.Fertig && contents.Count < maxIngredients && pot != null)
        {
            Vector3 center = pot.position + Vector3.up * 0.45f;
            foreach (var col in Physics.OverlapSphere(center, 0.55f, ~0, QueryTriggerInteraction.Ignore))
            {
                var p = col.GetComponentInParent<Pickupable>();
                if (p == null || !p.IsSpawned || p.IsHeld || !p.IsIngredient) continue;
                contents.Add(p.IngredientCode);
                p.NetworkObject.Despawn(true);
                kesselState.Value = KesselState.Braut;
                brewDone.Value = NetworkManager.ServerTime.Time + brewTime;
                if (contents.Count >= maxIngredients) break;
            }
        }

        if (kesselState.Value == KesselState.Braut && NetworkManager.ServerTime.Time >= brewDone.Value)
        {
            var list = new List<int>();
            foreach (var c in contents) list.Add(c);
            result.Value = Recipes.Match(list);
            kesselState.Value = KesselState.Fertig;
        }
    }

    [Rpc(SendTo.Server)]
    public void FillBottleRpc(NetworkObjectReference bottleRef)
    {
        if (kesselState.Value != KesselState.Fertig) return;
        if (!bottleRef.TryGet(out NetworkObject no)) return;
        var bottle = no.GetComponent<PotionBottle>();
        if (bottle == null || bottle.recipe.Value != PotionBottle.Empty) return;
        bottle.recipe.Value = result.Value;
        ServerReset();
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
                return "Braut... " + Mathf.CeilToInt((float)System.Math.Max(0, left)) + "s\n" + ContentText();
            case KesselState.Fertig:
                return (result.Value >= 0 ? Recipes.Name(result.Value) : "Matsch!") + "\nFlasche fuellen";
            default:
                return "Kessel (leer)";
        }
    }

    string ContentText()
    {
        var parts = new List<string>();
        foreach (var c in contents) parts.Add(Ingredients.Describe(c));
        return string.Join("\n", parts);
    }
}
