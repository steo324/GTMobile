// Fensterglas: getoent, von aussen spiegeln sich Himmel, Waldrand und Haeuser (GTSpiegel), von innen bleibt die Sicht frei.
Shader "GT/Scheibe"
{
    Properties { _Color ("Toenung", Color) = (0.03,0.035,0.04,0.5) _MainTex ("Bild", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "GTSpiegel.cginc"
            fixed4 _Color; sampler2D _MainTex; float4 _MainTex_ST;
            struct v2f { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.w = mul(unity_ObjectToWorld, v.vertex).xyz; o.n = UnityObjectToWorldNormal(v.normal); o.uv = TRANSFORM_TEX(v.texcoord, _MainTex); return o; }
            half4 frag(v2f i, float seite : VFACE) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.w), N = normalize(i.n); half4 t = tex2D(_MainTex, i.uv) * _Color; half nv = dot(N, V);
                half3 grund = t.rgb * (_GTHimmel.rgb + 0.25 * _SonneFarbe.rgb * _GTNah.y);
                // Innenseite: nur ein Hauch Glanz am Rand
                if (nv < 0) { t.a *= 0.3; half f = 0.35 * pow(1 + nv, 5); half3 c = grund * t.a + _GTHimmel.rgb * f * 0.5; return half4(GTDunst(c / max(t.a, 0.02), i.w) * t.a, t.a); }
                half f = 0.075 + 0.925 * pow(1 - saturate(nv), 5); half3 s = GTSpiegel(i.w, reflect(-V, N), 0.02);
                half nh = saturate(dot(N, normalize(V + _GTSonne.xyz))); half fern = tex2Dlod(_GTGI1, float4(saturate(GTuv(i.w)), 0, 0)).a; fern = lerp(1, fern, _GTNah.z);
                half3 sonne = _SonneFarbe.rgb * (1 - _GTSpiegelW.y) * _GTNah.y * fern * (14 * pow(nh, 2200) + 0.35 * pow(nh, 90)) * (0.3 + f);
                half a = 1 - (1 - t.a) * (1 - f); half3 c = grund * t.a * (1 - f) + s * f * 1.25 + sonne;
                half3 d = GTDunst(c / a, i.w); return half4(d * a, a);
            }
            ENDCG
        }
    }
}
