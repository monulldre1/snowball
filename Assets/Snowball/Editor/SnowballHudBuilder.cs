using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// Menü "Tools > Schneeball > HUD aufbauen" (wird auch von "Szene aufbauen" aufgerufen).
// Baut das HUD in den Canvas, der schon in der Szene liegt, als Kind-Objekt "Snowball HUD".
// Alles sind normale UI-Objekte: Position, Farben und Größen kann man danach im Editor ändern.
// Erneutes Ausführen ersetzt nur "Snowball HUD", der Canvas selbst bleibt.
//
// Schärfe:
//  - Texte mit TextMeshPro (SDF): bleiben bei jeder Größe/Auflösung scharf, auch "Bold".
//  - Formen (abgerundete Flächen, Kreise) werden als hochaufgelöste Sprites erzeugt,
//    statt die winzigen Unity-Standard-Sprites hochzuskalieren.
//  - Ränder sind eigene Flächen statt "Outline"-Effekt (der zeichnet versetzte Kopien = wirkt verwaschen).
//  - Alle Größen richten sich nach der Referenzauflösung des Canvas (z. B. 3840 x 2160).
public static class SnowballHudBuilder
{
    const string FontPath = "Assets/Snowball/Fonts/Impact.ttf";
    const string FontAssetPath = "Assets/Snowball/Fonts/Impact SDF.asset";
    const string UiFolder = "Assets/Snowball/UI";
    const string RootName = "Snowball HUD";

    static readonly Color Ink = Color.black;                                   // Schrift: schwarz
    static readonly Color FrostFill = new Color(0.86f, 0.94f, 1f, 0.82f);      // milchiges Eis
    static readonly Color FrostEdge = new Color(1f, 1f, 1f, 1f);               // weißer Rand
    static readonly Color IceLine = new Color(0.45f, 0.72f, 1f, 1f);

    static TMP_FontAsset font;
    static Sprite rounded, circle;
    static float K = 1f;   // Skalierung: 1 bei 1920x1080, 2 bei 3840x2160

    [MenuItem("Tools/Schneeball/HUD aufbauen")]
    static void MenuBuild()
    {
        if (Build() != null)
        {
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    public static GameHud Build()
    {
        font = GetOrCreateFontAsset();
        if (font == null) return null;
        if (!AssetDatabase.IsValidFolder(UiFolder)) AssetDatabase.CreateFolder("Assets/Snowball", "UI");
        rounded = GetOrCreateSprite("RoundedRect", 256, 48f, true);
        circle = GetOrCreateSprite("Circle", 256, 128f, false);

        var deformation = Object.FindAnyObjectByType<SnowballDeformation>();
        var magnet = Object.FindAnyObjectByType<SnowMagnet>();
        var terrain = Object.FindAnyObjectByType<Terrain>();

        Canvas canvas = FindSceneCanvas();
        if (canvas == null)
        {
            Debug.LogWarning("Kein Canvas in der Szene gefunden. Es wird einer angelegt.");
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
        }
        canvas.pixelPerfect = true;   // Bilder rasten auf ganze Bildschirmpixel ein

        // Größen an die Referenzauflösung des Canvas anpassen (Layout ist für 1080 Pixel Höhe entworfen)
        var scaler = canvas.GetComponent<CanvasScaler>();
        K = scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
            ? scaler.referenceResolution.y / 1080f : 1f;

        var old = canvas.transform.Find(RootName);
        if (old) Object.DestroyImmediate(old.gameObject);

        var root = Rect(RootName, canvas.transform);
        Stretch(root, 0);
        var hud = root.gameObject.AddComponent<GameHud>();

        TMP_Text status = BuildKeys(root);
        BuildMiniMap(root, terrain, deformation != null ? deformation.transform : null, hud);
        var (fill, bulb, percent, frost) = BuildThermometer(root);
        var pause = BuildPauseMenu(root, hud);

        Wire(hud, ("deformation", deformation), ("magnet", magnet), ("statusText", status),
             ("healthFill", fill), ("healthBulb", bulb), ("healthText", percent), ("healthFrost", frost),
             ("pauseOverlay", pause));

        EnsureSceneInBuildSettings();   // nötig für "Neustart" (Szene neu laden)
        Selection.activeGameObject = root.gameObject;
        return hud;
    }

    static Canvas FindSceneCanvas()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.renderMode != RenderMode.WorldSpace) return c;
        return null;
    }

