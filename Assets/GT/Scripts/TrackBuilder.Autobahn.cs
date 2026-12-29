using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Dritte freie Welt: nur Highway. Ein Ring von rund 15 km mit vier Spuren je Richtung zwischen Betonwaenden, dichter Verkehr.
    /// Abschnitte: Hochhaeuser, Tunnel, Land mit Windraedern, Hafen mit Containern, wieder Stadt.
    /// </summary>
    public static partial class TrackBuilder
    {
        public static readonly float[] AutobahnSpuren = { 2.9f, 6.6f, 10.3f, 14.0f };
        public enum Gegend { Stadt, Tunnel, Land, Hafen }
        public static Gegend WoAutobahn(float anteil) => anteil < 0.27f || anteil > 0.86f ? Gegend.Stadt : anteil > 0.31f && anteil < 0.365f ? Gegend.Tunnel : anteil > 0.63f && anteil < 0.80f ? Gegend.Hafen : Gegend.Land;

        static void BuildAutobahn(Track t)
        {
            haeuser = 0; Tunnel = default; var haus = HausMat(); var masten = new List<Lichtanlage.Mast>(); var rnd = new System.Random(2606); var ter = t.root.GetComponentInChildren<Terrain>(); var phys = Koerpersammler(t);
            Gegend G(int i) => WoAutobahn(t.Wrap(i) / (float)t.N); int I(float anteil) => t.Wrap(Mathf.RoundToInt(anteil * t.N)); float rand = t.halfWidth + Apron - 0.36f;
            // Spuren
            for (int von = 0; von < t.N; von += 200)
            {
                var n = new Netz(); int bis = Mathf.Min(t.N, von + 200);
                void Band(int a, int b, float lat, float br) { Vector3 A(int i, float l) => P(t, i, l, Crown(t, l) + 0.012f); n.Vier(A(a, lat - br / 2), A(a, lat + br / 2), A(b, lat + br / 2), A(b, lat - br / 2), Vector2.zero, new Vector2(br, 6), 0, 7, Weiss); }
                for (int i = von; i < bis; i += 3) for (int s = -1; s <= 1; s += 2) { Band(i, Mathf.Min(i + 3, t.N), s * 1.0f, 0.16f); if ((i - von) % 9 == 0) foreach (float l in new[] { 4.75f, 8.45f, 12.15f }) Band(i, Mathf.Min(i + 3, t.N), s * l, 0.15f); }
                n.Fertig(t, "Spuren", haus, false);
            }
            // Waende: Mitte durchgehend Beton, aussen Beton oder auf dem Land Stahlplanken
            Betonwand(t, haus, 0, 0, t.N, i => true, "Mittelwand"); foreach (int s in new[] { -1, 1 }) { Betonwand(t, haus, s * rand, 0, t.N, i => G(i) != Gegend.Land, "Aussenwand"); Leitplanke(t, haus, s * rand, i => G(i) == Gegend.Land); }
            // Querbauten zuerst, sie sperren den Platz fuer Haeuser
            Roehre(t, haus, I(0.31f), I(0.365f), masten); foreach (float a in new[] { 0.29f, 0.42f, 0.50f, 0.585f, 0.815f }) Bruecke(t, haus, I(a));

            // Kleinteile in Stuecken von 400 m
            for (int von = 0; von < t.N; von += 200)
            {
                var n = new Netz(); int bis = Mathf.Min(t.N, von + 200);
                for (int i = von; i < bis; i++)
                {
                    var g = G(i); if (g == Gegend.Tunnel) continue; var r = t.right[i]; var q = Flach(t.Forward(i)); bool hell = g != Gegend.Land;
                    // Laternen auf der Mittelwand
                    if (hell && i % 26 == 0)
                    {
                        var f = P(t, i, 0, 0.8f); n.Rohr(f, f + Vector3.up * 11, 0.13f, 0.08f, 6, 4, Grau, false); n.Quader(f + Vector3.up * 11, new Vector3(6, 0.12f, 0.14f), q, 4, Grau, true);
                        foreach (float s in new[] { -2.9f, 2.9f }) { var k = f + Vector3.up * 10.9f + r * s; n.Quader(k, new Vector3(0.5f, 0.14f, 0.8f), q, 8, Leucht, true); } masten.Add(new Lichtanlage.Mast { kopf = f + Vector3.up * 10.8f, ziel = P(t, i, 0, 0) });
                    }
                    // Blendschutz auf der Mittelwand, wo keine Laternen stehen
                    if (!hell && i % 2 == 0) n.Quader(P(t, i, 0, 1.25f), new Vector3(0.5f, 0.75f, 0.05f), q * Quaternion.Euler(0, 35, 0), 4, new Color(0.10f, 0.22f, 0.12f));
                    foreach (int s in new[] { -1, 1 })
                    {
                        if (i % 12 == 0) n.Quader(P(t, i, s * (rand - 0.20f), 0.55f), new Vector3(0.06f, 0.12f, 0.12f), q, 9, new Color(1f, 0.55f, 0.1f));
                        if (i % 500 == 60) { var f = P(t, i, s * (rand + 0.9f), 0); n.Quader(f + Vector3.up * 0.9f, new Vector3(0.5f, 1.9f, 0.4f), q, 4, new Color(0.85f, 0.35f, 0.04f)); n.Quader(f + Vector3.up * 2.05f, new Vector3(0.45f, 0.4f, 0.35f), q, 9, Blau); }
                        // Laermschutzwand: am Stadtrand ueberall, auf dem Land in Abschnitten
                        bool wand = g == Gegend.Stadt ? (i / 260 + (s > 0 ? 1 : 0)) % 3 == 0 : g == Gegend.Land && (i / 330 + (s > 0 ? 0 : 1)) % 3 == 0; if (!wand || NaheBruecke(t, i, 9)) continue;
                        Vector3 a = P(t, i, s * (rand + 1.3f), -0.4f), b = P(t, i + 1, s * (rand + 1.3f), -0.4f), h = Vector3.up * 4.4f; var au = r * s; int mu = (i / 14) % 5; var c = g == Gegend.Stadt ? Color.Lerp(new Color(0.36f, 0.40f, 0.42f), new Color(0.20f, 0.36f, 0.40f), mu / 4f) : Color.Lerp(new Color(0.24f, 0.32f, 0.20f), new Color(0.42f, 0.38f, 0.26f), mu / 4f);
                        n.Nach(-au, a, b, b + h, a + h, new Vector2(i * 2, 0), new Vector2(i * 2 + 2, 4.4f), 4, c); n.Nach(au, a + au * 0.15f, b + au * 0.15f, b + au * 0.15f + h, a + au * 0.15f + h, new Vector2(i * 2, 0), new Vector2(i * 2 + 2, 4.4f), 4, c); n.Nach(Vector3.up, a + h, b + h, b + h + au * 0.15f, a + h + au * 0.15f, Vector2.zero, Vector2.one, 4, c * 0.7f);
                        if (i % 2 == 0) n.Quader(a + h * 0.51f, new Vector3(0.22f, 4.5f, 0.22f), q, 4, Grau);
                    }
                }
                n.Fertig(t, "Kleinteile", haus);
            }

            // Hochhaeuser in drei Reihen, zum Rand hin niedriger
            var steht = new List<Vector3>(); bool Leer(Vector3 p, float rad) { foreach (var o in steht) if ((o.x - p.x) * (o.x - p.x) + (o.y - p.z) * (o.y - p.z) < (o.z + rad) * (o.z + rad)) return false; foreach (var o in Sperren) if ((o.x - p.x) * (o.x - p.x) + (o.y - p.z) * (o.y - p.z) < (o.z + rad) * (o.z + rad)) return false; return ZurStrecke(t, p, out _) > 24 + rad * 0.75f; }
            var blocke = new Dictionary<int, Netz>(); Netz B(int i) { int k = i / 150; if (!blocke.TryGetValue(k, out var n)) blocke[k] = n = new Netz(); return n; }
            for (int reihe = 0; reihe < 3; reihe++) foreach (int s in new[] { -1, 1 }) for (int i = 0; i < t.N;)
                    {
                        float an = i / (float)t.N; float w = Z(rnd, 17, 30), l = Z(rnd, 17, 34); int weiter = Mathf.CeilToInt((l + Z(rnd, 3, reihe == 0 ? 16 : 9)) / t.spacing); if (G(i) != Gegend.Stadt) { i += 10; continue; }
                        float mitte = Mathf.Clamp01(Mathf.Min(Mathf.Abs(an - 0.27f), Mathf.Abs(an - 0.86f)) / 0.09f); if (an > 0.86f) mitte = Mathf.Clamp01((an - 0.86f) / 0.09f); else mitte = Mathf.Clamp01((0.27f - an) / 0.09f);
                        float lat = (reihe == 0 ? 33 + Z(rnd, 0, 8) : reihe == 1 ? 72 + Z(rnd, 0, 14) : 122 + Z(rnd, 0, 30)) + w / 2; var p = P(t, i + weiter / 2, s * lat, 0); i += weiter; float rad = Mathf.Max(w, l) * 0.56f; if (!Leer(p, rad)) continue;
                        float boden = Mathf.Min(Hoehe(ter, p), Mathf.Min(Hoehe(ter, p + new Vector3(rad, 0, 0)), Mathf.Min(Hoehe(ter, p - new Vector3(rad, 0, 0)), Mathf.Min(Hoehe(ter, p + new Vector3(0, 0, rad)), Hoehe(ter, p - new Vector3(0, 0, rad)))))); p.y = boden;
                        float hoch = reihe == 0 ? Z(rnd, 10, 26 + 14 * mitte) : reihe == 1 ? Z(rnd, 18, 40 + 60 * mitte) : Z(rnd, 26, 60 + 130 * mitte); var q = Flach(t.Forward(t.Wrap(i))); Hochbau(t, B(t.Wrap(i)), phys, p, q, w, l, hoch, rnd, s, t.center[t.Wrap(i)]); steht.Add(new Vector3(p.x, p.z, rad)); haeuser++;
                    }
            // Hafen: Containerstapel, Tanks, Hallen, Kraene
            for (int i = I(0.635f); i < I(0.795f); i += 11) foreach (int s in new[] { -1, 1 })
                {
                    int was = rnd.Next(10); var q = Flach(t.Forward(i)); float lat = Z(rnd, 36, 62); var p = P(t, i, s * lat, 0); if (!Leer(p, 13)) continue; p.y = Hoehe(ter, p); var n = B(i); steht.Add(new Vector3(p.x, p.z, 14)); Sperren.Add(new Vector3(p.x, p.z, 17));
                    if (was < 5) for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { int st = rnd.Next(1, 5); for (int k = 0; k < st; k++) n.Quader(p + q * new Vector3(a * 2.9f, 1.3f + k * 2.6f - 0.4f, b * 6.5f), new Vector3(2.44f, 2.58f, 6.1f), q, 4, Container[rnd.Next(Container.Length)]); }
                    else if (was < 7) { float r = Z(rnd, 6, 10), h = Z(rnd, 8, 14); n.Rohr(p - Vector3.up * 2, p + Vector3.up * h, r, r, 20, 4, Weiss * 0.95f); n.Rohr(p + Vector3.up * h, p + Vector3.up * (h + 1.6f), r, 0.6f, 20, 4, Weiss * 0.85f); n.Rohr(p + Vector3.up * (h * 0.55f), p + Vector3.up * (h * 0.7f), r + 0.04f, r + 0.04f, 20, 4, Sponsoren.Alle[rnd.Next(10)].a, false); }
                    else { float l = Z(rnd, 18, 22), h = Z(rnd, 7, 11); n.Quader(p + Vector3.up * (h / 2 - 1), new Vector3(20, h + 2, l), q, 4, Color.Lerp(Grau, Bunt(rnd), 0.35f)); n.Plakat(p + q * new Vector3(-s * 10.06f, h - 2.2f, 0), q * Vector3.forward * -s, Vector3.up, 14, 2.8f, rnd.Next(10)); }
                    Koerper(phys, p + Vector3.up * 4, new Vector3(10, 10, 19), q);
                }
            for (int k = 0; k < 6; k++) { int i = I(0.65f + k * 0.026f); int s = k % 2 == 0 ? 1 : -1; var p = P(t, i, s * 96, 0); if (!Platz(t, p, 40)) continue; p.y = Hoehe(ter, p); Kran(B(i), p, Flach(t.Forward(i))); Sperren.Add(new Vector3(p.x, p.z, 18)); }
            // Land: Windraeder, Strommasten, Hoefe
            for (int k = 0; k < 9; k++) { int i = I(0.40f + k * 0.024f); int s = k % 3 == 0 ? -1 : 1; var p = P(t, i, s * (105 + 30 * (k % 2)), 0); if (!Platz(t, p, 40)) continue; p.y = Hoehe(ter, p); Windrad(t, haus, B(i), p, 62, k * 23); }
            { var o = new List<Vector3>(); for (int i = I(0.385f); i < I(0.62f); i += 65) { var p = P(t, i, -74, 0); if (Platz(t, p, 30)) o.Add(p); } var n = new Netz(); if (o.Count > 1) Strommasten(n, ter, o); n.Fertig(t, "Strommasten", haus); }
            for (int k = 0; k < 7; k++) { int i = I(0.39f + k * 0.034f), s = k % 2 == 0 ? 1 : -1; var p = P(t, i, s * 58, 0); if (Leer(p, 16)) Hof(B(i), phys, ter, p, Flach(t.Forward(i)), rnd); }
            { var n = new Netz(); for (int k = 0; k < 4; k++) { int i = I(0.12f + k * 0.21f); Ballon(n, P(t, i, k % 2 == 0 ? 210 : -190, 130 + k * 14), 12, Sponsoren.Alle[k * 2].a, Sponsoren.Alle[k * 2].b, k * 2); } n.Fertig(t, "Ballons", haus, false); }
            foreach (var kv in blocke) kv.Value.Fertig(t, "Bauten", haus);

            // Schilderbruecken, Tempotafeln, Werbung
            {
                var n = new Netz(); string[] orte = { "HAFENSTADT", "NORDTAL", "WINDFELD", "BERGHEIDE" };
                for (int k = 0; k < 12; k++) { int i = I(0.03f + k / 12f); if (NaheBruecke(t, i, 30) || G(i) == Gegend.Tunnel) continue; bool g = k % 2 == 1; string a = orte[(k + 1) % 4], b = orte[(k + 2) % 4]; if (k % 3 == 2) Tempotafel(t, n, i, g, k % 2 == 0 ? "130" : "120"); else Schildbruecke(t, n, i, g, $"{a}\n{2 + k % 5} km", $"{b}\n{6 + (k * 3) % 7} km"); }
                n.Fertig(t, "Schilder", haus); var w = new Netz();
                for (int k = 0; k < 26; k++) { int i = I((k + 0.45f) / 26f), s = k % 2 == 0 ? 1 : -1; if (G(i) == Gegend.Tunnel || NaheBruecke(t, i, 22)) continue; Grosswerbung(w, ter, P(t, i, s * 24.5f, 0), t.Forward(i) , k % 4 == 1 || k % 4 == 2 ? -1 : 1, k); }
                w.Fertig(t, "Werbung", haus);
            }
            Lichtanlage.Masten = masten;
        }
        static readonly Color[] Container = { new Color(0.45f, 0.10f, 0.07f), new Color(0.07f, 0.20f, 0.42f), new Color(0.10f, 0.32f, 0.20f), new Color(0.62f, 0.34f, 0.06f), new Color(0.50f, 0.50f, 0.48f), new Color(0.35f, 0.16f, 0.10f), new Color(0.12f, 0.36f, 0.42f) };

        static bool NaheBruecke(Track t, int i, int punkte) { foreach (var b in Bruecken) if (Mathf.Abs(t.Delta(t.Wrap(i), (int)b.x)) < punkte) return true; return false; }

        /// <summary>Stahlplanke mit Pfosten; die Stossflaeche ist eine glatte, etwas hoehere Wand.</summary>
        static void Leitplanke(Track t, Material haus, float lat, System.Func<int, bool> zu)
        {
            var glatt = Glatt(); var stahl = new Color(0.52f, 0.54f, 0.55f); float s = Mathf.Sign(lat);
            for (int von = 0; von < t.N; von += 200)
            {
                var n = new Netz(); var kv = new List<Vector3>(); var ku = new List<Vector2>(); var kt = new List<int>();
                for (int i = von; i < Mathf.Min(t.N, von + 200); i++)
                {
                    if (!zu(i)) continue; Vector3 Q(int o, float x, float y) => P(t, i + o, lat + s * x, Crown(t, lat) + y); var r = t.right[i] * s;
                    (float x, float y)[] w = { (0.05f, 0.42f), (-0.03f, 0.50f), (0.05f, 0.60f), (-0.03f, 0.70f), (0.05f, 0.79f) };
                    for (int k = 0; k < 4; k++) { Vector3 a = Q(0, w[k].x, w[k].y), b = Q(1, w[k].x, w[k].y), c = Q(1, w[k + 1].x, w[k + 1].y), d = Q(0, w[k + 1].x, w[k + 1].y); var no = Vector3.Cross(d - a, b - a); if (Vector3.Dot(no, r) > 0) no = -no; n.Nach(no, a, b, c, d, new Vector2(i * 2, 0), new Vector2(i * 2 + 2, 0.12f), 4, stahl * (k % 2 == 0 ? 1.1f : 0.85f)); }
                    n.Nach(r, Q(0, 0.07f, 0.42f), Q(1, 0.07f, 0.42f), Q(1, 0.07f, 0.79f), Q(0, 0.07f, 0.79f), Vector2.zero, Vector2.one, 4, stahl * 0.7f); n.Quader(Q(0, 0.16f, 0.35f), new Vector3(0.1f, 0.95f, 0.14f), Flach(t.Forward(i)), 4, stahl * 0.8f);
                    Flaeche(kv, ku, kt, Q(0, 0, -0.3f), Q(1, 0, -0.3f), Q(1, 0, 1.1f), Q(0, 0, 1.1f), -r, Vector2.zero, Vector2.right, Vector2.one, Vector2.up); Flaeche(kv, ku, kt, Q(0, 0.2f, -0.3f), Q(1, 0.2f, -0.3f), Q(1, 0.2f, 1.1f), Q(0, 0.2f, 1.1f), r, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
                n.Fertig(t, "Leitplanke", haus); var g = MakeMesh(t, "Plankenkoerper", kv, ku, kt, haus, SurfaceType.Concrete); if (g) { Object.Destroy(g.GetComponent<MeshRenderer>()); g.GetComponent<MeshCollider>().sharedMaterial = glatt; }
            }
        }

        /// <summary>Ein Hochhaus oder Buerohaus an beliebiger Stelle; Werbung auf der Seite zur Strasse.</summary>
        static void Hochbau(Track t, Netz ziel, GameObject phys, Vector3 ort, Quaternion q, float w, float l, float hoch, System.Random rnd, int seite, Vector3 strasse)
        {
            var n = new Netz(); var r = new Rect(-w / 2, -l / 2, w, l); float saat = rnd.Next(1, 60); const float Fuss = -7;
            n.Bau(new Rect(r.x - 0.1f, r.y - 0.1f, w + 0.2f, l + 0.2f), Fuss, 0.1f, saat, 4, Grau, false);
            if (hoch > 38)
            {
                float so = 4.2f + 3.6f * rnd.Next(1, 4), e = Z(rnd, 1.5f, 3.5f); bool glas = rnd.NextDouble() < 0.72; int art = glas ? 1 : 2; var f = glas ? Glas[rnd.Next(Glas.Length)] : Putz[rnd.Next(Putz.Length)]; var tu = new Rect(r.x + e, r.y + e, w - 2 * e, l - 2 * e);
                n.Bau(r, 0, so, saat, 0, Putz[rnd.Next(Putz.Length)]); n.Gesims(r, so, 0.7f, 0.25f, saat, Grau); float h1 = hoch * Z(rnd, 0.55f, 0.85f); bool stufe = rnd.Next(2) == 0; n.Bau(tu, so + 0.5f, stufe ? h1 : hoch, saat, art, f); n.Gesims(tu, stufe ? h1 : hoch, 1.1f, 0.12f, saat, Grau);
                if (stufe) { float e2 = Z(rnd, 1.5f, 3.5f); tu = new Rect(tu.x + e2, tu.y + e2, tu.width - 2 * e2, tu.height - 2 * e2); n.Bau(tu, h1 + 0.5f, hoch, saat + 1, art, f); n.Gesims(tu, hoch, 1.1f, 0.12f, saat, Grau); }
                n.Bau(new Rect(tu.x + tu.width * 0.25f, tu.y + tu.height * 0.25f, tu.width * 0.5f, tu.height * 0.45f), hoch, hoch + 4, saat, 4, Grau);
                if (hoch > 90) { n.Kasten(new Vector3(0, Stadtplan.H + hoch + 13, 0), new Vector3(0.5f, 19, 0.5f), saat, 4, Grau); n.Kasten(new Vector3(0, Stadtplan.H + hoch + 23, 0), Vector3.one * 0.8f, saat, 10, new Color(1, 0.05f, 0.02f)); }
                // Leuchtband an der Dachkante: nachts ein Zeichen der Skyline
                if (rnd.NextDouble() < 0.45) { var lf = Color.HSVToRGB((float)rnd.NextDouble(), 0.7f, 1); foreach (float y in new[] { hoch - 0.6f }) n.Bau(new Rect(tu.x - 0.08f, tu.y - 0.08f, tu.width + 0.16f, tu.height + 0.16f), y, y + 0.5f, saat, 8, lf, false); }
            }
            else
            {
                hoch = 4.2f + 3.3f * Mathf.Max(1, Mathf.Round((hoch - 4.2f) / 3.3f)); int art = rnd.NextDouble() < 0.55 ? 0 : rnd.NextDouble() < 0.6 ? 3 : 2; var f = Putz[rnd.Next(Putz.Length)]; n.Bau(r, 0, hoch, saat, art, f); n.Gesims(r, 4.05f, 0.25f, 0.12f, saat, f * 0.8f); n.Gesims(r, hoch, 0.8f, 0.15f, saat, Grau);
                for (int k = 0; k < 3; k++) { var g = new Vector3(Z(rnd, 1.5f, 4), Z(rnd, 1, 2.4f), Z(rnd, 1.5f, 3)); n.Kasten(new Vector3(Z(rnd, r.xMin + 4, r.xMax - 4), Stadtplan.H + hoch + g.y / 2, Z(rnd, r.yMin + 4, r.yMax - 4)), g, saat, 4, Grau); }
            }
            ziel.Dazu(n, ort, q);
            // Werbung auf dem Dach, zur Strasse
            if (hoch < 60 && rnd.NextDouble() < 0.4) { var aus = q * Vector3.right * -seite; float b = Mathf.Min(l - 3, 20); var m = ort + aus * (w / 2 - 0.6f) + Vector3.up * (hoch + 1.4f + b * 0.1f); var re = Vector3.Cross(Vector3.up, -aus); ziel.Quader(m - aus * 0.12f, new Vector3(0.2f, b * 0.2f + 0.2f, b + 0.2f), q, 4, Dunkel, true); ziel.Plakat(m, re, Vector3.up, b, b * 0.2f, rnd.Next(10)); }
            Koerper(phys, ort + Vector3.up * hoch / 2, new Vector3(w, hoch, l), q); float kl = Mathf.Min(w, l) * 0.8f; Kloetze.Add(new Klotz { r = new Rect(ort.x - kl / 2, ort.z - kl / 2, kl, kl), h = hoch }); Sperren.Add(new Vector3(ort.x, ort.z, Mathf.Max(w, l) * 0.6f + 2));
        }

        static void Kran(Netz n, Vector3 f, Quaternion q)
        {
            var c = new Color(0.62f, 0.12f, 0.06f); Vector3 W(float x, float y, float z) => f + q * new Vector3(x, y, z); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) n.Quader(W(x * 9, 15, z * 7), new Vector3(1.1f, 34, 1.1f), q, 4, c);
            foreach (int z in new[] { -1, 1 }) { n.Quader(W(0, 14, z * 7), new Vector3(18, 1.1f, 0.9f), q, 4, c, true); n.Quader(W(6, 32, z * 2.6f), new Vector3(58, 1.8f, 0.9f), q, 4, c, true); n.Rohr(W(0, 32, z * 6), W(0, 46, 0), 0.45f, 0.35f, 5, 4, c, false); } n.Rohr(W(0, 46, 0), W(33, 33, 0), 0.16f, 0.16f, 4, 4, Dunkel, false); n.Rohr(W(0, 46, 0), W(-21, 33, 0), 0.16f, 0.16f, 4, 4, Dunkel, false);
            n.Quader(W(12, 30, 0), new Vector3(4, 2.4f, 4), q, 4, Weiss, true); n.Rohr(W(12, 29, 0), W(12, 17, 0), 0.07f, 0.07f, 3, 4, Dunkel, false); n.Quader(W(12, 15.6f, 0), new Vector3(2.44f, 2.58f, 6.1f), q, 4, Container[1], true); n.Quader(W(0, 46.4f, 0), Vector3.one * 0.7f, q, 10, new Color(1, 0.05f, 0.02f));
        }
        /// <summary>Bauernhof: Wohnhaus, Scheune, Silo, Heuballen.</summary>
        static void Hof(Netz n, GameObject phys, Terrain ter, Vector3 ort, Quaternion q, System.Random rnd)
        {
            q *= Quaternion.Euler(0, Z(rnd, -25, 25), 0); Vector3 O(float x, float z) { var p = ort + q * new Vector3(x, 0, z); p.y = Hoehe(ter, p); return p; }
            Giebelhaus(n, phys, O(-9, 0), q, 9, 12, 2, new Color(0.72f, 0.68f, 0.58f), Ziegel[rnd.Next(4)], rnd.Next(60), false); Giebelhaus(n, phys, O(9, 5), q * Quaternion.Euler(0, 90, 0), 11, 19, 1, rnd.Next(2) == 0 ? new Color(0.36f, 0.09f, 0.06f) : new Color(0.30f, 0.20f, 0.12f), Ziegel[2], 0, true);
            var s = O(17, -8); n.Rohr(s - Vector3.up, s + Vector3.up * 11, 2.6f, 2.6f, 14, 4, Weiss * 0.9f); n.Rohr(s + Vector3.up * 11, s + Vector3.up * 13, 2.7f, 0.3f, 14, 4, Grau); Koerper(phys, s + Vector3.up * 5, new Vector3(4.4f, 12, 4.4f), q);
            for (int k = 0; k < 6; k++) Ballen(n, phys, O(-2 + k % 3 * 2.1f, -13 - k / 3 * 2.2f), q);
        }
        static void Ballen(Netz n, GameObject phys, Vector3 p, Quaternion q) { var c = p + Vector3.up * 0.65f; n.Rohr(c - q * Vector3.right * 0.65f, c + q * Vector3.right * 0.65f, 0.75f, 0.75f, 12, 4, new Color(0.62f, 0.48f, 0.20f)); Koerper(phys, c, new Vector3(1.25f, 1.3f, 1.3f), q); }

        static void Grosswerbung(Netz n, Terrain ter, Vector3 ort, Vector3 vor, int nach, int marke)
        {
            // Tafel schraeg zur Fahrtrichtung, auf zwei Stuetzen
            var q = Flach(vor * nach); float yb = Hoehe(ter, ort), y = Mathf.Max(ort.y, yb); Vector3 re = q * Vector3.right, zu = -(q * Vector3.forward), m = new Vector3(ort.x, y + 9, ort.z);
            foreach (int s in new[] { -1, 1 }) n.Quader(new Vector3(ort.x, (yb - 1 + y + 9) / 2, ort.z) + re * s * 1.4f - zu * 0.25f, new Vector3(0.35f, y + 10 - yb, 0.35f), q, 4, Grau); n.Quader(m - zu * 0.12f, new Vector3(9.4f, 2.1f, 0.22f), q, 4, Dunkel, true); n.Plakat(m, re, Vector3.up, 9.2f, 1.9f, marke); n.Plakat(m - zu * 0.25f, -re, Vector3.up, 9.2f, 1.9f, marke + 3); Sperren.Add(new Vector3(ort.x, ort.z, 7));
        }
        static void Tempotafel(Track t, Netz n, int i, bool gegen, string zahl)
        {
            Vector3 r = t.right[i], c = t.center[i]; var q = Flach(t.Forward(i)); float s = gegen ? -1 : 1, ende = s * (t.halfWidth + 2.4f); Vector3 zu = q * Vector3.forward * (gegen ? 1 : -1);
            n.Quader(c + r * ende + Vector3.up * 3.4f, new Vector3(0.4f, 7.8f, 0.4f), q, 4, Grau); n.Quader(c + r * (ende / 2) + Vector3.up * 7.1f, new Vector3(Mathf.Abs(ende), 0.45f, 0.45f), q, 4, Grau, true);
            foreach (float l in AutobahnSpuren) { var m = c + r * s * l + Vector3.up * 6.95f + zu * 0.4f; n.Quader(m, new Vector3(1.9f, 1.9f, 0.25f), q, 4, Dunkel, true); Schrift(t, zahl, m + zu * 0.14f, Quaternion.LookRotation(-zu), 1.0f, new Color(1, 0.75f, 0.25f), true); foreach (int k in new[] { -1, 1 }) n.Quader(m + r * k * 0.78f + Vector3.up * 0.78f + zu * 0.13f, new Vector3(0.14f, 0.14f, 0.04f), q, 10, new Color(1, 0.6f, 0.05f)); }
        }
    }
}
