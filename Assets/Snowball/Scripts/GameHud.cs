using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

// Logik der Spiel-Oberfläche. Die Elemente selbst liegen im Canvas der Szene
// (aufgebaut vom Menü Tools > Schneeball > HUD aufbauen) und sind hier nur verknüpft:
//  - oben links:  Tastenbelegung + Status (bleibt das ganze Spiel sichtbar)
//  - oben rechts: MiniMap (eigenes Skript MiniMap) + Pause-Knopf
//  - unten rechts: Lebensanzeige als frostiges Thermometer
//  - Pause-Menü: Weiter / Neustart
//
// Ressourcen: Texte und Anzeige werden nur 10x pro Sekunde und nur bei Änderung gesetzt,
// denn jede Änderung lässt den Canvas neu aufbauen.
public class GameHud : MonoBehaviour
{
    [Header("Spiel")]
    [SerializeField] SnowballDeformation deformation;
    [SerializeField] SnowMagnet magnet;

    [Header("Oben links")]
    [SerializeField] TMP_Text statusText;

    [Header("Lebensanzeige (Thermometer)")]
    [SerializeField] Image healthFill;      // Image vom Typ "Filled", vertikal, von unten
    [SerializeField] Image healthBulb;      // Kugel unten am Thermometer
    [SerializeField] TMP_Text healthText;
    [SerializeField] RawImage healthFrost;  // Eiskristall-Muster über der Röhre
    [Tooltip("Ab diesem Radius ist das Thermometer voll. Darunter bis minRadius (Zerfallen) sinkt es.")]
    public float healthFullRadius = 1f;
    public Color healthLow = new Color(0.80f, 0.93f, 1f);    // fast weiß: kaum Schnee
    public Color healthHigh = new Color(0.20f, 0.60f, 1f);   // kräftiges Eisblau: viel Schnee

    [Header("Pause")]
    [SerializeField] GameObject pauseOverlay;

    bool paused;
    float nextUpdate;
    string lastStatus, lastHealth;
    Texture2D frostTexture;

    /// <summary>0 = zerfällt gleich, 1 = voll</summary>
    public float Health
    {
        get
        {
            if (deformation == null) return 1f;
            float r = Mathf.Min(deformation.Width, deformation.Height);
            return Mathf.Clamp01(Mathf.InverseLerp(deformation.minRadius, healthFullRadius, r));
        }
    }

    void Awake()
    {
        EnsureEventSystem();
        if (pauseOverlay != null) pauseOverlay.SetActive(false);
        if (healthFrost != null) healthFrost.texture = frostTexture = MakeFrostTexture();
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) TogglePause();
#else
        if (Input.GetKeyDown(KeyCode.Escape)) TogglePause();
#endif

        if (Time.unscaledTime < nextUpdate) return;
        nextUpdate = Time.unscaledTime + 0.1f;
        UpdateStatus();
        UpdateHealth();
    }

    void UpdateStatus()
    {
        if (statusText == null || deformation == null) return;
        string magnetState;
        if (magnet == null) magnetState = "-";
        else if (magnet.CooldownLeft > 0f) magnetState = $"LÄDT {magnet.CooldownLeft:0.0} S";
        else magnetState = magnet.ClumpsInRange > 0 ? $"BEREIT ({magnet.ClumpsInRange} IN REICHWEITE)" : "BEREIT";

        string s = $"GRÖSSE {deformation.Width * 2f:0.00} x {deformation.Height * 2f:0.00} M   RUNDHEIT {deformation.Roundness * 100f:0}%\n" +
                   $"MAGNET: {magnetState}";
        if (s != lastStatus) { statusText.text = s; lastStatus = s; }
    }

    void UpdateHealth()
    {
        float h = Health;
        Color c = Color.Lerp(healthLow, healthHigh, h);
        // Wenig Schnee: Thermometer pulsiert als Warnung
        if (h < 0.25f) c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));

        if (healthFill != null) { healthFill.fillAmount = h; healthFill.color = c; }
        if (healthBulb != null) healthBulb.color = c;

        string t = $"{h * 100f:0}%";
        if (healthText != null && t != lastHealth) { healthText.text = t; lastHealth = t; }
    }

    // ---------------- Pause / Neustart (auch von den Knöpfen aufgerufen) ----------------
    public void TogglePause() => SetPaused(!paused);
    public void Pause() => SetPaused(true);
    public void Resume() => SetPaused(false);

    public void SetPaused(bool value)
    {
        paused = value;
        // Geklickter Knopf bleibt sonst "ausgewählt": dann löst LEERTASTE/ENTER ihn erneut aus
        // (Pause an/aus), obwohl man nur den Ball rund formen wollte.
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Time.timeScale = paused ? 0f : 1f;     // Physik, VFX und Magnet-Cooldown stehen still
        AudioListener.pause = paused;
        if (pauseOverlay != null) pauseOverlay.SetActive(paused);
    }

    // Lädt die Szene neu: Ball, Klumpen, Zeit, alles beginnt von vorne.
    public void Restart()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OnDestroy()
    {
        Time.timeScale = 1f;   // falls im Pause-Zustand beendet wird
        AudioListener.pause = false;
        if (frostTexture != null) Destroy(frostTexture);
    }

    // Kleine prozedurale Eis-Textur: weiße Kristall-Sprenkel und senkrechte Eisadern.
    // Einmal beim Start erzeugt (96 x 384 Pixel), kostet praktisch nichts.
    static Texture2D MakeFrostTexture()
    {
        const int w = 96, hgt = 384;   // hoch genug, damit es auch auf 4K scharf bleibt
        var tex = new Texture2D(w, hgt, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Frost" };
        var px = new Color32[w * hgt];
        var rnd = new System.Random(5);
        for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.12f, y * 0.027f);                 // Adern, eher senkrecht
                float edge = 1f - Mathf.Abs(x - (w - 1) * 0.5f) / (w * 0.5f);      // Ränder stärker vereist
                float a = Mathf.Clamp01((n - 0.55f) * 3f) * 0.6f + (1f - edge) * 0.35f;
                if (rnd.NextDouble() < 0.012) a = 0.95f;                              // Kristall-Sprenkel
                px[y * w + x] = new Color32(235, 248, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);   // true = CPU-Kopie freigeben, spart Speicher
        return tex;
    }

    // Für Klicks braucht uGUI ein EventSystem. Normalerweise legt Unity es mit dem Canvas an.
    static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }
}
