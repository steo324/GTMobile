using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace GT.EditorTools
{
    /// <summary>
    /// Landschaft fuer das Spiel: erzeugt alle Boden-/Strassentexturen selbst (PBR: _a = Farbe + Rauheit, _n = Normale xy + AO + Hoehe),
    /// das Wolkenrauschen, und sammelt Baeume und Steine aus Assets/GT/Natur. Ergebnis: Resources/Natur (nicht versioniert).
    /// </summary>
    public static class NaturBuild
    {
        const string Src = "Assets/GT/Natur", Dst = "Assets/GT/Resources/Natur";
        const int Stand = 4;             // erhoehen, wenn sich die Texturen aendern

        [MenuItem("GT/Landschaft aufbereiten")]
        public static void Run()
        {
            Directory.CreateDirectory(Dst);
            string mark = Path.Combine(Dst, "stand.txt");
            if (!File.Exists(mark) || File.ReadAllText(mark) != Stand.ToString() || !File.Exists(Dst + "/Rauschen.asset"))
            {
                float t0 = (float)EditorApplication.timeSinceStartup;
                Asphalt(); Wiese(); Waldboden(); Kies(); Fels(); Beton(); Wolkenkarte(); Rauschen();
                AssetDatabase.Refresh();
                foreach (var f in Directory.GetFiles(Dst, "*.png")) Import(f.Replace('\\', '/'), Path.GetFileNameWithoutExtension(f), false);
                File.WriteAllText(mark, Stand.ToString());
                AssetDatabase.Refresh();
                Debug.Log($"[Natur] Texturen erzeugt in {EditorApplication.timeSinceStartup - t0:0} s");
            }
            foreach (var f in Directory.GetFiles(Src, "*.png")) Import(f.Replace('\\', '/'), Path.GetFileNameWithoutExtension(f), true);
            Netze();
            string pb = Dst + "/PflanzenBilder.asset"; AssetDatabase.DeleteAsset(pb);
            var b = ScriptableObject.CreateInstance<PflanzenBilder>(); var bl = new List<Texture2D>();
            foreach (var n in new[] { "Atlas_a", "Ast1_a", "Ast2_a", "Stamm1_a", "Stamm2_a", "Stein_a", "Stein_n" }) bl.Add(AssetDatabase.LoadAssetAtPath<Texture2D>($"{Src}/{n}.png"));
            b.bilder = bl.ToArray(); AssetDatabase.CreateAsset(b, pb); AssetDatabase.SaveAssets();
        }

        static void Import(string path, string name, bool pflanze)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp) { Debug.LogError("[Natur] fehlt: " + path); return; }
            bool farbe = name.EndsWith("_a"), dirty = false;
            void Set<T>(T have, T want, Action<T> set) { if (!Equals(have, want)) { set(want); dirty = true; } }
            bool blatt = pflanze && farbe && !name.StartsWith("Stein") && !name.StartsWith("Stamm");
            Set(imp.isReadable, name == "Wolkenkarte", v => imp.isReadable = v);
            Set(imp.sRGBTexture, farbe, v => imp.sRGBTexture = v);
            Set(imp.textureType, TextureImporterType.Default, v => imp.textureType = v);
            Set(imp.wrapMode, blatt && name.StartsWith("Atlas") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, v => imp.wrapMode = v);
            Set(imp.anisoLevel, pflanze ? 2 : 8, v => imp.anisoLevel = v);
            Set(imp.filterMode, FilterMode.Trilinear, v => imp.filterMode = v);
            Set(imp.npotScale, TextureImporterNPOTScale.None, v => imp.npotScale = v);
            Set(imp.mipmapEnabled, true, v => imp.mipmapEnabled = v);
            Set(imp.maxTextureSize, name.StartsWith("Atlas_n") ? 1024 : 2048, v => imp.maxTextureSize = v);
            Set(imp.mipMapsPreserveCoverage, blatt, v => imp.mipMapsPreserveCoverage = v);
            if (blatt) { Set(imp.alphaTestReferenceValue, 0.4f, v => imp.alphaTestReferenceValue = v); Set(imp.alphaIsTransparency, true, v => imp.alphaIsTransparency = v); }
            Set(imp.textureCompression, TextureImporterCompression.CompressedHQ, v => imp.textureCompression = v);
            var a = imp.GetPlatformTextureSettings("Android");
            var fmt = name == "Wolkenkarte" ? TextureImporterFormat.R8 : pflanze ? TextureImporterFormat.ASTC_6x6 : name.EndsWith("_n") ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
            if (!a.overridden || a.format != fmt || a.maxTextureSize != imp.maxTextureSize) { a.overridden = true; a.format = fmt; a.maxTextureSize = imp.maxTextureSize; imp.SetPlatformTextureSettings(a); dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        // ======================= Netze =======================
        static void Netze()
        {
            string p = Dst + "/NaturSet.asset";
            AssetDatabase.DeleteAsset(p);
            var set = ScriptableObject.CreateInstance<NaturSet>();
            AssetDatabase.CreateAsset(set, p);
            var list = new List<NaturSet.Teil>();
            foreach (var g in new[] { "Wald", "Steine" })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Src}/{g}.glb");
                if (!go) { Debug.LogError("[Natur] fehlt: " + g); continue; }
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    int cut = mf.name.LastIndexOf('_');
                    string art = mf.name.Substring(0, cut), tex = mf.name.Substring(cut + 1);
                    var m = Netz(mf.sharedMesh, mf.transform.localToWorldMatrix, art, tex);
                    AssetDatabase.AddObjectToAsset(m, set);
                    list.Add(new NaturSet.Teil { art = art, textur = tex, mesh = m });
                }
            }
            set.teile = list.ToArray();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Natur] {list.Count} Netze");
        }

        /// <summary>Laub bekommt nach aussen zeigende Normalen (weiches Licht) und in der Vertexfarbe r = Biegsamkeit, g = Hoehe 0..1.</summary>
        static Mesh Netz(Mesh s, Matrix4x4 l2w, string art, string tex)
        {
            var v = s.vertices; var n = s.normals; var uv = s.uv;
            float h = 0, r = 0;
            for (int i = 0; i < v.Length; i++) { v[i] = l2w.MultiplyPoint3x4(v[i]); n[i] = l2w.MultiplyVector(n[i]).normalized; h = Mathf.Max(h, v[i].y); r = Mathf.Max(r, new Vector2(v[i].x, v[i].z).magnitude); }
            var ub = new Bounds(uv[0], Vector3.zero); foreach (var q in uv) ub.Encapsulate(q);
            Debug.Log($"[Natur] {art}_{tex}: {s.triangles.Length / 3} Dreiecke, uv {ub.min.x:0.00}..{ub.max.x:0.00} / {ub.min.y:0.00}..{ub.max.y:0.00}, Hoehe {h:0.0}");
            var c = new Color[v.Length];
            bool laub = tex.StartsWith("Ast") || tex == "Atlas";
            for (int i = 0; i < v.Length; i++)
            {
                float rad = new Vector2(v[i].x, v[i].z).magnitude / Mathf.Max(0.01f, r), y = Mathf.Clamp01(v[i].y / Mathf.Max(0.01f, h));
                if (laub) n[i] = (new Vector3(v[i].x, 0, v[i].z) / Mathf.Max(0.01f, r) * 1.2f + Vector3.up * (0.25f + y * 0.9f)).normalized;
                c[i] = new Color(laub ? Mathf.Clamp01(rad * 0.8f + y * 0.3f) : 0, y, 0, 1);
            }
            var m = new Mesh { name = art + "_" + tex };
            m.vertices = v; m.normals = n; m.uv = uv; m.colors = c; m.triangles = s.triangles;
            if (tex == "Stein" || tex.StartsWith("Stamm")) m.RecalculateTangents();
            else { var t = new Vector4[v.Length]; for (int i = 0; i < t.Length; i++) { var x = Vector3.Cross(Vector3.up, n[i]); t[i] = x.sqrMagnitude < 1e-4f ? new Vector4(1, 0, 0, -1) : new Vector4(x.normalized.x, x.normalized.y, x.normalized.z, -1); } m.tangents = t; }
            m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }

        // ======================= Rauschen (kachelt mit ganzzahliger Periode) =======================
        static uint H(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16); } }
        static float R(int x, int y, int s) => (H(x, y, s) & 0xffffff) / 16777215f;
        static int W(int a, int p) { a %= p; return a < 0 ? a + p : a; }
        static float VN(float u, float v, int p, int s)
        {
            float x = u * p, y = v * p; int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi;
            fx = fx * fx * fx * (fx * (fx * 6 - 15) + 10); fy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            float a = R(W(xi, p), W(yi, p), s), b = R(W(xi + 1, p), W(yi, p), s), c = R(W(xi, p), W(yi + 1, p), s), d = R(W(xi + 1, p), W(yi + 1, p), s);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        static float Fbm(float u, float v, int p, int oct, int s) { float a = 0.5f, sum = 0, n = 0; for (int i = 0; i < oct; i++) { sum += a * VN(u, v, p, s + i); n += a; a *= 0.5f; p *= 2; } return sum / n; }
        /// <summary>Zellen: f1 = Abstand zum naechsten Punkt, f2 = zum zweitnaechsten (Zellgroessen), id = Zufallswert der Zelle.</summary>
        static void Zellen(float u, float v, int p, int s, out float f1, out float f2, out float id)
        {
            float x = u * p, y = v * p; int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); f1 = f2 = 9; id = 0;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                {
                    int cx = W(xi + i, p), cy = W(yi + j, p);
                    float dx = xi + i + 0.1f + 0.8f * R(cx, cy, s) - x, dy = yi + j + 0.1f + 0.8f * R(cx, cy, s + 77) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < f1) { f2 = f1; f1 = d; id = R(cx, cy, s + 191); } else if (d < f2) f2 = d;
                }
        }
        static float Sm(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }

        class Feld
        {
            public int n; public Color[] c; public float[] h, rau, ao;
            public Feld(int n) { this.n = n; c = new Color[n * n]; h = new float[n * n]; rau = new float[n * n]; ao = new float[n * n]; }
            public void Fuer(Action<int, float, float> f) => Parallel.For(0, n, y => { for (int x = 0; x < n; x++) f(y * n + x, (x + 0.5f) / n, (y + 0.5f) / n); });
        }

        /// <summary>Normale und Umgebungsverdeckung aus der Hoehe, zwei PNG schreiben. steil = Hoehenunterschied je Pixel.</summary>
        static void Speichern(Feld f, string name, float steil, float aoStark)
        {
            int n = f.n; var a = new Color32[n * n]; var nn = new Color32[n * n];
            float lo = 9, hi = -9; foreach (var x in f.h) { lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x); }
            var blur = Weich(f.h, n, Mathf.Max(2, n / 170));
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    float l = f.h[y * n + W(x - 1, n)], r = f.h[y * n + W(x + 1, n)], d = f.h[W(y - 1, n) * n + x], u = f.h[W(y + 1, n) * n + x];
                    var v = new Vector3((l - r) * steil, (d - u) * steil, 1).normalized;
                    float ao = Mathf.Clamp01(1 - Mathf.Max(0, blur[i] - f.h[i]) * aoStark) * (f.ao[i] > 0 ? f.ao[i] : 1);
                    var c = f.c[i];
                    a[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(f.rau[i]));
                    nn[i] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, ao, (f.h[i] - lo) / Mathf.Max(1e-5f, hi - lo));
                }
            });
            Png(a, n, name + "_a"); Png(nn, n, name + "_n");
        }
        static void Png(Color32[] px, int n, string name)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false); t.SetPixels32(px);
            File.WriteAllBytes($"{Dst}/{name}.png", t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }
        static float[] Weich(float[] s, int n, int r)
        {
            var a = new float[n * n]; var b = new float[n * n]; float k = 1f / (2 * r + 1);
            Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { float t = 0; for (int i = -r; i <= r; i++) t += s[y * n + W(x + i, n)]; a[y * n + x] = t * k; } });
            Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { float t = 0; for (int i = -r; i <= r; i++) t += a[W(y + i, n) * n + x]; b[y * n + x] = t * k; } });
            return b;
        }

        // ======================= Texturen =======================
        /// <summary>Rennasphalt, Kachel 4 m: Splitt in zwei Koernungen, Bitumen dazwischen, feine Risse.</summary>
        static void Asphalt()
        {
            var f = new Feld(2048);
            f.Fuer((i, u, v) =>
            {
                Zellen(u, v, 380, 1, out float a1, out float a2, out float ida); Zellen(u, v, 190, 2, out float b1, out float b2, out float idb);
                float gross = Sm(0.02f, 0.3f, b2 - b1) * (idb > 0.45f ? 1 : 0.25f), klein = Sm(0.02f, 0.35f, a2 - a1);
                float fleck = Fbm(u, v, 5, 4, 10), fein = Fbm(u, v, 64, 3, 20);
                float korn = Mathf.Max(gross * (0.75f + 0.25f * idb), klein * (0.45f + 0.3f * ida));
                Zellen(u + 0.02f * fein, v + 0.02f * Fbm(u, v, 48, 3, 24), 5, 5, out float r1, out float r2, out _);
                float riss = (1 - Sm(0, 0.012f, r2 - r1)) * Sm(0.52f, 0.62f, Fbm(u, v, 4, 3, 30));
                f.h[i] = korn * 0.8f + fein * 0.2f - riss * 0.9f;
                float ton = gross > klein * 0.7f ? idb : ida;
                var stein = Color.Lerp(new Color(0.30f, 0.30f, 0.31f), new Color(0.50f, 0.49f, 0.47f), ton * ton);
                if (ton > 0.93f) stein = new Color(0.60f, 0.57f, 0.52f);
                var c = Color.Lerp(new Color(0.17f, 0.17f, 0.18f), stein, korn * 0.62f) * (0.86f + 0.28f * fleck);
                f.c[i] = Color.Lerp(c, new Color(0.07f, 0.07f, 0.07f), riss * 0.8f);
                f.rau[i] = Mathf.Lerp(0.93f, 0.68f, korn) - 0.08f * (fleck - 0.5f);
            });
            Speichern(f, "Asphalt", 3.2f, 0.9f);
        }

        /// <summary>Striche (Halme, Nadeln) in ein Feld zeichnen, spaetere liegen oben.</summary>
        static void Striche(Feld f, int zahl, int seed, float lmin, float lmax, float breit, Func<float, Color> farbe, float hoch, float rau)
        {
            int n = f.n; var rnd = new System.Random(seed);
            for (int k = 0; k < zahl; k++)
            {
                float x = (float)rnd.NextDouble() * n, y = (float)rnd.NextDouble() * n, w = (float)rnd.NextDouble() * 6.2832f, len = Mathf.Lerp(lmin, lmax, (float)rnd.NextDouble()), z = (float)rnd.NextDouble();
                float bieg = ((float)rnd.NextDouble() - 0.5f) * 1.4f / len; var c = farbe((float)rnd.NextDouble());
                float basis = hoch * k / zahl;
                for (float s = 0; s < len; s += 0.7f)
                {
                    x += Mathf.Cos(w) * 0.7f; y += Mathf.Sin(w) * 0.7f; w += bieg;
                    float q = s / len, bb = breit * (1 - q * 0.8f);
                    for (float o = -bb; o <= bb; o += 0.7f)
                    {
                        int i = W(Mathf.RoundToInt(y + Mathf.Cos(w) * o), n) * n + W(Mathf.RoundToInt(x - Mathf.Sin(w) * o), n);
                        float h = basis + hoch * 0.5f * (z * 0.5f + q) - Mathf.Abs(o) * 0.05f * hoch;
                        if (h < f.h[i]) continue;
                        f.h[i] = h; f.c[i] = c * (0.72f + 0.42f * q); f.rau[i] = rau;
                    }
                }
            }
        }

        static void Wiese()
        {
            var f = new Feld(1024);
            f.Fuer((i, u, v) => { float n = Fbm(u, v, 16, 4, 40); f.h[i] = n * 0.15f; f.c[i] = Color.Lerp(new Color(0.13f, 0.12f, 0.07f), new Color(0.20f, 0.21f, 0.10f), n); f.rau[i] = 0.95f; });
            Striche(f, 52000, 5, 14, 34, 1.3f, r => r > 0.94f ? new Color(0.62f, 0.56f, 0.32f) : Color.Lerp(new Color(0.20f, 0.33f, 0.10f), new Color(0.42f, 0.53f, 0.19f), r), 1f, 0.78f);
            Speichern(f, "Wiese", 2.2f, 1.6f);
        }

        static void Waldboden()
        {
            var f = new Feld(1024);
            f.Fuer((i, u, v) => { float n = Fbm(u, v, 12, 5, 50); f.h[i] = n * 0.4f; f.c[i] = Color.Lerp(new Color(0.16f, 0.12f, 0.08f), new Color(0.30f, 0.23f, 0.15f), n); f.rau[i] = 0.95f; });
            Striche(f, 26000, 6, 14, 30, 0.7f, r => Color.Lerp(new Color(0.26f, 0.17f, 0.09f), new Color(0.50f, 0.36f, 0.20f), r), 0.7f, 0.88f);
            Striche(f, 260, 7, 60, 190, 2.4f, r => Color.Lerp(new Color(0.24f, 0.19f, 0.14f), new Color(0.40f, 0.34f, 0.27f), r), 1f, 0.85f);
            Striche(f, 5000, 8, 8, 18, 2.2f, r => r > 0.6f ? Color.Lerp(new Color(0.22f, 0.32f, 0.10f), new Color(0.33f, 0.42f, 0.16f), r) : new Color(0.46f, 0.32f, 0.14f), 1.05f, 0.8f);
            Speichern(f, "Waldboden", 2.2f, 1.6f);
        }

        static void Kies()
        {
            var f = new Feld(1024);
            f.Fuer((i, u, v) =>
            {
                Zellen(u, v, 34, 3, out float a1, out float a2, out float ida); Zellen(u, v, 78, 4, out float b1, out float b2, out float idb);
                bool oben = ida > 0.35f && a2 - a1 > 0.12f;
                float r = oben ? Sm(0.12f, 0.6f, a2 - a1) : Sm(0.02f, 0.5f, b2 - b1), id = oben ? ida : idb;
                f.h[i] = oben ? 0.45f + 0.55f * Mathf.Sqrt(r) : 0.5f * Mathf.Sqrt(r);
                var c = Color.Lerp(new Color(0.52f, 0.47f, 0.40f), new Color(0.80f, 0.76f, 0.68f), Mathf.Repeat(id * 7.3f, 1));
                if (Mathf.Repeat(id * 13.7f, 1) > 0.8f) c = new Color(0.47f, 0.46f, 0.46f);
                f.c[i] = c * (0.45f + 0.55f * Mathf.Sqrt(r)) * (0.9f + 0.2f * Fbm(u, v, 90, 2, 60)); f.rau[i] = 0.86f;
            });
            Speichern(f, "Kies", 5f, 1.1f);
        }

        static void Fels()
        {
            var f = new Feld(1024);
            f.Fuer((i, u, v) =>
            {
                float w = Fbm(u, v, 4, 5, 70), g = 1 - Mathf.Abs(2 * Fbm(u, v, 7, 5, 80) - 1), fein = Fbm(u, v, 40, 4, 90);
                float qx = Fbm(u, v, 9, 4, 95) - 0.5f;
                Zellen(u + (w - 0.5f) * 0.5f, v * 1f + qx * 0.35f, 5, 9, out float a1, out float a2, out float id);
                float kluft = Mathf.Lerp(1, Sm(0, 0.05f, a2 - a1), Sm(0.42f, 0.6f, w) * 0.8f);
                f.h[i] = g * 0.7f + kluft * 0.25f + id * 0.12f + fein * 0.25f;
                f.c[i] = Color.Lerp(new Color(0.30f, 0.27f, 0.23f), new Color(0.55f, 0.51f, 0.45f), g * 0.5f + fein * 0.5f) * (0.62f + 0.38f * kluft); f.rau[i] = 0.9f - 0.15f * g;
            });
            Speichern(f, "Fels", 9f, 1.2f);
        }

        static void Beton()
        {
            var f = new Feld(1024);
            f.Fuer((i, u, v) =>
            {
                float n = Fbm(u, v, 6, 6, 100), fein = Fbm(u, v, 128, 2, 110); Zellen(u, v, 60, 11, out float a1, out _, out float id);
                float pore = id > 0.72f ? 1 - Sm(0.06f, 0.2f, a1) : 0;
                f.h[i] = n * 0.3f + fein * 0.15f - pore * 0.5f;
                f.c[i] = Color.Lerp(new Color(0.50f, 0.49f, 0.46f), new Color(0.70f, 0.69f, 0.66f), n * 0.8f + fein * 0.2f) * (1 - 0.35f * pore); f.rau[i] = 0.82f + 0.1f * fein;
            });
            Speichern(f, "Beton", 3f, 0.8f);
        }

        /// <summary>Wetterkarte (Bedeckung, 6 km Kachel): Wolken und ihre Schatten am Boden lesen dieselbe Karte.</summary>
        static void Wolkenkarte()
        {
            const int n = 256; var px = new Color32[n * n];
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n; Zellen(u, v, 6, 21, out float a, out _, out _); Zellen(u, v, 13, 22, out float b, out _, out _);
                    float w = (1 - a) * 0.6f + (1 - b) * 0.25f + Fbm(u, v, 5, 5, 120) * 0.35f;
                    byte q = (byte)(Mathf.Clamp01((w - 0.25f) / 0.75f) * 255); px[y * n + x] = new Color32(q, q, q, 255);
                }
            });
            Png(px, n, "Wolkenkarte");
        }

        /// <summary>3D-Rauschen 64³ fuer die Wolken: r = Perlin-Worley (Form), g = feines Worley (Raender).</summary>
        static void Rauschen()
        {
            const int n = 64; var d = new Color32[n * n * n];
            float R3(int x, int y, int z, int s) => R(x + z * 131, y + z * 57, s);
            float Wor(float x, float y, float z, int p, int s)
            {
                x *= p; y *= p; z *= p; int xi = (int)x, yi = (int)y, zi = (int)z; float m = 9;
                for (int k = -1; k <= 1; k++) for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                        {
                            int cx = W(xi + i, p), cy = W(yi + j, p), cz = W(zi + k, p);
                            float dx = xi + i + R3(cx, cy, cz, s) - x, dy = yi + j + R3(cx, cy, cz, s + 1) - y, dz = zi + k + R3(cx, cy, cz, s + 2) - z;
                            m = Mathf.Min(m, dx * dx + dy * dy + dz * dz);
                        }
                return 1 - Mathf.Clamp01(Mathf.Sqrt(m));
            }
            float V3(float x, float y, float z, int p, int s)
            {
                x *= p; y *= p; z *= p; int xi = (int)x, yi = (int)y, zi = (int)z; float fx = x - xi, fy = y - yi, fz = z - zi; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
                float L(int k) => Mathf.Lerp(Mathf.Lerp(R3(W(xi, p), W(yi, p), W(zi + k, p), s), R3(W(xi + 1, p), W(yi, p), W(zi + k, p), s), fx), Mathf.Lerp(R3(W(xi, p), W(yi + 1, p), W(zi + k, p), s), R3(W(xi + 1, p), W(yi + 1, p), W(zi + k, p), s), fx), fy);
                return Mathf.Lerp(L(0), L(1), fz);
            }
            Parallel.For(0, n, z =>
            {
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        float a = (x + 0.5f) / n, b = (y + 0.5f) / n, c = (z + 0.5f) / n;
                        float per = V3(a, b, c, 4, 200) * 0.5f + V3(a, b, c, 8, 210) * 0.3f + V3(a, b, c, 16, 220) * 0.2f;
                        float w = Wor(a, b, c, 4, 230) * 0.6f + Wor(a, b, c, 8, 240) * 0.27f + Wor(a, b, c, 14, 250) * 0.13f;
                        float form = Mathf.Clamp01((per - (w - 1) * 0.55f - 0.35f) / 0.85f * 0.55f + w * 0.55f);
                        float rand = Wor(a, b, c, 6, 260) * 0.6f + Wor(a, b, c, 12, 270) * 0.4f;
                        d[(z * n + y) * n + x] = new Color32((byte)(form * 255), (byte)(Mathf.Clamp01(rand) * 255), 0, 255);
                    }
            });
            var t = new Texture3D(n, n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            t.SetPixels32(d); t.Apply(false, true);
            AssetDatabase.DeleteAsset(Dst + "/Rauschen.asset"); AssetDatabase.CreateAsset(t, Dst + "/Rauschen.asset");
        }
    }
}
