using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GT
{
    /// <summary>
    /// Baut aus einer abgetasteten Strecke die 3D-Welt: Fahrbahn mit Randlinien, Curbs an Kurveninnen-/aussenseiten,
    /// Asphaltstreifen, Wiese bzw. Kiesbett als Auslauf, Mauern/Reifenstapel, Gelaende, Start/Ziel mit Ampel,
    /// Boxengebaeude, Tribuene, Bremsmarken und Wald.
    /// </summary>
    public static partial class TrackBuilder
    {
        const float Apron = 1.5f;      // Asphalt neben der weissen Linie
        const float KerbW = 1.4f;
        public static int StartPlaetze = 20;                                   // so viele Startplaetze werden aufgemalt
        public static int StartRaster => StartPlaetze > 26 ? 3 : 4;            // Abstand der Reihen in Streckenpunkten (2 m)

        public static Track Build(TrackDef def)
        {
            Park = def.stadt ? Stadtplan.Rand : Stuntpark;
            var t = Track.Sample(def);
            t.root = new GameObject("Strecke " + def.name);
            t.ComputeRacingLine();
            Classify(t);
            BuildRoad(t);
            BuildEdges(t);
            if (!def.frei) BuildWalls(t);
            BuildZaun(t);
            var terrain = BuildTerrain(t);
            if (def.frei) BuildFrei(t);
            else
            {
                BuildStartFinish(t);
                BuildPitsAndStands(t);
                BuildBoards(t);
                BuildMasten(t);
            }
            Landschaft.Build(t, terrain);
            Surfaces.ClearCache();
            return t;
        }

        // ---------------- Streckenrand festlegen ----------------
        static void Classify(Track t)
        {
            int n = t.N;
            t.kerb = new[] { new bool[n], new bool[n] };
            t.gravel = new[] { new bool[n], new bool[n] };
            t.wall = new[] { new float[n], new float[n] };
            float hw = t.halfWidth;
            if (t.def.frei) { for (int i = 0; i < n; i++) t.wall[0][i] = t.wall[1][i] = hw + Apron + 6f; return; }     // Landstrasse: Bankett statt Mauer
            for (int i = 0; i < n; i++)
            {
                float k = t.curvature[i]; if (t.def.oval != 0) break;
                int inside = k > 0 ? 1 : 0, outside = 1 - inside;
                // Curb innen am Scheitel
                if (Mathf.Abs(k) > 1f / 170f)
                    for (int d = -5; d <= 5; d++) t.kerb[inside][t.Wrap(i + d)] = true;
                // Curb aussen am Kurvenausgang
                if (Mathf.Abs(k) > 1f / 150f)
                    for (int d = 4; d <= 16; d++) t.kerb[outside][t.Wrap(i + d)] = true;
                // Kiesbett aussen: vom Bremspunkt bis hinter den Ausgang
                if (Mathf.Abs(k) > 1f / 220f)
                    for (int d = -25; d <= 18; d++) t.gravel[outside][t.Wrap(i + d)] = true;
            }

            // Mauerabstand: gewuenscht 14 m (Wiese) bzw. 30 m (Kiesbett), begrenzt durch andere Streckenteile
            var grid = new Dictionary<long, List<int>>();
            const float cell = 30f;
            long Key(float x, float z) => ((long)Mathf.FloorToInt(x / cell) << 32) ^ (uint)Mathf.FloorToInt(z / cell);
            for (int i = 0; i < n; i++)
            {
                long key = Key(t.center[i].x, t.center[i].z);
                if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<int>();
                l.Add(i);
            }
            for (int side = 0; side < 2; side++)
            {
                float sgn = side == 0 ? -1 : 1;
                var raw = new float[n];
                for (int i = 0; i < n; i++)
                {
                    if (t.def.oval != 0 && side == (t.def.oval < 0 ? 1 : 0)) { raw[i] = hw + Apron + 1f; continue; }      // Oval: Mauer direkt an der Aussenbahn
                    float want = hw + Apron + (t.gravel[side][i] ? t.def.kies : t.def.wiese);
                    float free = want;
                    for (float d = hw + 3f; d <= want; d += 1.5f)
                    {
                        Vector3 p = t.center[i] + t.right[i] * sgn * d;
                        bool blocked = false;
                        int cx = Mathf.FloorToInt(p.x / cell), cz = Mathf.FloorToInt(p.z / cell);
                        for (int gx = -1; gx <= 1 && !blocked; gx++)
                            for (int gz = -1; gz <= 1 && !blocked; gz++)
                            {
                                if (!grid.TryGetValue(((long)(cx + gx) << 32) ^ (uint)(cz + gz), out var l)) continue;
                                foreach (int j in l)
                                {
                                    if (Mathf.Abs(t.Delta(i, j)) < 30) continue;
                                    Vector3 q = t.center[j] - p; q.y = 0;
                                    if (q.magnitude < d) { blocked = true; break; }
                                }
                            }
                        if (blocked) { free = d - 2f; break; }
                    }
                    raw[i] = Mathf.Max(hw + 3f, free);
                }
                // glaetten: erst Minimum, dann Mittel (keine Zacken)
                var mn = new float[n];
                for (int i = 0; i < n; i++) { float m = float.MaxValue; for (int k = -4; k <= 4; k++) m = Mathf.Min(m, raw[t.Wrap(i + k)]); mn[i] = m; }
                for (int i = 0; i < n; i++) { float s = 0; for (int k = -4; k <= 4; k++) s += mn[t.Wrap(i + k)]; t.wall[side][i] = s / 9f; }
            }
        }

        // ---------------- Fahrbahn ----------------
        static Vector3 P(Track t, int i, float lateral, float dy) => t.Punkt(i, lateral) + Vector3.up * dy;

        static float Crown(Track t, float lat) { float u = lat / t.halfWidth; return -0.05f * u * u; }

        static void BuildRoad(Track t)
        {
            int ws = t.Wandseite; float mauer = t.halfWidth + Apron + 1f;      // wie in Classify: auf dem Oval reicht die Fahrbahn aussen bis unter die Mauer
            var mat = Landschaft.Strasse(0, t.halfWidth, ws < 0 ? 0 : ws == 0 ? -mauer : mauer);
            int cols = ws < 0 ? 8 : 9;
            const int chunk = 150;
            float hw = t.halfWidth;
            // Bremszonen: wo das Zieltempo stark faellt, geglaettet
            var brems = new float[t.N];
            for (int i = 0; i < t.N; i++) { float a = t.lineSpeed[i], b = t.lineSpeed[t.Wrap(i + 5)]; brems[i] = Mathf.Clamp01((a * a - b * b) / (2 * 5 * t.spacing) / 11f); }
            for (int p = 0; p < 2; p++) { var s = new float[t.N]; for (int i = 0; i < t.N; i++) { float m = 0; for (int k = -5; k <= 5; k++) m += brems[t.Wrap(i + k)]; s[i] = m / 11f; } brems = s; }
            for (int start = 0; start < t.N; start += chunk)
            {
                int end = Mathf.Min(t.N, start + chunk);
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var uv2 = new List<Vector2>();
                for (int i = start; i <= end; i++)
                {
                    int w = t.Wrap(i);
                    for (int c = 0; c <= cols; c++)
                    {
                        float lat = ws < 0 ? -hw + 2f * hw * c / cols : ws == 1 ? (c == 9 ? mauer + 0.1f : -hw + hw * c / 4f) : c == 0 ? -mauer - 0.1f : -hw + hw * (c - 1) / 4f;
                        v.Add(P(t, i, lat, Crown(t, Mathf.Clamp(lat, -hw, hw))));
                        uv.Add(new Vector2(lat, i * t.spacing)); uv2.Add(t.def.stadt ? new Vector2(30, 0) : new Vector2(lat - t.lineOffset[w], brems[w]));      // Highway: keine Rennspur aus Gummi
                    }
                }
                Strip(tri, end - start, cols + 1);
                var go = MakeMesh(t, "Fahrbahn", v, uv, tri, mat, SurfaceType.Tarmac);
                if (go) go.GetComponent<MeshFilter>().sharedMesh.SetUVs(1, uv2);
            }
        }

        static void Strip(List<int> tri, int rows, int stride)
        {
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < stride - 1; c++)
                {
                    int a = r * stride + c, b = a + 1, d = a + stride, e = d + 1;
                    tri.Add(a); tri.Add(d); tri.Add(b);
                    tri.Add(b); tri.Add(d); tri.Add(e);
                }
        }

        static GameObject MakeMesh(Track t, string name, List<Vector3> v, List<Vector2> uv, List<int> tri, Material mat, SurfaceType? surface, bool shadows = false)
        {
            if (tri.Count == 0) return null;
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(t.root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (surface.HasValue)
            {
                go.AddComponent<MeshCollider>().sharedMesh = m;
                go.AddComponent<SurfaceTag>().type = surface.Value;
            }
            return go;
        }

        // ---------------- Curbs, Asphaltstreifen, Wiese/Kies ----------------
        static void BuildEdges(Track t)
        {
            float hw = t.halfWidth;
            var kerbMat = Landschaft.Strasse(2, hw);
            var apronMat = Landschaft.Strasse(1, hw);
            var grassMat = Landschaft.Boden(false, Ton(t));
            var gravMat = Landschaft.Boden(true, Color.white);
            float edgeY = Crown(t, hw);
            const int chunk = 150;
            for (int side = 0; side < 2; side++)
            {
                float sgn = side == 0 ? -1 : 1;
                for (int start = 0; start < t.N; start += chunk)
                {
                    int end = Mathf.Min(t.N, start + chunk);
                    // Asphaltstreifen unter den Curbs (Oval aussen: dort liegt schon die Fahrbahn)
                    if (side != t.Wandseite)
                    {
                        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                        for (int i = start; i <= end; i++)
                        {
                            v.Add(P(t, i, sgn * (hw - 0.05f), edgeY - 0.005f)); uv.Add(new Vector2(sgn * hw, i * t.spacing));
                            v.Add(P(t, i, sgn * (hw + Apron), edgeY - 0.03f)); uv.Add(new Vector2(sgn * (hw + Apron), i * t.spacing));
                        }
                        if (side == 0) FlipStrip(tri, end - start); else Strip(tri, end - start, 2);
                        MakeMesh(t, "Randstreifen", v, uv, tri, apronMat, SurfaceType.Concrete);
                    }
                    // Curbs: nur wo markiert, als eigene Abschnitte
                    {
                        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                        int i = start;
                        while (i < end)
                        {
                            if (!t.kerb[side][t.Wrap(i)]) { i++; continue; }
                            int s0 = i;
                            while (i < end && t.kerb[side][t.Wrap(i)]) i++;
                            int s1 = Mathf.Min(i + 1, t.N);
                            int baseV = v.Count;
                            float[] lat = { 0f, 0.25f, KerbW - 0.3f, KerbW };
                            float[] dy = { 0.0f, 0.045f, 0.050f, 0f };
                            for (int r = s0; r <= s1; r++)
                            {
                                // Enden flach auslaufen lassen
                                float ramp = Mathf.Clamp01(Mathf.Min(r - s0, s1 - r) / 1.5f);
                                for (int c = 0; c < 4; c++)
                                {
                                    v.Add(P(t, r, sgn * (hw - 0.05f + lat[c]), edgeY + dy[c] * ramp));
                                    uv.Add(new Vector2(lat[c], r * t.spacing));
                                }
                            }
                            var local = new List<int>();
                            if (side == 0) FlipStripN(local, s1 - s0, 4); else Strip(local, s1 - s0, 4);
                            foreach (var x in local) tri.Add(baseV + x);
                        }
                        MakeMesh(t, "Curb", v, uv, tri, kerbMat, SurfaceType.Kerb);
                    }
                    // Auslauf: Wiese bzw. Kies bis hinter die Mauer
                    {
                        var vg = new List<Vector3>(); var ug = new List<Vector2>(); var tg = new List<int>();
                        var vk = new List<Vector3>(); var uk = new List<Vector2>(); var tk = new List<int>();
                        for (int i = start; i < end; i++)
                        {
                            int a = t.Wrap(i), b = t.Wrap(i + 1);
                            bool gr = t.gravel[side][a];
                            var V = gr ? vk : vg; var U = gr ? uk : ug; var T = gr ? tk : tg;
                            const int cols = 4;
                            int bv = V.Count;
                            for (int r = 0; r < 2; r++)
                            {
                                int idx = r == 0 ? a : b;
                                float w0 = side == t.Wandseite ? t.wall[side][idx] + 0.05f : hw + Apron - 0.05f, w1 = t.wall[side][idx] + 1.5f;
                                for (int c = 0; c <= cols; c++)
                                {
                                    float f = c / (float)cols;
                                    float d = Mathf.Lerp(w0, w1, f);
                                    float y = edgeY - 0.04f - f * (t.def.frei ? 0.6f : 0.12f) - (gr ? 0.06f * Mathf.Sin(f * Mathf.PI) : 0f);
                                    Vector3 p = P(t, idx, sgn * d, y);
                                    V.Add(p);
                                    U.Add(new Vector2(p.x / 6f, p.z / 6f));
                                }
                            }
                            var local = new List<int>();
                            if (side == 0) FlipStripN(local, 1, cols + 1); else Strip(local, 1, cols + 1);
                            foreach (var x in local) T.Add(bv + x);
                        }
                        MakeMesh(t, "Wiese", vg, ug, tg, grassMat, SurfaceType.Grass);
                        MakeMesh(t, "Kiesbett", vk, uk, tk, gravMat, SurfaceType.Gravel);
                    }
                }
            }
        }

        static void FlipStrip(List<int> tri, int rows) => FlipStripN(tri, rows, 2);

        static void FlipStripN(List<int> tri, int rows, int stride)
        {
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < stride - 1; c++)
                {
                    int a = r * stride + c, b = a + 1, d = a + stride, e = d + 1;
                    tri.Add(a); tri.Add(b); tri.Add(d);
                    tri.Add(b); tri.Add(e); tri.Add(d);
                }
        }

        /// <summary>Wiesenfarbe der Strecke relativ zum Waldring.</summary>
        static Color Ton(Track t) { var g = t.def.grass; return new Color(g.r / 0.30f, g.g / 0.45f, g.b / 0.18f); }

        // ---------------- Mauern / Reifenstapel ----------------
        static void BuildWalls(Track t)
        {
            var wallMat = Landschaft.Strasse(3, t.halfWidth);
            var tireMat = Mats.Bau(Tex.TireWall(), 0.25f);
            float edgeY = Crown(t, t.halfWidth);
            for (int side = 0; side < 2; side++)
            {
                float sgn = side == 0 ? -1 : 1;
                int teil = t.N > 4000 ? 400 : t.N;     // lange Strecke: Mauer in Stuecken, damit nur die nahen gezeichnet werden
                for (int von = 0; von < t.N; von += teil)
                for (int type = 0; type < 2; type++)   // 0 Beton, 1 Reifen (am Kiesbett)
                {
                    var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                    float h = type == 0 ? 1.1f : 1.0f, th = type == 0 ? 0.35f : 0.9f;
                    for (int i = von; i < Mathf.Min(t.N, von + teil); i++)
                    {
                        int a = i, b = t.Wrap(i + 1);
                        if (t.gravel[side][a] != (type == 1)) continue;
                        float da = t.wall[side][a], db = t.wall[side][b];
                        Vector3 fa = P(t, a, sgn * da, edgeY - 0.25f), fb = P(t, b, sgn * db, edgeY - 0.25f);
                        Vector3 oa = t.right[a] * sgn * th, ob = t.right[b] * sgn * th;
                        float ua = i * t.spacing / (type == 0 ? 1f : 4f), ub = ua + t.spacing / (type == 0 ? 1f : 4f);
                        // Vorderseite (zur Strecke), Oberseite, Rueckseite
                        Quad(v, uv, tri, fa, fb, fb + Vector3.up * (h + 0.25f), fa + Vector3.up * (h + 0.25f), ua, ub, side == 1);
                        Quad(v, uv, tri, fa + Vector3.up * (h + 0.25f), fb + Vector3.up * (h + 0.25f), fb + ob + Vector3.up * (h + 0.25f), fa + oa + Vector3.up * (h + 0.25f), ua, ub, side == 1);
                        Quad(v, uv, tri, fa + oa, fb + ob, fb + ob + Vector3.up * (h + 0.25f), fa + oa + Vector3.up * (h + 0.25f), ua, ub, side == 0);
                    }
                    var go = MakeMesh(t, type == 0 ? "Mauer" : "Reifenstapel", v, uv, tri, type == 0 ? wallMat : tireMat, SurfaceType.Concrete, true);
                    if (go)
                    {
                        var pm = new PhysicsMaterial("Mauer") { dynamicFriction = 0.3f, staticFriction = 0.3f, bounciness = type == 1 ? 0.25f : 0.05f,
                            frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Maximum };
                        if (side == t.Wandseite) { pm.dynamicFriction = pm.staticFriction = 0.06f; pm.bounciness = 0; }      // an der Ovalmauer entlangrutschen statt haengen bleiben
                        go.GetComponent<MeshCollider>().sharedMaterial = pm;
                    }
                }
            }
        }

        static void Quad(List<Vector3> v, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float ua, float ub, bool flip)
        {
            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(ua, 0)); uv.Add(new Vector2(ub, 0)); uv.Add(new Vector2(ub, 1)); uv.Add(new Vector2(ua, 1));
            if (!flip) { tri.Add(s); tri.Add(s + 2); tri.Add(s + 1); tri.Add(s); tri.Add(s + 3); tri.Add(s + 2); }
            else { tri.Add(s); tri.Add(s + 1); tri.Add(s + 2); tri.Add(s); tri.Add(s + 2); tri.Add(s + 3); }
        }

        // ---------------- Gelaende ----------------
        static Terrain BuildTerrain(Track t)
        {
            Vector3 mn = t.center[0], mx = t.center[0];
            float meanY = 0;
            foreach (var c in t.center) { mn = Vector3.Min(mn, c); mx = Vector3.Max(mx, c); meanY += c.y; }
            meanY /= t.N;
            float size = Mathf.Max(mx.x - mn.x, mx.z - mn.z) + 1400f;
            Vector3 mid = (mn + mx) * 0.5f;
            float half = size * 0.5f;
            bool berge = t.def.berge; float baseY = -80f, height = 260f;
            if (berge) { baseY = mn.y - 70f; height = mx.y - mn.y + 160f; }
            float tief = t.def.oval != 0 ? 1.4f : 0.45f;       // unter der Fahrbahn; in Steilkurven mehr, damit das grobe Gelaende nicht durchsticht
            var td = new TerrainData { heightmapResolution = Application.isMobilePlatform && size < 4000 && t.def.oval == 0 && !t.def.frei ? 513 : 1025 };
            td.size = new Vector3(size, height, size);
            int res = td.heightmapResolution;
            float cell = size / (res - 1);
            var minD = new float[res * res];
            var roadH = new float[res * res];
            var wallD = new float[res * res];
            for (int i = 0; i < minD.Length; i++) minD[i] = 1e9f;
            const float influence = 110f;
            int rad = Mathf.CeilToInt(influence / cell);
            for (int i = 0; i < t.N; i++)
            {
                Vector3 c = t.center[i];
                int cx = Mathf.RoundToInt((c.x - (mid.x - half)) / cell), cz = Mathf.RoundToInt((c.z - (mid.z - half)) / cell);
                for (int dz = -rad; dz <= rad; dz++)
                {
                    int z = cz + dz; if (z < 0 || z >= res) continue;
                    for (int dx = -rad; dx <= rad; dx++)
                    {
                        int x = cx + dx; if (x < 0 || x >= res) continue;
                        float wx = mid.x - half + x * cell, wz = mid.z - half + z * cell;
                        float ddx = wx - c.x, ddz = wz - c.z;
                        float d = Mathf.Sqrt(ddx * ddx + ddz * ddz);
                        int idx = z * res + x;
                        if (d < minD[idx])
                        {
                            float lat = ddx * t.right[i].x + ddz * t.right[i].z;
                            minD[idx] = d; roadH[idx] = c.y + t.Quer(i, lat);
                            wallD[idx] = t.wall[lat < 0 ? 0 : 1][i];
                        }
                    }
                }
            }
            // echte Hoehen: die Landschaft folgt grob der Strecke (nach Abstand gewichtetes Mittel der Fahrbahnhoehen auf einem groben Gitter)
            const int gn = 80; var grob = new float[gn + 1, gn + 1];
            if (berge)
                for (int z = 0; z <= gn; z++) for (int x = 0; x <= gn; x++)
                    {
                        float wx = mid.x - half + size * x / gn, wz = mid.z - half + size * z / gn, sw = 0, sh = 0;
                        for (int i = 0; i < t.N; i += 10) { var c = t.center[i]; float q = (c.x - wx) * (c.x - wx) + (c.z - wz) * (c.z - wz) + 3600f, w = 1 / (q * Mathf.Sqrt(q)); sw += w; sh += w * c.y; }
                        grob[z, x] = sh / sw;
                    }
            float Grob(float wx, float wz)
            {
                float u = Mathf.Clamp((wx - mid.x + half) / size * gn, 0, gn - 0.001f), v = Mathf.Clamp((wz - mid.z + half) / size * gn, 0, gn - 0.001f); int a = (int)u, b = (int)v;
                return Mathf.Lerp(Mathf.Lerp(grob[b, a], grob[b, a + 1], u - a), Mathf.Lerp(grob[b + 1, a], grob[b + 1, a + 1], u - a), v - b);
            }
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = mid.x - half + x * cell, wz = mid.z - half + z * cell;
                    float g = meanY - 6f + Mathf.PerlinNoise(wx * 0.0021f + 3.1f, wz * 0.0021f + 1.7f) * 45f + Mathf.PerlinNoise(wx * 0.007f, wz * 0.007f) * 10f - 18f;
                    if (berge) g = Grob(wx, wz) - 24f + Mathf.PerlinNoise(wx * 0.0021f + 3.1f, wz * 0.0021f + 1.7f) * 45f + Mathf.PerlinNoise(wx * 0.007f, wz * 0.007f) * 10f;
                    int idx = z * res + x;
                    float d = minD[idx], h = g;
                    if (d < influence)
                    {
                        float w = wallD[idx] + 1.5f;
                        if (d < w) h = roadH[idx] - tief;
                        else
                        {
                            float f = Mathf.InverseLerp(w, influence, d); f = f * f * (3 - 2 * f);
                            h = Mathf.Lerp(roadH[idx] - 0.3f, g, f);
                        }
                    }
                    if (t.def.frei) h = ParkGelaende(wx, wz, h, t.def.stadt ? 170 : 75);
                    heights[z, x] = Mathf.Clamp01((h - baseY) / height);
                }
            td.SetHeights(0, 0, heights);
            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Gelaende";
            go.transform.SetParent(t.root.transform, false);
            go.transform.position = new Vector3(mid.x - half, baseY, mid.z - half);
            // fester Boden ueberall; der ausdrueckliche Verweis haelt die Klasse ausserdem im Android-Bau (siehe link.xml)
            var tc = go.GetComponent<TerrainCollider>(); if (!tc) tc = go.AddComponent<TerrainCollider>(); tc.terrainData = td; tc.enabled = true;
            var ter = go.GetComponent<Terrain>();
            ter.materialTemplate = Landschaft.Boden(false, Ton(t));     // Wiese, Waldboden und Fels waehlt der Shader selbst
            ter.heightmapPixelError = Grafik.Stufe < 2 ? 8 : 4;
            ter.basemapDistance = 20000;
            ter.drawInstanced = false;
            go.AddComponent<SurfaceTag>().type = SurfaceType.Grass;
            return ter;
        }

        // ---------------- Start/Ziel ----------------
        static void BuildStartFinish(Track t)
        {
            var white = Mats.BauFarbe(new Color(0.92f, 0.92f, 0.9f), 0.3f);
            var dark = Mats.BauFarbe(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.3f);
            var batch = new MeshBatch();
            float hw = t.halfWidth, y = 0.012f;
            // Ziellinie (Schachbrett als Quader-Reihe)
            var chk = Mats.Bau(Tex.Checker(), 0.3f);
            {
                Vector3 c = t.center[0] + Vector3.up * y;
                Quaternion q = Quaternion.LookRotation(t.Forward(0), t.Up(0));
                batch.Box(c, new Vector3(t.def.width, 0.01f, 1.6f), q, chk, new Vector2(1, 1));
            }
            // Startaufstellung: je Platz eine weisse Querlinie, versetzt links/rechts
            for (int g = 0; g < Mathf.Max(20, StartPlaetze); g++)
            {
                int i = t.Wrap(-(6 + g * StartRaster));
                float lat = (g % 2 == 0 ? 1 : -1) * 2.8f;
                Vector3 c = P(t, i, lat, Crown(t, lat) + y);
                Quaternion q = Quaternion.LookRotation(t.Forward(i), t.Up(i));
                batch.Box(c, new Vector3(2.6f, 0.01f, 0.18f), q, white, Vector2.one);
                batch.Box(c + q * new Vector3(lat > 0 ? 1.25f : -1.25f, 0, -0.8f), new Vector3(0.15f, 0.01f, 1.6f), q, white, Vector2.one);
            }
            // Startbruecke mit Ampel
            {
                int i = 0;
                Quaternion q = Quaternion.LookRotation(t.Forward(i));
                float w = hw + Apron + 1.5f;
                Vector3 l = P(t, i, -w, 0), r = P(t, i, w, 0);
                batch.Box(l + Vector3.up * 3.5f, new Vector3(0.5f, 7f, 0.5f), q, dark, Vector2.one);
                batch.Box(r + Vector3.up * 3.5f, new Vector3(0.5f, 7f, 0.5f), q, dark, Vector2.one);
                batch.Box((l + r) * 0.5f + Vector3.up * 7.2f, new Vector3(2f * w + 0.5f, 1.2f, 0.6f), q, dark, Vector2.one);
                // Lampen
                t.startLights = new Renderer[5];
                for (int k = 0; k < 5; k++)
                {
                    var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(lamp.GetComponent<Collider>());
                    lamp.name = "Startlicht " + (k + 1);
                    lamp.transform.SetParent(t.root.transform, false);
                    lamp.transform.position = (l + r) * 0.5f + Vector3.up * 7.2f + q * new Vector3((k - 2) * 0.9f, 0, -0.33f);
                    lamp.transform.localScale = Vector3.one * 0.55f;
                    var m = Mats.Paint(new Color(0.15f, 0.02f, 0.02f), 0.8f);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                    lamp.GetComponent<Renderer>().sharedMaterial = m;
                    t.startLights[k] = lamp.GetComponent<Renderer>();
                }
            }
            batch.Flush(t.root.transform, "Start-Ziel", false);
        }

        // ---------------- Boxengebaeude, Tribuene ----------------
        static void BuildPitsAndStands(Track t)
        {
            var batch = new MeshBatch();
            var concrete = Mats.Bau(Tex.Concrete(), 0.1f);
            var wallW = Mats.BauFarbe(new Color(0.88f, 0.88f, 0.86f), 0.3f);
            var glass = Mats.BauFarbe(new Color(0.15f, 0.22f, 0.3f), 0.9f, 0.2f);
            var garage = Mats.BauFarbe(new Color(0.08f, 0.08f, 0.09f), 0.2f);
            var roof = Mats.BauFarbe(new Color(0.3f, 0.32f, 0.35f), 0.4f, 0.5f);
            var seat = Mats.BauFarbe(new Color(0.15f, 0.3f, 0.6f), 0.3f);
            var crowd = Mats.Bau(Tex.Crowd(), 0.1f, new Color(0.62f, 0.6f, 0.58f));
            float edgeY = Crown(t, t.halfWidth);

            int ps = t.def.pitSide > 0 ? 1 : 0;
            float psg = t.def.pitSide > 0 ? 1 : -1;
            // Boxengebaeude: Abschnitte von -70 bis +40 Punkten (140 m vor bis 80 m hinter Start)
            for (int i = -70; i < 40; i += 6)
            {
                int a = t.Wrap(i);
                float d = t.wall[ps][a] + 16f;
                Quaternion q = Quaternion.LookRotation(t.Forward(a));
                Vector3 baseP = P(t, a, psg * d, edgeY - 0.3f);
                Vector3 outward = t.right[a] * psg;
                // Boxengasse (Beton) zwischen Mauer und Gebaeude
                batch.Box(P(t, a, psg * (t.wall[ps][a] + 7.5f), edgeY - 0.27f), new Vector3(15f, 0.1f, 12.2f), q, concrete, new Vector2(2, 2));
                batch.Box(baseP + Vector3.up * 4f + outward * 6f, new Vector3(12f, 8f, 12.1f), q, wallW, Vector2.one);
                batch.Box(baseP + Vector3.up * 2.2f + outward * 0.02f, new Vector3(0.2f, 4.2f, 9f), q * Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 90, 0), garage, Vector2.one);
                batch.Box(baseP + Vector3.up * 6.3f - outward * 0.05f, new Vector3(0.15f, 2.2f, 11.6f), q, glass, Vector2.one);
                batch.Box(baseP + Vector3.up * 8.2f + outward * 5f, new Vector3(16f, 0.4f, 12.1f), q, roof, Vector2.one);
            }
            // Tribuene gegenueber: Stufen mit Publikum
            int os = 1 - ps; float osg = -psg;
            for (int i = -50; i < 30; i += 5)
            {
                int a = t.Wrap(i);
                Quaternion q = Quaternion.LookRotation(t.Forward(a));
                float d0 = t.wall[os][a] + 5f;
                for (int s = 0; s < 8; s++)
                {
                    Vector3 p = P(t, a, osg * (d0 + s * 1.3f), edgeY - 0.3f + 0.6f + s * 0.7f);
                    batch.Box(p - Vector3.up * 0.35f, new Vector3(1.3f, 0.7f + 0.0f, 10.05f), q * Quaternion.identity, concrete, Vector2.one);
                    batch.Box(p + Vector3.up * 0.35f + t.right[a] * osg * 0.2f, new Vector3(0.6f, 0.7f, 10f), q, crowd, new Vector2(0.35f, 1));
                }
                Vector3 top = P(t, a, osg * (d0 + 5.5f), edgeY + 9f);
                batch.Box(top, new Vector3(12f, 0.3f, 10.05f), q, roof, Vector2.one);
                batch.Box(P(t, a, osg * (d0 + 10.6f), edgeY + 4.5f), new Vector3(0.4f, 9.5f, 10.05f), q, seat, Vector2.one);
            }
            batch.Flush(t.root.transform, "Gebaeude", true);
        }

        // ---------------- Flutlichtmasten: Start/Ziel und Bremszonen, dazwischen bleibt es nachts dunkel ----------------
        static void BuildMasten(Track t)
        {
            var batch = new MeshBatch(); var stahl = Mats.BauFarbe(new Color(0.42f, 0.44f, 0.46f), 0.4f, 0.6f); var kasten = Mats.BauFarbe(new Color(0.10f, 0.10f, 0.11f), 0.4f);
            var liste = new List<Lichtanlage.Mast>(); float edgeY = Crown(t, t.halfWidth);
            void Setzen(int i, int seite)
            {
                int a = t.Wrap(i); float sg = seite == 0 ? -1 : 1, d = t.wall[seite][a] + 1.3f; Vector3 fuss = P(t, a, sg * d, edgeY - 0.3f);
                // nicht neben einen anderen Streckenteil stellen
                for (int k = 0; k < t.N; k += 3) if (Mathf.Abs(t.Delta(a, k)) > 30 && (t.center[k] - fuss).sqrMagnitude < (t.halfWidth + 6) * (t.halfWidth + 6)) return;
                const float H = 13f; Vector3 innen = -t.right[a] * sg, kopf = fuss + Vector3.up * H + innen * 1.1f, ziel = P(t, a, sg * Mathf.Min(2f, d * 0.3f), 0);
                var q = Quaternion.LookRotation(t.Forward(a));
                batch.Box(fuss + Vector3.up * H * 0.5f, new Vector3(0.28f, H, 0.28f), q, stahl, Vector2.one);
                batch.Box(fuss + Vector3.up * (H + 0.1f) + innen * 0.5f, new Vector3(1.4f, 0.14f, 0.14f), q, stahl, Vector2.one);
                batch.Box(kopf + Vector3.up * 0.2f, new Vector3(0.5f, 0.35f, 1.7f), Quaternion.LookRotation(t.Forward(a), (kopf - ziel).normalized), kasten, Vector2.one);
                liste.Add(new Lichtanlage.Mast { kopf = kopf - (kopf - ziel).normalized * 0.05f, ziel = ziel });
            }
            int n = 0; for (int i = -66; i <= 48; i += 19) Setzen(i, n++ % 2);
            int last = -1000;
            for (int i = 0; i < t.N; i++)
            {
                float v0 = t.lineSpeed[i], v1 = t.lineSpeed[t.Wrap(i + 60)]; if (v0 < 45f || v0 - v1 < 14f || i - last < 110) continue;
                int m = i; for (int s = 0; s < 150; s++) if (t.lineSpeed[t.Wrap(i + s)] < t.lineSpeed[t.Wrap(m)]) m = i + s;
                last = m; if (Mathf.Abs(t.Delta(0, t.Wrap(m))) < 75) continue;
                foreach (int o in new[] { -26, -4, 18 }) { int a = t.Wrap(m + o); Setzen(a, t.wall[0][a] < t.wall[1][a] ? 0 : 1); }
            }
            Lichtanlage.Masten = liste; batch.Flush(t.root.transform, "Flutlicht", false);
        }

        // ---------------- Bremsmarken 150/100/50 m ----------------
        static void BuildBoards(Track t)
        {
            var batch = new MeshBatch();
            var post = Mats.BauFarbe(new Color(0.2f, 0.2f, 0.2f), 0.3f);
            var mats = new[] { Mats.Bau(Tex.Board(1), 0.2f), Mats.Bau(Tex.Board(2), 0.2f), Mats.Bau(Tex.Board(3), 0.2f) };
            float edgeY = Crown(t, t.halfWidth);
            int last = -1000;
            for (int i = 0; i < t.N; i++)
            {
                // Bremspunkt: Tempo faellt danach deutlich
                float v0 = t.lineSpeed[i], v1 = t.lineSpeed[t.Wrap(i + 60)];
                if (v0 < 50f || v0 - v1 < 18f || i - last < 120) continue;
                // eigentlichen Beginn des Bremsens suchen
                // Kurve = langsamste Stelle danach; Tafeln 150/100/50 m davor
                int m = i; for (int s = 0; s < 150; s++) if (t.lineSpeed[t.Wrap(i + s)] < t.lineSpeed[t.Wrap(m)]) m = i + s;
                int b = m - 75;
                last = m;
                float k = 0; for (int s = 0; s < 80; s++) k += t.curvature[t.Wrap(b + s)];
                int side = k > 0 ? 0 : 1; if (side == t.Wandseite) side = 1 - side;   // aussen; auf dem Oval innen, aussen ist bis zur Mauer Fahrbahn
                float sg = side == 0 ? -1 : 1;
                for (int n = 3; n >= 1; n--)
                {
                    int a = t.Wrap(b + (3 - n) * 25);
                    float d = Mathf.Min(t.wall[side][a] - 1f, t.halfWidth + Apron + 3f);
                    Vector3 p = P(t, a, sg * d, edgeY);
                    Quaternion q = Quaternion.LookRotation(-t.Forward(a));
                    batch.Box(p + Vector3.up * 0.9f, new Vector3(0.12f, 1.8f, 0.12f), q, post, Vector2.one);
                    batch.Box(p + Vector3.up * 2.1f, new Vector3(1.2f, 1.2f, 0.05f), q, mats[n - 1], Vector2.one);
                }
            }
            batch.Flush(t.root.transform, "Bremsmarken", false);
        }

    }

    /// <summary>Sammelt Quader je Material zu wenigen Meshes.</summary>
    public class MeshBatch
    {
        class Buf { public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); }
        readonly Dictionary<Material, Buf> bufs = new Dictionary<Material, Buf>();

        /// <param name="rotateY90">Quader quer zur Fahrtrichtung (Breite entlang der Strecke)</param>
        /// <param name="faceCam">nur fuer Texturen: Front zeigt zur Strecke</param>
        public void Box(Vector3 c, Vector3 size, Quaternion q, Material m, Vector2 uvScale, bool rotateY90 = false, bool faceCam = false)
        {
            if (rotateY90) q = q * Quaternion.Euler(0, 90, 0);
            if (!bufs.TryGetValue(m, out var b)) bufs[m] = b = new Buf();
            Vector3 h = size * 0.5f;
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(d, u);
                Vector3 fc = Vector3.Scale(d, h);
                Vector3 du = Vector3.Scale(u, h), dw = Vector3.Scale(w, h);
                int s = b.v.Count;
                Vector3[] corners = { fc - du - dw, fc + du - dw, fc + du + dw, fc - du + dw };
                foreach (var k in corners) { b.v.Add(c + q * k); b.n.Add(q * d); }
                b.uv.Add(new Vector2(0, 0)); b.uv.Add(new Vector2(0, uvScale.y)); b.uv.Add(new Vector2(uvScale.x, uvScale.y)); b.uv.Add(new Vector2(uvScale.x, 0));
                b.t.Add(s); b.t.Add(s + 1); b.t.Add(s + 2); b.t.Add(s); b.t.Add(s + 2); b.t.Add(s + 3);
            }
        }

        public void Flush(Transform parent, string name, bool colliders)
        {
            foreach (var kv in bufs)
            {
                var b = kv.Value;
                if (b.v.Count == 0) continue;
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(b.v); m.SetNormals(b.n); m.SetUVs(0, b.uv); m.SetTriangles(b.t, 0);
                m.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
                if (colliders)
                {
                    go.AddComponent<MeshCollider>().sharedMesh = m;
                    go.AddComponent<SurfaceTag>().type = SurfaceType.Concrete;
                }
            }
            bufs.Clear();
        }
    }
}
