// Fahrbahn (0), Asphaltrand (1), Curb (2), Betonmauer (3). uv = Meter quer/laengs, uv2 = Abstand zur Ideallinie (m), Bremszone 0..1.
// Gummiabrieb liegt dort, wo wirklich gefahren wird; Rauheit: Splitt matt, Gummi und Farbe glatter.
Shader "GT/Strasse"
{
    Properties
    {
        _A ("Farbe + Rauheit", 2D) = "grey" {} _N ("Normale + AO + Hoehe", 2D) = "grey" {}
        _Art ("Art", Float) = 0
        _Halb ("halbe Breite", Float) = 6
        _Aussen ("Mauer am Oval", Float) = 0
        _F1 ("Curb Farbe 1", Color) = (0.74,0.17,0.15,1) _F2 ("Curb Farbe 2", Color) = (0.89,0.88,0.86,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf GT vertex:vert finalcolor:dunst nofog noforwardadd nolightmap nodynlightmap nometa nolppv
        #pragma target 3.5
        #include "GTLicht.cginc"
        sampler2D _A, _N; half _Art; half4 _F1, _F2; float _Halb, _Aussen;
        struct Input { float3 worldPos; float2 m; float2 l; float3 viewDir; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.m = v.texcoord.xy; o.l = v.texcoord1.xy; }
        void dunst(Input IN, SurfaceOutputGT o, inout fixed4 c) { c.rgb = GTDunst(c.rgb, IN.worldPos); }
        float h1(float x) { return frac(sin(x * 127.1) * 43758.5453); }
        void surf(Input IN, inout SurfaceOutputGT o)
        {
            float2 m = IN.m; float dist = distance(IN.worldPos, _WorldSpaceCameraPos);
            half nah = saturate(1.1 - dist / 110);
            float kachel = _Art > 1.5 ? 2.5 : 3.4;
            // Splitt mit Tiefe: die Karte verschiebt sich mit dem Blick (Hoehe in _N.a), nur nah am Auto
            float2 tief = 0; UNITY_BRANCH if (dist < 26 && _Art < 2.5) { float2 v = IN.viewDir.xy / (abs(IN.viewDir.z) + 0.35) * 0.028 * saturate(1.3 - dist / 20); tief = v * (tex2D(_N, m / kachel).a - 0.6); tief = (tief + v * (tex2D(_N, (m + tief) / kachel).a - 0.6)) * 0.5; }
            half4 a = tex2D(_A, (m + tief) / kachel), n = tex2D(_N, (m + tief) / kachel);
            half3 c = a.rgb; half r = a.a; half2 xy = (n.xy * 2 - 1);
            half g1 = tex2D(_GTWetter, m / float2(37, 83)).r, g2 = tex2D(_GTWetter, m / float2(9, 23) + 0.4).r;
            float2 fw = fwidth(m);
            if (_Art < 1.5)
            {
                c = lerp(dot(c, half3(0.3, 0.59, 0.11)).xxx, c, 0.45) * half3(1.05, 1.0, 0.94) * 2.5 * (0.72 + 0.5 * g1) * (0.88 + 0.24 * g2);
                if (_Art < 0.5)
                {
                    float x = abs(m.x);
                    // ausgebesserte Felder: dunkler, glatter, mit Vergussnaht
                    float f = floor(m.y / 47), z = h1(f);
                    float2 mitte = float2((h1(f + 3.3) - 0.5) * _Halb, (f + 0.5) * 47), hal = float2(1.0 + 1.2 * h1(f + 5.1), 3 + 9 * h1(f + 7.7));
                    float2 dq = abs(m - mitte) - hal; float dr = max(dq.x, dq.y);
                    half flick = (1 - smoothstep(-fw.x, fw.x, dr)) * step(0.55, z), naht = (1 - smoothstep(0.02, 0.03 + fw.x, abs(dr))) * step(0.55, z);
                    c *= 1 - 0.30 * flick; r -= 0.06 * flick;
                    // Laengsnaht der Fertigerbahnen
                    naht = max(naht, (1 - smoothstep(0.006, 0.012 + fw.x, abs(m.x + 0.006 * sin(m.y * 0.31)))) * 0.35 * nah);
                    // Gummi: zwei Reifenspuren um die Ideallinie, stark in Bremszonen
                    float lx = abs(IN.l.x);
                    half spur = exp(-pow((lx - 0.72) / 0.42, 2)) + 0.45 * exp(-pow(lx / 1.9, 2));
                    half streif = tex2D(_GTWetter, float2(m.x * 0.21, m.y / 260)).r;
                    half gummi = saturate(spur * (0.46 + 0.50 * IN.l.y) * (0.55 + 0.9 * streif));
                    // einzelne Bremsspuren
                    half brems = smoothstep(0.62, 0.72, tex2D(_GTWetter, float2(m.x * 0.62 + 0.13, m.y / 480 + 0.7)).r) * IN.l.y * saturate(1.6 - lx / 2.2);
                    gummi = saturate(gummi + brems * 0.6);
                    c = lerp(c, half3(0.013, 0.013, 0.014), gummi * 0.82); r = lerp(r, 0.60, gummi); xy *= 1 - 0.45 * gummi;
                    c = lerp(c, half3(0.010, 0.010, 0.011), naht * 0.55); r = lerp(r, 0.55, naht);
                    // Randlinien, an den Splittspitzen abgefahren
                    float d = abs(x - ((m.x * _Aussen > 0 ? abs(_Aussen) : _Halb) - 0.20)) - 0.075;
                    half farbe = (1 - smoothstep(-fw.x * 0.5, fw.x * 0.5 + 0.004, d)) * lerp(1, saturate(1.25 - n.a * 0.55 - g2 * 0.35), nah);
                    c = lerp(c, half3(0.74, 0.74, 0.70), farbe); r = lerp(r, 0.52, farbe); xy *= 1 - 0.5 * farbe;
                }
                else { c *= 1.18; c = lerp(c, half3(0.10, 0.09, 0.055), 0.35 * g2); }
            }
            else if (_Art < 2.5)
            {
                // Curb: Betonelemente von 1,2 m, abwechselnd lackiert, mit Querrippen; Lack an den Rippenkanten abgefahren
                float el = m.y / 1.2, fe = fwidth(el), kante = (n.a - 0.5) * 0.030 * nah;
                half wahl = smoothstep(-fe, fe, abs(frac(el * 0.5 + 0.25 + kante) - 0.5) * 2 - 0.5);
                half3 lack = lerp(_F2.rgb, _F1.rgb, wahl);
                // Rippen alle 20 cm: flacher Ruecken, steile Flanken
                float ri = m.y * 5, fr = fwidth(ri), t = frac(ri) - 0.5; half fein = nah * saturate(1.3 - fr * 1.6) * smoothstep(0.10, 0.28, m.x);
                half hoehe = 1 - smoothstep(0.20, 0.40, abs(t)), flanke = smoothstep(0.17, 0.25, abs(t)) * (1 - smoothstep(0.36, 0.44, abs(t))) * sign(t);
                half korn = tex2D(_GTWetter, m * 1.7).r, breit = tex2D(_GTWetter, m / float2(5, 11) + 0.2).r;
                half ab = saturate((0.60 - n.a) * 1.1 + (korn - 0.60) * 2.2 + (breit - 0.55) * 1.2 + 0.18 * hoehe * fein);
                c = lerp(lack, c * half3(1.0, 0.98, 0.94) * 0.95, ab * 0.70); r = lerp(0.42, 0.85, ab);
                c *= lerp(1, 0.62 + 0.42 * hoehe, fein); c *= 0.86 + 0.24 * g1; xy += float2(0, 0.85 * flanke) * fein;
                // Gummi auf der Streckenseite, Erde an der Aussenkante, Fugen zwischen den Elementen
                half gum = saturate(tex2D(_GTWetter, float2(m.x * 1.3, m.y / 9)).r * 2.2 - 0.95) * saturate(1.25 - m.x); c = lerp(c, 0.022, gum * 0.62); r = lerp(r, 0.62, gum);
                c = lerp(c, half3(0.085, 0.068, 0.042), saturate((m.x - 1.12) * 3.2 + (korn - 0.5) * 1.4) * 0.75);
                float fu = abs(frac(el + 0.5) - 0.5) * 1.2; c *= 1 - 0.75 * (1 - smoothstep(0.006, 0.010 + fw.y, fu)) * saturate(1.2 - fw.y * 14);
            }
            else
            {
                // Betonmauer: Fertigteile von 4 m, Regenspuren von oben, Gummi- und Lackstriemen
                float s = abs(frac(m.x / 4) - 0.5) * 4; half fuge = smoothstep(1.985 - fw.x, 1.99, s);
                c *= 1 - 0.7 * fuge;
                half lauf = tex2D(_GTWetter, float2(m.x / 3.1, m.y * 0.06)).r;
                c *= lerp(1, 0.62 + 0.5 * lauf, saturate(m.y * 0.8 + 0.2));
                c = lerp(c, half3(0.10, 0.11, 0.06), saturate(0.45 - m.y) * g1);
                c = lerp(c, 0.03, smoothstep(0.66, 0.74, tex2D(_GTWetter, float2(m.x / 90, m.y * 0.5 + 0.2)).r) * 0.5);
            }
            o.Albedo = c; o.Smoothness = 1 - r; o.Metallic = 0; o.Normal = normalize(half3(xy * nah, 1));
            o.Occlusion = lerp(0.95, n.b, nah); o.Ort = IN.worldPos; o.Hoch = _Art > 2.5 ? 1 : 0; o.Durch = 0; o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
