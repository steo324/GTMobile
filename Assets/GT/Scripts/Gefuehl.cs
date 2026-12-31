using UnityEngine;

namespace GT
{
    /// <summary>
    /// Macht spuerbar, was das eigene Auto erlebt: Curbs, Wiese, Stoesse, Schalten. Speist Kamerawackeln (CarCamera), Ton (CarAudio) und
    /// die Vibration des Handys. Aendert nichts an der Physik.
    /// </summary>
    public class Gefuehl : MonoBehaviour
    {
        public static readonly string[] Namen = { "Aus", "Leicht", "Mittel", "Stark" };
        public static int Vibration = 3;
        public RaceCar car; public CarCamera cam; public CarAudio ton; public bool pause;
        public float curb, rau, stoss, knall;         // 0..1
        public int stoesse, knaller; public float maxCurb;
        public Vector3 g;                             // Beschleunigung in g, Autokoordinaten, geglaettet
        Vector3 vAlt, pAlt; int gang; float gasAlt, knallZeit;
        readonly Ruettler ruettler = new Ruettler();

        public void Auto(RaceCar c, CarAudio a) { car = c; ton = a; vAlt = Vector3.zero; pAlt = c.transform.position; g = Vector3.zero; curb = rau = stoss = knall = 0; gang = c.gear; }

        void FixedUpdate()
        {
            if (!car) return;
            float dt = Time.fixedDeltaTime; Vector3 v = car.rb.linearVelocity, p = car.rb.position, dv = v - vAlt; bool versetzt = (p - pAlt).magnitude > v.magnitude * dt * 2 + 1.5f; vAlt = v; pAlt = p;
            if (versetzt) { g = Vector3.zero; return; }
            var a = Vector3.ClampMagnitude(car.transform.InverseTransformDirection(dv / dt) / 9.81f, 4); g = Vector3.Lerp(g, a, 1 - Mathf.Exp(-dt * 7));
            float quer = new Vector2(dv.x, dv.z).magnitude;
            if (quer > 1.1f) { stoss = Mathf.Max(stoss, Mathf.Clamp01(quer / 9f + 0.15f)); stoesse++; ruettler.Stoss(Mathf.Clamp01(quer / 8f + 0.25f)); }
        }

        void Update()
        {
            if (!car) return;
            float dt = Time.deltaTime, tempo = car.rb.linearVelocity.magnitude; int nc = 0, nr = 0;
            foreach (var w in car.wheels) if (w.grounded) { if (w.surface == SurfaceType.Kerb) nc++; else if (w.surface == SurfaceType.Grass || w.surface == SurfaceType.Gravel) nr++; }
            float sc = nc == 0 ? 0 : Mathf.Clamp01(0.45f + 0.28f * nc) * Mathf.Clamp01(tempo / 22f), sr = nr == 0 ? 0 : Mathf.Clamp01(0.25f + 0.19f * nr) * Mathf.Clamp01(tempo / 20f);
            curb = Mathf.MoveTowards(curb, sc, dt * (sc > curb ? 25 : 9)); rau = Mathf.MoveTowards(rau, sr, dt * 8); maxCurb = Mathf.Max(maxCurb, curb);
            stoss *= Mathf.Exp(-dt * 7); knall *= Mathf.Exp(-dt * 16);
            // Fehlzuendung beim Hochschalten und wenn man bei hoher Drehzahl vom Gas geht
            knallZeit -= dt; bool hoch = car.gear > gang && gang > 0, weg = gasAlt > 0.6f && car.throttleIn < 0.2f && car.rpm > car.limiterRpm * 0.62f; gang = car.gear; gasAlt = Mathf.MoveTowards(gasAlt, car.throttleIn, dt * 6); if (car.throttleIn > gasAlt) gasAlt = car.throttleIn;
            if ((hoch && car.throttleIn > 0.5f || weg) && knallZeit <= 0) { knall = 1; knallZeit = 0.22f; knaller++; if (hoch) ruettler.Kurz(24, 0.35f); }
            if (ton) { ton.curb = curb; ton.knall = knall; } if (cam) CarAudio.innen = cam.mode == CarCamera.Mode.Cockpit;
            if (cam) { cam.g = g; cam.wackeln = Mathf.Clamp01(curb * 0.75f + rau * 0.55f + stoss) + Mathf.Clamp01((tempo - 35) / 50f) * 0.09f; }
#if !UNITY_ANDROID || UNITY_EDITOR
            ruettler.Takt();
#endif
            ruettler.Dauer(pause || Time.timeScale == 0 ? 0 : Mathf.Max(curb, rau * 0.45f), tempo, dt);
        }
        /// <summary>Knapp an einem anderen Auto vorbei: kurzer Ruck in Kamera und Hand.</summary>
        public void Vorbei(float nah) { stoss = Mathf.Max(stoss, 0.12f + 0.22f * nah); ruettler.Kurz(28, 0.3f + 0.5f * nah); }
        void OnApplicationPause(bool p) { if (p) { ruettler.Aus(); Lernen.Sichern(); } }
        void OnApplicationQuit() => Lernen.Sichern();
        void OnApplicationFocus(bool f) { if (!f) ruettler.Aus(); }
        void OnDestroy() => ruettler.Aus();
        public void Probe() => ruettler.Stoss(0.8f);
        public bool Laeuft => ruettler.stufe > 0; public int Befehle => ruettler.befehle; public string Fehler => ruettler.fehler;
    }

