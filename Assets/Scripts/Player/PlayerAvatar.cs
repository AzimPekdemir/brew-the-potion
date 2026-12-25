using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Die sichtbare Figur eines Spielers: Hexe oder Hexenmeister, jeder im Raum sieht anders aus.
// Beine, Arme und Kopf bewegen sich aus der Bewegung heraus (ohne Animator).
// Der eigene Spieler sieht seine Figur nicht (PlayerNetwork blendet sie aus).
public class PlayerAvatar : NetworkBehaviour
{
    [System.Serializable]
    public class Figur
    {
        public GameObject root;
        public Transform koerper, kopf, armR, armL, beinR, beinL;
        public Vector3 ruhe; // Lage des Körpers im Stand
    }

    public Figur[] figuren;
    // Vom rechten Schultergelenk zur Hand, wenn der Arm hängt (links gespiegelt)
    public Vector3 hand = new Vector3(0.105f, -0.46f, 0.022f);

    // Welche Figur (vergibt der Server) und wohin der Spieler schaut (hoch/runter)
    public readonly NetworkVariable<int> figur = new NetworkVariable<int>(-1);
    readonly NetworkVariable<sbyte> blick = new NetworkVariable<sbyte>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    readonly NetworkVariable<bool> winzig = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    public bool IsTiny => IsSpawned && winzig.Value;

    // Besitzer: Schrumpftrank an oder aus, die anderen sehen eine kleine Figur
    public void SetTiny(bool on)
    {
        if (IsSpawned && IsOwner && winzig.Value != on) winzig.Value = on;
    }

    PlayerNetwork player;
    Figur aktiv;
    Vector3 lastPosition, velocity;
    float phase, walk, idle, throwTime = 1f, chopTime = 1f, nextSend;

    void Awake() => player = GetComponent<PlayerNetwork>();

    public override void OnNetworkSpawn()
    {
        if (IsServer) figur.Value = FreeFigure();
        figur.OnValueChanged += OnFigur;
        Show(figur.Value);
    }

    public override void OnNetworkDespawn() => figur.OnValueChanged -= OnFigur;

    void OnFigur(int old, int value) => Show(value);

