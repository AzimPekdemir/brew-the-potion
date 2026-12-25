using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Unter der Kessel-Anzeige: was drin ist, als Bilder. Anzeige und Bilder drehen sich zum eigenen Spieler.
public class KesselIcons : MonoBehaviour
{
    const float Size = 0.18f, Gap = 0.015f;

    readonly List<MeshRenderer> slots = new List<MeshRenderer>();

    public static KesselIcons On(TextMesh label)
    {
        label.anchor = TextAnchor.LowerCenter; // Schrift über dem Punkt, Bilder darunter
        var icons = label.GetComponent<KesselIcons>();
        return icons != null ? icons : label.gameObject.AddComponent<KesselIcons>();
    }

    public void Show(NetworkList<int> contents, bool visible)
    {
        int count = visible ? contents.Count : 0;
        while (slots.Count < count) slots.Add(Slot());
        float width = count * Size + (count - 1) * Gap;
        for (int i = 0; i < slots.Count; i++)
        {
            bool used = i < count;
            slots[i].gameObject.SetActive(used);
            if (!used) continue;
            slots[i].transform.localPosition = new Vector3(-width / 2f + Size / 2f + i * (Size + Gap), -(Size / 2f + Gap), 0f);
            var material = IngredientIcons.Mat(contents[i]);
            if (slots[i].sharedMaterial != material) slots[i].sharedMaterial = material;
        }
    }

    MeshRenderer Slot()
    {
        var go = new GameObject("Bild", typeof(MeshFilter));
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(Size, Size, 1f);
        go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var away = transform.position - cam.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > 0.04f) transform.rotation = Quaternion.LookRotation(away);
    }
}
