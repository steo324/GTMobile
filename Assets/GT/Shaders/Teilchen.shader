// Teilchen, die ganz auf der Grafikkarte laufen: Der Prozessor schreibt nur Start, Richtung und Art, Flugbahn, Abprallen, Wachsen
// und Verblassen rechnet der Eckenschritt. Qualm deckt ab, Funken und Feuer leuchten (vormultipliziertes Mischen, ein Zeichenaufruf).
Shader "GT/Teilchen"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            struct Korn { float3 ort; float start; float3 v; float dauer; float4 farbe; float gross; float art; float boden; float zufall; };
            StructuredBuffer<Korn> _Koerner;
            float _Zeit; float3 _TSonne, _TLicht, _THimmel;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; float4 mass : TEXCOORD1; float hoch : TEXCOORD2; half3 seit : TEXCOORD3; half3 auf : TEXCOORD4; };
            v2f vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                v2f o; UNITY_INITIALIZE_OUTPUT(v2f, o); Korn k = _Koerner[iid];
                float t = _Zeit - k.start, u = t / max(k.dauer, 0.001);
                if (u < 0 || u >= 1 || k.dauer <= 0) { o.pos = float4(2, 2, 2, 0); return o; }
                float2 e = float2(vid == 1 || vid == 2 || vid == 4 ? 1 : -1, vid == 2 || vid == 4 || vid == 5 ? 1 : -1);
                bool funke = k.art > 0.5 && k.art < 1.5, feuer = k.art > 1.5;
                // Luftwiderstand: Weg = v/d * (1 - e^-dt)
                float d = funke ? 0.9 : 1.6, w = (1 - exp(-d * t)) / d; float3 p = k.ort + k.v * w, v = k.v * exp(-d * t);
                float3 kam = _WorldSpaceCameraPos; float gr, a; float3 r, h;
                if (funke)
                {
                    p.y -= 4.9 * t * t; v.y -= 9.8 * t; float unter = k.boden - p.y; if (unter > 0) { p.y = k.boden + 0.45 * unter * exp(-t * 2); v.y = abs(v.y) * 0.4; }
                    float3 blick = normalize(p - kam); float len = length(v); h = len > 0.1 ? v / len : float3(0, 1, 0); r = normalize(cross(h, blick) + 1e-4);
                    gr = k.gross * max(1, distance(p, kam) * 0.05); a = (1 - u) * (1 - u * u); p += r * e.x * gr + h * e.y * (gr + len * 0.016);
                    o.c = half4(k.farbe.rgb * (3.2 * a), 0);
                }
                else
                {
                    float wuchs = feuer ? 1 - 0.55 * u : 0.55 + 3.1 * (1 - exp(-2.2 * u)); gr = k.gross * wuchs; p.y += (feuer ? 0.9 : 0.35) * t * t * 0.4; p.xz += _TSonne.zx * 0.12 * t * t * k.zufall;
                    float3 blick = p - kam; float ab = length(blick); blick /= max(ab, 0.01); r = normalize(cross(float3(0, 1, 0), blick)); h = cross(blick, r);
                    float dreh = k.zufall * 6.28 + (k.zufall - 0.5) * t * 1.6, s, c; sincos(dreh, s, c); float3 r2 = r * c + h * s, h2 = h * c - r * s;
                    float ein = saturate(u * 9), nah = saturate((ab - 0.8) / 2.5); a = ein * pow(1 - u, 1.35) * nah * k.farbe.a; p += (r2 * e.x + h2 * e.y) * gr; r = r2; h = h2;
                    if (feuer) o.c = half4(lerp(k.farbe.rgb, float3(0.9, 0.12, 0.02), u) * a * 2.6, a * 0.15);
                    else o.c = half4(k.farbe.rgb, a);
                }
                o.uv = e; o.pos = UnityWorldToClipPos(p); o.mass = float4(k.art, k.zufall, u, gr); o.hoch = p.y - k.boden; o.seit = r; o.auf = h; return o;
            }
            float zf(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 9731.7); }
            float rau(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(zf(i), zf(i + float2(1, 0)), f.x), lerp(zf(i + float2(0, 1)), zf(i + 1), f.x), f.y); }
            half4 frag(v2f i) : SV_Target
            {
                float q = dot(i.uv, i.uv); half rund = saturate(1 - q); if (rund <= 0) discard;
                if (i.mass.x > 0.5) return i.c * (i.mass.x < 1.5 ? rund : rund * rund);
                // Qualm: Kugelnormale mit Rauschen zerzaust, von der Sonne angestrahlt, am Boden weich
                float2 st = i.uv * 1.7 + i.mass.y * 57 + float2(0, i.mass.z * 0.8); half n = rau(st) * 0.62 + rau(st * 2.3 + 7) * 0.38;
                half dicht = saturate(rund * 1.5 - (1 - n) * 0.85); half a = saturate(dicht * 1.35) * i.c.a * saturate(i.hoch / max(0.05, i.mass.w * 0.35) + 0.15);
                half3 norm = normalize(i.seit * i.uv.x + i.auf * i.uv.y + half3(0, 0.25, 0) + (n - 0.5) * 0.9); half sonne = saturate(dot(norm, _TSonne) * 0.55 + 0.45);
                half3 l = _THimmel * (0.75 + 0.25 * norm.y) + _TLicht * sonne * (0.55 + 0.45 * n); return half4(i.c.rgb * l * a, a);
            }
            ENDCG
        }
    }
}
