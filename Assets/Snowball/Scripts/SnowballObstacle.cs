using UnityEngine;

// Markiert ein Test-Hindernis auf dem Hang (Stein, Baumstumpf, Pfahl ...).
// Enthält nur Daten. Die Logik steckt in SnowballDamage, damit Hindernisse nichts pro Frame tun.
public class SnowballObstacle : MonoBehaviour
{
    [Tooltip("Schaden pro m/s Aufprallgeschwindigkeit (Radius-Verlust in Metern)")]
    public float damagePerSpeed = 0.008f;
}
