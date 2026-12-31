using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace GT
{
    /// <summary>
    /// Alles um die Strecke: verteilt Baeume, Buesche und Steine nach Regeln, zeichnet sie GPU-instanziert, laesst prozedurales Gras um die
    /// Kamera wachsen und berechnet beim Laden die globale Beleuchtung (Himmelslicht, zwei Rueckwuerfe, Fernschatten) auf einer Karte.
    /// Nur Optik: ohne Grafikkarte (Tests) entsteht nichts, die Physik kennt nichts davon.
    /// </summary>
    public class Landschaft : MonoBehaviour
    {
        public static Landschaft Aktuell;
        public static bool Moeglich => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        public const float Asphaltrand = 1.5f, HausHoehe = 9f;

        public int baeume, buesche, steine, sichtbar, aufrufe, dreiecke; public float giZeit;
        int res; float2 ecke; float groesse, zelle;
        Texture2D karteT, gi0T, gi1T;
        NativeArray<float4> gi0, gi1; NativeArray<float4> karte;

        class Art { public Mesh[] netz; public Material[] mat; public float von, bis; }
        class Gruppe { public Art art; public Matrix4x4[] m; public Bounds b; }
        readonly List<Gruppe> gruppen = new List<Gruppe>();
        Material halmMat; GraphicsBuffer halmIdx; readonly Plane[] ebenen = new Plane[6];
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public static Texture2D Bild(string n) => Resources.Load<Texture2D>("Natur/" + n);

        // ======================= Material =======================
        public static Material Mat(string shader, string name)
        {
            if (mats.TryGetValue(name, out var m) && m) return m;
            var r = Resources.Load<Material>("ShaderRefs/" + shader);
            m = r ? new Material(r) : new Material(Shader.Find("Standard"));
            m.name = name; m.enableInstancing = true;
            return mats[name] = m;
        }
        public static Material Boden(bool kies, Color ton)
        {
            var m = Mat("Boden", kies ? "Kies" : "Wiese" + ton);
            foreach (var (p, t) in new[] { ("_Wiese", "Wiese"), ("_Wald", "Waldboden"), ("_Fels", "Fels"), ("_Kies", "Kies") }) { m.SetTexture(p + "A", Bild(t + "_a")); m.SetTexture(p + "N", Bild(t + "_n")); }
            m.SetFloat("_Kies", kies ? 1 : 0); m.SetColor("_Ton", ton);
            return m;
        }
        /// <summary>aussen: Lage der Mauer auf dem Oval (mit Vorzeichen); dort liegt die weisse Linie am Mauerfuss. 0 = Linie am Fahrbahnrand.</summary>
        /// <summary>Lackfarben der Curbs, je Strecke ein Paar.</summary>
        static readonly (Color a, Color b)[] CurbFarben = { (new Color(0.74f, 0.17f, 0.15f), new Color(0.89f, 0.88f, 0.86f)), (new Color(0.12f, 0.30f, 0.62f), new Color(0.89f, 0.88f, 0.86f)), (new Color(0.74f, 0.17f, 0.15f), new Color(0.90f, 0.72f, 0.16f)), (new Color(0.13f, 0.44f, 0.27f), new Color(0.89f, 0.88f, 0.86f)) };
        public static Material Strasse(int art, float halb, float aussen = 0, int farben = 0)
        {
            var m = Mat("Strasse", "Strasse" + art + "_" + halb + "_" + aussen + "_" + farben); m.SetFloat("_Aussen", aussen); string t = art < 2 ? "Asphalt" : "Beton";
            m.SetTexture("_A", Bild(t + "_a")); m.SetTexture("_N", Bild(t + "_n")); m.SetFloat("_Art", art); m.SetFloat("_Halb", halb);
            if (art == 2) { var f = CurbFarben[farben % CurbFarben.Length]; m.SetColor("_F1", f.a); m.SetColor("_F2", f.b); }
            return m;
        }

        // ======================= Aufbau =======================
        public static void Build(Track t, Terrain ter)
        {
            Aktuell = null;
            if (!Moeglich) return;
            var l = t.root.AddComponent<Landschaft>();
            Aktuell = l;
            l.Karte(t, ter);
            l.Pflanzen(t);
            l.Licht();
        }

        void OnDestroy()
        {
            foreach (var x in new Object[] { karteT, gi0T, gi1T, halmMat }) if (x) Destroy(x);
            if (gi0.IsCreated) gi0.Dispose(); if (gi1.IsCreated) gi1.Dispose(); if (karte.IsCreated) karte.Dispose(); if (nah.IsCreated) nah.Dispose();
            halmIdx?.Dispose();
            if (Aktuell == this) Aktuell = null;
        }

        static float Rand01(Random r) => (float)r.NextDouble();

        /// <summary>Karte: Bodenhoehe, Abstand zum Asphalt, bebaut/Kies, Baumbestand.</summary>
        void Karte(Track t, Terrain ter)
        {

            var mn = new float2(1e9f, 1e9f); var mx = -mn;
            var pkt = new NativeArray<float4>(t.N, Allocator.TempJob); var recht = new NativeArray<float3>(t.N, Allocator.TempJob); var wand = new NativeArray<float4>(t.N, Allocator.TempJob);
            for (int i = 0; i < t.N; i++)
            {
                var c = t.center[i]; mn = math.min(mn, new float2(c.x, c.z)); mx = math.max(mx, new float2(c.x, c.z));
                bool haus = !t.def.frei && Mathf.Abs(t.Delta(0, i)) < 72;
                pkt[i] = new float4(c.x, c.y, c.z, haus ? 1 : 0); recht[i] = new float3(t.right[i].x, t.right[i].z, t.tan[i]);
                wand[i] = new float4(t.wall[0][i], t.wall[1][i], t.gravel[0][i] || t.Wandseite == 0 ? 1 : 0, t.gravel[1][i] || t.Wandseite == 1 ? 1 : 0);      // z, w: dort waechst nichts
            }
            groesse = math.cmax(mx - mn) + 560; ecke = (mn + mx) * 0.5f - groesse * 0.5f;
            lang = t.N > 4000; res = lang ? 1024 : Grafik.Stufe >= 2 ? 512 : 384; zelle = groesse / res;
            // lange Strecke: Punkte in Bloecke mit Umkreis, damit nicht jede Zelle alle Punkte prueft
            int bl = lang ? (t.N + Block - 1) / Block : 0; var bloecke = new NativeArray<float3>(bl, Allocator.TempJob); nah = new NativeArray<int>(lang ? res * res : 1, Allocator.Persistent);
            for (int b = 0; b < bl; b++)
            {
                int a = b * Block, e = Mathf.Min(t.N, a + Block); float2 m = pkt[(a + e) / 2].xz; float r = 0; for (int i = a; i < e; i++) r = math.max(r, math.distance(m, pkt[i].xz)); bloecke[b] = new float3(m, r);
            }
            var td = ter.terrainData; int hr = td.heightmapResolution; var h2 = td.GetHeights(0, 0, hr, hr);
            var hh = new NativeArray<float>(hr * hr, Allocator.TempJob);
            for (int z = 0; z < hr; z++) for (int x = 0; x < hr; x++) hh[z * hr + x] = h2[z, x];
            karte = new NativeArray<float4>(res * res, Allocator.Persistent);
            var tp = ter.transform.position;
            new KarteJob { bloecke = bloecke, nah = nah, rand = t.halfWidth + 2.5f, res = res, ecke = ecke, zelle = zelle, pkt = pkt, recht = recht, wand = wand, halb = t.halfWidth + Asphaltrand, hoehen = hh, hr = hr, tpos = tp, tsize = td.size, aus = karte }.Schedule(res, 8).Complete();
            if (t.def.frei)      // Stuntpark: Asphalt, keine Pflanzen
                for (int z = 0; z < res; z++) for (int x = 0; x < res; x++)
                    { float d = TrackBuilder.ZumPark(ecke.x + (x + 0.5f) * zelle, ecke.y + (z + 0.5f) * zelle); if (d < 12) { var k = karte[z * res + x]; if (d < 1) k.x = TrackBuilder.ParkHoehe; k.y = Mathf.Min(k.y, d < 1 ? -1 : d); k.z = 0.3f; karte[z * res + x] = k; } }
            StadtKarte(t);
            bloecke.Dispose(); pkt.Dispose(); recht.Dispose(); wand.Dispose(); hh.Dispose();
        }
        /// <summary>Haeuser (y = 1000 + Hoehe), Parks und Tunnel eintragen; an Bruecken waechst nichts.</summary>
        void StadtKarte(Track t)
        {
            void Rechteck(Rect r, System.Func<float4, float4> f)
            {
                int x0 = Mathf.Max(0, Mathf.CeilToInt((r.xMin - ecke.x) / zelle - 0.5f)), x1 = Mathf.Min(res - 1, Mathf.FloorToInt((r.xMax - ecke.x) / zelle - 0.5f)), z0 = Mathf.Max(0, Mathf.CeilToInt((r.yMin - ecke.y) / zelle - 0.5f)), z1 = Mathf.Min(res - 1, Mathf.FloorToInt((r.yMax - ecke.y) / zelle - 0.5f));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) karte[z * res + x] = f(karte[z * res + x]);
            }
            foreach (var s in TrackBuilder.Sperren) Rechteck(new Rect(s.x - s.z, s.y - s.z, s.z * 2, s.z * 2), k => { k.z = Mathf.Max(k.z, 0.3f); return k; });
            foreach (var h in TrackBuilder.Kloetze) Rechteck(h.r, k => { k.y = 1000 + h.h; k.z = 1; return k; });
            if (t.def.stadt) for (int i = 0; i < Stadtplan.NX; i++) for (int j = 0; j < Stadtplan.NZ; j++) if (Stadtplan.Was(i, j) == Stadtplan.Art.Park) { var b = Stadtplan.Block(i, j); Rechteck(new Rect(b.x + 5, b.y + 5, b.width - 10, b.height - 10), k => new float4(Stadtplan.H + Stadtplan.Stufe, 15, 0, 0)); }
            for (int i = TrackBuilder.Tunnel.x; i < TrackBuilder.Tunnel.y; i += 2) { var c = t.center[t.Wrap(i)]; Rechteck(new Rect(c.x - 11, c.z - 11, 22, 22), k => { k.y = 1007; k.z = 1; return k; }); }
        }

        const int Block = 64; bool lang; NativeArray<int> nah;

        [BurstCompile]
        struct KarteJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> bloecke; [NativeDisableParallelForRestriction] public NativeArray<int> nah; public float rand;
            public int res, hr; public float2 ecke; public float zelle, halb; public float3 tpos, tsize;
            [ReadOnly] public NativeArray<float4> pkt, wand; [ReadOnly] public NativeArray<float3> recht; [ReadOnly] public NativeArray<float> hoehen;
            [NativeDisableParallelForRestriction] public NativeArray<float4> aus;
            public void Execute(int z)
            {
                int vor = 0;
                for (int x = 0; x < res; x++)
                {
                    float2 p = ecke + (new float2(x, z) + 0.5f) * zelle; float best = 1e9f; int bi = 0;
                    if (bloecke.Length > 0)
                    {
                        bi = vor; best = math.distancesq(p, pkt[bi].xz);
                        for (int b = 0; b < bloecke.Length; b++)
                        {
                            float u0 = math.distance(p, bloecke[b].xy) - bloecke[b].z; if (u0 > 0 && u0 * u0 >= best) continue;
                            for (int i = b * Block; i < math.min(pkt.Length, (b + 1) * Block); i += 4) { float d = math.distancesq(p, pkt[i].xz); if (d < best) { best = d; bi = i; } }
                        }
                    }
                    else for (int i = 0; i < pkt.Length; i += 4) { float d = math.distancesq(p, pkt[i].xz); if (d < best) { best = d; bi = i; } }
                    for (int k = -4; k <= 4; k++) { int i = (bi + k + pkt.Length) % pkt.Length; float d = math.distancesq(p, pkt[i].xz); if (d < best) { best = d; bi = i; } }
                    float dist = math.sqrt(best); float2 r = p - pkt[bi].xz; float quer = math.dot(r, recht[bi].xy); bool rechts = quer > 0;
                    if (bloecke.Length > 0) { nah[z * res + x] = bi; vor = bi; }
                    float w = rechts ? wand[bi].y : wand[bi].x, g = rechts ? wand[bi].w : wand[bi].z;
                    float2 u = math.saturate((p - tpos.xz) / tsize.xz) * (hr - 1.001f); int2 q = (int2)u; float2 f = u - q;
                    float h = math.lerp(math.lerp(hoehen[q.y * hr + q.x], hoehen[q.y * hr + q.x + 1], f.x), math.lerp(hoehen[(q.y + 1) * hr + q.x], hoehen[(q.y + 1) * hr + q.x + 1], f.x), f.y) * tsize.y + tpos.y;
                    float kante = dist - halb, frei = 0;
                    if (dist < w + 1.5f) { float s = math.saturate(kante / math.max(1, w + 1.5f - halb)); h = pkt[bi].y - recht[bi].z * math.clamp(quer, -rand, rand) - 0.05f - math.step(0, kante) * (0.04f + 0.12f * s); frei = g; }
                    else if (pkt[bi].w > 0.5f && dist < w + 30) frei = 1;
                    aus[z * res + x] = new float4(h, kante, frei, 0);
                }
            }
        }

        float4 Lies(NativeArray<float4> a, float x, float z)
        {
            float2 u = math.clamp((new float2(x, z) - ecke) / zelle - 0.5f, 0, res - 1.001f); int2 q = (int2)u; float2 f = u - q;
            return math.lerp(math.lerp(a[q.y * res + q.x], a[q.y * res + q.x + 1], f.x), math.lerp(a[(q.y + 1) * res + q.x], a[(q.y + 1) * res + q.x + 1], f.x), f.y);
        }

        // ======================= Bepflanzung =======================
        void Pflanzen(Track t)
        {
            var set = Resources.Load<NaturSet>("Natur/NaturSet"); if (!set) return;
            Material Pf(string tex, Color c, float durch, string name)
            {
                var m = Mat("Pflanze", "Pf" + name); m.SetTexture("_MainTex", Bild2(tex)); m.SetColor("_Color", c); m.SetFloat("_Durch", durch); return m;
            }
            var arten = new Dictionary<string, Art>();
            Art A(string n, Color c, float von, float bis, float durch = 0.45f)
            {
                var ms = new List<Mesh>(); var mm = new List<Material>();
                foreach (var te in set.teile)
                {
                    if (te.art != n) continue;
                    ms.Add(te.mesh);
                    if (te.textur == "Stein") { var m = Mat("Bau", "Stein"); m.SetTexture("_MainTex", Bild2("Stein_a")); m.SetTexture("_N", Bild2("Stein_n")); m.SetFloat("_Relief", 1); m.SetFloat("_Glossiness", 0.2f); m.SetColor("_Color", new Color(0.72f, 0.72f, 0.70f)); mm.Add(m); }
                    else if (te.textur.StartsWith("Stamm")) mm.Add(Pf(te.textur + "_a", Color.white, 0, te.textur));
                    else
                    {
                        var pf = Pf(te.textur + "_a", c, durch, te.textur + n); var b = te.mesh.bounds; bool rund = n == "Birke" || n == "Buche" || n == "NahC" || n == "Busch"; float hh = b.size.y;
                        pf.SetVector("_Krone", new Vector4(Mathf.Min(b.extents.x, b.extents.z), b.min.y + hh * (n == "Busch" ? -0.3f : rund ? 0.22f : n == "Kiefer" || n == "Hochkiefer" ? 0.35f : 0.08f), b.max.y, rund ? 0 : 1)); mm.Add(pf);
                    }
                }
                return arten[n] = new Art { netz = ms.ToArray(), mat = mm.ToArray(), von = von, bis = bis };
            }
            Color nadel = new Color(1.45f, 1.5f, 1.25f), laub = new Color(0.62f, 1.02f, 0.62f);
            A("Laerche", nadel, 0.6f, 0.85f); A("Kiefer", nadel, 0.6f, 0.85f); A("Zeder", nadel * 0.9f, 0.55f, 0.85f); A("Fichte", nadel, 0.55f, 0.9f); A("Hochkiefer", nadel * 1.2f, 0.5f, 0.7f); A("Tanne", nadel, 0.6f, 1f);
            A("Birke", laub, 0.55f, 0.8f, 0.45f); A("Buche", new Color(0.46f, 0.88f, 0.6f), 0.5f, 0.75f, 0.45f); A("NahA", nadel * 1.1f, 0.6f, 0.85f); A("NahB", nadel * 1.1f, 0.7f, 1f); A("NahC", new Color(0.75f, 1.55f, 0.8f), 1f, 1.5f, 0.45f);
            A("Jungtanne", nadel, 0.5f, 1.1f); A("Setzling", nadel, 0.6f, 1.2f); A("Busch", new Color(1.3f, 1.35f, 1.1f), 0.45f, 1f, 0.6f);
            for (int i = 1; i <= 6; i++) A("Stein" + i, Color.white, 0.35f, 1.5f);
            // Waldbilder: jede Parzelle hat eine Mischung aus wenigen Arten (natuerlicher und weniger Zeichenaufrufe)
            string[][] bild = { new[] { "Fichte", "Zeder", "NahA" }, new[] { "Kiefer", "Hochkiefer", "NahB" }, new[] { "Birke", "Fichte", "NahC" }, new[] { "Buche", "Birke", "Zeder" }, new[] { "Tanne", "Laerche", "NahA" } };
            var rnd = new Random(StabilerHash(t.def.id));
            float ox = Rand01(rnd) * 100, oz = Rand01(rnd) * 100;
            const float Parzelle = 240f; int pn = Mathf.CeilToInt(groesse / Parzelle);
            var sammeln = new Dictionary<(int, string), List<Matrix4x4>>();
            void Setzen(string art, float x, float z, float versenkt, bool kippen)
            {
                var a = arten[art]; float s = Mathf.Lerp(a.von * 0.82f, a.bis * 1.12f, Mathf.Pow(Rand01(rnd), 1.25f)); float y = Lies(karte, x, z).x;
                var q = kippen ? Quaternion.Euler(Rand01(rnd) * 40 - 20, Rand01(rnd) * 360, Rand01(rnd) * 40 - 20) : Quaternion.Euler(Rand01(rnd) * 3 - 1.5f, Rand01(rnd) * 360, Rand01(rnd) * 3 - 1.5f);
                var key = ((int)((z - ecke.y) / Parzelle) * pn + (int)((x - ecke.x) / Parzelle), art);
                if (!sammeln.TryGetValue(key, out var l)) sammeln[key] = l = new List<Matrix4x4>();
                l.Add(Matrix4x4.TRS(new Vector3(x, y - versenkt * s, z), q, new Vector3(s, s * (0.86f + 0.30f * Rand01(rnd)), s)));
            }
            float forst = t.def.forest;
            void Bestand(float x, float z, float rad, float menge)
            {
                int r = Mathf.CeilToInt(rad / zelle), cx = (int)((x - ecke.x) / zelle), cz = (int)((z - ecke.y) / zelle);
                for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++)
                    {
                        int a = cx + i, b = cz + j; if (a < 0 || b < 0 || a >= res || b >= res) continue;
                        float d = Mathf.Sqrt(i * i + j * j) * zelle; if (d > rad) continue;
                        var k = karte[b * res + a]; k.w = Mathf.Min(1, k.w + menge * (1 - d / rad)); karte[b * res + a] = k;
                    }
            }
            for (float gz = ecke.y + 4; gz < ecke.y + groesse - 8; gz += 6.4f)
                for (float gx = ecke.x + 4; gx < ecke.x + groesse - 8; gx += 6.4f)
                {
                    float x = gx + (Rand01(rnd) - 0.5f) * 5.6f, z = gz + (Rand01(rnd) - 0.5f) * 5.6f; float wurf = Rand01(rnd), wahl = Rand01(rnd);
                    var k = Lies(karte, x, z);
                    if (k.z > 0.02f || lang && k.y > 210) continue;
                    // Abstand hinter der Mauer: die Mauer steht 14 (Wiese) bis 30 m (Kies) neben dem Asphalt, oder naeher
                    float hinter = HinterMauer(t, x, z);
                    if (hinter < 5) continue;
                    float dichte = Mathf.PerlinNoise(x * 0.0065f + ox, z * 0.0065f + oz) * 0.75f + Mathf.PerlinNoise(x * 0.021f + oz, z * 0.021f + ox) * 0.25f;
                    float wald = Mathf.InverseLerp(0.86f - forst * 0.62f, 1.02f - forst * 0.62f, dichte) * Mathf.InverseLerp(300, 150, k.y) * Mathf.Lerp(0.55f, 1, Mathf.InverseLerp(5, 16, hinter));
                    var typ = bild[(StabilerHash((int)((x - ecke.x) / Parzelle) + ":" + (int)((z - ecke.y) / Parzelle)) & 0x7fffffff) % bild.Length];
                    if (wurf < wald * 0.62f)
                    {
                        string art = wahl < 0.45f ? typ[0] : wahl < 0.8f ? typ[1] : typ[2];
                        if (hinter < 18 && wahl < 0.35f) art = wahl < 0.15f ? "Jungtanne" : typ[2];
                        Setzen(art, x, z, 0.35f, false); Bestand(x, z, 4.6f, 0.75f); baeume++;
                    }
                    else if (wurf > 1 - 0.05f - 0.16f * wald - (hinter < 16 ? 0.14f * wald : 0)) { Setzen(wahl < 0.6f ? "Busch" : wahl < 0.85f ? "Jungtanne" : "Setzling", x, z, 0.06f, false); Bestand(x, z, 2.2f, 0.2f); buesche++; }
                    else if (wurf > 0.72f && wurf < 0.735f)
                    {
                        int n = 1 + (int)(wahl * 5);
                        for (int s = 0; s < n; s++) { Setzen("Stein" + (1 + ((StabilerHash((int)((x - ecke.x) / Parzelle) + "s" + (int)((z - ecke.y) / Parzelle)) & 0xffff) + s % 2) % 6), x + (Rand01(rnd) - 0.5f) * 4, z + (Rand01(rnd) - 0.5f) * 4, 0.12f, true); steine++; }
                    }
                }
            if (t.def.stadt) { int nr = 0; foreach (var b in TrackBuilder.Stadtbaeume) { Setzen(nr++ % 4 == 0 ? "Buche" : "Birke", b.x, b.z, 0, false); Bestand(b.x, b.z, 4.6f, 0.6f); baeume++; } }
            foreach (var kv in sammeln)
            {
                var a = arten[kv.Key.Item2]; var l = kv.Value;
                for (int i = l.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); }     // gemischt: Teilmengen bleiben gleichmaessig verteilt
                var b = new Bounds(l[0].GetPosition(), Vector3.zero); float r = 0;
                foreach (var n in a.netz) r = Mathf.Max(r, n.bounds.extents.magnitude + n.bounds.center.magnitude);
                foreach (var m in l) b.Encapsulate(m.GetPosition());
                b.Expand(r * 2 * a.bis);
                gruppen.Add(new Gruppe { art = a, m = l.ToArray(), b = b });
            }
            halmMat = new Material(Resources.Load<Material>("ShaderRefs/Halm"));
        }
        static readonly Dictionary<string, Texture2D> bilder2 = new Dictionary<string, Texture2D>();
        static Texture2D Bild2(string n) { if (!bilder2.TryGetValue(n, out var t) || !t) bilder2[n] = t = Resources.Load<PflanzenBilder>("Natur/PflanzenBilder")?.Get(n); return t; }
        static int StabilerHash(string s) { unchecked { int h = 17; foreach (char c in s) h = h * 31 + c; return h; } }

        int letzter = -1;
        float HinterMauer(Track t, float x, float z)
        {
            var p = new Vector3(x, 0, z); float best = 1e9f; int bi = 0;
            int von = 0, bis = t.N;
            if (lang) { int cx = Mathf.Clamp((int)((x - ecke.x) / zelle), 0, res - 1), cz = Mathf.Clamp((int)((z - ecke.y) / zelle), 0, res - 1); von = Mathf.Max(0, nah[cz * res + cx] - 12); bis = Mathf.Min(t.N, von + 25); }
            for (int i = von; i < bis; i += lang ? 3 : 6) { float dx = t.center[i].x - x, dz = t.center[i].z - z, d = dx * dx + dz * dz; if (d < best) { best = d; bi = i; } }
            letzter = bi; float lat = (x - t.center[bi].x) * t.right[bi].x + (z - t.center[bi].z) * t.right[bi].z; int s = lat < 0 ? 0 : 1;
            float w = 0; for (int k = -8; k <= 8; k += 4) w = Mathf.Max(w, t.wall[s][t.Wrap(bi + k)]);
            return Mathf.Sqrt(best) - w;
        }

        // ======================= Globale Beleuchtung =======================
        void Licht()
        {
            float t0 = Time.realtimeSinceStartup; int n = res * res;
            var sonne = new NativeArray<float>(n, Allocator.TempJob); var strahl = new NativeArray<float3>(n, Allocator.TempJob); var strahlOben = new NativeArray<float3>(n, Allocator.TempJob);
            gi0 = new NativeArray<float4>(n, Allocator.Persistent); gi1 = new NativeArray<float4>(n, Allocator.Persistent);
            float3 zurSonne = Umwelt.ZurSonne, himmel = Umwelt.V(Umwelt.Himmel), farbe = Umwelt.V(Umwelt.SonneFarbe);
            new SonneJob { res = res, zelle = zelle, karte = karte, richtung = zurSonne, aus = sonne }.Schedule(res, 8).Complete();
            for (int i = 0; i < n; i++) gi0[i] = new float4(0, 0, 0, 1);
            for (int lauf = 0; lauf < 2; lauf++)       // erster und zweiter Rueckwurf
            {
                new StrahlJob { karte = karte, sonne = sonne, gi0 = gi0, himmel = himmel, farbe = farbe * zurSonne.y, boden = strahl, oben = strahlOben }.Schedule(n, 2048).Complete();
                var a = new NativeArray<float4>(n, Allocator.TempJob);
                new SammelJob { res = res, zelle = zelle, karte = karte, boden = strahl, oben = strahlOben, sonne = sonne, aus0 = a, aus1 = gi1 }.Schedule(res, 4).Complete();
                gi0.CopyFrom(a); a.Dispose();
            }
            if (Umwelt.Nacht) Flutlicht();
            sonne.Dispose(); strahl.Dispose(); strahlOben.Dispose();
            karteT = Tex(karte); gi0T = Tex(gi0); gi1T = Tex(gi1);
            Shader.SetGlobalTexture("_GTKarte", karteT); Shader.SetGlobalTexture("_GTGI0", gi0T); Shader.SetGlobalTexture("_GTGI1", gi1T);
            Shader.SetGlobalVector("_GTMap", new Vector4(ecke.x, ecke.y, 1 / groesse, 1 / groesse));
            giZeit = Time.realtimeSinceStartup - t0;
        }
        /// <summary>Lichtteppich der Masten in die Karte rechnen: kostet beim Fahren nichts, Autos lesen ihn ueber Hier().</summary>
        void Flutlicht()
        {
            const float Rad = 34f;
            foreach (var m in Lichtanlage.Masten)
            {
                int r = Mathf.CeilToInt(Rad / zelle), cx = (int)((m.ziel.x - ecke.x) / zelle), cz = (int)((m.ziel.z - ecke.y) / zelle);
                for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++)
                    {
                        int a = cx + i, b = cz + j; if (a < 0 || b < 0 || a >= res || b >= res) continue;
                        float d = math.distance(ecke + (new float2(a, b) + 0.5f) * zelle, new float2(m.ziel.x, m.ziel.z)) / Rad; if (d >= 1) continue;
                        float e = (1 - d * d); e *= e * 0.62f; var g = gi0[b * res + a]; g.xyz += new float3(1f, 0.93f, 0.78f) * e; g.xyz = math.min(g.xyz, 1.3f); gi0[b * res + a] = g;
                        var u = gi1[b * res + a]; u.xyz += new float3(0.07f, 0.068f, 0.055f) * e; gi1[b * res + a] = u;
                    }
            }
        }
        Texture2D Tex(NativeArray<float4> a)
        {
            var t = new Texture2D(res, res, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            new HalbJob { a = a, d = t.GetRawTextureData<half4>() }.Schedule(a.Length, 8192).Complete();
            t.Apply(false, true); return t;
        }

        [BurstCompile]
        struct HalbJob : IJobParallelFor { [ReadOnly] public NativeArray<float4> a; [WriteOnly] public NativeArray<half4> d; public void Execute(int i) => d[i] = (half4)a[i]; }

        const float KronenHoehe = 15f;
        /// <summary>Hindernis ueber dem Boden (Hoehe) und wie viel es verdeckt (0..1).</summary>
        static void Hindernis(float4 k, out float hoch, out float dicht)
        {
            bool haus = k.z > 0.5f && k.y > 16; dicht = haus ? 1 : k.w * 0.8f; hoch = haus ? (k.y > 900 ? k.y - 1000 : HausHoehe) : KronenHoehe * math.smoothstep(0.05f, 0.5f, k.w);
        }

        [BurstCompile]
        struct SonneJob : IJobParallelFor
        {
            public int res; public float zelle; public float3 richtung; [ReadOnly] public NativeArray<float4> karte; [NativeDisableParallelForRestriction] public NativeArray<float> aus;
            public void Execute(int z)
            {
                float2 d = math.normalize(richtung.xz); float steig = richtung.y / math.length(richtung.xz);
                for (int x = 0; x < res; x++)
                {
                    float h0 = karte[z * res + x].x + 0.3f, tr = 1;
                    for (int s = 1; s < 60 && tr > 0.03f; s++)
                    {
                        float w = s * 0.7f; int2 q = (int2)math.round(new float2(x, z) + d * w); if (math.any(q < 0) || math.any(q >= res)) break;
                        var k = karte[q.y * res + q.x]; float strahl = h0 + w * zelle * steig - k.x; if (w * zelle * steig > 90) break;
                        if (strahl < 0) { tr = 0; break; }
                        Hindernis(k, out float hoch, out float dicht); if (strahl < hoch) tr *= 1 - dicht * 0.55f;
                    }
                    aus[z * res + x] = tr;
                }
            }
        }
        [BurstCompile]
        struct StrahlJob : IJobParallelFor
        {
            public float3 himmel, farbe; [ReadOnly] public NativeArray<float4> karte, gi0; [ReadOnly] public NativeArray<float> sonne; [WriteOnly] public NativeArray<float3> boden, oben;
            public void Execute(int i)
            {
                var k = karte[i]; float3 wiese = new float3(0.055f, 0.105f, 0.025f);
                float3 al = k.y < 0 ? new float3(0.07f, 0.07f, 0.075f) : k.z > 0.5f ? new float3(0.36f, 0.31f, 0.24f) : math.lerp(wiese, new float3(0.075f, 0.052f, 0.03f), math.saturate(k.w * 1.5f));
                float3 e = farbe * sonne[i] + himmel * gi0[i].w + gi0[i].xyz;
                boden[i] = al * e;
                oben[i] = (k.z > 0.5f ? new float3(0.6f, 0.6f, 0.57f) : new float3(0.05f, 0.09f, 0.03f)) * (farbe * 0.6f + himmel * 0.6f);
            }
        }
        [BurstCompile]
        struct SammelJob : IJobParallelFor
        {
            public int res; public float zelle; [ReadOnly] public NativeArray<float4> karte; [ReadOnly] public NativeArray<float3> boden, oben; [ReadOnly] public NativeArray<float> sonne;
            [NativeDisableParallelForRestriction] public NativeArray<float4> aus0, aus1;
            public void Execute(int z)
            {
                const int Ri = 12, Sch = 11;
                for (int x = 0; x < res; x++)
                {
                    float h0 = karte[z * res + x].x + 0.4f; float frei = 0; float3 rueck = 0, unten = boden[z * res + x] * 1.5f; float gew = 1.5f;
                    for (int a = 0; a < Ri; a++)
                    {
                        math.sincos((a + ((x * 7 + z * 13) % 5) * 0.2f) * (2 * math.PI / Ri), out float si, out float co);
                        float offen = 1, horiz = 0;            // Anteil des Himmels in dieser Richtung, bisheriger Horizont sin²
                        for (int s = 1; s <= Sch; s++)
                        {
                            float w = 0.4f + s * (0.75f + 0.11f * s); int2 q = (int2)math.round(new float2(x + co * w, z + si * w)); if (math.any(q < 0) || math.any(q >= res)) break;
                            int j = q.y * res + q.x; var k = karte[j]; float d = w * zelle; Hindernis(k, out float hoch, out float dicht);
                            float gr = math.max(0, k.x - h0), sb = gr * gr / (gr * gr + d * d), tp = math.max(0, k.x + hoch - h0), st = tp * tp / (tp * tp + d * d);
                            if (sb > horiz) { float neu = (sb - horiz) * offen; rueck += neu * boden[j]; frei += neu; horiz = sb; }
                            if (st > horiz && dicht > 0.02f) { float neu = (st - horiz) * offen * dicht; rueck += neu * oben[j]; frei += neu; horiz = math.lerp(horiz, st, dicht); }
                            float g = 1 / (1 + d * 0.25f); unten += boden[j] * g; gew += g;
                        }
                    }
                    aus0[z * res + x] = new float4(rueck / Ri * 1.6f, math.saturate(1 - frei / Ri)); aus1[z * res + x] = new float4(unten / gew, sonne[z * res + x]);
                }
            }
        }

        /// <summary>Licht am Ort des Autos: r = Karte0, u = Karte1.</summary>
        public void Hier(Vector3 p, out float4 a, out float4 b) { a = Lies(gi0, p.x, p.z); b = Lies(gi1, p.x, p.z); }

        /// <summary>Baumbestand 0..1.</summary>
        public float Wald(Vector3 p) => Lies(karte, p.x, p.z).w;

        /// <summary>Kennzahlen fuer den Grafiktest.</summary>
        public string Pruefen(out bool ok)
        {
            float mnV = 9, mxV = 0, mxR = 0, sS = 0; bool nan = false;
            for (int i = 0; i < gi0.Length; i++) { var a = gi0[i]; mnV = math.min(mnV, a.w); mxV = math.max(mxV, a.w); mxR = math.max(mxR, math.cmax(a.xyz)); sS += gi1[i].w; nan |= math.any(math.isnan(a)) || math.any(math.isnan(gi1[i])); }
            sS /= gi0.Length; ok = !nan && mnV < 0.75f && mxV > 0.9f && mxR > 0.01f && mxR < 1 && sS > 0.3f && sS < 0.99f && baeume > 300;
            return $"{baeume} Baeume, {buesche} Buesche, {steine} Steine in {gruppen.Count} Gruppen; Beleuchtung {giZeit * 1000:0} ms, Himmel {mnV:0.00}-{mxV:0.00}, Rueckwurf max {mxR:0.00}, Sonne {sS:0.00}";
        }

        /// <summary>Baeume im Umkreis in die Sonnenkarte der Lichtstrahlen zeichnen.</summary>
        public void ZeichneSonnenkarte(CommandBuffer cb, Material m, Vector3 mitte, float umkreis, Dictionary<Texture, MaterialPropertyBlock> bloecke, int teil, int teile)
        {
            float anteil = Grafik.Stufe == 1 ? 0.7f : 1f;
            for (int gi = teil; gi < gruppen.Count; gi += teile)
            {
                var g = gruppen[gi];
                if (g.art.netz[0].bounds.size.y < 7 || g.b.SqrDistance(mitte) > umkreis * umkreis) continue;
                int n = Mathf.Clamp(Mathf.RoundToInt(g.m.Length * anteil), 1, 1023);
                for (int k = 0; k < g.art.netz.Length; k++)
                {
                    var t = g.art.mat[k].mainTexture; if (!t) continue;
                    if (!bloecke.TryGetValue(t, out var b)) { b = new MaterialPropertyBlock(); b.SetTexture("_MainTex", t); bloecke[t] = b; }
                    cb.DrawMeshInstanced(g.art.netz[k], 0, m, 0, g.m, n, b);
                }
            }
        }

        Dictionary<(int, int), List<Vector4>> staemme;
        /// <summary>Baumstaemme (x, y, z, Radius) im Umkreis; das Verzeichnis entsteht beim ersten Aufruf.</summary>
        public void Staemme(Vector3 p, float r, List<Vector4> aus)
        {
            const float Z = 25f;
            if (staemme == null)
            {
                staemme = new Dictionary<(int, int), List<Vector4>>();
                foreach (var g in gruppen)
                {
                    if (g.art.netz[0].bounds.size.y < 7) continue;
                    foreach (var m in g.m) { var o = m.GetPosition(); var k = (Mathf.FloorToInt(o.x / Z), Mathf.FloorToInt(o.z / Z)); if (!staemme.TryGetValue(k, out var l)) staemme[k] = l = new List<Vector4>(); l.Add(new Vector4(o.x, o.y, o.z, 0.38f * m.lossyScale.x)); }
                }
            }
            aus.Clear(); int cx = Mathf.FloorToInt(p.x / Z), cz = Mathf.FloorToInt(p.z / Z), n = Mathf.CeilToInt(r / Z);
            for (int a = -n; a <= n; a++) for (int b = -n; b <= n; b++) if (staemme.TryGetValue((cx + a, cz + b), out var l)) foreach (var s in l) if ((s.x - p.x) * (s.x - p.x) + (s.z - p.z) * (s.z - p.z) < r * r) aus.Add(s);
        }

        // ======================= Zeichnen =======================
        void LateUpdate()
        {
            var c = Camera.main; if (!c || !c.enabled || gruppen.Count == 0) return;
            int st = Grafik.Stufe; Vector3 cp = c.transform.position; var pl = ebenen; GeometryUtility.CalculateFrustumPlanes(c, pl);
            float weit = st switch { 0 => 380, 1 => 700, 2 => 1600, _ => 2600 }, anteil = st switch { 0 => 0.45f, 1 => 0.7f, _ => 1f }, schatten = QualitySettings.shadowDistance + 25; sichtbar = aufrufe = dreiecke = 0;
            foreach (var g in gruppen)
            {
                float d = Mathf.Sqrt(g.b.SqrDistance(cp)); bool klein = g.art.bis <= 1.5f && g.art.netz[0].bounds.size.y < 7;
                if (d > (klein ? weit * 0.3f : weit)) continue;
                bool wirft = d < schatten && st > 0, sicht = GeometryUtility.TestPlanesAABB(pl, g.b);
                if (!sicht && !wirft) continue;
                int n = Mathf.Max(1, Mathf.RoundToInt(g.m.Length * (d < 60 ? Mathf.Max(anteil, 0.75f) : anteil))); sichtbar += n;
                for (int k = 0; k < g.art.netz.Length; k++)
                {
                    var rp = new RenderParams(g.art.mat[k]) { worldBounds = g.b, layer = 4, receiveShadows = true, shadowCastingMode = wirft ? ShadowCastingMode.On : ShadowCastingMode.Off, lightProbeUsage = LightProbeUsage.Off };
                    Graphics.RenderMeshInstanced(rp, g.art.netz[k], 0, g.m, n);
                    aufrufe += (n + 499) / 500; dreiecke += n * (int)(g.art.netz[k].GetIndexCount(0) / 3);
                }
            }
            if (st == 0) return;
            // Gras: Quadrat vor der Kamera
            int seite = st == 1 ? 54 : st == 2 ? 92 : 130, halme = st == 1 ? 10 : 14; float abst = st == 1 ? 0.62f : 0.55f, reich = seite * abst * 0.72f;
            if (halmIdx == null || halmIdx.count != halme * 9)
            {
                halmIdx?.Dispose(); halmIdx = new GraphicsBuffer(GraphicsBuffer.Target.Index, halme * 9, 2); var ix = new ushort[halme * 9]; int[] e = { 0, 2, 1, 1, 2, 3, 2, 4, 3 };
                for (int i = 0; i < ix.Length; i++) ix[i] = (ushort)(i / 9 * 5 + e[i % 9]);
                halmIdx.SetData(ix);
            }
            Vector3 v = c.transform.forward; v.y = 0; Vector3 mitte = cp + v.normalized * (seite * abst * 0.40f);
            halmMat.SetVector("_HalmMitte", mitte); halmMat.SetVector("_HalmMass", new Vector4(abst, seite, reich, halme));
            var rg = new RenderParams(halmMat) { worldBounds = new Bounds(mitte, new Vector3(seite * abst, 60, seite * abst)), layer = 4, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
            Graphics.RenderPrimitivesIndexed(rg, MeshTopology.Triangles, halmIdx, halme * 9, 0, seite * seite);
        }
    }
}
