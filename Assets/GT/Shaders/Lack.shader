// Autolack mit Schaden: Kratzer aus einer Schadenskarte (5 Seiten des Autos in einer Textur, gezeichnet von CarDamage)
// und Knitterfalten / abgeplatzter Lack nach der Verformung. uv3 = Ruheposition (0..1 in den Karosseriemassen) + Knitterwert,
// uv2 = Ruhenormale: dadurch bleiben die Kratzer am Blech, auch wenn es sich verbiegt.
Shader "GT/Lack"
{
    Properties
    {
        _Color ("Farbe", Color) = (1,1,1,1)
        _Metallic ("Metallisch", Range(0,1)) = 0
        _Glossiness ("Glanz", Range(0,1)) = 0.7
        _DamageTex ("Schadenskarte", 2D) = "black" {}
        _CullMode ("Cull", Float) = 2
        _BodySize ("Karosseriemasse", Vector) = (2,1.3,4.5,0)
        _BodyMin ("Karosserie-Ecke", Vector) = (-1,0,-2.2,0)
        _Achsen ("Hinter- und Vorderachse (Anteil der Laenge)", Vector) = (0.2,0.8,0,0)
        _Heil ("Unverformt: Lage aus dem Netz", Float) = 0
        _Muster ("Sponsoren-Muster", Float) = 0
        _Farbe2 ("Farbe 2", Color) = (1,1,1,1)
        _Farbe3 ("Farbe 3", Color) = (1,1,1,1)
        _Aufkleber ("Aufkleber", 2D) = "black" {}
        _Metall ("Metallicflocken", Range(0,1)) = 0
        _Perl ("Perleffekt", Range(0,1)) = 0
        _PerlFarbe ("Farbe bei flachem Blick", Color) = (1,1,1,1)
        _KlarS ("Klarlack", Range(0,1)) = 1
        _KlarF0 ("Klarlack: Spiegelung von vorn", Range(0,1)) = 0.24
        _KlarRau ("Klarlack: Rauheit", Range(0,1)) = 0
        _Chrom ("Spiegelbild in Lackfarbe", Range(0,1)) = 0
        _Tief ("Farbtiefe am Rand", Range(0,1)) = 0
        _Carbon ("Sichtcarbon", Range(0,1)) = 0
        _Schmutz ("Staub", Range(0,1)) = 0
        _Steinschlag ("Steinschlag", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        Cull [_CullMode]
        CGPROGRAM
        #pragma surface surf Lack fullforwardshadows vertex:vert nolightmap nodynlightmap nometa
        #pragma multi_compile_local _ SPONSOR
        #pragma multi_compile_local _ LACKART
        #pragma target 3.0
        #include "GTSpiegel.cginc"
        sampler2D _DamageTex, _Aufkleber, _GTAbnutzung, _GTStoffe;      // Materialbilder: Tools/material/auftrag.md
        half _Schmutz, _Steinschlag;
        fixed4 _Color, _Farbe2, _Farbe3; half _Metallic, _Glossiness, _Heil, _Muster; float4 _BodySize, _BodyMin, _Achsen;

        half _Metall, _Perl, _KlarS, _KlarF0, _KlarRau, _Chrom, _Tief, _Carbon; fixed4 _PerlFarbe;      // Lackwahl.cs

        struct Input { float4 rest; float4 restN; float3 worldPos; };
        struct SurfaceOutputLack { fixed3 Albedo; float3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha; half Klar; float3 Ort; half4 Flocke; };      // Flocke: xyz Neigung der Flocke, w heiler Lack

        /// Grundlack wie Unitys Standard, darueber eine glatte Klarlackschicht mit eigener Spiegelung und scharfem Sonnenglanz
        inline half4 LightingLack(SurfaceOutputLack s, float3 viewDir, UnityGI gi)
        {
            float3 N = normalize(s.Normal); half nv = saturate(dot(N, viewDir)), f0 = _GTNacht > 0.5 ? 0.10 : 0.24; float rau = 0;
            #ifdef LACKART
            // Perleffekt: je flacher der Blick, desto mehr Perlfarbe; Metallic: von vorn heller, zum Rand dunkler; Candy: am Rand tiefer
            half heil = s.Flocke.w, kante = 1 - nv; rau = _KlarRau; f0 = _KlarF0 * (_GTNacht > 0.5 ? 0.42 : 1);
            s.Albedo = lerp(s.Albedo, _PerlFarbe.rgb, heil * saturate(_Perl * 1.3) * smoothstep(lerp(0.50, 0.16, _Perl), lerp(1.05, 0.74, _Perl), kante));
            s.Albedo *= lerp(1, lerp(1.22, 0.55, kante), _Metall * heil);
            s.Albedo = lerp(s.Albedo, s.Albedo * sqrt(max(s.Albedo, 1e-4)), _Tief * heil * saturate(kante * 1.6));
            half fl = heil * max(_Metall, _Perl * 0.45); s.Albedo *= 1 + s.Flocke.x * 0.26 * fl;
            #endif
            half omr; half3 spec, diff = DiffuseAndSpecularFromMetallic(s.Albedo, s.Metallic, spec, omr);
            half f = s.Klar * (f0 + (1 - f0) * pow(1 - nv, 4));      // nachts weniger, sonst frisst der schwarze Himmel die Lackfarbe
            // Form im Schatten: nach unten und dicht ueber der Strasse kommt weniger Himmelslicht an
            gi.indirect.diffuse *= lerp(0.42, 1.12, smoothstep(-0.75, 0.75, N.y)) * s.Occlusion;
            half4 c = UNITY_BRDF_PBS(diff, spec, omr, s.Smoothness, N, viewDir, gi.light, gi.indirect); c.rgb *= 1 - f;
            float nh = saturate(dot(N, normalize(gi.light.dir + viewDir))); half nl = saturate(dot(N, gi.light.dir) * 5);
            #ifdef LACKART
            c.rgb += gi.light.color * (nl * s.Klar * (0.3 + min(f, 0.4)) * (5.5 * (1 - rau) * pow(nh, lerp(1500, 60, rau)) + 0.22 * pow(nh, 80)));
            // einzelne Flocken blitzen in der Sonne
            float fh = saturate(dot(normalize(N + s.Flocke.xyz * 0.55), normalize(gi.light.dir + viewDir)));
            c.rgb += gi.light.color * (lerp(s.Albedo, _PerlFarbe.rgb, _Perl * 0.6) + 0.05) * (nl * fl * 1.5 * pow(fh, 36));
            #else
            c.rgb += gi.light.color * (nl * s.Klar * (0.3 + f) * (5.5 * pow(nh, 1500) + 0.22 * pow(nh, 80)));
            #endif
            #ifdef UNITY_PASS_FORWARDBASE
            UNITY_BRANCH if (s.Klar > 0.02)             {
                // Spiegelbild mit mehr Kontrast: helle Wolken und dunkler Waldrand zeichnen sich ab, ohne die Lackfarbe auszubleichen; flach gesehen farblos, von vorn leicht in Lackfarbe
                float3 sp = GTSpiegel(s.Ort, reflect(-viewDir, N), rau); float l = dot(sp, float3(0.3, 0.59, 0.11)); sp *= lerp(0.55, 1.30, saturate(l * 1.3));
                float m = max(max(s.Albedo.r, s.Albedo.g), max(s.Albedo.b, 0.05)); float3 ton = lerp(lerp(float3(1, 1, 1), s.Albedo / m, 0.45), 1, saturate(f * 1.6 - 0.4));
                #ifdef LACKART
                ton = lerp(ton, s.Albedo * 1.05 + 0.02, _Chrom);
                #endif
                c.rgb += sp * ton * f * 1.35;
            }
            #endif
            c.a = 1; return c;
        }
        inline void LightingLack_GI(SurfaceOutputLack s, UnityGIInput data, inout UnityGI gi)
        {
            Unity_GlossyEnvironmentData g = UnityGlossyEnvironmentSetup(s.Smoothness, data.worldViewDir, s.Normal, lerp(unity_ColorSpaceDielectricSpec.rgb, s.Albedo, s.Metallic));
            gi = UnityGlobalIllumination(data, 1, s.Normal, g);
        }

        static const float3 Ref = float3(0.30, -0.90, 0.31);

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.rest = _Heil > 0.5 ? float4((v.vertex.xyz - _BodyMin.xyz) / _BodySize.xyz, 0) : v.texcoord3;
            o.restN = float4(_Heil > 0.5 ? v.normal : v.texcoord2.xyz, v.texcoord1.x);      // w: Maske aus MaskenBau, + Kante, - Ecke
            v.tangent = float4(normalize(cross(v.normal, Ref) + 1e-5), 1);
        }

        float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float noise(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + 1), f.x), f.y), f.z);
        }

        // gleiche Aufteilung wie CarDamage.MapUV
        float2 MapUV(float3 r, float3 n)
        {
            float3 a = abs(n); r = clamp(r, 0.01, 0.99);
            if (a.y > max(a.x, a.z)) return float2(r.z, 0.4 + r.x * 0.4);
            if (a.x > a.z) return float2(r.z, (n.x < 0 ? 0.0 : 0.2) + r.y * 0.2);
            return float2((n.z > 0 ? 0.0 : 0.5) + r.x * 0.5, 0.8 + r.y * 0.2);
        }

        #ifdef SPONSOR
        half An(float d) { return saturate(0.5 - d / max(fwidth(d), 1e-4)); }      // 1 wo d < 0, mit weicher Kante
        /// Farbflaechen in Metern: x Abstand zur Mitte, y Hoehe, z ab Heck
        half3 Muster(half3 c, float3 r)
        {
            float x = abs(r.x - 0.5) * _BodySize.x, y = r.y * _BodySize.y, z = r.z * _BodySize.z, L = _BodySize.z;
            if (_Muster < 1.5)
            {
                float d = z - 0.40 * L - (y - 0.5) * 0.9;
                c = lerp(c, _Farbe3.rgb, An(d - 0.17) * (1 - An(d - 0.10))); return lerp(c, _Farbe2.rgb, An(d));
            }
            if (_Muster < 2.5)
            {
                half s = An(abs(x - 0.17) - 0.11), f = An(abs(x - 0.335) - 0.02), u = An(y - 0.24 * _BodySize.y);
                return lerp(lerp(lerp(c, _Farbe2.rgb, u), _Farbe3.rgb, f), _Farbe2.rgb, s);
            }
            if (_Muster < 3.5)
            {
                float d = y - (0.36 - 0.10 * r.z) * _BodySize.y;
                return lerp(lerp(c, _Farbe3.rgb, An(d - 0.045)), _Farbe2.rgb, An(d));
            }
            if (_Muster < 4.5)
            {
                float d = y - _BodySize.y * (0.10 + 0.95 * pow(saturate(1 - r.z), 1.7));
                return lerp(lerp(c, _Farbe3.rgb, An(d - 0.05)), _Farbe2.rgb, An(d));
            }
            if (_Muster < 5.5)
            {
                float t = z + max(x - 0.3, 0) * 0.5 + abs(y - 0.55) * 0.9, k = t / 0.42; half drin = An(t - 0.52 * L);
                half a = An(abs(frac(k) - 0.5) - 0.25);
                return lerp(c, fmod(floor(k), 2) < 0.5 ? _Farbe2.rgb : _Farbe3.rgb, a * drin);
            }
            float3 q = floor(float3(r.x * _BodySize.x, y, z) / 0.13); float h = hash(q + 11.3), g = saturate(1.05 - r.z * 1.5);
            return h < g * 0.75 ? _Farbe2.rgb : h > 1 - g * 0.25 ? _Farbe3.rgb : c;
        }
        half4 Aufkleber(float3 r, float3 n)
        {
            // Raeder liegen auf dem Aufkleberbogen bei 0,15 und 0,85: so sitzen Nummer und Schrift bei jedem Auto zwischen den Radkaesten
            float z = r.z < _Achsen.x ? r.z / _Achsen.x * 0.15 : r.z > _Achsen.y ? 1 - (1 - r.z) / (1 - _Achsen.y) * 0.15 : 0.15 + (r.z - _Achsen.x) / (_Achsen.y - _Achsen.x) * 0.70;
            // beide Seiten lesbar: links laeuft die Schrift von vorn nach hinten, rechts von hinten nach vorn
            half4 s = tex2D(_Aufkleber, float2(n.x < 0 ? 1 - z : z, 0.51172 + clamp(r.y, 0.005, 0.995) * 0.48828));
            half4 o = tex2D(_Aufkleber, float2(r.z, clamp(1 - r.x, 0.005, 0.995) * 0.51172));
            float3 a = abs(n); half4 k = a.y > max(a.x, a.z) ? o * (n.y > 0) : a.x > a.z ? s * (n.x * (r.x - 0.5) > 0) : 0;
            return k * (r.z > 0.005 && r.z < 0.995);
        }
        #endif

        #ifdef LACKART
        float3 Zufall3(float3 p) { return float3(hash(p + 0.5), hash(p + 17.5), hash(p + 41.5)) * 2 - 1; }
        /// Flocken in Karosseriekoordinaten, immer etwa so gross wie ein Bildpunkt: funkeln aus jeder Entfernung, ohne zu flimmern
        float3 Flocken(float3 p)
        {
            float st = log2(max(length(fwidth(p)) * 0.55, 0.0005)), g = exp2(floor(st));
            return lerp(Zufall3(floor(p / g)), Zufall3(floor(p / (g * 2))), frac(st));
        }
        /// Koeper-Gewebe 2x2: x Helligkeit der Faser
        half Gewebe(float3 p, float3 n)
        {
            float3 a = abs(n); float2 q = (a.y > max(a.x, a.z) ? p.xz : a.x > a.z ? p.zy : p.xy) / 0.014, i = floor(q), f = frac(q); float w = max(fwidth(q.x), fwidth(q.y));
            float d = i.x + i.y; bool kette = d - 4 * floor(d / 4) < 1.5; float r = kette ? f.x : f.y;
            return lerp((kette ? 1.0 : 0.42) * (0.45 + 0.75 * sin(r * 3.14159)), 0.64, saturate(w * 1.6 - 0.35));
        }
        #endif

        void surf (Input IN, inout SurfaceOutputLack o)
        {
            float3 pos = IN.rest.xyz * _BodySize.xyz;
            float crumple = saturate(IN.rest.w);
            half3 col = _Color.rgb; half metal = _Metallic, gloss = _Glossiness;
            #ifdef SPONSOR
            col = Muster(col, IN.rest.xyz);
            half4 kl = Aufkleber(IN.rest.xyz, IN.restN.xyz); col = lerp(col, kl.rgb, kl.a); metal *= 0.4 * (1 - kl.a);
            #endif
            #ifdef LACKART
            half lackteil = 1;
            #ifdef SPONSOR
            lackteil = 1 - kl.a;
            #endif
            UNITY_BRANCH if (_Carbon > 0.5) col = lerp(col, (col * 0.55 + 0.012) * Gewebe(pos, IN.restN.xyz), lackteil);
            #endif
            float2 uv = MapUV(IN.rest.xyz, IN.restN.xyz);
            half2 d = tex2Dlod(_DamageTex, float4(uv, 0, 0)).rg;
            d *= IN.restN.y > -0.5;

            // matt gescheuert, dann Grundierung, dann blankes Blech
            half bare = 0, primer = 0, scuff = 0, staub = 0, stahl = 0.6, stahlGlanz = 0.5;
            float3 px = ddx(pos), py = ddy(pos), an = abs(IN.restN.xyz);
            UNITY_BRANCH if (crumple > 0.02 || d.r + d.g > 0.01 || _Schmutz + _Steinschlag > 0.005)
            {
                // Materialbilder in echter Groesse, von der Seite gelegt, in die das Blech zeigt; v laeuft an den Flanken nach oben
                float2 q, qx, qy; if (an.y > max(an.x, an.z)) { q = pos.xz; qx = px.xz; qy = py.xz; } else if (an.x > an.z) { q = pos.zy; qx = px.zy; qy = py.zy; } else { q = pos.xy; qx = px.xy; qy = py.xy; }
                half2 a1 = tex2Dgrad(_GTAbnutzung, q * 2, qx * 2, qy * 2).rg; half2 a2 = tex2Dgrad(_GTAbnutzung, q * 0.8 + 0.37, qx * 0.8, qy * 0.8).ba;
                half kante = saturate(IN.restN.w), ecke = saturate(-IN.restN.w);
                // Lack platzt fleckenweise ab: grosse Inseln, Raender fein ausgefranst
                half flake = crumple > 0.25 ? (0.5 + (a2.x - 0.5) * 0.62) * 0.75 + a1.x * 0.33 + (crumple - 1) * 0.35 + kante * 0.05 : 0;
                half riss = d.r > 0.05 ? d.r + (a1.x - 0.45) * 0.30 : 0;
                // Steinschlag: Nase, Haubenkante und Radlaeufe zuerst, einzelne Kanten bleiben heil
                half vorn = saturate(IN.restN.z * 1.3) * smoothstep(0.85, 0.25, IN.rest.y), grenze = max(0.805, 1.0 - _Steinschlag * (0.03 + 0.48 * vorn + 0.26 * kante * a2.x));      // unter 0,8 kaemen ganze Flecken statt einzelner Treffer
                half stein = _Steinschlag > 0.005 ? smoothstep(grenze, grenze + 0.02, a1.x) : 0, tief = _Steinschlag > 0.005 ? smoothstep(grenze + 0.07, grenze + 0.09, a1.x) : 0;
                bare = max(max(smoothstep(0.55, 0.75, riss), smoothstep(0.79, 0.81, flake)), tief);
                primer = max(max(smoothstep(0.22, 0.42, riss), smoothstep(0.75, 0.765, flake)), stein);
                scuff = saturate(d.g + crumple * 0.22 + a1.y * (_Steinschlag * 0.45 + d.g * 0.5));
                UNITY_BRANCH if (bare > 0.01) { half2 s = tex2Dgrad(_GTStoffe, q * 2, qx * 2, qy * 2).rg; stahl = s.x; stahlGlanz = s.y; }
                // Staub: unten, hinten und in Ecken, in Flecken; hoechstens drei Viertel deckend, der Lack scheint durch
                half unten = smoothstep(0.62, 0.02, IN.rest.y), hinten = saturate(-IN.restN.z) * smoothstep(1.0, 0.3, IN.rest.y), seite = 1 - an.y;
                half menge = _Schmutz * (0.10 + 0.72 * unten * (0.35 + 0.65 * seite) + 0.40 * hinten + 0.45 * ecke);
                staub = menge * (0.42 + 0.62 * smoothstep(0.05, 0.95, a2.x)) * (0.80 + 0.45 * a1.x) * lerp(1, 0.80 + 0.55 * a2.y, seite * 0.8); staub = min(staub, 0.74);      // weicher Verlauf, Flecken nur als Wolken darin
            }
            col = lerp(col, col * 0.62 + 0.05, scuff * 0.8);
            gloss = lerp(gloss, 0.22, scuff * 0.85);
            col = lerp(col, half3(0.50, 0.49, 0.47), primer * 0.85);
            metal = lerp(metal, 0, primer);
            gloss = lerp(gloss, 0.2, primer);
            col = lerp(col, half3(0.70, 0.70, 0.72) * stahl, bare);
            metal = lerp(metal, 0.75, bare);
            gloss = lerp(gloss, stahlGlanz, bare);
            col = lerp(col, half3(0.235, 0.175, 0.108), staub); metal *= 1 - staub; gloss = lerp(gloss, 0.12, staub);

            // Knitterfalten
            o.Normal = float3(0, 0, 1);
            if (crumple > 0.02)
            {
                const float e = 0.012; float3 q = pos;
                #define CR(p) (noise((p) * 7) * 0.07 + abs(noise((p) * 15 + 7) - 0.5) * 0.05)
                float h = CR(q);
                float3 g = float3(CR(q + float3(e,0,0)) - h, CR(q + float3(0,e,0)) - h, CR(q + float3(0,0,e)) - h) / e;
                float3 T = normalize(cross(IN.restN.xyz, Ref) + 1e-5), B = cross(normalize(IN.restN.xyz), T);
                o.Normal = normalize(float3(-float2(dot(g, T), dot(g, B)) * crumple * 0.9, 1));
            }
            o.Albedo = col; o.Metallic = metal; o.Smoothness = min(gloss, 0.8); o.Occlusion = lerp(0.55, 1, smoothstep(0.02, 0.50, IN.rest.y)); o.Ort = IN.worldPos;
            half ganz = (1 - scuff * 0.9) * (1 - primer) * (1 - bare) * (1 - staub);
            #ifdef LACKART
            o.Klar = _KlarS * ganz; o.Flocke.w = lackteil * ganz;
            UNITY_BRANCH if (_Metall + _Perl > 0.01) o.Flocke.xyz = Flocken(pos);
            #else
            o.Klar = saturate((_Glossiness - 0.25) * 4) * ganz;
            #endif
        }
        ENDCG
    }
    FallBack "Diffuse"
}
