using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.VFX;

// Menü "Tools > Schneeball > Szene aufbauen".
// Baut in der Szene "schneeballtest" ein Terrain mit Hügeln, einen generierten Wald (Bäume + Steine),
// den generativen Schneeball mit Flocken-VFX und eine Folgekamera auf.
// Mehrfach ausführbar (ersetzt die alten Objekte).
public static class SnowballSceneSetup
{
    const string ScenePath = "Assets/Scenes/schneeballtest.unity";
    const string ShaderName = "Shader Graphs/SnowballShader";
    const string MatFolder = "Assets/Snowball/Materials";
    const string MaterialPath = MatFolder + "/SnowballMat.mat";
    const string VfxPath = "Assets/Snowball/VFX/SnowballFlakes.vfx";
    const string TerrainDataPath = "Assets/Snowball/Generated/SnowTerrain.asset";
    const string TerrainLayerPath = "Assets/Snowball/Generated/SnowLayer.terrainlayer";
    const string ColorTex = "Assets/Materials/Snow009A_2K-JPG/Snow009A_2K-JPG_Color.jpg";
    const string NormalTex = "Assets/Materials/Snow009A_2K-JPG/Snow009A_2K-JPG_NormalGL.jpg";
    const string HeightTex = "Assets/Materials/Snow009A_2K-JPG/Snow009A_2K-JPG_Displacement.jpg";

    [MenuItem("Tools/Schneeball/Szene aufbauen")]
    static void Build()
    {
        // 1) Richtige Szene öffnen
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }
        EnsureFolder("Assets/Snowball", "Materials");
        EnsureFolder("Assets/Snowball", "Generated");

        // 2) Texturen richtig importieren: Normal Map als "Normal map", Höhe linear (nicht sRGB)
        SetImporter(NormalTex, ti => ti.textureType = TextureImporterType.NormalMap);
        SetImporter(HeightTex, ti => ti.sRGBTexture = false);

