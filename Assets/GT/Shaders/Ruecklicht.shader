// Rueckleuchte von innen beleuchtet: liegt genau auf dem Glas des Modells und addiert Licht. Nur rote Stellen der Textur leuchten,
// Rueckfahr- und Blinkerglas bleiben dunkel. Vorn feine Prismen im Glas, 3 cm dahinter Reflektorkammern (verschieben sich mit dem Blick).
Shader "GT/Ruecklicht"
{
    Properties
    {
        _MainTex ("Textur des Glases", 2D) = "white" {}
        _Voll ("Ganze Flaeche ist Glas", Float) = 0
        _Halb ("Halbe Groesse der Leuchte", Vector) = (0.2,0.06,0,0)
        _An ("Ruecklicht", Float) = 0
        _Bremse ("Bremslicht", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" }
        Blend One One ZWrite Off Cull Back Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST, _Halb, _GTDunst; half _Voll, _An, _Bremse;
            struct a { float4 v : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 ort : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 ort : TEXCOORD1; float3 blick : TEXCOORD2; float3 n : TEXCOORD3; half dunst : TEXCOORD4; };
            v2f vert(a i)
            {
                v2f o; o.pos = UnityObjectToClipPos(i.v); o.uv = TRANSFORM_TEX(i.uv, _MainTex); o.ort = i.ort; o.blick = ObjSpaceViewDir(i.v); o.n = i.n;
                float l = length(o.blick) * _GTDunst.a; o.dunst = exp(-l * l * 0.4); return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half3 t = tex2D(_MainTex, i.uv).rgb; half g = max(t.g, t.b);
                half rot = lerp(saturate((t.r - g * 1.3) / (t.r + 0.004) * 1.7 - 0.15) * smoothstep(0.004, 0.03, t.r), 1, _Voll);
                float3 V = normalize(i.blick); half nv = saturate(dot(normalize(i.n), V));
                // Reflektor 3 cm hinter dem Glas
                float2 q = i.ort - V.xy / max(abs(V.z), 0.35) * 0.03, z = q / 0.036; float2 zc = frac(z) - 0.5; half fern = saturate(1.4 - max(fwidth(z.x), fwidth(z.y)) * 2);
                half r2 = dot(zc, zc), kammer = lerp(0.42, exp(-r2 * 10) * 0.95 + 0.14, fern), steg = lerp(1, smoothstep(0.5, 0.40, max(abs(zc.x), abs(zc.y))) * 0.3 + 0.7, fern);
                // Prismen im Glas
                float2 p = i.ort / 0.0085; float2 pc = abs(frac(p) - 0.5) * 2; half nah = saturate(1.3 - max(fwidth(p.x), fwidth(p.y)) * 1.8), prisma = lerp(1, 0.62 + 0.75 * pc.x * pc.y + 0.25 * max(pc.x, pc.y), nah);
                float2 h = q / _Halb.xy; half birne = exp(-dot(h, h) * 1.3);
                half l = (_An * (0.12 + 0.42 * kammer + 0.25 * birne) + _Bremse * (0.10 + 0.75 * kammer + 0.75 * birne)) * steg * prisma;
                half3 c = half3(1, 0.016, 0.008) * l + half3(0.8, 0.16, 0.06) * (_Bremse * birne * kammer * kammer * 0.6 * prisma);
                c *= rot * (0.45 + 0.55 * nv);
                // Glanz auf den Prismen, auch bei ausgeschaltetem Licht
                c += unity_AmbientSky.rgb * (rot * (0.05 + 0.35 * pow(1 - nv, 3)) * prisma * prisma * 0.35);
                return half4(c * i.dunst, 1);
            }
            ENDCG
        }
    }
}
