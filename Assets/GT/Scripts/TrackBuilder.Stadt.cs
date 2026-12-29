using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Grundriss der Stadt: rechtwinklige Strassen, Bloecke verschieden gross. Alles auf einer ebenen Flaeche rechts neben dem Highway.</summary>
    public static class Stadtplan
    {
        public const float H = TrackBuilder.ParkHoehe, Breit = 16f, Nord = -13.4f, Stufe = 0.12f, Ecke = 5f;
        static readonly float[] bx = { 80, 100, 92, 70, 110, 92, 84, 100 }, bz = { 84, 92, 100, 76, 92, 88 };
        public static readonly float[] SX, SZ;        // Mitten der Strassen (Nord-Sued bei SX, Ost-West bei SZ)
        public static readonly Rect Rand;
        public static readonly int[] Zufahrt = { 1, 4, 7 };          // an diesen Strassen ist die Mauer zum Highway offen
        public static int NX => bx.Length; public static int NZ => bz.Length;
        static Stadtplan()
        {
            float w = Breit; foreach (var b in bx) w += b + Breit; float x = -w / 2 + Breit / 2; SX = new float[bx.Length + 1]; SZ = new float[bz.Length + 1];
            for (int i = 0; i <= bx.Length; i++) { SX[i] = x; if (i < bx.Length) x += bx[i] + Breit; }
            float z = Nord - Breit / 2; for (int i = 0; i <= bz.Length; i++) { SZ[i] = z; if (i < bz.Length) z -= bz[i] + Breit; }
            Rand = Rect.MinMaxRect(-w / 2, SZ[bz.Length] - Breit / 2, w / 2, Nord);
        }
        public static Rect Block(int i, int j) => Rect.MinMaxRect(SX[i] + Breit / 2, SZ[j + 1] + Breit / 2, SX[i + 1] - Breit / 2, SZ[j] - Breit / 2);
        public enum Art { Haeuser, Park, Driftplatz, Schanzen }
        public static Art Was(int i, int j) => i == 3 && j == 2 || i == 1 && j == 4 ? Art.Park : i == 5 && j == 3 ? Art.Driftplatz : i == 6 && j == 1 ? Art.Schanzen : Art.Haeuser;
        /// <summary>Naehe zur Stadtmitte 0..1: dort stehen die Hochhaeuser.</summary>
        public static float Mitte(int i, int j) { float a = (i - 3.5f) / 4.2f, b = (j - 2.5f) / 3.3f; return Mathf.Clamp01(1.15f - Mathf.Sqrt(a * a + b * b)); }
        /// <summary>Naechste Strassenmitte; quer = Strasse laeuft Ost-West.</summary>
        public static Vector3 NaechsteStrasse(Vector3 p, out bool quer)
        {
            float dx = 1e9f, dz = 1e9f, x = 0, z = 0; foreach (float s in SX) if (Mathf.Abs(p.x - s) < dx) { dx = Mathf.Abs(p.x - s); x = s; } foreach (float s in SZ) if (Mathf.Abs(p.z - s) < dz) { dz = Mathf.Abs(p.z - s); z = s; }
            quer = dz < dx; return quer ? new Vector3(Mathf.Clamp(p.x, SX[0], SX[SX.Length - 1]), H, z) : new Vector3(x, H, Mathf.Clamp(p.z, SZ[SZ.Length - 1], SZ[0]));
        }
        /// <summary>Rundkurs um die Bloecke, n-te Strasse von aussen (fuer den Verkehr). Die Ringe kreuzen sich nicht.</summary>
        public static Track Ring(int n)
        {
            float x0 = SX[n], x1 = SX[SX.Length - 1 - n], z0 = SZ[SZ.Length - 1 - n], z1 = SZ[n]; const float r = 12.5f; var p = new List<Vector3>();
            void Gerade(Vector3 a, Vector3 b) { int k = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 25)); for (int i = 0; i <= k; i++) p.Add(Vector3.Lerp(a, b, i / (float)k)); }
            void Bogen(float cx, float cz, float von) { for (int i = 1; i < 6; i++) { float w = (von - i * 15) * Mathf.Deg2Rad; p.Add(new Vector3(cx + Mathf.Cos(w) * r, H, cz + Mathf.Sin(w) * r)); } }
            Gerade(new Vector3(x0 + r, H, z1), new Vector3(x1 - r, H, z1)); Bogen(x1 - r, z1 - r, 90); Gerade(new Vector3(x1, H, z1 - r), new Vector3(x1, H, z0 + r)); Bogen(x1 - r, z0 + r, 0);
            Gerade(new Vector3(x1 - r, H, z0), new Vector3(x0 + r, H, z0)); Bogen(x0 + r, z0 + r, -90); Gerade(new Vector3(x0, H, z0 + r), new Vector3(x0, H, z1 - r)); Bogen(x0 + r, z1 - r, 180);
            var t = Track.Sample(new TrackDef { id = "ring" + n, name = "Ring", width = Breit, pts = p.ToArray(), frei = true }); t.wall = new[] { new float[t.N], new float[t.N] }; for (int i = 0; i < t.N; i++) t.wall[0][i] = t.wall[1][i] = 9; return t;
        }
    }

    /// <summary>Stadt und Highway der zweiten freien Welt: Haeuser mit Fenstern aus dem Shader, Strassen, Laternen, Mittelwand, Bruecken, Tunnel, Schilder.</summary>
    public static partial class TrackBuilder
    {
        public const int HausEbene = 10;       // eigene Ebene: die Kamera weicht Haeusern, Bruecken und Tunnel aus
        public struct Klotz { public Rect r; public float h; }
        public static readonly List<Klotz> Kloetze = new List<Klotz>();              // Haeuser fuer Beleuchtungskarte und Karte
        public static readonly List<Vector3> Stadtbaeume = new List<Vector3>(), Sperren = new List<Vector3>();      // Sperren: x, z, Radius ohne Pflanzen
        public static readonly List<Vector2> Bruecken = new List<Vector2>();         // Stelle (Index), Rampenlaenge
        public static Vector2Int Tunnel; public static int haeuser;
        static readonly float[] BrueckenBei = { 2500, 6300, 9600, 12600 }; const float TunnelVon = 4300, TunnelLang = 420;

        partial class Netz
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(), s = new List<Vector2>(); public readonly List<Color> c = new List<Color>(); public readonly List<Vector4> t = new List<Vector4>(); public readonly List<int> tri = new List<int>();
            /// <summary>Viereck a (unten links), b (unten rechts), c, d von aussen gesehen; uv in Metern, art = Fassade, saat = Zufall des Hauses.</summary>
            public void Vier(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector2 u0, Vector2 u1, float saat, float art, Color farbe)
            {
                int k = v.Count; Vector3 r = (b - a).normalized, nn = Vector3.Cross(d - a, b - a).normalized; v.Add(a); v.Add(b); v.Add(cc); v.Add(d); uv.Add(u0); uv.Add(new Vector2(u1.x, u0.y)); uv.Add(u1); uv.Add(new Vector2(u0.x, u1.y));
                float w = Vector3.Dot(Vector3.Cross(nn, r), d - a) > 0 ? 1 : -1;
                for (int i = 0; i < 4; i++) { n.Add(nn); s.Add(new Vector2(saat, art)); c.Add(farbe); t.Add(new Vector4(r.x, r.y, r.z, w)); }
                tri.Add(k); tri.Add(k + 2); tri.Add(k + 1); tri.Add(k); tri.Add(k + 3); tri.Add(k + 2);
            }
            /// <summary>Wie Vier, die Vorderseite zeigt nach aussen.</summary>
            public void Nach(Vector3 aussen, Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector2 u0, Vector2 u1, float art, Color farbe) { if (Vector3.Dot(Vector3.Cross(d - a, b - a), aussen) >= 0) Vier(a, b, cc, d, u0, u1, 0, art, farbe); else Vier(b, a, d, cc, u0, u1, 0, art, farbe); }
            /// <summary>Quader mit Fassade: Waende ab Hoehe y0 bis y1 (ueber der Strasse), Dach mit Bruestung.</summary>
            public void Bau(Rect r, float y0, float y1, float saat, float art, Color farbe, bool dach = true)
            {
                float g = Stadtplan.H; Vector3 P(float x, float y, float z) => new Vector3(x, g + y, z); float w = r.width, l = r.height, f0 = saat * 37;
                Vier(P(r.xMin, y0, r.yMin), P(r.xMax, y0, r.yMin), P(r.xMax, y1, r.yMin), P(r.xMin, y1, r.yMin), new Vector2(f0, y0), new Vector2(f0 + w, y1), saat, art, farbe);
                Vier(P(r.xMax, y0, r.yMin), P(r.xMax, y0, r.yMax), P(r.xMax, y1, r.yMax), P(r.xMax, y1, r.yMin), new Vector2(f0 + 100, y0), new Vector2(f0 + 100 + l, y1), saat, art, farbe);
                Vier(P(r.xMax, y0, r.yMax), P(r.xMin, y0, r.yMax), P(r.xMin, y1, r.yMax), P(r.xMax, y1, r.yMax), new Vector2(f0 + 200, y0), new Vector2(f0 + 200 + w, y1), saat, art, farbe);
                Vier(P(r.xMin, y0, r.yMax), P(r.xMin, y0, r.yMin), P(r.xMin, y1, r.yMin), P(r.xMin, y1, r.yMax), new Vector2(f0 + 300, y0), new Vector2(f0 + 300 + l, y1), saat, art, farbe);
                if (!dach) return;
                Vier(P(r.xMin, y1, r.yMin), P(r.xMax, y1, r.yMin), P(r.xMax, y1, r.yMax), P(r.xMin, y1, r.yMax), new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMax), saat, 5, farbe);
            }
            public void Kasten(Vector3 m, Vector3 g, float saat, float art, Color farbe) { var r = new Rect(m.x - g.x / 2, m.z - g.z / 2, g.x, g.z); float y = m.y - Stadtplan.H; Bau(r, y - g.y / 2, y + g.y / 2, saat, art, farbe, false);
                Vector3 h = g / 2; Vier(m + new Vector3(-h.x, h.y, -h.z), m + new Vector3(h.x, h.y, -h.z), m + new Vector3(h.x, h.y, h.z), m + new Vector3(-h.x, h.y, h.z), Vector2.zero, new Vector2(g.x, g.z), saat, art, farbe);
                Vier(m + new Vector3(-h.x, -h.y, h.z), m + new Vector3(h.x, -h.y, h.z), m + new Vector3(h.x, -h.y, -h.z), m + new Vector3(-h.x, -h.y, -h.z), Vector2.zero, new Vector2(g.x, g.z), saat, art, farbe); }
            /// <summary>Gesims: umlaufender Vorsprung.</summary>
            public void Gesims(Rect r, float y, float hoch, float vor, float saat, Color farbe) { var q = Rect.MinMaxRect(r.xMin - vor, r.yMin - vor, r.xMax + vor, r.yMax + vor); Bau(q, y, y + hoch, saat, 4, farbe); }
            public GameObject Fertig(Track tr, string name, Material m, bool schatten = true, SurfaceType? boden = null)
            {
                if (tri.Count == 0) return null; var me = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; me.SetVertices(v); me.SetNormals(n); me.SetTangents(t); me.SetUVs(0, uv); me.SetUVs(1, s); me.SetColors(c); me.SetTriangles(tri, 0); me.RecalculateBounds();
                var g = new GameObject(name); g.transform.SetParent(tr.root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = me; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = schatten ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (boden.HasValue) { g.layer = HausEbene; g.AddComponent<MeshCollider>().sharedMesh = me; g.AddComponent<SurfaceTag>().type = boden.Value; }
                return g;
            }
        }

        static Material HausMat() { var m = Landschaft.Mat("Haus", "Haus"); m.SetTexture("_A", Landschaft.Bild("Beton_a")); m.SetTexture("_N", Landschaft.Bild("Beton_n")); m.SetTexture("_B", Resources.Load<Texture2D>("Sponsoren/banden")); return m; }
        static readonly Color Leucht = new Color(1f, 0.93f, 0.78f), Grau = new Color(0.42f, 0.42f, 0.41f), Dunkel = new Color(0.07f, 0.075f, 0.08f), Weiss = new Color(0.72f, 0.72f, 0.69f);

        static void BuildStadt(Track t)
        {
            Kloetze.Clear(); Stadtbaeume.Clear(); Sperren.Clear(); Bruecken.Clear(); haeuser = 0; Tunnel = default;
            var haus = HausMat(); var masten = new List<Lichtanlage.Mast>(); var rnd = new System.Random(4711); float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            Strassen(t, haus); Haeuser(t, haus, R, rnd); Laternen(t, haus, masten); Highway(t, haus, masten); Schilder(t, haus); StadtDetails(t);
            Lichtanlage.Masten = masten;
        }

        // ---------------- Strassen, Gehwege, Plaetze ----------------
        static void Strassen(Track t, Material haus)
        {
            var S = Stadtplan.Rand; float H = Stadtplan.H;
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var xs = new List<float> { S.xMin - 6 }; var zs = new List<float> { S.yMin - 6 };
                for (int i = 0; i <= 30; i++) xs.Add(Mathf.Lerp(S.xMin, S.xMax, i / 30f)); xs.Add(S.xMax + 6); for (int i = 0; i <= 24; i++) zs.Add(Mathf.Lerp(S.yMin, S.yMax, i / 24f));
                Vector3 V(int a, int b) => new Vector3(xs[a], a == 0 || b == 0 || a == xs.Count - 1 ? H - 0.7f : H, zs[b]); Vector2 U(int a, int b) => new Vector2(xs[a], zs[b]);
                for (int a = 0; a < xs.Count - 1; a++) for (int b = 0; b < zs.Count - 1; b++) Flaeche(v, uv, tri, V(a, b), V(a, b + 1), V(a + 1, b + 1), V(a + 1, b), Vector3.up, U(a, b), U(a, b + 1), U(a + 1, b + 1), U(a + 1, b));
                MakeMesh(t, "Stadtboden", v, uv, tri, Landschaft.Strasse(1, t.halfWidth), SurfaceType.Tarmac);
            }
            // Gehwege: Platten mit schraegem Bordstein und gekappten Ecken
            var geh = new Netz(); var wieseV = new List<Vector3>(); var wieseU = new List<Vector2>(); var wieseT = new List<int>();
            for (int i = 0; i < Stadtplan.NX; i++) for (int j = 0; j < Stadtplan.NZ; j++)
                {
                    var b = Stadtplan.Block(i, j); var art = Stadtplan.Was(i, j); if (art == Stadtplan.Art.Driftplatz || art == Stadtplan.Art.Schanzen) continue;
                    var aussen = Achteck(b, Stadtplan.Ecke); var kante = Achteck(new Rect(b.x + 0.22f, b.y + 0.22f, b.width - 0.44f, b.height - 0.44f), Stadtplan.Ecke); float o = H + Stadtplan.Stufe;
                    Vector3 A(int k) => new Vector3(aussen[k % 8].x, H - 0.03f, aussen[k % 8].y); Vector3 K(int k) => new Vector3(kante[k % 8].x, o, kante[k % 8].y); float um = 0;
                    for (int k = 0; k < 8; k++) { float l = (A(k + 1) - A(k)).magnitude; geh.Vier(A(k), A(k + 1), K(k + 1), K(k), new Vector2(um, 0), new Vector2(um + l, 0.25f), 0, 4, Weiss); um += l; }
                    if (art == Stadtplan.Art.Park)
                    {
                        // Rasen mit Weg rundherum
                        var innen = Achteck(new Rect(b.x + 4, b.y + 4, b.width - 8, b.height - 8), Stadtplan.Ecke); Vector3 I(int k) => new Vector3(innen[k % 8].x, o, innen[k % 8].y);
                        for (int k = 0; k < 8; k++) geh.Vier(K(k), K(k + 1), I(k + 1), I(k), new Vector2(0, 0), new Vector2((K(k + 1) - K(k)).magnitude, 4), 0, 6, Weiss);
                        int s = wieseV.Count; for (int k = 0; k < 8; k++) { var p = I(k) + Vector3.up * 0.005f; wieseV.Add(p); wieseU.Add(new Vector2(p.x / 6, p.z / 6)); } for (int k = 1; k < 7; k++) { wieseT.Add(s); wieseT.Add(s + k + 1); wieseT.Add(s + k); }
                        for (float x = b.xMin + 12; x < b.xMax - 8; x += 13) for (float z = b.yMin + 12; z < b.yMax - 8; z += 13) { float w = Mathf.PerlinNoise(x * 0.13f, z * 0.17f); if (w > 0.42f) Stadtbaeume.Add(new Vector3(x + w * 6 - 3, o, z + w * 9 - 4)); }
                    }
                    else { var m = new Vector3(b.center.x, o, b.center.y); for (int k = 0; k < 8; k++) Dreieck(geh, m, K(k), K(k + 1), 6); }
                    // Strassenbaeume
                    if (art == Stadtplan.Art.Haeuser && (i + j) % 2 == 0) for (float x = b.xMin + 14; x < b.xMax - 10; x += 17) { Stadtbaeume.Add(new Vector3(x, o, b.yMin + 1.5f)); Stadtbaeume.Add(new Vector3(x + 6, o, b.yMax - 1.5f)); }
                }
            var g = geh.Fertig(t, "Gehwege", haus, false, SurfaceType.Concrete); g.layer = 0; MakeMesh(t, "Stadtpark", wieseV, wieseU, wieseT, Landschaft.Boden(false, Ton(t)), SurfaceType.Grass);

            // Markierungen: Mittelstriche, Haltelinien, Zebrastreifen
            var mk = new Netz(); const float h = 0.012f;
            void Strich(float x, float z, float bx, float bz) => mk.Vier(new Vector3(x - bx / 2, H + h, z - bz / 2), new Vector3(x + bx / 2, H + h, z - bz / 2), new Vector3(x + bx / 2, H + h, z + bz / 2), new Vector3(x - bx / 2, H + h, z + bz / 2), Vector2.zero, new Vector2(bx, bz), 0, 7, Weiss);
            for (int a = 0; a < Stadtplan.SX.Length; a++) for (int j = 0; j < Stadtplan.NZ; j++)
                { float x = Stadtplan.SX[a], z0 = Stadtplan.SZ[j + 1] + 13, z1 = Stadtplan.SZ[j] - 13; for (float z = z0 + 4; z < z1 - 3; z += 7) Strich(x, z, 0.14f, 3); Strich(x + 4, z1 - 0.4f, 7, 0.4f); Strich(x - 4, z0 + 0.4f, 7, 0.4f); for (int k = 0; k < 9; k++) { Strich(x - 6.4f + k * 1.6f, z1 + 2.4f, 0.7f, 3); Strich(x - 6.4f + k * 1.6f, z0 - 2.4f, 0.7f, 3); } }
            for (int b = 0; b < Stadtplan.SZ.Length; b++) for (int i = 0; i < Stadtplan.NX; i++)
                { float z = Stadtplan.SZ[b], x0 = Stadtplan.SX[i] + 13, x1 = Stadtplan.SX[i + 1] - 13; for (float x = x0 + 4; x < x1 - 3; x += 7) Strich(x, z, 3, 0.14f); Strich(x1 - 0.4f, z - 4, 0.4f, 7); Strich(x0 + 0.4f, z + 4, 0.4f, 7); }
            // Driftplatz: Parkbuchten am Rand, Kreise in der Mitte
            {
                var b = Stadtplan.Block(5, 3); for (float x = b.xMin + 4; x < b.xMax - 3; x += 2.8f) { Strich(x, b.yMin + 3, 0.12f, 5); Strich(x, b.yMax - 3, 0.12f, 5); }
                foreach (float r in new[] { 9f, 20f }) for (int k = 0; k < 72; k++) { float w = k * Mathf.PI / 36, w2 = (k + 0.6f) * Mathf.PI / 36; Vector3 O(float q, float ww) => new Vector3(b.center.x + Mathf.Cos(ww) * q, H + h, b.center.y + Mathf.Sin(ww) * q); mk.Vier(O(r + 0.15f, w), O(r + 0.15f, w2), O(r, w2), O(r, w), Vector2.zero, Vector2.one, 0, 7, new Color(0.8f, 0.55f, 0.08f)); }
            }
            mk.Fertig(t, "Markierung", haus, false);
            // Schanzenplatz
            {
                var b = Stadtplan.Block(6, 1); var c = b.center; var beton = Mats.Bau(Tex.Concrete(), 0.15f, new Color(0.25f, 0.62f, 0.92f)); Vector3 O(float x, float z) => new Vector3(c.x + x, H - 0.02f, c.y + z);
                Schanze(t, beton, O(0, -28), 90, 9, 14, 1.8f); Schanze(t, beton, O(40, -28), -90, 9, 16, 1.6f, 1f); Schanze(t, beton, O(-6, 12), 90, 8, 12, 1.4f, 1f); var tafel = new MeshBatch(); tafel.Box(O(12, 12) + Vector3.up * 0.69f, new Vector3(12.1f, 1.42f, 8), Quaternion.identity, beton, new Vector2(3, 2)); tafel.Flush(t.root.transform, "Tafel", true); Schanze(t, beton, O(30, 12), -90, 8, 12, 1.4f, 1f);
            }
        }
        static Vector2[] Achteck(Rect r, float e) => new[] { new Vector2(r.xMin + e, r.yMin), new Vector2(r.xMax - e, r.yMin), new Vector2(r.xMax, r.yMin + e), new Vector2(r.xMax, r.yMax - e), new Vector2(r.xMax - e, r.yMax), new Vector2(r.xMin + e, r.yMax), new Vector2(r.xMin, r.yMax - e), new Vector2(r.xMin, r.yMin + e) };
        static void Dreieck(Netz n, Vector3 m, Vector3 a, Vector3 b, float art)
        {
            int k = n.v.Count; foreach (var p in new[] { m, a, b }) { n.v.Add(p); n.n.Add(Vector3.up); n.uv.Add(new Vector2(p.x, p.z)); n.s.Add(new Vector2(0, art)); n.c.Add(Weiss); n.t.Add(new Vector4(1, 0, 0, -1)); }
            n.tri.Add(k); if (Vector3.Cross(a - m, b - m).y > 0) { n.tri.Add(k + 1); n.tri.Add(k + 2); } else { n.tri.Add(k + 2); n.tri.Add(k + 1); }
        }

        // ---------------- Haeuser ----------------
        static readonly Color[] Putz = { new Color(0.62f, 0.56f, 0.46f), new Color(0.50f, 0.27f, 0.20f), new Color(0.66f, 0.64f, 0.60f), new Color(0.55f, 0.42f, 0.30f), new Color(0.40f, 0.42f, 0.45f), new Color(0.70f, 0.60f, 0.42f), new Color(0.36f, 0.22f, 0.18f), new Color(0.58f, 0.60f, 0.58f) };
        static readonly Color[] Glas = { new Color(0.20f, 0.30f, 0.38f), new Color(0.16f, 0.24f, 0.24f), new Color(0.26f, 0.28f, 0.32f), new Color(0.30f, 0.24f, 0.18f), new Color(0.12f, 0.20f, 0.32f) };
        static void Haeuser(Track t, Material mat, System.Func<float, float, float> R, System.Random rnd)
        {
            var phys = new GameObject("Hauskoerper") { layer = HausEbene }; phys.transform.SetParent(t.root.transform, false); phys.AddComponent<SurfaceTag>().type = SurfaceType.Concrete;
            var pm = new PhysicsMaterial("Haus") { dynamicFriction = 0.3f, staticFriction = 0.3f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
            for (int i = 0; i < Stadtplan.NX; i++) for (int j = 0; j < Stadtplan.NZ; j++)
                {
                    if (Stadtplan.Was(i, j) != Stadtplan.Art.Haeuser) continue;
                    var b = Stadtplan.Block(i, j); var n = new Netz(); float mitte = Stadtplan.Mitte(i, j); var lose = new List<Rect>();
                    void Teilen(Rect r)
                    {
                        bool x = r.width > r.height; float l = x ? r.width : r.height; if (l < 36 || l < 48 && R(0, 1) < 0.35f) { lose.Add(r); return; }
                        float f = R(0.4f, 0.6f); if (x) { float w = r.width * f; Teilen(new Rect(r.x, r.y, w, r.height)); Teilen(new Rect(r.x + w, r.y, r.width - w, r.height)); } else { float w = r.height * f; Teilen(new Rect(r.x, r.y, r.width, w)); Teilen(new Rect(r.x, r.y + w, r.width, r.height - w)); }
                    }
                    Teilen(new Rect(b.x + 4, b.y + 4, b.width - 8, b.height - 8));
                    foreach (var l in lose)
                    {
                        var r = new Rect(l.x + 0.15f, l.y + 0.15f, l.width - 0.3f, l.height - 0.3f); float saat = Mathf.Floor(R(1, 60)); haeuser++; float klein = Mathf.Min(r.width, r.height), hoch;
                        if (R(0, 1) < mitte * 0.75f && klein > 20)
                        {
                            // Hochhaus: Sockel, Turm (ein- oder zweimal abgesetzt), Krone
                            float so = 4.2f + 3.6f * Mathf.Floor(R(1, 3.9f)); hoch = Mathf.Lerp(45, 165, mitte * R(0.45f, 1)); Color g = Glas[rnd.Next(Glas.Length)]; float art = R(0, 1) < 0.7f ? 1 : 2; Color f = art == 1 ? g : Putz[rnd.Next(Putz.Length)];
                            n.Bau(r, 0, so, saat, 0, Putz[rnd.Next(Putz.Length)]); n.Gesims(r, so, 0.7f, 0.25f, saat, Grau); float e = R(2.5f, klein * 0.14f + 2.5f); var tu = Rect.MinMaxRect(r.xMin + e, r.yMin + e, r.xMax - e, r.yMax - e);
                            float h1 = hoch * R(0.55f, 0.85f); bool stufen = R(0, 1) < 0.55f; n.Bau(tu, so + 0.5f, stufen ? h1 : hoch, saat, art, f); n.Gesims(tu, stufen ? h1 : hoch, 1.1f, 0.12f, saat, Grau);
                            if (stufen) { float e2 = R(2, 4.5f); tu = Rect.MinMaxRect(tu.xMin + e2, tu.yMin + e2, tu.xMax - e2, tu.yMax - e2); n.Bau(tu, h1 + 0.5f, hoch, saat + 1, art, f); n.Gesims(tu, hoch, 1.1f, 0.12f, saat, Grau); }
                            var te = Rect.MinMaxRect(Mathf.Lerp(tu.xMin, tu.xMax, 0.25f), Mathf.Lerp(tu.yMin, tu.yMax, 0.25f), Mathf.Lerp(tu.xMin, tu.xMax, 0.75f), Mathf.Lerp(tu.yMin, tu.yMax, 0.7f)); n.Bau(te, hoch, hoch + 4.5f, saat, 4, Grau);
                            if (hoch > 95) { var c = te.center; n.Kasten(new Vector3(c.x, Stadtplan.H + hoch + 15, c.y), new Vector3(0.5f, 21, 0.5f), saat, 4, Grau); n.Kasten(new Vector3(c.x, Stadtplan.H + hoch + 25.8f, c.y), new Vector3(0.8f, 0.7f, 0.8f), saat, 8, new Color(1, 0.05f, 0.03f)); }
                        }
                        else
                        {
                            hoch = 4.2f + 3.3f * Mathf.Floor(R(2, 4.5f + mitte * 6)); float art = R(0, 1) < 0.62f ? 0 : R(0, 1) < 0.6f ? 3 : 2; Color f = Putz[rnd.Next(Putz.Length)]; n.Bau(r, 0, hoch, saat, art, f); n.Gesims(r, 4.05f, 0.25f, 0.12f, saat, f * 0.8f); n.Gesims(r, hoch, 0.9f, 0.18f, saat, Color.Lerp(f, Grau, 0.5f));
                            for (int k = 0; k < 3; k++) { var g = new Vector3(R(1.5f, 4), R(1, 2.4f), R(1.5f, 3)); n.Kasten(new Vector3(R(r.xMin + 4, r.xMax - 4), Stadtplan.H + hoch + g.y / 2, R(r.yMin + 4, r.yMax - 4)), g, saat, 4, Grau); }
                            if (hoch > 13 && R(0, 1) < 0.35f) Tafel(t, n, r, hoch, rnd);
                        }
                        Kloetze.Add(new Klotz { r = r, h = hoch }); var k2 = phys.AddComponent<BoxCollider>(); k2.center = new Vector3(r.center.x, Stadtplan.H + hoch / 2, r.center.y); k2.size = new Vector3(r.width, hoch, r.height); k2.sharedMaterial = pm;
                    }
                    n.Fertig(t, "Block " + i + "." + j, mat);
                }
        }
        /// <summary>Werbetafel einer erfundenen Marke auf dem Dach, zur Strasse hin.</summary>
        static void Tafel(Track t, Netz n, Rect r, float hoch, System.Random rnd)
        {
            var m = Sponsoren.Alle[rnd.Next(Sponsoren.Alle.Length)]; int seite = rnd.Next(4); float b = Mathf.Min(15, (seite < 2 ? r.width : r.height) - 3); Vector3 nach = seite == 0 ? Vector3.back : seite == 1 ? Vector3.forward : seite == 2 ? Vector3.left : Vector3.right;
            var c = new Vector3(r.center.x, Stadtplan.H + hoch + 4, r.center.y) + Vector3.Scale(nach, new Vector3(r.width / 2 - 0.8f, 0, r.height / 2 - 0.8f)); Vector3 g = seite < 2 ? new Vector3(b, 4.6f, 0.3f) : new Vector3(0.3f, 4.6f, b); n.Kasten(c, g, 0, 9, m.a);
            for (int s = -1; s <= 1; s += 2) n.Kasten(c - Vector3.up * 3 + (seite < 2 ? Vector3.right : Vector3.forward) * s * b * 0.35f, new Vector3(0.25f, 2.4f, 0.25f), 0, 4, Grau);
            Schrift(t, m.name.ToUpperInvariant(), c + nach * 0.18f, Quaternion.LookRotation(-nach), Mathf.Min(2.6f, b * 1.45f / Mathf.Max(3, m.name.Length)), m.b, true);
        }

        // ---------------- Schrift ----------------
        static Material schrift; static Font schriftart;
        static void Schrift(Track t, string text, Vector3 ort, Quaternion q, float hoch, Color farbe, bool leuchtet)
        {
            if (!Landschaft.Moeglich) return; if (!schriftart) schriftart = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var g = new GameObject("Schrift"); g.transform.SetParent(t.root.transform, false); g.transform.SetPositionAndRotation(ort, q); var tm = g.AddComponent<TextMesh>(); tm.font = schriftart; tm.fontStyle = FontStyle.Bold; tm.fontSize = 64; tm.characterSize = hoch * 0.17f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.text = text; tm.color = farbe;
            schriftart.RequestCharactersInTexture(text, 64, FontStyle.Bold); if (!schrift) { var r = Resources.Load<Material>("ShaderRefs/Schrift"); schrift = r ? new Material(r) : new Material(schriftart.material); } schrift.mainTexture = schriftart.material.mainTexture;
            var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = schrift; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------- Laternen und Ampeln der Stadt ----------------
        static void Laternen(Track t, Material haus, List<Lichtanlage.Mast> masten)
        {
            var n = new Netz(); float H = Stadtplan.H + Stadtplan.Stufe; var pfosten = new GameObject("Pfosten"); pfosten.transform.SetParent(t.root.transform, false); pfosten.AddComponent<SurfaceTag>().type = SurfaceType.Concrete;
            void Stange(Vector3 f, float h) { n.Kasten(f + Vector3.up * (h / 2 - 0.1f), new Vector3(0.16f, h + 0.2f, 0.16f), 0, 4, Dunkel * 3); var c = pfosten.AddComponent<BoxCollider>(); c.center = f + Vector3.up * h / 2; c.size = new Vector3(0.2f, h, 0.2f); }
            void Laterne(Vector3 f, Vector3 zu) { Stange(f, 8.5f); var k = f + Vector3.up * 8.5f + zu * 1.2f; n.Kasten(f + Vector3.up * 8.55f + zu * 0.9f, new Vector3(0.12f + Mathf.Abs(zu.x) * 1.9f, 0.1f, 0.12f + Mathf.Abs(zu.z) * 1.9f), 0, 4, Dunkel * 3); n.Kasten(k + zu * 0.5f, new Vector3(0.35f + Mathf.Abs(zu.x) * 0.5f, 0.12f, 0.35f + Mathf.Abs(zu.z) * 0.5f), 0, 8, Leucht); masten.Add(new Lichtanlage.Mast { kopf = k + zu * 0.5f - Vector3.up * 0.15f, ziel = f + zu * 4 }); }
            for (int a = 0; a < Stadtplan.SX.Length; a++) for (int j = 0; j < Stadtplan.NZ; j++) { float x = Stadtplan.SX[a], z0 = Stadtplan.SZ[j + 1] + 8, z1 = Stadtplan.SZ[j] - 8; for (int k = 0; k < 2; k++) { float s = (k + a + j) % 2 == 0 ? 1 : -1; if (a == 0) s = 1; if (a == Stadtplan.SX.Length - 1) s = -1; int bi = s > 0 ? a : a - 1; var was = Stadtplan.Was(bi, j); float y = was == Stadtplan.Art.Haeuser || was == Stadtplan.Art.Park ? H : Stadtplan.H; Laterne(new Vector3(x + s * 8.6f, y, Mathf.Lerp(z0, z1, 0.25f + 0.5f * k)), Vector3.right * -s); } }
            for (int b = 0; b < Stadtplan.SZ.Length; b++) for (int i = 0; i < Stadtplan.NX; i++) { float z = Stadtplan.SZ[b], x0 = Stadtplan.SX[i] + 8, x1 = Stadtplan.SX[i + 1] - 8; for (int k = 0; k < 2; k++) { float s = (k + b + i) % 2 == 0 ? 1 : -1; if (b == 0) s = -1; if (b == Stadtplan.SZ.Length - 1) s = 1; int bj = s > 0 ? b - 1 : b; var was = Stadtplan.Was(i, bj); float y = was == Stadtplan.Art.Haeuser || was == Stadtplan.Art.Park ? H : Stadtplan.H; Laterne(new Vector3(Mathf.Lerp(x0, x1, 0.25f + 0.5f * k), y, z + s * 8.6f), Vector3.forward * -s); } }
            // Ampeln: gelbes Blinklicht
            for (int a = 1; a < Stadtplan.SX.Length - 1; a++) for (int b = 1; b < Stadtplan.SZ.Length - 1; b++) if ((a + b) % 2 == 0) foreach (var (sx, sz) in new[] { (1f, 1f), (-1f, -1f) })
                    { var f = new Vector3(Stadtplan.SX[a] + sx * 10.8f, H, Stadtplan.SZ[b] + sz * 10.8f); Stange(f, 3.6f); n.Kasten(f + Vector3.up * 3.3f, new Vector3(0.34f, 1.0f, 0.34f), 0, 4, Dunkel); n.Kasten(f + Vector3.up * 3.3f, new Vector3(0.36f, 0.2f, 0.36f), 0, 10, new Color(1, 0.55f, 0.05f)); }
            n.Fertig(t, "Laternen", haus);
        }

        // ---------------- Highway ----------------
        static void Highway(Track t, Material haus, List<Lichtanlage.Mast> masten)
        {
            int I(float m) => t.Wrap(Mathf.RoundToInt(m / t.spacing)); float x0 = t.center[0].x;
            // Fahrspuren: 3 je Richtung
            for (int von = 0; von < t.N; von += 300)
            {
                var n = new Netz(); int bis = Mathf.Min(t.N, von + 300);
                void Band(int a, int b, float lat, float br) { Vector3 A(int i, float l) => P(t, i, l, Crown(t, l) + 0.012f); n.Vier(A(a, lat - br / 2), A(a, lat + br / 2), A(b, lat + br / 2), A(b, lat - br / 2), Vector2.zero, new Vector2(br, 6), 0, 7, Weiss); }
                for (int i = von; i < bis; i += 3) for (int s = -1; s <= 1; s += 2) { Band(i, Mathf.Min(i + 3, t.N), s * 1.0f, 0.16f); if (i % 9 == 0) { Band(i, i + 3, s * 4.5f, 0.15f); Band(i, i + 3, s * 8.1f, 0.15f); } }
                n.Fertig(t, "Spuren", haus, false);
            }
            // Mittelwand mit Durchfahrten an den Stadtzufahrten und alle 1,5 km; dazu eine Wand zwischen Highway und Ringstrasse
            var offen = new bool[t.N]; foreach (int z in Stadtplan.Zufahrt) for (int k = -7; k <= 7; k++) offen[t.Wrap(Mathf.RoundToInt((Stadtplan.SX[z] - x0) / t.spacing) + k)] = true; for (float m = 1900; m < t.length - 300; m += 1500) for (int k = -9; k <= 9; k++) offen[t.Wrap(I(m) + k)] = true;
            void Wand(float lat, int von, int bis, System.Func<int, bool> zu, string name) => Betonwand(t, haus, lat, von, bis, zu, name);
            Wand(0, 0, t.N, i => !offen[t.Wrap(i)], "Mittelwand"); int stadtA = Mathf.CeilToInt((Stadtplan.Rand.xMin - x0) / t.spacing), stadtB = Mathf.FloorToInt((Stadtplan.Rand.xMax - x0) / t.spacing);
            Wand(t.halfWidth + Apron - 0.36f, stadtA, stadtB, i => i >= stadtA && i < stadtB && !offen[t.Wrap(i)], "Stadtwand");
            // Leitpfosten (ohne Koerper) und Laternen in Stadtnaehe
            var klein = new Netz(); for (int i = 0; i < t.N; i += 25) for (int s = -1; s <= 1; s += 2) { if (s > 0 && i >= stadtA && i <= stadtB) continue; var f = P(t, i, s * (t.halfWidth + 2.1f), -0.2f); klein.Kasten(f + Vector3.up * 0.55f, new Vector3(0.12f, 1.1f, 0.12f), 0, 4, Weiss); klein.Kasten(f + Vector3.up * 0.95f, new Vector3(0.13f, 0.18f, 0.13f), 0, 9, s > 0 ? new Color(1f, 0.6f, 0.2f) : new Color(0.9f, 0.9f, 0.9f)); }
            for (int i = stadtA - 160; i < stadtB + 160; i += 24)
            {
                int a = t.Wrap(i); if (offen[a]) continue; var f = P(t, a, 0, 0.8f); klein.Kasten(f + Vector3.up * 5, new Vector3(0.2f, 10, 0.2f), 0, 4, Grau); var r = t.right[a];
                klein.Kasten(f + Vector3.up * 10, new Vector3(0.14f + Mathf.Abs(r.x) * 5, 0.12f, 0.14f + Mathf.Abs(r.z) * 5), 0, 4, Grau); foreach (float s in new[] { -2.4f, 2.4f }) { var k = f + Vector3.up * 9.9f + r * s; klein.Kasten(k, new Vector3(0.5f, 0.14f, 0.7f), 0, 8, Leucht); }
                masten.Add(new Lichtanlage.Mast { kopf = f + Vector3.up * 9.8f, ziel = P(t, a, 0, 0) });
            }
            klein.Fertig(t, "Pfosten", haus);
            foreach (float m in BrueckenBei) Bruecke(t, haus, I(m)); Roehre(t, haus, I(TunnelVon), I(TunnelVon + TunnelLang), masten);
        }

        static PhysicsMaterial Glatt() => new PhysicsMaterial("Wand") { dynamicFriction = 0.12f, staticFriction = 0.12f, bounciness = 0.02f, frictionCombine = PhysicsMaterialCombine.Minimum };
        /// <summary>Betonleitwand laengs der Strecke im Abstand lat, wo zu(i) gilt; in Stuecken von 400 m.</summary>
        static readonly Color Beton = new Color(0.32f, 0.31f, 0.295f);      // hell, aber in praller Sonne nicht ueberstrahlt
        static void Betonwand(Track t, Material haus, float lat, int von, int bis, System.Func<int, bool> zu, string name)
        {
            var glatt = Glatt(); float[] pb = { 0.34f, 0.30f, 0.14f, 0.10f }, ph = { -0.12f, 0.10f, 0.38f, 0.92f };
            for (int s = von; s < bis; s += 200)
            {
                var n = new Netz(); for (int i = s; i < Mathf.Min(bis, s + 200); i++)
                {
                    if (!zu(i)) continue; Vector3 Q(int k, int o, float si) => P(t, i + o, lat + si * pb[k], Crown(t, Mathf.Clamp(lat, -t.halfWidth, t.halfWidth)) + ph[k]); float u = i * t.spacing, u1 = u + t.spacing;
                    var re = t.right[t.Wrap(i)]; var vo = t.Forward(i); foreach (int si in new[] { -1, 1 }) for (int k = 0; k < 3; k++) n.Nach(re * si, Q(k, 0, si), Q(k, 1, si), Q(k + 1, 1, si), Q(k + 1, 0, si), new Vector2(u, ph[k]), new Vector2(u1, ph[k + 1]), 4, Beton);
                    n.Nach(Vector3.up, Q(3, 0, -1), Q(3, 1, -1), Q(3, 1, 1), Q(3, 0, 1), new Vector2(u, 0), new Vector2(u1, 0.3f), 4, Beton);
                    if (!zu(i - 1)) n.Nach(-vo, Q(0, 0, 1), Q(0, 0, -1), Q(3, 0, -1), Q(3, 0, 1), Vector2.zero, Vector2.one, 4, new Color(0.8f, 0.5f, 0.08f)); if (!zu(i + 1)) n.Nach(vo, Q(0, 1, -1), Q(0, 1, 1), Q(3, 1, 1), Q(3, 1, -1), Vector2.zero, Vector2.one, 4, new Color(0.8f, 0.5f, 0.08f));
                }
                var g = n.Fertig(t, name, haus, true, SurfaceType.Concrete); if (g) { g.layer = 0; g.GetComponent<MeshCollider>().sharedMaterial = glatt; }
            }
        }

        /// <summary>Befahrbare Bruecke quer ueber den Highway: Rampen laufen auf beiden Seiten bis ins Gelaende.</summary>
        static void Bruecke(Track t, Material haus, int i)
        {
            var ter = t.root.GetComponentInChildren<Terrain>(); const float hoch = 7.4f, hb = 5.5f, steil = 0.13f; Vector3 c = t.center[i], r = t.right[i], v = Vector3.Cross(r, Vector3.up); float lang = 0;
            float Boden(float d) { var p = c + r * d; return ter.SampleHeight(p) + ter.transform.position.y; }
            float sp = t.halfWidth + 5;      // halbe Spannweite zwischen den Widerlagern
            float Y(float d) { float a = Mathf.Abs(d), k = a - sp; return c.y + hoch - (k <= 0 ? 0 : k < 14 ? steil * k * k / 28 : steil * (k - 7)); }
            var lat = new List<float>(); foreach (int s in new[] { -1, 1 }) { float d = sp; while (d < 190) { lat.Add(s * d); if (Y(d) < Boden(s * d) - 1.2f) break; d += 3; } lang = Mathf.Max(lang, d); } lat.Add(-6); lat.Add(0); lat.Add(6); lat.Sort();
            var n = new Netz(); var bahn = new List<Vector3>(); var bu = new List<Vector2>(); var bt = new List<int>(); Vector3 W(float d, float q, float y) { var p = c + r * d + v * q; p.y = y; return p; }
            for (int k = 0; k + 1 < lat.Count; k++)
            {
                float a = lat[k], b = lat[k + 1], ya = Y(a), yb = Y(b); bool frei = Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) <= sp + 0.1f; float ua = frei ? ya - 1.0f : Mathf.Min(ya - 0.2f, Boden(a) - 2), ub = frei ? yb - 1.0f : Mathf.Min(yb - 0.2f, Boden(b) - 2);
                Flaeche(bahn, bu, bt, W(a, -hb, ya), W(a, hb, ya), W(b, hb, yb), W(b, -hb, yb), Vector3.up, new Vector2(-hb, a), new Vector2(hb, a), new Vector2(hb, b), new Vector2(-hb, b));
                n.Vier(W(a, -hb, ua), W(b, -hb, ub), W(b, -hb, yb), W(a, -hb, ya), new Vector2(a, 0), new Vector2(b, 2), 0, 4, Weiss); n.Vier(W(b, hb, ub), W(a, hb, ua), W(a, hb, ya), W(b, hb, yb), new Vector2(-b, 0), new Vector2(-a, 2), 0, 4, Weiss);
                if (frei) n.Vier(W(a, hb, ua), W(b, hb, ub), W(b, -hb, ub), W(a, -hb, ua), new Vector2(a, 0), new Vector2(b, hb * 2), 0, 4, Grau);
                // Bruestung innen und aussen
                foreach (int s in new[] { -1, 1 }) { float q0 = s * hb, q1 = s * (hb - 0.3f); void L(float q, bool um) { if (um) n.Vier(W(b, q, yb), W(a, q, ya), W(a, q, ya + 0.95f), W(b, q, yb + 0.95f), new Vector2(-b, 0), new Vector2(-a, 0.95f), 0, 4, Weiss); else n.Vier(W(a, q, ya), W(b, q, yb), W(b, q, yb + 0.95f), W(a, q, ya + 0.95f), new Vector2(a, 0), new Vector2(b, 0.95f), 0, 4, Weiss); } L(q0, s > 0); L(q1, s < 0);
                    var o0 = W(a, q1, ya + 0.95f); var o1 = W(b, q1, yb + 0.95f); var o2 = W(b, q0, yb + 0.95f); var o3 = W(a, q0, ya + 0.95f); if (Vector3.Cross(o3 - o0, o1 - o0).y > 0) n.Vier(o0, o1, o2, o3, Vector2.zero, Vector2.one, 0, 4, Weiss); else n.Vier(o3, o2, o1, o0, Vector2.zero, Vector2.one, 0, 4, Weiss); }
            }
            // Widerlager zur Fahrbahn hin
            foreach (int s in new[] { -1, 1 }) { float d = s * sp, yo = Y(d) - 0.9f, yu = Boden(d) - 2; n.Nach(r * -s, W(d, hb, yu), W(d, -hb, yu), W(d, -hb, yo), W(d, hb, yo), Vector2.zero, new Vector2(hb * 2, yo - yu), 4, Weiss); }
            n.Fertig(t, "Bruecke", haus, true, SurfaceType.Concrete); var g = MakeMesh(t, "Brueckenbahn", bahn, bu, bt, Landschaft.Strasse(1, hb), SurfaceType.Tarmac, true); g.layer = HausEbene;
            for (float d = -lang; d <= lang; d += 8) { var p = c + r * d; Sperren.Add(new Vector3(p.x, p.z, 13)); } Bruecken.Add(new Vector2(i, lang));
        }

        /// <summary>Tunnelroehre aus Beton mit Leuchtbaendern.</summary>
        static void Roehre(Track t, Material haus, int von, int bis, List<Lichtanlage.Mast> masten)
        {
            Vector2[] p = { new Vector2(-14.4f, -0.5f), new Vector2(-14.4f, 3.6f), new Vector2(-11.5f, 5.8f), new Vector2(-6, 7f), new Vector2(0, 7.4f), new Vector2(6, 7f), new Vector2(11.5f, 5.8f), new Vector2(14.4f, 3.6f), new Vector2(14.4f, -0.5f) }; Vector2 A(int k) { var q = p[k]; return new Vector2(q.x * 1.07f, q.y < 0 ? -3 : q.y + 0.9f); }
            float breit = (t.halfWidth + 2.4f) / 14.4f; for (int k = 0; k < p.Length; k++) p[k].x *= breit;
            var innen = new Color(0.55f, 0.55f, 0.52f); int teile = p.Length - 1; Vector3 W(int i, Vector2 q) => t.center[t.Wrap(i)] + t.right[t.Wrap(i)] * q.x + Vector3.up * q.y;
            for (int s = von; s < bis; s += 60)
            {
                var n = new Netz(); int e = Mathf.Min(bis, s + 60);
                for (int i = s; i < e; i += 3)
                {
                    int j = Mathf.Min(e, i + 3); float u = i * 2, u1 = j * 2, um = 0;
                    for (int k = 0; k < teile; k++) { float l = (p[k + 1] - p[k]).magnitude; var au = W(i, (p[k] + p[k + 1]) / 2) - W(i, new Vector2(0, 2)); n.Nach(-au, W(i, p[k]), W(j, p[k]), W(j, p[k + 1]), W(i, p[k + 1]), new Vector2(u, um), new Vector2(u1, um + l), 11, innen); n.Nach(au, W(i, A(k)), W(j, A(k)), W(j, A(k + 1)), W(i, A(k + 1)), new Vector2(u, um), new Vector2(u1, um + l), 4, Grau); um += l; }
                    if (i % 6 == 0) foreach (float x in new[] { -5.2f * breit, 5.2f * breit }) { Vector2 a = new Vector2(x - 0.25f, 6.75f), b = new Vector2(x + 0.25f, 6.75f); n.Vier(W(i, a), W(i, b), W(j, b), W(j, a), Vector2.zero, Vector2.one, 0, 8, Leucht); n.Vier(W(j, a), W(j, b), W(i, b), W(i, a), Vector2.zero, Vector2.one, 0, 8, Leucht); }
                }
                foreach (int i in new[] { s == von ? von : -1, e == bis ? bis : -1 }) if (i >= 0) for (int k = 0; k < teile; k++) n.Nach(t.Forward(i) * (i == von ? -1 : 1), W(i, p[k]), W(i, p[k + 1]), W(i, A(k + 1)), W(i, A(k)), Vector2.zero, Vector2.one, 4, Weiss);
                n.Fertig(t, "Tunnel", haus, true, SurfaceType.Concrete);
            }
            for (int i = von - 6; i <= bis + 6; i += 4) { var c = t.center[t.Wrap(i)]; Sperren.Add(new Vector3(c.x, c.z, 19 * breit)); } for (int i = von + 6; i < bis; i += 14) masten.Add(new Lichtanlage.Mast { kopf = W(i, new Vector2(0, 6.9f)), ziel = W(i, Vector2.zero) }); Tunnel = new Vector2Int(von, bis);
        }

        // ---------------- Schilderbruecken ----------------
        static void Schilder(Track t, Material haus)
        {
            var n = new Netz(); float x0 = t.center[0].x; int Bei(float x) => t.Wrap(Mathf.RoundToInt((x - x0) / t.spacing));
            void Bruecke(int i, bool gegen, params string[] tafeln) => Schildbruecke(t, n, i, gegen, tafeln);
            Bruecke(Bei(-540), false, "NORDTAL\ngeradeaus", "NEUHAFEN\nStadtmitte 200 m"); Bruecke(Bei(530), true, "WESTKÜSTE\ngeradeaus", "NEUHAFEN\nüber die Lücke links");
            Bruecke(Bei(620), false, "NORDTAL 6 km\nBERGHEIDE 11 km", "TUNNEL\n3 km"); int m1 = t.Wrap((int)(t.length * 0.5f / 2)); Bruecke(m1, false, "NEUHAFEN 8 km", "BERGHEIDE\nWaldweg"); Bruecke(t.Wrap(m1 + 60), true, "NORDTAL 4 km\nNEUHAFEN 8 km"); Bruecke(t.Wrap(t.N - 700), false, "NEUHAFEN\nStadtmitte 2 km");
            n.Fertig(t, "Schilder", haus);
        }

        static readonly Color Blau = new Color(0.02f, 0.10f, 0.36f);
        /// <summary>Schilderbruecke ueber einer Fahrtrichtung.</summary>
        static void Schildbruecke(Track t, Netz n, int i, bool gegen, params string[] tafeln)
        {
                Vector3 r = t.right[i], v = t.Forward(i); v.y = 0; v.Normalize(); var c = t.center[i]; float s = gegen ? -1 : 1; Vector3 zu = gegen ? v : -v;      // Schrift schaut dem Verkehr entgegen
                void Balken(Vector3 m, float quer, float hoch, float tief, float art, Color f) { Vector3 q = r * quer / 2, l = v * tief / 2, h = Vector3.up * hoch / 2; n.Nach(-v, m - q - l - h, m + q - l - h, m + q - l + h, m - q - l + h, Vector2.zero, new Vector2(quer, hoch), art, f); n.Nach(v, m - q + l - h, m + q + l - h, m + q + l + h, m - q + l + h, Vector2.zero, new Vector2(quer, hoch), art, f); n.Nach(r, m + q - l - h, m + q + l - h, m + q + l + h, m + q - l + h, Vector2.zero, new Vector2(tief, hoch), art, f); n.Nach(-r, m - q - l - h, m - q + l - h, m - q + l + h, m - q - l + h, Vector2.zero, new Vector2(tief, hoch), art, f); n.Nach(Vector3.down, m - q - l - h, m + q - l - h, m + q + l - h, m - q + l - h, Vector2.zero, new Vector2(quer, tief), art, f); }
                float ende = s * (t.halfWidth + 2.4f); Balken(c + r * ende + Vector3.up * 3.3f, 0.35f, 7.6f, 0.35f, 4, Grau); Balken(c + r * (ende / 2 + s * 0.6f) + Vector3.up * 7, Mathf.Abs(ende) - 0.6f, 0.4f, 0.4f, 4, Grau);
                for (int k = 0; k < tafeln.Length; k++) { float q = s * (tafeln.Length == 1 ? 6.4f : 3.4f + 6.4f * k); var m = c + r * q + Vector3.up * 7.1f + zu * 0.35f; Balken(m, 6f, 2.6f, 0.12f, 9, Blau); Schrift(t, tafeln[k], m + zu * 0.08f, Quaternion.LookRotation(-zu), 0.62f, Color.white, true); }
        }
    }
}
