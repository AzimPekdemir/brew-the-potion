using System.Collections.Generic;
using UnityEngine;

// Bilder der Zutaten aus Resources/Icons: für Rezepttafeln, Bestellungen und die Anzeige am Kessel
public static class IngredientIcons
{
    static readonly string[] Kinds = { "pilz", "kraut", "kristall" };
    static readonly Dictionary<int, Texture2D> textures = new Dictionary<int, Texture2D>();
    static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();

    // Jede Zutat in jedem Zustand, für die es ein Bild gibt
    public static readonly int[] Codes =
    {
        Ingredients.Code(0, IngredientState.Roh), Ingredients.Code(0, IngredientState.Gebraten),
        Ingredients.Code(0, IngredientState.Verbrannt), Ingredients.Code(1, IngredientState.Roh),
        Ingredients.Code(1, IngredientState.Geschnitten), Ingredients.Code(2, IngredientState.Roh),
    };

    // z. B. "pilz_gebraten"
    public static string Name(int code) => Kinds[code / 10] + "_" + Ingredients.StateName((IngredientState)(code % 10));

    public static Texture2D Tex(int code)
    {
        if (!textures.TryGetValue(code, out var t) || t == null) textures[code] = t = Resources.Load<Texture2D>("Icons/" + Name(code));
        return t;
    }

    public static Material Mat(int code)
    {
        if (!materials.TryGetValue(code, out var m) || m == null) materials[code] = m = Resources.Load<Material>("Icons/" + Name(code));
        return m;
    }
}
