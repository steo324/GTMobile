// Baeume und Buesche, GPU-instanziert. Vertexfarbe: r Biegsamkeit, g Hoehe 0..1. Farbton je Exemplar aus dem Standort.
Shader "GT/Pflanze"
{
    Properties
    {
        _Color ("Ton", Color) = (1,1,1,1) _MainTex ("Textur", 2D) = "white" {} _Cutoff ("Schwelle", Range(0,1)) = 0.4
        _Durch ("Lichtdurchlass", Range(0,1)) = 0.5 _Rau ("Rauheit", Range(0,1)) = 0.85
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        CGPROGRAM
        #pragma surface surf GT vertex:vert finalcolor:dunst addshadow nofog noforwardadd nolightmap nodynlightmap nometa nolppv
        #pragma target 3.5
        #pragma multi_compile_instancing
        #include "GTLicht.cginc"
        sampler2D _MainTex; half4 _Color; half _Cutoff, _Durch, _Rau; float4 _GTWind;
        struct Input { float2 uv_MainTex; float3 worldPos; float hoch; half ton; half g; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 fuss = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
            float3 w = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
            float ph = dot(fuss.xz, float2(0.13, 0.17)), t = _Time.y, y = v.color.g;
            float wiegen = (sin(t * 0.9 + ph) + 0.5 * sin(t * 2.1 + ph * 2.3)) * 0.22 * y * y + 0.12 * y * y;
            float flattern = sin(t * 5.3 + dot(w, float3(1.1, 1.7, 0.9))) * 0.05 * v.color.r;
            w.xz += _GTWind.xy * (wiegen + flattern) * _GTWind.z; w.y += flattern * 0.5 * _GTWind.z;
            v.vertex.xyz = mul(unity_WorldToObject, float4(w, 1)).xyz;
            o.hoch = w.y - fuss.y; o.g = y; o.ton = frac(sin(dot(floor(fuss.xz * 3), float2(12.9898, 78.233))) * 43758.5453);
        }
        void dunst(Input IN, SurfaceOutputGT o, inout fixed4 c) { c.rgb = GTDunst(c.rgb, IN.worldPos); }
        void surf(Input IN, inout SurfaceOutputGT o)
        {
            half4 a = tex2D(_MainTex, IN.uv_MainTex); clip(a.a - _Cutoff);
            o.Albedo = a.rgb * _Color.rgb * lerp(half3(0.78, 0.84, 0.80), half3(1.22, 1.12, 0.98), IN.ton);
            o.Smoothness = 1 - _Rau; o.Metallic = 0; o.Occlusion = lerp(0.55, 1, saturate(IN.g * 1.3 + 0.1));
            o.Ort = IN.worldPos; o.Hoch = IN.hoch; o.Durch = _Durch; o.Alpha = 1;
        }
        ENDCG
    }
}
