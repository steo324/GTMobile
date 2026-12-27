// Weicher Kontaktschatten unter dem Auto (verdecktes Himmelslicht), dunkelt nur ab.
Shader "GT/Kontakt"
{
    SubShader
    {
        Tags { "Queue"="Geometry+20" "RenderType"="Transparent" }
        Blend Zero SrcColor ZWrite Off Offset -2, -2 Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct a { float4 v : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(a i) { v2f o; UNITY_SETUP_INSTANCE_ID(i); o.pos = UnityObjectToClipPos(i.v); o.uv = i.uv * 2 - 1; return o; }
            half4 frag(v2f i) : SV_Target
            {
                float2 q = max(abs(i.uv) - float2(0.45, 0.62), 0) / float2(0.55, 0.38);
                half s = saturate(1 - length(q)); s = s * s * (3 - 2 * s);
                return 1 - 0.72 * s;
            }
            ENDCG
        }
    }
}
