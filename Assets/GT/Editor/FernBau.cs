using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GT.EditorTools
{
    /// <summary>
    /// Baut je Auto zwei grobe Netze fuer grosse Felder (CarModel.fern): Aussenhaut auf ein Raster zusammengefasst, alles Unsichtbare weggelassen,
    /// Unternetz 0 = Lack (GT/Lack, Muster aus der Lage), Unternetz 1 = Rest mit Punktfarben (GT/Fern), Raeder als einfache Zylinder.
    /// </summary>
    public static class FernBau
    {
        static readonly Dictionary<Texture, Texture2D> bilder = new Dictionary<Texture, Texture2D>();
        static readonly float[] Raster = { 0.075f, 0.19f };

        public static void Baue(GameObject root, GT.CarModel model, string meshDir, string id)
        {
            var netze = new Mesh[2];
            var P = new List<Vector3>(); var N = new List<Vector3>(); var F = new List<Color>(); var T = new List<int>(); var art = new List<int>();     // art: Material je Dreieck, 0 = Lack
            var matNr = new Dictionary<Material, int>(); int naechste = 1;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                bool rad = false; for (var t = mf.transform; t && t != root.transform; t = t.parent) { rad |= t == model.steeringWheel; foreach (var w in model.wheels) rad |= t == w; foreach (var w in model.knuckles) rad |= t && t == w; }
                if (rad) continue;
                var me = mf.sharedMesh; var ms = mf.GetComponent<Renderer>().sharedMaterials; var zu = mf.transform.localToWorldMatrix;
                var v = me.vertices; var n = me.normals; var uv = me.uv; int b = P.Count;
                for (int i = 0; i < v.Length; i++) { P.Add(zu.MultiplyPoint3x4(v[i])); N.Add(n.Length > i ? zu.MultiplyVector(n[i]).normalized : Vector3.up); F.Add(Color.gray); }
                for (int s = 0; s < me.subMeshCount; s++)
                {
                    var m = ms[Mathf.Min(s, ms.Length - 1)]; if (!m) continue;
                    bool lack = !string.IsNullOrEmpty(model.paintMaterial) && m.name.StartsWith(model.paintMaterial);
                    if (!matNr.TryGetValue(m, out int nr)) matNr[m] = nr = lack ? 0 : naechste++;
                    var tr = me.GetTriangles(s);
                    foreach (int i in tr) { T.Add(b + i); if (!lack) F[b + i] = Farbe(m, uv.Length > i ? uv[i] : Vector2.zero); }
                    for (int i = 0; i < tr.Length; i += 3) art.Add(nr);
                }
            }
            var aussen = Sichtbar(P, T, out var grenze);
            string info = "";
            for (int k = 0; k < 2; k++)
            {
                float r = Raster[k];
                var platz = new Dictionary<(int, int, int, int, int), int>(); var p = new List<Vector3>(); var nn = new List<Vector3>(); var c = new List<Vector4>(); var z = new List<int>();
                var t0 = new List<int>(); var t1 = new List<int>(); var schon = new HashSet<(int, int, int)>();
                int Punkt(int i, int nr, int achse)
                {
                    var q = P[i]; var key = (Mathf.FloorToInt(q.x / r + 0.5f), Mathf.FloorToInt(q.y / r), Mathf.FloorToInt(q.z / r), achse, nr);
                    if (!platz.TryGetValue(key, out int j)) { platz[key] = j = p.Count; p.Add(Vector3.zero); nn.Add(Vector3.zero); c.Add(Vector4.zero); z.Add(0); }
                    p[j] += q; nn[j] += N[i]; c[j] += (Vector4)F[i]; z[j]++; return j;
                }
                for (int d = 0; d < art.Count; d++)
                {
                    int a = T[d * 3], b = T[d * 3 + 1], e = T[d * 3 + 2];
                    if (!aussen[d]) continue;
                    var fn = Vector3.Cross(P[b] - P[a], P[e] - P[a]); int achse = Mathf.Abs(fn.y) > Mathf.Max(Mathf.Abs(fn.x), Mathf.Abs(fn.z)) ? fn.y > 0 ? 0 : 1 : Mathf.Abs(fn.x) > Mathf.Abs(fn.z) ? fn.x > 0 ? 2 : 3 : fn.z > 0 ? 4 : 5;
                    if (achse == 1) continue;      // Unterboden sieht niemand
                    // Kanten bleiben nur im groben Netz weich: fein getrennt nach Richtung der Punktnormale
                    int Ri(int i) { if (k == 1) return 0; var n = N[i]; return Mathf.Abs(n.y) > 0.6f ? 0 : Mathf.Abs(n.x) > Mathf.Abs(n.z) ? 1 : 2; }
                    int A = Punkt(a, art[d], Ri(a)), B = Punkt(b, art[d], Ri(b)), C = Punkt(e, art[d], Ri(e)); if (A == B || B == C || A == C) continue;
                    int lo = Mathf.Min(A, Mathf.Min(B, C)), hi = Mathf.Max(A, Mathf.Max(B, C)), mi = A + B + C - lo - hi; if (!schon.Add((lo, mi, hi))) continue;
                    var ziel = art[d] == 0 ? t0 : t1; ziel.Add(A); ziel.Add(B); ziel.Add(C);
                }
                var farben = new List<Color32>();
                for (int i = 0; i < p.Count; i++) { p[i] /= z[i]; nn[i] = nn[i].sqrMagnitude > 1e-6f ? nn[i].normalized : Vector3.up; Color f = c[i] / z[i]; farben.Add(f); }
                for (int w = 0; w < 4; w++) Rad(model.wheelCenters[w], model.wheelRadius, w % 2 == 0 ? -1 : 1, k == 0 ? 14 : 8, p, nn, farben, t1);
                var me = new Mesh { name = id + "_fern" + k }; if (p.Count > 65000) me.indexFormat = IndexFormat.UInt32;
                me.SetVertices(p); me.SetNormals(nn); me.SetColors(farben); me.subMeshCount = 2; me.SetTriangles(t0, 0); me.SetTriangles(t1, 1); me.RecalculateBounds(); me.Optimize(); me.UploadMeshData(true);
                AssetDatabase.CreateAsset(me, $"{meshDir}/{me.name}.asset"); netze[k] = me; info += $" {t0.Count / 3}+{t1.Count / 3}";
            }
            model.fern = netze;
            Debug.Log($"[Auto] {id}: Fernnetze{info} Dreiecke aus {art.Count}");
        }

        /// <summary>Punktfarbe: Wurzel der linearen Farbe, Alpha = Glanz.</summary>
        static Color Farbe(Material m, Vector2 uv)
        {
            Color f = m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.gray; float a = f.a; f = f.linear;
            if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") is Texture t && t)
            {
                if (!bilder.TryGetValue(t, out var b) || !b)
                {
                    var rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(t, rt); var alt = RenderTexture.active; RenderTexture.active = rt;
                    b = new Texture2D(256, 256, TextureFormat.RGBA32, false); b.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); b.Apply(); RenderTexture.active = alt; RenderTexture.ReleaseTemporary(rt); bilder[t] = b;
                }
                var s = m.GetTextureScale("baseColorTexture"); var o = m.GetTextureOffset("baseColorTexture"); var x = b.GetPixelBilinear(uv.x * s.x + o.x, uv.y * s.y + o.y); f *= x.linear; a *= x.a;
            }
            float metall = m.HasProperty("metallicFactor") ? m.GetFloat("metallicFactor") : 0, rau = m.HasProperty("roughnessFactor") ? m.GetFloat("roughnessFactor") : 0.5f; string n = m.name.ToUpperInvariant();
            if (a < 0.6f || n.Contains("GLASS") && !n.Contains("LIGHT") || n.Contains("SCHEIBE") || n.Contains("GLAS") && !n.Contains("LICHT") && !n.Contains("LIGHT")) { f = new Color(0.012f, 0.014f, 0.017f); rau = 0.12f; }
            f *= 1 - 0.35f * metall;
            return new Color(Mathf.Sqrt(Mathf.Clamp01(f.r)), Mathf.Sqrt(Mathf.Clamp01(f.g)), Mathf.Sqrt(Mathf.Clamp01(f.b)), 1 - rau);
        }

        /// <summary>Luft von aussen her fluten: ein Dreieck bleibt nur, wenn die Aussenluft an es herankommt.</summary>
        static bool[] Sichtbar(List<Vector3> P, List<int> T, out Bounds b)
        {
            const float R = 0.06f; b = new Bounds(P[0], Vector3.zero); foreach (var p in P) b.Encapsulate(p); var min = b.min - Vector3.one * R * 2.5f;
            int nx = Mathf.CeilToInt(b.size.x / R) + 5, ny = Mathf.CeilToInt(b.size.y / R) + 5, nz = Mathf.CeilToInt(b.size.z / R) + 5; var voll = new byte[nx * ny * nz];
            int I(int x, int y, int z) => (z * ny + y) * nx + x;
            Vector3Int Zelle(Vector3 p) { var q = (p - min) / R; return new Vector3Int((int)q.x, (int)q.y, (int)q.z); }
            for (int d = 0; d < T.Count; d += 3)
            {
                Vector3 a = P[T[d]], u = P[T[d + 1]] - a, v = P[T[d + 2]] - a; int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(u.magnitude, Mathf.Max(v.magnitude, (u - v).magnitude)) / (R * 0.45f)), 1, 200);
                for (int i = 0; i <= n; i++) for (int j = 0; j <= n - i; j++) { var c = Zelle(a + u * (i / (float)n) + v * (j / (float)n)); voll[I(c.x, c.y, c.z)] = 1; }
            }
            var q2 = new Queue<Vector3Int>(); q2.Enqueue(Vector3Int.zero); voll[0] = 2; var ri = new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, Vector3Int.forward, Vector3Int.back };
            while (q2.Count > 0)
            {
                var c = q2.Dequeue();
                foreach (var r in ri) { var e = c + r; if (e.x < 0 || e.y < 0 || e.z < 0 || e.x >= nx || e.y >= ny || e.z >= nz || voll[I(e.x, e.y, e.z)] != 0) continue; voll[I(e.x, e.y, e.z)] = 2; q2.Enqueue(e); }
            }
            var aus = new bool[T.Count / 3];
            for (int d = 0; d < aus.Length; d++)
            {
                Vector3 a = P[T[d * 3]], u = P[T[d * 3 + 1]] - a, v = P[T[d * 3 + 2]] - a, fn = Vector3.Cross(u, v).normalized; int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(u.magnitude, v.magnitude) / 0.15f), 1, 20);
                for (int i = 0; i <= n && !aus[d]; i++) for (int j = 0; j <= n - i && !aus[d]; j++)
                    {
                        var p = a + u * ((i + 0.33f) / (n + 1)) + v * ((j + 0.33f) / (n + 1));
                        for (float w = 0.06f; w < 0.13f; w += 0.06f) { var c = Zelle(p + fn * w); if (c.x >= 0 && c.y >= 0 && c.z >= 0 && c.x < nx && c.y < ny && c.z < nz && voll[I(c.x, c.y, c.z)] == 2) { aus[d] = true; break; } }
                    }
            }
            return aus;
        }

        static void Rad(Vector3 m, float r, int seite, int ecken, List<Vector3> p, List<Vector3> n, List<Color32> f, List<int> t)
        {
            float breit = 0.13f; var gummi = new Color32(26, 26, 27, 40); var felge = new Color32(122, 122, 126, 150); var s = new Vector3(seite, 0, 0);
            int b = p.Count;
            for (int i = 0; i <= ecken; i++)
            {
                float w = i * Mathf.PI * 2 / ecken; var d = new Vector3(0, Mathf.Cos(w), Mathf.Sin(w));
                p.Add(m + d * r + s * breit); p.Add(m + d * r - s * breit); n.Add(d); n.Add(d); f.Add(gummi); f.Add(gummi);                      // Laufflaeche
                p.Add(m + d * r + s * breit); p.Add(m + d * r * 0.66f + s * breit); n.Add(s); n.Add(s); f.Add(gummi); f.Add(gummi);                // Flanke
                p.Add(m + d * r * 0.66f + s * (breit - 0.02f)); p.Add(m + s * (breit - 0.06f)); n.Add(s); n.Add(s); f.Add(felge); f.Add(new Color32(60, 60, 62, 120));
            }
            for (int i = 0; i < ecken; i++) for (int k = 0; k < 3; k++)
                {
                    int a = b + i * 6 + k * 2, c = a + 6; var q = new[] { a, a + 1, c, c, a + 1, c + 1 };
                    var fn = Vector3.Cross(p[a + 1] - p[a], p[c] - p[a]); bool um = Vector3.Dot(fn, n[a]) < 0;
                    for (int e = 0; e < 6; e += 3) { t.Add(q[e]); t.Add(um ? q[e + 2] : q[e + 1]); t.Add(um ? q[e + 1] : q[e + 2]); }
                }
        }
    }
}
