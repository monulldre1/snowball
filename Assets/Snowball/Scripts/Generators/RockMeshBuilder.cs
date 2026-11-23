using System.Collections.Generic;
using UnityEngine;

// Erzeugt einen Stein per Code: dasselbe Prinzip wie der Schneeball, nur
//  - sehr niedrige Auflösung (wenige Flächen = Low-Poly, billig),
//  - viel stärkeres Noise,
//  - flach gedrückt (Steine sind breiter als hoch),
//  - "Flat Shading": jedes Dreieck hat eigene Vertices, dadurch harte Kanten.
public static class RockMeshBuilder
{
    public static Mesh Build(int seed, int resolution = 6, float noiseStrength = 0.35f, float noiseScale = 1.6f, float flatten = 0.6f)
    {
        var rnd = new System.Random(seed);
        Vector3 offset = new Vector3((float)rnd.NextDouble() * 100f, (float)rnd.NextDouble() * 100f, (float)rnd.NextDouble() * 100f);
        // Jeder Stein bekommt eine leicht andere Grundform
        Vector3 stretch = new Vector3(1f + (float)rnd.NextDouble() * 0.4f, flatten, 1f + (float)rnd.NextDouble() * 0.2f);

        int rings = resolution, segments = resolution * 2;
        var points = new List<Vector3>();
        for (int r = 0; r <= rings; r++)
        {
            float lat = Mathf.PI * r / rings;
            for (int s = 0; s <= segments; s++)
            {
                float lon = 2f * Mathf.PI * (s % segments) / segments;   // Naht teilt sich dieselbe Position
                Vector3 dir = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                float n = SnowballMeshGenerator.Perlin3D(dir * noiseScale + offset);
                Vector3 p = dir * 0.5f * (1f + n * noiseStrength);
                points.Add(Vector3.Scale(p, stretch));
            }
        }

        var tris = new List<int>();
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = r * (segments + 1) + s, b = a + segments + 1;
                if (r != 0) { tris.Add(a); tris.Add(a + 1); tris.Add(b); }                 // am Pol fallen Dreiecke weg
                if (r != rings - 1) { tris.Add(b); tris.Add(a + 1); tris.Add(b + 1); }
            }

        Mesh mesh = MeshUtil.FlatShaded(points, tris);
        mesh.name = "Stein_" + seed;
        return mesh;
    }
}
