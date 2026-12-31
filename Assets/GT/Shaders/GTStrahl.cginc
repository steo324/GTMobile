// Volumetrisches Licht nachschlagen: _GTStrahl ist ein Raster im Sichtkegel der Hauptkamera (Scheiben nebeneinander), je Zelle das bis dorthin
// aufgesammelte Sonnenlicht im Dunst (Strahlen.shader). Braucht keine Tiefentextur: jeder Shader kennt seinen eigenen Ort.
#ifndef GT_STRAHL
#define GT_STRAHL
sampler2D _GTStrahl;
float4 _GTStrahlMass;      // x Scheiben, y Reichweite (0 = aus), zw 1/Zellen je Scheibe
float4 _GTStrahlX, _GTStrahlY, _GTStrahlZ, _GTStrahlOrt, _GTStrahlFarbe;     // Kameraachsen (X, Y durch halben Oeffnungstangens geteilt)
#define STRAHL_SPALTEN 8
float _GTNacht;                                             // nachts steht im Raster fertiges farbiges Licht (Mond, Scheinwerfer, Masten)
float4 _GTLampP[8], _GTLampF[8], _GTLampR[8], _GTMastP[6], _GTMastF[6], _GTLampN;   // P.w Staerke, F.w Breite, R.w 1 = rot; N x Lampen, y Masten

/// Lichtstaerke der Lampe i in Richtung v (von der Lampe aus): heller Kern in die Ferne, breiter Teppich davor, oben harte Kante
float GTKegel(int i, float3 v, float kern, float breit, float hoch)
{
    float3 F = _GTLampF[i].xyz, R = _GTLampR[i].xyz; float z = dot(v, F); 
    float zz = max(z, 0.05), b = _GTLampF[i].w, x = dot(v, R) / (zz * b), y = dot(v, cross(F, R)) / (zz * lerp(1, b, _GTLampR[i].w)), x2 = x * x, y2 = y * y;
    float I = kern * exp(-x2 * 60 - y2 * hoch) + breit * exp(-x2 * 6.5 - y2 * (y > 0 ? 200 : 14));
    // Fernlicht: faellt hinter 25 m langsamer ab als das Quadrat, damit man auch bei Tempo weit genug sieht
    return I * _GTLampP[i].w * (1 + zz / 25) * smoothstep(0.0, 0.4, z) * saturate(1.8 - z / 110);
}

half4 GTScheibe(float2 uv, float k)
{
    float2 raster = float2(STRAHL_SPALTEN, _GTStrahlMass.x / STRAHL_SPALTEN);
    return tex2Dlod(_GTStrahl, float4((float2(fmod(k, STRAHL_SPALTEN), floor(k / STRAHL_SPALTEN)) + uv) / raster, 0, 0));
}
half3 GTStrahlen(float3 p, float3 zurSonne)
{
    float3 v = p - _GTStrahlOrt.xyz, e = _GTStrahlOrt.xyz - _WorldSpaceCameraPos;
    UNITY_BRANCH if (_GTStrahlMass.y <= 0 || dot(e, e) > 0.01) return 0;       // aus oder andere Kamera (Spiegelung)
    float z = max(dot(v, _GTStrahlZ.xyz), 0.01);
    float2 uv = clamp(float2(dot(v, _GTStrahlX.xyz), dot(v, _GTStrahlY.xyz)) / z * 0.5 + 0.5, _GTStrahlMass.zw * 0.5, 1 - _GTStrahlMass.zw * 0.5);
    float s = min(sqrt(z / _GTStrahlMass.y), 1) * _GTStrahlMass.x - 1, k = floor(s);
    half4 a = k < 0 ? 0 : GTScheibe(uv, k), b = GTScheibe(uv, clamp(k + 1, 0, _GTStrahlMass.x - 1)), m = lerp(a, b, s - k);
    UNITY_BRANCH if (_GTNacht > 0.5) return m.rgb / (1 + 1.6 * m.g);          // Blendung weich begrenzen
    half c = saturate(dot(normalize(v), zurSonne) * 0.5 + 0.5); half c2 = c * c, c4 = c2 * c2, c8 = c4 * c4;
    // zur Sonne hin heller, aber nie so hell, dass die Strecke dahinter verschwindet
    half s0 = m.r * (0.05 + 0.24 * c8 + 0.16 * c8 * c8 * c8 * c8); return s0 / (1 + 1.1 * s0) * _GTStrahlFarbe.rgb;
}
#endif
