using UnityEngine;
using UnityEngine.Rendering;

namespace GT
{
    /// <summary>Sonne, Himmel mit volumetrischen Wolken, Dunst, Umgebungslicht am Auto und Spiegelungen.</summary>
    public class Umwelt : MonoBehaviour
    {
        /// <summary>Tageszeit: nachts ist die "Sonne" der Mond. Umschalten mit Zeit() vor dem Streckenaufbau, weil die Beleuchtung dabei berechnet wird.</summary>
        public static bool Nacht, Abend;
        static readonly Vector3 zurSonneAbend = -(Quaternion.Euler(10.5f, -38f, 0) * Vector3.forward);
        static readonly Color sonneAbend = new Color(1.80f, 0.93f, 0.40f), himmelAbend = new Color(0.33f, 0.36f, 0.48f), randAbend = new Color(0.60f, 0.47f, 0.37f);
        static readonly Vector3 zurSonneTag = -(Quaternion.Euler(27f, -38f, 0) * Vector3.forward), zumMond = -(Quaternion.Euler(33f, 128f, 0) * Vector3.forward);
        public static Vector3 ZurSonne => Nacht ? zumMond : Abend ? zurSonneAbend : zurSonneTag;
        // lineare Werte
        static readonly Color sonneTag = new Color(1.42f, 1.27f, 1.02f), himmelTag = new Color(0.33f, 0.43f, 0.62f), randTag = new Color(0.46f, 0.52f, 0.58f);
        public static Color SonneFarbe => Nacht ? new Color(0.085f, 0.110f, 0.160f) : Abend ? sonneAbend : sonneTag;
        public static Color Himmel => Nacht ? new Color(0.022f, 0.030f, 0.052f) : Abend ? himmelAbend : himmelTag;
        public static Color Rand => Nacht ? new Color(0.020f, 0.026f, 0.040f) : Abend ? randAbend : randTag;
        public static Color Dunst => Nacht ? new Color(0.0085f, 0.0125f, 0.0230f) : Abend ? new Color(0.62f, 0.47f, 0.34f) : new Color(0.50f, 0.60f, 0.70f);
        public static Unity.Mathematics.float3 V(Color c) => new Unity.Mathematics.float3(c.r, c.g, c.b);
        const float WetterKachel = 10500f, Bedeckung = 0.50f;
        const int Kacheln = 8;

        public Light sonne; public Transform auto; public bool studio;     // studio = Fahrzeugauswahl: neutrales Licht
        Material wolken, himmel; readonly RenderTexture[] rt = new RenderTexture[3]; int fertigA, fertigB = 1, malt = 2, kachel; float misch, zeit; Vector2 wind = new Vector2(9f, 5f), versatz, versatzNeu; int groesse;
        ReflectionProbe spiegel; float spiegelZeit = -99; CommandBuffer cb; int stufe = -1; Color[] wetter; int wn;
        public int gemalt; public Strahlen strahlen;

