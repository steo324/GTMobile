// Himmel mit Sonne und den volumetrischen Wolken aus GT/Wolken (zwei Zustaende, ueberblendet).
Shader "GT/Himmel"
{
    Properties { _WolkeA ("A", 2D) = "black" {} _WolkeB ("B", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "GTStrahl.cginc"
            sampler2D _WolkeA, _WolkeB, _GTWetter; float _Misch, _MitWolken; float4 _GTWolke, _GTHimmel, _GTRand, _GTDunst, _GTSonne, _SonneFarbe, _GTGrund; float _GTAbend, _GTHDR;
            struct v2f { float4 pos : SV_POSITION; float3 d : TEXCOORD0; };
            v2f vert(float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.d = v.xyz; return o; }
            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.d); float y = max(d.y, 0), cs = dot(d, _GTSonne.xyz);
                half3 zenit = half3(0.075, 0.190, 0.46), mitte = half3(0.24, 0.44, 0.74);
                UNITY_BRANCH if (_GTNacht > 0.5) { zenit = half3(0.0035, 0.0060, 0.0170); mitte = half3(0.012, 0.019, 0.040); }
                UNITY_BRANCH if (_GTAbend > 0.5) { half s = saturate(cs * 0.5 + 0.5); s *= s; zenit = half3(0.085, 0.15, 0.32); mitte = lerp(half3(0.30, 0.34, 0.47), half3(0.95, 0.50, 0.20), s); }
                half3 c = lerp(mitte, zenit, saturate(pow(y, 0.55) * 1.1));
                c = lerp(_GTDunst.rgb, c, saturate(1 - pow(1 - y, 7)));
                c += _SonneFarbe.rgb * (0.06 * pow(saturate(cs), 24) + 0.04 * pow(saturate(cs), 4));
                c += _GTAbend * _SonneFarbe.rgb * 0.28 * pow(saturate(cs), 12);
                half3 scheibe = _SonneFarbe.rgb * 6 * smoothstep(0.99985, 0.99995, cs) + _SonneFarbe.rgb * 0.5 * pow(saturate(cs), 700);
                UNITY_BRANCH if (_GTNacht > 0.5)
                {
                    // Mond und Sterne (Zufall je Zelle eines Wuerfelrasters auf der Himmelskugel)
                    scheibe = half3(1.0, 0.97, 0.88) * 1.15 * smoothstep(0.99972, 0.99978, cs) + half3(0.10, 0.12, 0.16) * pow(saturate(cs), 900) + half3(0.02, 0.025, 0.035) * pow(saturate(cs), 40);
                    float3 q = d * 150, z = floor(q), h = frac(sin(float3(dot(z, float3(127.1, 311.7, 74.7)), dot(z, float3(269.5, 183.3, 246.1)), dot(z, float3(113.5, 271.9, 124.6)))) * 43758.5453);
                    float r = length(q - z - 0.3 - 0.4 * h.yzx);
                    scheibe += lerp(half3(1.0, 0.82, 0.65), half3(0.75, 0.86, 1.0), h.y) * step(0.982, h.x) * smoothstep(0.30, 0.05, r) * (0.25 + 1.1 * h.z * h.z) * saturate(y * 5);
                }
                float2 e = d.xz / (abs(d.x) + y + abs(d.z)); e = float2(e.x + e.y, e.x - e.y) * 0.5 + 0.5;
                half4 w = lerp(tex2Dlod(_WolkeA, float4(e, 0, 0)), tex2Dlod(_WolkeB, float4(e, 0, 0)), _Misch);
                w.rgb *= 1 - _GTAbend * 0.38 * (1 - pow(saturate(cs * 0.5 + 0.5), 3));      // abends leuchten nur die Wolken zur Sonne hin
                w = lerp(half4(0, 0, 0, 1), w, _MitWolken * step(0.0, d.y));
                // Federwolken hoch ueber den Quellwolken: duenne, vom Wind gezogene Faeden, zur Sonne hin heller
                UNITY_BRANCH if (_MitWolken > 0.5 && d.y > 0.02)
                {
                    float2 q = d.xz / (d.y + 0.12) + _GTWolke.xy * 0.00002; q = float2(q.x * 0.83 + q.y * 0.56, q.y * 0.83 - q.x * 0.56);
                    half warp = tex2Dlod(_GTWetter, float4(q * 0.11, 0, 0)).r, feld = tex2Dlod(_GTWetter, float4(q * 0.07 + 0.37, 0, 0)).r;
                    half f1 = tex2Dlod(_GTWetter, float4(q.x * 0.10 + warp * 0.16, q.y * 0.62 + warp * 0.35, 0, 0)).r, f2 = tex2Dlod(_GTWetter, float4(q.x * 0.31 + warp * 0.3, q.y * 1.9 + warp * 0.5, 0, 0)).r;
                    half ci = smoothstep(0.38, 0.72, feld) * saturate(f1 * 1.5 - 0.45) * (0.55 + 0.75 * f2) * smoothstep(0.02, 0.22, d.y) * 0.55;
                    half3 cf = _GTNacht > 0.5 ? half3(0.012, 0.015, 0.022) : _SonneFarbe.rgb * (0.50 + 0.9 * pow(saturate(cs), 12)) + _GTHimmel.rgb * 0.30;
                    c = lerp(c, cf, saturate(ci)); scheibe *= 1 - 0.6 * saturate(ci);
                }
                w.rgb *= lerp(1, 0.70, _GTHDR); c = (c + scheibe * (1 + 2 * _GTHDR)) * w.a + w.rgb;
                c = lerp(c, _GTDunst.rgb, smoothstep(0.004, -0.004, d.y)); c = lerp(c, _GTGrund.rgb, smoothstep(-0.10, -0.35, d.y));
                c += GTStrahlen(_WorldSpaceCameraPos + d * 5000, _GTSonne.xyz);
                // weiche Schulter statt hartem Ausbrennen
                c = lerp(c / (1 + max(0, c - 0.62) * 0.95), c, _GTHDR);      // mit Filmkurve (Nachbild) nicht noetig
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
