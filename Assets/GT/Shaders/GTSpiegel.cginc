// Spiegelung fuer Klarlack und Scheiben: Himmel aus dem Wuerfelbild, davor die wirkliche Umgebung am Ort des Autos. Der gespiegelte Strahl
// (float statt half: der Uebersetzer fuer Handys bricht hier bei half ab)
// laeuft dafuer in wenigen Schritten ueber die Landschaftskarte (Waldrand, Haeuser, Asphalt), dadurch ziehen Baeume und Haeuser beim Fahren ueber das Blech.
#ifndef GT_SPIEGEL
#define GT_SPIEGEL
#include "GTLicht.cginc"
float4 _GTSpiegelW;      // x Schritte (0 = nur Himmel), y 1 = Fahrzeugauswahl mit Lichtwannen
float4 _SonneFarbe;

float GTZufall(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
float3 GTSpiegel(float3 p, float3 r, float rau)
{
    float3 c = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, r, rau * 6), unity_SpecCube0_HDR);
    // das Wuerfelbild ist nach oben begrenzt: sonnige Wolken und Himmel nahe der Sonne wieder so hell machen, wie sie sind
    c *= 1 + 1.3 * smoothstep(0.55, 1.05, dot(c, float3(0.3, 0.59, 0.11)));
    UNITY_BRANCH if (_GTSpiegelW.y > 0.5)
    {
        // drei lange Lichtwannen ueber dem Auto, dunkle Halle, heller Boden
        float2 q = r.xz / max(r.y, 0.05); float w = 0.015 + rau * 0.5; float3 s = float3(0.030, 0.034, 0.042) + 0.07 * saturate(-r.y);
        float l = smoothstep(0.17 + w, 0.17 - w, abs(abs(q.x) - 0.95)) * smoothstep(1.9 + w, 1.9 - w, abs(q.y)) + smoothstep(0.12 + w, 0.12 - w, abs(q.x)) * smoothstep(2.4 + w, 2.4 - w, abs(q.y)) * 0.7;
        l *= step(0.05, r.y); l += 0.55 * smoothstep(0.10 + w, 0.10 - w, abs(r.y - 0.20)) * smoothstep(0.3, 0.75, abs(r.x));
        return s + l * float3(1.9, 1.95, 2.05);
    }
    float3 weg = p - _WorldSpaceCameraPos;      // ab 60 m reicht der Himmel
    UNITY_BRANCH if (_GTSpiegelW.x < 0.5 || _GTNah.z < 0.5 || dot(weg, weg) > 3600) return c;
    float nacht = _GTNacht > 0.5 ? 1 : 0; float3 sonne = _SonneFarbe.rgb * saturate(_GTSonne.y + 0.15) * _GTNah.y;
    float lang = length(r.xz), steig = r.y / max(lang, 0.05); float2 dir = r.xz / max(lang, 0.001);
    if (r.y < -0.02)
    {
        float4 k0 = tex2Dlod(_GTKarte, float4(saturate(GTuv(p)), 0, 0)); float t = min(max(p.y - k0.r, 0.03) / -r.y, 60); float3 q = p + r * t;
        float4 k = tex2Dlod(_GTKarte, float4(saturate(GTuv(q)), 0, 0)); float4 b = tex2Dlod(_GTGI1, float4(saturate(GTuv(q)), 0, 0));
        float3 a = k.g < 0.3 ? float3(0.115, 0.115, 0.12) : k.b > 0.5 ? float3(0.20, 0.18, 0.15) : float3(0.075, 0.105, 0.035);
        float3 g = a * (sonne * b.a + _GTHimmel.rgb * 0.8 + GTLampen(q, float3(0, 1, 0)));
        // unter dem Auto liegt Schatten
        g *= lerp(0.22, 1, smoothstep(0.15, 1.3, t * lang)); return lerp(g, c, smoothstep(-0.10, -0.02, r.y) * 0.5);
    }
    float offen = 1; float3 vorn = 0;
    UNITY_BRANCH if (steig < 1.6)
    {
        float d = 7; int n = (int)_GTSpiegelW.x; float gegen = saturate(dot(dir, normalize(_GTSonne.xz + 1e-4)) * 0.5 + 0.5);
        UNITY_LOOP for (int i = 0; i < n; i++)
        {
            float2 q = p.xz + dir * d; float4 k = tex2Dlod(_GTKarte, float4(saturate((q - _GTMap.xy) * _GTMap.zw), 0, 0)); float y = p.y + steig * d - k.r;
            if (k.g > 500)
            {
                float h = k.g - 1000; float a = saturate((h - y) / (0.4 + d * 0.02)); float2 f = float2(dot(q, float2(-dir.y, dir.x)) / 4.2, y / 3.3);
                float fen = step(0.25, frac(f.x)) * step(0.35, frac(f.y)), an = step(0.62, GTZufall(floor(f) + 3.1)); float3 w = lerp(float3(0.34, 0.31, 0.28), float3(0.10, 0.13, 0.17), fen) * (_GTHimmel.rgb + sonne * 0.35) + fen * an * nacht * float3(0.55, 0.40, 0.22);
                vorn += w * a * offen; offen *= 1 - a;
            }
            else
            {
                // Waldrand: Kronen verschieden hoch, dazwischen blitzt der Himmel durch, gegen die Sonne leuchten die Raender
                float z = GTZufall(floor(q / 2.6)), z2 = GTZufall(floor(float2(dot(q, float2(-dir.y, dir.x)) / 0.9, y / 1.4 + z * 7))); float h = (6 + 9 * z) * smoothstep(0.12, 0.45, k.a);
                float a = saturate((h - y) / (1.2 + d * 0.03)) * (0.62 + 0.38 * step(0.30, z2)) * step(0.5, h);
                float3 w = float3(0.045, 0.070, 0.026) * (0.5 + z2) * (_GTHimmel.rgb * 1.2 + sonne * (0.45 + 1.2 * gegen * gegen * z)); vorn += w * a * offen; offen *= 1 - a;
            }
            d *= 2.05;
        }
    }
    c = vorn + c * offen;
    UNITY_BRANCH if (nacht > 0.5)      // Masten ziehen als Lichtpunkte ueber Dach und Haube
        UNITY_LOOP for (int m = 0; m < (int)_GTLampN.y; m++) { float s = saturate(dot(r, normalize(_GTMastP[m].xyz - p))); c += float3(1.0, 0.86, 0.62) * (2.6 * pow(s, 900) + 0.10 * pow(s, 60)) * saturate(_GTMastP[m].w * 4); }
    return c;
}
#endif
