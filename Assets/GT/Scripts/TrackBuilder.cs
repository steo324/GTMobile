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
    public static class TrackBuilder
    {
        const float Apron = 1.5f;      // Asphalt neben der weissen Linie
        const float KerbW = 1.4f;

        public static Track Build(TrackDef def)
        {
            var t = Track.Sample(def);
            t.root = new GameObject("Strecke " + def.name);
            t.ComputeRacingLine();
            Classify(t);
            BuildRoad(t);
            BuildEdges(t);
            BuildWalls(t);
            var terrain = BuildTerrain(t);
            BuildStartFinish(t);
            BuildPitsAndStands(t);
            BuildBoards(t);
            BuildTrees(t, terrain);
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
            for (int i = 0; i < n; i++)
            {
                float k = t.curvature[i];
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
                    float want = hw + Apron + (t.gravel[side][i] ? 30f : 14f);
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
        static Vector3 P(Track t, int i, float lateral, float dy) => t.center[t.Wrap(i)] + t.right[t.Wrap(i)] * lateral + Vector3.up * dy;

        static float Crown(Track t, float lat) { float u = lat / t.halfWidth; return -0.05f * u * u; }

        static void BuildRoad(Track t)
        {
            var mat = Mats.MakeN(Tex.Circuit(), Tex.CircuitN(), 0.18f, 0.6f);
            const int cols = 8;
            const int chunk = 150;
            float hw = t.halfWidth;
            float vAcc = 0;
            for (int start = 0; start < t.N; start += chunk)
            {
                int end = Mathf.Min(t.N, start + chunk);
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                for (int i = start; i <= end; i++)
                {
                    if (i > start) vAcc += t.spacing / 10f;
                    for (int c = 0; c <= cols; c++)
                    {
                        float lat = -hw + 2f * hw * c / cols;
                        v.Add(P(t, i, lat, Crown(t, lat)));
                        uv.Add(new Vector2(c / (float)cols, vAcc));
                    }
                }
                Strip(tri, end - start, cols + 1);
                MakeMesh(t, "Fahrbahn", v, uv, tri, mat, SurfaceType.Tarmac);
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
            var kerbMat = Mats.Make(Tex.Kerb(), 0.35f);
            var apronMat = Mats.MakeN(Tex.Apron(), Tex.ApronN(), 0.1f, 0.5f);
            var grassMat = Mats.Make(GrassTex(t), 0.05f);
            var gravMat = Mats.MakeN(Tex.GravelTrap(), Tex.GravelTrapN(), 0.05f, 1f);
            float hw = t.halfWidth;
            float edgeY = Crown(t, hw);
            const int chunk = 150;
            for (int side = 0; side < 2; side++)
            {
                float sgn = side == 0 ? -1 : 1;
                for (int start = 0; start < t.N; start += chunk)
                {
                    int end = Mathf.Min(t.N, start + chunk);
                    // Asphaltstreifen (immer) unter den Curbs
                    {
                        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                        for (int i = start; i <= end; i++)
                        {
                            v.Add(P(t, i, sgn * (hw - 0.05f), edgeY - 0.005f)); uv.Add(new Vector2(0, i * t.spacing / 4f));
                            v.Add(P(t, i, sgn * (hw + Apron), edgeY - 0.03f)); uv.Add(new Vector2(Apron / 4f, i * t.spacing / 4f));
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
                            float[] dy = { 0.0f, 0.035f, 0.035f, 0f };
                            for (int r = s0; r <= s1; r++)
                            {
                                // Enden flach auslaufen lassen
                                float ramp = Mathf.Clamp01(Mathf.Min(r - s0, s1 - r) / 1.5f);
                                for (int c = 0; c < 4; c++)
                                {
                                    v.Add(P(t, r, sgn * (hw - 0.05f + lat[c]), edgeY + dy[c] * ramp));
                                    uv.Add(new Vector2(lat[c] / KerbW, r * t.spacing / 4f));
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
                                float w0 = hw + Apron - 0.05f, w1 = t.wall[side][idx] + 1.5f;
                                for (int c = 0; c <= cols; c++)
                                {
                                    float f = c / (float)cols;
                                    float d = Mathf.Lerp(w0, w1, f);
                                    float y = edgeY - 0.04f - f * 0.12f - (gr ? 0.06f * Mathf.Sin(f * Mathf.PI) : 0f);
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

        static Texture2D GrassTex(Track t) => Tex.Grass();

        // ---------------- Mauern / Reifenstapel ----------------
        static void BuildWalls(Track t)
        {
            var wallMat = Mats.Make(Tex.Wall(), 0.1f);
            var tireMat = Mats.Make(Tex.TireWall(), 0.15f);
            float edgeY = Crown(t, t.halfWidth);
            for (int side = 0; side < 2; side++)
            {
                float sgn = side == 0 ? -1 : 1;
                for (int type = 0; type < 2; type++)   // 0 Beton, 1 Reifen (am Kiesbett)
                {
                    var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                    float h = type == 0 ? 1.1f : 1.0f, th = type == 0 ? 0.35f : 0.9f;
                    for (int i = 0; i < t.N; i++)
                    {
                        int a = i, b = t.Wrap(i + 1);
                        if (t.gravel[side][a] != (type == 1)) continue;
                        float da = t.wall[side][a], db = t.wall[side][b];
                        Vector3 fa = P(t, a, sgn * da, edgeY - 0.25f), fb = P(t, b, sgn * db, edgeY - 0.25f);
                        Vector3 oa = t.right[a] * sgn * th, ob = t.right[b] * sgn * th;
                        float ua = i * t.spacing / 4f, ub = ua + t.spacing / 4f;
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
            const float baseY = -80f, height = 260f;
            var td = new TerrainData { heightmapResolution = Application.isMobilePlatform ? 513 : 1025 };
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
                            minD[idx] = d; roadH[idx] = c.y;
                            float lat = ddx * t.right[i].x + ddz * t.right[i].z;
                            wallD[idx] = t.wall[lat < 0 ? 0 : 1][i];
                        }
                    }
                }
            }
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = mid.x - half + x * cell, wz = mid.z - half + z * cell;
                    float g = meanY - 6f + Mathf.PerlinNoise(wx * 0.0021f + 3.1f, wz * 0.0021f + 1.7f) * 45f + Mathf.PerlinNoise(wx * 0.007f, wz * 0.007f) * 10f - 18f;
                    int idx = z * res + x;
                    float d = minD[idx], h = g;
                    if (d < influence)
                    {
                        float w = wallD[idx] + 1.5f;
                        if (d < w) h = roadH[idx] - 0.45f;
                        else
                        {
                            float f = Mathf.InverseLerp(w, influence, d); f = f * f * (3 - 2 * f);
                            h = Mathf.Lerp(roadH[idx] - 0.3f, g, f);
                        }
                    }
                    heights[z, x] = Mathf.Clamp01((h - baseY) / height);
                }
            td.SetHeights(0, 0, heights);
            var l0 = new TerrainLayer { diffuseTexture = Tex.Grass(), tileSize = new Vector2(7, 7) };
            var l1 = new TerrainLayer { diffuseTexture = Tex.Dirt(), tileSize = new Vector2(6, 6) };
            td.terrainLayers = new[] { l0, l1 };
            int ar = 256;
            td.alphamapResolution = ar;
            var alpha = new float[ar, ar, 2];
            for (int z = 0; z < ar; z++)
                for (int x = 0; x < ar; x++)
                {
                    float steep = td.GetSteepness((x + 0.5f) / ar, (z + 0.5f) / ar);
                    float dirt = Mathf.Clamp01((steep - 25f) / 12f);
                    alpha[z, x, 0] = 1 - dirt; alpha[z, x, 1] = dirt;
                }
            td.SetAlphamaps(0, 0, alpha);
            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Gelaende";
            go.transform.SetParent(t.root.transform, false);
            go.transform.position = new Vector3(mid.x - half, baseY, mid.z - half);
            var ter = go.GetComponent<Terrain>();
            var tmpl = Resources.Load<Material>("ShaderRefs/Terrain");
            if (tmpl) ter.materialTemplate = new Material(tmpl);
            else { var sh = Shader.Find("Nature/Terrain/Standard"); if (sh) ter.materialTemplate = new Material(sh); }
            ter.heightmapPixelError = Application.isMobilePlatform ? 8 : 4;
            ter.basemapDistance = 500;
            ter.drawInstanced = false;
            go.AddComponent<SurfaceTag>().type = SurfaceType.Grass;
            return ter;
        }

        // ---------------- Start/Ziel ----------------
        static void BuildStartFinish(Track t)
        {
            var white = Mats.Paint(new Color(0.92f, 0.92f, 0.9f), 0.3f);
            var dark = Mats.Paint(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.3f);
            var batch = new MeshBatch();
            float hw = t.halfWidth, y = 0.012f;
            // Ziellinie (Schachbrett als Quader-Reihe)
            var chk = Mats.Make(Tex.Checker(), 0.3f);
            {
                Vector3 c = t.center[0] + Vector3.up * y;
                Quaternion q = Quaternion.LookRotation(t.Forward(0));
                batch.Box(c, new Vector3(t.def.width, 0.01f, 1.6f), q, chk, new Vector2(1, 1));
            }
            // Startaufstellung: je Platz eine weisse Querlinie, versetzt links/rechts
            for (int g = 0; g < 20; g++)
            {
                int i = t.Wrap(-(6 + g * 4));
                float lat = (g % 2 == 0 ? 1 : -1) * 2.8f;
                Vector3 c = P(t, i, lat, Crown(t, lat) + y);
                Quaternion q = Quaternion.LookRotation(t.Forward(i));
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
            var concrete = Mats.Make(Tex.Concrete(), 0.1f);
            var wallW = Mats.Paint(new Color(0.88f, 0.88f, 0.86f), 0.3f);
            var glass = Mats.Paint(new Color(0.15f, 0.22f, 0.3f), 0.9f, 0.2f);
            var garage = Mats.Paint(new Color(0.08f, 0.08f, 0.09f), 0.2f);
            var roof = Mats.Paint(new Color(0.3f, 0.32f, 0.35f), 0.4f, 0.5f);
            var seat = Mats.Paint(new Color(0.15f, 0.3f, 0.6f), 0.3f);
            var crowd = Mats.Make(Tex.Crowd(), 0.1f);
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

        // ---------------- Bremsmarken 150/100/50 m ----------------
        static void BuildBoards(Track t)
        {
            var batch = new MeshBatch();
            var post = Mats.Paint(new Color(0.2f, 0.2f, 0.2f), 0.3f);
            var mats = new[] { Mats.Make(Tex.Board(1), 0.2f), Mats.Make(Tex.Board(2), 0.2f), Mats.Make(Tex.Board(3), 0.2f) };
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
                int side = k > 0 ? 0 : 1;   // aussen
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

        // ---------------- Wald ----------------
        static void BuildTrees(Track t, Terrain terrain)
        {
            var rnd = new System.Random(t.def.id.GetHashCode());
            var trunkMat = Mats.Make(Tex.Solid(new Color(0.33f, 0.24f, 0.16f)), 0);
            var leafMat = Mats.Make(Tex.Solid(new Color(0.14f, 0.30f, 0.14f)), 0);
            var leaf2 = Mats.Make(Tex.Solid(new Color(0.22f, 0.38f, 0.16f)), 0);
            var cv = new List<Vector3>(); var ct = new List<int>(); var cl = new List<int>(); var cl2 = new List<int>();
            for (int i = 0; i < t.N; i += 2)
            {
                if (Mathf.Abs(t.Delta(0, i)) < 90) continue;   // Start-Ziel frei (Gebaeude)
                for (int side = 0; side < 2; side++)
                {
                    if (rnd.NextDouble() > t.def.forest) continue;
                    float sg = side == 0 ? -1 : 1;
                    float dist = t.wall[side][i] + 8f + (float)(rnd.NextDouble() * rnd.NextDouble()) * 120f;
                    Vector3 p = t.center[i] + t.right[i] * sg * dist + t.Forward(i) * (float)(rnd.NextDouble() * 2 - 1) * 3f;
                    int near = t.Nearest(p, -1);
                    Vector3 dd = t.center[near] - p; dd.y = 0;
                    float lat = Vector3.Dot(p - t.center[near], t.right[near]);
                    if (dd.magnitude < t.wall[lat < 0 ? 0 : 1][near] + 6f) continue;
                    p.y = terrain.SampleHeight(p) + terrain.transform.position.y - 0.2f;
                    float hgt = 10f + (float)rnd.NextDouble() * 12f;
                    AddTree(cv, ct, rnd.NextDouble() < 0.5 ? cl : cl2, p, hgt, rnd.NextDouble() < 0.6, (float)rnd.NextDouble() * 360f);
                    if (cv.Count > 60000) FlushTrees(t, cv, ct, cl, cl2, trunkMat, leafMat, leaf2);
                }
            }
            FlushTrees(t, cv, ct, cl, cl2, trunkMat, leafMat, leaf2);
        }

        static void FlushTrees(Track t, List<Vector3> v, List<int> tr, List<int> l, List<int> l2, Material a, Material b, Material c)
        {
            if (v.Count == 0) return;
            var m = new Mesh { name = "Wald", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v);
            m.subMeshCount = 3;
            m.SetTriangles(tr, 0); m.SetTriangles(l, 1); m.SetTriangles(l2, 2);
            m.RecalculateNormals(); m.RecalculateBounds();
            var go = new GameObject("Wald");
            go.transform.SetParent(t.root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { a, b, c };
            v.Clear(); tr.Clear(); l.Clear(); l2.Clear();
        }

        static void AddTree(List<Vector3> v, List<int> trunk, List<int> leaves, Vector3 p, float h, bool conifer, float rot)
        {
            const int seg = 6;
            Quaternion q = Quaternion.Euler(0, rot, 0);
            float tr = 0.18f + h * 0.012f;
            int b = v.Count;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                Vector3 d = q * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(p + d * tr); v.Add(p + d * tr * 0.6f + Vector3.up * h * (conifer ? 0.4f : 0.55f));
            }
            for (int i = 0; i < seg; i++)
            {
                int i0 = b + i * 2, i1 = b + ((i + 1) % seg) * 2;
                trunk.Add(i0); trunk.Add(i0 + 1); trunk.Add(i1);
                trunk.Add(i1); trunk.Add(i0 + 1); trunk.Add(i1 + 1);
            }
            if (conifer)
            {
                for (int k = 0; k < 3; k++)
                {
                    float y0 = h * (0.22f + k * 0.22f), y1 = y0 + h * (0.5f - k * 0.08f);
                    Cone(v, leaves, p + Vector3.up * y0, h * (0.24f - k * 0.055f), y1 - y0, q, seg + 1);
                }
            }
            else
            {
                float r = h * 0.28f;
                Cone(v, leaves, p + Vector3.up * h * 0.45f, r, h * 0.3f, q, seg + 1, true);
                Cone(v, leaves, p + Vector3.up * h * 0.75f, r * 0.85f, h * 0.28f, q, seg + 1);
            }
        }

        static void Cone(List<Vector3> v, List<int> t, Vector3 basePos, float r, float h, Quaternion q, int seg, bool invertBottom = false)
        {
            int b = v.Count;
            v.Add(basePos + Vector3.up * h);
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                v.Add(basePos + q * new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }
            v.Add(basePos - Vector3.up * (invertBottom ? h * 0.6f : h * 0.08f));
            int bottom = v.Count - 1;
            for (int i = 0; i < seg; i++)
            {
                int i0 = b + 1 + i, i1 = b + 1 + (i + 1) % seg;
                t.Add(b); t.Add(i1); t.Add(i0);
                t.Add(bottom); t.Add(i0); t.Add(i1);
            }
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
