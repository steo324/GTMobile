// PBR-Oberflaechen der eigenen Autos ohne Texturdateien: _Art 1 Sichtcarbon mit Klarlack, 2 Reifen (Flanke mit Ringen und Farbband, Laufflaeche mit
// Abrieb), 3 Felge (Metall mit Bremsstaub), 4 genarbter Kunststoff. Eigenschaften heissen wie bei glTFast, damit Fern-Modelle die Farben lesen koennen.
Shader "GT/Teile"
{
    Properties
    {
        baseColorFactor ("Farbe", Color) = (0.05,0.05,0.055,1)
        metallicFactor ("Metallisch", Range(0,1)) = 0
        roughnessFactor ("Rauheit", Range(0,1)) = 0.5
        _Art ("Art", Float) = 1
        _Radius ("Reifenradius", Float) = 0.35
        _Schmutz ("Staub", Range(0,1)) = 0
        _Band ("Farbband am Reifen", Color) = (0.85,0.72,0.10,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert nolightmap nodynlightmap nometa
        #pragma target 3.0
        half4 baseColorFactor, _Band; half metallicFactor, roughnessFactor; float _Art, _Radius; half _Schmutz; sampler2D _GTStoffe;      // B Gummi (0,25 m), A Kunststoff (0,15 m), Tools/material
        struct Input { float3 ort; float3 no; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.ort = v.vertex.xyz; o.no = v.normal; v.tangent = float4(normalize(cross(v.normal, float3(0.31, 0.2, 0.93))), -1); }
        float zu(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 43.7); }
        float rau2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(zu(i), zu(i + float2(1, 0)), f.x), lerp(zu(i + float2(0, 1)), zu(i + 1), f.x), f.y); }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.ort, a = abs(IN.no); float2 q = a.y > max(a.x, a.z) ? p.xz : a.x > a.z ? p.zy : p.xy; half3 c = baseColorFactor.rgb; half glatt = 1 - roughnessFactor, me = metallicFactor; float3 n = float3(0, 0, 1);
            if (_Art < 1.5)
            {
                // Koepergewebe 2x2: Kette und Schuss spiegeln verschieden, aus der Ferne gleichmaessig
                float2 g = q / 0.012, i = floor(g), f = frac(g); float w = max(fwidth(g.x), fwidth(g.y)), nah = 1 - saturate(w * 1.6 - 0.35), d = i.x + i.y; bool kette = d - 4 * floor(d / 4) < 1.5; float r = kette ? f.x : f.y;
                c = lerp(half3(0.030, 0.031, 0.034), (kette ? 0.055 : 0.016) * (0.45 + 0.75 * sin(r * 3.14159)), nah); float k = (r - 0.5) * 0.22 * nah; n = normalize(float3(kette ? k : 0, kette ? 0 : k, 1)); glatt = 0.86; me = 0.15;
            }
            else if (_Art < 2.5)
            {
                float r = length(p.yz) / _Radius, w = atan2(p.y, p.z), px = max(fwidth(r), 1e-4); half flanke = smoothstep(0.55, 0.80, a.x);
                half kn = tex2D(_GTStoffe, flanke > 0.5 ? p.zy * 4 : float2(w * _Radius, p.x) * 4).b; float korn = saturate(0.5 + (kn - 0.5) * 1.6), grob = rau2(float2(w * 9, p.x * 30)); c = lerp(half3(0.030, 0.029, 0.028) * (0.75 + 0.5 * korn), half3(0.018, 0.018, 0.019), flanke) * (0.72 + 0.56 * kn); glatt = lerp(0.18 + 0.14 * grob, 0.42, flanke);
                float ring = 1 - smoothstep(0.0022, 0.0022 + px, abs(frac(r * 22 + 0.5) - 0.5) / 22); c *= 1 - 0.35 * ring * flanke * saturate(1 - px * 90);
                float t = frac(w / 6.28318 * 3); half band = flanke * (1 - smoothstep(0.012, 0.012 + px, abs(r - 0.895))) * step(0.10, t) * step(t, 0.52); c = lerp(c, _Band.rgb, band * 0.9);
            }
            else if (_Art < 3.5)
            {
                float r = length(p.yz) / _Radius; half staub = saturate(0.35 + 0.65 * rau2(q * 90)) * smoothstep(0.70, 0.25, r) * 0.55; c = lerp(c * 1.5, half3(0.055, 0.045, 0.038), staub); me = lerp(0.85, 0.2, staub); glatt = lerp(0.74, 0.30, staub);
            }
            else { float px = saturate(1.4 - fwidth(q.x) * 900); c *= 0.8 + 0.4 * lerp(0.5, tex2D(_GTStoffe, q / 0.15).a, px); glatt *= 0.75 + 0.35 * rau2(q * 14); }
            if (_Schmutz > 0.005 && _Art > 1.5) { half st = _Schmutz * (0.06 + 0.34 * rau2(q * 22) * rau2(q * 7 + 3)) * (_Art < 2.5 ? lerp(1.5, 0.8, smoothstep(0.55, 0.80, a.x)) : 1); c = lerp(c, half3(0.235, 0.175, 0.108), st); me *= 1 - st; glatt = lerp(glatt, 0.12, st); }
            o.Albedo = c; o.Metallic = me; o.Smoothness = glatt; o.Normal = n; o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
