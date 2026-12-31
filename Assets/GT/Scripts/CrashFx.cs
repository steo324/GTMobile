using UnityEngine;

namespace GT
{
    /// <summary>Funken, Splitter, Qualm und Geraeusche bei Zusammenstoessen; ein gemeinsames Partikelsystem je Art fuer alle Autos.</summary>
    public class CrashFx : MonoBehaviour
    {
        static CrashFx inst;
        ParticleSystem sparks, chips, smoke, feuer, scherben, blech; AudioClip glas, platz;
        AudioSource[] shots = new AudioSource[4]; int next;
        AudioSource scrape; float scrapeVol;
        AudioClip crash, crash2, bump;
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
            scherben = Stuecke("Carbonsplitter", new Color(0.035f, 0.035f, 0.04f), 0.1f, 260); blech = Stuecke("Blechsplitter", new Color(0.55f, 0.56f, 0.58f), 0.8f, 140);
            feuer = Sys("Feuer", -0.1f, false, 200); glas = Tonlager.Clip(Tonlager.G.CrashGlas);
            var size = smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 3f));
            crash = Tonlager.Clip(Tonlager.G.Crash); crash2 = Tonlager.Clip(Tonlager.G.Metall); bump = Noise("Rempler", 0.28f, false);
            for (int i = 0; i < shots.Length; i++) shots[i] = Src();
            scrape = Src(); scrape.clip = Tonlager.Clip(Tonlager.G.Schrammen); scrape.loop = true; scrape.volume = 0; scrape.Play();
        }

        /// <summary>Echte Bruchstuecke mit Volumen: fliegen, springen auf dem Asphalt und bleiben eine Weile liegen.</summary>
        ParticleSystem Stuecke(string n, Color c, float metall, int max)
        {
            var ps = Sys(n, 1f, false, max); var main = ps.main; main.startRotation3D = true; var col = ps.colorOverLifetime; col.enabled = false; var gr = ps.sizeOverLifetime; gr.enabled = true; gr.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.92f, 1), new Keyframe(1, 0)));
            var k = ps.collision; k.enabled = true; k.type = ParticleSystemCollisionType.World; k.quality = ParticleSystemCollisionQuality.Low; k.collidesWith = ~(1 << 2); k.bounce = 0.32f; k.dampen = 0.35f; k.radiusScale = 0.25f; k.maxCollisionShapes = 16;
            var ro = ps.rotationOverLifetime; ro.enabled = false; var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.alignment = ParticleSystemRenderSpace.World;
            var m = new Mesh { name = "Splitter" }; Vector3[] e = { new Vector3(-0.5f, 0, -0.35f), new Vector3(0.55f, 0.04f, -0.2f), new Vector3(0.1f, 0.10f, 0.6f), new Vector3(0, -0.05f, 0) }; int[] t = { 0, 2, 1, 0, 1, 3, 1, 2, 3, 2, 0, 3 }; var v = new Vector3[12]; for (int i = 0; i < 12; i++) { v[i] = e[t[i]]; t[i] = i; }
            m.vertices = v; m.triangles = t; m.RecalculateNormals(); r.mesh = m; var mat = new Material(Resources.Load<Material>("ShaderRefs/Standard")) { color = c }; mat.SetFloat("_Metallic", metall); mat.SetFloat("_Glossiness", 0.5f); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return ps;
        }
        static void Werfen(ParticleSystem s, Vector3 p, Vector3 v, float streu, float gross, int n)
        {
            for (int i = 0; i < n; i++) s.Emit(new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.35f, velocity = v * Random.Range(0.3f, 0.95f) + Random.insideUnitSphere * streu + Vector3.up * Random.Range(0.5f, streu * 0.7f), rotation3D = new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)), angularVelocity3D = Random.insideUnitSphere * 700, startSize = gross * Random.Range(0.35f, 1.3f), startLifetime = Random.Range(5f, 11f) }, 1);
        }
        static void Knall(AudioClip c, Vector3 p, float laut, float ton) { var x = I; var a = x.shots[x.next++ % x.shots.Length]; a.transform.position = p; a.pitch = ton; a.PlayOneShot(c, Vol * laut); }

        /// <summary>Das Auto reisst durch: Funkenregen, Bruchstuecke, Staub und bei Verbrennern ein Feuerstoss aus der Kraftstoffleitung.</summary>
        public static void Zerreissen(CarDamage car, Vector3 p, Vector3 v, bool sprit)
        {
            if (Still) return; var x = I; Werfen(x.scherben, p, v, 7f, 0.16f, 60); Werfen(x.blech, p, v, 6f, 0.15f, 34); Knall(x.crash, p, 1f, 0.72f); Knall(x.crash2, p, 1f, 0.8f); Knall(x.glas, p, 0.8f, 0.9f);
            for (int i = 0; i < 130; i++) Aus(x.sparks, new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.6f, velocity = v * Random.Range(0.2f, 0.9f) + Random.insideUnitSphere * 9f + Vector3.up * 3f, startColor = new Color(1f, Random.Range(0.55f, 0.9f), 0.35f), startSize = Random.Range(0.02f, 0.055f), startLifetime = Random.Range(0.3f, 1.1f) }, 1);
            Staub(p, v, 16); if (sprit) for (int i = 0; i < 46; i++) Aus(x.feuer, new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.7f, velocity = v * 0.35f + Random.insideUnitSphere * 2.6f + Vector3.up * Random.Range(0.8f, 3f), startColor = Color.Lerp(new Color(1f, 0.42f, 0.07f, 0.85f), new Color(1f, 0.78f, 0.28f, 0.9f), Random.value), startSize = Random.Range(0.35f, 0.95f), startLifetime = Random.Range(0.3f, 0.9f) }, 1);
        }
        public static void Staub(Vector3 p, Vector3 v, int n)
        {
            for (int i = 0; i < n; i++) Aus(I.smoke, new ParticleSystem.EmitParams { position = p + Random.insideUnitSphere * 0.5f, velocity = v * Random.Range(0.1f, 0.45f) + Random.insideUnitSphere * 2f + Vector3.up * 0.6f, startColor = new Color(0.46f, 0.43f, 0.39f, 0.30f), startSize = Random.Range(0.6f, 1.5f), startLifetime = Random.Range(0.8f, 2.2f) }, 1);
        }
        public static void Gummi(Vector3 p, Vector3 v, int n) { if (!Still) Werfen(I.scherben, p + Vector3.up * 0.1f, v, 2.5f, n > 3 ? 0.15f : 0.08f, n); }
        public static void Reifenplatzer(Vector3 p, Vector3 v, Vector3 aus)
        {
            Knall(I.platz ??= Tonlager.Clip(Tonlager.G.Knall), p, 1f, 0.7f); Gummi(p, v + aus * 2, 10); Staub(p, v + aus * 2, 6);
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

        /// <summary>Alles anlegen und je Art ein unsichtbares Teilchen zeichnen, damit die Shader schon beim Laden fertig werden.</summary>
        public static void Warm(Vector3 p)
        {
            foreach (var s in new[] { I.sparks, I.chips, I.smoke, I.feuer, I.scherben, I.blech }) s.Emit(new ParticleSystem.EmitParams { position = p + Vector3.up, startColor = new Color(1, 1, 1, 0.004f), startSize = 0.02f, startLifetime = 1f }, 1);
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
                a.PlayOneShot(x.bump, Vol * Mathf.Clamp01(0.25f + dv / 12f)); if (dv > 3.5f) a.PlayOneShot(x.crash2, Vol * Mathf.Clamp01(dv / 11f)); if (dv > 6f) a.PlayOneShot(x.crash, Vol * Mathf.Clamp01(dv / 14f));
            }
            Vector3 v0 = car.car.rb.linearVelocity * 0.5f; if (dv > 6f) { Werfen(x.scherben, p, v0 * 1.6f, 4.5f, 0.11f, Mathf.Min(26, (int)((dv - 5) * 1.6f))); Werfen(x.blech, p, v0 * 1.6f, 4f, 0.09f, Mathf.Min(14, (int)((dv - 6) * 0.9f))); Staub(p, v0, Mathf.Min(10, (int)(dv * 0.5f))); }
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
