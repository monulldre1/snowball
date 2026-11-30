using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Schnee bleibt an Bäumen hängen und kann mit F zurückgeholt werden.
//
// 1. SnowballDamage ruft Stick() auf: An der Aufprallstelle erscheint ein Schnee-Klumpen,
//    der genau so viel Schnee enthält, wie der Ball verloren hat.
// 2. F (Cooldown 5 s): Alle Klumpen im Umkreis fliegen wie Metall zu einem Magneten
//    zum Ball, werden immer schneller und geben beim Ankommen ihren Schnee zurück.
//
// Ressourcen:
//  - Klumpen haben KEINEN Collider und kein eigenes Skript; dieses eine Skript bewegt alle.
//  - Klumpen werden wiederverwendet (Object Pool) statt erzeugt/zerstört.
//  - Alle Klumpen teilen sich ein generiertes Mesh und das Schneeball-Material.
//  - Höchstens maxClumps gleichzeitig: weitere Treffer wachsen in den ältesten Klumpen hinein.
public class SnowMagnet : MonoBehaviour
{
    [SerializeField] SnowballDeformation deformation;
    [SerializeField] SnowballFlakes flakes;
    [SerializeField] Material clumpMaterial;

    [Header("Magnet")]
    public float cooldown = 5f;
    public float range = 40f;               // nur Klumpen in diesem Umkreis werden angezogen
    public float pullAcceleration = 25f;    // m/s² - wird immer schneller, wie beim Magneten

    [Header("Klumpen")]
    public int maxClumps = 24;

    class Clump
    {
        public Transform transform;
        public float amount;     // Radius-Schnee, den der Ball zurückbekommt
        public bool flying;
        public float speed;
    }

    readonly List<Clump> clumps = new List<Clump>();
    readonly Stack<Transform> pool = new Stack<Transform>();
    Mesh clumpMesh;
    float readyTime;

    public float CooldownLeft => Mathf.Max(0f, readyTime - Time.time);
    public int ClumpCount => clumps.Count;
    public int ClumpsInRange
    {
        get
        {
            int n = 0;
            foreach (var c in clumps)
                if (!c.flying && (c.transform.position - transform.position).sqrMagnitude < range * range) n++;
            return n;
        }
    }

    // Schnee an einer Stelle hängen lassen (Punkt auf dem Baum, Normale zeigt vom Baum weg)
    public void Stick(Vector3 point, Vector3 normal, float amount)
    {
        if (amount <= 0f) return;

        if (clumps.Count >= maxClumps)
        {
            // Zu viele: in den ältesten (nicht fliegenden) Klumpen packen
            foreach (var old in clumps)
                if (!old.flying) { old.amount += amount; old.transform.localScale = ClumpScale(old.amount); return; }
            return;
        }

        var t = GetFromPool();
        t.position = point + normal * 0.1f;
        t.rotation = Random.rotation;
        t.localScale = ClumpScale(amount);
        clumps.Add(new Clump { transform = t, amount = amount });
    }

    static Vector3 ClumpScale(float amount) => Vector3.one * Mathf.Clamp(0.35f + amount * 5f, 0.35f, 1.6f);

    void Update()
    {
        if (Time.timeScale == 0f) return;   // pausiert

        if (WasMagnetPressed() && CooldownLeft <= 0f && ClumpsInRange > 0)
        {
            foreach (var c in clumps)
                if ((c.transform.position - transform.position).sqrMagnitude < range * range)
                {
                    c.flying = true;
                    c.speed = 2f;
                }
            readyTime = Time.time + cooldown;
        }

        // Fliegende Klumpen zum Ball ziehen (rückwärts, damit Entfernen in der Schleife geht)
        float arrive = deformation != null ? deformation.Width + 0.2f : 0.7f;
        for (int i = clumps.Count - 1; i >= 0; i--)
        {
            var c = clumps[i];
            if (!c.flying) continue;

            c.speed += pullAcceleration * Time.deltaTime;
            Vector3 target = transform.position;
            c.transform.position = Vector3.MoveTowards(c.transform.position, target, c.speed * Time.deltaTime);
            c.transform.Rotate(0f, 360f * Time.deltaTime, 0f);

            if ((c.transform.position - target).sqrMagnitude < arrive * arrive)
            {
                if (deformation != null) deformation.AddSnow(c.amount);
                if (flakes != null) flakes.Burst(300f, 0.1f);
                ReturnToPool(c.transform);
                clumps.RemoveAt(i);
            }
        }
    }

    static bool WasMagnetPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F);
#endif
    }

    Transform GetFromPool()
    {
        if (pool.Count > 0)
        {
            var t = pool.Pop();
            t.gameObject.SetActive(true);
            return t;
        }

        if (clumpMesh == null)
        {
            // Klumpen = kleiner, unförmiger Stein aus demselben Generator, nur runder
            clumpMesh = RockMeshBuilder.Build(7, 5, 0.3f, 2f, 0.85f);
            clumpMesh.name = "Schneeklumpen";
        }
        var go = new GameObject("Schneeklumpen");
        go.AddComponent<MeshFilter>().sharedMesh = clumpMesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = clumpMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // klein, Schatten unnötig
        return go.transform;
    }

    void ReturnToPool(Transform t)
    {
        t.gameObject.SetActive(false);
        pool.Push(t);
    }

    void OnDestroy()
    {
        if (clumpMesh != null) Destroy(clumpMesh);
    }
}
