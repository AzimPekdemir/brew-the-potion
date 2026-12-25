using System;
using System.Collections.Generic;
using UnityEngine;

public enum IngredientState : byte { Roh, Gebraten, Geschnitten, Verbrannt }
public enum PenaltyEffect : byte { Langsamkeit, Betrunken, Huepfen, Stumm }

public static class Ingredients
{
    public static readonly string[] Kinds = { "Pilze", "Kraeuter", "Kristalle" };
    static readonly string[] Singular = { "Pilz", "Kraut", "Kristall" };

    public static int KindIndex(string itemName) => Array.IndexOf(Kinds, itemName);
    // Anzeigename einer Sorte (die Namen in Kinds sind Kennungen und bleiben ohne Umlaut)
    public static string Label(string kind) => kind == "Kraeuter" ? "Kräuter" : kind;
    public static int Code(int kind, IngredientState state) => kind * 10 + (int)state;

    public static string StateName(IngredientState s)
    {
        switch (s)
        {
            case IngredientState.Gebraten: return "gebraten";
            case IngredientState.Geschnitten: return "gehackt";
            case IngredientState.Verbrannt: return "verbrannt";
            default: return "roh";
        }
    }

    public static string Describe(int code)
    {
        int kind = code / 10;
        var state = (IngredientState)(code % 10);
        string name = kind >= 0 && kind < Singular.Length ? Singular[kind] : "?";
        return state == IngredientState.Roh ? name : name + " " + StateName(state);
    }
}

public class Recipe
{
    public string name;
    public int[] codes;
    public PenaltyEffect penalty;
    public string penaltyName;
    public float penaltyDuration;
    public Color color;

    public string IngredientList
    {
        get
        {
            var counts = new Dictionary<int, int>();
            foreach (var c in codes) counts[c] = counts.TryGetValue(c, out int n) ? n + 1 : 1;
            var parts = new List<string>();
            foreach (var kv in counts) parts.Add(kv.Value + "x " + Ingredients.Describe(kv.Key));
            return string.Join(", ", parts);
        }
    }
}

public static class Recipes
{
    static int C(int kind, IngredientState s) => Ingredients.Code(kind, s);

    public static readonly Recipe[] All =
    {
        new Recipe
        {
            name = "Schneckentrank",
            codes = new[] { C(0, IngredientState.Gebraten), C(0, IngredientState.Gebraten), C(0, IngredientState.Gebraten) },
            penalty = PenaltyEffect.Langsamkeit, penaltyName = "Langsamkeit", penaltyDuration = 10f,
            color = new Color(0.45f, 0.75f, 0.25f)
        },
        new Recipe
        {
            name = "Rauschtrank",
            codes = new[] { C(1, IngredientState.Geschnitten), C(1, IngredientState.Geschnitten), C(2, IngredientState.Roh) },
            penalty = PenaltyEffect.Betrunken, penaltyName = "Betrunken", penaltyDuration = 10f,
            color = new Color(0.8f, 0.3f, 0.75f)
        },
        new Recipe
        {
            name = "Hüpftrank",
            codes = new[] { C(2, IngredientState.Roh), C(2, IngredientState.Roh), C(0, IngredientState.Gebraten) },
            penalty = PenaltyEffect.Huepfen, penaltyName = "Dauerhüpfen", penaltyDuration = 10f,
            color = new Color(0.3f, 0.6f, 1f)
        },
        new Recipe
        {
            name = "Schweigetrank",
            codes = new[] { C(1, IngredientState.Geschnitten), C(0, IngredientState.Gebraten), C(2, IngredientState.Roh) },
            penalty = PenaltyEffect.Stumm, penaltyName = "Stumm", penaltyDuration = 12f,
            color = new Color(0.9f, 0.9f, 0.85f)
        },
    };

    // Index des passenden Rezepts oder -1 (Matsch)
    public static int Match(IList<int> contents)
    {
        var sorted = new List<int>(contents);
        sorted.Sort();
        for (int i = 0; i < All.Length; i++)
        {
            var need = new List<int>(All[i].codes);
            need.Sort();
            if (need.Count != sorted.Count) continue;
            bool ok = true;
            for (int j = 0; j < need.Count; j++) if (need[j] != sorted[j]) { ok = false; break; }
            if (ok) return i;
        }
        return -1;
    }

    // Kann aus diesen (noch unvollständigen) Zutaten noch ein Rezept werden?
    public static bool CanStillMatch(IList<int> contents)
    {
        foreach (var r in All)
        {
            var need = new List<int>(r.codes);
            bool ok = true;
            foreach (var c in contents)
            {
                if (!need.Remove(c)) { ok = false; break; }
            }
            if (ok) return true;
        }
        return false;
    }

    public static string Name(int recipe)
    {
        if (recipe == PotionBottle.Empty) return "leere Flasche";
        if (recipe < 0 || recipe >= All.Length) return "Matsch";
        return All[recipe].name;
    }
}
