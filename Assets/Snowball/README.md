# Generativer Schneeball

Drei Ebenen, von grob nach fein:

| Ebene | Datei | Was passiert |
|---|---|---|
| **Mesh** (CPU) | `Scripts/SnowballMeshGenerator.cs` | Baut eine UV-Kugel per Code in einen `MeshFilter`. Jeder Vertex wird entlang seiner Richtung mit 3D-Perlin-Noise (mehrere Oktaven) verschoben → grobe Klumpen. |
| **Shader Graph** (GPU, Vertex + Pixel) | `Shaders/SnowballShader.shadergraph` + `SnowballFunctions.hlsl` | Vertex: feines 3D-Noise + Displacement Map (triplanar) verschieben die Vertices nochmal entlang der Normalen. Pixel: Normal Map (Bump) für feinste Struktur. |
| **VFX Graph** (GPU-Partikel) | `VFX/SnowballFlakes.vfx` + `Scripts/SnowballFlakes.cs` | Flocken entstehen auf der Balloberfläche und fallen mit Schwerkraft + Luftwiderstand herunter. Je schneller der Ball rollt, desto mehr Flocken. |

## Starten

1. In Unity: **Tools → Schneeball → Szene aufbauen**. Öffnet `schneeballtest`, legt Terrain, Wald (Bäume + Steine), Schneeball, VFX und Folgekamera an und speichert die Szene.
2. Das Objekt **Schneeball/Visual** ist ausgewählt → im Inspector:
   - **Resolution** (Slider 4–128): Auflösung des Meshes. Mit *Wireframe* im Scene-View gut zu sehen.
   - **Noise Strength / Scale / Octaves / Seed**: Form der Klumpen.
3. Material `Materials/SnowballMat`: Displacement-/Normal-Stärke und Tiling, Noise-Werte des Shaders.
4. Play drücken: W/A/S/D (Skript `SnowballMovement`), der Ball rollt den Hang hinunter und verliert Flocken.

## Shader Graph lesen

```
Position ──────────────────────────────────────────────┐
Position → SnowNoise3D(Scale) × Noise Strength ─┐      │
Displacement Map → TriplanarHeight × Disp. Str. ┴ Add ─× Normal ─ Add → Vertex Position
UV × Normal Tiling → Sample Texture 2D (Normal) → Normal Strength → Normal (Tangent Space)
```

Die beiden Custom Function Nodes stehen in `SnowballFunctions.hlsl`. Sie arbeiten mit der 3D-Position statt mit UVs, deshalb gibt es keine Naht und keine verzerrten Pole.

## VFX Graph lesen

Basiert auf Unitys Vorlage *Simple Loop*:

- **Spawn**: Constant Rate ← exponierter Parameter **FlakeRate** (setzt `SnowballFlakes.cs`)
- **Initialize**: Lebensdauer 2–4 s, Position auf **Kugeloberfläche Radius 0.5 (Local Space)**, kleine Startgeschwindigkeit
- **Update**: Force (0, −9.81, 0) = Schwerkraft, Linear Drag
- **Output**: Quad mit `VfxSeminar/SnowFlake.png`, Farbe/Größe über die Lebenszeit

Das System läuft im **World Space**. Die Spawn-Kugel hängt aber am Ball (Local Space). Deshalb entstehen die Flocken am Ball und bleiben danach in der Welt zurück.

## Formveränderung und Schaden

```
Schneeball   Rigidbody, SphereCollider, SnowballMovement, SnowballFlakes,
             SnowballDeformation, SnowballDamage          (dreht sich beim Rollen)
  Form       dreht NICHT mit, Scale = (Breite, Höhe, Breite) in Welt-Achsen
    Visual   MeshFilter + SnowballMeshGenerator, übernimmt die Drehung des Balls
      Flocken (VFX)
```

- **SnowballDeformation**: Rollt der Ball auf Schnee (Tag `Snow`), wächst er, zu 80 % in die Höhe (`heightShare`). Je unrunder, desto mehr Bremse. **Leertaste** = rund formen: Die Höhe geht in die Breite, das Volumen bleibt gleich, und der Ball bremst dabei. Oben links zeigt eine Anzeige Breite, Höhe und Rundheit.
- **SnowballDamage**: Trifft der Ball ein Objekt mit `SnowballObstacle`, verliert er Schnee, bekommt an der Aufprallstelle eine **Delle** im Mesh und stößt viele Flocken aus. Unter `minRadius` zerfällt er und startet oben neu.
- **Hindernisse**: generierte Bäume und Steine aus dem Objekt `Wald` (siehe unten).

Ressourcenschonend, weil:
- Wachstum nur einen Transform skaliert, das Mesh wird dafür nie neu gebaut.
- Das Mesh nur bei einem Treffer neu gebaut wird (Dellen, max. 12 gespeichert).
- Schaden nur in `OnCollisionEnter` passiert, nichts läuft pro Frame. Hindernisse haben kein Skript-Update.
- Bäume und Steine nur aus wenigen geteilten Mesh-Varianten bestehen, Materialien mit GPU Instancing nutzen, einfache Collider haben und `static` sind.
- Der Flocken-Stoß kein eigenes System ist, er erhöht nur kurz die Spawn-Rate.
- Nur der Ball Continuous Collision Detection nutzt.

## Terrain und Wald

| Objekt | Skript | Was passiert |
|---|---|---|
| `Schnee-Terrain` | `SnowTerrainGenerator.cs` | Unity-Terrain (120 × 450 m): Gefälle (80 m, unten flacher Auslauf) + Hügel und Buckel aus Perlin-Noise + erhöhte Ränder. Textur: Snow009A als Terrain Layer. Tag `Snow`. |
| `Wald` | `ForestGenerator.cs` | Baut wenige Varianten mit `TreeMeshBuilder` (Low-Poly-Tanne: Stamm + verzogene Kegel) und `RockMeshBuilder` (Kugel wie beim Schneeball, aber grob, mit starkem Noise, flach gedrückt, Flat Shading) und verteilt 90 Bäume und 60 Steine. |

