using Unity.Netcode;
using UnityEngine;

// Flasche: leer, Matsch oder ein fertiger Trank (Rezept-Index).
public class PotionBottle : NetworkBehaviour
{
    public const int Empty = -2;
    public const int Matsch = -1;

    public readonly NetworkVariable<int> recipe = new NetworkVariable<int>(Empty);

    public Renderer liquid; // Füllung in der Flasche (setzt "Hütte einrichten")

    Material fill;
    Renderer rend;

    void Awake() => rend = GetComponentInChildren<Renderer>();

    public override void OnDestroy()
    {
        if (fill != null) Destroy(fill);
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        recipe.OnValueChanged += (a, b) => UpdateVisual();
        UpdateVisual();
    }

    void UpdateVisual()
    {
        Color c;
        if (recipe.Value == Empty) c = new Color(0.8f, 0.9f, 1f);
        else if (recipe.Value < 0 || recipe.Value >= Recipes.All.Length) c = new Color(0.35f, 0.3f, 0.2f);
        else c = Recipes.All[recipe.Value].color;

        if (liquid != null)
        {
            liquid.enabled = recipe.Value != Empty;
            if (recipe.Value == Empty) return;
            if (fill == null) fill = liquid.material;
            fill.SetColor("_BaseColor", c);
            fill.SetColor("_EmissionColor", recipe.Value >= 0 ? c.linear * 0.9f : Color.black);
            return;
        }
        if (rend == null) return;
        var m = rend.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
    }
}
