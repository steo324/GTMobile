using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Dreht Windraeder und das Riesenrad. Nur Optik.</summary>
    public class Dreher : MonoBehaviour { public Vector3 achse = Vector3.forward; public float grad = 40; void Update() => transform.Rotate(achse, grad * Time.deltaTime, Space.Self); }

    /// <summary>
    /// Bauteile fuer alles am Streckenrand. Alles landet in wenigen Netzen mit dem Material GT/Haus (Farbe je Ecke, Art je Flaeche),
    /// ein Abschnitt von 300 m kostet so nur einen Zeichenaufruf.
    /// </summary>
    public static partial class TrackBuilder
    {
        partial class Netz
        {
            /// <summary>Anderes Netz, gebaut um den Nullpunkt auf Hoehe Stadtplan.H, gedreht an diesen Ort stellen.</summary>
            public void Dazu(Netz o, Vector3 ort, Quaternion q)
            {
                int k = v.Count; var h = Vector3.up * Stadtplan.H;
                foreach (var p in o.v) v.Add(ort + q * (p - h)); foreach (var x in o.n) n.Add(q * x); foreach (var x in o.t) { var r = q * new Vector3(x.x, x.y, x.z); t.Add(new Vector4(r.x, r.y, r.z, x.w)); }
                uv.AddRange(o.uv); s.AddRange(o.s); c.AddRange(o.c); foreach (int i in o.tri) tri.Add(k + i);
            }
            public void Quader(Vector3 m, Vector3 g, Quaternion q, float art, Color f, bool unten = false)
            {
                Vector3 x = q * Vector3.right * g.x / 2, y = q * Vector3.up * g.y / 2, z = q * Vector3.forward * g.z / 2;
                Vier(m - x - y - z, m + x - y - z, m + x + y - z, m - x + y - z, Vector2.zero, new Vector2(g.x, g.y), 0, art, f); Vier(m + x - y + z, m - x - y + z, m - x + y + z, m + x + y + z, Vector2.zero, new Vector2(g.x, g.y), 0, art, f);
                Vier(m + x - y - z, m + x - y + z, m + x + y + z, m + x + y - z, Vector2.zero, new Vector2(g.z, g.y), 0, art, f); Vier(m - x - y + z, m - x - y - z, m - x + y - z, m - x + y + z, Vector2.zero, new Vector2(g.z, g.y), 0, art, f);
                Vier(m - x + y - z, m + x + y - z, m + x + y + z, m - x + y + z, Vector2.zero, new Vector2(g.x, g.z), 0, art, f); if (unten) Vier(m - x - y + z, m + x - y + z, m + x - y - z, m - x - y - z, Vector2.zero, new Vector2(g.x, g.z), 0, art, f);
            }
            /// <summary>Rohr oder Kegelstumpf von a nach b.</summary>
            public void Rohr(Vector3 a, Vector3 b, float r0, float r1, int seiten, float art, Color f, bool deckel = true)
            {
                var d = (b - a).normalized; var e = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var g = Vector3.Cross(d, e); float l = (b - a).magnitude;
                Vector3 R(int k) { float w = k * Mathf.PI * 2 / seiten; return e * Mathf.Cos(w) + g * Mathf.Sin(w); }
                for (int k = 0; k < seiten; k++)
                {
                    Vector3 p = R(k), q = R(k + 1); Nach(p + q, a + p * r0, a + q * r0, b + q * r1, b + p * r1, new Vector2(k * r0, 0), new Vector2((k + 1) * r0, l), art, f);
                    if (deckel) { Nach(d, b, b + p * r1, b + q * r1, b, Vector2.zero, Vector2.one, art, f); Nach(-d, a, a + p * r0, a + q * r0, a, Vector2.zero, Vector2.one, art, f); }
                }
            }
            public void Dreieck3(Vector3 aussen, Vector3 a, Vector3 b, Vector3 spitze, float art, Color f) => Nach(aussen, a, b, spitze, spitze, Vector2.zero, new Vector2((b - a).magnitude, (spitze - a).magnitude), art, f);
            /// <summary>Werbestreifen aus Sponsoren/banden.png; re = Leserichtung, wie sie der Betrachter sieht.</summary>
            public void Plakat(Vector3 m, Vector3 re, Vector3 hoch, float breit, float h, int marke) => Plakat(m - re * breit / 2 - hoch * h / 2, m + re * breit / 2 - hoch * h / 2, hoch * h, marke);
            public void Plakat(Vector3 links, Vector3 rechts, Vector3 hoch, int marke)
            {
                marke = ((marke % 10) + 10) % 10; float o = (2048 - marke * 204 - 3) / 2048f, u = (2048 - (marke + 1) * 204 + 3) / 2048f; Vier(links, rechts, rechts + hoch, links + hoch, new Vector2(0.004f, u), new Vector2(0.996f, o), 0, 12, Color.white);
            }
        }

        // ---------------- Naehe zur Strecke ----------------
        const float NahZelle = 40; static readonly Dictionary<long, List<int>> nahGitter = new Dictionary<long, List<int>>();
        static long NahKey(int x, int z) => ((long)x << 32) ^ (uint)z;
        static void NahAufbauen(Track t)
        {
            nahGitter.Clear(); for (int i = 0; i < t.N; i += 2) { long k = NahKey(Mathf.FloorToInt(t.center[i].x / NahZelle), Mathf.FloorToInt(t.center[i].z / NahZelle)); if (!nahGitter.TryGetValue(k, out var l)) nahGitter[k] = l = new List<int>(); l.Add(i); }
        }
        /// <summary>Abstand zur naechsten Streckenmitte, hoechstens gesucht bis rund 120 m.</summary>
        static float ZurStrecke(Track t, Vector3 p, out int bei)
        {
            int cx = Mathf.FloorToInt(p.x / NahZelle), cz = Mathf.FloorToInt(p.z / NahZelle); float best = 120 * 120; bei = -1;
            for (int a = -3; a <= 3; a++) for (int b = -3; b <= 3; b++) if (nahGitter.TryGetValue(NahKey(cx + a, cz + b), out var l)) foreach (int i in l) { float dx = t.center[i].x - p.x, dz = t.center[i].z - p.z, d = dx * dx + dz * dz; if (d < best) { best = d; bei = i; } }
            return Mathf.Sqrt(best);
        }
        public static float Abstand(Track t, Vector3 p, out int bei) => ZurStrecke(t, p, out bei);
        /// <summary>Hinter allen Mauern: kein Streckenteil naeher als seine Mauer plus Rand.</summary>
        static bool Platz(Track t, Vector3 p, float rand) { float d = ZurStrecke(t, p, out int i); if (i < 0) return true; float lat = (p.x - t.center[i].x) * t.right[i].x + (p.z - t.center[i].z) * t.right[i].z; return d > t.wall[lat < 0 ? 0 : 1][i] + rand; }
        static float Hoehe(Terrain ter, Vector3 p) => ter.SampleHeight(p) + ter.transform.position.y;
        static Quaternion Flach(Vector3 vor) { vor.y = 0; return Quaternion.LookRotation(vor.sqrMagnitude < 1e-4f ? Vector3.forward : vor); }
        static Color Bunt(System.Random r) => Color.HSVToRGB((float)r.NextDouble(), 0.35f + 0.5f * (float)r.NextDouble(), 0.25f + 0.6f * (float)r.NextDouble());
        static float Z(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();

        // ---------------- Menschen, Fahnen, Zelte, Laster ----------------
        static readonly Color[] Haut = { new Color(0.72f, 0.52f, 0.40f), new Color(0.55f, 0.36f, 0.25f), new Color(0.30f, 0.19f, 0.13f), new Color(0.80f, 0.62f, 0.50f) };
        static Color Stoff(System.Random r) => r.Next(5) == 0 ? new Color(0.55f, 0.55f, 0.53f) : Color.HSVToRGB((float)r.NextDouble(), Z(r, 0.15f, 0.8f), Mathf.Pow(Z(r, 0.15f, 0.72f), 1.6f));
        /// <summary>Figur aus runden Gliedern: Beine, Rumpf, Arme, Kopf mit Haar oder Muetze.</summary>
        static void Mensch(Netz n, Vector3 fuss, Quaternion q, System.Random r, bool sitzt, Color? jacke = null)
        {
            float k = Z(r, 0.92f, 1.07f), hu = sitzt ? 0.46f : 0.88f, schritt = sitzt ? 0 : Z(r, -0.16f, 0.16f); var c = jacke ?? Stoff(r); var ha = Haut[r.Next(Haut.Length)]; var hose = r.Next(3) == 0 ? new Color(0.20f, 0.16f, 0.10f) : new Color(0.03f, 0.04f, 0.08f); var haar = r.Next(4) == 0 ? c * 0.8f : Color.HSVToRGB(0.07f, 0.5f, Z(r, 0.01f, 0.2f)); q *= Quaternion.Euler(0, Z(r, -25, 25), 0);
            Vector3 W(float x, float y, float z) => fuss + q * new Vector3(x, y, z) * k; void Glied(Vector3 a, Vector3 b, float r0, float r1, Color f, int s = 5, bool d = false) => n.Rohr(a, b, r0 * k, r1 * k, s, 4, f, d);
            foreach (int s in new[] { -1, 1 })
            {
                if (sitzt) { Glied(W(s * 0.1f, hu, 0), W(s * 0.11f, hu, 0.42f), 0.085f, 0.07f, hose); Glied(W(s * 0.11f, hu + 0.03f, 0.42f), W(s * 0.11f, 0.02f, 0.40f), 0.065f, 0.05f, hose); } else Glied(W(s * 0.12f, 0, s * schritt), W(s * 0.09f, hu, 0), 0.055f, 0.095f, hose);
                Glied(W(s * 0.21f, hu + 0.52f, 0), W(s * 0.27f, hu + 0.24f, 0.03f - s * schritt * 0.5f), 0.055f, 0.045f, c); Glied(W(s * 0.27f, hu + 0.25f, 0.03f - s * schritt * 0.5f), W(s * 0.25f, hu + 0.02f, 0.10f - s * schritt), 0.042f, 0.035f, ha);
            }
            Glied(W(0, hu - 0.06f, 0), W(0, hu + 0.38f, 0), 0.155f, 0.19f, c, 7); Glied(W(0, hu + 0.38f, 0), W(0, hu + 0.60f, 0), 0.19f, 0.07f, c, 7); Glied(W(0, hu + 0.60f, 0.01f), W(0, hu + 0.74f, 0.01f), 0.06f, 0.10f, ha, 6); Glied(W(0, hu + 0.74f, 0.01f), W(0, hu + 0.80f, 0), 0.10f, 0.105f, haar, 6); Glied(W(0, hu + 0.80f, 0), W(0, hu + 0.88f, -0.01f), 0.105f, 0.05f, haar, 6, true);
        }
        static void Fahne(Netz n, Vector3 fuss, float hoch, Vector3 wind, Color f)
        {
            n.Rohr(fuss, fuss + Vector3.up * hoch, 0.05f, 0.03f, 5, 4, Grau * 1.4f, false); var a = fuss + Vector3.up * (hoch - 1.05f); wind.y = 0; wind.Normalize(); var quer = Vector3.Cross(Vector3.up, wind);
            for (int k = 0; k < 4; k++) { Vector3 S(int i) => a + wind * i * 0.42f + quer * Mathf.Sin(i * 1.7f + fuss.x) * 0.10f - Vector3.up * i * i * 0.012f; Vector3 p = S(k), q = S(k + 1), h = Vector3.up; var c = k == 1 || k == 2 ? f : Color.Lerp(f, Color.white, 0.75f); n.Nach(quer, p, q, q + h, p + h, Vector2.zero, Vector2.one, 4, c); n.Nach(-quer, p, q, q + h, p + h, Vector2.zero, Vector2.one, 4, c); }
        }
        static void Zelt(Netz n, Vector3 m, Quaternion q, float b, float l, float h, Color f)
        {
            Vector3 W(float x, float y, float z) => m + q * new Vector3(x, y, z); foreach (int s in new[] { -1, 1 }) { n.Nach(q * new Vector3(s, 0.6f, 0), W(s * b / 2, -0.1f, -l / 2), W(s * b / 2, -0.1f, l / 2), W(0, h, l / 2), W(0, h, -l / 2), Vector2.zero, new Vector2(l, h), 4, f); n.Dreieck3(q * new Vector3(0, 0, s), W(-b / 2, -0.1f, s * l / 2), W(b / 2, -0.1f, s * l / 2), W(0, h, s * l / 2), 4, f * 0.75f); }
        }
        /// <summary>Pavillon mit Spitzdach.</summary>
        static void Pavillon(Netz n, Vector3 m, Quaternion q, float b, Color f)
        {
            Vector3 W(float x, float y, float z) => m + q * new Vector3(x, y, z); float h = b / 2; foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) n.Quader(W(x * (h - 0.1f), 1.2f, z * (h - 0.1f)), new Vector3(0.08f, 2.6f, 0.08f), q, 4, Grau * 1.5f);
            for (int s = 0; s < 4; s++) { var e = q * Quaternion.Euler(0, s * 90, 0); Vector3 a = m + e * new Vector3(-h, 2.4f, h), c = m + e * new Vector3(h, 2.4f, h); n.Dreieck3(e * new Vector3(0, 1, 1), a, c, m + Vector3.up * (2.4f + b * 0.32f), 4, s % 2 == 0 ? f : Color.Lerp(f, Color.white, 0.7f)); n.Nach(e * Vector3.forward, a, c, c + Vector3.down * 0.35f, a + Vector3.down * 0.35f, Vector2.zero, Vector2.one, 4, f); n.Dreieck3(e * new Vector3(0, -1, -1), a, c, m + Vector3.up * (2.4f + b * 0.32f), 4, f * 0.5f); }
        }
        static void Raeder(Netz n, Vector3 m, Quaternion q, float halb, params float[] z) { foreach (float a in z) foreach (int s in new[] { -1, 1 }) { var p = m + q * new Vector3(s * (halb - 0.13f), 0.45f, a); n.Rohr(p - q * Vector3.right * 0.14f, p + q * Vector3.right * 0.14f, 0.45f, 0.45f, 9, 4, Dunkel * 0.6f); } }
        static void Lkw(Netz n, Vector3 m, Quaternion q, int marke, System.Random r)
        {
            var d = Sponsoren.Alle[marke % 10]; Vector3 W(float x, float y, float z) => m + q * new Vector3(x, y, z); var re = q * Vector3.right; var vo = q * Vector3.forward;
            n.Quader(W(0, 2.45f, -1.5f), new Vector3(2.5f, 2.9f, 12), q, 4, d.a); n.Quader(W(0, 0.85f, -1.5f), new Vector3(1.1f, 0.35f, 12), q, 4, Dunkel); n.Quader(W(0, 1.9f, 6.2f), new Vector3(2.4f, 2.6f, 2.1f), q, 4, d.b); n.Quader(W(0, 2.45f, 7.22f), new Vector3(2.1f, 0.95f, 0.1f), q, 4, Dunkel); n.Quader(W(0, 0.75f, 7.3f), new Vector3(2.4f, 0.5f, 0.2f), q, 4, Dunkel * 2);
            n.Plakat(W(1.27f, 2.5f, -1.5f), vo, Vector3.up, 11.4f, 2.3f, marke); n.Plakat(W(-1.27f, 2.5f, -1.5f), -vo, Vector3.up, 11.4f, 2.3f, marke); Raeder(n, m, q, 1.25f, 6.1f, 3.6f, -4.2f, -5.4f, -6.6f);
        }
        static void Wohnwagen(Netz n, Vector3 m, Quaternion q, System.Random r)
        {
            Vector3 W(float x, float y, float z) => m + q * new Vector3(x, y, z); var f = Bunt(r); n.Quader(W(0, 1.55f, 0), new Vector3(2.2f, 2.1f, 5.4f), q, 4, Weiss * 1.1f); n.Quader(W(0, 1.2f, 0), new Vector3(2.24f, 0.3f, 5.44f), q, 4, f); n.Quader(W(0, 1.95f, 0), new Vector3(2.23f, 0.6f, 3.4f), q, 4, Dunkel); Raeder(n, m - Vector3.up * 0.1f, q, 1.1f, -0.4f);
            if (r.Next(2) == 0) { n.Nach(Vector3.up, W(1.1f, 2.5f, -1.8f), W(1.1f, 2.5f, 1.8f), W(3.4f, 2.05f, 1.8f), W(3.4f, 2.05f, -1.8f), Vector2.zero, Vector2.one, 4, f); n.Nach(Vector3.down, W(1.1f, 2.5f, -1.8f), W(1.1f, 2.5f, 1.8f), W(3.4f, 2.05f, 1.8f), W(3.4f, 2.05f, -1.8f), Vector2.zero, Vector2.one, 4, f); foreach (int s in new[] { -1, 1 }) n.Quader(W(3.35f, 1, s * 1.75f), new Vector3(0.05f, 2.1f, 0.05f), q, 4, Grau * 1.5f); }
        }
        static void Ballon(Netz n, Vector3 m, float r, Color a, Color b, int marke)
        {
            const int S = 16, R = 9; Vector3 K(int s, int k) { float w = s * Mathf.PI * 2 / S, u = k / (float)R, ho = Mathf.Lerp(-1.28f, 1, u), rad = u < 0.42f ? Mathf.Lerp(0.16f, 0.93f, Mathf.Sin(u / 0.42f * Mathf.PI / 2)) : Mathf.Sqrt(Mathf.Max(0, 1 - ho * ho)) * 1.0f; if (u < 0.42f && ho > -0.3f) rad = Mathf.Max(rad, Mathf.Sqrt(1 - ho * ho) * 0.98f); return m + new Vector3(Mathf.Cos(w) * rad, ho, Mathf.Sin(w) * rad) * r; }
            for (int s = 0; s < S; s++) for (int k = 0; k < R; k++) { Vector3 p = K(s, k), q = K(s + 1, k), u = K(s + 1, k + 1), v = K(s, k + 1); n.Nach((p + q + u + v) / 4 - m, p, q, u, v, Vector2.zero, Vector2.one, 4, k == 5 ? Weiss : (s / 2) % 2 == 0 ? a : b); }
            for (int k = 0; k < 4; k++) { float w = k * Mathf.PI / 2 + 0.4f; var e = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)); n.Plakat(m + e * r * 1.03f + Vector3.up * r * 0.1f, Vector3.Cross(Vector3.up, -e), Vector3.up, r * 1.0f, r * 0.2f, marke); }
            n.Quader(m + Vector3.down * r * 1.72f, new Vector3(0.17f, 0.14f, 0.17f) * r, Quaternion.identity, 4, new Color(0.32f, 0.19f, 0.09f), true); for (int k = 0; k < 4; k++) { var o = new Vector3(k < 2 ? 1 : -1, 0, k % 2 == 0 ? 1 : -1); n.Rohr(m + Vector3.down * r * 1.66f + o * r * 0.075f, m + Vector3.down * r * 1.25f + o * r * 0.11f, 0.05f, 0.05f, 3, 4, Dunkel, false); }
        }

        // ---------------- Windrad, Strommast, Riesenrad ----------------
        static void Windrad(Track t, Material haus, Netz n, Vector3 fuss, float hoch, float dreh)
        {
            var w = new Color(0.8f, 0.8f, 0.79f); var q = Quaternion.Euler(0, dreh, 0); n.Rohr(fuss - Vector3.up * 3, fuss + Vector3.up * hoch, 2.1f, 1.1f, 12, 4, w); var nabe = fuss + Vector3.up * (hoch + 0.6f); n.Quader(nabe - q * Vector3.forward * 1.5f, new Vector3(2.6f, 2.7f, 7), q, 4, w, true); n.Quader(nabe - q * Vector3.forward * 3 + Vector3.up * 1.6f, Vector3.one * 0.5f, q, 10, new Color(1, 0.05f, 0.02f)); Sperren.Add(new Vector3(fuss.x, fuss.z, 9));
            var r = new Netz(); r.Rohr(new Vector3(0, 0, -0.4f), new Vector3(0, 0, 1.4f), 1.2f, 0.5f, 10, 4, w); float l = hoch * 0.52f;
            for (int k = 0; k < 3; k++) { var e = Quaternion.Euler(0, 0, k * 120); Vector3 B(float x, float y, float z) => e * new Vector3(x, y, z); for (int s = -1; s <= 1; s += 2) { r.Nach(new Vector3(0, 0, s), B(-0.5f, 0.6f, s * 0.2f), B(0.5f, 0.6f, s * 0.2f), B(1.6f, l * 0.22f, s * 0.12f), B(-0.6f, l * 0.22f, s * 0.12f), Vector2.zero, Vector2.one, 4, w); r.Nach(new Vector3(0, 0, s), B(-0.6f, l * 0.22f, s * 0.12f), B(1.6f, l * 0.22f, s * 0.12f), B(0.1f, l, 0), B(-0.3f, l, 0), Vector2.zero, Vector2.one, 4, w); } }
            var g = r.Fertig(t, "Rotor", haus); g.transform.SetPositionAndRotation(nabe + q * Vector3.forward * 2.4f, q * Quaternion.Euler(0, 0, dreh * 7)); g.AddComponent<Dreher>().grad = 55;
        }
        static void Strommasten(Netz n, Terrain ter, List<Vector3> orte)
        {
            var c = new Color(0.36f, 0.38f, 0.39f); const float H = 27; Vector3 F(int i) { var p = orte[i]; p.y = Hoehe(ter, p); return p; }
            for (int i = 0; i < orte.Count; i++)
            {
                var f = F(i); var lauf = Flach(orte[Mathf.Min(i + 1, orte.Count - 1)] - orte[Mathf.Max(0, i - 1)]); Vector3 re = lauf * Vector3.right, vo = lauf * Vector3.forward; Sperren.Add(new Vector3(f.x, f.z, 5));
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) n.Rohr(f + re * a * 2.1f + vo * b * 2.1f - Vector3.up, f + re * a * 0.3f + vo * b * 0.3f + Vector3.up * H, 0.12f, 0.08f, 4, 4, c, false);
                for (int k = 0; k < 5; k++) { float y0 = k * 5, y1 = y0 + 5, w0 = Mathf.Lerp(2.1f, 0.3f, y0 / H), w1 = Mathf.Lerp(2.1f, 0.3f, y1 / H); foreach (int b in new[] { -1, 1 }) { n.Rohr(f + re * w0 + vo * b * w0 + Vector3.up * y0, f - re * w1 + vo * b * w1 + Vector3.up * y1, 0.06f, 0.06f, 3, 4, c, false); n.Rohr(f + vo * w0 + re * b * w0 + Vector3.up * y0, f - vo * w1 + re * b * w1 + Vector3.up * y1, 0.06f, 0.06f, 3, 4, c, false); } }
                foreach (var (y, w) in new[] { (18.5f, 5.2f), (24f, 3.9f) }) n.Quader(f + Vector3.up * y, new Vector3(w * 2, 0.3f, 0.3f), lauf, 4, c, true);
                if (i + 1 == orte.Count) continue; var g = F(i + 1); foreach (var (y, w) in new[] { (17.8f, 5f), (23.3f, 3.7f) }) foreach (int s in new[] { -1, 1 })
                    { Vector3 A(float u) => Vector3.Lerp(f, g, u) + re * s * w + Vector3.up * (y - 5.5f * 4 * u * (1 - u)); for (int k = 0; k < 6; k++) n.Rohr(A(k / 6f), A((k + 1) / 6f), 0.035f, 0.035f, 3, 4, Dunkel, false); }
            }
        }
        static void Riesenrad(Track t, Material haus, Netz n, Vector3 fuss, Quaternion q)
        {
            const float R = 21; var mitte = fuss + Vector3.up * (R + 4); Vector3 re = q * Vector3.right, vo = q * Vector3.forward; Sperren.Add(new Vector3(fuss.x, fuss.z, 20));
            foreach (int s in new[] { -1, 1 }) foreach (int u in new[] { -1, 1 }) n.Rohr(fuss + vo * s * 3.4f + re * u * 9 - Vector3.up * 2, mitte + vo * s * 2, 0.4f, 0.3f, 6, 4, Weiss); n.Rohr(mitte - vo * 2.3f, mitte + vo * 2.3f, 0.7f, 0.7f, 10, 4, new Color(0.7f, 0.1f, 0.08f)); n.Quader(fuss + Vector3.up * 0.2f, new Vector3(22, 1.2f, 9), q, 4, Grau * 1.4f);
            var r = new Netz(); const int G = 18;
            for (int k = 0; k < G; k++)
            {
                float a = k * Mathf.PI * 2 / G, b = (k + 1) * Mathf.PI * 2 / G; Vector3 K(float w, float ra, float z) => new Vector3(Mathf.Cos(w) * ra, Mathf.Sin(w) * ra, z); var f = Color.HSVToRGB(k / (float)G, 0.75f, 0.7f);
                foreach (int s in new[] { -1, 1 }) { r.Rohr(K(a, R, s * 1.5f), K(b, R, s * 1.5f), 0.16f, 0.16f, 4, 4, Weiss, false); r.Rohr(K(a, 0.6f, s * 1.5f), K(a, R, s * 1.5f), 0.08f, 0.08f, 3, 4, Weiss, false); r.Quader(K(a, R, s * 1.55f), Vector3.one * 0.35f, Quaternion.identity, 8, Leucht); }
                r.Rohr(K(a, R, -1.5f), K(a, R, 1.5f), 0.1f, 0.1f, 4, 4, Weiss, false); r.Rohr(K(a, R - 0.9f, -1f), K(a, R - 0.9f, 1f), 1.15f, 1.15f, 8, 4, f);
            }
            var g = r.Fertig(t, "Riesenrad", haus); g.transform.SetPositionAndRotation(mitte, q); g.AddComponent<Dreher>().grad = 6;
        }

        // ---------------- Haeuser fuer Doerfer und Highway ----------------
        static readonly Color[] Ziegel = { new Color(0.36f, 0.13f, 0.08f), new Color(0.42f, 0.18f, 0.10f), new Color(0.16f, 0.16f, 0.17f), new Color(0.28f, 0.15f, 0.10f) };
        /// <summary>Wohnhaus oder Scheune mit Satteldach, First laengs (z).</summary>
        static void Giebelhaus(Netz n, GameObject phys, Vector3 ort, Quaternion q, float b, float l, int stock, Color wand, Color dach, float saat, bool scheune)
        {
            float h = 0.5f + stock * 3.3f, d = b * 0.42f, u = 0.6f; Vector3 W(float x, float y, float z) => ort + q * new Vector3(x, y, z); if (scheune) n.Quader(W(0, h / 2 - 1, 0), new Vector3(b, h + 2, l), q, 4, wand); else { var r = new Netz(); r.Bau(new Rect(-b / 2, -l / 2, b, l), 4.2f, 4.2f + h - 0.3f, saat, 0, wand, false); n.Dazu(r, ort - Vector3.up * 3.9f, q); n.Quader(W(0, -0.8f, 0), new Vector3(b + 0.1f, 2.4f, l + 0.1f), q, 4, Grau); }
            foreach (int s in new[] { -1, 1 })
            {
                n.Nach(q * new Vector3(s, 1.1f, 0), W(s * (b / 2 + u), h - u * 0.84f, -l / 2 - u), W(s * (b / 2 + u), h - u * 0.84f, l / 2 + u), W(0, h + d, l / 2 + u), W(0, h + d, -l / 2 - u), Vector2.zero, new Vector2(l, b * 0.6f), 4, dach); n.Nach(q * new Vector3(-s, -1.1f, 0), W(s * (b / 2 + u), h - u * 0.84f, -l / 2 - u), W(s * (b / 2 + u), h - u * 0.84f, l / 2 + u), W(0, h + d - 0.12f, l / 2 + u), W(0, h + d - 0.12f, -l / 2 - u), Vector2.zero, Vector2.one, 4, dach * 0.6f);
                n.Dreieck3(q * Vector3.forward * s, W(-b / 2, h - 0.01f, s * l / 2), W(b / 2, h - 0.01f, s * l / 2), W(0, h + d - 0.1f, s * l / 2), 4, wand);
            }
            if (scheune) foreach (int s in new[] { -1, 1 }) { n.Quader(W(0, 1.7f, s * (l / 2 + 0.05f)), new Vector3(3.6f, 3.6f, 0.08f), q, 4, wand * 0.55f); n.Quader(W(0, 1.7f, s * (l / 2 + 0.1f)), new Vector3(0.15f, 3.6f, 0.06f), q, 4, Weiss); n.Quader(W(0, 3.5f, s * (l / 2 + 0.1f)), new Vector3(3.7f, 0.18f, 0.06f), q, 4, Weiss); }
            else { n.Quader(W(b / 2 + 0.05f, 1.05f, l * 0.18f), new Vector3(0.1f, 2.2f, 1.1f), q, 4, new Color(0.22f, 0.11f, 0.05f)); n.Quader(W(b * 0.2f, h + d * 0.75f, -l * 0.25f), new Vector3(0.7f, 2.2f, 0.7f), q, 4, Ziegel[0]); }
            Koerper(phys, ort + Vector3.up * (h + d * 0.4f) / 2, new Vector3(b, h + d * 0.4f, l), q); Sperren.Add(new Vector3(ort.x, ort.z, Mathf.Max(b, l) * 0.5f + 2));
        }
        /// <summary>Gedrehter Quader als Hindernis; ein eigenes Objekt je Haus, alle ohne Bild.</summary>
        static void Koerper(GameObject unter, Vector3 m, Vector3 g, Quaternion q)
        {
            if (!unter) return; var o = new GameObject("Koerper") { layer = HausEbene }; o.transform.SetParent(unter.transform, false); o.transform.SetPositionAndRotation(m, q); o.AddComponent<BoxCollider>().size = g; o.AddComponent<SurfaceTag>().type = SurfaceType.Concrete;
        }
        static GameObject Koerpersammler(Track t) { var g = new GameObject("Hauskoerper") { layer = HausEbene }; g.transform.SetParent(t.root.transform, false); return g; }
    }
}
