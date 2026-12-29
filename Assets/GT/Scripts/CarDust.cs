using UnityEngine;

namespace GT
{
    /// <summary>Staub-/Schneefahne hinter den Raedern, abhaengig von Untergrund, Tempo und Schlupf.</summary>
    public class CarDust : MonoBehaviour
    {
        public RaceCar car;
        ParticleSystem ps;

        void Start()
        {
            if (car && !car.GetComponent<Lichtfaden>()) car.gameObject.AddComponent<Lichtfaden>().car = car;
            if (Teilchen.Geht) { if (car) Teilchen.Neu(Teilchen.Qualm, car.transform.position + Vector3.up, Vector3.zero, new Color(1, 1, 1, 0.004f), 0.02f, 1f, 0); return; }      // Shader schon am Start laden
            var go = new GameObject("Staub");
            go.transform.SetParent(null, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSpeed = 0.5f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.maxParticles = 2500;
            main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = 0;
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0.0f, 0), new GradientAlphaKey(0.5f, 0.12f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.6f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            var sh = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (!staubMat) { var m = staubMat = new Material(sh);
            m.mainTexture = SoftDot();
            m.SetFloat("_Mode", 2);
            m.SetColor("_Color", Color.white);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = 3000; }
            r.sharedMaterial = staubMat;
            ps.Play();
            if (car) ps.Emit(new ParticleSystem.EmitParams { position = car.transform.position + Vector3.up, startColor = new Color(1, 1, 1, 0.004f), startSize = 0.02f, startLifetime = 1f }, 1);   // Shader schon am Start laden
        }

        static Material staubMat;
        static Texture2D dot;
        internal static Texture2D SoftDot()
        {
            if (dot) return dot;
            var t = dot = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 32f;
                    float a = Mathf.Clamp01(1 - d); a *= a;
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return t;
        }

        static bool Hart(RaceCar.Wheel w) => w.surface != SurfaceType.Grass && w.surface != SurfaceType.Gravel;
        float acc;
        void Update()
        {
            if (!car || !ps && !Teilchen.Geht || Time.timeScale == 0) return;
            float speed = car.rb.linearVelocity.magnitude; bool gpu = !ps;
            if (gpu) Spuren();
            for (int i = 2; i < 4; i++)
            {
                var w = car.wheels[i];
                if (!w.grounded) continue;
                // auf der Strecke nur Reifenqualm beim Rutschen, daneben Staub/Kies
                float amount = Hart(w) ? Mathf.Clamp01(w.sNorm - 1.4f) * 0.9f * Mathf.Clamp01(speed / 8f)
                                             : w.props.dustAmount * (Mathf.Clamp01(speed / 25f) * 0.7f + Mathf.Clamp01(w.sNorm - 0.8f) * 0.6f);
                acc += amount * Time.deltaTime * (car.fern ? 14f : gpu && Hart(w) ? 62f : 45f);
                while (acc >= 1f)
                {
                    acc -= 1f;
                    if (gpu)
                    {
                        bool qualm = Hart(w); var f = qualm ? new Color(0.86f, 0.87f, 0.89f, 0.34f) : w.props.dust; if (!qualm) f.a *= 0.75f; var hinten = car.transform.right * Random.Range(-0.14f, 0.14f) - car.transform.up * 0.02f;
                        Teilchen.Neu(Teilchen.Qualm, w.contact + Vector3.up * 0.12f + hinten + car.rb.linearVelocity * Random.Range(0, Time.deltaTime), car.rb.linearVelocity * (qualm ? 0.24f : 0.12f) + Vector3.up * Random.Range(0.3f, 1.1f) + Random.insideUnitSphere * 0.9f, f,
                            Random.Range(0.55f, 1.0f) * (qualm ? 1f : 1.25f), Random.Range(1.3f, 2.9f), w.contact.y); continue;
                    }
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = w.contact + Vector3.up * 0.3f + Random.insideUnitSphere * 0.3f,
                        velocity = -car.rb.linearVelocity * 0.15f + Vector3.up * 0.6f + Random.insideUnitSphere * 0.8f,
                        startColor = Hart(w) ? new Color(0.85f, 0.85f, 0.85f, 0.45f) : w.props.dust
                    };
                    // die Teilchen rechnen kein Licht: nachts nur schwach vom Ruecklicht angestrahlt
                    if (Umwelt.Nacht) { var c = ep.startColor; ep.startColor = new Color32((byte)(c.r * 0.24f), (byte)(c.g * 0.19f), (byte)(c.b * 0.20f), c.a); }
                    ps.Emit(ep, 1);
                }
            }
        }

        // ---------- Reifenspuren ----------
        readonly Vector3[] sa = new Vector3[4], sb = new Vector3[4]; readonly float[] ss = new float[4], sw = new float[4]; readonly bool[] sl = new bool[4];
        void Spuren()
        {
            if (car.fern) { for (int i = 0; i < 4; i++) sl[i] = false; return; }
            for (int i = 0; i < 4; i++)
            {
                var w = car.wheels[i]; bool erde = !Hart(w); float v = Mathf.Abs(w.vx) + Mathf.Abs(w.sy) * 3;
                float st = !w.grounded || v < 0.6f ? 0 : erde ? 0.34f + 0.3f * Mathf.Clamp01(w.sNorm - 0.6f) : Mathf.Clamp01((w.sNorm - 1.05f) * 1.5f) * Mathf.Clamp01(w.fz / 2600f) * 0.85f;
                if (st < 0.04f && (!sl[i] || ss[i] < 0.04f)) { sl[i] = false; continue; }
                Vector3 quer = Vector3.Cross(w.normal, car.rb.linearVelocity).normalized; if (quer.sqrMagnitude < 0.5f) quer = w.right;
                // beim Rutschen quer zur Fahrt wird die Spur so breit wie der Reifen lang aufliegt
                float b = 0.13f + 0.05f * Mathf.Abs(Vector3.Dot(quer, w.fwd)); Vector3 m = w.contact + w.normal * 0.012f, a = m - quer * b, c = m + quer * b;
                if (!sl[i]) { sl[i] = true; sa[i] = a; sb[i] = c; ss[i] = 0; continue; }
                float weit = (m - (sa[i] + sb[i]) * 0.5f).magnitude; if (weit > 6f) { sl[i] = false; continue; } if (weit < 0.35f) continue;
                Teilchen.Spur(sa[i], sb[i], a, c, ss[i], st, sw[i], erde); sa[i] = a; sb[i] = c; ss[i] = st; sw[i] = (sw[i] + weit) % 64;
            }
        }

        void OnDestroy() { if (ps) Destroy(ps.gameObject); }
    }
}
