// Gras, rein prozedural instanziert: kein Netz, keine Liste. Aus Instanz- und Eckennummer entstehen Ort, Halm und Biegung;
// die Bodenhoehe und wo Gras wachsen darf, stehen in _GTKarte.
Shader "GT/Halm"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "GTLicht.cginc"
            float4 _HalmMitte, _HalmMass, _GTWind;      // xz Mitte | x Abstand, y Zellen je Seite, z Reichweite, w Halme je Bueschel
            struct v2f { float4 pos : SV_POSITION; half3 col : TEXCOORD0; half3 sonne : TEXCOORD1; float3 ort : TEXCOORD2; SHADOW_COORDS(3) };
            struct schein { float4 vertex; };
            float4 h4(float2 p) { float4 q = frac(p.xyxy * float4(0.1031, 0.1030, 0.0973, 0.1099)); q += dot(q, q.wzxy + 33.33); return frac((q.xxyz + q.yzzw) * q.zywx); }
            v2f vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                v2f o; UNITY_INITIALIZE_OUTPUT(v2f, o);
                uint W = (uint)_HalmMass.y, halm = vid / 5, ecke = vid % 5;
                float2 zelle = floor(_HalmMitte.xz / _HalmMass.x) + float2(iid % W, iid / W) - _HalmMass.y * 0.5;
                float4 a = h4(zelle), b = h4(zelle * 1.7 + halm * 7.31 + 3.1);
                float2 q = (zelle + a.xy) * _HalmMass.x + (b.xy - 0.5) * _HalmMass.x * 1.5;
                float4 k = tex2Dlod(_GTKarte, float4((q - _GTMap.xy) * _GTMap.zw, 0, 0));
                float d = distance(q, _WorldSpaceCameraPos.xz);
                float wuchs = smoothstep(0.35, 1.0, k.g) * (1 - smoothstep(0.1, 0.4, k.b)) * (1 - 0.8 * smoothstep(0.3, 0.7, k.a)) * saturate((_HalmMass.z - d) / (_HalmMass.z * 0.3));
                float hoehe = lerp(0.105, 0.36, smoothstep(12, 19, k.g)) * (0.55 + 0.75 * b.z) * (0.7 + 0.6 * a.z) * wuchs;
                float w = b.w * 6.2832; float2 r = float2(cos(w), sin(w)), s = float2(-r.y, r.x);
                float t = ecke < 2 ? 0 : ecke < 4 ? 0.55 : 1, seite = ecke == 4 ? 0 : (ecke & 1) ? 1 : -1;
                float breit = (0.0062 + d * 0.0008) * (1 - t * 0.45) * step(0.02, wuchs);
                float wind = (sin(_Time.y * 2.3 + dot(q, float2(0.35, 0.22))) * 0.5 + 0.5) * 0.55 * _GTWind.z;
                float2 bieg = (r * (0.25 + 0.5 * b.z) + _GTWind.xy * wind) * hoehe * t * t;
                float3 p = float3(q.x + s.x * seite * breit + bieg.x, k.r - 0.02 + hoehe * t * (1 - 0.18 * t), q.y + s.y * seite * breit + bieg.y);
                o.ort = p; o.pos = UnityWorldToClipPos(p);
                float3 n = normalize(float3(r.x * 0.45, 1, r.y * 0.45));
                half n1 = tex2Dlod(_GTWetter, float4(q / 95, 0, 0)).r, n2 = tex2Dlod(_GTWetter, float4(q.yx / 410 + 0.3, 0, 0)).r;
                half3 c = lerp(half3(0.058, 0.080, 0.022), half3(0.150, 0.178, 0.058), t) * lerp(1.45, 2.05, a.w);
                c *= lerp(half3(0.88, 0.88, 0.78), half3(1.42, 1.14, 0.84), saturate(n1 * 0.9 + n2 * 0.9 - 0.62));
                half himmel, fern; half3 amb = GTUmgebung(p, n, 0, himmel, fern);
                float3 L = _GTSonne.xyz, V = normalize(_WorldSpaceCameraPos - p);
                o.col = c * (amb + GTLampen(p, n) * 1.4) * lerp(0.8, 1, t);
                o.sonne = c * _LightColor0.rgb * (saturate(dot(n, L) * 0.7 + 0.3) + 0.9 * t * pow(saturate(dot(V, -L)), 2)) * GTWolkenschatten(p) / max(0.3, _GTNah.y);
                schein v; v.vertex = float4(p, 1);
                #if defined(SHADOWS_SCREEN) || defined(SHADOWS_DEPTH)
                    #if defined(UNITY_NO_SCREENSPACE_SHADOWS)
                        o._ShadowCoord = mul(unity_WorldToShadow[0], float4(p, 1));
                    #elif defined(SHADOWS_SCREEN)
                        o._ShadowCoord = ComputeScreenPos(o.pos);
                    #endif
                #endif
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_LIGHT_ATTENUATION(at, i, i.ort);
                return fixed4(GTDunst(i.col + i.sonne * at, i.ort), 1);
            }
            ENDCG
        }
    }
}