        public void Init()
        {
            sonne = new GameObject("Sonne").AddComponent<Light>();
            sonne.type = LightType.Directional;
            sonne.shadowStrength = 1f; sonne.shadowBias = 0.06f; sonne.shadowNormalBias = 0.35f;
            RenderSettings.sun = sonne; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            Farben(); sonneStudio = false;
            if (!Landschaft.Moeglich) return;
            gameObject.AddComponent<Lichtanlage>();
            var wk = Landschaft.Bild("Wolkenkarte");
            Shader.SetGlobalTexture("_GTWetter", wk);
            Shader.SetGlobalVector("_GTWind", new Vector4(0.87f, 0.49f, 1, 0));
            wolken = new Material(Resources.Load<Material>("ShaderRefs/Wolken")); wolken.SetTexture("_Rausch", Resources.Load<Texture3D>("Natur/Rauschen"));
            himmel = new Material(Resources.Load<Material>("ShaderRefs/Himmel")); RenderSettings.skybox = himmel;
            cb = new CommandBuffer { name = "Wolken" };
            var g = new GameObject("Spiegelung"); g.transform.SetParent(transform, false); spiegel = g.AddComponent<ReflectionProbe>();
            spiegel.mode = ReflectionProbeMode.Realtime; spiegel.refreshMode = ReflectionProbeRefreshMode.ViaScripting; spiegel.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            spiegel.resolution = Grafik.Stufe >= 2 ? 256 : 128; spiegel.size = Vector3.one * 20000; spiegel.cullingMask = 0;      // nur Himmel; Wald, Haeuser und Boden rechnet GTSpiegel.cginc am Ort des Autos dazu
             spiegel.shadowDistance = 0; spiegel.nearClipPlane = 1; spiegel.farClipPlane = 900; spiegel.hdr = true; spiegel.importance = 10;
            strahlen = gameObject.AddComponent<Strahlen>(); strahlen.Init(this);
            Anwenden();
        }
        static float Staerke => SonneFarbe.maxColorComponent;
        static float Dichte => Nacht ? 0.00125f : Abend ? 0.00095f : 0.00072f;
        bool sonneStudio;

        /// <summary>Tag, Abend oder Nacht einstellen; der Himmel wird neu gezeichnet, wenn sich etwas aendert.</summary>
        public void Zeit(bool nacht, bool abend = false)
        {
            abend &= !nacht; if (nacht == Nacht && abend == Abend) return;
            Nacht = nacht; Abend = abend; Farben(); sonneStudio = false; zeit = 0; groesse = 0;
            if (strahlen) strahlen.Neu();
            if (wolken != null) Anwenden();
        }
        void Farben()
        {
            SonneStellen(ZurSonne, SonneFarbe);
            RenderSettings.fogDensity = Dichte; RenderSettings.fogColor = Dunst.gamma; QualitySettings.pixelLightCount = 4;
            Shader.SetGlobalVector("_GTHimmel", Himmel); Shader.SetGlobalVector("_GTRand", Rand); Shader.SetGlobalVector("_GTDunst", new Vector4(Dunst.r, Dunst.g, Dunst.b, Dichte)); Shader.SetGlobalVector("_GTSonne", ZurSonne);
            Shader.SetGlobalVector("_SonneFarbe", SonneFarbe); Shader.SetGlobalVector("_GTGrund", Nacht ? new Vector4(0.003f, 0.005f, 0.005f, 1) : new Vector4(0.10f, 0.13f, 0.06f, 1)); Shader.SetGlobalFloat("_GTNacht", Nacht ? 1 : 0); Shader.SetGlobalFloat("_GTAbend", Abend ? 1 : 0);
        }
        void SonneStellen(Vector3 zu, Color f)
        {
            float m = f.maxColorComponent; sonne.transform.rotation = Quaternion.LookRotation(-zu);
            sonne.color = new Color(Mathf.LinearToGammaSpace(f.r / m), Mathf.LinearToGammaSpace(f.g / m), Mathf.LinearToGammaSpace(f.b / m)); sonne.intensity = m;
        }

