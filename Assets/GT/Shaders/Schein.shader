// Leuchtende Lampen: Leuchtflaeche (art 0) und weicher Schein (art 1), immer zur Kamera gedreht, addierend.
Shader "GT/Schein"
{
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _GTDunst;
            struct a { float4 v : POSITION; float2 uv : TEXCOORD0; float4 mass : TEXCOORD1; half4 c : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; half art : TEXCOORD1; };
            v2f vert(a i)
            {
                v2f o; float3 p = mul(UNITY_MATRIX_V, float4(i.v.xyz, 1)).xyz; float d = length(p);
                p *= max(0.2, 1 - (0.32 + i.mass.z * 0.12) / max(d, 0.5));       // etwas zur Kamera: nicht im Blech versinken
                p.xy += i.uv * i.mass.xy; o.pos = mul(UNITY_MATRIX_P, float4(p, 1));
                o.uv = i.uv; o.art = i.mass.z; o.c = i.c; float l = d * _GTDunst.a; o.c.rgb *= exp(-l * l * 0.4); return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half r = dot(i.uv, i.uv), rand = saturate(1 - r);
                half k = lerp(smoothstep(0, 0.7, rand), rand * rand * (0.12 + 0.88 * exp(-r * 22)), i.art);
                return half4(i.c.rgb * k, 1);
            }
            ENDCG
        }
    }
}
