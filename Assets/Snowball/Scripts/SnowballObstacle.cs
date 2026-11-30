using UnityEngine;

// Markiert ein Hindernis auf dem Hang (Baum, Stein ...).
// Enthält nur Daten. Die Logik steckt in SnowballDamage, damit Hindernisse nichts pro Frame tun.
public class SnowballObstacle : MonoBehaviour
{
    [Tooltip("Schaden pro m/s Aufprallgeschwindigkeit (Radius-Verlust in Metern)")]
    public float damagePerSpeed = 0.008f;

    [Tooltip("Bleibt der abgeschlagene Schnee hier hängen? (Bäume ja, Steine nein)\n" +
             "Hängender Schnee kann mit dem Magneten (F) zurückgeholt werden.")]
    public bool snowSticks = false;
}
