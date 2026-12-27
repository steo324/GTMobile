using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Prozedurale Texturen (kein Asset-Import noetig).</summary>
    public static class Tex
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        static Texture2D Make(string key, int size, System.Func<float, float, Color> f)
        {
            if (cache.TryGetValue(key, out var t) && t) return t;
            t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = key, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = f(x / (float)size, y / (float)size);
            t.SetPixels(px);
            t.Apply(true, false);
            cache[key] = t;
            return t;
        }

        // kachelbares Rauschen
        static float N(float u, float v, float freq, float seed)
        {
            float a = Mathf.PerlinNoise(u * freq + seed, v * freq + seed * 0.7f);
            float b = Mathf.PerlinNoise((u - 1) * freq + seed, v * freq + seed * 0.7f);
            float c = Mathf.PerlinNoise(u * freq + seed, (v - 1) * freq + seed * 0.7f);
            float d = Mathf.PerlinNoise((u - 1) * freq + seed, (v - 1) * freq + seed * 0.7f);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static float Hash(float u, float v, int size)
        {
            int x = (int)(u * size), y = (int)(v * size);
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h & 0xffff) / 65535f;
        }

        // Terrain liest die Glaette aus dem Alphakanal: Wiese/Erde matt, Schnee leicht glaenzend
        static Color Matte(Color c, float smooth) { c.a = smooth; return c; }

        // ======================= Rennstrecke =======================
        // Asphalt quer 0..1 ueber die Fahrbahnbreite: weisse Randlinien, Gummiabrieb in der Mitte, feiner Splitt
        static float CircuitH(float u, float v, out Color c)
        {
            float n = N(u, v, 5, 4) * 0.5f + N(u, v, 32, 9) * 0.5f;
            float agg = Stones(u, v, 520, 520, 3, out float id);
            float h = agg * 0.45f + n * 0.25f;
            c = Color.Lerp(new Color(0.17f, 0.17f, 0.18f), new Color(0.25f, 0.25f, 0.26f), n);
            c = Color.Lerp(c, new Color(0.33f, 0.33f, 0.32f), agg * id * 0.5f);
            // Flickstellen (Laengsfugen der Fertigerbahnen)
            float x = Mathf.Abs(u - 0.5f);
            if (Mathf.Abs(x - 0.25f) < 0.002f) c *= 0.85f;
            // Gummiabrieb (dunkler zur Mitte hin, wo die Linie meist liegt)
            c = Color.Lerp(c, c * 0.72f, Mathf.Clamp01(1f - x * 2.4f) * (0.4f + 0.3f * N(u, v, 2, 13)));
            var paint = new Color(0.9f, 0.9f, 0.88f);
            if (x > 0.478f && x < 0.494f) { c = Color.Lerp(paint, c, 0.1f + agg * 0.12f); h += 0.25f; }
            return h;
        }

        static float ApronH(float u, float v, out Color c)
        {
            float n = N(u, v, 6, 7) * 0.5f + N(u, v, 40, 3) * 0.5f;
            float agg = Stones(u, v, 260, 260, 5, out float id);
            c = Color.Lerp(new Color(0.24f, 0.24f, 0.25f), new Color(0.33f, 0.33f, 0.33f), n);
            c = Color.Lerp(c, new Color(0.42f, 0.41f, 0.4f), agg * id * 0.5f);
            return agg * 0.5f + n * 0.3f;
        }

        static float GravelTrapH(float u, float v, out Color c)
        {
            float s1 = Stones(u, v, 90, 90, 6, out float id1);
            float s2 = Stones(u, v, 37, 37, 7, out float id2);
            float n = N(u, v, 4, 2);
            c = Color.Lerp(new Color(0.55f, 0.50f, 0.42f), new Color(0.80f, 0.75f, 0.66f), id1 * 0.7f + n * 0.3f);
            c = Color.Lerp(c, Color.Lerp(new Color(0.5f, 0.48f, 0.45f), new Color(0.85f, 0.82f, 0.76f), id2), Mathf.Clamp01(s2 * 1.5f - 0.6f));
            c *= 0.75f + s1 * 0.3f;
            return s1 * 0.6f + s2 * 0.4f;
        }

        public static Texture2D Circuit() { MakePair("circuit", RoadRes, CircuitH, 2.2f); return cache["circuit"]; }
        public static Texture2D CircuitN() { MakePair("circuit", RoadRes, CircuitH, 2.2f); return normals["circuit"]; }
        public static Texture2D Apron() { MakePair("apron", 512, ApronH, 2f, false); return cache["apron"]; }
        public static Texture2D ApronN() { MakePair("apron", 512, ApronH, 2f, false); return normals["apron"]; }
        public static Texture2D GravelTrap() { MakePair("gtrap", 512, GravelTrapH, 5f, false); return cache["gtrap"]; }
        public static Texture2D GravelTrapN() { MakePair("gtrap", 512, GravelTrapH, 5f, false); return normals["gtrap"]; }

        /// <summary>Curb: rot/weiss im Wechsel entlang (v), leicht verschmutzt.</summary>
        public static Texture2D Kerb() => Make("kerb", 256, (u, v) =>
        {
            bool red = v < 0.5f;
            var c = red ? new Color(0.78f, 0.1f, 0.08f) : new Color(0.92f, 0.92f, 0.9f);
            float n = N(u, v, 8, 3);
            c = Color.Lerp(c, new Color(0.25f, 0.24f, 0.22f), Mathf.Clamp01(n - 0.55f) * 0.8f);
            return Matte(c, 0.35f);
        });

        public static Texture2D Concrete() => Make("concrete", 256, (u, v) =>
        {
            float n = N(u, v, 6, 5) * 0.6f + N(u, v, 30, 1) * 0.4f;
            var c = Color.Lerp(new Color(0.58f, 0.58f, 0.56f), new Color(0.74f, 0.74f, 0.71f), n);
            if (v % 0.25f < 0.006f) c *= 0.7f;   // Fugen
            return Matte(c, 0.1f);
        });

        /// <summary>Betonmauer: oben rot/weiss gestrichen.</summary>
        public static Texture2D Wall() => Make("wall", 256, (u, v) =>
        {
            float n = N(u, v, 6, 5) * 0.6f + N(u, v, 30, 1) * 0.4f;
            var c = Color.Lerp(new Color(0.62f, 0.62f, 0.6f), new Color(0.78f, 0.78f, 0.75f), n);
            if (v > 0.8f) c = (u % 0.5f) < 0.25f ? new Color(0.8f, 0.12f, 0.1f) : new Color(0.92f, 0.92f, 0.9f);
            return Matte(c, 0.1f);
        });

        public static Texture2D TireWall() => Make("tirewall", 128, (u, v) =>
        {
            float band = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 4f));
            float ring = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 8f));
            var c = new Color(0.06f, 0.06f, 0.065f) * (0.6f + 0.6f * band * ring);
            if (v > 0.45f && v < 0.55f) c = new Color(0.85f, 0.85f, 0.85f);   // weisses Foerderband
            c.a = 0.15f; return c;
        });

        /// <summary>Bremsmarke: weisses Schild mit n schwarzen Schraegstrichen (3 = 150 m).</summary>
        public static Texture2D Board(int n) => Make("board" + n, 128, (u, v) =>
        {
            var c = new Color(0.95f, 0.95f, 0.95f);
            if (u < 0.04f || u > 0.96f || v < 0.04f || v > 0.96f) return new Color(0.1f, 0.1f, 0.1f);
            float s = (u + v * 0.5f) * (n * 2 + 1) / 1.5f;
            int k = Mathf.FloorToInt(s);
            if (k % 2 == 1 && k / 2 < n) c = new Color(0.08f, 0.08f, 0.08f);
            return c;
        });

        public static Texture2D Checker() => Make("checker", 64, (u, v) =>
            ((int)(u * 2) + (int)(v * 16)) % 2 == 0 ? new Color(0.95f, 0.95f, 0.95f, 0.3f) : new Color(0.05f, 0.05f, 0.05f, 0.3f));

        public static Texture2D Crowd() => Make("crowd", 256, (u, v) =>
        {
            int cx = (int)(u * 64), cy = 0;
            float h = Hash(cx / 64f + cy * 0.37f, cy / 16f, 4096);
            float head = v;
            Color shirt = Color.HSVToRGB(h, 0.2f + 0.6f * Hash(h, 0.3f, 1000), 0.35f + 0.6f * Hash(0.7f, h, 1000));
            Color c = head > 0.78f && head < 0.95f && Mathf.Abs(Mathf.Repeat(u * 64, 1f) - 0.55f) < 0.22f ? new Color(0.85f, 0.67f, 0.55f) : head >= 0.95f ? new Color(0.1f, 0.1f, 0.1f) : shirt;
            if (Mathf.Repeat(u * 64, 1f) < 0.12f) c *= 0.4f;
            return c;
        });

        public static Texture2D Solid(Color c) => Make("solid" + c, 4, (u, v) => c);

        public static Texture2D Grass() => Make("grass", 256, (u, v) =>
        {
            float n = N(u, v, 6, 1) * 0.6f + N(u, v, 24, 5) * 0.4f;
            float g = Hash(u, v, 256);
            var a = new Color(0.20f, 0.33f, 0.12f); var b = new Color(0.36f, 0.45f, 0.18f);
            return Matte(Color.Lerp(a, b, n) * (0.85f + g * 0.25f), 0.08f);
        });

        public static Texture2D Dirt() => Make("dirt", 256, (u, v) =>
        {
            float n = N(u, v, 8, 3) * 0.6f + N(u, v, 32, 8) * 0.4f;
            return Matte(Color.Lerp(new Color(0.30f, 0.24f, 0.17f), new Color(0.46f, 0.38f, 0.27f), n) * (0.9f + Hash(u, v, 256) * 0.2f), 0.05f);
        });

        // ---------- Fahrbahn-Oberflaechen mit Hoehe (fuer Normalmaps) ----------
        // u = quer ueber die Fahrbahn (0..1, Spurrillen bei 0,5 +- 0,123), v = laengs (kachelt)

        const int RoadRes = 1024;

        // Zellrauschen: Steine (Hoehe 0..1 und Zell-Zufallswert), in v kachelbar
        static float Stones(float u, float v, int cellsU, int cellsV, float seed, out float id)
        {
            float gu = u * cellsU, gv = v * cellsV;
            int cu = Mathf.FloorToInt(gu), cv = Mathf.FloorToInt(gv);
            float best = 0; id = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cu + dx, y = ((cv + dy) % cellsV + cellsV) % cellsV;
                    uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(seed * 83492791);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    float rx = (h & 0xff) / 255f, ry = ((h >> 8) & 0xff) / 255f, rr = ((h >> 16) & 0xff) / 255f;
                    float px = cu + dx + rx, py = cv + dy + ry;
                    float ddv = gv - py;
                    if (ddv > cellsV * 0.5f) ddv -= cellsV; else if (ddv < -cellsV * 0.5f) ddv += cellsV;
                    float d = Mathf.Sqrt((gu - px) * (gu - px) + ddv * ddv);
                    float r = 0.35f + rr * 0.45f;
                    float hgt = Mathf.Clamp01(1f - d / r);
                    hgt = Mathf.Sqrt(hgt);
                    if (hgt > best) { best = hgt; id = ((h >> 24) & 0xff) / 255f; }
                }
            return best;
        }

        static float Lane(float u) => Mathf.Exp(-Mathf.Pow((Mathf.Abs(u - 0.5f) - 0.123f) / 0.05f, 2));

        static float GravelH(float u, float v, out Color c)
        {
            float lane = Lane(u);
            float edge = Mathf.Clamp01((Mathf.Abs(u - 0.5f) - 0.40f) / 0.08f);
            float n = N(u, v, 8, 2) * 0.6f + N(u, v, 30, 7) * 0.4f;
            float s1 = Stones(u, v, 420, 420, 1, out float id1);   // feiner Splitt
            float s2 = Stones(u, v, 170, 170, 2, out float id2);    // groebere Steine
            float loose = Mathf.Clamp01(1f - lane * 1.3f);           // in den Spuren festgefahren, sonst lose
            float h = s1 * 0.35f + s2 * 0.65f * loose + n * 0.2f;
            h = Mathf.Lerp(h, h * 0.35f + 0.2f, lane);
            var dust = Color.Lerp(new Color(0.58f, 0.51f, 0.41f), new Color(0.70f, 0.63f, 0.51f), n);
            var stone = Color.Lerp(new Color(0.46f, 0.44f, 0.41f), new Color(0.80f, 0.76f, 0.68f), id2);
            var grit = Color.Lerp(new Color(0.52f, 0.47f, 0.40f), new Color(0.74f, 0.68f, 0.58f), id1);
            c = Color.Lerp(dust, grit, 0.35f + s1 * 0.5f);
            c = Color.Lerp(c, stone, Mathf.Clamp01(s2 * 1.6f - 0.5f) * loose);
            c = Color.Lerp(c, c * 0.78f, lane * 0.8f);              // dunklere, verdichtete Spuren
            c = Color.Lerp(c, c * 1.08f, edge);                       // heller loser Rand
            return h;
        }

        static float TarmacH(float u, float v, out Color c)
        {
            float n = N(u, v, 6, 4) * 0.5f + N(u, v, 40, 9) * 0.5f;
            float agg = Stones(u, v, 420, 420, 3, out float id);
            float h = agg * 0.5f + n * 0.3f;
            c = Color.Lerp(new Color(0.15f, 0.15f, 0.16f), new Color(0.25f, 0.25f, 0.26f), n);
            c = Color.Lerp(c, new Color(0.34f, 0.33f, 0.32f), agg * id * 0.6f);
            // Flicken und Risse
            float patch = N(Mathf.Floor(u * 5f) / 5f, Mathf.Floor(v * 3f) / 3f, 3, 5);
            if (patch > 0.62f) c *= 0.78f;
            float crack = Mathf.Abs(N(u, v, 14, 11) - 0.5f);
            if (crack < 0.005f && N(u, v, 3, 21) > 0.62f) { c *= 0.6f; h -= 0.3f; }   // nur stellenweise
            // Gummiabrieb in den Fahrspuren
            c = Color.Lerp(c, c * 0.8f, Lane(u) * 0.5f);
            float x = Mathf.Abs(u - 0.5f);
            var paint = new Color(0.86f, 0.86f, 0.82f);
            if (x > 0.455f && x < 0.475f) { c = Color.Lerp(paint, c, 0.15f + agg * 0.15f); h += 0.2f; }                 // Randlinie
            if (x < 0.008f && (v * 2f % 1f) < 0.45f) { c = Color.Lerp(paint, c, 0.15f + agg * 0.15f); h += 0.2f; }    // Mittellinie
            return h;
        }

        static float SnowRoadH(float u, float v, out Color c)
        {
            float n = N(u, v, 8, 6) * 0.5f + N(u, v, 40, 2) * 0.5f;
            float lane = Lane(u);
            float tread = Mathf.Abs(Mathf.Sin((v * 160f + N(u, v, 20, 3) * 2f) * Mathf.PI)) * lane;   // Reifenprofil-Abdruecke
            float flakes = Stones(u, v, 200, 200, 4, out float id);
            float h = n * 0.4f + flakes * 0.3f * (1 - lane) + tread * 0.3f;
            var snow = Color.Lerp(new Color(0.84f, 0.88f, 0.94f), new Color(0.98f, 0.99f, 1f), n);
            var ice = Color.Lerp(new Color(0.52f, 0.58f, 0.66f), new Color(0.70f, 0.76f, 0.84f), n);
            var dirty = new Color(0.62f, 0.60f, 0.58f);
            c = Color.Lerp(snow, ice, lane * 0.75f);
            c = Color.Lerp(c, dirty, lane * N(u, v, 25, 8) * 0.35f);
            return h;
        }

        static float VergeH(float u, float v, bool snow, out Color c)
        {
            float n = N(u, v, 6, 12) * 0.6f + N(u, v, 28, 13) * 0.4f;
            float blades = Mathf.Abs(Mathf.Sin((u * 300f + N(u, v, 40, 14) * 6f) * Mathf.PI)) * Mathf.Abs(Mathf.Sin(v * 90f * Mathf.PI));
            float pebbles = Stones(u, v, 120, 120, 5, out float id);
            if (snow)
            {
                c = Color.Lerp(new Color(0.86f, 0.9f, 0.96f), new Color(0.99f, 1f, 1f), n);
                return n * 0.6f + pebbles * 0.2f;
            }
            float grass = Mathf.Clamp01((n - 0.35f) * 2.2f + (u - 0.15f));   // nah an der Fahrbahn mehr Erde/Schotter
            var dirt = Color.Lerp(new Color(0.36f, 0.30f, 0.22f), new Color(0.52f, 0.45f, 0.34f), id);
            var grassC = Color.Lerp(new Color(0.18f, 0.30f, 0.10f), new Color(0.36f, 0.46f, 0.17f), blades);
            c = Color.Lerp(dirt, grassC, grass);
            return Mathf.Lerp(pebbles * 0.6f, blades * 0.8f, grass) + n * 0.2f;
        }

        delegate float HeightFn(float u, float v, out Color c);

        static readonly Dictionary<string, Texture2D> normals = new Dictionary<string, Texture2D>();

        /// <summary>Albedo + Normalmap aus einer Hoehenfunktion (in v kachelbar).</summary>
        static void MakePair(string key, int size, HeightFn f, float strength, bool clampU = true)
        {
            if (cache.TryGetValue(key, out var have) && have) return;
            var col = new Color[size * size];
            var hgt = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    hgt[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size, out var c);
                    c.a = 1;
                    col[y * size + x] = c;
                }
            var a = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = key, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 9 };
            if (clampU) a.wrapModeU = TextureWrapMode.Clamp;
            a.SetPixels(col); a.Apply(true, true);
            var nrm = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float l = hgt[y * size + Mathf.Max(0, x - 1)], r = hgt[y * size + Mathf.Min(size - 1, x + 1)];
                    float d = hgt[((y - 1 + size) % size) * size + x], u = hgt[((y + 1) % size) * size + x];
                    var nv = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                    nrm[y * size + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1);
                }
            var nt = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = key + "_n", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 9 };
            if (clampU) nt.wrapModeU = TextureWrapMode.Clamp;
            nt.SetPixels(nrm); nt.Apply(true, true);
            cache[key] = a;
            normals[key] = nt;
        }

        public static Texture2D Gravel() { MakePair("gravel", RoadRes, GravelH, 2.5f); return cache["gravel"]; }
        public static Texture2D GravelN() { MakePair("gravel", RoadRes, GravelH, 2.5f); return normals["gravel"]; }
        public static Texture2D Tarmac() { MakePair("tarmac", RoadRes, TarmacH, 2.5f); return cache["tarmac"]; }
        public static Texture2D TarmacN() { MakePair("tarmac", RoadRes, TarmacH, 2.5f); return normals["tarmac"]; }
        public static Texture2D SnowRoad() { MakePair("snowroad", RoadRes, SnowRoadH, 3f); return cache["snowroad"]; }
        public static Texture2D SnowRoadN() { MakePair("snowroad", RoadRes, SnowRoadH, 3f); return normals["snowroad"]; }
        static HeightFn VergeFn(bool snow) => (float u, float v, out Color c) => VergeH(u, v, snow, out c);
        public static Texture2D Verge(bool snow) { MakePair("verge" + snow, 512, VergeFn(snow), 5f, false); return cache["verge" + snow]; }
        public static Texture2D VergeN(bool snow) { MakePair("verge" + snow, 512, VergeFn(snow), 5f, false); return normals["verge" + snow]; }

        public static Texture2D Snow(int variant) => Make("snow" + variant, 256, (u, v) =>
        {
            float n = N(u, v, 6, 3 + variant) * 0.6f + N(u, v, 30, 1 + variant) * 0.4f;
            var c = Color.Lerp(new Color(0.84f, 0.88f, 0.95f), new Color(0.98f, 0.99f, 1f), n);
            return Matte(variant == 2 ? Color.Lerp(c, new Color(0.5f, 0.5f, 0.52f), 0.35f * n) : c, 0.35f);
        });

        public static Texture2D Chevron() => Make("chevron", 128, (u, v) =>
        {
            // weisse Pfeile ">" auf Rot
            float x = (u * 3f) % 1f;
            float d = Mathf.Abs(x - 0.25f - Mathf.Abs(v - 0.5f) * 0.9f);
            bool arrow = d < 0.14f && v > 0.12f && v < 0.88f;
            bool border = u < 0.03f || u > 0.97f || v < 0.05f || v > 0.95f;
            return arrow ? Color.white : border ? Color.white : new Color(0.8f, 0.08f, 0.06f);
        });
    }

    public static class Mats
    {
        public static Material Make(Texture2D tex, float smooth, Color? tint = null)
        {
            var sh = Shader.Find("Standard");
            var m = new Material(sh);
            m.mainTexture = tex;
            m.color = tint ?? Color.white;
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", 0);
            m.enableInstancing = true;
            return m;
        }

        public static Material MakeN(Texture2D tex, Texture2D normal, float smooth, float bump)
        {
            var m = Make(tex, smooth);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
            return m;
        }

        /// <summary>Bauten an der Strecke: Beleuchtung der Landschaft (GT/Bau).</summary>
        public static Material Bau(Texture2D tex, float smooth, Color? tint = null, float metal = 0)
        {
            var r = Resources.Load<Material>("ShaderRefs/Bau");
            var m = r ? new Material(r) : new Material(Shader.Find("Standard"));
            if (tex) m.SetTexture("_MainTex", tex);
            m.SetColor("_Color", tint ?? Color.white); m.SetFloat("_Glossiness", smooth); m.SetFloat("_Metallic", metal);
            return m;
        }
        public static Material BauFarbe(Color c, float smooth = 0.3f, float metal = 0) => Bau(null, smooth, c, metal);

        public static Material Paint(Color c, float smooth = 0.3f, float metal = 0)
        {
            var m = new Material(Shader.Find("Standard")) { color = c };
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }
    }
}
