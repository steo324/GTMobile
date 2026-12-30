using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GT
{
    /// <summary>
    /// Motorklang aus einzelnen Zuendungen: echte Zuendabstaende je Auspuffstrang, Resonanz in Kruemmer und Endrohr, Schalldaempfer.
    /// Wird je Bauart einmal im Hintergrund als Schleifen (8 Drehzahlen, mit und ohne Last) berechnet; beim Fahren liest CarAudio sie nur noch
    /// phasengleich aus und blendet dazwischen. Alles hier laeuft ohne Unity-Objekte auf Nebenthreads.
    /// </summary>
    public class Motorklang
    {
        public const int Rate = 44100, Stufen = 8;
        class Bau { public float[][] bank; public float[] rohr; public float end, hell, roh; }
        static readonly Dictionary<string, Bau> Arten = new Dictionary<string, Bau>
        {
            // Kreuzebene: beide Baenke zuenden ungleichmaessig -> Blubbern
            ["v8kreuz"] = new Bau { bank = new[] { new[] { 0f, 180, 270, 450 }, new[] { 90f, 360, 540, 630 } }, rohr = new[] { 1.05f, 1.15f }, end = 2.6f, hell = 2600, roh = .5f },
            ["v8flach"] = new Bau { bank = new[] { new[] { 0f, 180, 360, 540 }, new[] { 90f, 270, 450, 630 } }, rohr = new[] { .62f, .64f }, end = 1.3f, hell = 5200, roh = .32f },
            ["v10"] = new Bau { bank = new[] { new[] { 0f, 144, 288, 432, 576 }, new[] { 72f, 216, 360, 504, 648 } }, rohr = new[] { .45f, .46f }, end = .8f, hell = 7500, roh = .25f },
            ["v12"] = new Bau { bank = new[] { new[] { 0f, 120, 240, 360, 480, 600 }, new[] { 60f, 180, 300, 420, 540, 660 } }, rohr = new[] { .5f, .52f }, end = 1f, hell = 6800, roh = .2f },
            ["boxer"] = new Bau { bank = new[] { new[] { 0f, 240, 480 }, new[] { 120f, 360, 600 } }, rohr = new[] { .7f, .78f }, end = 1.1f, hell = 5600, roh = .42f },
            ["r6"] = new Bau { bank = new[] { new[] { 0f, 120, 240, 360, 480, 600 } }, rohr = new[] { .72f }, end = 1.7f, hell = 4200, roh = .3f },
            ["v6"] = new Bau { bank = new[] { new[] { 0f, 240, 480 }, new[] { 90f, 330, 570 } }, rohr = new[] { .5f, .52f }, end = 1.2f, hell = 4200, roh = .4f },
            ["r5"] = new Bau { bank = new[] { new[] { 0f, 144, 288, 432, 576 } }, rohr = new[] { .6f }, end = 1.8f, hell = 3200, roh = .42f },
            ["r4"] = new Bau { bank = new[] { new[] { 0f, 180, 360, 540 } }, rohr = new[] { .55f }, end = 2f, hell = 2900, roh = .45f },
        };

        static readonly HashSet<string> Boxer = new HashSet<string> { "Porsche992", "Boxer", "BoxerGT4", "Neckar" };
        static readonly HashSet<string> Kreuz = new HashSet<string> { "MuscleGT4", "Titan", "Kea", "Mamba", "Voltaro" };
        public static string ArtVon(CarSpec s) => s.strom ? null : s.cyl <= 4 ? "r4" : s.cyl == 5 ? "r5" : s.cyl >= 12 ? "v12" : s.cyl == 10 ? "v10"
            : s.cyl == 8 ? (s.cls == "muscle" || s.cls == "stock" || Kreuz.Contains(s.id) ? "v8kreuz" : "v8flach")
            : Boxer.Contains(s.id) ? "boxer" : s.cls == "hyper" || s.cls == "formel" || s.cls == "indy" ? "v6" : "r6";
        public static bool TurboVon(CarSpec s) => !s.strom && (s.cls == "hyper" && s.cyl == 6 || s.cls == "formel" && s.cyl == 6 || s.cls == "indy" || s.cls == "rallye" && s.kw > 230 || s.cls == "touren" && s.cyl == 4
            || s.info != null && s.info.IndexOf("turbo", StringComparison.OrdinalIgnoreCase) >= 0);

        // ---------- Aufnahmen ----------
        /// <summary>Welche Aufnahme zu welchem Auto: Datei, Zuendungen des Autos je Zuendung der Aufnahme, Anteil der Aufnahme an der Energie.</summary>
        static (string datei, float mal, float anteil) AufnahmeVon(CarSpec s, string art) => art switch
        {
            "boxer" => ("boxer", 1, .85f), "v8flach" => ("ferrari", 1, .8f), "v10" => ("ferrari", 10 / 8f, .6f), "v12" => ("ferrari", 12 / 8f, .6f),
            "v8kreuz" => s.cls == "muscle" ? ("v8", 1f, .5f) : ("ferrari", 1f, .4f),
            "v6" => ("formel", 1, .75f), "r6" => ("v6", 1, .8f), "r5" => ("v6", 5 / 6f, .6f), _ => ("v6", 4 / 6f, .6f)
        };
        volatile Tonlager.Motor auf; double mal; float antAuf, antSyn; float oben;

        // ---------- fertiger Satz ----------
        public float[] drehzahl = new float[Stufen];
        public float[][] zug = new float[Stufen][], schub = new float[Stufen][];     // je ganze Arbeitsspiele
        public int[] zyklen = new int[Stufen], proZyklus = new int[Stufen];
        public volatile bool fertig; public float ms;

        static readonly Dictionary<string, Motorklang> lager = new Dictionary<string, Motorklang>(); static readonly Dictionary<string, Tonlager.Motor> motoren = new Dictionary<string, Tonlager.Motor>(); static readonly SemaphoreSlim platz = new SemaphoreSlim(2);
        /// <summary>Satz holen; beim ersten Mal wird er im Hintergrund berechnet (bis dahin ist <see cref="fertig"/> falsch).</summary>
        public static Motorklang Hol(CarSpec s)
        {
            string art = ArtVon(s); if (art == null) return null; int max = (int)Math.Ceiling(s.limiter / 1000f) * 1000, leer = (int)(s.idle / 500f) * 500; var au = AufnahmeVon(s, art); string k = art + max + "_" + leer + au.datei;
            lock (lager)
            {
                if (lager.TryGetValue(k, out var m)) return m; m = new Motorklang { mal = au.mal, antAuf = (float)Math.Sqrt(au.anteil), antSyn = (float)Math.Sqrt(1 - au.anteil), oben = max }; lager[k] = m; var roh = Tonlager.Datei(au.datei);
                Task.Run(() => { platz.Wait(); try { lock (motoren) if (!motoren.TryGetValue(au.datei, out var q)) motoren[au.datei] = q = Tonlager.Lies(roh); m.auf = motoren[au.datei]; m.Rechne(Arten[art], Math.Max(600, leer), max * 1.02f); } catch (Exception e) { UnityEngine.Debug.LogException(e); } finally { platz.Release(); } }); return m;
            }
        }
        public static int Offen { get { lock (lager) { int n = 0; foreach (var m in lager.Values) if (!m.fertig) n++; return n; } } }
        public static int Bytes { get { lock (lager) { int n = 0; foreach (var m in lager.Values) if (m.fertig) for (int i = 0; i < Stufen; i++) n += (m.zug[i].Length + m.schub[i].Length) * 4; return n; } } }

        void Rechne(Bau b, float von, float bis)
        {
            var uhr = System.Diagnostics.Stopwatch.StartNew(); double q = 0; int nq = 0;
            for (int i = 0; i < Stufen; i++)
            {
                proZyklus[i] = (int)Math.Round(Rate * 120.0 / (von * Math.Pow(bis / von, i / (Stufen - 1.0)))); drehzahl[i] = Rate * 120f / proZyklus[i]; zyklen[i] = Math.Max(4, (int)(0.7f * Rate / proZyklus[i]));
                zug[i] = Schleife(b, i, 1f); schub[i] = Schleife(b, i, 0.04f); foreach (float x in zug[i]) q += x * x; nq += zug[i].Length;
            }
            float g = (float)(0.30 / Math.Sqrt(q / nq + 1e-9)); for (int i = 0; i < Stufen; i++) { for (int k = 0; k < zug[i].Length; k++) { zug[i][k] *= g; schub[i][k] *= g; } }
            ms = (float)uhr.Elapsed.TotalMilliseconds; fertig = true;
        }

        class Strang { public float[] w, amp; public float rohr, l, l2, nl; public float[] d = new float[8192], e = new float[8192]; public float[] alter = new float[8], st = new float[8]; public int n; }
        float[] Schleife(Bau bau, int stufe, float last)
        {
            int spz = proZyklus[stufe], ein = Math.Max(2, (int)(0.12f * Rate / spz)), blende = Math.Max(1, zyklen[stufe] / 4), len = zyklen[stufe] * spz, ueber = blende * spz; float rpm = drehzahl[stufe];
            uint seed = 7919; float Rnd() { seed = seed * 1664525u + 1013904223u; return seed / 2147483648f - 1f; }
            var str = new Strang[bau.bank.Length]; for (int i = 0; i < str.Length; i++) { str[i] = new Strang { w = bau.bank[i], amp = new float[bau.bank[i].Length], rohr = bau.rohr[i] }; for (int k = 0; k < str[i].amp.Length; k++) str[i].amp[k] = 1 + Rnd() * .07f; for (int k = 0; k < 8; k++) str[i].alter[k] = 1e9f; }
            const float c = 560f; float tau = Rate * (.0009f + .55f / Math.Max(900f, rpm)), anst = 1f / (Rate * .00012f * (1.8f - last)), fc = bau.hell * (.38f + .62f * last), a1 = 1 - (float)Math.Exp(-6.2832f * fc / Rate), a2 = Math.Min(1, a1 * 1.6f);
            float t1 = 0, t2 = 0, hx = 0, hp = 0, an = 0; int pos = 0; var aus = new float[len + ueber]; int start = -ein * spz;
            for (int s = start; s < len + ueber; s++)
            {
                int im = ((s % spz) + spz) % spz; float von = im * 720f / spz, bis = (im + 1) * 720f / spz, sum = 0; pos = (pos + 1) & 8191;
                foreach (var b in str)
                {
                    for (int k = 0; k < b.w.Length; k++) if (b.w[k] >= von && b.w[k] < bis) { b.alter[b.n] = 0; b.st[b.n] = b.amp[k] * (1 + Rnd() * .09f * (1.6f - last)) * (.28f + .72f * last); b.n = (b.n + 1) & 7; }
                    float e = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        float x = b.alter[k] / tau; if (x > 4) continue; b.alter[k]++; float y = x - 1.3f;
                        e += b.st[k] * (1 - (float)Math.Exp(-b.alter[k] * anst)) * ((float)Math.Exp(-x * 2.6f) - .28f * (float)Math.Exp(-y * y * 2.2f));
                    }
                    b.nl += (Rnd() - b.nl) * .45f; e = e * (1 + b.nl * bau.roh * 1.5f) + b.nl * bau.roh * .05f * last;
                    float L = 2 * b.rohr / c * Rate; int i0 = (int)L; float f = L - i0, r = b.d[(pos - i0) & 8191] * (1 - f) + b.d[(pos - i0 - 1) & 8191] * f; b.l += (r - b.l) * .5f; float w = e - b.l * .52f; b.d[pos] = w;
                    int M = (int)(2 * bau.end * (1 + .03f * b.rohr) / c * Rate); b.l2 += (b.e[(pos - M) & 8191] - b.l2) * .32f; float z = w - b.l2 * .36f; b.e[pos] = z; sum += z;
                }
                t1 += (sum - t1) * a1; t2 += (t1 - t2) * a2; hp = t2 - hx + .994f * hp; hx = t2; an += (Rnd() - an) * .2f;
                if (s >= 0) aus[s] = (float)Math.Tanh((hp + an * .10f * last * stufe / Stufen) * (1f + 1.1f * last)) * (.42f + .58f * last);
            }
            // Ende in den Anfang ueberblenden: gleiche Kurbelstellung, daher ohne Knacken
            var erg = new float[len]; Array.Copy(aus, erg, len); for (int k = 0; k < ueber; k++) { float x = k / (float)ueber; erg[k] = aus[k] * x + aus[len + k] * (1 - x); } return erg;
        }

        /// <summary>
        /// Lesestellen eines Autos in bis zu acht Schleifen. <see cref="Setze"/> waehlt je Tonblock die Schleifen und stellt sie auf die Kurbelstellung,
        /// danach laeuft jede nur noch mit fester Schrittweite weiter: das spart das meiste an Rechenzeit.
        /// </summary>
        public class Lauf
        {
            struct Kopf { public float[] x; public double p; public float spz; }
            readonly Kopf[] k = new Kopf[8]; float s0, sB, z0, zB, h0, hB, antS, antA, auf, hx;
            static void Auf(ref Kopf k, float[] x, int spz, int zyk, double takt) { k.x = x; k.spz = spz; double q = takt / zyk; k.p = (q - Math.Floor(q)) * x.Length; }
            static float Lies(ref Kopf k) { int a = (int)k.p; var x = k.x; if ((uint)a >= (uint)x.Length) a = 0; float f = (float)(k.p - a); int b = a + 1; return x[a] + (x[b == x.Length ? 0 : b] - x[a]) * f; }

            /// <summary><paramref name="takt"/> zaehlt Arbeitsspiele (zwei Umdrehungen).</summary>
            public void Setze(Motorklang m, double takt, float rpm)
            {
                int i = 0; while (i < Stufen - 2 && rpm > m.drehzahl[i + 1]) i++; s0 = m.drehzahl[i]; sB = 1 / (m.drehzahl[i + 1] - s0); antS = m.antSyn; antA = m.antAuf * 1.5f;
                for (int n = 0; n < 2; n++) { Auf(ref k[n], m.zug[i + n], m.proZyklus[i + n], m.zyklen[i + n], takt); Auf(ref k[2 + n], m.schub[i + n], m.proZyklus[i + n], m.zyklen[i + n], takt); }
                // Aufnahme: die Schleife waehlt die Drehzahl im Verhaeltnis zum Begrenzer, die Tonhoehe folgt der echten Kurbelwelle
                var a = m.auf; Paar(4, a.zug, m, takt, rpm, out z0, out zB); hx = a.schub != null ? 0.45f : 0; if (a.schub != null) Paar(6, a.schub, m, takt, rpm, out h0, out hB);
            }
            void Paar(int n, Tonlager.Schleifen s, Motorklang m, double takt, float rpm, out float null_, out float breite)
            {
                float v = s.Oben / m.oben, r = rpm * v; int i = 0; while (i < s.rpm.Length - 2 && r > s.rpm[i + 1]) i++; null_ = s.rpm[i] / v; breite = v / (s.rpm[i + 1] - s.rpm[i]);
                for (int q = 0; q < 2; q++) { Auf(ref k[n + q], s.x[i + q], s.spz[i + q], s.zyk[i + q], takt * m.mal); k[n + q].spz *= (float)m.mal; }
            }
            float Mix(int n, float u) { u = u < 0 ? 0 : u > 1 ? 1 : u; return u < 0.001f ? Lies(ref k[n]) : u > 0.999f ? Lies(ref k[n + 1]) : Lies(ref k[n]) * (1 - u) + Lies(ref k[n + 1]) * u; }
            public float Weiter(double dTakt, float rpm, float last)
            {
                for (int i = 0; i < 8; i++) { ref var q = ref k[i]; if (q.x == null) continue; q.p += dTakt * q.spz; if (q.p >= q.x.Length) q.p -= q.x.Length; }
                float us = (rpm - s0) * sB, y = 0, h = 1 - last, z = last > 0.001f || hx == 0 ? Mix(4, (rpm - z0) * zB) : 0;
                if (last > 0.001f) y += (Mix(0, us) * antS + z * antA) * last; if (h > 0.001f) y += (Mix(2, us) * antS + (hx > 0 ? Mix(6, (rpm - h0) * hB) * hx : z * 0.32f) * antA) * h; return y * (1 + 0.45f * h);
            }
        }
    }
}
