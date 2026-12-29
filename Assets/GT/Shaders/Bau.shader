// Gebaeude, Schilder, Reifenstapel, Steine: PBR mit der Beleuchtung der Landschaft.
Shader "GT/Bau"
{
    Properties
    {
        _Color ("Farbe", Color) = (1,1,1,1) _MainTex ("Textur", 2D) = "white" {} _N ("Normale xy", 2D) = "grey" {}
        _Relief ("Relief", Float) = 0 _Glossiness ("Glanz", Range(0,1)) = 0.2 _Metallic ("Metall", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf GT vertex:vert finalcolor:dunst nofog noforwardadd nolightmap nodynlightmap nometa nolppv
        #pragma target 3.5
        #pragma multi_compile_instancing
        #include "GTLicht.cginc"
        sampler2D _MainTex, _N; half4 _Color; half _Relief, _Glossiness, _Metallic;
        struct Input { float2 uv_MainTex; float3 worldPos; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); if (dot(v.tangent.xyz, v.tangent.xyz) < 0.1) v.tangent = float4(normalize(cross(v.normal, float3(0.31, 0.2, 0.93))), -1); }
        void dunst(Input IN, SurfaceOutputGT o, inout fixed4 c) { c.rgb = GTDunst(c.rgb, IN.worldPos); }
        void surf(Input IN, inout SurfaceOutputGT o)
        {
            half4 a = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            // Verwitterung: Wolken im Farbton, Regenfahnen an senkrechten Flaechen, davon auch die Rauheit
            float3 wp = IN.worldPos; half fleck = tex2D(_GTWetter, wp.xz / 7 + wp.y / 11).r, fahne = tex2D(_GTWetter, float2((wp.x + wp.z) / 2.3, wp.y / 40)).r;
            half alt = 0.84 + 0.18 * fleck + 0.14 * (fahne - 0.5) * (1 - _Metallic);
            o.Albedo = a.rgb * alt; o.Metallic = _Metallic; o.Smoothness = saturate(_Glossiness * (0.7 + 0.6 * fleck)); o.Occlusion = 1;
            o.Normal = normalize(half3((tex2D(_N, IN.uv_MainTex).xy * 2 - 1) * _Relief, 1));
            o.Ort = IN.worldPos; o.Hoch = max(0, IN.worldPos.y - tex2Dlod(_GTKarte, float4(saturate(GTuv(IN.worldPos)), 0, 0)).r); o.Durch = 0; o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
