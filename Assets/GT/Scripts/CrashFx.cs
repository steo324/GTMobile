using UnityEngine;

namespace GT
{
    /// <summary>Funken, Splitter, Qualm und Geraeusche bei Zusammenstoessen; ein gemeinsames Partikelsystem je Art fuer alle Autos.</summary>
    public class CrashFx : MonoBehaviour
    {
        static CrashFx inst;
        ParticleSystem sparks, chips, smoke;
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
            foreach (var s in new[] { I.sparks, I.chips, I.smoke }) s.Emit(new ParticleSystem.EmitParams { position = p + Vector3.up, startColor = new Color(1, 1, 1, 0.004f), startSize = 0.02f, startLifetime = 1f }, 1);
        }

        static float Vol => PlayerPrefs.GetFloat("audio.vol", 0.6f);

        public static void Hit(CarDamage car, Vector3 p, Vector3 inward, float dv, Color paint)
        {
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
                x.sparks.Emit(new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.25f, velocity = v0 + (inward + Random.insideUnitSphere * 1.6f) * Random.Range(1f, 6f) + Vector3.up * 1.5f,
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
                x.sparks.Emit(new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.15f, velocity = rel * Random.Range(0.3f, 0.8f) + Random.insideUnitSphere * 1.5f + Vector3.up,
                    startColor = new Color(1f, Random.Range(0.55f, 0.85f), 0.3f), startSize = Random.Range(0.015f, 0.04f), startLifetime = Random.Range(0.15f, 0.5f) }, 1);
            }
        }

        public static void Smoke(Vector3 p, Vector3 v)
        {
            I.smoke.Emit(new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.2f, velocity = v * 0.4f + Vector3.up * 1.2f + Random.insideUnitSphere * 0.3f,
                startColor = new Color(0.75f, 0.75f, 0.77f, 0.28f), startSize = Random.Range(0.5f, 0.9f), startLifetime = Random.Range(1f, 2f) }, 1);
        }

        void Update()
        {
            scrapeVol = Mathf.MoveTowards(scrapeVol, 0, Time.deltaTime * 5f);
            scrape.volume = scrapeVol * Vol;
        }

        void OnDestroy() { if (inst == this) inst = null; }
    }
}
