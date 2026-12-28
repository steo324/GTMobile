// Gemeinsames Licht der Landschaft: PBR (Unity-BRDF) + vorberechnete globale Beleuchtung + Wolkenschatten + Fernschatten + Dunst.
// Karten (Landschaft.cs, von oben gesehen): _GTKarte r Bodenhoehe, g Abstand zum Asphaltrand, b bebaut/Kies, a Baumbestand;
// _GTGI0 rgb von oben/seitlich zurueckgeworfenes Licht, a sichtbarer Himmel; _GTGI1 rgb Licht vom Boden, a Sonne (Fernschatten).
#ifndef GT_LICHT
#define GT_LICHT
#include "UnityPBSLighting.cginc"
#include "GTStrahl.cginc"
sampler2D _GTKarte, _GTGI0, _GTGI1, _GTWetter;
float4 _GTMap, _GTWolke, _GTNah;       // xy Ecke, zw 1/Groesse | xy Versatz, z 1/Kachel, w Bedeckung | x Schattenweite, y Wolkenanteil am Auto, z an
float4 _GTHimmel, _GTRand, _GTDunst, _GTSonne;     // linear; _GTDunst.a = Dichte, _GTSonne = Richtung zur Sonne

float2 GTuv(float3 p) { return (p.xz - _GTMap.xy) * _GTMap.zw; }
half GTWolkenschatten(float3 p)
{
    float2 q = p.xz + _GTSonne.xz / max(_GTSonne.y, 0.2) * (1300 - p.y) + _GTWolke.xy;
    half w = tex2Dlod(_GTWetter, float4(q * _GTWolke.z, 0, 0)).r;
    return 1 - 0.55 * smoothstep(1 - _GTWolke.w - 0.02, 1 - _GTWolke.w + 0.16, w);
}
// Umgebungslicht am Punkt p mit Normale n; hoch = Hoehe ueber dem Boden (Baumkronen sehen mehr Himmel)
half3 GTUmgebung(float3 p, float3 n, float hoch, out half himmel, out half sonneFern)
{
    float4 uv = float4(saturate(GTuv(p)), 0, 0);
    half4 a = tex2Dlod(_GTGI0, uv), b = tex2Dlod(_GTGI1, uv);
    a.a = lerp(1, a.a, _GTNah.z); b.a = lerp(1, b.a, _GTNah.z);
    himmel = lerp(a.a, 1, saturate(hoch / 18)); sonneFern = lerp(b.a, 1, saturate(hoch / 14));
    half up = n.y * 0.5 + 0.5;
    half3 sky = lerp(_GTRand.rgb * 0.75, _GTHimmel.rgb, up) * (0.35 + 0.65 * up);
    return sky * himmel + a.rgb * (1 - 0.4 * abs(n.y)) + b.rgb * (1 - up);
}
// Scheinwerfer der naechsten Autos (Lichter.cs): Lichtfarbe am Punkt p mit Normale n. Reichweite und Kegel in GTKegel (GTStrahl.cginc)
half3 GTLampen(float3 p, float3 n)
{
    half3 s = 0;
    UNITY_LOOP for (int i = 0; i < (int)_GTLampN.x; i++)
    {
        float3 v = p - _GTLampP[i].xyz; float d2 = dot(v, v); float e = GTKegel(i, v, 430, 75, 420) / (d2 + 5);
        // rauer Asphalt wirft streifendes Licht zurueck: weicher als reines Lambert
        s += lerp(half3(1.0, 0.95, 0.86), half3(1.0, 0.05, 0.03), _GTLampR[i].w) * e * (0.35 + 0.65 * saturate(-dot(v, n) / sqrt(d2 + 0.01)));
    }
    return min(s, 2.2);
}
half3 GTDunst(half3 c, float3 p)
{
    float3 d = p - _WorldSpaceCameraPos; float l = length(d) * _GTDunst.a;
    return lerp(_GTDunst.rgb, c, exp(-l * l)) + GTStrahlen(p, _GTSonne.xyz);
}

struct SurfaceOutputGT
{
    fixed3 Albedo; fixed3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha;
    float3 Ort; half Hoch; half Durch;     // Weltposition, Hoehe ueber Boden, Lichtdurchlass (Laub)
};
inline half4 LightingGT(SurfaceOutputGT s, float3 viewDir, UnityGI gi)
{
    half omr; half3 spec, diff = DiffuseAndSpecularFromMetallic(s.Albedo, s.Metallic, spec, omr);
    half4 c = UNITY_BRDF_PBS(diff, spec, omr, s.Smoothness, normalize(s.Normal), viewDir, gi.light, gi.indirect);
    // Laub: Sonne scheint von hinten durch
    c.rgb += s.Durch * s.Albedo * gi.light.color * (0.35 + 0.9 * pow(saturate(dot(viewDir, -gi.light.dir)), 3)) * saturate(0.6 - dot(s.Normal, gi.light.dir));
    c.a = 1; return c;
}
inline void LightingGT_GI(SurfaceOutputGT s, UnityGIInput data, inout UnityGI gi)
{
    half himmel, fern;
    half3 amb = GTUmgebung(s.Ort, normalize(s.Normal), s.Hoch, himmel, fern);
    float dist = distance(s.Ort, _WorldSpaceCameraPos);
    data.atten = min(data.atten, lerp(1, fern, saturate((dist - _GTNah.x * 0.7) / (_GTNah.x * 0.25))));
    Unity_GlossyEnvironmentData g = UnityGlossyEnvironmentSetup(s.Smoothness, data.worldViewDir, s.Normal, lerp(unity_ColorSpaceDielectricSpec.rgb, s.Albedo, s.Metallic));
    gi = UnityGlobalIllumination(data, s.Occlusion, s.Normal, g);
    gi.light.color *= GTWolkenschatten(s.Ort) / max(0.3, _GTNah.y);
    gi.indirect.diffuse = (amb + GTLampen(s.Ort, normalize(s.Normal)) * (1 + s.Durch * 0.5)) * s.Occlusion;
    gi.indirect.specular *= himmel;
}
#endif
