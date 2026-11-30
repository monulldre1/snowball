using UnityEngine;
using UnityEngine.UI;

// MiniMap ohne zweite Kamera (ressourcenschonend):
// Beim Start wird EINMAL eine kleine Textur aus dem Terrain "gemalt" (Höhen-Schattierung,
// Bäume als dunkle Punkte, Steine als graue Punkte). Danach wird pro Frame nur noch
// der sichtbare Ausschnitt (uvRect) verschoben und die Ball-Markierung gesetzt.
public class MiniMap : MonoBehaviour
{
    [SerializeField] Terrain terrain;
    [SerializeField] Transform ball;
    [SerializeField] RawImage map;              // zeigt die gemalte Karte
    [SerializeField] RectTransform ballMarker;  // Punkt für den Ball, Kind von "map"

    [Tooltip("Wie viele Meter des Hangs (in Rollrichtung) die Karte zeigt")]
    public float viewLength = 120f;
    [Tooltip("Pixel pro Meter der gemalten Karte")]
    public float pixelsPerMeter = 3f;   // 3 = scharf auch auf großen Bildschirmen

    public Color snowLight = new Color(0.97f, 0.99f, 1f);
    public Color snowShadow = new Color(0.62f, 0.74f, 0.88f);
    public Color treeColor = new Color(0.10f, 0.25f, 0.16f);
    public Color rockColor = new Color(0.35f, 0.35f, 0.38f);

    Texture2D tex;
    Vector3 origin, size;

    void Start()
    {
        if (terrain == null) terrain = Terrain.activeTerrain;
        if (terrain == null || map == null) { enabled = false; return; }
        origin = terrain.transform.position;
        size = terrain.terrainData.size;
        Bake();
    }

    void Bake()
    {
        int w = Mathf.Max(16, Mathf.RoundToInt(size.x * pixelsPerMeter));
        int h = Mathf.Max(16, Mathf.RoundToInt(size.z * pixelsPerMeter));
        tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "MiniMap", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        var data = terrain.terrainData;
        Vector3 light = new Vector3(-0.5f, 0.8f, -0.3f).normalized;   // Licht schräg von oben

        // 1) Gelände: Schattierung nach der Neigung (Hillshade)
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector3 n = data.GetInterpolatedNormal((x + 0.5f) / w, (y + 0.5f) / h);
                float shade = Mathf.Clamp01(Vector3.Dot(n, light));
                px[y * w + x] = Color.Lerp(snowShadow, snowLight, shade);
            }

        // 2) Hindernisse als Punkte (einmalig, Bäume größer)
        foreach (var o in FindObjectsByType<SnowballObstacle>(FindObjectsSortMode.None))
        {
            Vector3 p = o.transform.position - origin;
            int cx = Mathf.RoundToInt(p.x / size.x * w), cy = Mathf.RoundToInt(p.z / size.z * h);
            int r = Mathf.Max(1, Mathf.RoundToInt((o.snowSticks ? 1.2f : 0.8f) * pixelsPerMeter));
            Dot(px, w, h, cx, cy, r, o.snowSticks ? treeColor : rockColor);
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);   // CPU-Kopie freigeben
        map.texture = tex;
    }

    static void Dot(Color32[] px, int w, int h, int cx, int cy, int r, Color c)
    {
        for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
                if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c;
    }

    void LateUpdate()
    {
        if (ball == null) return;
        Vector3 p = ball.position - origin;
        float u = Mathf.Clamp01(p.x / size.x);
        float v = Mathf.Clamp01(p.z / size.z);

        // Ausschnitt: ganze Breite, viewLength Meter Länge, Ball etwas unterhalb der Mitte (man sieht mehr voraus)
        float vh = Mathf.Min(1f, viewLength / size.z);
        float vy = Mathf.Clamp(v - vh * 0.35f, 0f, 1f - vh);
        map.uvRect = new Rect(0f, vy, 1f, vh);

        // Ball-Markierung innerhalb des Ausschnitts platzieren (Anker 0..1 im map-Rechteck)
        var anchor = new Vector2(u, (v - vy) / vh);
        ballMarker.anchorMin = ballMarker.anchorMax = anchor;
        ballMarker.anchoredPosition = Vector2.zero;
    }

    void OnDestroy()
    {
        if (tex != null) Destroy(tex);
    }
}
