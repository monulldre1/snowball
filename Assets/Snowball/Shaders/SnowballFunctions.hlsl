// Hilfsfunktionen für den Shader Graph "SnowballShader" (Custom Function Nodes, Typ "File").
// Shader Graph ruft je nach Präzision die Variante mit Endung _float bzw. _half auf.

#ifndef SNOWBALL_FUNCTIONS_INCLUDED
#define SNOWBALL_FUNCTIONS_INCLUDED

// ---------- 3D Value Noise ----------
float SnowHash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

// Weiches Rauschen im Raum: Zufallswerte an den Ecken eines Würfelgitters, weich interpoliert.
float SnowValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);   // Smoothstep

    return lerp(lerp(lerp(SnowHash(i + float3(0,0,0)), SnowHash(i + float3(1,0,0)), f.x),
                     lerp(SnowHash(i + float3(0,1,0)), SnowHash(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(SnowHash(i + float3(0,0,1)), SnowHash(i + float3(1,0,1)), f.x),
                     lerp(SnowHash(i + float3(0,1,1)), SnowHash(i + float3(1,1,1)), f.x), f.y), f.z);
}

// Feines 3D-Noise auf der Oberfläche (zwei Oktaven). Ergebnis ca. -1 .. 1.
// Weil es mit der 3D-Position arbeitet, gibt es keine Naht wie bei UV-Koordinaten.
void SnowNoise3D_float(float3 Position, float Scale, out float Out)
{
    float3 p = Position * Scale;
    float n = SnowValueNoise(p) * 0.65 + SnowValueNoise(p * 2.03 + 17.0) * 0.35;
    Out = n * 2.0 - 1.0;
}

void SnowNoise3D_half(half3 Position, half Scale, out half Out)
{
    float o;
    SnowNoise3D_float(Position, Scale, o);
    Out = o;
}

// ---------- Displacement Map (triplanar) ----------
// Die Höhentextur wird dreimal von den Achsen aus projiziert und nach der Normalen gemischt.
// So bekommt die Kugel keine Naht und keine verzerrten Pole.
// Im Vertex-Shader muss mit SAMPLE_TEXTURE2D_LOD (Mip 0) gelesen werden.
void TriplanarHeight_float(UnityTexture2D Tex, float3 Position, float3 Normal, float Tiling, out float Height)
{
    float3 w = abs(Normal);
    w = w / (w.x + w.y + w.z);

    float hx = SAMPLE_TEXTURE2D_LOD(Tex.tex, Tex.samplerstate, Position.zy * Tiling, 0).r;
    float hy = SAMPLE_TEXTURE2D_LOD(Tex.tex, Tex.samplerstate, Position.xz * Tiling, 0).r;
    float hz = SAMPLE_TEXTURE2D_LOD(Tex.tex, Tex.samplerstate, Position.xy * Tiling, 0).r;

    Height = (hx * w.x + hy * w.y + hz * w.z) - 0.5;   // -0.5 .. 0.5, grau = keine Verschiebung
}

void TriplanarHeight_half(UnityTexture2D Tex, half3 Position, half3 Normal, half Tiling, out half Height)
{
    float h;
    TriplanarHeight_float(Tex, Position, Normal, Tiling, h);
    Height = h;
}

#endif
