using UnityEngine;

// Erzeugt die Höhen eines Unity-Terrains: ein langes Gefälle + Hügel aus Perlin-Noise
// + erhöhte Ränder, damit der Ball nicht seitlich herunterfällt.
// Benutzung: Script liegt auf dem Terrain. Werte ändern, dann im Inspector über die
// drei Punkte (⋮) des Scripts -> "Terrain generieren".
//
// Das Terrain ist ressourcenschonender als ein großes Mesh: Unity rechnet automatisch
// Detailstufen (LOD) je nach Entfernung und zeichnet es mit GPU Instancing.
[RequireComponent(typeof(Terrain))]
public class SnowTerrainGenerator : MonoBehaviour
{
    [Header("Größe (Meter)")]
    public float width = 120f;     // X
    public float length = 450f;    // Z, der Ball rollt Richtung +Z bergab

    [Header("Gefälle")]
    public float slopeDrop = 80f;                  // Höhenunterschied oben -> unten
    [Range(0.5f, 1f)] public float slopeEnd = 0.85f;   // danach flacher Auslauf

    [Header("Hügel")]
    public float hillHeight = 6f;
    public float hillScale = 0.02f;   // kleiner = breitere Hügel (1 / Wellenlänge in Metern)
    public float bumpHeight = 1.2f;   // kleine Buckel obendrauf
    public float bumpScale = 0.09f;
    public int seed = 3;

    [Header("Ränder")]
    public float edgeHeight = 12f;
    [Range(0.5f, 0.95f)] public float edgeStart = 0.8f;   // ab hier (0 = Mitte, 1 = Rand) steigt der Rand an

    [Header("Auflösung")]
    [Tooltip("Heightmap-Punkte pro Seite (2^n + 1). Mehr = genauer, aber teurer.")]
    public int resolution = 513;

    // Höhe in Metern an einer Stelle (xN, zN jeweils 0..1 über das Terrain)
    public float HeightAt(float xN, float zN)
    {
        float t = Mathf.Clamp01(zN / slopeEnd);
        float slope = slopeDrop * (1f - t);

        float x = xN * width, z = zN * length, o = seed * 31.7f;
        float hills = (Mathf.PerlinNoise(x * hillScale + o, z * hillScale + o) - 0.5f) * 2f * hillHeight;
        float bumps = (Mathf.PerlinNoise(x * bumpScale - o, z * bumpScale - o) - 0.5f) * 2f * bumpHeight;

        float side = Mathf.Abs(xN - 0.5f) * 2f;   // 0 Mitte, 1 Rand
        float edge = edgeHeight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edgeStart, 1f, side));

        return slope + hills + bumps + edge;
    }

    public float MaxHeight => slopeDrop + hillHeight + bumpHeight + edgeHeight + 1f;

    [ContextMenu("Terrain generieren")]
    public void Generate()
    {
        var terrain = GetComponent<Terrain>();
        var data = terrain.terrainData;

        data.heightmapResolution = resolution;
        data.size = new Vector3(width, MaxHeight, length);

        int res = data.heightmapResolution;
        float baseOffset = hillHeight + bumpHeight;   // damit nichts unter 0 rutscht
        var heights = new float[res, res];            // Achtung: [z, x]
        for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float h = HeightAt((float)xi / (res - 1), (float)zi / (res - 1)) + baseOffset;
                heights[zi, xi] = Mathf.Clamp01(h / (MaxHeight + baseOffset));
            }
        data.size = new Vector3(width, MaxHeight + baseOffset, length);
        data.SetHeights(0, 0, heights);

        // Terrain mittig um den Ursprung legen
        transform.position = new Vector3(-width * 0.5f, -baseOffset, -length * 0.5f);
        GetComponent<TerrainCollider>().terrainData = data;
    }
}