    /// <summary>
    /// Vibrationsmotor: auf Curbs laeuft ein sich wiederholendes Muster, das nur bei Aenderung neu gestartet wird (kein Aufruf je Bild).
    /// Am PC zaehlt es nur mit, damit der Test die Ausloesung pruefen kann.
    /// </summary>
    class Ruettler
    {
        public int stufe, befehle; public string fehler = "";
        int takt; float sperre, seit; static readonly float[] Kraft = { 0, 0.45f, 0.72f, 1f };
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject motor, art; AndroidJavaClass effekt; bool bereit, regelbar;
        bool Start()
        {
            if (bereit) return motor != null;
            bereit = true;
            try
            {
                using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                motor = act.Call<AndroidJavaObject>("getSystemService", "vibrator"); if (motor != null && !motor.Call<bool>("hasVibrator")) motor = null;
                if (motor == null) return false;
                regelbar = motor.Call<bool>("hasAmplitudeControl"); effekt = new AndroidJavaClass("android.os.VibrationEffect");
                using var b = new AndroidJavaObject("android.media.AudioAttributes$Builder"); using var b2 = b.Call<AndroidJavaObject>("setUsage", 14); art = b2.Call<AndroidJavaObject>("build");   // 14 = Spiel
            }
            catch (System.Exception e) { fehler = e.Message; Debug.LogWarning("Vibration: " + e.Message); motor = null; }
            return motor != null;
        }
        /// <summary>Nie ausgefuehrt: nur dieser Verweis laesst Unity die Berechtigung VIBRATE eintragen.</summary>
        public static void Berechtigung() => Handheld.Vibrate();
        void Senden(System.Func<AndroidJavaObject> bau)
        {
            if (!Start()) return;
            try { using var e = bau(); motor.Call("vibrate", e, art); } catch (System.Exception x) { fehler = x.Message; Debug.LogWarning("Vibration: " + x.Message); motor = null; }
        }
        void Einmal(int ms, int staerke) => Senden(() => effekt.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, regelbar ? staerke : -1));
        void Muster(int an, int aus, int staerke) => Senden(() => regelbar
            ? effekt.CallStatic<AndroidJavaObject>("createWaveform", new long[] { an, aus }, new int[] { staerke, staerke / 5 }, 0)
            : effekt.CallStatic<AndroidJavaObject>("createWaveform", new long[] { 0, an, aus }, 1));
        void Stopp() { if (motor != null) try { motor.Call("cancel"); } catch { } }
#else
        // PC: Motoren des Xbox-Gamepads, solange damit gefahren wird
        float endet = -1; bool laeuft;
        void Motor(float tief, float hoch) { var i = RaceInput.I; if (!i || i.treiber == null || i.PadNr < 0 || i.PadNr > 3) return; if (tief + hoch > 0 && i.quelle != RaceInput.Quelle.Pad) return; laeuft = tief + hoch > 0; i.treiber.PadMotor(i.PadNr, tief * i.padVibration, hoch * i.padVibration); }
        void Einmal(int ms, int staerke) { Motor(staerke / 255f, ms < 40 ? staerke / 255f : staerke / 400f); endet = Time.unscaledTime + Mathf.Max(ms, 60) * 0.001f; }
        void Muster(int an, int aus, int staerke) { Motor(staerke / 600f, staerke / 330f); endet = -1; }
        void Stopp() { Motor(0, 0); endet = -1; }
        public void Takt() { if (laeuft && endet > 0 && Time.unscaledTime > endet) Stopp(); }
#endif
        static int Amp(float s) => Mathf.Clamp(Mathf.RoundToInt(255 * s * Kraft[Gefuehl.Vibration]), 1, 255);

