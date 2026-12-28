// Instrumente: Display (_Art 0 Fahrseite, 1 Rundenseite), Rundinstrumente (2 Tacho, 3 Drehzahl, 4 Tank, 5 Temperatur), 6 Zeiger.
// Alles wird im Shader gezeichnet, die Zeichen kommen aus Zeichen.png (8x8 Felder: 0-9 A-Z . : - / % + Grad).
Shader "GT/Anzeige"
{
    Properties
    {
        _Zeichen ("Zeichen", 2D) = "black" {}
        _Art ("Art", Float) = 0
        _Seiten ("Breite durch Hoehe", Float) = 1.8
        _Max ("Endwert", Float) = 260
        _Schritt ("Schritt", Float) = 20
        _Rot ("Roter Bereich ab (Anteil)", Float) = 2
        _Akzent ("Akzent", Color) = (1,0.5,0.1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _Zeichen; float _Art, _Seiten, _Max, _Schritt, _Rot; half4 _Akzent;
            float4 _GTFahrt;     // km/h, Gang (-1 R), U/min, Hoechstdrehzahl
            float4 _GTRunde;     // Rundenzeit, beste, letzte (s, <0 keine), Tank 0..1
            float4 _GTPlatz;     // Platz, Autos, Runde, Runden
            float4 _GTLampe;     // ABS, TC greifen ein, Wassertemperatur, Nacht 0..1
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 v : TEXCOORD2; };
            v2f vert(appdata_base i) { v2f o; o.pos = UnityObjectToClipPos(i.vertex); o.uv = i.texcoord.xy; o.n = UnityObjectToWorldNormal(i.normal); o.v = WorldSpaceViewDir(i.vertex); return o; }
            // ein Zeichen: q 0..1 im Feld, id Nummer im Bogen, px = Bogenpunkte je Bildpunkt
            half Z(float2 q, float id, float lod)
            {
                if (id < 0 || q.x < 0 || q.x > 1 || q.y < 0 || q.y > 1) return 0;
                float2 f = float2(fmod(id, 8), 7 - floor(id / 8)); return tex2Dlod(_Zeichen, float4((f + clamp(q, 0.03, 0.97)) / 8, 0, lod)).r;
            }
            float Lod(float2 p, float h) { float2 d = fwidth(p) / h * 128; return max(0, log2(max(max(d.x, d.y), 1e-3)) - 0.6); }
            #define BREIT 0.60
            // Zahl rechtsbuendig ab x; st Stellen, voll = fuehrende Nullen
            half Zahl(float2 p, float2 o, float h, float wert, float st, float voll, float lod)
            {
                float2 q = (p - o) / h; float i = floor(-q.x / BREIT); if (i < 0 || i >= st || q.y < 0 || q.y > 1) return 0;
                wert = floor(max(wert, 0) + 0.001); float t = pow(10, i), z = floor(fmod(floor(wert / t + 0.0005), 10) + 0.5); if (voll < 0.5 && i > 0 && wert < t) return 0;
                return Z(float2(q.x + (i + 1) * BREIT + (1 - BREIT) * 0.5, q.y), z, lod);
            }
            // bis zu 5 Buchstaben linksbuendig
            half Text(float2 p, float2 o, float h, float4 a, float e, float lod)
            {
                float2 q = (p - o) / h; float i = floor(q.x / 0.70); if (i < 0 || i > 4 || q.y < 0 || q.y > 1) return 0;
                float id = i < 0.5 ? a.x : i < 1.5 ? a.y : i < 2.5 ? a.z : i < 3.5 ? a.w : e; return Z(float2(q.x - i * 0.70 + 0.15, q.y), id, lod);
            }
            half Zeit(float2 p, float2 o, float h, float s, float lod)     // m:ss.z, rechtsbuendig
            {
                if (s < 0) return Text(p, o - float2(h * 2.6, 0), h, float4(38, 37, 38, 38), 36, lod);
                float m = floor(s / 60), r = s - m * 60;
                half c = Zahl(p, o, h, floor(frac(r) * 10), 1, 1, lod); c += Z((p - o) / h + float2(BREIT + 0.65, 0), 36, lod);
                c += Zahl(p, o - float2(h * (BREIT + 0.30), 0), h, floor(r), 2, 1, lod); c += Z((p - o) / h + float2(3 * BREIT + 0.95, 0), 37, lod);
                return c + Zahl(p, o - float2(h * (3 * BREIT + 0.60), 0), h, m, 2, 0, lod);
            }
            half Kasten(float2 p, float2 a, float2 b, float r) { float2 c = (a + b) * 0.5, h = (b - a) * 0.5 - r, d = abs(p - c) - h; float s = length(max(d, 0)) + min(max(d.x, d.y), 0) - r; return saturate(0.5 - s / max(fwidth(p.y), 1e-4)); }
            half3 Schirm(float2 uv)
            {
                float2 p = float2(uv.x * _Seiten, uv.y); float W = _Seiten, l1 = Lod(p, 0.13), l2 = Lod(p, 0.26), l3 = Lod(p, 0.52);
                half3 grau = half3(0.42, 0.47, 0.52), weiss = half3(0.92, 0.96, 1), c = half3(0.010, 0.012, 0.016);
                float dreh = _GTFahrt.z / _GTFahrt.w;
                if (_Art < 0.5)
                {
                    // Schaltlichter
                    float n = 14, i = floor(uv.x * n), an = step((i + 0.5) / n, saturate((dreh - 0.45) / 0.50)); half3 f = i < 6 ? half3(0.05, 0.9, 0.12) : i < 10 ? half3(1, 0.55, 0.02) : half3(1, 0.05, 0.03);
                    if (dreh > 0.955) { f = half3(0.1, 0.25, 1); an = step(0.5, frac(_Time.y * 9)); }
                    c += f * (0.05 + an) * Kasten(float2(frac(uv.x * n), p.y), float2(0.12, 0.88), float2(0.88, 0.97), 0.03);
                    // Gang
                    c += _Akzent.rgb * 0.16 * Kasten(p, float2(W * 0.5 - 0.23, 0.24), float2(W * 0.5 + 0.23, 0.82), 0.04) ;
                    float g = _GTFahrt.y; c += weiss * Z((p - float2(W * 0.5 - 0.29, 0.24)) / 0.58, g < -0.5 ? 27 : g < 0.5 ? 23 : g, l3);
                    // Tempo
                    c += weiss * Zahl(p, float2(W * 0.5 - 0.27, 0.50), 0.27, _GTFahrt.x + 0.5, 3, 0, l2); c += grau * Text(p, float2(W * 0.5 - 0.27 - 0.30, 0.39), 0.11, float4(20, 22, 39, 17), -1, l1);
                    // Drehzahl
                    c += weiss * Zahl(p, float2(W * 0.5 - 0.27, 0.22), 0.15, floor(_GTFahrt.z / 10) * 10, 5, 0, l1); 
                    // Zeiten
                    c += grau * Text(p, float2(W * 0.5 + 0.28, 0.72), 0.10, float4(35, 14, 18, 29), -1, l1); c += weiss * Zeit(p, float2(W - 0.04, 0.55), 0.17, _GTRunde.x, l1);
                    c += grau * Text(p, float2(W * 0.5 + 0.28, 0.42), 0.10, float4(11, 14, 28, 29), -1, l1); c += half3(0.75, 0.35, 1) * Zeit(p, float2(W - 0.04, 0.25), 0.17, _GTRunde.y, l1);
                    // Fusszeile: Platz, Runde, ABS, TC
                    c += half3(0.03, 0.035, 0.045) * step(p.y, 0.19);
                    c += _Akzent.rgb * (Text(p, float2(0.05, 0.035), 0.13, float4(25, -1, -1, -1), -1, l1) + Zahl(p, float2(0.05 + 0.27, 0.035), 0.13, _GTPlatz.x, 2, 0, l1)); c += grau * (Z((p - float2(0.315, 0.035)) / 0.13, 39, l1) + Zahl(p, float2(0.57, 0.035), 0.13, _GTPlatz.y, 2, 0, l1));
                    c += grau * Text(p, float2(W * 0.5 - 0.24, 0.035), 0.13, float4(27, -1, -1, -1), -1, l1); c += weiss * Zahl(p, float2(W * 0.5 + 0.04, 0.035), 0.13, _GTPlatz.z, 2, 0, l1);
                    half ab = Kasten(p, float2(W - 0.66, 0.025), float2(W - 0.36, 0.165), 0.02), tc = Kasten(p, float2(W - 0.32, 0.025), float2(W - 0.05, 0.165), 0.02);
                    c = lerp(c, lerp(half3(0.02, 0.10, 0.04), half3(1, 0.55, 0.02), _GTLampe.x), ab); c = lerp(c, lerp(half3(0.02, 0.10, 0.04), half3(1, 0.55, 0.02), _GTLampe.y), tc);
                    c += weiss * (Text(p, float2(W - 0.63, 0.045), 0.10, float4(10, 11, 28, -1), -1, l1) + Text(p, float2(W - 0.265, 0.045), 0.10, float4(29, 12, -1, -1), -1, l1));
                    return c;
                }
                // Rundenseite
                c += _Akzent.rgb * 0.5 * Kasten(p, float2(0.05, 0.865), float2(W - 0.05, 0.88), 0.004);
                c += _Akzent.rgb * Text(p, float2(0.07, 0.68), 0.15, float4(27, 30, 23, 13), 14, l1); c += weiss * Zahl(p, float2(W - 0.42, 0.66), 0.20, _GTPlatz.z, 2, 0, l1);
                if (_GTPlatz.w > 0) c += grau * (Z((p - float2(W - 0.43, 0.66)) / 0.20, 39, l1) + Zahl(p, float2(W - 0.06, 0.66), 0.20, _GTPlatz.w, 2, 0, l1));
                c += grau * Text(p, float2(0.07, 0.47), 0.12, float4(25, 21, 10, 29), 35, l1); c += weiss * Zahl(p, float2(W - 0.42, 0.45), 0.17, _GTPlatz.x, 2, 0, l1); c += grau * (Z((p - float2(W - 0.42, 0.45)) / 0.17, 39, l1) + Zahl(p, float2(W - 0.06, 0.45), 0.17, _GTPlatz.y, 2, 0, l1));
                c += grau * Text(p, float2(0.07, 0.27), 0.12, float4(35, 14, 18, 29), -1, l1); c += weiss * Zeit(p, float2(W - 0.06, 0.25), 0.17, _GTRunde.x, l1);
                c += grau * Text(p, float2(0.07, 0.07), 0.12, float4(11, 14, 28, 29), 14, l1); c += half3(0.75, 0.35, 1) * Zeit(p, float2(W - 0.06, 0.05), 0.17, _GTRunde.y, l1);
                return c;
            }
            half3 Uhr(float2 uv)
            {
                float2 p = uv * 2 - 1; float r = length(p), px = max(fwidth(p.x), fwidth(p.y)); float w = degrees(atan2(p.x, p.y));      // 0 oben, im Uhrzeigersinn
                half gross = _Art < 3.5, nacht = _GTLampe.w; float auf = gross ? 135 : 60, t = (w + auf) / (2 * auf);
                half3 weiss = lerp(half3(0.80, 0.82, 0.84), half3(0.95, 0.90, 0.82), nacht), c = half3(0.012, 0.012, 0.014) * (1.25 - r * 0.5), rot = half3(1, 0.06, 0.03);
                float M = gross ? _Max / _Schritt : 4, k = clamp(floor(t * M + 0.5), 0, M), dk = abs(t * M - k) / M * radians(2 * auf) * r;
                half3 f = k / M >= _Rot - 0.001 || (!gross && _Art < 4.5 && k < 0.5) ? rot : weiss;
                half s = saturate((0.020 - dk) / px + 0.5) * smoothstep(gross ? 0.76 : 0.60, (gross ? 0.76 : 0.60) + px, r) * smoothstep(0.93 + px, 0.93, r);
                if (gross) { float m = M * 5, j = clamp(floor(t * m + 0.5), 0, m), dj = abs(t * m - j) / m * radians(270) * r; s = max(s, 0.75 * saturate((0.008 - dj) / px + 0.5) * step(0.85, r) * step(r, 0.93)); }
                c += f * s; c += rot * 0.8 * step(_Rot, t) * step(t, 1) * smoothstep(0.945, 0.945 + px, r) * smoothstep(0.985 + px, 0.985, r);
                if (gross)
                {
                    float a = radians(-135 + 270 * k / M); float2 q = p - 0.60 * float2(sin(a), cos(a)); float wert = k * _Schritt, h = _Art < 2.5 ? 0.185 : 0.26, lod = Lod(p, h), st = wert > 99.5 ? 3 : wert > 9.5 ? 2 : 1;
                    if (_Art < 2.5 || true) c += f * Zahl(q, float2(st * h * 0.30, -h * 0.5), h, wert, 3, 0, lod);
                    float l = Lod(p, 0.15);
                    if (_Art < 2.5) { c += weiss * 0.7 * Text(p, float2(-0.19, -0.36), 0.14, float4(20, 22, 39, 17), -1, l); c += _Akzent.rgb * Zahl(p, float2(0.21, -0.64), 0.23, _GTFahrt.x + 0.5, 3, 0, Lod(p, 0.23)); }
                    else { c += weiss * 0.7 * Text(p, float2(-0.26, 0.24), 0.14, float4(1, 0, 0, 0), -1, l); c += weiss * 0.7 * Text(p, float2(0.12, 0.24), 0.14, float4(39, 22, -1, -1), -1, l); float g = _GTFahrt.y; c += _Akzent.rgb * Z((p - float2(-0.17, -0.70)) / 0.34, g < -0.5 ? 27 : g < 0.5 ? 23 : g, Lod(p, 0.34)); }
                }
                else
                {
                    float l = Lod(p, 0.34); bool tank = _Art < 4.5; c += weiss * Z((p - float2(-0.80, -0.22)) / 0.36, tank ? 14 : 12, l); c += weiss * Z((p - float2(0.44, -0.22)) / 0.36, tank ? 15 : 17, l);
                }
                return c;
            }
            half4 frag(v2f i) : SV_Target
            {
                half tag = 1 - _GTLampe.w; half3 c;
                if (_Art > 5.5) return half4(lerp(half3(0.85, 0.10, 0.02), half3(1.1, 0.16, 0.04), _GTLampe.w), 1);
                if (_Art < 1.5) c = Schirm(i.uv) * lerp(0.62, 1.05, tag);
                else c = Uhr(i.uv) * lerp(0.75, 0.80, tag);
                // Deckglas: leichter Himmelsschein bei flachem Blick
                half fr = pow(1 - saturate(dot(normalize(i.n), normalize(i.v))), 4); return half4(c + unity_AmbientSky.rgb * (0.02 + 0.22 * fr), 1);
            }
            ENDCG
        }
        UsePass "VertexLit/SHADOWCASTER"
    }
}
