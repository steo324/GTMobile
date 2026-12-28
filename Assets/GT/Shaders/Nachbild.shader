// Letzter Schritt ueber das ganze Bild. _Werte: x Laenge der Tempounschaerfe, y dunkle Ecken, z Saettigung, w Kontrast.
Shader "Hidden/GT/Nachbild"
{
    Properties { _MainTex ("Bild", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _Werte, _Mitte;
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
                // in Anzeigewerten: S-Kurve, Saettigung, Schatten kuehl und Lichter warm
                c = sqrt(saturate(c)); half l = dot(c, half3(0.30, 0.59, 0.11));
                c = lerp(l.xxx, c, _Werte.z); c = lerp(c, c * c * (3 - 2 * c), _Werte.w); c = saturate(c);
                c += lerp(half3(-0.008, 0.002, 0.014), half3(0.016, 0.005, -0.014), l) * saturate(l * 8);
                c *= 1 - _Werte.y * smoothstep(0.10, 0.52, r2);
                c = max(c, 0); return half4(c * c, 1);
            }
            ENDCG
        }
    }
}