        // 3) Material des Schneeballs aus dem Shader Graph
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null) { Debug.LogError("Shader nicht gefunden: " + ShaderName); return; }
            mat = new Material(shader);
            mat.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTex));
            mat.SetTexture("_DisplacementMap", AssetDatabase.LoadAssetAtPath<Texture2D>(HeightTex));
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }

        // 4) Alte Objekte entfernen (auch die aus früheren Versionen dieses Menüs)
        foreach (var n in new[] { "Hang", "Hindernisse", "Schnee-Terrain", "Wald", "Schneeball", "HUD" })   // "HUD" = alte Version mit eigenem Canvas
        {
            var old = GameObject.Find(n);
            if (old) Object.DestroyImmediate(old);
        }

        // 5) Terrain mit Gefälle und Hügeln
        Terrain terrain = BuildTerrain();

        // 6) Wald: generierte Bäume und Steine als Hindernisse
        var forestGo = new GameObject("Wald");
        var forest = forestGo.AddComponent<ForestGenerator>();
        forest.terrain = terrain;
        forest.trunkMaterial = LitMaterial("Rinde", new Color(0.30f, 0.20f, 0.13f), 0.1f);
        forest.needleMaterial = LitMaterial("Nadeln", new Color(0.16f, 0.30f, 0.20f), 0.15f);
        forest.rockMaterial = LitMaterial("Stein", new Color(0.45f, 0.45f, 0.47f), 0.2f);
        forest.Generate();

        // 7) Schneeball oben auf dem Terrain
        var ball = BuildSnowball(mat, terrain, out GameObject visual);

        // 8) Kamera folgt dem Ball
        var cam = Camera.main;
        if (cam)
        {
            var follow = cam.GetComponent<SimpleFollowCamera>();
            if (follow == null) follow = cam.gameObject.AddComponent<SimpleFollowCamera>();
            follow.target = ball.transform;
            cam.transform.position = ball.transform.position + follow.offset;
            cam.transform.LookAt(ball.transform);
            cam.farClipPlane = 600f;   // nicht weiter rendern als nötig
        }

        // 9) HUD in den vorhandenen Canvas der Szene bauen
        SnowballHudBuilder.Build();

        Selection.activeGameObject = visual;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(ball.scene);
        EditorSceneManager.SaveScene(ball.scene);
        Debug.Log("Schneeball-Szene aufgebaut. Terrain: 'Schnee-Terrain', Hindernisse: 'Wald', Schneeball: 'Visual' ist ausgewählt.");
    }

    // ---------------- Terrain ----------------
    static Terrain BuildTerrain()
    {
        // TerrainData ist ein Asset (Höhen, Texturen). Wiederverwenden, falls schon vorhanden.
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
        if (data == null)
        {
            data = new TerrainData();
            AssetDatabase.CreateAsset(data, TerrainDataPath);
        }

        // Schnee-Textur als Terrain Layer (Farbe + Normal Map aus Snow009A)
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainLayerPath);
        if (layer == null)
        {
            layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(ColorTex),
                normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTex),
                tileSize = new Vector2(6f, 6f),
                smoothness = 0.2f,
            };
            AssetDatabase.CreateAsset(layer, TerrainLayerPath);
        }
        data.terrainLayers = new[] { layer };

        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Schnee-Terrain";
        go.tag = "Snow";          // SnowballDeformation lässt den Ball nur auf "Snow" wachsen
        go.isStatic = true;

        var terrain = go.GetComponent<Terrain>();
        var terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        if (terrainShader != null)
            terrain.materialTemplate = GetOrCreateMaterial("Terrain", terrainShader);

        // Leistung: Terrain mit GPU Instancing zeichnen, etwas gröbere LOD in der Ferne
        terrain.drawInstanced = true;
        terrain.heightmapPixelError = 6f;
        terrain.basemapDistance = 150f;

        go.AddComponent<SnowTerrainGenerator>().Generate();
        return terrain;
    }

    // ---------------- Schneeball ----------------
    static GameObject BuildSnowball(Material mat, Terrain terrain, out GameObject visual)
    {
        var ball = new GameObject("Schneeball");
        // Oben in der Mitte des Terrains, knapp über dem Boden
        Vector3 origin = terrain.transform.position, size = terrain.terrainData.size;
        Vector3 start = origin + new Vector3(size.x * 0.5f, 0f, size.z * 0.03f);
        start.y = terrain.SampleHeight(start) + origin.y + 1f;
        ball.transform.position = start;

        var rb = ball.AddComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;              // ruckelfreie Grafik
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;      // nur der Ball, nicht die Hindernisse
        ball.AddComponent<SphereCollider>().radius = 0.5f;
        ball.AddComponent<SnowballMovement>();

        // "Form" dreht NICHT mit und wird in Welt-Achsen gestreckt (Breite/Höhe)
        var form = new GameObject("Form");
        form.transform.SetParent(ball.transform, false);

        // "Visual" trägt das generierte Mesh und übernimmt die Drehung des Balls
        visual = new GameObject("Visual");
        visual.transform.SetParent(form.transform, false);
        visual.AddComponent<MeshFilter>();
        visual.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var gen = visual.AddComponent<SnowballMeshGenerator>();
        gen.Build();

        // Flocken-VFX als Kind des Meshes (wächst und dreht mit)
        var fx = new GameObject("Flocken (VFX)");
        fx.transform.SetParent(visual.transform, false);
        var vfx = fx.AddComponent<VisualEffect>();
        vfx.visualEffectAsset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(VfxPath);

        var flakes = ball.AddComponent<SnowballFlakes>();
        Wire(flakes, ("ball", rb), ("flakes", vfx));
        Wire(ball.AddComponent<SnowballDeformation>(), ("form", form.transform), ("visual", visual.transform), ("generator", gen));
        var deformation = ball.GetComponent<SnowballDeformation>();
        var magnet = ball.AddComponent<SnowMagnet>();
        Wire(magnet, ("deformation", deformation), ("flakes", flakes), ("clumpMaterial", mat));
        Wire(ball.AddComponent<SnowballDamage>(), ("generator", gen), ("flakes", flakes), ("magnet", magnet));
        return ball;
    }

    // ---------------- Helfer ----------------
    // URP-Lit-Material mit GPU Instancing (viele gleiche Objekte = wenige Draw Calls)
    static Material LitMaterial(string name, Color color, float smoothness)
    {
        var m = GetOrCreateMaterial(name, Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material GetOrCreateMaterial(string name, Shader shader)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    // Setzt private [SerializeField]-Felder eines Components.
    static void Wire(Object target, params (string field, Object value)[] refs)
    {
        var so = new SerializedObject(target);
        foreach (var (field, value) in refs) so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetImporter(string path, System.Action<TextureImporter> change)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("Textur nicht gefunden: " + path); return; }
        change(ti);
        ti.SaveAndReimport();
    }
}