        public void Stoss(float s) { if (Gefuehl.Vibration == 0 || sperre > 0.06f) return; int ms = Mathf.RoundToInt(50 + 170 * s); Einmal(ms, Amp(s)); befehle++; sperre = ms * 0.001f; stufe = 0; }
        public void Kurz(int ms, float s) { if (Gefuehl.Vibration == 0 || stufe > 0 || sperre > 0) return; Einmal(ms, Amp(s)); befehle++; sperre = ms * 0.001f; }
        public void Dauer(float s, float tempo, float dt)
        {
            seit += dt; if (sperre > 0) { sperre -= dt; return; }
            int neu = Gefuehl.Vibration == 0 || s < 0.08f ? 0 : Mathf.Clamp(Mathf.CeilToInt(s * 4), 1, 4), t = tempo > 45 ? 2 : tempo > 25 ? 1 : 0;
            if (neu == 0) { if (stufe > 0) Aus(); return; }
            if (neu == stufe && t == takt || stufe > 0 && seit < 0.12f) return;
            stufe = neu; takt = t; seit = 0; befehle++; Muster(t == 2 ? 22 : t == 1 ? 30 : 42, t == 2 ? 16 : t == 1 ? 24 : 36, Amp(0.28f + 0.18f * neu));
        }
        public void Aus() { if (stufe == 0 && sperre <= 0) return; stufe = 0; sperre = 0; Stopp(); }
    }

    /// <summary>Bildnachbearbeitung ab Stufe Mittel: harter Kontrast, kraeftige Farben, dunkle Ecken, auf Wunsch leichte Unschaerfe am Rand bei Tempo.</summary>
    [RequireComponent(typeof(Camera))]
    public class Nachbild : MonoBehaviour
    {
        // Unschaerfe: auf Wunsch des Users (2026-12) standardmaessig aus
        public static bool An = true, Unschaerfe; public CarCamera cam; public float tempo; Material mat;
        void Start() { var m = Resources.Load<Material>("ShaderRefs/Nachbild"); if (m) mat = new Material(m); Pruefen(); }
        Camera eigene;
        void Pruefen() { bool e = An && mat && Grafik.Stufe > 0; enabled = e; if (!eigene) eigene = GetComponent<Camera>(); if (eigene.allowHDR != e) eigene.allowHDR = e; }
        // nur die Hauptkamera hat vollen Helligkeitsumfang; Spiegel und Vorschaubilder begrenzen den Himmel selbst
        void OnPreRender() => Shader.SetGlobalFloat(HDR, 1);
        void OnPostRender() => Shader.SetGlobalFloat(HDR, 0);
        void OnDisable() => Shader.SetGlobalFloat(HDR, 0);
        static readonly int HDR = Shader.PropertyToID("_GTHDR"); float hell = 1.25f;
        public void Stellen(float v, bool menue)
        {
            Pruefen(); if (!mat) return;
            tempo = Mathf.Clamp01((v - 22) / 55f); bool innen = cam.mode == CarCamera.Mode.Cockpit, frei = cam.yaw != 0 || cam.pitch != 0;
            // im Cockpit nur ganz wenig Unschaerfe, sonst verschwimmt der Innenraum
            float w = menue || frei || !Unschaerfe ? 0 : 0.4f * tempo * (innen ? 0.012f : cam.mode == CarCamera.Mode.Verfolger || cam.mode == CarCamera.Mode.Weit ? 0.055f : 0.045f) + (Unschaerfe && !menue && !frei ? (innen ? 0.002f : 0.005f) * cam.wackeln * tempo : 0);
            mat.SetVector("_Werte", new Vector4(w, (0.26f + 0.06f * tempo) * (innen ? 0.6f : 1), 1.13f, Umwelt.Nacht ? 0.16f : 0.40f)); hell = Mathf.Lerp(hell, innen ? 1.75f : 1.25f, Time.unscaledDeltaTime * 3);
            mat.SetVector("_Mitte", new Vector4(0.5f, innen ? 0.56f : 0.55f, Schein ? (Umwelt.Abend ? 0.40f : Umwelt.Nacht ? 0.30f : 0.14f) : 0, hell));
        }
        /// <summary>Lichtschein um Sonne, Lampen und Glanzpunkte ab Stufe Hoch: vier kleine Bilder hinunter und wieder hinauf.</summary>
        static bool Schein => Grafik.Stufe >= 2 && Grafik.Sparen < 2;
        readonly RenderTexture[] kl = new RenderTexture[5];
        void OnRenderImage(RenderTexture a, RenderTexture b)
        {
            if (!mat) { Graphics.Blit(a, b); return; }
            if (!Schein) { Graphics.Blit(a, b, mat, 0); return; }
            var f = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float) ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.Default; int w = a.width / 4, h = a.height / 4;
            for (int i = 0; i < kl.Length; i++) { kl[i] = RenderTexture.GetTemporary(Mathf.Max(4, w >> i), Mathf.Max(4, h >> i), 0, f); kl[i].filterMode = FilterMode.Bilinear; kl[i].wrapMode = TextureWrapMode.Clamp; Graphics.Blit(i == 0 ? a : kl[i - 1], kl[i], mat, i == 0 ? 1 : 2); }
            for (int i = kl.Length - 1; i > 0; i--) Graphics.Blit(kl[i], kl[i - 1], mat, 3);
            mat.SetTexture("_Glanz", kl[0]); Graphics.Blit(a, b, mat, 0); for (int i = 0; i < kl.Length; i++) RenderTexture.ReleaseTemporary(kl[i]);
        }
    }
}
