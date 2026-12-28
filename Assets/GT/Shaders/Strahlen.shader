// 0: Sonnenkarte, Baeume aus Sicht der Sonne (Tiefe). 1: Sichtkegelraster, sammelt Sonnenlicht im Dunst entlang der Blickstrahlen.
Shader "Hidden/GT/Strahlen"
{
    Properties { _MainTex ("Textur", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4x4 _SonnenVP; float4 _GTSonne, _SonnenMitte;
            struct a { float4 v : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float t : TEXCOORD1; };
            v2f vert(a i) { v2f o; UNITY_SETUP_INSTANCE_ID(i); float3 w = mul(unity_ObjectToWorld, float4(i.v.xyz, 1)).xyz; o.pos = mul(_SonnenVP, float4(w, 1)); o.uv = i.uv; o.t = dot(w - _SonnenMitte.xyz, _GTSonne.xyz); return o; }
            float4 frag(v2f i) : SV_Target { clip(tex2D(_MainTex, i.uv).a - 0.35); return i.t; }
            ENDCG
        }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "GTLicht.cginc"
            sampler2D _SonnenKarte; float4 _SonnenMitte, _SonnenX, _SonnenY, _Pixel; float _LampDunst;    // X, Y durch halbe Kantenlaenge geteilt; _Pixel xy Zellen je Scheibe
            float4 vert(uint id : SV_VertexID) : SV_POSITION { return float4(id == 1 ? 3 : -1, id == 2 ? 3 : -1, UNITY_NEAR_CLIP_VALUE, 1); }
            float sicht(float3 p)
            {
                float3 r = p - _SonnenMitte.xyz; float2 q = float2(dot(r, _SonnenX.xyz), dot(r, _SonnenY.xyz));
                float4 karte = tex2Dlod(_GTKarte, float4(saturate(GTuv(p)), 0, 0)); float h = max(0, p.y - karte.r);
                float rand = saturate((1 - max(abs(q.x), abs(q.y))) * 8);
                float fern = lerp(tex2Dlod(_GTGI1, float4(saturate(GTuv(p)), 0, 0)).a, 1, saturate(h / 16));
                float nah = saturate((dot(r, _GTSonne.xyz) - tex2Dlod(_SonnenKarte, float4(q * 0.5 + 0.5, 0, 0)).r) * 0.7 + 1);
                return lerp(fern, nah, rand) * GTWolkenschatten(p) * exp(-h / 17);
            }
            // Nacht: gestreutes Licht je Meter aus Mond, Scheinwerferkegeln und Flutlichtmasten, nah an sechs, fern an zwei Stellen der Zelle
            float streu(float c) { return 0.13 / pow(1.30 - 1.10 * c, 1.5) + 0.13; }          // vorwaerts gerichtet (Dunst), dazu ein gleichmaessiger Anteil
            float3 nacht(float3 d, float a, float b, float mond, int n)
            {
                float3 blick = normalize(d), sum = 0; float phase = pow(saturate(dot(blick, _GTSonne.xyz) * 0.5 + 0.5), 8);
                UNITY_LOOP for (int k = 0; k < n; k++)
                {
                    float3 p = _GTStrahlOrt.xyz + d * lerp(a, b, (k + 0.5) / n);
                    UNITY_LOOP for (int i = 0; i < (int)_GTLampN.x; i++)
                    {
                        float3 v = p - _GTLampP[i].xyz; float d2 = dot(v, v), l = sqrt(d2);
                        // dicht an der Lampe ist der Kegel schmaler als eine Zelle: weich einblenden
                        sum += lerp(float3(1.0, 0.95, 0.86), float3(1.0, 0.05, 0.03), _GTLampR[i].w) * (GTKegel(i, v, 520, _GTLampR[i].w * 60 + 5, 130) * smoothstep(0.5, 8, l) / (d2 + 9) * streu(-dot(v, blick) / max(l, 0.1)));
                    }
                    UNITY_LOOP for (int j = 0; j < (int)_GTLampN.y; j++)
                    {
                        float3 v = p - _GTMastP[j].xyz; float d2 = dot(v, v), l = sqrt(d2);
                        sum += float3(1.0, 0.94, 0.80) * (smoothstep(0.72, 0.93, dot(v, _GTMastF[j].xyz) / max(l, 0.1)) * 150 / (d2 + 25) * streu(-dot(v, blick) / max(l, 0.1)));
                    }
                }
                return sum / n * _LampDunst + _GTStrahlFarbe.rgb * (mond * (0.05 + 0.6 * phase) * _GTStrahlFarbe.a);
            }
            float4 frag(float4 pos : SV_POSITION) : SV_Target
            {
                float2 t = floor(pos.xy / _Pixel.xy), uv = frac(pos.xy / _Pixel.xy) * 2 - 1; int K = (int)(t.x + t.y * STRAHL_SPALTEN);
                // X/|X|^2 kehrt die Teilung durch den Oeffnungstangens um
                float3 d = _GTStrahlZ.xyz + uv.x * _GTStrahlX.xyz / dot(_GTStrahlX.xyz, _GTStrahlX.xyz) + uv.y * _GTStrahlY.xyz / dot(_GTStrahlY.xyz, _GTStrahlY.xyz);
                float S = _GTStrahlMass.x, a = K / S, b = (K + 1) / S; a *= a * _GTStrahlMass.y; b *= b * _GTStrahlMass.y;
                float s = (sicht(_GTStrahlOrt.xyz + d * lerp(a, b, 0.25)) + sicht(_GTStrahlOrt.xyz + d * lerp(a, b, 0.75))) * 0.5;
                float weg = (b - a) * length(d);
                UNITY_BRANCH if (_GTNacht < 0.5) return s * weg * _GTStrahlFarbe.a;
                return float4(nacht(d, a, b, s, b < 45 ? 6 : 2) * weg, 1);
            }
            ENDCG
        }
        // 2: je Zelle alle Scheiben davor aufsummieren
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "GTStrahl.cginc"
            sampler2D _Zellen; float4 _Pixel;
            float4 vert(uint id : SV_VertexID) : SV_POSITION { return float4(id == 1 ? 3 : -1, id == 2 ? 3 : -1, UNITY_NEAR_CLIP_VALUE, 1); }
            float4 frag(float4 pos : SV_POSITION) : SV_Target
            {
                float2 t = floor(pos.xy / _Pixel.xy), uv = frac(pos.xy / _Pixel.xy), raster = float2(STRAHL_SPALTEN, _GTStrahlMass.x / STRAHL_SPALTEN);
                int K = (int)(t.x + t.y * STRAHL_SPALTEN); float4 sum = 0;
                for (int i = 0; i <= K; i++) sum += tex2Dlod(_Zellen, float4((float2(i % STRAHL_SPALTEN, i / STRAHL_SPALTEN) + uv) / raster, 0, 0));
                return sum;
            }
            ENDCG
        }
    }
}
