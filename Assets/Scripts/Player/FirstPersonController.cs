using UnityEngine;
using UnityEngine.InputSystem;

// WASD laufen, Shift sprinten, Leertaste springen, Maus umschauen. Esc gibt die Maus frei, Klick fängt sie wieder.
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    public Transform cameraRoot;
    public float walkSpeed = 4.5f;
    public float sprintSpeed = 7f;
    public float jumpHeight = 1.0f;
    public float gravity = -20f;
    public float mouseSensitivity = 0.1f;

    // Werden von PlayerEffects (Trank-Strafen) gesetzt
    [HideInInspector] public float speedMultiplier = 1f;
    [HideInInspector] public float cameraRoll;
    [HideInInspector] public Vector2 inputDrift;
    [HideInInspector] public bool autoJump;

    CharacterController cc;
    float pitch;
    float verticalVelocity;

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

        if (kb.escapeKey.wasPressedThisFrame) LockCursor(false);
        else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);

        // Umschauen
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 d = mouse.delta.ReadValue() * mouseSensitivity;
            transform.Rotate(0f, d.x, 0f);
            pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
            if (cameraRoot != null) cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, cameraRoll);
        }

        // Laufen
        Vector2 input = Vector2.zero;
        if (kb.wKey.isPressed) input.y += 1f;
        if (kb.sKey.isPressed) input.y -= 1f;
        if (kb.dKey.isPressed) input.x += 1f;
        if (kb.aKey.isPressed) input.x -= 1f;
        input = Vector2.ClampMagnitude(input + inputDrift, 1f);

        float speed = (kb.leftShiftKey.isPressed ? sprintSpeed : walkSpeed) * speedMultiplier;
        Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;

        // Schwerkraft und Springen
        if (cc.isGrounded)
        {
            verticalVelocity = -2f;
            if (kb.spaceKey.wasPressedThisFrame || autoJump) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        cc.Move(move * Time.deltaTime);
    }

    static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
