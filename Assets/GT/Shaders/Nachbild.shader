// Letzter Schritt ueber das ganze Bild. _Werte: x Laenge der Tempounschaerfe, y dunkle Ecken, z Saettigung, w Kontrast. _Mitte.z: Staerke des Lichtscheins, _Mitte.w: Belichtung.
// Das Bild kommt mit vollem Helligkeitsumfang (HDR) an; Filmkurve() legt es weich auf den Bildschirm, Farbtoene bleiben dabei erhalten.
Shader "Hidden/GT/Nachbild"
{
    Properties { _MainTex ("Bild", 2D) = "white" {} _Glanz ("Lichtschein", 2D) = "black" {} }
    CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Glanz; float4 _Werte, _Mitte, _MainTex_TexelSize; float _Hebel;
        half3 Vier(float2 uv, float w) { float2 t = _MainTex_TexelSize.xy * w; return (tex2D(_MainTex, uv + t).rgb + tex2D(_MainTex, uv - t).rgb + tex2D(_MainTex, uv + float2(t.x, -t.y)).rgb + tex2D(_MainTex, uv + float2(-t.x, t.y)).rgb) * 0.25; }
        // unten unveraendert, ab 0.42 immer staerker gestaucht, sehr Helles bleicht langsam aus
        half3 Filmkurve(half3 c)
        {
            half s = 0.42, d = 1 - s, m = max(c.r, max(c.g, c.b)); if (m < s) return c;
            half n = 1 - d * d / (m + d - s); c *= n / m; return lerp(n.xxx, c, 1 / (0.16 * (m - n) + 1));
        }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            half4 frag(v2f_img i) : SV_Target
            {
                float2 d = i.uv - _Mitte.xy; float r2 = dot(d, d); half3 c = tex2D(_MainTex, i.uv).rgb;
                float w = _Werte.x * smoothstep(0.035, 0.30, r2);
                UNITY_BRANCH if (w > 0.0005)
                {
                    // Richtung Fluchtpunkt verwischen, Streifenbildung durch Versatz je Bildpunkt vermeiden
                    float j = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715)))); half3 s = c;
                    for (int k = 0; k < 5; k++) s += tex2Dlod(_MainTex, float4(i.uv - d * w * 2.2 * (k + j) / 5, 0, 0)).rgb;
                    c = s / 6;
                }
                UNITY_BRANCH if (_Mitte.z > 0.001) c += tex2D(_Glanz, i.uv).rgb * _Mitte.z;
                c = Filmkurve(max(c, 0) * _Mitte.w);
                // in Anzeigewerten: S-Kurve, Saettigung, Schatten kuehl und Lichter warm
                c = sqrt(saturate(c)); half l = dot(c, half3(0.30, 0.59, 0.11));
                c = lerp(l.xxx, c, _Werte.z); c = lerp(c, c * c * (3 - 2 * c), _Werte.w); c = saturate(c);
                c += lerp(half3(-0.008, 0.002, 0.014), half3(0.016, 0.005, -0.014), l) * saturate(l * 8);
                c *= 1 - _Werte.y * smoothstep(0.10, 0.52, r2);
                c = max(c, 0); return half4(c * c, 1);
            }
            ENDCG
        }
        Pass      // 1: nur die hellen Stellen, verkleinert
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target { half3 c = min(Vier(i.uv, 1), 12); half m = max(c.r, max(c.g, c.b)); return half4(c * saturate((m - 1.1) / (m + 0.6)), 1); }
            ENDCG
        }
        Pass      // 2: weiter verkleinern
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target { return half4(Vier(i.uv, 1), 1); }
            ENDCG
        }
        Pass      // 3: weich vergroessern und aufaddieren
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target { return half4(Vier(i.uv, 0.75) * 0.8, 1); }
            ENDCG
        }
    }
}