    // ---------------- Oben links: Tastenbelegung ----------------
    static TMP_Text BuildKeys(RectTransform root)
    {
        // Hintergrund nur 10 % Deckkraft (Rand und Fläche)
        var panel = FrostPanel("Tastenbelegung", root, 0.1f);
        Place(panel, new Vector2(0, 1), new Vector2(24, -24), new Vector2(660, 270));

        var title = Label("Titel", panel, "TASTENBELEGUNG", 42, TextAlignmentOptions.TopLeft);
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(26, -16), new Vector2(610, 56));

        var keys = Label("Tasten", panel,
            "W  A  S  D<pos=36%>ANSCHIEBEN & LENKEN\n" +
            "LEERTASTE<pos=36%>BALL RUND FORMEN\n" +
            "F<pos=36%>SCHNEE-MAGNET (5 S COOLDOWN)", 28, TextAlignmentOptions.TopLeft);
        keys.lineSpacing = 18f;
        Place(keys.rectTransform, new Vector2(0, 1), new Vector2(26, -80), new Vector2(610, 130));

        var status = Label("Status", panel, "", 22, TextAlignmentOptions.TopLeft);
        Place(status.rectTransform, new Vector2(0, 1), new Vector2(26, -200), new Vector2(610, 60));
        return status;
    }

    // ---------------- Oben rechts: MiniMap + Pause-Knopf ----------------
    static void BuildMiniMap(RectTransform root, Terrain terrain, Transform ball, GameHud hud)
    {
        var frame = FrostPanel("MiniMap", root);
        Place(frame, new Vector2(1, 1), new Vector2(-24, -24), new Vector2(330, 372));

        var title = Label("Titel", frame, "KARTE", 34, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(300, 44));

        // Rahmen um die Karte (eigene Fläche statt Outline)
        var border = Flat("Kartenrahmen", frame, IceLine);
        Place(border, new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(302, 302));

        var mapRt = Rect("Karte", border);
        Stretch(mapRt, 4);
        var map = mapRt.gameObject.AddComponent<RawImage>();
        map.raycastTarget = false;

        var marker = Rect("Ball", mapRt);
        marker.sizeDelta = new Vector2(22, 22) * K;
        var ring = marker.gameObject.AddComponent<Image>();   // weißer Ring
        ring.sprite = circle;
        ring.color = Color.white;
        ring.raycastTarget = false;
        var dotRt = Rect("Punkt", marker);
        Stretch(dotRt, 4);
        var dot = dotRt.gameObject.AddComponent<Image>();
        dot.sprite = circle;
        dot.color = new Color(0.1f, 0.35f, 0.9f);
        dot.raycastTarget = false;

        var mm = frame.gameObject.AddComponent<MiniMap>();
        Wire(mm, ("terrain", terrain), ("ball", ball), ("map", map), ("ballMarker", marker));

        var pause = Button("Pause-Knopf", root, "PAUSE", 34, hud.Pause);   // nur pausieren; weiter geht es über "Weiter"
        Place(pause, new Vector2(1, 1), new Vector2(-24, -412), new Vector2(330, 66));
    }

    // ---------------- Unten rechts: Thermometer ----------------
    static (Image fill, Image bulb, TMP_Text percent, RawImage frost) BuildThermometer(RectTransform root)
    {
        var box = Rect("Lebensanzeige", root);
        Place(box, new Vector2(1, 0), new Vector2(-40, 30), new Vector2(160, 500));

        // Titel auf eigener kleiner Eisfläche, damit die schwarze Schrift überall lesbar ist
        var labelBg = FrostPanel("Titel", box);
        Place(labelBg, new Vector2(0.5f, 1), Vector2.zero, new Vector2(160, 52));
        var label = Label("Text", labelBg, "SCHNEE", 34, TextAlignmentOptions.Center);
        Stretch(label.rectTransform, 0);

        // Glasröhre: weißer Rand + halbtransparentes Glas
        var tubeEdge = Img("Röhre", box, rounded, FrostEdge);
        tubeEdge.rectTransform.anchorMin = tubeEdge.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        tubeEdge.rectTransform.pivot = new Vector2(0.5f, 0f);
        tubeEdge.rectTransform.anchoredPosition = new Vector2(0, 70) * K;
        tubeEdge.rectTransform.sizeDelta = new Vector2(56, 360) * K;
        var glass = Img("Glas", tubeEdge.rectTransform, rounded, new Color(0.80f, 0.92f, 1f, 0.55f));
        Stretch(glass.rectTransform, 4);

        // Füllung (Eis), von unten nach oben
        var fill = Img("Füllung", glass.rectTransform, null, new Color(0.3f, 0.65f, 1f));
        Stretch(fill.rectTransform, 6);
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
        fill.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Bottom;
        fill.fillAmount = 0.5f;

        // Eiskristalle über der Röhre (Textur erzeugt GameHud beim Start)
        var frostRt = Rect("Frost", glass.rectTransform);
        Stretch(frostRt, 0);
        var frost = frostRt.gameObject.AddComponent<RawImage>();
        frost.raycastTarget = false;

        // Skalenstriche bei 25 / 50 / 75 / 100 %
        for (int i = 1; i <= 4; i++)
        {
            var tick = Flat("Strich " + i * 25, tubeEdge.rectTransform, Ink);
            tick.anchorMin = tick.anchorMax = new Vector2(1f, i * 0.25f);
            tick.pivot = new Vector2(0f, 0.5f);
            tick.anchoredPosition = new Vector2(6, 0) * K;
            tick.sizeDelta = new Vector2(i == 4 ? 24 : 15, 4) * K;
        }

        // Kugel unten: weißer Rand + Eis
        var bulbEdge = Img("Kugel", box, circle, FrostEdge);
        bulbEdge.rectTransform.anchorMin = bulbEdge.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        bulbEdge.rectTransform.pivot = new Vector2(0.5f, 0f);
        bulbEdge.rectTransform.anchoredPosition = Vector2.zero;
        bulbEdge.rectTransform.sizeDelta = new Vector2(108, 108) * K;
        var bulb = Img("Eis", bulbEdge.rectTransform, circle, new Color(0.3f, 0.65f, 1f));
        Stretch(bulb.rectTransform, 5);

        var percent = Label("Prozent", bulb.rectTransform, "50%", 30, TextAlignmentOptions.Center);
        Stretch(percent.rectTransform, 0);

        return (fill, bulb, percent, frost);
    }

    // ---------------- Pause-Menü ----------------
    static GameObject BuildPauseMenu(RectTransform root, GameHud hud)
    {
        var overlay = Flat("Pause-Menü", root, new Color(0.75f, 0.88f, 1f, 0.55f));
        // Fängt alle Klicks ab: Nichts darunter (z. B. der Pause-Knopf) ist in der Pause klickbar
        overlay.GetComponent<Image>().raycastTarget = true;
        Stretch(overlay, 0);

        var box = FrostPanel("Fenster", overlay);
        Place(box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580, 440));

        var title = Label("Titel", box, "PAUSIERT", 84, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(540, 110));

        var resume = Button("Weiter", box, "WEITER", 44, hud.Resume);
        Place(resume, new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(380, 94));
        var restart = Button("Neustart", box, "NEUSTART", 44, hud.Restart);
        Place(restart, new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(380, 94));

        overlay.SetAsLastSibling();         // liegt über allem anderen
        overlay.gameObject.SetActive(false);
        return overlay.gameObject;
    }

    // ---------------- Bausteine ----------------
    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image Img(string name, Transform parent, Sprite sprite, Color color)
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        if (sprite == rounded && sprite != null)
        {
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 4f / K;   // Eckenradius passend zur Canvas-Skalierung
        }
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static RectTransform Flat(string name, Transform parent, Color color) => Img(name, parent, null, color).rectTransform;

    // Eisfläche mit scharfem weißem Rand: zwei Flächen übereinander statt Outline-Effekt
    static RectTransform FrostPanel(string name, Transform parent)
    {
        var edge = Img(name, parent, rounded, FrostEdge);
        var inner = Img("Eis", edge.rectTransform, rounded, FrostFill);
        Stretch(inner.rectTransform, 3);
        return edge.rectTransform;
    }

    // Variante mit eigener Deckkraft: eine einzige Fläche (zwei übereinander würden sich aufaddieren)
    static RectTransform FrostPanel(string name, Transform parent, float alpha)
    {
        var c = FrostFill;
        c.a = alpha;
        return Img(name, parent, rounded, c).rectTransform;
    }

    static TMP_Text Label(string name, Transform parent, string text, float size, TextAlignmentOptions align)
    {
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.fontStyle = FontStyles.Bold;
        t.fontSize = size * K;
        t.color = Ink;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.text = text;
        return t;
    }

    static RectTransform Button(string name, Transform parent, string label, float size, UnityAction onClick)
    {
        var edge = Img(name, parent, rounded, FrostEdge);
        var face = Img("Fläche", edge.rectTransform, rounded, Color.white);
        Stretch(face.rectTransform, 3);
        face.raycastTarget = true;
        var b = edge.gameObject.AddComponent<Button>();
        b.targetGraphic = face;
        var colors = b.colors;
        colors.normalColor = new Color(0.93f, 0.97f, 1f);
        colors.highlightedColor = new Color(0.72f, 0.88f, 1f);
        colors.pressedColor = new Color(0.52f, 0.76f, 1f);
        b.colors = colors;
        UnityEventTools.AddPersistentListener(b.onClick, onClick);   // im Inspector sichtbar
        Stretch(Label("Text", edge.rectTransform, label, size, TextAlignmentOptions.Center).rectTransform, 0);
        return edge.rectTransform;
    }

    // Anker und Pivot in dieselbe Ecke, dann Abstand und Größe (Werte in 1080p, werden mit K skaliert)
    static void Place(RectTransform rt, Vector2 corner, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = corner;
        rt.pivot = corner;
        rt.anchoredPosition = pos * K;
        rt.sizeDelta = size * K;
    }

    static void Stretch(RectTransform rt, float padding)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padding, padding) * K;
        rt.offsetMax = new Vector2(-padding, -padding) * K;
    }

    static void Wire(Object target, params (string field, Object value)[] refs)
    {
        var so = new SerializedObject(target);
        foreach (var (field, value) in refs) so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- Assets: Font und Sprites ----------------

    // Impact als TextMeshPro-SDF-Font. SDF = Signed Distance Field: die Buchstaben werden
    // als Abstandsfeld gespeichert und bleiben dadurch bei jeder Größe scharf.
    static TMP_FontAsset GetOrCreateFontAsset()
    {
        var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (fa != null) return fa;

        var ttf = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (ttf == null) { Debug.LogError("Impact-Font nicht gefunden: " + FontPath); return null; }

        // 90 pt Abtastung, 2048er Atlas: sehr saubere Kanten auch bei großen Titeln
        fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
        if (fa == null) { Debug.LogError("TMP-Font konnte nicht erzeugt werden."); return null; }
        fa.name = "Impact SDF";
        AssetDatabase.CreateAsset(fa, FontAssetPath);
        fa.atlasTextures[0].name = "Impact SDF Atlas";
        AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
        fa.material.name = "Impact SDF Material";
        AssetDatabase.AddObjectToAsset(fa.material, fa);

        // Alle benötigten Zeichen gleich in den Atlas schreiben
        fa.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÜabcdefghijklmnopqrstuvwxyzäöüß0123456789 %&()-.,:;/!?+x");
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        return fa;
    }

    // Erzeugt ein hochaufgelöstes, kantengeglättetes Sprite (abgerundetes Rechteck oder Kreis)
    // als PNG im Projekt. Einmalig; danach wird die Datei wiederverwendet.
    static Sprite GetOrCreateSprite(string name, int size, float radius, bool sliced)
    {
        string path = UiFolder + "/" + name + ".png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Abstand zum Rand der Form (negativ = innen); 1 Pixel weicher Übergang = Anti-Aliasing
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - radius), 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
        }

        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.filterMode = FilterMode.Bilinear;
        ti.textureCompression = TextureImporterCompression.Uncompressed;   // keine Kompressions-Artefakte
        ti.spritePixelsPerUnit = 100;
        if (sliced) ti.spriteBorder = new Vector4(radius + 2, radius + 2, radius + 2, radius + 2);
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void EnsureSceneInBuildSettings()
    {
        string path = EditorSceneManager.GetActiveScene().path;
        if (string.IsNullOrEmpty(path)) return;
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("Szene zu den Build Settings hinzugefügt (für Neustart): " + path);
    }
}
