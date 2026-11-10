using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class SnowballGrowth : MonoBehaviour
{
    [Header("Aufbau")]
    [SerializeField] Transform visual;              // Kind-Objekt mit dem Kugel-Mesh
    [SerializeField] string snowTag = "Snow";

    [Header("Wachstum")]
    [SerializeField] float startRadius = 0.5f;
    [SerializeField] float growthPerMeter = 0.01f;  // Radius-Zuwachs pro gerolltem Meter
    [SerializeField] float maxRadius = 3f;

    [Header("Drehen mit Q / E")]
    [SerializeField] float turnSpeed = 90f;         // Grad pro Sekunde

    [Header("Unrund-Strafe")]
    [SerializeField] float unroundDrag = 3f;

    Rigidbody rb;
    SphereCollider col;
    Vector3 radii;                 // Halbachsen im lokalen Raum des Balls
    Vector3 groundNormal = Vector3.up;
    bool onSnow;
    float turnInput;

    // 1 = perfekt rund, kleiner = eiförmig
    public float Roundness =>
        Mathf.Min(radii.x, Mathf.Min(radii.y, radii.z)) /
        Mathf.Max(radii.x, Mathf.Max(radii.y, radii.z));

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<SphereCollider>();
        radii = Vector3.one * startRadius;
        ApplyShape();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        turnInput = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);

        if (turnInput != 0f) 
            Debug.Log("Drehen: " + turnInput);
    }

    void OnCollisionStay(Collision c)
    {
        if (!c.collider.CompareTag(snowTag)) return;
        onSnow = true;
        groundNormal = c.GetContact(0).normal;
    }

    void FixedUpdate()
    {
        // Ball um die Hochachse drehen
        if (turnInput != 0f)
        {
            Quaternion turn = Quaternion.AngleAxis(turnInput * turnSpeed * Time.fixedDeltaTime, Vector3.up);
            rb.MoveRotation(turn * rb.rotation);
        }

        if (onSnow)
        {
            Vector3 v = Vector3.ProjectOnPlane(rb.linearVelocity, groundNormal);
            float dist = v.magnitude * Time.fixedDeltaTime;

            if (dist > 0.0001f)
            {
                // Achse, um die der Ball gerade rollt, im lokalen Raum
                Vector3 rollAxisWorld = Vector3.Cross(groundNormal, v).normalized;
                Vector3 a = Quaternion.Inverse(rb.rotation) * rollAxisWorld;

                // Diese Achse wächst
                Vector3 add = new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z))
                              * dist * growthPerMeter;
                radii = Vector3.Min(radii + add, Vector3.one * maxRadius);
                ApplyShape();
            }

            // Je unrunder, desto stärker gebremst
            rb.AddForce(-v * (1f - Roundness) * unroundDrag, ForceMode.Acceleration);
        }
        onSnow = false;
    }

    void ApplyShape()
    {
        visual.localScale = radii * 2f;                        // Unity-Kugel hat Radius 0.5
        col.radius = (radii.x + radii.y + radii.z) / 3f;       // Physik bleibt eine Kugel
        float s = startRadius * startRadius * startRadius;
        rb.mass = radii.x * radii.y * radii.z / s;             // schwerer, je größer
    }
}
