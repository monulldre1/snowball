using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.VFX;
 
// Datentyp, den das VFX Graph aus dem GraphicsBuffer liest (unveraendert).
[VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)]
public struct NodeData
{
    public Vector3 position;   // relativ zum Ballzentrum (Weltorientierung)
    public float extra;        // Delle (-) als Anteil des Radius
}
 
/// Schneeball: Steuerung (Q/E drehen, A/D lenken), Wachstum pro gerolltem Meter
/// und Schwarm-Graph fuers VFX Graph.
/// Wachstum wie bei einem echten Schneeball: Schnee lagert sich auf dem Band an,
/// das beim Rollen den Boden beruehrt. Der Ball waechst also im Durchmesser in
/// Rollrichtung; die Seiten an der Rollachse bleiben zurueck, bis man ihn dreht.
[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public class SnowballSwarm : MonoBehaviour
{
    [Header("Aufbau")]
    public VisualEffect vfx;                 // Visual-Effect-Objekt (NICHT Kind des Balls)
    [SerializeField] Transform visual;       // optionales Kind mit Kugel-Mesh (wird gleichmaessig skaliert)
    [SerializeField] string snowTag = "Snow";
 
    [Header("Wachstum")]
    [SerializeField] float startRadius = 0.5f;
    [SerializeField] float growthPerMeter = 0.01f;   // Radius-Zuwachs pro gerolltem Meter
    [SerializeField] float maxRadius = 3f;
    [Tooltip("0 = waechst nur auf dem Rollband (wie ein echter Schneeball), 1 = waechst nur gleichmaessig rund")]
    [Range(0f, 1f)] [SerializeField] float uniformGrowth = 0.2f;
    [Tooltip("Wie stark der Ball hoechstens von der Kugelform abweichen darf (0 = immer perfekt rund, 0.15 = leicht eifoermig)")]
    [Range(0f, 0.5f)] [SerializeField] float maxDeform = 0.15f;
 
    [Header("Steuerung")]
    [SerializeField] float turnSpeed = 90f;          // Q / E: Grad pro Sekunde um die Hochachse
    [SerializeField] float steerAccel = 6f;          // A / D: seitliches Lenken (0 = aus)
    [SerializeField] float moveAccel = 8f;           // W / S: anschieben / bremsen in Blickrichtung der Kamera (0 = aus)
 
    [Header("Unrund-Strafe")]
    [SerializeField] float unroundDrag = 3f;
 
    [Header("Schwarm")]
    [Min(32)] public int nodeCount = 400;
    [Range(3, 8)] public int neighborCount = 5;
    public float kShape = 40f;               // Zug zum Zielpunkt auf der Huelle
    public float kSpring = 15f;              // Nachbarfedern
    public float damping = 3f;
    [Range(0f, 1f)] public float follow = 0.9f;  // kleiner = Flocken ziehen staerker nach
    public float wobble = 0.06f;
    public float wobbleSpeed = 0.8f;
 
    [Header("Dellen")]
    public LayerMask obstacleMask = 0;       // Layer, die Dellen machen
    public float diffusion = 1.5f;
    public float relax = 0.3f;               // wie schnell Dellen verheilen
 
    /// 1 = perfekt rund, kleiner = eifoermig oder verbeult (kleinster / groesster Radius)
    public float Roundness { get; private set; } = 1f;
    /// mittlerer Radius
    public float Radius { get; private set; }
 
    Rigidbody rb;
    SphereCollider col;
    Vector3 groundNormal = Vector3.up;
    bool onSnow;
    float turnInput, steerInput, moveInput;
    Transform cam;
 
    int nbCount;
    Vector3[] dir, shape, pos, vel;
    float[] nodeR;                           // Radius je Knoten (die eigentliche Form)
    float[] extra, extraTmp;
    int[] nb;
    NodeData[] upload;
    GraphicsBuffer buffer;
    Vector3 lastCenter;
 
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<SphereCollider>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        transform.localScale = Vector3.one;  // Ball selbst bleibt unskaliert
 
        // Falls am Ball noch ein Mesh Renderer haengt: auf ein Kind auslagern
        if (visual == null)
        {
            var mf = GetComponent<MeshFilter>();
            var mr = GetComponent<MeshRenderer>();
            if (mf != null && mr != null)
            {
                var go = new GameObject("Visual");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                mr.enabled = false;
                visual = go.transform;
            }
        }
 
        Radius = startRadius;
        ApplyShape();
    }
 
    void Start()
    {
        int n = nodeCount;
        nbCount = neighborCount;
        dir = new Vector3[n]; shape = new Vector3[n]; pos = new Vector3[n]; vel = new Vector3[n];
        nodeR = new float[n];
        extra = new float[n]; extraTmp = new float[n];
        nb = new int[n * nbCount];
        upload = new NodeData[n];
 
        // Knoten gleichmaessig auf der Kugel (Fibonacci-Sphere)
        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
        for (int i = 0; i < n; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / n;
            float r = Mathf.Sqrt(1f - y * y);
            float a = golden * i;
            dir[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            nodeR[i] = startRadius;
            pos[i] = transform.position + transform.rotation * dir[i] * startRadius;
        }
 
        // Kanten: k naechste Nachbarn
        var d = new float[n];
        var id = new int[n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                d[j] = (i == j) ? float.MaxValue : (dir[i] - dir[j]).sqrMagnitude;
                id[j] = j;
            }
            System.Array.Sort(d, id);
            for (int m = 0; m < nbCount; m++) nb[i * nbCount + m] = id[m];
        }
 
        buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n, sizeof(float) * 4);
        vfx.SetGraphicsBuffer("Nodes", buffer);
        vfx.SetUInt("NodeCount", (uint)n);
 
        lastCenter = transform.position;
    }
 
    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        turnInput  = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);
        steerInput = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
        moveInput  = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
    }
 
    void OnCollisionStay(Collision c)
    {
        if (!c.collider.CompareTag(snowTag)) return;
        onSnow = true;
        groundNormal = c.GetContact(0).normal;
    }
 
    void OnCollisionEnter(Collision c)
    {
        if ((obstacleMask.value & (1 << c.gameObject.layer)) != 0)
            Dent(c.GetContact(0).point, 35f, 0.15f);
    }
 
    void FixedUpdate()
    {
        // Q / E: Ball um die Hochachse drehen -> er wird in einer anderen Richtung breiter
        if (turnInput != 0f)
        {
            Quaternion turn = Quaternion.AngleAxis(turnInput * turnSpeed * Time.fixedDeltaTime, Vector3.up);
            rb.MoveRotation(turn * rb.rotation);
        }
 
        if (onSnow && nodeR != null)
        {
            Vector3 v = Vector3.ProjectOnPlane(rb.linearVelocity, groundNormal);
            float dist = v.magnitude * Time.fixedDeltaTime;
 
            if (dist > 0.0001f)
            {
                // Achse, um die der Ball gerade rollt, im lokalen Raum
                Vector3 rollAxisWorld = Vector3.Cross(groundNormal, v).normalized;
                Vector3 a = Quaternion.Inverse(rb.rotation) * rollAxisWorld;
 
                // Jeder Knoten waechst: ein Teil gleichmaessig, der Rest je nachdem,
                // wie nah er an der Rollachse liegt (-> Ball wird breiter).
                float g = dist * growthPerMeter;
                float sum = 0f;
                for (int i = 0; i < nodeR.Length; i++)
                {
                    float along = Vector3.Dot(dir[i], a);
                    // Schnee lagert sich auf dem Band an, das den Boden beruehrt (Umfang quer
                    // zur Rollachse) - die beiden Seiten an der Achse bekommen nichts ab.
                    float w = uniformGrowth + (1f - uniformGrowth) * 1.5f * (1f - along * along);
                    nodeR[i] = Mathf.Min(nodeR[i] + g * w, maxRadius);
                    sum += nodeR[i];
                }
                // Verformung begrenzen: kein Knoten darf weiter als maxDeform vom
                // mittleren Radius abweichen. So bleibt es immer ein Ball.
                float meanR = sum / nodeR.Length;
                float lo = meanR * (1f - maxDeform), hi = meanR * (1f + maxDeform);
                sum = 0f;
                for (int i = 0; i < nodeR.Length; i++)
                {
                    nodeR[i] = Mathf.Clamp(nodeR[i], lo, hi);
                    sum += nodeR[i];
                }
                Radius = sum / nodeR.Length;
                ApplyShape();
            }
 
            // W / S und A / D: relativ zur Kamera, funktioniert auch aus dem Stand
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            Vector3 fwd = Vector3.ProjectOnPlane(cam != null ? cam.forward : Vector3.forward, groundNormal).normalized;
            Vector3 right = Vector3.Cross(groundNormal, fwd);
            rb.AddForce(fwd * moveInput * moveAccel + right * steerInput * steerAccel, ForceMode.Acceleration);
 
            // Je unrunder, desto staerker gebremst
            rb.AddForce(-v * (1f - Roundness) * unroundDrag, ForceMode.Acceleration);
        }
        onSnow = false;
    }
 
    void ApplyShape()
    {
        if (visual != null) visual.localScale = Vector3.one * (Radius * 2f);  // Unity-Kugel hat Radius 0.5
        col.radius = Radius;                               // Physik bleibt eine Kugel
        float k = Radius / startRadius;
        rb.mass = k * k * k;                               // schwerer, je groesser
    }
 
    void LateUpdate()
    {
        if (buffer == null) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        if (dt <= 0f) return;
 
        int n = nodeCount, K = nbCount;
        Vector3 center = transform.position;
        Quaternion rot = transform.rotation;
 
        // Dellen glaetten und verheilen lassen; Rundheit messen
        float rMin = float.MaxValue, rMax = 0f;
        for (int i = 0; i < n; i++)
        {
            float avg = 0f;
            for (int m = 0; m < K; m++) avg += extra[nb[i * K + m]];
            avg /= K;
            float e = extra[i] + (avg - extra[i]) * Mathf.Min(1f, diffusion * dt) - extra[i] * relax * dt;
            extraTmp[i] = e;
 
            float r = nodeR[i] * (1f + e);
            if (r < rMin) rMin = r;
            if (r > rMax) rMax = r;
            shape[i] = dir[i] * nodeR[i];
        }
        (extra, extraTmp) = (extraTmp, extra);
        Roundness = rMax > 0f ? Mathf.Clamp01(rMin / rMax) : 1f;
 
        // Schwarm-Simulation
        Vector3 delta = center - lastCenter;
        float t = Time.time * wobbleSpeed;
        float damp = Mathf.Exp(-damping * dt);
 
        for (int i = 0; i < n; i++)
        {
            pos[i] += delta * follow;
 
            float noise = Mathf.PerlinNoise(i * 0.37f, t) - 0.5f;
            Vector3 target = center + rot * (shape[i] * (1f + extra[i] + noise * 2f * wobble));
 
            Vector3 f = (target - pos[i]) * kShape;
            for (int m = 0; m < K; m++)
            {
                int j = nb[i * K + m];
                Vector3 dv = pos[j] - pos[i];
                float len = dv.magnitude;
                if (len > 1e-5f)
                    f += dv / len * (len - (shape[j] - shape[i]).magnitude) * kSpring;
            }
            vel[i] = (vel[i] + f * dt) * damp;
        }
        for (int i = 0; i < n; i++) pos[i] += vel[i] * dt;
        lastCenter = center;
 
        // Upload ans VFX Graph
        for (int i = 0; i < n; i++)
        {
            upload[i].position = pos[i] - center;
            upload[i].extra = extra[i];
        }
        buffer.SetData(upload);
 
        vfx.transform.SetPositionAndRotation(center, Quaternion.identity);
        vfx.SetFloat("Radius", Radius);
    }
 
    /// Delle an einer Weltposition (z. B. Aufprall auf einen Stein)
    public void Dent(Vector3 worldPoint, float angleDeg, float amount)
    {
        if (dir == null) return;
        Vector3 localDir = Quaternion.Inverse(transform.rotation) * (worldPoint - transform.position).normalized;
        float cos = Mathf.Cos(angleDeg * Mathf.Deg2Rad);
        for (int i = 0; i < nodeCount; i++)
            if (Vector3.Dot(dir[i], localDir) > cos) extra[i] -= amount;
    }
 
    void OnDestroy()
    {
        buffer?.Release();
    }
}
 
