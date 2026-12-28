// Oberflaechen im Innenraum: Leder, Alcantara, Carbon, Metall, Kunststoff, Teppich. Eine Karte je Material (RG Normale, B Rauheit, A Helligkeit),
// dreiseitig aufgetragen, deshalb brauchen die Modelle keine UVs. Erzeugt von Tools/blender/innen_texturen.py.
Shader "GT/Innen"
{
    Properties
    {
        _Color ("Farbe", Color) = (0.1,0.1,0.1,1)
        _Metallic ("Metallisch", Range(0,1)) = 0
        _Rauh ("Rauheit dazu", Range(-1,1)) = 0
        _Karte ("Karte", 2D) = "gray" {}
        _Kachel ("Kacheln je Meter", Float) = 8
        _Tiefe ("Staerke der Normale", Float) = 1
        _Flausch ("Stoffschimmer", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        // Flutlicht wirft keine Schatten und schiene durchs Dach: innen zaehlen nur Sonne/Mond und Umgebungslicht
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert nolightmap nodynlightmap nometa noforwardadd novertexlights
        #pragma target 3.0
        sampler2D _Karte; fixed4 _Color; half _Metallic, _Rauh, _Tiefe, _Flausch; float _Kachel; float4 _GTLampe;
        struct Input { float3 ort; float3 norm; float3 viewDir; };
        static const float3 Ref = float3(0.30, -0.90, 0.31);
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); o.ort = v.vertex.xyz; o.norm = v.normal;
            v.tangent = float4(normalize(cross(v.normal, Ref) + 1e-5), 1);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 N = normalize(IN.norm), a = abs(N), p = IN.ort * _Kachel; float3 g = pow(a, 5); g /= g.x + g.y + g.z;
            half4 x = tex2D(_Karte, p.zy), y = tex2D(_Karte, p.xz), z = tex2D(_Karte, p.xy); half4 k = x * g.x + y * g.y + z * g.z;
            half2 nx = (x.rg * 2 - 1) * g.x, ny = (y.rg * 2 - 1) * g.y, nz = (z.rg * 2 - 1) * g.z;
            float3 n = normalize(N + (float3(0, nx.y, nx.x) + float3(ny.x, 0, ny.y) + float3(nz.x, nz.y, 0)) * _Tiefe);
            float3 T = normalize(cross(N, Ref) + 1e-5), B = cross(N, T);
            o.Normal = normalize(float3(dot(n, T), dot(n, B), dot(n, N)));
            o.Albedo = _Color.rgb * (k.a * 2); o.Metallic = _Metallic; o.Smoothness = saturate(1 - k.b - _Rauh);
            half rand = 1 - saturate(dot(normalize(IN.viewDir), o.Normal)); o.Albedo += _Flausch * rand * rand * rand * (0.03 + _Color.rgb);
            // nachts dringt das Umgebungslicht der Flutlichtmasten kaum durch die Scheiben: auf Instrumentenlicht begrenzen
            half hell = dot(unity_AmbientSky.rgb, half3(0.33, 0.34, 0.33)); o.Occlusion = lerp(0.8, min(0.8, 0.12 / max(hell, 0.01)), _GTLampe.w);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
