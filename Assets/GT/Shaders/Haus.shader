// Stadt: Fassaden mit Fenstern aus dem Shader (Raeume dahinter per Strahl gerechnet, nachts leuchten sie), Beton, Gehweg, Leuchtflaechen.
// uv = Meter entlang der Wand / Hoehe ueber der Strasse, uv2 = Zufall des Hauses, Art:
// 0 Putz mit Fenstern, 1 Glasturm, 2 Fensterbaender, 3 Ziegel, 4 Beton, 5 Flachdach, 6 Gehweg, 7 Markierung, 8 Lampe, 9 Schild, 10 Blinklicht, 11 Tunnelwand, 12 Werbung (uv im Bandenbild)
Shader "GT/Haus"
{
    Properties { _A ("Beton", 2D) = "grey" {} _N ("Beton N", 2D) = "grey" {} _B ("Werbebanden", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf GT vertex:vert finalcolor:dunst nofog noforwardadd nolightmap nodynlightmap nometa nolppv
        #pragma target 3.5
        #include "GTLicht.cginc"
        sampler2D _A, _N, _B; float _GTRaum;
        struct Input { float3 worldPos; float3 viewDir; float2 m; half2 s; half4 color : COLOR; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.m = v.texcoord.xy; o.s = v.texcoord1.xy; }
        void dunst(Input IN, SurfaceOutputGT o, inout fixed4 c) { c.rgb = GTDunst(c.rgb, IN.worldPos); }
        float h2(float2 p) { p = frac(p * float2(0.1031, 0.1137)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 7.13); }
        // weiche Rechteckmaske 0..1
        half Feld(float2 f, float4 r, float2 w) { float2 a = smoothstep(r.xy - w, r.xy + w, f) * (1 - smoothstep(r.zw - w, r.zw + w, f)); return a.x * a.y; }
        // Raum hinter der Scheibe: Strahl gegen Waende, Boden, Decke, Rueckwand
        half3 Raum(float2 p, float2 g, float tief, float3 v, float z, out half decke)
        {
            float3 d = float3(-v.xy, max(v.z, 0.05)); float3 t = (float3(d.x > 0 ? g.x : 0, d.y > 0 ? g.y : 0, tief) - float3(p, 0)) / (abs(d) < 1e-4 ? 1e-4 : d);
            float k = min(t.x, min(t.y, t.z)); float3 q = float3(p, 0) + d * k; decke = step(t.y, min(t.x, t.z)) * step(0, d.y);
            half3 wand = lerp(half3(0.62, 0.55, 0.44), half3(0.50, 0.55, 0.60), frac(z * 7.3)); half boden = step(t.y, min(t.x, t.z)) * step(d.y, 0);
            half3 c = lerp(wand, half3(0.24, 0.17, 0.11), boden); c = lerp(c, 0.85, decke);
            // Moebel und Bilder an der Rueckwand
            half rueck = step(t.z, min(t.x, t.y)); c *= lerp(1, 0.45 + 0.55 * step(0.32 + 0.3 * frac(z * 3.1), frac(q.x / g.x * 1.7 + z * 5)) , rueck * step(q.y, g.y * (0.25 + 0.4 * frac(z * 11)))); 
            return c * (1 - 0.55 * q.z / tief);
        }
        void surf(Input IN, inout SurfaceOutputGT o)
        {
            float2 m = IN.m; int art = (int)(IN.s.y + 0.5); float saat = floor(IN.s.x + 0.5); float dist = distance(IN.worldPos, _WorldSpaceCameraPos); half nah = saturate(1.2 - dist / 90);
            half4 a = tex2D(_A, m / 3.1), n = tex2D(_N, m / 3.1); half g1 = tex2D(_GTWetter, IN.worldPos.xz / 61 + IN.worldPos.y / 47).r;
            half3 c = IN.color.rgb * (0.55 + 1.6 * a.g) * (0.82 + 0.36 * g1); half r = 0.86, me = 0; half2 xy = (n.xy * 2 - 1) * 0.6; half3 em = 0; half occ = 1; float hoch = max(0, IN.worldPos.y - 10);
            float2 mx = ddx(m), my = ddy(m), fw = abs(mx) + abs(my) + 1e-4;
            UNITY_BRANCH if (art < 4)
            {
                float2 g = art == 0 ? float2(3.1, 3.3) : art == 1 ? float2(1.7, 3.6) : art == 2 ? float2(5.2, 3.3) : float2(2.7, 3.3); float4 re = art == 0 ? float4(0.24, 0.27, 0.76, 0.82) : art == 1 ? float4(0.035, 0.10, 0.965, 0.95) : art == 2 ? float4(0.02, 0.36, 0.98, 0.86) : float4(0.28, 0.25, 0.72, 0.80);
                float y = m.y; bool laden = m.y < 4.2; if (laden) { g = float2(5.4, 4.2); re = float4(0.05, 0.05, 0.95, 0.70); } else y = m.y - 4.2;
                float2 p = float2(m.x, y) / g, id = floor(p), f = p - id, w = fw / g; float z = h2(id + saat * 17.3 + (laden ? 91 : 0)); half fern = saturate(max(w.x, w.y) * 1.6 - 0.35);
                half fen = lerp(Feld(f, re, w * 0.7), (re.z - re.x) * (re.w - re.y), fern);
                // Ziegel: Fugen
                if (art == 3 && !laden) { float2 b = m / float2(0.5, 0.166); b.x += 0.5 * step(1, fmod(abs(floor(b.y)), 2)); float2 bf = abs(frac(b) - 0.5); half fuge = saturate(max(smoothstep(0.45, 0.48, bf.x), smoothstep(0.38, 0.46, bf.y))) * nah; c = lerp(c * (0.8 + 0.4 * h2(floor(b))), half3(0.42, 0.40, 0.37), fuge * 0.7); }
                // Rahmen, Fensterbank, Laibungsschatten
                half rahmen = Feld(f, re + float4(-0.04, -0.03, 0.04, 0.03), w * 0.7) * (1 - fern) - fen * (1 - fern); if (art == 0 || art == 3 || laden) c = lerp(c, laden ? half3(0.05, 0.05, 0.055) : half3(0.66, 0.65, 0.62), saturate(rahmen)); else c = lerp(c, half3(0.20, 0.21, 0.22), saturate(rahmen) * 0.7);
                c *= 1 - 0.35 * (1 - fern) * nah * smoothstep(re.y - 0.16, re.y - 0.03, f.y) * step(f.y, re.y - 0.03) * step(re.x, f.x) * step(f.x, re.z);
                // Glas
                float2 q = (f - re.xy) * g; float2 gr = (re.zw - re.xy) * g; half decke = 0; half3 raum = 0.32; float3 v = normalize(IN.viewDir);
                UNITY_BRANCH if (dist < _GTRaum) { half3 ra = Raum(clamp(q, 0, gr), gr, laden ? 6 : 3.8, v, z, decke); raum = lerp(ra, raum, saturate(dist / max(_GTRaum, 1) * 3 - 2)); }
                half an = step(laden ? 0.25 : 0.62, z) * lerp(0, 1, _GTNacht); half3 licht = lerp(half3(1.0, 0.74, 0.42), half3(0.78, 0.90, 1.0), step(0.55, frac(z * 13.7)));
                // Rollo halb heruntergelassen
                half rollo = (art == 0 || art == 3) && !laden ? step(re.w - (re.w - re.y) * frac(z * 5.7) * 0.7, f.y) * step(0.5, frac(z * 3.3)) : 0;
                half3 glas = lerp(art == 1 ? IN.color.rgb * 0.30 : half3(0.045, 0.055, 0.06), 0.40, rollo * 0.8 * (1 - fern)); half fres = pow(1 - saturate(v.z), 4);
                half3 innen = raum * (laden ? 0.11 : 0.075) * (1 - _GTNacht) * (1 - fres) * (1 - rollo) * saturate(_GTHimmel.b * 3); half3 nachtl = raum * licht * an * (0.55 + 0.9 * decke) * lerp(1, 0.45, rollo) * (laden ? 0.75 : 0.60);
                c = lerp(c, glas, fen); r = lerp(r, lerp(0.10, 0.5, rollo), fen); me = lerp(0, art == 1 ? 0.72 : 0.30, fen * (1 - rollo)); xy *= 1 - fen; em += fen * (innen + nachtl);
                // Glastuerme: jede Scheibe steht minimal anders
                if (art == 1 && !laden) xy += (float2(h2(id + 3.1), h2(id + 8.7)) - 0.5) * 0.022 * fen;
                // Ladenschild
                if (laden) { half schild = Feld(f, float4(0.08, 0.77, 0.92, 0.94), w * 0.7) * step(0.35, frac(z * 9.1)); half3 sf = saturate(0.55 + 0.55 * cos(6.2832 * (frac(z * 21.3) + half3(0, 0.33, 0.67)))); c = lerp(c, sf * 0.35, schild); em += schild * sf * (0.03 + 0.85 * _GTNacht); }
                occ = 1 - 0.25 * (1 - fen) * saturate(1 - m.y / 3);
            }
            else if (art == 5) { c = half3(0.17, 0.165, 0.16) * (0.6 + 0.9 * a.g) * (0.7 + 0.6 * g1); r = 0.95; }
            else if (art == 6)
            {
                float2 b = m / 0.9; b.x += 0.5 * step(1, fmod(abs(floor(b.y)), 2)); float2 bf = abs(frac(b) - 0.5); float2 bw = fw / 0.9; half fuge = saturate(max(smoothstep(0.48 - bw.x, 0.49, bf.x), smoothstep(0.48 - bw.y, 0.49, bf.y))) * saturate(1.3 - max(bw.x, bw.y) * 4);
                c = half3(0.33, 0.325, 0.31) * (0.6 + 1.1 * a.g) * (0.78 + 0.4 * g1) * (0.88 + 0.24 * h2(floor(b))); c *= 1 - 0.5 * fuge; r = 0.9;
            }
            else if (art == 7) { c = IN.color.rgb * (0.65 + 0.35 * saturate(1.5 - n.a)) * (0.7 + 0.5 * g1); r = 0.6; }
            else if (art == 8) { c = 0.6; em = IN.color.rgb * (0.12 + 1.6 * _GTNacht); r = 0.4; }
            else if (art == 9) { c = IN.color.rgb; r = 0.45; em = IN.color.rgb * 0.45 * _GTNacht; xy *= 0.1; }
            else if (art == 10) { c = IN.color.rgb * 0.4; em = IN.color.rgb * 1.5 * step(0.5, frac(_Time.y * 0.9)); }
            else if (art == 12) { c = tex2Dgrad(_B, m, mx, my).rgb * (0.80 + 0.25 * g1); r = 0.5; em = c * 0.42 * _GTNacht; xy = 0; }
            else if (art == 11)
            {
                // Tunnel: Fliesen, kuenstliches Licht in Wellen von Lampe zu Lampe
                float2 bf = abs(frac(m / float2(1.2, 0.6)) - 0.5); c *= 1 - 0.35 * max(smoothstep(0.47, 0.49, bf.x), smoothstep(0.46, 0.49, bf.y)) * nah; r = 0.35; occ = 0.30; hoch = 0;
                half l = 0.6 + 0.4 * cos(m.x * 6.2832 / 12); em = c * half3(1, 0.90, 0.70) * 0.42 * l;
            }
            o.Albedo = saturate(c); o.Metallic = me; o.Smoothness = 1 - r; o.Emission = em; o.Occlusion = occ; o.Normal = normalize(half3(xy * nah, 1)); o.Ort = IN.worldPos; o.Hoch = hoch; o.Durch = 0; o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
