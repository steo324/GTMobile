// Reifenspuren: Vierecke aus einem Ringspeicher auf der Grafikkarte, dunkeln den Belag ab (Gummi) oder faerben ihn (Erde).
Shader "GT/Spur"
{
    SubShader
    {
        Tags { "Queue"="Geometry+15" "RenderType"="Transparent" }
        Blend Zero SrcColor ZWrite Off Offset -2, -3 Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            struct Stueck { float3 a; float sa; float3 b; float sb; float3 c; float weg; float3 d; float art; };      // a, b hinten links/rechts, c, d vorn; sa, sb Staerke
            StructuredBuffer<Stueck> _Spuren; float _SpurN, _SpurKopf;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half2 s : TEXCOORD1; };
            v2f vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                v2f o; Stueck k = _Spuren[iid]; uint e = vid == 0 ? 0 : vid == 1 || vid == 3 ? 2 : vid == 2 || vid == 5 ? 1 : 3;
                float3 p = e == 0 ? k.a : e == 1 ? k.b : e == 2 ? k.c : k.d; float ab = distance(p, _WorldSpaceCameraPos);
                // die aeltesten Stuecke blenden aus, bevor sie ueberschrieben werden; in der Ferne verschwinden sie
                float alter = frac((_SpurKopf - 1 - (float)iid) / _SpurN + 1), bleibt = saturate((1 - alter) * 6) * saturate((160 - ab) / 50);
                p += normalize(_WorldSpaceCameraPos - p) * min(0.02 + ab * 0.0015, 0.12);
                o.pos = k.sa + k.sb <= 0 ? float4(2, 2, 2, 0) : UnityWorldToClipPos(p); o.uv = float2(e & 1, k.weg + (e > 1 ? 1 : 0)); o.s = half2((e > 1 ? k.sb : k.sa) * bleibt, k.art); return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half x = abs(i.uv.x * 2 - 1), rand = saturate((1 - x) * 5), rille = 0.8 + 0.2 * step(0.12, abs(frac(i.uv.x * 4) - 0.5)), korn = 0.82 + 0.18 * frac(sin(floor(i.uv.y * 9) * 12.9 + floor(i.uv.x * 7) * 78.2) * 437.5);
                half s = i.s.x * rand * rille * korn; return half4(lerp(half3(1, 1, 1), lerp(half3(0.16, 0.16, 0.17), half3(0.52, 0.40, 0.27), i.s.y), s), 1);
            }
            ENDCG
        }
    }
}
