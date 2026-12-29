// Bremsscheibe mit Lochbild und Schleifspuren (_Teil 0) und Sattel (_Teil 1). Heisse Scheiben gluehen: _Hitze 0..1, innen kuehler als am Reibring.
Shader "GT/Bremse"
{
    Properties { _Color ("Farbe", Color) = (0.55,0.55,0.57,1) _Hitze ("Hitze", Range(0,1)) = 0 _Teil ("Teil", Float) = 0 _Radius ("Radius", Float) = 0.2 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf GT vertex:vert finalcolor:dunst nofog noforwardadd nolightmap nodynlightmap nometa nolppv
        #pragma target 3.5
        #include "GTLicht.cginc"
        half4 _Color; half _Hitze, _Teil; float _Radius;
        struct Input { float3 ort; float3 worldPos; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.ort = v.vertex.xyz; v.tangent = float4(normalize(cross(v.normal, float3(0.31, 0.2, 0.93))), -1); }
        void dunst(Input IN, SurfaceOutputGT o, inout fixed4 c) { c.rgb = GTDunst(c.rgb, IN.worldPos); }
        void surf(Input IN, inout SurfaceOutputGT o)
        {
            float r = length(IN.ort.yz) / _Radius, w = atan2(IN.ort.y, IN.ort.z); half ring = smoothstep(0.56, 0.60, r) * (1 - _Teil), glatt = 0.55;
            o.Albedo = _Color.rgb; o.Metallic = lerp(0.2, 0.9, ring);
            if (_Teil < 0.5)
            {
                // gebogene Lochreihen, feine Riefen vom Belag, Topf in der Mitte dunkel
                float a = (w / 6.28318 + r * 0.10) * 24, i = floor(a); float2 q = float2((frac(a) - 0.5) * 6.28318 / 24 * r, r - 0.66 - 0.075 * fmod(abs(i), 4)); float px = max(fwidth(r), 1e-4);
                half loch = (1 - smoothstep(0.018 - px, 0.018 + px, length(q))) * ring; half rief = frac(sin(floor(r * 90) * 12.99) * 43758.5);
                o.Albedo = lerp(half3(0.05, 0.05, 0.055), _Color.rgb * (0.82 + 0.22 * rief), ring) * (1 - 0.92 * loch); glatt = lerp(0.35, 0.62 + 0.14 * rief, ring) * (1 - loch);
                half h = _Hitze * ring * smoothstep(0.52, 0.80, r) * (1 - 0.35 * loch);
                o.Emission = half3(2.6, 0.62 * h, 0.10 * h * h) * h * h;
            }
            o.Smoothness = glatt; o.Occlusion = 0.8; o.Normal = half3(0, 0, 1); o.Ort = IN.worldPos; o.Hoch = 0; o.Durch = 0; o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