Neu erzeugen: Werte im Inspector ändern, dann über die drei Punkte (⋮) des Scripts **Terrain generieren** bzw. **Wald generieren**. Nach einer Terrain-Änderung auch den Wald neu generieren, damit Bäume und Steine wieder auf dem Boden stehen.

Die Meshes liegen als Assets in `Assets/Snowball/Generated/` (`Baum_*.asset`, `Stein_*.asset`, `SnowTerrain.asset`).

Ressourcen:
- Terrain statt großem Mesh: automatische Detailstufen je nach Entfernung, Zeichnen mit GPU Instancing.
- Alle Bäume teilen sich z. B. 4 Meshes und 2 Materialien, alle Steine 4 Meshes und 1 Material.
- Ein Baum hat ca. 100 Dreiecke, ein Stein ca. 120.
- Bäume haben einen Kapsel-Collider, Steine einen Kugel-Collider, keine MeshCollider.

## Schnee-Magnet und Oberfläche

- **Schnee bleibt an Bäumen hängen** (`SnowballObstacle.snowSticks`, bei Bäumen an): Der Schnee, den der Ball beim Aufprall verliert, bleibt als Klumpen an der Aufprallstelle hängen. Bei Steinen ist er verloren.
- **F = Magnet** (`SnowMagnet.cs`, Cooldown 5 s, Reichweite 40 m): Alle Klumpen in Reichweite fliegen immer schneller zum Ball, wie Metall zu einem Magneten. Beim Ankommen bekommt der Ball genau den Schnee zurück, den er verloren hat. Der Cooldown startet nur, wenn wirklich etwas angezogen wurde.
- **HUD**: siehe Abschnitt „Oberfläche (HUD)“.

Ressourcen:
- Klumpen haben keinen Collider und kein eigenes Skript. Ein einziges Skript bewegt alle.
- Klumpen werden wiederverwendet (Object Pool). Es gibt höchstens 24, weitere Treffer wachsen in den ältesten hinein.
- Alle Klumpen teilen sich ein generiertes Mesh (aus `RockMeshBuilder`) und das Schneeball-Material.

## Oberfläche (HUD)

Das Menü **Tools → Schneeball → HUD aufbauen** baut das HUD in den Canvas, der schon in der Szene liegt. **Szene aufbauen** ruft es automatisch mit auf. Die Elemente liegen unter `Canvas/Snowball HUD` und sind normale UI-Objekte, die man im Editor verschieben und umfärben kann. Erneutes Ausführen ersetzt nur `Snowball HUD`. Alle Texte nutzen **Impact**, schwarz und fett (`Assets/Snowball/Fonts/Impact.ttf`), und bleiben das ganze Spiel sichtbar.

| Ecke | Element | Skript |
|---|---|---|
| oben links | Tastenbelegung, darunter Größe, Rundheit und Magnet-Status | `GameHud` |
| oben rechts | **MiniMap**, darunter der Pause-Knopf | `MiniMap` |
| unten rechts | **Lebensanzeige** als frostiges Thermometer | `GameHud` |
| Mitte (nur in der Pause) | **Weiter** / **Neustart** | `GameHud` |

- **MiniMap**: Es gibt keine zweite Kamera. Beim Start wird *einmal* eine kleine Textur aus dem Terrain gemalt: Schatten nach Neigung, Bäume dunkelgrün, Steine grau. Danach wird pro Frame nur der Ausschnitt (120 m) mit dem Ball verschoben.
- **Lebensanzeige**: Sie zeigt, wie weit der Ball vom Zerfallen entfernt ist. Leer heißt `minRadius` (0.2 m), voll heißt `healthFullRadius` (1 m). Die Farbe geht von fast weiß zu kräftigem Eisblau. Unter 25 % pulsiert sie. Die Eiskristalle darüber sind eine einmal erzeugte 32 × 128-Textur.
- **Neustart** lädt die Szene neu, also beginnt alles von vorne. Dafür steht die Szene in den Build Settings, das HUD-Menü trägt sie automatisch ein.
- Texte und Anzeige werden nur 10× pro Sekunde und nur bei Änderung gesetzt. Pause heißt `Time.timeScale = 0`.

**Schärfe:**
- Alle Texte sind **TextMeshPro** mit `Impact SDF` (Signed Distance Field). Sie bleiben in jeder Größe scharf, auch fett. Die TMP Essential Resources liegen in `Assets/TextMesh Pro`.
- Abgerundete Flächen und Kreise sind eigene, hochaufgelöste Sprites (`Assets/Snowball/UI`), unkomprimiert und ohne Mipmaps. Die winzigen Unity-Standard-Sprites werden nicht mehr hochskaliert.
- Ränder sind eigene Flächen statt `Outline`-Effekt.
- Alle Größen richten sich nach der Referenzauflösung des Canvas (bei 3840 × 2160 doppelt so groß wie bei 1920 × 1080). Der Canvas hat **Pixel Perfect** an.
- Im Game-Fenster sollte **Scale** auf 1x stehen und *Low Resolution Aspect Ratios* aus sein, sonst skaliert der Editor das Bild selbst hoch.

## Nächste Schritte (Ideen)

- Im VFX: Block **Collide with Depth Buffer**, damit Flocken auf dem Hang liegen bleiben.
- Auf Mesh-Ebene: Icosphere statt UV-Kugel (gleichmäßigere Dreiecke).
