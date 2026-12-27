// Autolack mit Schaden: Kratzer aus einer Schadenskarte (5 Seiten des Autos in einer Textur, gezeichnet von CarDamage)
// und Knitterfalten / abgeplatzter Lack nach der Verformung. uv3 = Ruheposition (0..1 in den Karosseriemassen) + Knitterwert,
// uv2 = Ruhenormale: dadurch bleiben die Kratzer am Blech, auch wenn es sich verbiegt.
Shader "GT/Lack"
{
    Properties
    {
        _Color ("Farbe", Color) = (1,1,1,1)
        _Metallic ("Metallisch", Range(0,1)) = 0
        _Glossiness ("Glanz", Range(0,1)) = 0.7
        _DamageTex ("Schadenskarte", 2D) = "black" {}
        _CullMode ("Cull", Float) = 2
        _BodySize ("Karosseriemasse", Vector) = (2,1.3,4.5,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull [_CullMode]
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert nolightmap nodynlightmap nometa
        #pragma target 3.0
        sampler2D _DamageTex;
        fixed4 _Color; half _Metallic, _Glossiness; float4 _BodySize;

        struct Input { float4 rest; float3 restN; };

        static const float3 Ref = float3(0.30, -0.90, 0.31);

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.rest = v.texcoord3;
            o.restN = v.texcoord2.xyz;
            v.tangent = float4(normalize(cross(v.normal, Ref) + 1e-5), 1);
        }

        float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float noise(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + 1), f.x), f.y), f.z);
        }

        // gleiche Aufteilung wie CarDamage.MapUV
        float2 MapUV(float3 r, float3 n)
        {
            float3 a = abs(n); r = clamp(r, 0.01, 0.99);
            if (a.y > max(a.x, a.z)) return float2(r.z, 0.4 + r.x * 0.4);
            if (a.x > a.z) return float2(r.z, (n.x < 0 ? 0.0 : 0.2) + r.y * 0.2);
            return float2((n.z > 0 ? 0.0 : 0.5) + r.x * 0.5, 0.8 + r.y * 0.2);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 pos = IN.rest.xyz * _BodySize.xyz;
            float crumple = saturate(IN.rest.w);
            half3 col = _Color.rgb; half metal = _Metallic, gloss = _Glossiness;
            float2 uv = MapUV(IN.rest.xyz, IN.restN);
            half2 d = tex2Dlod(_DamageTex, float4(uv, 0, 0)).rg;
            d *= IN.restN.y > -0.5;

            // matt gescheuert, dann Grundierung, dann blankes Blech
            float chip = crumple > 0.02 ? noise(pos * 38) * 0.6 + noise(pos * 90) * 0.4 : 0;
            // Lack platzt fleckenweise ab: grosse Inseln (niedrige Frequenz), Raender fein ausgefranst
            float flake = crumple > 0.25 ? noise(pos * 4.5 + 3) * 0.75 + chip * 0.35 + (crumple - 1) * 0.35 : 0;
            half bare = max(smoothstep(0.55, 0.75, d.r), smoothstep(0.79, 0.81, flake));
            half primer = max(smoothstep(0.22, 0.42, d.r), smoothstep(0.75, 0.765, flake));
            half scuff = saturate(d.g + crumple * 0.22);
            col = lerp(col, col * 0.62 + 0.05, scuff * 0.8);
            gloss = lerp(gloss, 0.22, scuff * 0.85);
            col = lerp(col, half3(0.50, 0.49, 0.47), primer * 0.85);
            metal = lerp(metal, 0, primer);
            gloss = lerp(gloss, 0.2, primer);
            col = lerp(col, half3(0.42, 0.42, 0.43), bare);
            metal = lerp(metal, 0.75, bare);
            gloss = lerp(gloss, 0.5, bare);

            // Knitterfalten
            o.Normal = float3(0, 0, 1);
            if (crumple > 0.02)
            {
                const float e = 0.012; float3 q = pos;
                #define CR(p) (noise((p) * 7) * 0.07 + abs(noise((p) * 15 + 7) - 0.5) * 0.05)
                float h = CR(q);
                float3 g = float3(CR(q + float3(e,0,0)) - h, CR(q + float3(0,e,0)) - h, CR(q + float3(0,0,e)) - h) / e;
                float3 T = normalize(cross(IN.restN, Ref) + 1e-5), B = cross(normalize(IN.restN), T);
                o.Normal = normalize(float3(-float2(dot(g, T), dot(g, B)) * crumple * 0.9, 1));
            }
            o.Albedo = col; o.Metallic = metal; o.Smoothness = gloss;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
