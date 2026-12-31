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
        _Leucht ("Leuchtet selbst", Float) = 0
        _Haut ("Innenhaut der Karosserie", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        // Flutlicht wirft keine Schatten und schiene durchs Dach: innen zaehlen nur Sonne/Mond und Umgebungslicht
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert nolightmap nodynlightmap nometa noforwardadd novertexlights
        #pragma target 3.0
        sampler2D _Karte; fixed4 _Color; half _Metallic, _Rauh, _Tiefe, _Flausch; float _Kachel; half _Leucht, _Haut; float4 _GTLampe;
        // Licht im Innenraum: _GTAmbi Farbe der Leuchtleisten, _GTGlimm Ort (Welt) und Staerke der Instrumente, _GTGlimmF ihre Farbe
        half4 _GTAmbi, _GTGlimmF; float4 _GTGlimm;
        // back: gebacken von Tools/blender/innen_detail.py. r Verdeckung, g freier Himmel, b Licht der Leuchtleisten
        struct Input { float3 ort; float3 norm; float3 viewDir; float3 worldPos; fixed4 back; };
        static const float3 Ref = float3(0.30, -0.90, 0.31);
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); o.ort = v.vertex.xyz; o.norm = v.normal; o.back = _Haut > 0.5 ? fixed4(0.88, 0.34, 0.06, 1) : v.color;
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
            // Dachhimmel der eigenen Autos: Querspanten, Laengstraeger und Naehte statt einer leeren Flaeche
            UNITY_BRANCH if (_Haut > 0.5)
            {
                float3 q = IN.ort; half oben = smoothstep(0.35, 0.75, -N.y); float px = max(fwidth(q.z), fwidth(q.x)) + 0.0015;
                float sz = abs(frac(q.z / 0.30) - 0.5) * 0.30, sx = min(abs(abs(q.x) - 0.24), abs(q.x)); half steg = max(1 - smoothstep(0.024 - px, 0.024 + px, sz), 1 - smoothstep(0.018 - px, 0.018 + px, sx)) * oben;
                half fuge = max(1 - smoothstep(0.0025, 0.0025 + px, abs(sz - 0.027)), 1 - smoothstep(0.0025, 0.0025 + px, abs(sx - 0.021))) * oben;
                o.Albedo *= lerp(1, 1.75, steg) * (1 - 0.65 * fuge); o.Smoothness = lerp(o.Smoothness, 0.45, steg);
            }
            half rand = 1 - saturate(dot(normalize(IN.viewDir), o.Normal)); o.Albedo += _Flausch * rand * rand * rand * (0.03 + _Color.rgb);
            // nachts dringt das Umgebungslicht der Flutlichtmasten kaum durch die Scheiben: auf Instrumentenlicht begrenzen
            half hell = dot(unity_AmbientSky.rgb, half3(0.33, 0.34, 0.33)), frei = IN.back.r * (0.42 + 1.20 * IN.back.g); o.Occlusion = frei * lerp(1, min(1, 0.15 / max(hell, 0.01)), _GTLampe.w);
            // Leuchtleisten (gebacken) und Instrumente (faellt mit dem Quadrat der Entfernung ab)
            float3 zu = _GTGlimm.xyz - IN.worldPos; float d2 = dot(zu, zu); half k0 = saturate(dot(zu, UnityObjectToWorldNormal(N)) * rsqrt(max(d2, 1e-4)) * 0.75 + 0.25) / (1 + d2 * 60) * _GTGlimm.w * IN.back.r;
            half3 stoff = o.Albedo * (1 - 0.6 * _Metallic) + 0.012; // Tageslicht, das von Boden, Sitzen und Strasse nach oben zurueckfaellt
            half3 rueck = unity_AmbientEquator.rgb * (IN.back.r * (0.35 + 0.65 * IN.back.g) * lerp(0.55, 0.06, _GTLampe.w) * (0.6 - 0.4 * N.y));
            o.Emission = stoff * (rueck + _GTAmbi.rgb * (IN.back.b * lerp(0.10, 1.6, _GTLampe.w)) + _GTGlimmF.rgb * k0) + _Color.rgb * (_Leucht * lerp(0.45, 1.7, _GTLampe.w));
        }
        ENDCG
    }
    FallBack "Diffuse"
}
