using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
 
// Macht einen glatten Hang unregelmäßig (sanfte Wellen + kleine Buckel).
// Benutzung: Script auf das Hang-Objekt ziehen, Werte einstellen,
// dann im Inspector auf die drei Punkte (⋮) des Scripts -> "Apply Snow Noise".
[RequireComponent(typeof(MeshFilter))]
public class SnowNoise : MonoBehaviour
{
    [Header("Große Wellen")]
    public float bigScale = 0.05f;    // kleiner = breitere Wellen
    public float bigHeight = 1.0f;    // Höhe in Metern
 
    [Header("Kleine Buckel")]
    public float smallScale = 0.4f;
    public float smallHeight = 0.15f;
 
    public int seed = 42;
 
    [ContextMenu("Apply Snow Noise")]
    void Apply()
    {
        var mf = GetComponent<MeshFilter>();
        Mesh source = mf.sharedMesh;
        Mesh mesh = Instantiate(source);
        mesh.name = source.name + "_Snow";
 
        Vector3[] verts = mesh.vertices;
        float o = seed * 13.37f;
 
        for (int i = 0; i < verts.Length; i++)
        {
            // Weltposition, damit das Muster nicht von der Skalierung abhängt
            Vector3 w = transform.TransformPoint(verts[i]);
 
            float big = Mathf.PerlinNoise(w.x * bigScale + o, w.z * bigScale + o) - 0.5f;
            float small = Mathf.PerlinNoise(w.x * smallScale + o * 2f, w.z * smallScale + o * 2f) - 0.5f;
 
            w.y += big * 2f * bigHeight + small * 2f * smallHeight;
            verts[i] = transform.InverseTransformPoint(w);
        }
 
        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();   // wichtig für die Normal Map
        mesh.RecalculateBounds();
 
        mf.sharedMesh = mesh;
        var col = GetComponent<MeshCollider>();
        if (col) col.sharedMesh = mesh;  // damit der Schneeball auf der neuen Form rollt
 
#if UNITY_EDITOR
        // Als Asset speichern, damit es nach dem Neustart erhalten bleibt
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/" + mesh.name + ".asset");
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();
        Debug.Log("Snow-Mesh gespeichert: " + path);
#endif
    }
}
 
