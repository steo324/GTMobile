// Scheinwerfer unter Klarglas, liegt genau auf dem Glas des Modells. Alles dahinter ist gerechnet und verschiebt sich mit dem Blick:
// _Stil 0 modern: dunkles Gehaeuse, zwei Linsen in Chromringen, Leiste fuers Tagfahrlicht; _Stil 1 klassisch: runder Spiegel mit Birne, geriffeltes Glas.
Shader "GT/Scheinwerfer"
{
    Properties
    {
        _Halb ("Halbe Groesse", Vector) = (0.12,0.06,0,0) _Stil ("Stil", Float) = 0
        _An ("Licht", Float) = 0 _Tag ("Tagfahrlicht", Float) = 0.5 _Kaputt ("Kaputt links, rechts", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+14" "RenderType"="Transparent" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Back Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "GTSpiegel.cginc"
            float4 _Halb, _Kaputt; half _Stil, _An, _Tag;
            struct a { float4 v : POSITION; float3 n : NORMAL; float3 ort : TEXCOORD1; };      // ort: Meter ab Lampenmitte (x nach aussen, y hoch), z Seite
            struct v2f { float4 pos : SV_POSITION; float3 ort : TEXCOORD0; float3 blick : TEXCOORD1; float3 wn : TEXCOORD2; float3 wv : TEXCOORD3; half dunst : TEXCOORD4; float3 ow : TEXCOORD5; };
            v2f vert(a i)
            {
                v2f o; o.pos = UnityObjectToClipPos(i.v); o.ort = i.ort; o.ow = mul(unity_ObjectToWorld, i.v).xyz; o.blick = ObjSpaceViewDir(i.v); o.blick.x *= i.ort.z; o.wn = UnityObjectToWorldNormal(i.n); o.wv = WorldSpaceViewDir(i.v);
                float l = length(o.wv) * _GTDunst.a; o.dunst = exp(-l * l * 0.5); return o;
            }
            half3 Himmel(float3 r, half stufe) { return DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, r, stufe), unity_SpecCube0_HDR); }
            half4 frag(v2f i) : SV_Target
            {
                float3 V = normalize(i.blick), WV = normalize(i.wv), N = normalize(i.wn); half nv = saturate(dot(N, WV)); half deckt = 1, ganz = 1 - (i.ort.z < 0 ? _Kaputt.x : _Kaputt.y);
                float2 schraeg = V.xy / max(abs(V.z), 0.35), p = i.ort.xy; float px = max(fwidth(p.x), fwidth(p.y)) + 1e-5; half fern = saturate(1.5 - px * 160);
                half3 c, spiegel, innen = Himmel(reflect(-WV, normalize(N + float3(0, 0.35, 0))), 3.0); half an = _An * ganz, licht = 0;
                if (_Stil < 0.5)
                {
                    // Gehaeuse 6 cm tief: dunkle Lamellen, nach unten heller
                    float2 g = p - schraeg * 0.06; half lam = smoothstep(0.25, 0.75, abs(frac(g.y / 0.012) - 0.5) * 2); c = lerp(0.012, 0.035 + 0.10 * innen, lerp(0.5, lam, fern) * 0.55);
                    float R = min(_Halb.y * 0.74, _Halb.x * 0.40), ab = max(R * 1.12, _Halb.x * 0.44);
                    float2 q = p - schraeg * 0.035; q.x = abs(q.x) - ab; float r = length(q) / R, pr = px / R;
                    half ring = smoothstep(1.02 + pr, 1.0, r) * smoothstep(0.76, 0.76 + pr + 0.02, r), linse = smoothstep(0.78 + pr, 0.76, r);
                    c = lerp(c, innen * (0.45 + 0.75 * saturate(0.5 + 0.5 * q.y / R)) + 0.02, ring);
                    // Linse: Kugel, die den Himmel auf dem Kopf zeigt; eingeschaltet mit scharfer Hell-dunkel-Grenze
                    float2 k = q / R / 0.78; float3 kn = normalize(float3(k * 0.9, sqrt(max(0.05, 1 - dot(k, k) * 0.8)))); half3 kopf = Himmel(normalize(-WV + float3(0, -1.5 * kn.y, 0) + UNITY_MATRIX_V[0].xyz * kn.x), 2.5);
                    c = lerp(c, 0.015 + kopf * 0.42 * (0.35 + 0.65 * dot(k, k)), linse);
                    half kern = exp(-dot(k * float2(0.8, 1.5), k * float2(0.8, 1.5)) * 1.6) * smoothstep(0.35, 0.05, k.y); licht = linse * (0.55 + 3.2 * kern) + ring * 0.35 + 0.10 * exp(-max(0, r - 1) * 2.5);
                    // Tagfahrlicht: Lichtleiter am unteren Rand, aussen hochgezogen
                    float2 h = (p - schraeg * 0.012) / _Halb.xy; float bahn = -0.80 + 0.55 * smoothstep(0.55, 1.15, h.x) * 2, dl = abs(h.y - bahn) * _Halb.y; half leiste = smoothstep(0.0058 + px, 0.0042, dl) * smoothstep(1.35, 1.2, abs(h.x)), hof = exp(-dl * 60) * 0.18;
                    c = lerp(c, 0.30, leiste * 0.6); c += half3(0.90, 0.96, 1.0) * ((leiste * 2.0 + hof) * ganz * max(_Tag, _An * 0.9));
                }
                else if (_Stil > 1.5)
                {
                    // LED-Block der Prototypen: jede Leiste ist ein Raster kleiner Kammern
                    float2 g = p / 0.026, z = abs(frac(g) - 0.5) * 2; half steg = lerp(0.72, smoothstep(0.97, 0.72, max(z.x, z.y)), fern), punkt = lerp(0.45, exp(-dot(z, z) * 2.2), fern);
                    c = 0.03 + innen * (0.10 + 0.30 * steg); licht = steg * (0.75 + 2.4 * punkt) + 0.10; c += half3(0.90, 0.96, 1.0) * (0.4 * steg * ganz * _Tag);
                }
                else
                {
                    // Spiegel: Hohlkugel mit Facetten; Riffelung im Glas bricht den Blick seitlich
                    half rif = sin(p.x / 0.0075 * 3.14159) * fern; float2 q = p - schraeg * 0.05 + float2(rif * 0.006, 0); float R = min(_Halb.x, _Halb.y) * 1.08, r = length(q) / R; float w = atan2(q.y, q.x);
                    half fac = lerp(1, 0.80 + 0.30 * abs(frac(w * 24 / 6.28318) - 0.5) * 2, fern * saturate(r * 2));
                    half3 sp = Himmel(normalize(reflect(-WV, normalize(N - float3(0, q.y / R, 0) * 0.9 - UNITY_MATRIX_V[0].xyz * (q.x / R * 0.9)))), 2.0); half topf = smoothstep(1.03 + px / R, 1.0, r); deckt = topf;      // ringsum bleibt das Modell sichtbar
                    c = lerp(0.03 + innen * 0.12, sp * 0.62 * fac * (0.45 + 0.55 * r) + 0.02, topf); half birne = smoothstep(0.23, 0.19, r); c = lerp(c, 0.10 + sp * 0.35, birne);
                    licht = topf * (0.75 * fac + 2.6 * exp(-r * r * 9)) * (0.85 + 0.25 * rif) + 0.12; c *= 0.90 + 0.10 * rif;
                }
                c += half3(1.0, 0.94, 0.82) * (licht * an * (0.35 + 0.65 * nv));
                // Zersprungenes Glas
                if (ganz < 0.5) { float2 z = p - _Halb.xy * float2(0.2, 0.1); half w2 = abs(frac(atan2(z.y, z.x) * 1.75 + sin(length(z) * 90) * 0.12) - 0.5) * 2, l = length(z); half riss = smoothstep(0.90, 0.97, w2) + smoothstep(0.90, 0.98, abs(frac(l * 38 + w2 * 0.4) - 0.5) * 2) * 0.6; c = lerp(c * 0.45, 0.45, saturate(riss) * 0.55); }
                // Klarglas: Fresnel-Spiegelung und Sonnenglanz
                spiegel = GTSpiegel(i.ow, reflect(-WV, N), 0.03); half f = 0.05 + 0.85 * pow(1 - nv, 5); float3 H = normalize(WV + _GTSonne.xyz); c = c * (1 - f) + spiegel * f * lerp(0.4, 1, ganz) + (_GTNacht > 0.5 ? 0 : 1) * pow(saturate(dot(N, H)), 600) * 3 * ganz;
                return half4(lerp(_GTDunst.rgb, c, i.dunst) * deckt, deckt);
            }
            ENDCG
        }
    }
}
