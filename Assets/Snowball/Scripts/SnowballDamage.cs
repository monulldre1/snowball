using UnityEngine;

// Schaden durch Hindernisse.
// Trifft der Ball ein Objekt mit SnowballObstacle, dann
//   1. verliert er Schnee (wird kleiner, über SnowballDeformation),
//   2. bekommt das Mesh an der Aufprallstelle eine Delle,
//   3. stößt der VFX kurz viele Flocken aus.
// Ressourcen: Läuft nur in OnCollisionEnter (also nur beim Aufprall), nichts pro Frame.
[RequireComponent(typeof(SnowballDeformation))]
public class SnowballDamage : MonoBehaviour
{
    [SerializeField] SnowballMeshGenerator generator;
    [SerializeField] SnowballFlakes flakes;
    [SerializeField] SnowMagnet magnet;

    [Tooltip("Unter dieser Aufprallgeschwindigkeit (m/s) passiert nichts")]
    public float minImpactSpeed = 2f;
    [Tooltip("Delle pro m/s Aufprall (Anteil am Radius)")]
    public float dentPerSpeed = 0.02f;
    [Tooltip("Pause zwischen zwei Treffern, damit ein Hindernis nicht mehrfach zählt")]
    public float hitCooldown = 0.3f;

    SnowballDeformation deformation;
    float nextHitTime;

    void Awake() => deformation = GetComponent<SnowballDeformation>();

    void OnCollisionEnter(Collision c)
    {
        if (Time.time < nextHitTime) return;
        if (!c.collider.TryGetComponent(out SnowballObstacle obstacle)) return;

        float impact = c.relativeVelocity.magnitude;
        if (impact < minImpactSpeed) return;
        nextHitTime = Time.time + hitCooldown;

        // 1) Schnee verlieren
        float lost = impact * obstacle.damagePerSpeed;
        ContactPoint contact = c.GetContact(0);

        // Bei Bäumen bleibt der Schnee hängen und kann mit dem Magneten (F) zurückgeholt werden
        if (obstacle.snowSticks && magnet != null)
            magnet.Stick(contact.point, contact.normal, lost);

        if (deformation.LoseSnow(lost)) return;   // zerfallen -> Neustart

        // 2) Delle: Aufprallpunkt in den lokalen Raum des Meshes umrechnen
        if (generator != null)
        {
            Vector3 hit = contact.point;
            Vector3 local = generator.transform.InverseTransformPoint(hit);
            generator.AddDent(local, Mathf.Min(impact * dentPerSpeed, 0.3f));
        }

        // 3) Flocken-Stoß
        if (flakes != null) flakes.Burst(impact * 150f, 0.25f);
    }
}
