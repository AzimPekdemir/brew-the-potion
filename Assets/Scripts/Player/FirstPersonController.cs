using UnityEngine;
using UnityEngine.InputSystem;

// WASD laufen, Shift sprinten, Leertaste springen, Maus umschauen. Esc öffnet das Menü (MenuController).
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    public Transform cameraRoot;
    public float walkSpeed = 4.5f;
    public float sprintSpeed = 7f;
    public float jumpHeight = 1.0f;
    public float gravity = -20f;

    [Header("Eis")]
    public float iceGrip = 2.0f;   // wie schnell man auf Eis in die gedrückte Richtung kommt
    public float iceGlide = 1.2f;  // wie schnell man ohne Taste ausgleitet

    // Werden von PlayerEffects (Trank-Strafen) gesetzt
    [HideInInspector] public float speedMultiplier = 1f;
    [HideInInspector] public float cameraRoll;
    [HideInInspector] public Vector2 inputDrift;
    [HideInInspector] public bool autoJump;
    [HideInInspector] public bool inverted;         // verdrehte Steuerung: W läuft rückwärts, A nach rechts
    [HideInInspector] public float heightFactor = 1f; // Augenhöhe (Schrumpftrank)

    float eyeHeight = -1f;

    CharacterController cc;
    float pitch;
    float verticalVelocity;
    Vector3 planar;        // Laufgeschwindigkeit ohne Fallen; auf Eis bleibt ein Rest davon erhalten
    Collider ground;       // worauf man zuletzt stand
    bool onIce;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cameraRoot == null && Camera.main != null) cameraRoot = Camera.main.transform;
    }

    void OnEnable() => LockCursor(true);

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        bool menuOpen = MenuController.IsOpen;
        if (!menuOpen && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame) LockCursor(true);

        // Umschauen
        if (!menuOpen && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 d = mouse.delta.ReadValue() * GameSettings.MouseSensitivity;
            transform.Rotate(0f, d.x, 0f);
            pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
        }
        if (cameraRoot != null)
        {
            cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, cameraRoll);
            var eye = cameraRoot.localPosition;
            if (eyeHeight < 0f) eyeHeight = eye.y;
            eye.y = Mathf.MoveTowards(eye.y, eyeHeight * heightFactor, 1.6f * Time.deltaTime);
            cameraRoot.localPosition = eye;
        }

        // Laufen
        Vector2 input = Vector2.zero;
        if (!menuOpen)
        {
            if (kb.wKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed) input.x -= 1f;
        }
        if (inverted) input = -input;
        input = Vector2.ClampMagnitude(input + inputDrift, 1f);

        float speed = (kb.leftShiftKey.isPressed ? sprintSpeed : walkSpeed) * speedMultiplier;
        Vector3 wanted = (transform.right * input.x + transform.forward * input.y) * speed;

        // Auf Eis folgt die Bewegung der Eingabe nur träge. In der Luft gilt weiter, wovon man abgesprungen ist.
        if (cc.isGrounded) onIce = ground != null && ground.TryGetComponent<Slippery>(out _);
        if (onIce)
        {
            float grip = input.sqrMagnitude > 0.01f ? iceGrip : iceGlide;
            planar = Vector3.Lerp(planar, wanted, 1f - Mathf.Exp(-grip * Time.deltaTime));
        }
        else planar = wanted;

        // Schwerkraft und Springen
        if (cc.isGrounded)
        {
            verticalVelocity = -2f;
            if ((!menuOpen && kb.spaceKey.wasPressedThisFrame) || autoJump) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 move = planar;
        move.y = verticalVelocity;
        cc.Move(move * Time.deltaTime);

        // Wer gegen etwas rutscht, verliert den Schwung in diese Richtung
        if (onIce && Time.deltaTime > 0f)
        {
            Vector3 v = cc.velocity;
            planar = new Vector3(v.x, 0f, v.z);
        }
    }

    // Merkt sich den Boden unter den Füßen
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.moveDirection.y < -0.3f && hit.normal.y > 0.6f) ground = hit.collider;
    }

    // Nach dem Versetzen (Startpunkt, Sturz ins Moor): nicht mit altem Schwung weiter
    public void StopFall()
    {
        verticalVelocity = -2f;
        planar = Vector3.zero;
        ground = null;
        onIce = false;
    }

    public static int LastLockFrame { get; private set; } = -1;

    public static void LockCursor(bool locked)
    {
        if (locked && Cursor.lockState != CursorLockMode.Locked) LastLockFrame = Time.frameCount;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
