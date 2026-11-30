using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Formveränderung des Schneeballs beim Rollen.
//
// Idee: Der Ball sammelt beim Rollen auf Schnee Schnee auf. Der größte Teil davon geht
// in die HÖHE, der Ball wird eiförmig. Je unrunder er ist, desto stärker bremst er.
// Mit gedrückter LEERTASTE wird der Ball "rund geklopft": die Höhe wandert in die Breite,
// das Volumen bleibt gleich. Das kostet etwas Tempo.
//
// Ressourcen: Das Mesh wird dafür NICHT neu gebaut. Es wird nur ein Transform skaliert.
//
// Hierarchie (vom Setup-Menü angelegt):
//   Schneeball   (Rigidbody, SphereCollider, dieses Skript)  <- dreht sich beim Rollen
//     Form       (dreht sich NICHT mit, wird in Welt-Achsen skaliert: Breite, Höhe, Breite)
//       Visual   (übernimmt die Drehung des Balls, trägt Mesh + VFX)
[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class SnowballDeformation : MonoBehaviour
{
    [SerializeField] Transform form;     // nicht mitdrehendes Zwischenobjekt
    [SerializeField] Transform visual;   // Mesh, dreht mit dem Ball
    [SerializeField] SnowballMeshGenerator generator;   // für das Zurücksetzen der Dellen
    [SerializeField] string snowTag = "Snow";

    [Header("Größe (Radien in Metern)")]
    public float startRadius = 0.5f;
    public float minRadius = 0.2f;        // kleiner = Ball zerfällt, Neustart
    public float maxRadius = 3f;

    [Header("Wachstum beim Rollen")]
    [Tooltip("Radius-Zuwachs pro gerolltem Meter")]
    public float growthPerMeter = 0.006f;
    [Tooltip("Anteil des Zuwachses, der in die Höhe geht (0 = nur Breite, 1 = nur Höhe)")]
    [Range(0f, 1f)] public float heightShare = 0.8f;

    [Header("Rund formen (Leertaste)")]
    public float roundingSpeed = 0.6f;    // wie schnell die Höhe angeglichen wird
    public float roundingBrake = 3f;      // Bremsen während des Formens

    [Header("Unrund-Strafe")]
    public float unroundDrag = 4f;

    public float Width { get; private set; }    // Radius horizontal
    public float Height { get; private set; }   // Radius vertikal
    public float Roundness => Mathf.Min(Width, Height) / Mathf.Max(Width, Height);  // 1 = rund

    Rigidbody rb;
    SphereCollider col;
    Vector3 startPos;
    bool onSnow, rounding;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<SphereCollider>();
        startPos = transform.position;
        ResetBall();
    }

    public void ResetBall()
    {
        Width = Height = startRadius;
        rb.position = startPos;
        rb.linearVelocity = rb.angularVelocity = Vector3.zero;
        if (generator != null) generator.ClearDents();
        ApplyShape();
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        rounding = k != null && k.spaceKey.isPressed;
#else
        rounding = Input.GetKey(KeyCode.Space);
#endif
    }

    void OnCollisionStay(Collision c)
    {
        if (c.collider.CompareTag(snowTag)) onSnow = true;
    }

    void FixedUpdate()
    {
        float dist = rb.linearVelocity.magnitude * Time.fixedDeltaTime;

        // 1) Wachsen, solange der Ball auf Schnee rollt
        if (onSnow && dist > 0.0001f)
        {
            float g = dist * growthPerMeter;
            Height = Mathf.Min(Height + g * heightShare, maxRadius);
            Width  = Mathf.Min(Width  + g * (1f - heightShare), maxRadius);
        }

        // 2) Rund formen: Höhe -> Breite bei gleichem Volumen (V ~ Breite² * Höhe)
        if (rounding && Height > Width)
        {
            float volume = Width * Width * Height;
            Height = Mathf.MoveTowards(Height, Width, roundingSpeed * Time.fixedDeltaTime);
            Width = Mathf.Sqrt(volume / Height);
            rb.AddForce(-rb.linearVelocity * roundingBrake, ForceMode.Acceleration);
        }

        // 3) Je unrunder, desto stärker gebremst
        if (onSnow)
            rb.AddForce(-rb.linearVelocity * (1f - Roundness) * unroundDrag, ForceMode.Acceleration);

        ApplyShape();
        onSnow = false;
    }

    // Wird vom Schadens-Skript aufgerufen: Ball verliert Schnee in alle Richtungen.
    // Gibt true zurück, wenn der Ball dabei zerfallen ist (dann Neustart).
    public bool LoseSnow(float amount)
    {
        Width -= amount;
        Height -= amount;
        if (Mathf.Min(Width, Height) < minRadius)
        {
            Debug.Log("Schneeball zerfallen! Neustart.");
            ResetBall();
            return true;
        }
        ApplyShape();
        return false;
    }

    void ApplyShape()
    {
        col.radius = Width;                                     // Physik bleibt eine Kugel (billig)
        rb.mass = Width * Width * Height / (startRadius * startRadius * startRadius);
    }

    // Grafik nach der Physik ausrichten. Nur zwei Transforms pro Frame, kein Mesh-Umbau.
    void LateUpdate()
    {
        if (form == null || visual == null) return;
        form.rotation = Quaternion.identity;                          // nicht mitdrehen
        form.position = transform.position + Vector3.up * (Height - Width);  // Unterseite bleibt am Boden
        form.localScale = new Vector3(Width, Height, Width) * 2f;    // Mesh hat Radius 0.5
        visual.rotation = transform.rotation;                         // sichtbares Rollen
    }

    // Wird vom Magneten aufgerufen: zurückgeholter Schnee kommt gleichmäßig wieder auf den Ball.
    public void AddSnow(float amount)
    {
        Width = Mathf.Min(Width + amount, maxRadius);
        Height = Mathf.Min(Height + amount, maxRadius);
        ApplyShape();
    }
}
