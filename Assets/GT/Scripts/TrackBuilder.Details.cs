using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Leben am Streckenrand: Werbebanden, Boxenanlage, Tribuenen mit Zuschauern, Streckenposten, Sponsorenbruecken, Zeltplaetze, Ballons, Riesenrad, Windraeder;
    /// auf der Landstrasse Doerfer, Hoefe, Tankstelle, Leitpfosten, Kurventafeln; in der Stadt Baenke, Haltestellen, Kuebel.
    /// Alles in Stuecken von 300 m mit einem Material (GT/Haus), Zuschauer getrennt und ohne Schatten.
    /// </summary>
    public static partial class TrackBuilder
    {
        public static readonly List<Vector3> raenge = new List<Vector3>(); public static Vector3? boxen;      // Orte fuer Kulisse.cs
        public static int zuschauer, banden;      // fuer den Test
        class Rand
        {
            public Track t; public Material haus; public Terrain ter; public GameObject phys; public System.Random r; public Vector3 wind = new Vector3(0.87f, 0, 0.49f); readonly Dictionary<int, Netz> bau = new Dictionary<int, Netz>(), leute = new Dictionary<int, Netz>();
            static Netz Hol(Dictionary<int, Netz> d, int k) { if (!d.TryGetValue(k, out var n)) d[k] = n = new Netz(); return n; }
            public Netz B(int i) => Hol(bau, t.Wrap(i) / 150); public Netz L(int i) => Hol(leute, t.Wrap(i) / 150);
            public void Fertig() { foreach (var kv in bau) kv.Value.Fertig(t, "Streckenrand", haus); foreach (var kv in leute) { var g = kv.Value.Fertig(t, "Zuschauer", haus, false); if (g) g.layer = LeuteEbene; } LeuteWeite(); }
            public Vector3 Boden(Vector3 p) { p.y = Hoehe(ter, p); return p; }
        }
        const int LeuteEbene = 11;      // Menschen nur in der Naehe zeichnen, in der Ferne reichen die bunten Sitzreihen
        static void LeuteWeite() { var c = Camera.main; if (!c) return; var d = c.layerCullDistances; d[LeuteEbene] = Grafik.Stufe switch { 0 => 160, 1 => 260, 2 => 420, _ => 700 }; c.layerCullDistances = d; }
        static Rand NeuerRand(Track t) { zuschauer = banden = 0; raenge.Clear(); boxen = null; return new Rand { t = t, haus = HausMat(), ter = t.root.GetComponentInChildren<Terrain>(), phys = Koerpersammler(t), r = new System.Random(t.def.id.GetHashCode() & 0xffff ^ 99) }; }

        static void BuildDetails(Track t)
        {
            var a = NeuerRand(t); BoxenAnlage(a); Startbruecke(a); Banden(a); Sponsorenbruecken(a); Posten(a); Kurventribuenen(a); Umland(a); a.Fertig();
        }

        // ---------------- Zuschauer und Tribuenen ----------------
        /// <summary>Sitzender Zuschauer, nur was man von der Strecke sieht (8 Flaechen). q blickt zur Strecke.</summary>
        static void Zuschauer(Netz n, Vector3 p, Quaternion q, System.Random r, bool steht)
        {
            float k = Z(r, 0.9f, 1.1f), h = steht ? 1.36f : 0.56f; p += q * new Vector3(Z(r, -0.06f, 0.06f), 0, 0); q *= Quaternion.Euler(0, Z(r, -22, 22), 0); Vector3 re = q * Vector3.right, vo = q * Vector3.forward, up = Vector3.up; var c = r.Next(6) == 0 ? Sponsoren.Alle[r.Next(10)].a * 0.7f : Stoff(r); var ha = Haut[r.Next(4)]; var haar = r.Next(4) == 0 ? c : Color.HSVToRGB(0.07f, 0.5f, Z(r, 0.01f, 0.2f)); var hose = new Color(0.04f, 0.05f, 0.09f); zuschauer++;
            // Koerper als sich verjuengende Kaesten: Schultern breiter als die Huefte, zum Hals schmal
            void Teil(Vector3 u, float b, float b1, float ho, float ti, Color f, Color oben, bool deckel) { Vector3 x = re * b / 2, z = vo * ti / 2, X = re * b1 / 2, Zz = vo * ti * (0.35f + 0.65f * Mathf.Min(1, b1 / b)) / 2, y = up * ho; n.Nach(vo, u + x + z, u - x + z, u - X + Zz + y, u + X + Zz + y, Vector2.zero, Vector2.one, 4, f); n.Nach(re, u + x - z, u + x + z, u + X + Zz + y, u + X - Zz + y, Vector2.zero, Vector2.one, 4, f); n.Nach(-re, u - x + z, u - x - z, u - X - Zz + y, u - X + Zz + y, Vector2.zero, Vector2.one, 4, f); if (deckel) n.Nach(up, u - X + y - Zz, u + X + y - Zz, u + X + y + Zz, u - X + y + Zz, Vector2.zero, Vector2.one, 4, oben); }
            float hu = steht ? 0.82f * k : 0; if (steht) Teil(p, 0.26f, 0.32f, hu, 0.2f, hose, hose, false); else Teil(p + vo * 0.22f - up * 0.02f, 0.34f, 0.34f, 0.15f, 0.4f, hose, hose, true);
            float ru = h * k - hu; Teil(p + up * hu, 0.32f, 0.43f, ru * 0.72f, 0.24f, c, c, false); Teil(p + up * (hu + ru * 0.72f), 0.43f, 0.12f, ru * 0.28f, 0.24f, c, c, true); Teil(p + up * (h * k + 0.02f), 0.13f, 0.19f, 0.16f, 0.18f, ha, ha, false); Teil(p + up * (h * k + 0.18f), 0.20f, 0.13f, 0.08f, 0.2f, haar, haar, true);
            if (r.Next(9) == 0) { var a = p + up * (h * k - 0.1f) + re * 0.24f; n.Vier(a - re * 0.05f + vo * 0.1f, a + re * 0.07f + vo * 0.1f, a + re * 0.12f + vo * 0.1f + up * 0.6f, a + vo * 0.1f + up * 0.6f, Vector2.zero, Vector2.one, 0, 4, c); }      // Arm hoch
        }
        static float Dichte() => Grafik.Stufe switch { 0 => 0.25f, 1 => 0.5f, 2 => 0.68f, _ => 0.8f };

        /// <summary>Ein Tribuenenstueck: fuss = Mitte der Vorderkante am Boden, q blickt zur Strecke.</summary>
        static void Tribuene(Rand a, Netz n, Netz l, Vector3 fuss, Quaternion q, float breit, int reihen, bool dach, Color sitz, int marke, float sockel = 1.1f)
        {
            raenge.Add(fuss + Vector3.up * 3);
            Vector3 W(float x, float y, float z) => fuss + q * new Vector3(x, y, -z); float d = Dichte(); const float T = 0.95f, S = 0.48f;
            n.Quader(W(0, sockel / 2 - 1.5f, -0.1f), new Vector3(breit, sockel + 3, 0.25f), q, 4, Grau); n.Plakat(W(0, sockel - 0.42f, -0.24f), q * Vector3.left, Vector3.up, Mathf.Min(breit - 0.4f, 4.1f), 0.8f, marke); if (breit > 9) n.Plakat(W(-breit / 2 + 2.2f, sockel - 0.42f, -0.24f), q * Vector3.left, Vector3.up, 4.1f, 0.8f, marke + 3);
            n.Rohr(W(-breit / 2, sockel + 0.95f, -0.1f), W(breit / 2, sockel + 0.95f, -0.1f), 0.035f, 0.035f, 4, 4, Grau * 1.6f, false);
            for (int s = 0; s < reihen; s++)
            {
                float y = sockel + s * S, z = 0.5f + s * T; n.Quader(W(0, y - 0.6f, z + T / 2), new Vector3(breit, 1.2f, T), q, 4, Grau * 1.15f);
                n.Quader(W(0, y + 0.22f, z + 0.62f), new Vector3(breit - 1.3f, 0.44f, 0.5f), q, 4, s % 2 == 0 ? sitz : sitz * 0.85f); for (float x = -breit / 2 + 0.95f; x < breit / 2 - 0.8f; x += 0.62f) if (a.r.NextDouble() < d) { bool st = a.r.Next(7) == 0; Zuschauer(l, W(x + Z(a.r, -0.08f, 0.08f), y + (st ? 0 : 0.44f), z + (st ? 0.3f : 0.6f)), q, a.r, st); }
            }
            float ho = sockel + reihen * S, ti = 0.5f + reihen * T; n.Quader(W(0, (ho + 1) / 2 - 1.5f, ti + 0.1f), new Vector3(breit, ho + 4.2f, 0.3f), q, 4, sitz * 0.8f); foreach (int s in new[] { -1, 1 }) n.Nach(q * new Vector3(s, 0, 0), W(s * breit / 2, -2, 0), W(s * breit / 2, -2, ti), W(s * breit / 2, ho, ti), W(s * breit / 2, sockel - 0.5f, 0), Vector2.zero, new Vector2(ti, ho), 4, Grau);
            if (!dach) return; float dh = ho + 3.4f; foreach (int s in new[] { -1, 1 }) { n.Rohr(W(s * (breit / 2 - 0.6f), ho - 1, ti), W(s * (breit / 2 - 0.6f), dh + 0.2f, ti), 0.16f, 0.14f, 6, 4, Grau * 1.5f, false); n.Rohr(W(s * (breit / 2 - 0.6f), ho + 0.6f, ti), W(s * (breit / 2 - 0.6f), dh + 0.5f, ti * 0.4f), 0.08f, 0.08f, 5, 4, Grau * 1.5f, false); }
            var v0 = W(-breit / 2, dh + 0.9f, 0.2f); var v1 = W(breit / 2, dh + 0.9f, 0.2f); var h0 = W(-breit / 2, dh, ti + 0.8f); var h1 = W(breit / 2, dh, ti + 0.8f); n.Nach(Vector3.up, v0, v1, h1, h0, Vector2.zero, new Vector2(breit, ti), 4, Weiss); n.Nach(Vector3.down, v0 - Vector3.up * 0.2f, v1 - Vector3.up * 0.2f, h1 - Vector3.up * 0.2f, h0 - Vector3.up * 0.2f, Vector2.zero, new Vector2(breit, ti), 4, Weiss * 0.7f);
            n.Quader((v0 + v1) / 2 - Vector3.up * 0.1f, new Vector3(breit, 0.5f, 0.15f), q, 4, sitz); n.Quader(W(0, dh + 0.55f, 0.6f), new Vector3(breit * 0.6f, 0.08f, 0.3f), q, 8, Leucht, true);
        }

        // ---------------- Boxengasse, Haupttribuene, Zeitenturm ----------------
        static void BoxenAnlage(Rand a)
        {
            var t = a.t; int ps = t.def.pitSide > 0 ? 1 : 0; float sg = ps == 1 ? 1 : -1, ey = Crown(t, t.halfWidth) - 0.3f; var weiss = new Color(0.78f, 0.78f, 0.76f);
            for (int i = -70; i < 40; i += 6)
            {
                int k = t.Wrap(i), nr = (i + 70) / 6; var n = a.B(k); var l = a.L(k); float d = t.wall[ps][k] + 16; var q = Flach(t.right[k] * -sg); var f = P(t, k, sg * d, ey); Vector3 W(float x, float y, float z) => f + q * new Vector3(x, y, -z); var team = Sponsoren.Alle[nr % 10];
                // Boxengasse und Markierung
                n.Quader(W(0, -0.02f, -8.2f), new Vector3(12.4f, 0.12f, 15.8f), q, 6, Weiss * 0.8f); n.Quader(W(0, 0.045f, -4.4f), new Vector3(12.4f, 0.02f, 0.16f), q, 4, Weiss * 1.2f); n.Quader(W(0, 0.045f, -10), new Vector3(12.4f, 0.02f, 0.16f), q, 4, Weiss * 1.2f);
                // Erdgeschoss: zwei Garagen je Abschnitt, Licht innen, darueber Teamschild
                n.Quader(W(0, 4.25f, 5.5f), new Vector3(12.3f, 0.7f, 11), q, 4, weiss); n.Quader(W(0, 2, 11), new Vector3(12.3f, 4.4f, 0.3f), q, 4, weiss * 0.9f); n.Quader(W(0, 0.03f, 5.5f), new Vector3(12.3f, 0.08f, 11), q, 4, new Color(0.30f, 0.31f, 0.33f));
                foreach (float x in new[] { -6.1f, 0 }) n.Quader(W(x, 2, 5.5f), new Vector3(0.45f, 4, 11), q, 4, weiss);
                foreach (int s in new[] { -1, 1 })
                {
                    bool zu = (nr * 2 + s) % 5 == 0; if (zu) { n.Quader(W(s * 3.05f, 1.9f, 0.5f), new Vector3(5.6f, 3.9f, 0.1f), q, 4, team.b * 0.8f); for (int y = 1; y < 7; y++) n.Quader(W(s * 3.05f, y * 0.55f, 0.44f), new Vector3(5.6f, 0.03f, 0.05f), q, 4, Dunkel); continue; }
                    n.Quader(W(s * 3.05f, 3.82f, 4), new Vector3(3.6f, 0.08f, 0.5f), q, 8, Leucht, true); n.Quader(W(s * 3.05f, 1.1f, 10.6f), new Vector3(5, 2.2f, 0.4f), q, 4, team.a); n.Plakat(W(s * 3.05f, 2.8f, 10.8f), q * Vector3.left, Vector3.up, 4.6f, 0.9f, nr);
                    n.Quader(W(s * 3.05f - 2.2f, 0.55f, 3), new Vector3(0.7f, 1.05f, 1.6f), q, 4, team.a); for (int y = 0; y < 4; y++) n.Rohr(W(s * 3.05f + 2.1f, 0.05f + y * 0.3f, 1.6f), W(s * 3.05f + 2.1f, 0.33f + y * 0.3f, 1.6f), 0.33f, 0.33f, 10, 4, Dunkel);
                    for (int m = 0; m < 2; m++) if (a.r.Next(3) > 0) Mensch(l, W(s * 3.05f + Z(a.r, -1.8f, 1.8f), 0.06f, Z(a.r, -1.2f, 2.5f)), q, a.r, false, team.a);
                }
                n.Plakat(W(-3.05f, 4.28f, -0.03f), q * Vector3.left, Vector3.up, 3.4f, 0.66f, nr); n.Plakat(W(3.05f, 4.28f, -0.03f), q * Vector3.left, Vector3.up, 3.4f, 0.66f, nr + 5);
                // Obergeschoss: Glasfront, Terrasse mit Gaesten, Dach mit Fahnen
                n.Quader(W(0, 6.2f, 6.4f), new Vector3(12.3f, 3.2f, 9), q, 4, weiss); n.Quader(W(0, 6.15f, 1.85f), new Vector3(11.7f, 2.6f, 0.1f), q, 4, new Color(0.05f, 0.08f, 0.11f)); for (int x = -2; x <= 2; x++) n.Quader(W(x * 2.4f, 6.15f, 1.78f), new Vector3(0.08f, 2.6f, 0.08f), q, 4, Grau);
                n.Rohr(W(-6.1f, 5.6f, 0.1f), W(6.1f, 5.6f, 0.1f), 0.04f, 0.04f, 4, 4, Grau * 1.6f, false); n.Quader(W(0, 5.05f, 0.1f), new Vector3(12.2f, 0.85f, 0.04f), q, 4, new Color(0.35f, 0.45f, 0.50f)); for (int m = 0; m < 6 * Dichte() + 1; m++) Mensch(l, W(Z(a.r, -5.6f, 5.6f), 4.6f, Z(a.r, 0.5f, 1.2f)), q, a.r, false);
                n.Quader(W(0, 7.95f, 4.6f), new Vector3(12.35f, 0.3f, 13), q, 4, new Color(0.24f, 0.26f, 0.29f), true); n.Quader(W(0, 7.72f, -1.7f), new Vector3(9, 0.06f, 0.3f), q, 8, Leucht, true); if (nr % 2 == 0) { Fahne(n, W(-5.5f, 8.1f, 0), 4.5f, a.wind, team.a); Fahne(n, W(0, 8.1f, 0), 4.5f, a.wind, team.b); } else n.Quader(W(Z(a.r, -3, 3), 8.6f, 7), new Vector3(2.4f, 1.2f, 1.8f), q, 4, Grau);
                // Kommandostand an der Boxenmauer
                if (nr % 2 == 1) { var p = W(0, 0, -14.6f); n.Quader(p + Vector3.up * 0.75f, new Vector3(3.4f, 1.3f, 0.9f), q, 4, team.a); n.Quader(p + Vector3.up * 2.75f, new Vector3(3.8f, 0.12f, 2), q, 4, team.b, true); foreach (int s in new[] { -1, 1 }) n.Quader(p + q * new Vector3(s * 1.7f, 2, 0.4f), new Vector3(0.08f, 1.5f, 0.08f), q, 4, Dunkel); n.Quader(p + Vector3.up * 1.75f, new Vector3(3, 0.5f, 0.06f), q, 9, new Color(0.10f, 0.35f, 0.55f)); for (int m = -1; m <= 1; m++) Mensch(l, p + q * new Vector3(m, 0.35f, -0.9f), Quaternion.LookRotation(q * Vector3.forward), a.r, true, team.a); }
            }
            // Fahrerlager hinter dem Gebaeude
            for (int i = -66; i < 38; i += 4) for (int reihe = 0; reihe < 2; reihe++)
                {
                    int k = t.Wrap(i); var p = a.Boden(P(t, k, sg * (t.wall[ps][k] + 40 + reihe * 21), 0)); if (!Platz(t, p, 13)) continue; var n = a.B(k); var q = Flach(t.right[k] * sg); Sperren.Add(new Vector3(p.x, p.z, 10)); int nr = (i + 66) / 4; if (Mathf.Abs(p.y - (P(t, k, 0, 0).y)) > 7) continue;
                    if ((nr + reihe) % 3 < 2) Lkw(n, p, q, nr + reihe * 4, a.r); else { Pavillon(n, p + q * new Vector3(0, 0, -3), q, 4.6f, Sponsoren.Alle[(nr + 2) % 10].a); Pavillon(n, p + q * new Vector3(0, 0, 3), q, 4.6f, Sponsoren.Alle[(nr + 5) % 10].a); for (int m = 0; m < 4; m++) Mensch(a.L(k), a.Boden(p + q * new Vector3(Z(a.r, -3, 3), 0, Z(a.r, -6, 6))), Quaternion.Euler(0, a.r.Next(360), 0), a.r, false); }
                }
            boxen = P(t, 0, sg * (t.wall[ps][0] + 9), ey) + Vector3.up * 1.5f;
            // Haupttribuene gegenueber
            int os = 1 - ps; float og = -sg; for (int i = -50; i < 30; i += 5)
            {
                int k = t.Wrap(i); var f = P(t, k, og * (t.wall[os][k] + 4.2f), ey); int nr = (i + 50) / 5; Tribuene(a, a.B(k), a.L(k), f, Flach(t.right[k] * -og), 10.1f, t.def.oval != 0 ? 15 : 12, true, nr / 4 % 2 == 0 ? new Color(0.10f, 0.20f, 0.48f) : new Color(0.50f, 0.09f, 0.07f), nr * 2);
                if (nr % 2 == 0) Fahne(a.B(k), P(t, k, og * (t.wall[os][k] + 1.6f), ey), 7.5f, a.wind, Sponsoren.Alle[nr % 10].a); Sperren.Add(new Vector3(f.x + t.right[k].x * og * 8, f.z + t.right[k].z * og * 8, 13));
            }
            // Zeitenturm und Videowand
            {
                int k = t.Wrap(6); var q = Flach(t.right[k] * -sg); var p = P(t, k, sg * (t.wall[ps][k] + 12.5f), ey); var n = a.B(k); n.Quader(p + Vector3.up * 11, new Vector3(3.4f, 22, 2.4f), q, 4, new Color(0.16f, 0.17f, 0.19f)); n.Plakat(p + Vector3.up * 20.5f + q * Vector3.forward * 1.25f, q * Vector3.left, Vector3.up, 3.3f, 0.66f, 4);
                for (int s = 0; s < 12; s++) { float y = 18.8f - s * 1.35f; n.Quader(p + Vector3.up * y + q * new Vector3(1.0f, 0, 1.22f), new Vector3(0.7f, 0.95f, 0.05f), q, 9, new Color(1, 0.8f, 0.2f)); n.Quader(p + Vector3.up * y + q * new Vector3(-0.45f, 0, 1.22f), new Vector3(1.7f, 0.6f, 0.05f), q, 9, s == 0 ? new Color(0.3f, 1, 0.4f) : Weiss); }
                n.Quader(p + Vector3.up * 22.6f, new Vector3(0.5f, 0.5f, 0.5f), q, 10, new Color(1, 0.05f, 0.02f));
            }
            foreach (int i in new[] { 36, -58 })
            {
                int k = t.Wrap(i); var p = P(t, k, og * (t.wall[os][k] + 6), ey); if (!Platz(t, p, 4)) continue; var q = Flach(t.right[k] * -og + t.Forward(k) * (i > 0 ? -0.8f : 0.8f)); var n = a.B(k); foreach (int s in new[] { -1, 1 }) n.Quader(p + q * new Vector3(s * 3.4f, 1.6f, -0.4f), new Vector3(0.35f, 7, 0.35f), q, 4, Grau); var m = p + Vector3.up * 6.2f; n.Quader(m, new Vector3(9.4f, 5.4f, 0.5f), q, 4, Dunkel, true); var vo = q * Vector3.forward * 0.27f;
                n.Quader(m + vo + Vector3.up * 0.75f, new Vector3(8.8f, 3.3f, 0.04f), q, 9, new Color(0.10f, 0.32f, 0.52f)); n.Plakat(m + vo + q * Vector3.forward * 0.04f + Vector3.up * 1.2f, q * Vector3.left, Vector3.up, 7.4f, 1.48f, 1 + (i > 0 ? 0 : 4)); n.Quader(m + vo * 1.1f - Vector3.up * 0.3f, new Vector3(8.8f, 0.5f, 0.06f), q, 9, new Color(0.9f, 0.7f, 0.1f)); n.Plakat(m + vo + q * Vector3.forward * 0.02f - Vector3.up * 1.75f, q * Vector3.left, Vector3.up, 7.4f, 1.3f, 7);
            }
        }

        static void Startbruecke(Rand a)
        {
            var t = a.t; var n = a.B(0); var q = Flach(t.Forward(0)); float w = t.halfWidth + Apron + 1.5f; Vector3 c = P(t, 0, 0, 0), re = q * Vector3.right, vo = q * Vector3.forward; var m = c + Vector3.up * 8.85f; n.Quader(m, new Vector3(15.6f, 2.1f, 0.5f), q, 4, Dunkel, true); n.Plakat(m - vo * 0.27f, re, Vector3.up, 9.6f, 1.9f, 0); n.Plakat(m + vo * 0.27f, -re, Vector3.up, 9.6f, 1.9f, 0);
            foreach (int s in new[] { -1, 1 }) for (int x = 0; x < 6; x++) for (int y = 0; y < 4; y++) foreach (int z in new[] { -1, 1 }) n.Quader(m + re * s * (5.2f + x * 0.45f) + Vector3.up * ((y - 1.5f) * 0.5f) + vo * z * 0.27f, new Vector3(0.45f, 0.5f, 0.03f), q, 4, (x + y) % 2 == 0 ? Weiss * 1.2f : Dunkel);
            foreach (int s in new[] { -1, 1 }) { var f = P(t, 0, s * w, 0); for (int k = 0; k < 6; k++) { n.Rohr(f + vo * 0.5f + Vector3.up * k * 1.25f, f - vo * 0.5f + Vector3.up * (k + 1) * 1.25f, 0.05f, 0.05f, 4, 4, Grau * 1.5f, false); n.Rohr(f - vo * 0.5f + Vector3.up * k * 1.25f, f + vo * 0.5f + Vector3.up * (k + 1) * 1.25f, 0.05f, 0.05f, 4, 4, Grau * 1.5f, false); } foreach (int z in new[] { -1, 1 }) n.Rohr(f + vo * 0.5f * z, f + vo * 0.5f * z + Vector3.up * 9.6f, 0.09f, 0.09f, 6, 4, Grau * 1.5f, false); }
        }

        // ---------------- Werbung an den Mauern ----------------
        static void Banden(Rand a)
        {
            var t = a.t; float ey = Crown(t, t.halfWidth) + 0.05f; const int L = 3, G = 6;      // drei Punkte = 6 m je Bande, sechsmal dieselbe Marke
            for (int seite = 0; seite < 2; seite++)
            {
                float sg = seite == 0 ? -1 : 1; int gruppe = 0;
                for (int i = 0; i + L * G < t.N; i += L * G + 3, gruppe++)
                {
                    // an Start und Ziel und aussen an Kurven dicht, sonst jede zweite Gruppe
                    float k = 0; for (int s = 0; s < L * G; s += 3) k += t.curvature[i + s]; bool kurve = Mathf.Abs(k / G) > 0.004f && (k > 0) == (seite == 0), nah = Mathf.Abs(t.Delta(0, i)) < 170; if (!kurve && !nah && (gruppe + seite) % (t.N > 4000 ? 4 : 2) != 0) continue; int marke = (gruppe * 7 + seite * 3) % 10; var n = a.B(i);
                    for (int b = 0; b < G; b++)
                    {
                        int von = i + b * L; bool frei = true; for (int s = 0; s <= L; s++) frei &= !t.gravel[seite][t.Wrap(von + s)]; if (!frei) continue; banden++; float o = (2048 - marke * 204 - 3) / 2048f, u = (2048 - (marke + 1) * 204 + 3) / 2048f;
                        for (int s = 0; s < L; s++) { int p = t.Wrap(von + s), r = t.Wrap(p + 1); Vector3 A = P(t, p, sg * (t.wall[seite][p] - 0.03f), ey), B = P(t, r, sg * (t.wall[seite][r] - 0.03f), ey), h = Vector3.up * 0.98f; float ua = s / (float)L, ub = (s + 1) / (float)L; if (seite == 0) n.Nach(t.right[p], A, B, B + h, A + h, new Vector2(ua, u), new Vector2(ub, o), 12, Color.white); else n.Nach(-t.right[p], B, A, A + h, B + h, new Vector2(1 - ub, u), new Vector2(1 - ua, o), 12, Color.white); }
                    }
                }
            }
        }

        static void Sponsorenbruecken(Rand a)
        {
            var t = a.t; int gesetzt = 0, soll = t.N > 4000 ? 7 : t.N > 2500 ? 4 : t.def.oval != 0 ? 1 : 2, letzte = -9999;
            for (int i = 180; i < t.N - 160 && gesetzt < soll; i += 6)
            {
                if (i - letzte < t.N / (soll + 1)) continue; float kr = 0; for (int s = -20; s <= 20; s += 4) kr = Mathf.Max(kr, Mathf.Abs(t.curvature[t.Wrap(i + s)])); if (kr > 0.002f || Mathf.Max(t.wall[0][i], t.wall[1][i]) > t.halfWidth + 17) continue;
                float l = -t.wall[0][i] - 1.1f, r = t.wall[1][i] + 1.1f; if (!Platz(t, P(t, i, l, 0), 0.3f) || !Platz(t, P(t, i, r, 0), 0.3f)) continue; letzte = i; var n = a.B(i); var q = Flach(t.Forward(i)); int marke = gesetzt++ * 3 + 1; var f = Sponsoren.Alle[marke % 10]; Vector3 re = q * Vector3.right, vo = q * Vector3.forward, L = P(t, i, l, -0.6f), R = P(t, i, r, -0.6f); float o = Mathf.Max(L.y, R.y) + 7.2f, b = r - l;
                foreach (var p in new[] { L, R }) { n.Quader(new Vector3(p.x, (p.y + o + 1) / 2, p.z), new Vector3(0.9f, o + 1 - p.y, 0.9f), q, 4, f.a); n.Quader(new Vector3(p.x, p.y + 1, p.z), new Vector3(1.6f, 1.8f, 1.6f), q, 4, Grau); } var m = (P(t, i, l, 0) + P(t, i, r, 0)) / 2; m.y = o; n.Quader(m, new Vector3(b + 0.9f, 2.4f, 0.7f), q, 4, f.a, true);
                for (int s = -1; s <= 1; s++) { if (s != 0 && b < 26) continue; n.Plakat(m + re * s * 11.5f - vo * 0.37f, re, Vector3.up, 10.6f, 2.1f, marke); n.Plakat(m + re * s * 11.5f + vo * 0.37f, -re, Vector3.up, 10.6f, 2.1f, marke); }
            }
        }

        // ---------------- Streckenposten ----------------
        static void Posten(Rand a)
        {
            var t = a.t; var or = new Color(0.90f, 0.32f, 0.03f); int nr = 0; for (int i = 90; i < t.N - 90; i += 190)
            {
                int s = t.def.oval != 0 ? 0 : t.curvature[i] > 0 ? 0 : 1; float sg = s == 0 ? -1 : 1; var p = P(t, i, sg * (t.wall[s][i] + 2.3f), -0.2f); if (!Platz(t, p, 1.4f)) continue; nr++; var n = a.B(i); var l = a.L(i); var q = Flach(t.right[i] * -sg);
                n.Quader(p + Vector3.up * -0.1f, new Vector3(3.4f, 2.2f, 2.4f), q, 4, Grau); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) n.Quader(p + q * new Vector3(x * 1.6f, 2.2f, z * 1.1f), new Vector3(0.09f, 2.5f, 0.09f), q, 4, Dunkel * 2); n.Quader(p + Vector3.up * 3.5f, new Vector3(3.8f, 0.16f, 2.9f), q, 4, or, true); n.Quader(p + q * new Vector3(0, 1.55f, 1.12f), new Vector3(3.3f, 0.85f, 0.06f), q, 4, nr % 2 == 0 ? or : Weiss);
                Mensch(l, p + q * new Vector3(-0.8f, 1, 0.3f), q, a.r, false, or); Mensch(l, p + q * new Vector3(0.7f, 1, 0.1f), q, a.r, false, or); Fahne(n, p + q * new Vector3(1.9f, 1, 1.1f), 3.6f, a.wind, nr % 3 == 0 ? new Color(0.1f, 0.5f, 0.12f) : new Color(0.95f, 0.75f, 0.05f)); n.Rohr(p + q * new Vector3(-1.3f, 1, -0.7f), p + q * new Vector3(-1.3f, 1.55f, -0.7f), 0.11f, 0.11f, 8, 4, new Color(0.75f, 0.04f, 0.03f)); Sperren.Add(new Vector3(p.x, p.z, 3.5f));
            }
        }

        // ---------------- Tribuenen an den langsamen Kurven ----------------
        static void Kurventribuenen(Rand a)
        {
            var t = a.t; if (t.def.oval != 0)
            {
                // Oval: aussen an der langen Geraden weiter, dazu in den Kurven hinter dem Fangzaun
                int os = t.def.pitSide > 0 ? 0 : 1; float og = os == 0 ? -1 : 1; for (int i = 36; i < t.N - 56; i += 5) { if (i > 90 && i % 100 > 44) continue; var f = P(t, i, og * (t.wall[os][i] + 4.6f), 0); f.y = Mathf.Max(P(t, i, og * t.wall[os][i], 0).y - 0.4f, Hoehe(a.ter, f)); if (!Platz(t, f + t.right[i] * og * 12, 1)) continue; Tribuene(a, a.B(i), a.L(i), f, Flach(t.right[i] * -og), 10.3f, 10, i <= 90, new Color(0.13f, 0.30f, 0.22f), i, 2.0f); Sperren.Add(new Vector3(f.x + t.right[i].x * og * 6, f.z + t.right[i].z * og * 6, 11)); }
                return;
            }
            int soll = t.N > 4000 ? 9 : 5, letzte = -999, da = 0; for (int i = 110; i < t.N - 90 && da < soll; i++)
            {
                if (i - letzte < Mathf.Max(150, t.N / (soll * 2)) || t.lineSpeed[i] > 38) continue; int m = i; for (int s = 0; s < 60; s++) if (i + s < t.N && t.lineSpeed[i + s] < t.lineSpeed[m]) m = i + s; int seite = t.curvature[m] > 0 ? 0 : 1; float sg = seite == 0 ? -1 : 1; int teile = 0;
                for (int k = -2; k <= 2; k++)
                {
                    int p = t.Wrap(m + k * 6 + 8); float w = t.wall[seite][p] + 5; var f = P(t, p, sg * w, 0); var q = Flach(t.right[p] * -sg); bool gut = true; float hoch = -1e9f, tief = 1e9f; foreach (int x in new[] { -1, 0, 1 }) foreach (float z in new[] { 0f, 5f, 10f }) { var e = f + q * new Vector3(x * 6, 0, -z); gut &= Platz(t, e, 1.5f); float y = Hoehe(a.ter, e); if (z < 1) hoch = Mathf.Max(hoch, y); tief = Mathf.Min(tief, y); }
                    if (!gut || hoch - tief > 5 || Mathf.Abs(hoch - P(t, p, 0, 0).y) > 6) continue; f.y = Mathf.Max(hoch, P(t, p, 0, 0).y - 1); Tribuene(a, a.B(p), a.L(p), f, q, 11.5f, 9, da % 2 == 0, new[] { new Color(0.52f, 0.28f, 0.04f), new Color(0.10f, 0.30f, 0.42f), new Color(0.40f, 0.06f, 0.10f) }[da % 3], da * 3 + k + 2); Sperren.Add(new Vector3(f.x + t.right[p].x * sg * 5, f.z + t.right[p].z * sg * 5, 10)); teile++;
                }
                if (teile > 0) da++; letzte = m; i = m;
            }
        }

        // ---------------- Zeltplaetze, Ballons, Riesenrad, Windraeder ----------------
        static void Umland(Rand a)
        {
            var t = a.t; int soll = t.N > 4000 ? 12 : t.def.oval != 0 ? 3 : 6;
            for (int k = 0; k < soll; k++) for (int v = 0; v < 14; v++)
                {
                    int i = t.Wrap((int)((k + Z(a.r, 0.1f, 0.9f)) / soll * t.N)), s = a.r.Next(2); float sg = s == 0 ? -1 : 1; if (Mathf.Abs(t.Delta(0, i)) < 110) continue; var m = P(t, i, sg * (t.wall[s][i] + Z(a.r, 26, 40)), 0); if (!Platz(t, m, 19)) continue; bool belegt = false; foreach (var o in Sperren) belegt |= (o.x - m.x) * (o.x - m.x) + (o.y - m.z) * (o.y - m.z) < (o.z + 16) * (o.z + 16);
                    float lo = 1e9f, hi = -1e9f; for (int w = 0; w < 8; w++) { float y = Hoehe(a.ter, m + new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * 14); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); } if (belegt || hi - lo > 5.5f) continue; Zeltplatz(a, i, m, Flach(t.right[i] * -sg)); break;
                }
            { var n = new Netz(); int z = 0; foreach (var (an, lat, h) in new[] { (0.06f, -170f, 95f), (0.3f, 240f, 130f), (0.52f, -230f, 110f), (0.8f, 190f, 150f) }) { int m = 2 * z++; Ballon(n, P(t, t.Wrap((int)(an * t.N)), lat, h), 11, Sponsoren.Alle[m].a, Sponsoren.Alle[m].b, m); } n.Fertig(t, "Ballons", a.haus, false); }
            // Riesenrad hinter der Haupttribuene
            int os = t.def.pitSide > 0 ? 0 : 1; float og = os == 0 ? -1 : 1; foreach (int i in new[] { 30, -60, 60, -90 }) { int k = t.Wrap(i); var p = P(t, k, og * (t.wall[os][k] + 62), 0); if (!Platz(t, p, 24)) continue; Riesenrad(t, a.haus, a.B(k), a.Boden(p), Flach(t.right[k] * -og)); break; }
            if (t.def.id == "kuestenring" || t.def.id == "superoval" || t.def.id == "waldring") { int da = 0; for (int k = 0; k < 24 && da < 5; k++) { int i = t.Wrap(k * t.N / 24 + 20); var p = P(t, i, (k % 2 == 0 ? 1 : -1) * 190, 0); if (Platz(t, p, 60)) { Windrad(t, a.haus, a.B(i), a.Boden(p), 58, k * 31); da++; k += 2; } } }
        }
        static void Zeltplatz(Rand a, int i, Vector3 m, Quaternion q)
        {
            Sperren.Add(new Vector3(m.x, m.z, 17)); var n = a.B(i); var l = a.L(i); for (int k = 0; k < 9; k++) { var p = a.Boden(m + q * new Vector3((k % 3 - 1) * 9 + Z(a.r, -1.5f, 1.5f), 0, (k / 3 - 1) * 9 + Z(a.r, -1.5f, 1.5f))); var d = q * Quaternion.Euler(0, Z(a.r, -35, 35), 0); int w = a.r.Next(7); if (w < 4) Zelt(n, p, d, Z(a.r, 2.2f, 3.4f), Z(a.r, 3, 4.4f), Z(a.r, 1.5f, 2.2f), Bunt(a.r)); else if (w < 6) Wohnwagen(n, p, d, a.r); else Pavillon(n, p, d, 3.6f, Bunt(a.r)); }
            for (int k = 0; k < 14 * Dichte() + 2; k++) Mensch(l, a.Boden(m + q * new Vector3(Z(a.r, -13, 13), 0, Z(a.r, -4, 15))), q, a.r, false); for (int k = -1; k <= 1; k++) Fahne(n, a.Boden(m + q * new Vector3(k * 9, 0, 12)), 6, a.wind, Bunt(a.r));
        }

        // ---------------- Landstrasse ----------------
        static void LandDetails(Track t)
        {
            var a = NeuerRand(t); float rand = t.halfWidth + Apron; bool ImPark(Vector3 p, float r) => p.x > Park.xMin - r && p.x < Park.xMax + r && p.z > Park.yMin - r && p.z < Park.yMax + r;
            for (int i = 0; i < t.N; i++)
            {
                var n = a.B(i); var q = Flach(t.Forward(i)); foreach (int s in new[] { -1, 1 })
                {
                    float kr = t.curvature[i] * s; if (i % 14 == 0) { var p = P(t, i, s * (rand + 0.5f), 0); if (!ImPark(p, 3)) { p = a.Boden(p); n.Quader(p + Vector3.up * 0.5f, new Vector3(0.1f, 1.05f, 0.14f), q, 4, Weiss * 1.2f); n.Quader(p + Vector3.up * 0.82f, new Vector3(0.11f, 0.2f, 0.15f), q, 4, Dunkel); n.Quader(p + Vector3.up * 0.82f, new Vector3(0.05f, 0.14f, 0.16f), q, 9, s > 0 ? new Color(1, 0.55f, 0.1f) : Weiss); } }
                    if (kr < -1 / 170f && i % 8 == 0)      // Kurventafel aussen: rot mit weissen Winkeln
                    {
                        var p = P(t, i, s * (rand + 2.2f), 0); if (ImPark(p, 3)) continue; p = a.Boden(p); foreach (int ri in new[] { -1, 1 }) { var d = Flach(-t.Forward(i) * ri + t.right[i] * -s * 0.5f); var m = p + Vector3.up * 1.35f + d * Vector3.forward * 0.03f; n.Quader(m, new Vector3(1.0f, 1.0f, 0.04f), d, 4, new Color(0.62f, 0.04f, 0.03f), true); float zu = Vector3.Dot(d * Vector3.right, -t.right[i] * s) > 0 ? 1 : -1; foreach (int o in new[] { -1, 1 }) n.Quader(m + d * new Vector3(zu * -0.02f, o * 0.2f, 0.03f), new Vector3(0.62f, 0.17f, 0.02f), d * Quaternion.Euler(0, 0, -o * zu * 45), 9, Weiss); } n.Quader(p + Vector3.up * 0.4f, new Vector3(0.08f, 1.2f, 0.08f), q, 4, Grau);
                    }
                }
            }
            bool Leer(Vector3 p, float r) { if (ImPark(p, r + 8) || !Platz(t, p, r)) return false; foreach (var o in Sperren) if ((o.x - p.x) * (o.x - p.x) + (o.y - p.z) * (o.y - p.z) < (o.z + r) * (o.z + r)) return false; return true; }
            // zwei Doerfer an der Strasse, dazwischen Hoefe
            Color[] putz = { new Color(0.72f, 0.67f, 0.55f), new Color(0.66f, 0.60f, 0.48f), new Color(0.74f, 0.72f, 0.66f), new Color(0.62f, 0.46f, 0.30f), new Color(0.50f, 0.58f, 0.60f) }; haeuser = 0;
            foreach (float an in new[] { 0.22f, 0.63f })
            {
                int m = (int)(an * t.N); for (int i = -75; i <= 75; i += 10) foreach (int s in new[] { -1, 1 }) for (int reihe = 0; reihe < 2; reihe++) { int k = t.Wrap(m + i + s * 2 + reihe * 5); if (reihe == 1 && a.r.Next(3) == 0) continue; var p = a.Boden(P(t, k, s * (rand + 11 + reihe * 22 + Z(a.r, 0, 3)), 0)); if (!Leer(p, 7)) continue; Giebelhaus(a.B(k), a.phys, p, Flach(a.r.Next(3) == 0 ? t.right[k] * -s : t.Forward(k)), Z(a.r, 7.5f, 9.5f), Z(a.r, 10, 14), 1 + a.r.Next(2), putz[a.r.Next(5)], Ziegel[a.r.Next(4)], a.r.Next(60), false); haeuser++; }
                // Kirche
                foreach (int i in new[] { 0, 30, -30, 55 }) { int k = t.Wrap(m + i); var p = a.Boden(P(t, k, rand + 62, 0)); if (!Leer(p, 14)) continue; var q = Flach(t.right[k]); var n = a.B(k); Giebelhaus(n, a.phys, p, q, 10, 20, 2, putz[2], Ziegel[2], 7, false); var f = p - q * Vector3.forward * 12.5f; n.Quader(f + Vector3.up * 9, new Vector3(5, 22, 5), q, 4, putz[2]); n.Rohr(f + Vector3.up * 20, f + Vector3.up * 31, 3.7f, 0.05f, 4, 4, Ziegel[2]); foreach (int w in new[] { 0, 90, 180, 270 }) { var d = q * Quaternion.Euler(0, w, 0); n.Quader(f + Vector3.up * 16.5f + d * Vector3.forward * 2.52f, new Vector3(1.7f, 1.7f, 0.06f), d, 9, Weiss); n.Quader(f + Vector3.up * 16.8f + d * Vector3.forward * 2.57f, new Vector3(0.1f, 0.7f, 0.04f), d, 4, Dunkel); } Koerper(a.phys, f + Vector3.up * 10, new Vector3(5, 20, 5), q); break; }
                foreach (int s in new[] { -1, 1 }) { int k = t.Wrap(m + s * 92); var p = a.Boden(P(t, k, -s * (rand + 1.8f), 0)); if (ImPark(p, 3)) continue; var q = Flach(t.Forward(k) * s); var n = a.B(k); n.Quader(p + Vector3.up * 1.7f, new Vector3(2.4f, 1.1f, 0.06f), q, 4, new Color(0.90f, 0.72f, 0.05f)); foreach (int x in new[] { -1, 1 }) n.Quader(p + q * new Vector3(x, 0.8f, 0), new Vector3(0.08f, 2.6f, 0.08f), q, 4, Grau); Schrift(t, an < 0.5f ? "Oberflupp" : "Kraxofen", p + Vector3.up * 1.7f - q * Vector3.forward * 0.05f, q, 0.38f, Dunkel, false); }
            }
            int hoefe = 0; for (int k = 0; k < 40 && hoefe < 6; k++) { int i = a.r.Next(t.N), s = a.r.Next(2) * 2 - 1; var p = a.Boden(P(t, i, s * Z(a.r, 48, 75), 0)); if (!Leer(p, 22)) continue; Hof(a.B(i), a.phys, a.ter, p, Flach(t.Forward(i)), a.r); hoefe++; }
            for (int k = 0; k < 90; k++) { int i = a.r.Next(t.N), s = a.r.Next(2) * 2 - 1; var p = a.Boden(P(t, i, s * Z(a.r, 26, 80), 0)); if (Leer(p, 2)) { Ballen(a.B(i), a.phys, p, Quaternion.Euler(0, a.r.Next(360), 0)); Sperren.Add(new Vector3(p.x, p.z, 1.6f)); } }
            for (int k = 0; k < 30; k++) { int i = a.r.Next(t.N), s = a.r.Next(2) * 2 - 1; if (Mathf.Abs(t.curvature[i]) > 0.004f) continue; var p = P(t, i, s * (rand + 26), 0); if (!Leer(p, 16)) continue; Tankstelle(a, i, a.Boden(p), Flach(t.right[i] * -s)); break; }
            { var o = new List<Vector3>(); for (int i = (int)(t.N * 0.32f); i < t.N * 0.6f; i += 28) { var p = P(t, i, 64, 0); if (Leer(p, 8)) o.Add(p); } if (o.Count > 2) { var n = new Netz(); Strommasten(n, a.ter, o); n.Fertig(t, "Strommasten", a.haus); } }
            int wr = 0; for (int k = 0; k < 20 && wr < 4; k++) { int i = t.Wrap(k * t.N / 20); var p = P(t, i, 170, 0); if (!ImPark(p, 60) && Platz(t, p, 60)) { Windrad(t, a.haus, a.B(i), a.Boden(p), 58, k * 40); wr++; k++; } } a.Fertig();
        }
        static void Tankstelle(Rand a, int i, Vector3 f, Quaternion q)
        {
            var n = a.B(i); Vector3 W(float x, float y, float z) => f + q * new Vector3(x, y, z); var rot = new Color(0.70f, 0.05f, 0.04f); n.Quader(W(0, -0.4f, 3), new Vector3(30, 1.0f, 24), q, 6, Weiss * 0.7f); foreach (int x in new[] { -1, 1 }) { n.Quader(W(x * 7, 2.6f, 6), new Vector3(0.5f, 5.2f, 0.5f), q, 4, Weiss); foreach (int z in new[] { -1, 1 }) { n.Quader(W(x * 7 + z * 1.9f, 0.95f, 6), new Vector3(0.8f, 1.7f, 0.5f), q, 4, rot); n.Quader(W(x * 7 + z * 1.9f, 1.45f, 6.27f), new Vector3(0.5f, 0.35f, 0.03f), q, 9, Weiss); } }
            n.Quader(W(0, 5.4f, 6), new Vector3(20, 0.8f, 9), q, 4, rot, true); foreach (int x in new[] { -2, 0, 2 }) n.Quader(W(x * 3, 4.97f, 6), new Vector3(1.4f, 0.06f, 1.4f), q, 8, Leucht, true); n.Plakat(W(0, 5.4f, 10.53f), q * Vector3.left, Vector3.up, 3.9f, 0.78f, 0);
            n.Quader(W(0, 1.7f, -5), new Vector3(16, 3.8f, 7), q, 4, Weiss); n.Quader(W(0, 1.6f, -1.47f), new Vector3(11, 2.4f, 0.06f), q, 4, Dunkel); n.Plakat(W(0, 3.25f, -1.46f), q * Vector3.left, Vector3.up, 3.4f, 0.66f, 1); Koerper(a.phys, W(0, 1.7f, -5), new Vector3(16, 4, 7), q); n.Quader(W(13.5f, 3, 12), new Vector3(1.8f, 6.4f, 0.4f), q, 4, rot); for (int k = 0; k < 3; k++) n.Quader(W(13.5f, 4.6f - k, 12.22f), new Vector3(1.3f, 0.6f, 0.03f), q, 9, Weiss); Sperren.Add(new Vector3(f.x, f.z, 22));
        }

        // ---------------- Stadt: Baenke, Eimer, Kuebel, Haltestellen, Leute ----------------
        static void StadtDetails(Track t)
        {
            var haus = HausMat(); var phys = Koerpersammler(t); var r = new System.Random(515); float H = Stadtplan.H + Stadtplan.Stufe; var holz = new Color(0.36f, 0.20f, 0.09f);
            for (int i = 0; i < Stadtplan.NX; i++) { var n = new Netz(); var l = new Netz(); for (int j = 0; j < Stadtplan.NZ; j++)
                {
                    var art = Stadtplan.Was(i, j); if (art == Stadtplan.Art.Driftplatz || art == Stadtplan.Art.Schanzen) continue; var b = Stadtplan.Block(i, j);
                    for (int s = 0; s < 4; s++)
                    {
                        var q = Quaternion.Euler(0, s * 90, 0); float lang = s % 2 == 0 ? b.width : b.height, tief = s % 2 == 0 ? b.height : b.width; var m = new Vector3(b.center.x, H, b.center.y) + q * Vector3.forward * (tief / 2); Vector3 W(float x, float y, float z) => m + q * new Vector3(x, y, z);      // z = 0 an der Bordsteinkante
                        int nr = 0; for (float x = -lang / 2 + 9; x < lang / 2 - 8; x += 8.5f, nr++)
                        {
                            int w = r.Next(10); float z = -1.3f;
                            if (w < 2) { n.Quader(W(x + 4, 0.45f, z), new Vector3(1.8f, 0.07f, 0.45f), q, 4, holz); n.Quader(W(x + 4, 0.78f, z - 0.24f), new Vector3(1.8f, 0.4f, 0.06f), q, 4, holz); foreach (int o in new[] { -1, 1 }) n.Quader(W(x + 4 + o * 0.75f, 0.22f, z), new Vector3(0.08f, 0.44f, 0.4f), q, 4, Dunkel); if (r.Next(2) == 0) Mensch(l, W(x + 3.6f, 0.08f, z), q, r, true); }
                            else if (w == 2) { n.Rohr(W(x + 4, 0, z), W(x + 4, 0.85f, z), 0.24f, 0.27f, 9, 4, new Color(0.10f, 0.22f, 0.14f)); }
                            else if (w < 5) { n.Quader(W(x + 4, 0.3f, z), new Vector3(1.5f, 0.6f, 0.7f), q, 4, Grau); for (int o = -1; o <= 1; o++) n.Rohr(W(x + 4 + o * 0.45f, 0.55f, z), W(x + 4 + o * 0.45f, 1.05f, z), 0.3f, 0.12f, 6, 4, Color.HSVToRGB(0.30f, 0.6f, Z(r, 0.15f, 0.3f))); }
                            else if (w == 5) for (int o = 0; o < 4; o++) n.Rohr(W(x + 2 + o * 1.4f, 0, -0.5f), W(x + 2 + o * 1.4f, 0.8f, -0.5f), 0.07f, 0.07f, 6, 4, Dunkel);
                            for (int o = r.Next(3); o > 0; o--) Mensch(l, W(x + Z(r, 0, 8), 0, Z(r, -3.1f, -2.0f)), q * Quaternion.Euler(0, r.Next(2) * 180 + 90, 0), r, false);
                        }
                        if ((i * 3 + j + s) % 5 == 0)      // Haltestelle mit Werbetafel
                        {
                            n.Quader(W(0, 2.55f, -1.7f), new Vector3(4.4f, 0.12f, 1.6f), q, 4, Dunkel * 2, true); foreach (int o in new[] { -1, 1 }) n.Quader(W(o * 2.1f, 1.25f, -2.4f), new Vector3(0.1f, 2.5f, 0.1f), q, 4, Dunkel * 2); n.Quader(W(0, 1.4f, -2.42f), new Vector3(4.1f, 1.9f, 0.04f), q, 4, new Color(0.25f, 0.34f, 0.38f)); n.Plakat(W(0, 1.75f, -2.38f), q * Vector3.left, Vector3.up, 3.6f, 0.72f, i + j + s); n.Quader(W(0, 0.45f, -2.1f), new Vector3(3, 0.07f, 0.4f), q, 4, holz); n.Rohr(W(3.2f, 0, -0.6f), W(3.2f, 2.9f, -0.6f), 0.04f, 0.04f, 5, 4, Grau); n.Quader(W(3.2f, 2.7f, -0.6f), new Vector3(0.55f, 0.55f, 0.05f), q, 9, new Color(0.95f, 0.8f, 0.1f)); for (int o = 0; o < 3; o++) Mensch(l, W(Z(r, -1.8f, 1.8f), 0, -1.4f), q, r, o == 0); Koerper(phys, W(0, 1.2f, -2.42f), new Vector3(4.2f, 2.4f, 0.15f), q);
                        }
                    }
                }
                n.Fertig(t, "Strassenmoebel", haus); var g = l.Fertig(t, "Fussgaenger", haus, false); if (g) g.layer = LeuteEbene; } LeuteWeite();
        }
    }
}
