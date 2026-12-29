// Gelaende und Wiese/Kies neben der Strecke: alles in Weltkoordinaten, damit Terrain und Streckenrand nahtlos zusammenpassen.
Shader "GT/Boden"
{
    Properties
    {
        _WieseA ("Wiese", 2D) = "grey" {} _WieseN ("Wiese N", 2D) = "grey" {}
        _WaldA ("Waldboden", 2D) = "grey" {} _WaldN ("Waldboden N", 2D) = "grey" {}
        _FelsA ("Fels", 2D) = "grey" {} _FelsN ("Fels N", 2D) = "grey" {}
        _KiesA ("Kies", 2D) = "grey" {} _KiesN ("Kies N", 2D) = "grey" {}
        _Kies ("nur Kies", Float) = 0
        _Ton ("Wiesenton", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface surf GT vertex:vert finalcolor:dunst nofog noforwardadd nolightmap nodynlightmap nometa nolppv
        #pragma target 3.5
        #include "GTLicht.cginc"
        sampler2D _WieseA, _WieseN, _WaldA, _WaldN, _FelsA, _FelsN, _KiesA, _KiesN; half _Kies; half4 _Ton;
        struct Input { float3 worldPos; float3 wn; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.wn = UnityObjectToWorldNormal(v.normal);
            v.tangent = float4(normalize(cross(v.normal, float3(0, 0, 1))), -1);
        }
        void dunst(Input IN, SurfaceOutputGT o, inout fixed4 c) { c.rgb = GTDunst(c.rgb, IN.worldPos); }
        void surf(Input IN, inout SurfaceOutputGT o)
        {
            float3 p = IN.worldPos; float2 q = p.xz; float dist = distance(p, _WorldSpaceCameraPos);
            half nah = saturate(1 - dist / 90);
            half4 a, n;
            half n1 = tex2D(_GTWetter, q / 95).r, n2 = tex2D(_GTWetter, q.yx / 410 + 0.3).r;
            if (_Kies > 0.5)
            {
                // Steine mit Tiefe: Verschiebung mit dem Blick, nur nah
                float3 wv = normalize(_WorldSpaceCameraPos - p); float2 k = q + wv.xz / (abs(wv.y) + 0.35) * 0.05 * saturate(1.3 - dist / 20) * (tex2D(_KiesN, q / 2.6).a - 0.6);
                a = tex2D(_KiesA, k / 2.6); n = tex2D(_KiesN, k / 2.6);
                a.rgb *= 0.8 + 0.4 * n1;
                // geharkte Rillen
                n.x += 0.10 * sin(dot(q, float2(0.8, 0.6)) * 9) * nah;
            }
            else
            {
                half4 k = tex2D(_GTKarte, saturate(GTuv(p)));
                float2 far = float2(q.x * 0.8 - q.y * 0.6, q.x * 0.6 + q.y * 0.8) / 13;
                half fernMix = saturate(dist / 60) * 0.55 + 0.25;
                a = lerp(tex2D(_WieseA, q / 3.2), tex2D(_WieseA, far), fernMix); n = tex2D(_WieseN, q / 3.2);
                // Ton: feucht dunkel ... trocken gelblich, am Rand gemaehte Bahnen
                half trocken = saturate(n1 * 0.9 + n2 * 0.9 - 0.62);
                a.rgb *= lerp(half3(0.62, 0.74, 0.62), half3(1.25, 1.05, 0.72), trocken) * _Ton.rgb * 1.15;
                half bahn = smoothstep(-0.12, 0.12, sin(k.g * 1.6));
                a.rgb *= lerp(1, 0.84 + 0.3 * bahn, saturate(1.4 - k.g / 12) * step(0, k.g));
                half wald = smoothstep(0.12, 0.5, k.a + (n1 - 0.5) * 0.5);
                half steil = smoothstep(0.90, 0.80, IN.wn.y + (n1 - 0.5) * 0.08);
                half4 a2 = tex2D(_WaldA, q / 3.7), m2 = tex2D(_WaldN, q / 3.7);
                wald = saturate((wald - 0.5) * 2.5 + 0.5 + (m2.a - n.a) * 0.7 * step(0.02, wald));
                a = lerp(a, a2, wald); n = lerp(n, m2, wald);
                UNITY_BRANCH if (steil > 0.01)
                {
                    float2 f = float2(dot(q, normalize(IN.wn.zx * float2(1, -1) + 1e-4)), p.y) / 5;
                    a2 = tex2Dlod(_FelsA, float4(f, 0, 2 + dist / 60)); m2 = tex2Dlod(_FelsN, float4(f, 0, 1 + dist / 60));
                    a = lerp(a, a2, steil); n = lerp(n, m2, steil);
                }
            }
            o.Albedo = a.rgb; o.Smoothness = (1 - a.a) * 0.8; o.Metallic = 0;
            half2 xy = (n.xy * 2 - 1) * nah; o.Normal = normalize(half3(xy, 1));
            o.Occlusion = lerp(0.85, n.b, nah); o.Ort = p; o.Hoch = 0; o.Durch = 0; o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