    // Server: die erste Figur, die noch niemand trägt
    int FreeFigure()
    {
        var used = new HashSet<int>();
        foreach (var other in FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None))
            if (other != this && other.IsSpawned) used.Add(other.figur.Value);
        for (int i = 0; i < figuren.Length; i++)
            if (!used.Contains(i)) return i;
        return 0;
    }

    public void Show(int index)
    {
        if (figuren == null || figuren.Length == 0) return;
        index = Mathf.Clamp(index, 0, figuren.Length - 1);
        for (int i = 0; i < figuren.Length; i++) figuren[i].root.SetActive(i == index);
        aktiv = figuren[index];
        lastPosition = transform.position;
    }

    // Besitzer: Blickrichtung für die anderen (nur wenn sie sich spürbar ändert)
    void Update()
    {
        if (!IsSpawned || !IsOwner || player == null || Time.unscaledTime < nextSend) return;
        float pitch = player.cameraObject.transform.localEulerAngles.x;
        if (pitch > 180f) pitch -= 360f;
        int value = Mathf.Clamp(Mathf.RoundToInt(pitch), -85, 85);
        if (Mathf.Abs(value - blick.Value) < 4) return;
        blick.Value = (sbyte)value;
        nextSend = Time.unscaledTime + 0.1f;
    }

    // Wurf-Geste bei allen anderen
    [Rpc(SendTo.NotOwner)]
    public void ThrowRpc() => Throw();

    public void Throw() => throwTime = 0f;

    // Hacken am Schneidebrett, ebenfalls bei allen anderen
    [Rpc(SendTo.NotOwner)]
    public void ChopRpc() => Chop();

    public void Chop() => chopTime = 0f;

    void LateUpdate()
    {
        if (!IsSpawned || IsOwner) return;
        if (aktiv != null)
        {
            var scale = aktiv.root.transform.localScale;
            float size = Mathf.MoveTowards(scale.y, winzig.Value ? 0.6f : 1f, 1.5f * Time.deltaTime);
            aktiv.root.transform.localScale = new Vector3(size, size, size);
        }
        var item = Pickupable.HeldBy(OwnerClientId);
        Animate(Time.deltaTime, blick.Value, item != null ? item.transform.position : (Vector3?)null);
    }

    static float Smooth(float speed, float dt) => 1f - Mathf.Exp(-speed * dt);

    static void Turn(Transform part, Quaternion target, float speed, float dt) =>
        part.localRotation = Quaternion.Slerp(part.localRotation, target, Smooth(speed, dt));

    // Ein Bild weiter: Weg seit dem letzten Aufruf, Blick und (falls getragen) Ort des Gegenstands
    public void Animate(float dt, float pitch, Vector3? grip)
    {
        if (aktiv == null || dt <= 0f) return;
        Vector3 step = transform.position - lastPosition;
        lastPosition = transform.position;
        if (step.sqrMagnitude > 2.25f) step = Vector3.zero; // versetzt worden, nicht gelaufen
        velocity = Vector3.Lerp(velocity, step / dt, Smooth(14f, dt));
        float speed = new Vector2(velocity.x, velocity.z).magnitude;
        walk = Mathf.MoveTowards(walk, Mathf.Clamp01(speed / 3.5f), 5f * dt);
        phase = Mathf.Repeat(phase + speed * 2.6f * dt, 2f * Mathf.PI);
        bool air = Mathf.Abs(velocity.y) > 1.5f;
        float s = Mathf.Sin(phase);
        float swing = s * 34f * walk;

        Turn(aktiv.beinR, Quaternion.Euler(air ? -28f : swing, 0f, 0f), 18f, dt);
        Turn(aktiv.beinL, Quaternion.Euler(air ? 14f : -swing, 0f, 0f), 18f, dt);

        // Körper wippt und wiegt sich beim Laufen; im Stand atmet er und die Arme pendeln leicht
        idle = Mathf.Repeat(idle + dt, 200f * Mathf.PI);
        float breath = Mathf.Sin(idle * 2.2f) * (1f - walk);
        float sway = Mathf.Sin(idle * 1.3f) * 4f * (1f - walk);
        float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.035f * walk + breath * 0.008f;
        float chop = chopTime < 1f ? Mathf.Sin(chopTime * Mathf.PI) : 0f;
        float lean = 5f * walk + 9f * chop, roll = s * 3.5f * walk;
        aktiv.koerper.localPosition = aktiv.ruhe + Vector3.up * bob;
        aktiv.koerper.localRotation = Quaternion.Euler(lean, 0f, roll);
        // nach unten nur wenig, sonst taucht der Bart in die Brust
        Turn(aktiv.kopf, Quaternion.Euler(Mathf.Clamp(pitch, -28f, 16f) - lean, sway * 1.2f, -roll * 0.6f), 12f, dt);

        var armR = Quaternion.Euler(-swing * 0.8f, 0f, air ? 24f : 3f + sway * 0.6f);
        var armL = Quaternion.Euler(swing * 0.8f, 0f, air ? -24f : -3f - sway * 0.6f);
        float armSpeed = 20f;
        if (chopTime < 1f)
        {
            // ausholen, zuschlagen
            chopTime += dt / 0.34f;
            float x = chopTime < 0.45f ? Mathf.Lerp(-45f, -115f, chopTime / 0.45f) : Mathf.Lerp(-115f, -28f, (chopTime - 0.45f) / 0.25f);
            armR = Quaternion.Euler(x, 0f, -10f);
            armL = Quaternion.Euler(-40f, 0f, 6f);
            armSpeed = 34f;
        }
        else if (grip.HasValue)
        {
            // rechte Hand unter den Gegenstand, die linke hält mit
            Vector3 dir = aktiv.koerper.InverseTransformDirection(grip.Value + Vector3.down * 0.1f - aktiv.armR.position);
            armR = Quaternion.FromToRotation(hand, dir);
            armL = Quaternion.Euler(-42f, 0f, -4f);
            throwTime = 1f;
        }
        else if (throwTime < 1f)
        {
            throwTime += dt / 0.4f;
            var pose = Quaternion.Euler(Mathf.Lerp(-135f, -30f, Mathf.Clamp01(throwTime * 1.4f)), 0f, 6f);
            armR = Quaternion.Slerp(pose, armR, Mathf.SmoothStep(0f, 1f, (throwTime - 0.6f) / 0.4f));
        }
        Turn(aktiv.armR, armR, armSpeed, dt);
        Turn(aktiv.armL, armL, 14f, dt);
    }
}
