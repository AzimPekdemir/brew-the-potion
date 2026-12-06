using Unity.Netcode;
using UnityEngine;

// Flasche: leer, Matsch oder ein fertiger Trank (Rezept-Index).
public class PotionBottle : NetworkBehaviour
{
    public const int Empty = -2;
    public const int Matsch = -1;

    public readonly NetworkVariable<int> recipe = new NetworkVariable<int>(Empty);

    Renderer rend;

    void Awake() => rend = GetComponentInChildren<Renderer>();

    public override void OnNetworkSpawn()
    {
        recipe.OnValueChanged += (a, b) => UpdateVisual();
        UpdateVisual();
    }

    void UpdateVisual()
    {
        if (rend == null) return;
        Color c;
        if (recipe.Value == Empty) c = new Color(0.8f, 0.9f, 1f);
        else if (recipe.Value < 0 || recipe.Value >= Recipes.All.Length) c = new Color(0.35f, 0.3f, 0.2f);
        else c = Recipes.All[recipe.Value].color;
        var m = rend.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
    }
}
