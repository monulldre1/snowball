using UnityEngine;

// Erzeugt per Code eine Kugel (UV-Sphere) und verformt sie mit Noise zu einem Schneeball.
// Benutzung: auf ein GameObject mit MeshFilter + MeshRenderer legen.
// Jede Änderung im Inspector (z. B. der Auflösungs-Slider) baut das Mesh sofort neu,
// auch ohne Play-Modus ([ExecuteAlways]).
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SnowballMeshGenerator : MonoBehaviour
{
    [Header("Kugel")]
    [Tooltip("Ringe von Pol zu Pol. Längengrade = 2 x Auflösung.")]
    [Range(4, 128)] public int resolution = 32;
    public float radius = 0.5f;   // 0.5 = gleich groß wie Unitys Standard-Kugel

    [Header("Noise (grobe Klumpen)")]
    [Range(0f, 0.3f)] public float noiseStrength = 0.06f;  // Anteil am Radius
    [Range(0.5f, 10f)] public float noiseScale = 2.5f;      // größer = kleinere Klumpen
    [Range(1, 5)] public int octaves = 3;                   // Schichten von grob nach fein
    public int seed = 7;

    [Header("Dellen (Schaden)")]
    [Tooltip("Maximale Anzahl gespeicherter Dellen. Die älteste fällt raus.")]
    public int maxDents = 12;
    [Range(0.1f, 1f)] public float dentSize = 0.45f;   // Größe der Delle (0..1 = Anteil der Halbkugel)

    Mesh mesh;
    // Jede Delle: xyz = Richtung im lokalen Mesh-Raum, w = Tiefe (Anteil am Radius)
    readonly System.Collections.Generic.List<Vector4> dents = new System.Collections.Generic.List<Vector4>();

    // Delle hinzufügen und Mesh EINMAL neu bauen (nur bei einem Treffer, nicht pro Frame).
    public void AddDent(Vector3 localDirection, float depth)
    {
        if (dents.Count >= maxDents) dents.RemoveAt(0);
        Vector3 d = localDirection.normalized;
        dents.Add(new Vector4(d.x, d.y, d.z, depth));
        Build();
    }

    public void ClearDents()
    {
        dents.Clear();
        Build();
    }

    // Wie stark wird diese Richtung eingedrückt? 0 = gar nicht.
    float DentAmount(Vector3 dir)
    {
        float sum = 0f;
        float edge = 1f - dentSize;   // cos-Grenze: außerhalb davon keine Wirkung
        foreach (var dent in dents)
        {
            float c = Vector3.Dot(dir, new Vector3(dent.x, dent.y, dent.z));
            if (c <= edge) continue;
            float t = (c - edge) / (1f - edge);          // 0 am Rand, 1 in der Mitte
            sum += dent.w * t * t * (3f - 2f * t);       // weicher Übergang (Smoothstep)
        }
        return Mathf.Min(sum, 0.6f);                     // nie komplett durchdrücken
    }

    void OnEnable() => Build();
    // Wird bei jeder Inspector-Änderung aufgerufen. Unity erlaubt in OnValidate nicht alles,
    // deshalb bauen wir das Mesh einen Editor-Frame später neu.
    void OnValidate()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Build(); };
#endif
    }

    public void Build()
    {
        if (mesh == null)
        {
            mesh = new Mesh { name = "Snowball (generiert)" };
            mesh.hideFlags = HideFlags.DontSave;     // nicht in die Szene speichern, wird ja neu erzeugt
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }

        int rings = resolution;          // Breitengrade
        int segments = resolution * 2;   // Längengrade
        int vertCount = (rings + 1) * (segments + 1);

        var vertices = new Vector3[vertCount];
        var uvs = new Vector2[vertCount];
        var triangles = new int[rings * segments * 6];

        // 1) Punkte auf der Kugel erzeugen und entlang ihrer Richtung verschieben
        int v = 0;
        for (int r = 0; r <= rings; r++)
        {
            float lat = Mathf.PI * r / rings;                // 0 (Nordpol) .. PI (Südpol)
            for (int s = 0; s <= segments; s++)
            {
                float lon = 2f * Mathf.PI * s / segments;    // 0 .. 2 PI
                Vector3 dir = new Vector3(
                    Mathf.Sin(lat) * Mathf.Cos(lon),
                    Mathf.Cos(lat),
                    Mathf.Sin(lat) * Mathf.Sin(lon));

                float n = FractalNoise(dir * noiseScale);           // ca. -1 .. 1
                float dent = dents.Count > 0 ? DentAmount(dir) : 0f;
                vertices[v] = dir * radius * (1f + n * noiseStrength - dent);
                uvs[v] = new Vector2((float)s / segments, 1f - (float)r / rings);
                v++;
            }
        }

        // 2) Je zwei Dreiecke pro Viereck im Gitter
        int t = 0;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int a = r * (segments + 1) + s;
                int b = a + segments + 1;
                triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = a + 1; triangles[t++] = b + 1;
            }
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        FixSeamNormals(rings, segments);
        mesh.RecalculateTangents();   // für die Normal Map (Bump) im Shader
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    // An der Naht (u = 0 und u = 1) und an den Polen liegen mehrere Vertices auf derselben Stelle.
    // RecalculateNormals kennt das nicht, deshalb mitteln wir ihre Normalen, sonst sieht man eine Kante.
    void FixSeamNormals(int rings, int segments)
    {
        Vector3[] normals = mesh.normals;
        int row = segments + 1;
        for (int r = 0; r <= rings; r++)
        {
            int first = r * row, last = first + segments;
            Vector3 avg = (normals[first] + normals[last]).normalized;
            normals[first] = normals[last] = avg;
        }
        foreach (int r in new[] { 0, rings })
        {
            Vector3 sum = Vector3.zero;
            for (int s = 0; s <= segments; s++) sum += normals[r * row + s];
            for (int s = 0; s <= segments; s++) normals[r * row + s] = sum.normalized;
        }
        mesh.normals = normals;
    }

    // Mehrere Noise-Schichten übereinander (fBm): jede doppelt so fein und halb so stark.
    float FractalNoise(Vector3 p)
    {
        float sum = 0f, amp = 1f, total = 0f;
        Vector3 offset = new Vector3(seed * 1.7f, seed * 3.1f, seed * 5.3f);
        for (int i = 0; i < octaves; i++)
        {
            sum += Perlin3D(p + offset) * amp;
            total += amp;
            p *= 2f;
            amp *= 0.5f;
        }
        return sum / total;
    }

    // Unity hat nur 2D-Perlin-Noise. Ein einfacher Trick für 3D:
    // den Mittelwert aus allen sechs Achsen-Kombinationen nehmen.
    // Der Mittelwert schwankt nur wenig um 0.5, deshalb verstärken wir ihn auf ca. -1 .. 1.
    // public, damit auch die Stein- und Baum-Generatoren dasselbe Noise benutzen.
    public static float Perlin3D(Vector3 p)
    {
        float xy = Mathf.PerlinNoise(p.x, p.y);
        float yz = Mathf.PerlinNoise(p.y, p.z);
        float xz = Mathf.PerlinNoise(p.x, p.z);
        float yx = Mathf.PerlinNoise(p.y, p.x);
        float zy = Mathf.PerlinNoise(p.z, p.y);
        float zx = Mathf.PerlinNoise(p.z, p.x);
        float avg = (xy + yz + xz + yx + zy + zx) / 6f;
        return Mathf.Clamp((avg - 0.5f) * 5f, -1f, 1f);
    }

    void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
    }
}
