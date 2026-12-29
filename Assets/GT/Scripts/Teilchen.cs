using UnityEngine;
using System.Runtime.InteropServices;

namespace GT
{
    /// <summary>GPU-Teilchen (Qualm, Staub, Funken, Feuer) und Reifenspuren. Der Prozessor schreibt nur neue Eintraege in Ringspeicher; ohne passende Grafikkarte bleiben die alten Partikelsysteme.</summary>
    public class Teilchen : MonoBehaviour
    {
        public const int Zahl = 6144, Spuren = 3072; public const float Qualm = 0, Funke = 1, Feuer = 2;
        [StructLayout(LayoutKind.Sequential)] struct Korn { public Vector3 ort; public float start; public Vector3 v; public float dauer; public Vector4 farbe; public float gross, art, boden, zufall; }
        [StructLayout(LayoutKind.Sequential)] struct Stueck { public Vector3 a; public float sa; public Vector3 b; public float sb; public Vector3 c; public float weg; public Vector3 d; public float art; }

        static Teilchen inst; static int moeglich = -1;
        public static bool Geht { get { if (moeglich < 0) moeglich = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && SystemInfo.supportsComputeShaders && SystemInfo.maxComputeBufferInputsVertex >= 1 && Resources.Load<Material>("ShaderRefs/Teilchen") && Resources.Load<Material>("ShaderRefs/Teilchen").shader.isSupported ? 1 : 0; return moeglich == 1; } }
        static Teilchen I { get { if (!inst) { inst = new GameObject("Teilchen").AddComponent<Teilchen>(); inst.Anlegen(); } return inst; } }

        readonly Korn[] k = new Korn[Zahl]; readonly Stueck[] s = new Stueck[Spuren]; GraphicsBuffer kb, sb; Material km, sm;
        int kn, ks, sn, ss, spurVoll; float letzte;      // naechster Platz, noch nicht hochgeladen ab
        public static int Gesamt, SpurGesamt;

