using UnityEngine;

// Eines von zwei verbundenen Portalen. +Z zeigt aus dem Portal in den Raum, die Position liegt
// unten in der Mitte der Öffnung. Was hineinfliegt, kommt beim Partner wieder heraus.
public class Portal : MonoBehaviour
{
    public Portal partner;
    public float minSpeed = 3f;
    public float maxSpeed = 4.5f;

    static float walkReady;
    static readonly Color Violet = new Color(0.62f, 0.4f, 1f);

    // Rechnet Ort und Tempo auf die Seite des Partners um. False, wenn nichts hineinfliegt.
    public bool Transfer(Vector3 position, Vector3 velocity, out Vector3 exitPosition, out Vector3 exitVelocity)
    {
        exitPosition = position;
        exitVelocity = velocity;
        if (partner == null || Vector3.Dot(velocity, transform.forward) > -0.2f) return false;

        var intoLocal = Quaternion.Inverse(transform.rotation);
        Vector3 p = intoLocal * (position - transform.position);
        Vector3 v = intoLocal * velocity;

        // Hinein wird hinaus: in Flugrichtung weiter, mit gezähmtem Tempo, damit es im Raum landet
        float speed = Mathf.Clamp(new Vector2(v.x, v.z).magnitude, minSpeed, maxSpeed);
        Vector3 flat = new Vector3(-v.x, 0f, -v.z).normalized * speed;
        flat.y = Mathf.Clamp(v.y, 1f, 1.5f);
        exitVelocity = partner.transform.rotation * flat;
        exitPosition = partner.transform.position + partner.transform.rotation *
            new Vector3(Mathf.Clamp(-p.x, -0.6f, 0.6f), Mathf.Clamp(p.y, 0.3f, 1.9f), 0.55f);
        return true;
    }

    void OnTriggerEnter(Collider other) => Enter(other);
    void OnTriggerStay(Collider other) => Enter(other);

    void Enter(Collider other)
    {
        var item = other.GetComponentInParent<Pickupable>();
        if (item != null)
        {
            item.TryPortal(this);
            return;
        }
        var player = other.GetComponentInParent<PlayerNetwork>();
        if (player != null) Walk(player);
    }

    // Allein zum Ausprobieren darf man selbst durchlaufen; zu mehreren bleibt jeder auf seiner Seite
    void Walk(PlayerNetwork player)
    {
        if (partner == null || !player.IsSpawned || !player.IsOwner || Time.time < walkReady || !PlayerNetwork.Alone) return;
        var local = transform.InverseTransformPoint(player.transform.position);
        if (local.z > 0.45f || Mathf.Abs(local.x) > 0.6f) return;
        if (!player.TryGetComponent<CharacterController>(out var cc) || Vector3.Dot(cc.velocity, transform.forward) > -0.2f) return;

        walkReady = Time.time + 1f;
        Vector3 entry = player.transform.position;
        Vector3 exit = partner.transform.position + partner.transform.rotation * new Vector3(-local.x, 0f, 1f);
        var turn = partner.transform.rotation * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Inverse(transform.rotation);
        player.Warp(exit, turn * player.transform.rotation);
        PlayFx(entry + Vector3.up, exit + Vector3.up);
    }

    public static void PlayFx(Vector3 entry, Vector3 exit)
    {
        Sfx.Play("portal", entry, 0.7f);
        Sfx.Play("portal", exit, 0.7f);
        Fx.Burst(entry, Violet, 14, 1.4f, 0.09f, 0.5f, 0f, true, 0.2f);
        Fx.Burst(exit, Violet, 14, 1.4f, 0.09f, 0.5f, 0f, true, 0.2f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => walkReady = 0f;
}