        /// <summary>Nach einem Wechsel der Grafikstufe.</summary>
        public void Anwenden()
        {
            stufe = Grafik.Stufe;
            sonne.shadows = stufe == 0 ? LightShadows.Hard : stufe == 1 && Grafik.Handy ? LightShadows.Hard : LightShadows.Soft;
            if (wolken == null) return;
            Shader.SetGlobalVector("_GTNah", new Vector4(QualitySettings.shadowDistance, 1, 1, 0));
            wolken.SetFloat("_Schritte", stufe == 0 ? 28 : stufe == 1 ? 36 : stufe == 2 ? 52 : 80);
            int g = stufe == 0 ? 512 : stufe == 1 ? 768 : stufe == 2 ? 1024 : 1536;
            if (g != groesse)
            {
                groesse = g;
                for (int i = 0; i < 3; i++) { if (rt[i]) { rt[i].Release(); Destroy(rt[i]); } rt[i] = new RenderTexture(g, g, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; rt[i].Create(); }
                // Startzustand: zwei fertige Himmel
                for (int z = 0; z < 2; z++) { versatzNeu = versatz + wind * (z * Takt); malt = z; for (kachel = 0; kachel < Kacheln * Kacheln; kachel++) Malen(); }
                fertigA = 0; fertigB = 1; malt = 2; kachel = 0; misch = 0; versatzNeu = versatz + wind * (2 * Takt);
            }
            spiegelZeit = -99;
        }
        /// <summary>Anteil bewoelkter Bildpunkte im gezeigten Himmelsbild (Grafiktest).</summary>
        public float WolkenAnteil()
        {
            int n = groesse; var t = new Texture2D(n, n, TextureFormat.RGBAHalf, false, true); var alt = RenderTexture.active; RenderTexture.active = rt[fertigA]; t.ReadPixels(new Rect(0, 0, n, n), 0, 0); RenderTexture.active = alt;
            var px = t.GetPixels(); Destroy(t); int z = 0; foreach (var c in px) if (c.a < 0.5f) z++;
            return z / (float)px.Length;
        }
        const float Takt = 2.4f;      // Sekunden je Himmelsbild

        void Malen()
        {
            int x = kachel % Kacheln, y = kachel / Kacheln;
            wolken.SetFloat("_Groesse", groesse); cb.Clear(); cb.SetRenderTarget(rt[malt]);
            var p = new MaterialPropertyBlock(); p.SetVector("_Kachel", new Vector4(x, y, 1, 1) / Kacheln); p.SetVector("_GTWolke", new Vector4(versatzNeu.x, versatzNeu.y, 1 / WetterKachel, Bedeckung));
            cb.DrawProcedural(Matrix4x4.identity, wolken, 0, MeshTopology.Triangles, 6, 1, p);
            Graphics.ExecuteCommandBuffer(cb); gemalt++;
        }

        void Update()
        {
            if (wolken == null) { return; }
            if (stufe != Grafik.Stufe) Anwenden();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            versatz += wind * dt; misch += dt / Takt;
            Shader.SetGlobalVector("_GTWolke", new Vector4(versatz.x, versatz.y, 1 / WetterKachel, Bedeckung));
            // naechstes Himmelsbild Kachel fuer Kachel, im Takt der Ueberblendung
            int soll = Mathf.Min(Kacheln * Kacheln, Mathf.CeilToInt(misch * Kacheln * Kacheln));
            for (int n = 0; kachel < soll && n < 4; n++, kachel++) Malen();
            if (misch >= 1 && kachel >= Kacheln * Kacheln) { int a = fertigA; fertigA = fertigB; fertigB = malt; malt = a; kachel = 0; misch = 0; versatzNeu = versatz + wind * (2 * Takt); }
            himmel.SetTexture("_WolkeA", rt[fertigA]); himmel.SetTexture("_WolkeB", rt[fertigB]); himmel.SetFloat("_Misch", Mathf.Clamp01(misch)); himmel.SetFloat("_MitWolken", 1);
            Umgebung();
            var c = Camera.main; if (c) spiegel.transform.position = c.transform.position + Vector3.up * 2;
            if (!studio && Time.unscaledTime - spiegelZeit > (stufe >= 2 ? 1.5f : 12f)) { spiegelZeit = Time.unscaledTime; spiegel.RenderProbe(); }
        }

        /// <summary>Tageslicht der Fahrzeugauswahl ohne Ueberblendung einschalten.</summary>
        public void StudioSofort() { studio = true; zeit = 1; Umgebung(true); }

        /// <summary>Autos nutzen Unitys Licht: Himmel, Rueckwurf und Wolkenschatten am Ort des Spielers.</summary>
        void Umgebung(bool sofort = false)
        {
            // Fahrzeugauswahl immer in Tageslicht, auch wenn draussen Nacht ist
            if (studio != sonneStudio) { sonneStudio = studio; if (studio) SonneStellen(zurSonneTag, sonneTag); else SonneStellen(ZurSonne, SonneFarbe); }
            Color oben = studio ? himmelTag : Himmel, seite = (studio ? randTag : Rand) * 0.62f, unten = Nacht && !studio ? new Color(0.004f, 0.005f, 0.005f) : new Color(0.10f, 0.12f, 0.07f); float wolke = 1;
            var l = Landschaft.Aktuell;
            if (l && auto && !studio)
            {
                l.Hier(auto.position, out var a, out var b);
                oben = new Color(Himmel.r * a.w + a.x, Himmel.g * a.w + a.y, Himmel.b * a.w + a.z); seite = new Color(Rand.r * 0.55f * a.w + a.x + b.x * 0.5f, Rand.g * 0.55f * a.w + a.y + b.y * 0.5f, Rand.b * 0.55f * a.w + a.z + b.z * 0.5f); unten = new Color(b.x, b.y, b.z);
                wolke = Wolkenschatten(auto.position);
            }
            // nachts im Cockpit: schwaches Licht der Instrumente, sonst sieht man den Innenraum nicht
            var km = Camera.main; if (Nacht && !studio && km && km.nearClipPlane < 0.1f) { var i = new Color(0.075f, 0.085f, 0.105f); oben += i; seite += i; unten += i * 1.6f; }
            Shader.SetGlobalVector("_GTSpiegelW", new Vector4(stufe <= 0 ? 0 : Mathf.Max(2, stufe + 2 - Grafik.Sparen), studio ? 1 : 0, 0, 0));
            float k = sofort ? 1 : 1 - Mathf.Exp(-Time.unscaledDeltaTime * 8);
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, oben.gamma, k); RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, seite.gamma, k); RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, unten.gamma, k);
            zeit = Mathf.Lerp(zeit <= 0 ? 1 : zeit, wolke, k); sonne.intensity = (studio ? sonneTag.r : Staerke) * zeit;
            Shader.SetGlobalVector("_GTNah", new Vector4(QualitySettings.shadowDistance, zeit, Landschaft.Aktuell ? 1 : 0, 0));
        }
        /// <summary>Wie GTWolkenschatten im Shader.</summary>
        float Wolkenschatten(Vector3 p)
        {
            if (wetter == null) { var t = Landschaft.Bild("Wolkenkarte"); if (!t || !t.isReadable) return 1; wetter = t.GetPixels(); wn = t.width; }
            var s = ZurSonne; s.y = Mathf.Max(s.y, 0.2f); float x = (p.x + s.x / s.y * (1300 - p.y) + versatz.x) / WetterKachel, z = (p.z + s.z / s.y * (1300 - p.y) + versatz.y) / WetterKachel;
            float w = wetter[(int)(Mathf.Repeat(z, 1) * wn) % wn * wn + (int)(Mathf.Repeat(x, 1) * wn) % wn].r;
            return 1 - 0.55f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1 - Bedeckung - 0.02f, 1 - Bedeckung + 0.16f, w));
        }
    }

    /// <summary>Grafikstufe 0 Niedrig, 1 Mittel, 2 Hoch, 3 Ultra; auf Wunsch passt sie sich der gemessenen Bildrate an.</summary>
    public static class Grafik
    {
        public static readonly string[] Namen = { "Niedrig", "Mittel", "Hoch", "Ultra" };
        public static int Stufe = 1; public static bool Handy, Auto = true;
        static float summe, seit, scale = 1; static int bilder, nw, nh;
        /// <summary>0 bis 3: im laufenden Rennen weniger volle Autos und kuerzere Schatten, weil die Bildrate nicht reicht. Gilt nur bis zum naechsten Rennen.</summary>
        public static int Sparen; static int feld;
        public static void NeuesFeld() { Sparen = 0; feld = 0; summe = seit = 0; bilder = 0; }
        /// <summary>Feldgroesse steht fest: grosse Felder auf dem Handy bekommen kuerzere Schatten und hoechstens 1080 Zeilen.</summary>
        public static void FeldGroesse(int autos) { feld = autos; Anwenden(); if (Handy && autos > 20) Skalieren(scale); else if (Handy && gekappt) Skalieren(scale); }
        static bool gekappt;
        static void Skalieren(float s)
        {
            if (nh <= 0) return; float k = s; int kurz = Mathf.Min(nw, nh); gekappt = feld > 20 && kurz * s > 1080; if (gekappt) k = 1080f / kurz;
            int b = Mathf.RoundToInt(nw * k), h = Mathf.RoundToInt(nh * k); if (b != Screen.width || h != Screen.height) Screen.SetResolution(b, h, true);
        }

        public static void Init(bool handy, string arg)
        {
            Handy = Application.isMobilePlatform;
            Auto = PlayerPrefs.GetInt("grafik.auto", 1) == 1 && Handy;
            Stufe = Mathf.Clamp(PlayerPrefs.GetInt("grafik.stufe", handy ? 1 : 2), 0, 3);
            if (int.TryParse(arg, out int s)) { Stufe = Mathf.Clamp(s, 0, 3); Auto = false; }
            nw = Screen.width; nh = Screen.height;
            Anwenden();
        }
        public static void Setzen(int s, bool merken) { Stufe = Mathf.Clamp(s, 0, 3); if (merken) PlayerPrefs.SetInt("grafik.stufe", Stufe); Anwenden(); }
        static void Anwenden()
        {
            // Unitys Stufe "Medium" (Vorgabe auf Android) schaltet Spiegelungen zur Laufzeit ab: der Lack haette dort keinen Himmel
            QualitySettings.realtimeReflectionProbes = true;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.shadowDistance = Stufe switch { 0 => 45, 1 => 75, 2 => Handy ? 110 : 160, _ => 260 };
            if (Handy && feld > 20) QualitySettings.shadowDistance = Mathf.Min(QualitySettings.shadowDistance, 130 - 25 * Sparen);
            QualitySettings.shadowCascades = Handy ? (Stufe >= 2 ? 2 : 1) : Stufe >= 2 ? 4 : 2;
            QualitySettings.shadowResolution = Stufe switch { 0 => ShadowResolution.Medium, 1 => ShadowResolution.High, _ => ShadowResolution.VeryHigh };
            QualitySettings.antiAliasing = Stufe == 0 ? 0 : Handy && Stufe < 3 ? 2 : 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            QualitySettings.lodBias = Stufe == 0 ? 0.7f : 1f;
        }
        /// <summary>Im Rennen jedes Bild: reicht die Bildrate nicht, erst ferne Autos und Schatten sparen, dann (nur mit "Automatisch senken") Aufloesung und Stufe.</summary>
        public static void Messen(float dt)
        {
            if (!Handy || dt > 0.25f) { return; }
            summe += dt; bilder++; seit += dt;
            if (seit < (feld > 12 ? 2.5f : 5)) return;
            float fps = bilder / summe; summe = 0; bilder = 0; seit = 0;
            if (fps < 55 && feld > 12 && Sparen < 3) { Sparen++; Anwenden(); Debug.Log($"[Grafik] {fps:0} Bilder/s -> Feld sparsamer {Sparen}"); return; }
            if (fps >= 48 || !Auto) return;
            if (scale > 0.8f) { scale -= 0.15f; Skalieren(scale); }
            else if (Stufe > 0) { Setzen(Stufe - 1, true); }
            Debug.Log($"[Grafik] {fps:0} Bilder/s -> {Namen[Stufe]}, Aufloesung {scale * 100:0} %");
        }
    }
}
