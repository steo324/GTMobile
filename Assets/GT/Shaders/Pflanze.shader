// Baeume und Buesche, GPU-instanziert. Vertexfarbe: r Biegsamkeit, g Hoehe 0..1. Farbton je Exemplar aus dem Standort.
Shader "GT/Pflanze"
{
    Properties
    {
        _Color ("Ton", Color) = (1,1,1,1) _MainTex ("Textur", 2D) = "white" {} _Cutoff ("Schwelle", Range(0,1)) = 0.4
        _Durch ("Lichtdurchlass", Range(0,1)) = 0.5 _Rau ("Rauheit", Range(0,1)) = 0.85
        _Krone ("Krone: Radius, unten, oben, 1 = kegelig", Vector) = (0,0,1,1)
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
        sampler2D _MainTex; half4 _Color; half _Cutoff, _Durch, _Rau; float4 _GTWind, _Krone, _MainTex_TexelSize;
        struct Input { float2 uv_MainTex; float3 worldPos; float hoch; half ton; half g; half aussen; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // Krone als runder Koerper: Normalen zeigen von der Achse weg (weiches Licht ueber den ganzen Baum), innen kommt weniger Licht an
            o.aussen = 1;
            if (_Krone.x > 0)
            {
                float3 q = v.vertex.xyz; float h = saturate((q.y - _Krone.y) / max(_Krone.z - _Krone.y, 0.1)), r = length(q.xz);
                float rand = _Krone.x * lerp(sqrt(saturate(1.02 - pow(h * 2 - 1, 2))), saturate(1.08 - h), _Krone.w); o.aussen = saturate(r / max(rand, 0.15));
                float3 kugel = normalize(float3(q.x, lerp((h - 0.45) * _Krone.x * 1.6, 0.45 * r + 0.1, _Krone.w), q.z) + float3(0, 1e-3, 0));
                v.normal = normalize(lerp(v.normal, kugel, 0.72 * smoothstep(0.05, 0.35, o.aussen)));
            }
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
            half4 a = tex2D(_MainTex, IN.uv_MainTex); 
            // in der Ferne wird das Laub sonst durchsichtig: Deckung je Verkleinerungsstufe anheben
            float2 px = IN.uv_MainTex * _MainTex_TexelSize.zw; float stufe = max(0, 0.5 * log2(max(dot(ddx(px), ddx(px)), dot(ddy(px), ddy(px))))); clip(a.a * (1 + stufe * 0.22) - _Cutoff);
            o.Albedo = a.rgb * _Color.rgb * lerp(half3(0.72, 0.82, 0.80), half3(1.26, 1.14, 0.92), IN.ton);
            half fleck = tex2D(_GTWetter, float2(IN.worldPos.x + IN.worldPos.z, IN.worldPos.y * 1.3) / 5.3 + IN.ton * 7).r;
            o.Albedo *= (0.74 + 0.52 * fleck) * lerp(half3(0.62, 0.66, 0.70), half3(1.16, 1.16, 1.02), IN.aussen * IN.aussen);     // junge Triebe aussen heller
            o.Smoothness = 1 - _Rau; o.Metallic = 0; o.Occlusion = lerp(0.55, 1, saturate(IN.g * 1.3 + 0.1)) * lerp(0.42, 1, IN.aussen);
            o.Ort = IN.worldPos; o.Hoch = IN.hoch; o.Durch = _Durch; o.Alpha = 1;
        }
        ENDCG
    }
}
