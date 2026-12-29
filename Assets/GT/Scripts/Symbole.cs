using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Zeichnet die Symbole der Tasten und Menues einmal selbst (weiss auf durchsichtig), ohne Bilddateien.</summary>
    public static class Symbole
    {
        const int N = 128;
        static readonly Dictionary<string, Texture2D> alle = new Dictionary<string, Texture2D>();
        static float[] d;                                        // Abstand zur Form in Einheiten (-1 bis 1)

        static void Male(System.Func<Vector2, float> f, bool weg = false)
        {
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float a = f(new Vector2((x + 0.5f) / N * 2 - 1, (y + 0.5f) / N * 2 - 1)); int i = y * N + x; d[i] = weg ? Mathf.Max(d[i], -a) : Mathf.Min(d[i], a);
            }
        }
        static void Linie(float ax, float ay, float bx, float by, float w = 0.1f, bool weg = false)
        {
            Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by) - a; float l = Mathf.Max(1e-6f, b.sqrMagnitude);
            Male(p => (p - a - b * Mathf.Clamp01(Vector2.Dot(p - a, b) / l)).magnitude - w, weg);
        }
        static void Kreis(float x, float y, float r, bool weg = false) => Male(p => (p - new Vector2(x, y)).magnitude - r, weg);
        static void Ring(float x, float y, float r, float w, bool weg = false) => Male(p => Mathf.Abs((p - new Vector2(x, y)).magnitude - r) - w, weg);
        static void Kasten(float x, float y, float hx, float hy, float r, bool weg = false) => Male(p =>
        {
            float a = Mathf.Abs(p.x - x) - hx + r, b = Mathf.Abs(p.y - y) - hy + r; return new Vector2(Mathf.Max(a, 0), Mathf.Max(b, 0)).magnitude + Mathf.Min(Mathf.Max(a, b), 0) - r;
        }, weg);
        static void Bogen(float x, float y, float r, float von, float bis, float w)
        {
            float mx = 0, my = 0; const int S = 20;
            for (int i = 0; i <= S; i++) { float a = Mathf.Lerp(von, bis, i / (float)S) * Mathf.Deg2Rad, px = x + Mathf.Cos(a) * r, py = y + Mathf.Sin(a) * r; if (i > 0) Linie(mx, my, px, py, w); mx = px; my = py; }
        }
        static void Dreieck(Vector2 a, Vector2 b, Vector2 c) => Male(p =>
        {
            float K(Vector2 u, Vector2 v, Vector2 w) { Vector2 e = v - u, n = new Vector2(e.y, -e.x).normalized; if (Vector2.Dot(w - u, n) > 0) n = -n; return Vector2.Dot(p - u, n); }
            return Mathf.Max(K(a, b, c), Mathf.Max(K(b, c, a), K(c, a, b)));
        });

        public static Texture2D Hol(string n)
        {
            if (alle.TryGetValue(n, out var t) && t) return t;
            d = new float[N * N]; for (int i = 0; i < d.Length; i++) d[i] = 9;
            switch (n)
            {
                case "gas": Kasten(0, 0, 0.36f, 0.8f, 0.14f); for (int i = -2; i <= 2; i++) Linie(-0.18f, i * 0.27f, 0.18f, i * 0.27f, 0.055f, true); break;
                case "bremse": Kasten(0, 0, 0.8f, 0.46f, 0.14f); for (int i = -2; i <= 2; i++) Linie(i * 0.28f, -0.24f, i * 0.28f, 0.24f, 0.055f, true); break;
                case "links": Linie(0.28f, 0.6f, -0.32f, 0, 0.12f); Linie(-0.32f, 0, 0.28f, -0.6f, 0.12f); break;
                case "rechts": Linie(-0.28f, 0.6f, 0.32f, 0, 0.12f); Linie(0.32f, 0, -0.28f, -0.6f, 0.12f); break;
                case "plus": Linie(-0.5f, 0, 0.5f, 0); Linie(0, -0.5f, 0, 0.5f); break;
                case "minus": Linie(-0.5f, 0, 0.5f, 0); break;
                case "zu": Linie(-0.5f, 0.5f, 0.5f, -0.5f, 0.11f); Linie(-0.5f, -0.5f, 0.5f, 0.5f, 0.11f); break;
                case "film": Ring(0, 0, 0.72f, 0.08f); Dreieck(new Vector2(-0.22f, 0.36f), new Vector2(-0.22f, -0.36f), new Vector2(0.4f, 0)); break;
                case "pause": Kasten(-0.28f, 0, 0.15f, 0.58f, 0.07f); Kasten(0.28f, 0, 0.15f, 0.58f, 0.07f); break;
                case "start": Dreieck(new Vector2(-0.45f, 0.65f), new Vector2(-0.45f, -0.65f), new Vector2(0.65f, 0)); break;
                case "kamera": Kasten(0, -0.08f, 0.78f, 0.5f, 0.14f); Kasten(0, 0.44f, 0.28f, 0.16f, 0.08f); Ring(0, -0.08f, 0.29f, 0.055f, true); break;
                case "reset": Bogen(0, 0, 0.55f, 60, -230, 0.1f); Dreieck(new Vector2(0.02f, 0.86f), new Vector2(0.02f, 0.22f), new Vector2(-0.46f, 0.56f)); break;
                case "drift":
                    foreach (float o in new[] { -0.3f, 0.3f }) { float mx = 0, my = 0; for (int i = 0; i <= 24; i++) { float v = i / 24f, y = v * 1.5f - 0.75f, x = o + 0.32f * Mathf.Sin(v * 5.6f); if (i > 0 && i % 6 != 0) Linie(mx, my, x, y, 0.1f); mx = x; my = y; } }
                    break;
                case "flagge": Linie(-0.62f, -0.8f, -0.62f, 0.75f, 0.07f); Kasten(0.08f, 0.32f, 0.66f, 0.44f, 0.04f);
                    for (int a = 0; a < 4; a++) for (int b = 0; b < 3; b++) if ((a + b) % 2 == 1) Kasten(-0.39f + a * 0.31f, 0.58f - b * 0.26f, 0.14f, 0.12f, 0.01f, true); break;
                case "auto": Kasten(0, -0.12f, 0.8f, 0.3f, 0.14f); Linie(-0.52f, 0.14f, -0.36f, 0.5f, 0.09f); Linie(-0.36f, 0.5f, 0.36f, 0.5f, 0.09f); Linie(0.36f, 0.5f, 0.52f, 0.14f, 0.09f);
                    Kreis(-0.5f, -0.1f, 0.12f, true); Kreis(0.5f, -0.1f, 0.12f, true); Kasten(-0.54f, -0.5f, 0.15f, 0.16f, 0.05f); Kasten(0.54f, -0.5f, 0.15f, 0.16f, 0.05f); break;
                case "leute": Kreis(-0.3f, 0.36f, 0.25f); Kasten(-0.3f, -0.42f, 0.42f, 0.36f, 0.3f); Kreis(0.42f, 0.28f, 0.19f); Kasten(0.5f, -0.38f, 0.28f, 0.28f, 0.22f); break;
                case "lenkrad": Ring(0, 0, 0.68f, 0.1f); Kreis(0, -0.04f, 0.18f); Linie(-0.6f, 0.02f, 0.6f, 0.02f, 0.075f); Linie(0, 0, 0, -0.62f, 0.09f); break;
                case "regler": for (int i = 0; i < 3; i++) { float y = 0.5f - i * 0.5f, x = i == 1 ? 0.3f : -0.3f + i * 0.08f; Linie(-0.68f, y, 0.68f, y, 0.055f); Kreis(x, y, 0.19f); Kreis(x, y, 0.075f, true); } break;
                case "hilfe": Ring(0, 0, 0.74f, 0.08f); Bogen(0, 0.16f, 0.24f, 170, -60, 0.085f); Linie(0.08f, -0.06f, 0, -0.2f, 0.085f); Kreis(0, -0.45f, 0.1f); break;
                case "laden": Linie(0, 0.7f, 0, -0.1f, 0.1f); Dreieck(new Vector2(-0.42f, 0.02f), new Vector2(0.42f, 0.02f), new Vector2(0, -0.42f)); Linie(-0.6f, -0.35f, -0.6f, -0.68f, 0.09f); Linie(-0.6f, -0.68f, 0.6f, -0.68f, 0.09f); Linie(0.6f, -0.68f, 0.6f, -0.35f, 0.09f); break;
            }
            var px = new Color32[N * N]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(0.5f - d[i] * N / 2.4f)));
            t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Symbol " + n }; t.SetPixels32(px); t.Apply(true, true); return alle[n] = t;
        }
    }
}
