// Schrift auf Schildern: aus dem Schriftbild ausgeschnitten, wird von der Umgebung verdeckt und leuchtet nachts schwach.
Shader "GT/Schrift"
{
    Properties { _MainTex ("Schrift", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _GTHimmel, _GTDunst; half _GTNacht;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; float3 p : TEXCOORD1; };
            v2f vert(appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.c = v.color; o.p = mul(unity_ObjectToWorld, v.vertex).xyz; return o; }
            half4 frag(v2f i) : SV_Target
            {
                half a = tex2D(_MainTex, i.uv).a; float l = distance(i.p, _WorldSpaceCameraPos) * _GTDunst.a; half3 c = i.c.rgb * lerp(0.85, 0.9, _GTNacht);
                return half4(lerp(_GTDunst.rgb, c, exp(-l * l)), a * i.c.a);
            }
            ENDCG
        }
    }
}
