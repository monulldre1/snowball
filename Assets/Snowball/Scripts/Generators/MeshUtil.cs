using System.Collections.Generic;
using UnityEngine;

// Kleine Helfer für die Low-Poly-Generatoren.
public static class MeshUtil
{
    // Flat Shading: jedes Dreieck bekommt eigene Vertices, damit jede Fläche eine eigene Normale hat.
    // Optional mehrere Submeshes (z. B. Stamm und Nadeln mit verschiedenen Materialien).
    public static Mesh FlatShaded(List<Vector3> points, params List<int>[] submeshTriangles)
    {
        var verts = new List<Vector3>();
        var mesh = new Mesh();
        var subs = new List<int[]>();
        foreach (var tris in submeshTriangles)
        {
            var idx = new int[tris.Count];
            for (int i = 0; i < tris.Count; i++)
            {
                idx[i] = verts.Count;
                verts.Add(points[tris[i]]);
            }
            subs.Add(idx);
        }
        mesh.SetVertices(verts);
        mesh.subMeshCount = subs.Count;
        for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
