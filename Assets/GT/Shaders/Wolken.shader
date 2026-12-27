// Volumetrische Wolken: Strahlen durch eine 850-1750 m hohe Schicht aus 3D-Rauschen, mit Lichtmarsch zur Sonne. Gezeichnet wird
// nur eine Kachel des Himmelsbilds (halbkugelfoermig abgewickelt) je Bild (Umwelt.cs); GT/Himmel blendet zwei fertige Bilder.
Shader "Hidden/GT/Wolken"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler3D _Rausch; sampler2D _GTWetter;
            float4 _GTWolke, _GTSonne, _GTHimmel, _GTRand, _GTDunst, _Kachel, _SonneFarbe; float _Groesse, _Schritte;
            float4 vert(uint id : SV_VertexID) : SV_POSITION
            {
                float2 q = float2(id == 1 || id == 2 || id == 4 ? 1 : 0, id == 2 || id == 4 || id == 5 ? 1 : 0);
                return float4((_Kachel.xy + q * _Kachel.zw) * 2 - 1, UNITY_NEAR_CLIP_VALUE, 1);
            }
            static const float U = 850, O = 1750;
            float dichte(float3 p, bool fein)
            {
                float h = saturate((p.y - U) / (O - U));
                float2 q = p.xz + _GTWolke.xy;
                float w = tex2Dlod(_GTWetter, float4(q * _GTWolke.z, 0, 0)).r;
                float deck = saturate((w - (1 - _GTWolke.w)) / 0.30);
                if (deck <= 0) return 0;
                // Kumulus: flache Unterseite, runde Kuppe, hoeher wo die Bedeckung dicht ist
                float prof = smoothstep(0, 0.09, h) * smoothstep(0.35 + 0.65 * deck, 0.12 + 0.25 * deck, h);
                float3 r = float3(q.x, p.y, q.y);
                float form = saturate((tex3Dlod(_Rausch, float4(r / 1700, 0)).r - 0.40) / 0.30);
                float d = saturate((form - (1 - deck * prof * 0.95)) / max(0.05, deck * prof));
                if (fein && d > 0) d = saturate((d - (1 - saturate((tex3Dlod(_Rausch, float4(r / 390 + 0.13, 0)).g - 0.2) / 0.55)) * 0.45) / 0.55);
                return d * prof;
            }
            float hg(float c, float g) { return (1 - g * g) / pow(1 + g * g - 2 * g * c, 1.5) * 0.25; }
            float4 frag(float4 pos : SV_POSITION) : SV_Target
            {
                float2 e = pos.xy / _Groesse * 2 - 1;
                float3 d = float3((e.x + e.y) * 0.5, 0, (e.x - e.y) * 0.5); d.y = 1 - abs(d.x) - abs(d.z);
                d = normalize(d);
                if (d.y < 0.015) return float4(0, 0, 0, 1);
                float t0 = U / d.y, t1 = min(O / d.y, t0 + 11000);
                int N = (int)_Schritte; float dt = (t1 - t0) / N;
                float t = t0 + dt * frac(52.9829189 * frac(dot(pos.xy, float2(0.06711056, 0.00583715))));
                float cs = dot(d, _GTSonne.xyz), phase = lerp(hg(cs, 0.55), hg(cs, -0.15), 0.45) * 1.6 + 0.35;
                float T = 1; float3 L = 0; float tw = 0, gw = 0;
                for (int i = 0; i < N; i++, t += dt)
                {
                    float3 p = d * t; float s = dichte(p, true);
                    if (s <= 0.002) continue;
                    float od = 0, ls = 70; float3 lp = p;
                    for (int j = 0; j < 5; j++) { lp += _GTSonne.xyz * ls; od += dichte(lp, false) * ls; ls *= 1.7; }
                    const float sig = 0.017;
                    // Mehrfachstreuung angenaehert: drei immer schwaecher gedaempfte Anteile; Puder fuer dunkle Kanten zur Sonne hin
                    float li = exp(-od * sig) + 0.45 * exp(-od * sig * 0.3) + 0.2 * exp(-od * sig * 0.09);
                    float pud = 1 - 0.55 * exp(-s * 9);
                    float h = saturate((p.y - U) / (O - U));
                    float3 em = _SonneFarbe.rgb * li * phase * pud + lerp(_GTRand.rgb * 0.42, _GTHimmel.rgb * 0.95, h);
                    float a = 1 - exp(-s * sig * dt);
                    L += T * a * em; tw += T * a * t; gw += T * a; T *= 1 - a;
                    if (T < 0.02) { T = 0; break; }
                }
                // in der Ferne im Dunst verschwinden
                float fern = gw > 0 ? 1 - exp(-pow(tw / gw / 26000, 1.7)) : 0, deckt = 1 - T;
                fern = max(fern, 1 - smoothstep(0.015, 0.06, d.y));
                return float4(L * (1 - fern), 1 - deckt * (1 - fern));
            }
            ENDCG
        }
    }
}
