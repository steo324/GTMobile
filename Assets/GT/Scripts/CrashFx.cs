using UnityEngine;

namespace GT
{
    /// <summary>Funken, Splitter, Qualm und Geraeusche bei Zusammenstoessen; ein gemeinsames Partikelsystem je Art fuer alle Autos.</summary>
    public class CrashFx : MonoBehaviour
    {
        static CrashFx inst;
        ParticleSystem sparks, chips, smoke, feuer; AudioClip glas;
        AudioSource[] shots = new AudioSource[4]; int next;
        AudioSource scrape; float scrapeVol;
        AudioClip crash, bump;
        float lastShot, sparkAcc;

        static CrashFx I { get { if (!inst) { inst = new GameObject("Unfalleffekte").AddComponent<CrashFx>(); inst.Setup(); } return inst; } }

        ParticleSystem Sys(string n, float gravity, bool stretch, int max)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = gravity; main.maxParticles = max; main.loop = true;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(Resources.Load<Material>("ShaderRefs/Partikel")) { mainTexture = CarDust.SoftDot() };
            if (stretch) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1.5f; }
            ps.Play();
            return ps;
        }

        void Setup()
        {
            sparks = Sys("Funken", 1f, true, 500);
            chips = Sys("Splitter", 1f, false, 200);
            smoke = Sys("Qualm", -0.05f, false, 300);
            feuer = Sys("Feuer", -0.1f, false, 200); glas = GlasClip();
            var size = smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 3f));
            crash = Noise("Aufprall", 0.9f, true); bump = Noise("Rempler", 0.28f, false);
            for (int i = 0; i < shots.Length; i++) shots[i] = Src();
            scrape = Src(); scrape.clip = ScrapeClip(); scrape.loop = true; scrape.volume = 0; scrape.Play();
        }

        AudioSource Src()
        {
            var go = new GameObject("Ton"); go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 0.8f; a.minDistance = 8; a.maxDistance = 200; a.dopplerLevel = 0;
            return a;
        }

        static AudioClip Noise(string n, float len, bool metal)
        {
            const int sr = 22050; var d = new float[(int)(len * sr)];
            var r = new System.Random(5); float lp = 0, lp2 = 0, mx = 0.01f;
            float[] f = { 173, 311, 467, 823, 1290, 2140 };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr, w = (float)r.NextDouble() * 2 - 1;
                lp += (w - lp) * 0.09f; lp2 += (w - lp2) * 0.45f;
                float s = lp * 3.2f * Mathf.Exp(-t * (metal ? 9 : 22));            // dumpfer Schlag
                if (metal)
                {
                    s += lp2 * 0.8f * Mathf.Exp(-t * 7f) * (r.NextDouble() < 0.35 ? 1f : 0.35f);   // Knirschen
                    for (int k = 0; k < f.Length; k++) s += Mathf.Sin(t * f[k] * 6.283f + k) * 0.10f * Mathf.Exp(-t * (6 + k * 2.2f));
                    if (t > 0.12f) s += (r.NextDouble() < 0.006 ? w * 1.6f : 0) * Mathf.Exp(-t * 3f);      // Scherben
                }
                d[i] = s; mx = Mathf.Max(mx, Mathf.Abs(s));
            }
            for (int i = 0; i < d.Length; i++) d[i] *= 0.95f / mx;
            var c = AudioClip.Create(n, d.Length, 1, sr, false); c.SetData(d, 0); return c;
        }

        static AudioClip ScrapeClip()
        {
            const int sr = 22050; var d = new float[sr]; var r = new System.Random(9); float a = 0, b = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float w = (float)r.NextDouble() * 2 - 1, t = i / (float)sr;
                a += (w - a) * 0.5f; b += (a - b) * 0.08f;
                d[i] = (a - b) * (0.55f + 0.25f * Mathf.Sin(t * 6.283f * 23) + 0.2f * Mathf.Sin(t * 6.283f * 41)) * 0.8f;
            }
            var c = AudioClip.Create("Schrammen", d.Length, 1, sr, false); c.SetData(d, 0); return c;
        }

        /// <summary>Alles anlegen und je Art ein unsichtbares Teilchen zeichnen, damit die Shader schon beim Laden fertig werden.</summary>
        public static void Warm(Vector3 p)
        {
            foreach (var s in new[] { I.sparks, I.chips, I.smoke, I.feuer }) s.Emit(new ParticleSystem.EmitParams { position = p + Vector3.up, startColor = new Color(1, 1, 1, 0.004f), startSize = 0.02f, startLifetime = 1f }, 1);
        }

        static float Vol => PlayerPrefs.GetFloat("audio.vol", 0.6f);

        public static bool Still;      // Replay: Schaden ohne Funken und Knall wieder aufbauen
        public static void Hit(CarDamage car, Vector3 p, Vector3 inward, float dv, Color paint)
        {
            if (Still) return;
            var x = I;
            if (Time.time - x.lastShot > 0.09f || Time.time < x.lastShot)
            {
                x.lastShot = Time.time;
                var a = x.shots[x.next++ % x.shots.Length];
                a.transform.position = p; a.pitch = Random.Range(0.85f, 1.15f);
                a.PlayOneShot(dv > 3.5f ? x.crash : x.bump, Vol * Mathf.Clamp01(0.25f + dv / 12f));
            }
            Vector3 v0 = car.car.rb.linearVelocity * 0.5f;
            int n = Mathf.Min(40, (int)(dv * 4));
            for (int i = 0; i < n; i++)
                Aus(x.sparks, new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.25f, velocity = v0 + (inward + Random.insideUnitSphere * 1.6f) * Random.Range(1f, 6f) + Vector3.up * 1.5f,
                    startColor = new Color(1f, Random.Range(0.6f, 0.9f), 0.35f), startSize = Random.Range(0.02f, 0.05f), startLifetime = Random.Range(0.2f, 0.7f) }, 1);
            n = Mathf.Min(24, (int)((dv - 2) * 2.5f));
            for (int i = 0; i < n; i++)
                x.chips.Emit(new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.3f, velocity = v0 + (inward + Random.insideUnitSphere) * Random.Range(1f, 5f) + Vector3.up * Random.Range(1f, 4f),
                    startColor = i % 3 == 0 ? new Color(0.1f, 0.1f, 0.1f) : i % 3 == 1 ? new Color(0.8f, 0.85f, 0.9f) : paint, startSize = Random.Range(0.04f, 0.12f), startLifetime = Random.Range(0.6f, 1.4f) }, 1);
        }

        public static void Scrape(CarDamage car, Vector3 p, Vector3 rel, float speed, float dt)
        {
            var x = I;
            if (car.player || x.scrapeVol < 0.1f) x.scrape.transform.position = p;
            x.scrapeVol = Mathf.Max(x.scrapeVol, Mathf.Clamp01(speed / 25f) * 0.7f);
            x.sparkAcc += Mathf.Clamp01(speed / 20f) * 90f * dt;
            while (x.sparkAcc > 1)
            {
                x.sparkAcc -= 1;
                Aus(x.sparks, new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.15f, velocity = rel * Random.Range(0.3f, 0.8f) + Random.insideUnitSphere * 1.5f + Vector3.up,
                    startColor = new Color(1f, Random.Range(0.55f, 0.85f), 0.3f), startSize = Random.Range(0.015f, 0.04f), startLifetime = Random.Range(0.15f, 0.5f) }, 1);
            }
        }

        /// <summary>Scheibe zerspringt: glitzernde Kruemel ueber die ganze Flaeche.</summary>
        public static void Scherben(Transform auto, Bounds b, Vector3 aus, Vector3 v, bool nah)
        {
            var x = I; int n = nah ? 60 : 28;
            for (int i = 0; i < n; i++)
            {
                var p = auto.TransformPoint(new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), Random.Range(b.min.z, b.max.z)));
                x.chips.Emit(new ParticleSystem.EmitParams { position = p, velocity = v * 0.75f + aus * Random.Range(0.3f, 3f) + Random.insideUnitSphere * 1.6f + Vector3.up * Random.Range(0f, 1.8f),
                    startColor = Color.Lerp(new Color(0.62f, 0.82f, 0.85f, 0.75f), new Color(1, 1, 1, 0.95f), Random.value), startSize = Random.Range(0.015f, 0.055f), startLifetime = Random.Range(0.7f, 1.6f), rotation = Random.Range(0, 360f) }, 1);
            }
            var a = x.shots[x.next++ % x.shots.Length]; a.transform.position = auto.TransformPoint(b.center); a.pitch = Random.Range(0.9f, 1.2f); a.PlayOneShot(x.glas, Vol * 0.8f);
        }

        /// <summary>Feuer: heller Kern, der im Aufsteigen rot wird.</summary>
        public static void Flamme(Vector3 p, Vector3 v)
        {
            Aus(I.feuer, new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.15f, velocity = v * 0.6f + Vector3.up * Random.Range(1f, 2.4f) + Random.insideUnitSphere * 0.4f,
                startColor = Color.Lerp(new Color(1f, 0.45f, 0.08f, 0.85f), new Color(1f, 0.78f, 0.25f, 0.9f), Random.value), startSize = Random.Range(0.12f, 0.36f), startLifetime = Random.Range(0.25f, 0.6f) }, 1);
        }

        static AudioClip GlasClip()
        {
            const int sr = 22050; var d = new float[(int)(sr * 0.8f)]; var r = new System.Random(21);
            void Klirr(float t0, float f, float a, float k) { for (int i = (int)(t0 * sr); i < d.Length; i++) { float t = i / (float)sr - t0; d[i] += Mathf.Sin(t * f * 6.2832f) * a * Mathf.Exp(-t * k); } }
            for (int i = 0; i < 1500; i++) d[i] += ((float)r.NextDouble() * 2 - 1) * 0.8f * Mathf.Exp(-i / 330f);
            for (int i = 0; i < 46; i++) { float t = (float)(r.NextDouble() * r.NextDouble()) * 0.55f; Klirr(t, 2300 + (float)r.NextDouble() * 5200, 0.22f * (1 - t), 26 + (float)r.NextDouble() * 50); }
            float mx = 0.01f; foreach (float f in d) mx = Mathf.Max(mx, Mathf.Abs(f)); for (int i = 0; i < d.Length; i++) d[i] *= 0.9f / mx;
            var c = AudioClip.Create("Glas", d.Length, 1, sr, false); c.SetData(d, 0); return c;
        }

        public static void Smoke(Vector3 p, Vector3 v, bool dunkel = false)
        {
            if (dunkel) { Aus(I.smoke, new ParticleSystem.EmitParams { position = p, velocity = v * 0.4f + Vector3.up * 1.7f + Random.insideUnitSphere * 0.4f, startColor = new Color(0.09f, 0.09f, 0.1f, 0.42f), startSize = Random.Range(0.6f, 1.1f), startLifetime = Random.Range(1.4f, 2.8f) }, 1); return; }
            Aus(I.smoke, new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.2f, velocity = v * 0.4f + Vector3.up * 1.2f + Random.insideUnitSphere * 0.3f,
                startColor = new Color(0.75f, 0.75f, 0.77f, 0.28f), startSize = Random.Range(0.5f, 0.9f), startLifetime = Random.Range(1f, 2f) }, 1);
        }

        /// <summary>Auf der Grafikkarte, wenn sie es kann, sonst wie frueher.</summary>
        static void Aus(ParticleSystem s, ParticleSystem.EmitParams e, int n)
        {
            if (!Teilchen.Geht) { s.Emit(e, n); return; }
            float art = s == I.sparks ? Teilchen.Funke : s == I.feuer ? Teilchen.Feuer : Teilchen.Qualm; Color c = e.startColor; Teilchen.Neu(art, e.position, e.velocity, c, e.startSize, e.startLifetime * (art == Teilchen.Funke ? 1.5f : 1f), Bodenhoehe(e.position, art));
        }
        static Vector3 bodenOrt; static float boden;
        static float Bodenhoehe(Vector3 p, float art)
        {
            if (art == Teilchen.Feuer) return p.y - 5; if ((p - bodenOrt).sqrMagnitude > 9f) { bodenOrt = p; boden = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var h, 8, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.point.y : p.y - 3; }
            return boden;
        }

        void Update()
        {
            scrapeVol = Mathf.MoveTowards(scrapeVol, 0, Time.deltaTime * 5f);
            scrape.volume = scrapeVol * Vol;
        }

        void OnDestroy() { if (inst == this) inst = null; }
    }
}
