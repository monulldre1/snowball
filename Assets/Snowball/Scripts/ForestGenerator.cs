using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Verteilt generierte Bäume und Steine als Hindernisse auf dem Terrain.
// Benutzung: Script liegt auf dem Objekt "Wald". Werte ändern, dann über die drei Punkte (⋮)
// des Scripts -> "Wald generieren".
//
// Ressourcenschonend:
//  - Es werden nur wenige VARIANTEN gebaut (z. B. 4 Bäume, 4 Steine). Alle Exemplare teilen sich
//    diese Meshes und dieselben Materialien (GPU Instancing an) -> wenige Draw Calls, wenig Speicher.
//  - Low-Poly (ein Baum ca. 100 Dreiecke, ein Stein ca. 120).
//  - Einfache Collider (Kapsel / Kugel) statt MeshCollider.
//  - Alles "static" -> wird beim Start statisch gebatcht. Kein Update()-Code auf den Hindernissen.
public class ForestGenerator : MonoBehaviour
{
    public Terrain terrain;

    [Header("Anzahl")]
    public int treeCount = 90;
    public int rockCount = 60;
    [Range(1, 8)] public int variants = 4;
    public int seed = 42;

    [Header("Größe pro Exemplar")]
    public Vector2 treeScale = new Vector2(0.8f, 1.6f);
    public Vector2 rockScale = new Vector2(0.8f, 2.5f);

    [Header("Freie Bereiche (Anteil 0..1 des Terrains)")]
    [Tooltip("Oben am Start keine Hindernisse")]
    public float startClear = 0.08f;
    [Tooltip("Nicht auf die erhöhten Ränder setzen")]
    public float edgeClear = 0.12f;

    [Header("Materialien")]
    public Material trunkMaterial;
    public Material needleMaterial;
    public Material rockMaterial;

    [Header("Schaden")]
    public float treeDamagePerSpeed = 0.012f;
    public float rockDamagePerSpeed = 0.008f;

    const string MeshFolder = "Assets/Snowball/Generated";

    [ContextMenu("Wald generieren")]
    public void Generate()
    {
        if (terrain == null) { Debug.LogError("ForestGenerator: kein Terrain gesetzt."); return; }

        // Alte Exemplare entfernen
        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyImmediate(transform.GetChild(i).gameObject);

        // 1) Wenige Varianten bauen, die sich alle Exemplare teilen
        var trees = new List<Mesh>();
        var rocks = new List<Mesh>();
        for (int v = 0; v < variants; v++)
        {
            trees.Add(SaveMesh(TreeMeshBuilder.Build(seed * 100 + v)));
            rocks.Add(SaveMesh(RockMeshBuilder.Build(seed * 100 + v)));
        }

        // 2) Verteilen
        var rnd = new System.Random(seed);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        for (int i = 0; i < treeCount; i++)
        {
            var go = Spawn("Baum", trees[rnd.Next(trees.Count)], new[] { trunkMaterial, needleMaterial }, R, rnd, treeScale, -0.3f);
            // Kapsel um den Stamm und den unteren Teil der Krone
            var cap = go.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 1.5f, 0f);
            cap.height = 3f;
            cap.radius = 0.35f;
            var obstacle = go.AddComponent<SnowballObstacle>();
            obstacle.damagePerSpeed = treeDamagePerSpeed;
            obstacle.snowSticks = true;   // an Bäumen bleibt Schnee hängen -> Magnet (F)
        }

        for (int i = 0; i < rockCount; i++)
        {
            // Steine stecken etwa zu 30 % im Schnee
            var go = Spawn("Stein", rocks[rnd.Next(rocks.Count)], new[] { rockMaterial }, R, rnd, rockScale, -0.3f);
            go.transform.rotation *= Quaternion.Euler(R(-15f, 15f), 0f, R(-15f, 15f));
            var sphere = go.AddComponent<SphereCollider>();   // passt sich automatisch an das Mesh an
            sphere.radius *= 0.8f;                            // etwas kleiner, Stein ist flach
            go.AddComponent<SnowballObstacle>().damagePerSpeed = rockDamagePerSpeed;
        }
    }

    GameObject Spawn(string name, Mesh mesh, Material[] mats, System.Func<float, float, float> R,
                     System.Random rnd, Vector2 scaleRange, float sink)
    {
        var td = terrain.terrainData;
        Vector3 origin = terrain.transform.position;

        // Zufällige Stelle innerhalb der freien Bereiche
        float xN = R(edgeClear, 1f - edgeClear);
        float zN = R(startClear, 0.95f);
        Vector3 pos = origin + new Vector3(xN * td.size.x, 0f, zN * td.size.z);
        pos.y = terrain.SampleHeight(pos) + origin.y;

        float s = R(scaleRange.x, scaleRange.y);
        pos.y += sink * s;

        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, R(0f, 360f), 0f));
        go.transform.localScale = Vector3.one * s;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        go.isStatic = true;
        return go;
    }

    // Im Editor als Asset speichern, damit die Meshes mit der Szene erhalten bleiben.
    static Mesh SaveMesh(Mesh mesh)
    {
#if UNITY_EDITOR
        if (!AssetDatabase.IsValidFolder(MeshFolder))
            AssetDatabase.CreateFolder("Assets/Snowball", "Generated");
        string path = MeshFolder + "/" + mesh.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);   // gleiche Datei behalten, Referenzen bleiben gültig
            DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
#endif
        return mesh;
    }
}
