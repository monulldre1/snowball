using System.Collections.Generic;
using UnityEngine;

// Erzeugt eine Low-Poly-Tanne per Code:
//   Submesh 0 = Stamm (Zylinder)      -> Material "Rinde"
//   Submesh 1 = Nadeln (gestapelte Kegel, zufällig verzogen) -> Material "Nadeln"
// Der Fußpunkt liegt bei y = 0, damit man den Baum direkt auf das Terrain stellen kann.
public static class TreeMeshBuilder
{
    public static Mesh Build(int seed, int segments = 7, int layers = 4, float trunkHeight = 1.2f, float trunkRadius = 0.18f)
    {
        var rnd = new System.Random(seed);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        var points = new List<Vector3>();
        var trunk = new List<int>();
        var needles = new List<int>();

        // ---- Stamm: zwei Ringe (unten, oben), dazwischen Vierecke
        int bottom = points.Count;
        for (int i = 0; i < segments; i++) points.Add(Ring(i, segments, trunkRadius, 0f));
        int top = points.Count;
        for (int i = 0; i < segments; i++) points.Add(Ring(i, segments, trunkRadius * 0.8f, trunkHeight + 0.5f));
        for (int i = 0; i < segments; i++)
        {
            int j = (i + 1) % segments;
            trunk.Add(top + i); trunk.Add(top + j); trunk.Add(bottom + i);
            trunk.Add(bottom + i); trunk.Add(top + j); trunk.Add(bottom + j);
        }

        // ---- Nadeln: Kegel übereinander, nach oben kleiner
        float y = trunkHeight;
        float baseRadius = R(1.3f, 1.7f);
        for (int l = 0; l < layers; l++)
        {
            float k = 1f - (float)l / layers;               // 1 unten .. klein oben
            float radius = baseRadius * (0.45f + 0.55f * k);
            float height = R(1.3f, 1.7f) * (0.6f + 0.4f * k);
            float twist = R(0f, 1f);                         // Ringe gegeneinander verdreht

            int ring = points.Count;
            for (int i = 0; i < segments; i++)
            {
                // Jeder Punkt am Rand etwas zufällig: wirkt natürlicher
                Vector3 p = Ring(i + twist, segments, radius * R(0.85f, 1.15f), y + R(-0.15f, 0.1f));
                points.Add(p);
            }
            int apex = points.Count;
            points.Add(new Vector3(R(-0.05f, 0.05f), y + height, R(-0.05f, 0.05f)));
            int center = points.Count;
            points.Add(new Vector3(0f, y + 0.1f, 0f));

            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                needles.Add(apex); needles.Add(ring + j); needles.Add(ring + i);     // Mantel
                needles.Add(ring + i); needles.Add(ring + j); needles.Add(center);   // Boden
            }
            y += height * 0.55f;   // nächste Schicht überlappt
        }

        Mesh mesh = MeshUtil.FlatShaded(points, trunk, needles);
        mesh.name = "Baum_" + seed;
        return mesh;
    }

    static Vector3 Ring(float i, int segments, float radius, float y)
    {
        float a = 2f * Mathf.PI * i / segments;
        return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
    }
}
