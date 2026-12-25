using UnityEngine;

// Glattes Eis (Map Eishöhle): Spieler gleiten darauf weiter (FirstPersonController),
// geworfene Zutaten haben kaum Reibung und rutschen bis zum Schnee.
[RequireComponent(typeof(Collider))]
public class Slippery : MonoBehaviour
{
    static PhysicsMaterial ice;

    void Awake()
    {
        if (ice == null)
            ice = new PhysicsMaterial("Eis")
            {
                dynamicFriction = 0.2f,
                staticFriction = 0.22f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
        GetComponent<Collider>().sharedMaterial = ice;
    }

    // Domain Reload ist aus: beim Start des Play-Modus zurücksetzen
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => ice = null;
}
