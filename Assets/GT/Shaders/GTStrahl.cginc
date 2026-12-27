// Volumetrisches Licht nachschlagen: _GTStrahl ist ein Raster im Sichtkegel der Hauptkamera (Scheiben nebeneinander), je Zelle das bis dorthin
// aufgesammelte Sonnenlicht im Dunst (Strahlen.shader). Braucht keine Tiefentextur: jeder Shader kennt seinen eigenen Ort.
#ifndef GT_STRAHL
#define GT_STRAHL
sampler2D _GTStrahl;
float4 _GTStrahlMass;      // x Scheiben, y Reichweite (0 = aus), zw 1/Zellen je Scheibe
float4 _GTStrahlX, _GTStrahlY, _GTStrahlZ, _GTStrahlOrt, _GTStrahlFarbe;     // Kameraachsen (X, Y durch halben Oeffnungstangens geteilt)
#define STRAHL_SPALTEN 8

float GTScheibe(float2 uv, float k)
{
    float2 raster = float2(STRAHL_SPALTEN, _GTStrahlMass.x / STRAHL_SPALTEN);
    return tex2Dlod(_GTStrahl, float4((float2(fmod(k, STRAHL_SPALTEN), floor(k / STRAHL_SPALTEN)) + uv) / raster, 0, 0)).r;
}
half3 GTStrahlen(float3 p, float3 zurSonne)
{
    float3 v = p - _GTStrahlOrt.xyz, e = _GTStrahlOrt.xyz - _WorldSpaceCameraPos;
    UNITY_BRANCH if (_GTStrahlMass.y <= 0 || dot(e, e) > 0.01) return 0;       // aus oder andere Kamera (Spiegelung)
    float z = max(dot(v, _GTStrahlZ.xyz), 0.01);
    float2 uv = clamp(float2(dot(v, _GTStrahlX.xyz), dot(v, _GTStrahlY.xyz)) / z * 0.5 + 0.5, _GTStrahlMass.zw * 0.5, 1 - _GTStrahlMass.zw * 0.5);
    float s = min(sqrt(z / _GTStrahlMass.y), 1) * _GTStrahlMass.x - 1, k = floor(s);
    float a = k < 0 ? 0 : GTScheibe(uv, k), b = GTScheibe(uv, clamp(k + 1, 0, _GTStrahlMass.x - 1));
    half c = saturate(dot(normalize(v), zurSonne) * 0.5 + 0.5); half c2 = c * c, c4 = c2 * c2, c8 = c4 * c4;
    return lerp(a, b, s - k) * (0.05 + 0.42 * c8 + 0.45 * c8 * c8 * c8 * c8) * _GTStrahlFarbe.rgb;
}
#endif