        void Anlegen()
        {
            kb = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Zahl, 64); sb = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Spuren, 64); kb.SetData(k); sb.SetData(s);
            km = new Material(Resources.Load<Material>("ShaderRefs/Teilchen")); sm = new Material(Resources.Load<Material>("ShaderRefs/Spur")); km.SetBuffer("_Koerner", kb); sm.SetBuffer("_Spuren", sb); sm.SetFloat("_SpurN", Spuren);
        }
        void OnDestroy() { kb?.Dispose(); sb?.Dispose(); if (km) Destroy(km); if (sm) Destroy(sm); if (inst == this) inst = null; }

        public static void Neu(float art, Vector3 p, Vector3 v, Color c, float gross, float dauer, float boden)
        {
            var t = I; c = c.linear; t.k[t.kn] = new Korn { ort = p, start = Time.time, v = v, dauer = dauer, farbe = c, gross = gross * (art == Funke ? 0.6f : 0.5f), art = art, boden = boden, zufall = Random.value };
            t.kn = (t.kn + 1) % Zahl; t.letzte = Mathf.Max(t.letzte, Time.time + dauer); Gesamt++;
        }

        /// <summary>Ein Stueck Reifenspur zwischen zwei Querkanten.</summary>
        public static void Spur(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float sa, float sb, float weg, bool erde)
        {
            var t = I; t.s[t.sn] = new Stueck { a = a, b = b, c = c, d = d, sa = sa, sb = sb, weg = weg, art = erde ? 1 : 0 }; t.sn = (t.sn + 1) % Spuren; t.spurVoll = Mathf.Min(Spuren, t.spurVoll + 1); SpurGesamt++;
        }

        /// <summary>Neue Sitzung: alles weg.</summary>
        public static void Leer()
        {
            if (!inst) return; var t = inst; System.Array.Clear(t.k, 0, Zahl); System.Array.Clear(t.s, 0, Spuren); t.kb.SetData(t.k); t.sb.SetData(t.s); t.kn = t.ks = t.sn = t.ss = t.spurVoll = 0; t.letzte = 0;
        }

        static void Hoch<T>(GraphicsBuffer b, T[] d, ref int von, int bis, int n) where T : struct
        {
            if (von == bis) return; if (von < bis) b.SetData(d, von, von, bis - von); else { b.SetData(d, von, von, n - von); if (bis > 0) b.SetData(d, 0, 0, bis); } von = bis;
        }

        void LateUpdate()
        {
            Hoch(kb, k, ref ks, kn, Zahl); Hoch(sb, s, ref ss, sn, Spuren); var c = Camera.main; if (!c) return; var g = new Bounds(c.transform.position, Vector3.one * 2000);
            if (spurVoll > 0) { sm.SetFloat("_SpurKopf", sn); Graphics.RenderPrimitives(new RenderParams(sm) { worldBounds = g }, MeshTopology.Triangles, 6, spurVoll); }
            if (Time.time >= letzte) return;
            var n = Umwelt.Nacht; km.SetFloat("_Zeit", Time.time); km.SetVector("_TSonne", Umwelt.ZurSonne); km.SetVector("_TLicht", n ? new Vector4(0.035f, 0.035f, 0.045f) : new Vector4(0.62f, 0.57f, 0.50f)); km.SetVector("_THimmel", n ? new Vector4(0.05f, 0.045f, 0.045f) : new Vector4(0.42f, 0.47f, 0.54f));
            Graphics.RenderPrimitives(new RenderParams(km) { worldBounds = g }, MeshTopology.Triangles, 6, Zahl);
        }
    }

    /// <summary>Echte TrailRenderer am Auto: rote Lichtfaeden der Rueckleuchten bei Nacht, Kondensstreifen an den Fluegelenden bei hohem Tempo in Kurven.</summary>
    public class Lichtfaden : MonoBehaviour
    {
        public RaceCar car; Lichter li; readonly TrailRenderer[] f = new TrailRenderer[4]; Vector3 alt; static Material mat; public static int Aktiv;
        void Start()
        {
            li = GetComponent<Lichter>(); if (!li || !Landschaft.Moeglich) { enabled = false; return; }
            if (!mat)
            {
                mat = new Material(Resources.Load<Material>("ShaderRefs/Partikel")) { mainTexture = Verlauf() }; mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            }
            var b = car.GetComponentInChildren<CarModel>(); float breit = b ? b.body.extents.x * 0.9f : 0.9f, hoch = b ? b.body.max.y : 1f; bool fluegel = car.downforce > 1.2f;
            for (int i = 0; i < (fluegel ? 4 : 2); i++)
            {
                float s = i % 2 == 0 ? -1 : 1; var g = new GameObject(i < 2 ? "Lichtfaden" : "Wirbel"); g.transform.SetParent(transform, false); g.transform.localPosition = i < 2 ? new Vector3(s * li.hinten.x, li.hinten.y, li.hinten.z - 0.04f) : new Vector3(s * breit, hoch * 0.86f, li.hinten.z + 0.1f);
                var t = f[i] = g.AddComponent<TrailRenderer>(); t.sharedMaterial = mat; t.time = i < 2 ? 0.16f : 0.4f; t.minVertexDistance = 0.5f; t.widthCurve = AnimationCurve.Linear(0, 1, 1, i < 2 ? 0.25f : 1.6f); t.widthMultiplier = i < 2 ? 0.07f : 0.05f;
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.receiveShadows = false; t.alignment = LineAlignment.View; t.emitting = false; t.numCapVertices = 0;
            }
        }
        static Texture2D Verlauf()
        {
            var t = new Texture2D(8, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < 32; y++) for (int x = 0; x < 8; x++) { float a = 1 - Mathf.Abs(y - 15.5f) / 16; t.SetPixel(x, y, new Color(1, 1, 1, a * a)); }
            t.Apply(); return t;
        }
        void LateUpdate()
        {
            var p = transform.position; if ((p - alt).sqrMagnitude > 400) foreach (var t in f) if (t) t.Clear(); alt = p;
            var c = Camera.main; bool nah = c && !car.fern && (c.transform.position - p).sqrMagnitude < 120 * 120; float v = car.speedKmh, quer = Mathf.Abs(car.Schwimmwinkel) + Mathf.Abs(car.steerAngle) * 0.8f;
            for (int i = 0; i < 4; i++)
            {
                var t = f[i]; if (!t) continue; float a = !nah ? 0 : i < 2 ? (Umwelt.Nacht && v > 40 ? Mathf.InverseLerp(40, 160, v) * (0.25f + 0.6f * li.brems) : 0) : Umwelt.Nacht ? 0 : Mathf.InverseLerp(170, 260, v) * Mathf.InverseLerp(1.5f, 4f, quer) * 0.16f;
                bool an = a > 0.01f; if (t.emitting != an) t.emitting = an; if (!an) continue; Aktiv++;
                var farbe = i < 2 ? new Color(1f, 0.06f, 0.03f) : Color.white; t.startColor = new Color(farbe.r, farbe.g, farbe.b, a); t.endColor = new Color(farbe.r, farbe.g, farbe.b, 0);
            }
        }
    }
}
