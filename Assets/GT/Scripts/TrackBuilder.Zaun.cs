using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    public static partial class TrackBuilder
    {
        /// <summary>Fangzaun-Querschnitt: Abstand hinter der Mauerkante (minus = ueber die Strecke) und Hoehe ueber der Mauer.</summary>
        static readonly Vector2[] ZaunForm = { new Vector2(0.16f, 0), new Vector2(0.16f, 2.3f), new Vector2(0.02f, 3.2f), new Vector2(-0.42f, 3.95f), new Vector2(-1.05f, 4.4f) };
        public const float ZaunHoehe = 5.5f, MauerHoehe = 1.1f;

        /// <summary>Oval: Fangzaun auf der Aussenmauer. Maschendraht mit Halteseilen, gebogene Pfosten und eine feste Flaeche, die Autos und Truemmer zurueckhaelt.</summary>
        static void BuildZaun(Track t)
        {
            if (t.def.oval == 0) return;
            int side = t.def.oval < 0 ? 1 : 0; float sgn = side == 0 ? -1 : 1, edgeY = Crown(t, t.halfWidth);
            var draht = new Material(Resources.Load<Material>("ShaderRefs/Zaun")) { mainTexture = Maschen() };
            var stahl = Mats.Bau(Texture2D.whiteTexture, 0.45f); stahl.color = new Color(0.42f, 0.44f, 0.46f); stahl.SetFloat("_Metallic", 0.6f);
            Vector3 Ort(int i, Vector2 f) { int a = t.Wrap(i); return P(t, a, sgn * (t.wall[side][a] + f.x), edgeY) + Vector3.up * (MauerHoehe + f.y); }
            int schritt = Mathf.Max(1, Mathf.RoundToInt(5f / t.spacing)), teil = schritt * 40;
            var pm = new PhysicsMaterial("Fangzaun") { dynamicFriction = 0.45f, staticFriction = 0.5f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Maximum, bounceCombine = PhysicsMaterialCombine.Minimum };
            for (int von = 0; von < t.N; von += teil)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                var pv = new List<Vector3>(); var pu = new List<Vector2>(); var pt = new List<int>();
                int bis = Mathf.Min(t.N, von + teil);
                for (int i = von; i < bis; i++)
                {
                    float ua = i * t.spacing, ub = ua + t.spacing, h = 0;
                    for (int k = 0; k + 1 < ZaunForm.Length; k++)
                    {
                        float h2 = h + (ZaunForm[k + 1] - ZaunForm[k]).magnitude; int s = v.Count;
                        Quad(v, uv, tri, Ort(i, ZaunForm[k]), Ort(i + 1, ZaunForm[k]), Ort(i + 1, ZaunForm[k + 1]), Ort(i, ZaunForm[k + 1]), ua, ub, side == 1);
                        uv[s] = new Vector2(ua, h); uv[s + 1] = new Vector2(ub, h); uv[s + 2] = new Vector2(ub, h2); uv[s + 3] = new Vector2(ua, h2); h = h2;
                    }
                }
                for (int i = von; i < bis; i += schritt) Pfosten(t, i, sgn, k => Ort(i, ZaunForm[k]), pv, pu, pt);
                var netz = MakeMesh(t, "Fangzaun", v, uv, tri, draht, SurfaceType.Concrete);
                netz.layer = 2; netz.GetComponent<MeshCollider>().sharedMaterial = pm;      // Kamera und Raeder tasten nicht am Netz
                MakeMesh(t, "Zaunpfosten", pv, pu, pt, stahl, null, true);
            }
        }

        /// <summary>Vierkantrohr hinter dem Netz, oben zur Strecke gebogen.</summary>
        static void Pfosten(Track t, int i, float sgn, System.Func<int, Vector3> ort, List<Vector3> v, List<Vector2> uv, List<int> tri)
        {
            const float B = 0.055f, T = 0.13f; Vector3 aus = t.right[i] * sgn, vor = Vector3.Cross(Vector3.up, aus).normalized;
            for (int k = 0; k + 1 < ZaunForm.Length; k++)
            {
                Vector3 a = ort(k), b = ort(k + 1), hoch = (b - a).normalized, tief = Vector3.Cross(vor, hoch).normalized; if (Vector3.Dot(tief, aus) < 0) tief = -tief;
                if (k == 0) a -= hoch * 0.6f;
                a += tief * 0.02f; b += tief * 0.02f;
                Vector3[] e = { -vor * B, vor * B, vor * B + tief * T, -vor * B + tief * T };
                for (int s = 0; s < 4; s++) { Vector3 p = e[s], q = e[(s + 1) % 4]; Quad(v, uv, tri, a + p, a + q, b + q, b + p, 0, 1, Vector3.Dot(Vector3.Cross(q - p, hoch), p + q - tief * T) < 0); }
            }
        }

        /// <summary>1 m x 1 m Zaun: Rautengeflecht, unten ein dickes Halteseil.</summary>
        static Texture2D Maschen()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true, false) { name = "Maschendraht", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 10, w = (y + 0.5f) / N * 10;
                float a = Mathf.Abs(Mathf.Repeat(u + w, 1) - 0.5f), b = Mathf.Abs(Mathf.Repeat(u - w, 1) - 0.5f), d = Mathf.Min(a, b) / 1.414f / 10;     // Meter bis zum naechsten Draht
                float draht = Mathf.Clamp01((0.0042f - d) * N + 0.5f), seil = Mathf.Clamp01((0.011f - Mathf.Abs((y + 0.5f) / N - 0.5f)) * N + 0.5f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Max(draht * 0.9f, seil)));
            }
            t.SetPixels32(px); t.Apply(true, true); return t;
        }
    }
}
