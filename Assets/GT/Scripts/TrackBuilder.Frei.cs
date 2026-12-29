using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Die offene Welt der freien Fahrt: Landstrasse ohne Mauern, dazu ein Stuntpark mit Schanzen, Driftkreis und Pylonen.</summary>
    public static partial class TrackBuilder
    {
        // Stuntpark: ebene Asphaltflaeche innen neben der Start-Geraden
        static readonly Rect Stuntpark = Rect.MinMaxRect(-90, -243, 210, -5.6f);
        public static Rect Park = Stuntpark;                                    // ebener Platz der geladenen Welt: Stuntpark oder Stadt
        public const float ParkHoehe = 9.915f;
        public static float ZumPark(float x, float z) { float dx = Mathf.Max(0, Mathf.Max(Park.xMin - x, x - Park.xMax)), dz = Mathf.Max(0, Mathf.Max(Park.yMin - z, z - Park.yMax)); return Mathf.Sqrt(dx * dx + dz * dz); }
        /// <summary>Gelaende rund um den Park einebnen.</summary>
        static float ParkGelaende(float x, float z, float h, float weit) { float d = ZumPark(x, z); if (d > weit) return h; float f = Mathf.InverseLerp(4, weit, d); return Mathf.Lerp(ParkHoehe - 0.45f, h, f * f * (3 - 2 * f)); }

        static void Flaeche(List<Vector3> v, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 aussen, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int s = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            Vector3 n = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, aussen) >= 0) tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 }); else tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
        }

        static void Schanze(Track t, Material beton, Vector3 ort, float dreh, float b, float l, float h, float form = 1.6f)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var q = Quaternion.Euler(0, dreh, 0); const int n = 14; float hb = b / 2;
            Vector3 W(float x, float y, float z) => ort + q * new Vector3(x, y, z); float Y(int i) => h * Mathf.Pow(i / (float)n, form);
            for (int i = 0; i < n; i++)
            {
                float z0 = l * i / n, z1 = l * (i + 1) / n, y0 = Y(i), y1 = Y(i + 1);
                Flaeche(v, uv, tri, W(-hb, y0, z0), W(-hb, y1, z1), W(hb, y1, z1), W(hb, y0, z0), Vector3.up, new Vector2(0, z0 / 4), new Vector2(0, z1 / 4), new Vector2(b / 4, z1 / 4), new Vector2(b / 4, z0 / 4));
                foreach (int s in new[] { -1, 1 }) Flaeche(v, uv, tri, W(s * hb, 0, z0), W(s * hb, y0, z0), W(s * hb, y1, z1), W(s * hb, 0, z1), q * Vector3.right * s, new Vector2(z0 / 4, 0), new Vector2(z0 / 4, y0 / 4), new Vector2(z1 / 4, y1 / 4), new Vector2(z1 / 4, 0));
            }
            Flaeche(v, uv, tri, W(-hb, 0, l), W(-hb, h, l), W(hb, h, l), W(hb, 0, l), q * Vector3.forward, Vector2.zero, new Vector2(0, h / 4), new Vector2(b / 4, h / 4), new Vector2(b / 4, 0));
            MakeMesh(t, "Schanze", v, uv, tri, beton, SurfaceType.Concrete, true);
        }

        static void BuildFrei(Track t)
        {
            if (t.def.stadt) { BuildStadt(t); return; }
            if (t.def.autobahn) { BuildAutobahn(t); return; }
            // Mittellinie: Gegenverkehr
            var weiss = Mats.BauFarbe(new Color(0.88f, 0.88f, 0.85f), 0.3f); var strich = new MeshBatch();
            for (int i = 0; i + 1 < t.N; i += 5) strich.Box(P(t, i, 0, 0.004f), new Vector3(0.14f, 0.012f, 3.4f), Quaternion.LookRotation(t.Forward(i), t.Up(i)), weiss, Vector2.one);
            strich.Flush(t.root.transform, "Mittellinie", false);

            // Platz mit schraeg auslaufendem Rand
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var xs = new List<float> { Park.xMin - 6 }; var zs = new List<float> { Park.yMin - 6 };
                for (int i = 0; i <= 15; i++) xs.Add(Mathf.Lerp(Park.xMin, Park.xMax, i / 15f)); xs.Add(Park.xMax + 6);
                for (int i = 0; i <= 12; i++) zs.Add(Mathf.Lerp(Park.yMin, Park.yMax, i / 12f));
                Vector3 V(int a, int b) => new Vector3(xs[a], a == 0 || b == 0 || a == xs.Count - 1 ? ParkHoehe - 0.7f : ParkHoehe, zs[b]); Vector2 U(int a, int b) => new Vector2(xs[a], zs[b]);
                for (int a = 0; a < xs.Count - 1; a++) for (int b = 0; b < zs.Count - 1; b++) Flaeche(v, uv, tri, V(a, b), V(a, b + 1), V(a + 1, b + 1), V(a + 1, b), Vector3.up, U(a, b), U(a, b + 1), U(a + 1, b + 1), U(a + 1, b));
                MakeMesh(t, "Stuntpark", v, uv, tri, Landschaft.Strasse(1, t.halfWidth), SurfaceType.Concrete);
            }

            // Schanzen: Ort, Richtung (Grad), Breite, Laenge, Hoehe
            var beton = Mats.Bau(Tex.Concrete(), 0.15f, new Color(0.95f, 0.62f, 0.25f)); Vector3 O(float x, float z) => new Vector3(x, ParkHoehe - 0.02f, z);
            void Schanze(Vector3 ort, float dreh, float b, float l, float h, float form = 1.6f) => TrackBuilder.Schanze(t, beton, ort, dreh, b, l, h, form);
            Schanze(O(-30, -75), 90, 8, 14, 1.5f); Schanze(O(30, -75), -90, 9, 18, 1.4f, 1f);                       // kleiner Sprung mit Landehang
            Schanze(O(150, -150), -90, 9, 22, 3.2f); Schanze(O(66, -150), 90, 11, 28, 3f, 1f);                       // grosser Sprung
            Schanze(O(-70, -195), 90, 8, 16, 2f, 1f); Schanze(O(-28, -195), -90, 8, 16, 2f, 1f);                     // Tafelberg
            var bau = new MeshBatch(); bau.Box(O(-41, -195) + Vector3.up * 0.98f, new Vector3(26.1f, 2f, 8), Quaternion.identity, beton, new Vector2(6, 2)); bau.Flush(t.root.transform, "Tafel", true);
            Schanze(O(120, -222), 180, 10, 18, 2.4f);                                                               // hinaus auf die Wiese

            // Pylonen: Driftkreis und Slalom, lassen sich umfahren
            var orange = Mats.BauFarbe(new Color(0.95f, 0.35f, 0.08f), 0.35f); var zyl = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            void Pylone(float x, float z)
            {
                var g = new GameObject("Pylone"); g.transform.SetParent(t.root.transform, false); g.transform.position = O(x, z) + Vector3.up * 0.42f; g.transform.localScale = new Vector3(0.32f, 0.38f, 0.32f);
                g.AddComponent<MeshFilter>().sharedMesh = zyl; g.AddComponent<MeshRenderer>().sharedMaterial = orange; g.AddComponent<BoxCollider>().size = new Vector3(1, 2, 1); g.AddComponent<SurfaceTag>().type = SurfaceType.Concrete;
                var rb = g.AddComponent<Rigidbody>(); rb.mass = 5; rb.linearDamping = 0.3f; rb.angularDamping = 0.6f; rb.Sleep();
            }
            for (int i = 0; i < 14; i++) { float a = i * Mathf.PI * 2 / 14; Pylone(150 + Mathf.Cos(a) * 11, -68 + Mathf.Sin(a) * 11); }
            for (int i = 0; i < 9; i++) Pylone(-70 + i * 18, -32);

            // Flutlicht am Park
            var masten = new List<Lichtanlage.Mast>(); var stahl = Mats.BauFarbe(new Color(0.42f, 0.44f, 0.46f), 0.4f, 0.6f);
            foreach (var (x, z) in new[] { (-93f, -60f), (-93f, -190f), (60f, -247f), (213f, -60f), (213f, -190f), (60f, -110f) })
            {
                Vector3 f = O(x, z) - Vector3.up * 0.5f, k = f + Vector3.up * 13; bau.Box(f + Vector3.up * 6.5f, new Vector3(0.28f, 13, 0.28f), Quaternion.identity, stahl, Vector2.one); bau.Box(k, new Vector3(1.6f, 0.4f, 1.6f), Quaternion.identity, stahl, Vector2.one);
                masten.Add(new Lichtanlage.Mast { kopf = k - Vector3.up * 0.3f, ziel = Vector3.Lerp(O(x, z), O(60, -125), 0.15f) });
            }
            bau.Flush(t.root.transform, "Flutlicht", true); Lichtanlage.Masten = masten; LandDetails(t);
        }
    }
}
