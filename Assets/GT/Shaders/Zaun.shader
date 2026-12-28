// Fangzaun am Oval: Maschendraht, weich ausgeblendet (keine flimmernden Kanten), Licht wie die Landschaft, auch von hinten sichtbar.
Shader "GT/Zaun"
{
    Properties { _Color ("Farbe", Color) = (0.62,0.64,0.66,1) _MainTex ("Draht (Alpha)", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "UnityPBSLighting.cginc"
            #include "AutoLight.cginc"
            #include "GTLicht.cginc"
            sampler2D _MainTex; half4 _Color;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; half3 n : TEXCOORD2; };
            v2f vert(appdata_base v)
            {
                v2f o; o.w = mul(unity_ObjectToWorld, v.vertex).xyz; o.pos = UnityWorldToClipPos(o.w); o.uv = v.texcoord.xy; o.n = UnityObjectToWorldNormal(v.normal); return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half a = tex2D(_MainTex, i.uv).a * _Color.a; half3 n = normalize(i.n);
                half3 licht = _LightColor0.rgb * (0.25 + 0.45 * abs(dot(n, _WorldSpaceLightPos0.xyz))) + lerp(_GTRand.rgb, _GTHimmel.rgb, 0.6) * 0.8 + GTLampen(i.w, n) + GTLampen(i.w, -n);
                return half4(GTDunst(_Color.rgb * licht, i.w), a);
            }
            ENDCG
        }
    }
}
