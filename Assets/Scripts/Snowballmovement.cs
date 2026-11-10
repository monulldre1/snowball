using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Auf den Ball legen. Braucht: Rigidbody + SphereCollider (KEIN CharacterController).
// W/S = schneller/bremsen, A/D = lenken. Richtung ist relativ zur Kamera.
[RequireComponent(typeof(Rigidbody))]
public class SnowballMovement : MonoBehaviour
{
    [SerializeField] private float moveForce = 20f;   // wie stark der Spieler schiebt
    [SerializeField] private float maxSpeed = 30f;

    private Rigidbody rb;
    private Transform cam;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        cam = Camera.main.transform;
    }

    void FixedUpdate()   // Physik immer in FixedUpdate
    {
        Vector2 input = ReadInput();

        // Kamera-Richtungen flach auf den Boden legen
        Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3 right   = Vector3.ProjectOnPlane(cam.right,   Vector3.up).normalized;
        Vector3 dir = forward * input.y + right * input.x;

        // Schieben; Schwerkraft und Rollen macht der Rigidbody selbst
        rb.AddForce(dir * moveForce, ForceMode.Acceleration);

        // Tempolimit
        if (rb.linearVelocity.magnitude > maxSpeed)
            rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
    }

    private Vector2 ReadInput()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return Vector2.zero;
        float x = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
        float y = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
        return new Vector2(x, y);
#else
        return new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
#endif
    }
}
