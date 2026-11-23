using UnityEngine;
using UnityEngine.VFX;

// Verbindet die Bewegung des Schneeballs mit dem VFX Graph "SnowballFlakes".
// Je schneller der Ball rollt, desto mehr Flocken lösen sich und fallen herunter.
// Das VisualEffect-Objekt ist ein Kind des Ball-Meshes: die Flocken entstehen dadurch
// immer auf der Oberfläche, bleiben danach aber in der Welt liegen (VFX läuft im World Space).
public class SnowballFlakes : MonoBehaviour
{
    [SerializeField] Rigidbody ball;
    [SerializeField] VisualEffect flakes;

    [Header("Flocken pro Sekunde")]
    [SerializeField] float idleRate = 5f;         // auch im Stillstand rieselt etwas
    [SerializeField] float ratePerSpeed = 60f;    // zusätzlich pro m/s Geschwindigkeit
    [SerializeField] float maxRate = 2000f;

    static readonly int FlakeRateId = Shader.PropertyToID("FlakeRate");

    float burstRate, burstUntil;

    // Kurzer Flocken-Stoß, z. B. bei einem Aufprall. Kein extra VFX nötig:
    // wir erhöhen nur kurz die Spawn-Rate des vorhandenen Systems.
    public void Burst(float rate, float duration)
    {
        burstRate = rate;
        burstUntil = Time.time + duration;
    }

    void Reset()
    {
        ball = GetComponentInParent<Rigidbody>();
        flakes = GetComponentInChildren<VisualEffect>();
    }

    void Update()
    {
        if (ball == null || flakes == null) return;
        float speed = ball.linearVelocity.magnitude;
        float rate = Mathf.Min(idleRate + speed * ratePerSpeed, maxRate);
        if (Time.time < burstUntil) rate += burstRate;
        flakes.SetFloat(FlakeRateId, rate);
    }
}
