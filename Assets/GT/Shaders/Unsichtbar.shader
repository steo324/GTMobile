// Blendet einzelne Teilnetze aus (alter Innenraum, wenn der neue da ist)
Shader "GT/Unsichtbar"
{
    SubShader { Pass { ColorMask 0 ZWrite Off CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        float4 vert() : SV_POSITION { return float4(2, 2, 2, 1); }
        half4 frag() : SV_Target { return 0; }
        ENDCG } }
}
