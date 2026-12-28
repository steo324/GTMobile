// Weit entfernte Autos: alles ausser dem Lack mit Punktfarben (Wurzel der linearen Farbe, Alpha = Glanz), siehe Editor/FernBau.cs
Shader "GT/Fern"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows nolightmap nodynlightmap nometa
        #pragma target 3.0
        struct Input { float4 color : COLOR; };
        void surf (Input IN, inout SurfaceOutputStandard o) { o.Albedo = IN.color.rgb * IN.color.rgb; o.Metallic = 0; o.Smoothness = IN.color.a; }
        ENDCG
    }
    FallBack "Diffuse"
}
