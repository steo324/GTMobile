using UnityEngine;

namespace GT
{
    /// <summary>
    /// Handy-Eingabe: Lenken durch Neigen (Beschleunigungssensor) oder ueber Touch-Tasten, Gas und Bremse als
    /// Touch-Felder, dazu Tasten fuer Menue, Kamera, Zuruecksetzen und Schalten. Mehrere Finger gleichzeitig.
    /// Am PC/Editor: Maus wirkt wie ein Finger, Tastatur (WASD/Pfeile, E/Q, C, R) als Ersatz.
    /// Einstellungen liegen in PlayerPrefs.
    /// </summary>
    public partial class RaceInput : MonoBehaviour
    {
        public static RaceInput I;

        public enum Ctrl { Neigen, Tasten }
        public enum Zone { None, Gas, Brake, Left, Right, Menu, Camera, Reset, ShiftUp, ShiftDown, Drift }
        public const int Zonen = 11;

        // Einstellungen
        public Ctrl ctrl = Ctrl.Neigen;
        public float tiltMax = 28f;        // Neigung in Grad fuer vollen Einschlag
        public float tiltCenter;           // Nullstellung (Grad)
        public bool tiltInvert;
        public float tiltDead = 1.5f;      // Totzone in Grad
        public float steerSpeed = 3.2f;    // Tasten-Lenkung: Anstieg pro Sekunde
        public float carSpeed;             // m/s, setzt das Spiel
        public bool showShift;             // Schalttasten sichtbar (Handschaltung)
        public bool driftTaste = true;     // Drift-Taste sichtbar
        public float groesse = 1f;         // Groesse der Touch-Felder (0,8 bis 1,2)
        public float deckkraft = 0.6f;     // Deckkraft der Touch-Felder

        // Ausgaenge
        public float Steer, Throttle, Brake, Clutch, Handbrake;
        public bool Drift;                 // Taste gehalten
        public bool ShiftUp, ShiftDown, ResetCar, CameraNext, MenuTap;
        public float TiltDeg { get; private set; }

        // Umsehen: Finger, die neben den Touch-Feldern aufsetzen, bewegen die Kamera; zwei davon zoomen
        public Vector2 Look;                      // Wischweg in diesem Bild, Anteil der Bildschirmhoehe
        public float Zoom = 1f;                   // Faktor in diesem Bild (>1 = Finger auseinander)
        public bool Looking;
        public Rect lookBlock;                    // GUI-Bereich, in dem nicht umgesehen wird (Menue)
        int lookA = NoFinger, lookB = NoFinger;
        float pinch;
        Vector3 lastMouse;
        const int NoFinger = -99;

        // Zustand fuer die Anzeige
        public readonly bool[] held = new bool[16];

        float kbSteer, tilt, tilted, gas, brake;
        readonly bool[] prevHeld = new bool[16];

        const string P = "ctrl.";

        void Awake()
        {
            I = this;
            Input.multiTouchEnabled = true;
            Input.compensateSensors = true;
            ctrl = (Ctrl)PlayerPrefs.GetInt(P + "mode", 0);
            tiltMax = PlayerPrefs.GetFloat(P + "tiltMax", tiltMax);
            tiltCenter = PlayerPrefs.GetFloat(P + "tiltCenter", 0);
            tiltInvert = PlayerPrefs.GetInt(P + "tiltInvert", 0) == 1;
            steerSpeed = PlayerPrefs.GetFloat(P + "steerSpeed", steerSpeed);
            driftTaste = PlayerPrefs.GetInt(P + "drift", 1) == 1; groesse = PlayerPrefs.GetFloat(P + "groesse", groesse); deckkraft = PlayerPrefs.GetFloat(P + "deckkraft", deckkraft);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // Selbsttests laufen zu mehreren gleichzeitig: dort keine echten Geraete belegen
            PcStart(System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-selftest") >= 0 ? new Treiber() : Treiber.Neu());
        }

        public void Save()
        {
            PlayerPrefs.SetInt(P + "mode", (int)ctrl);
            PlayerPrefs.SetFloat(P + "tiltMax", tiltMax);
            PlayerPrefs.SetFloat(P + "tiltCenter", tiltCenter);
            PlayerPrefs.SetInt(P + "tiltInvert", tiltInvert ? 1 : 0);
            PlayerPrefs.SetFloat(P + "steerSpeed", steerSpeed);
            PlayerPrefs.SetInt(P + "drift", driftTaste ? 1 : 0); PlayerPrefs.SetFloat(P + "groesse", groesse); PlayerPrefs.SetFloat(P + "deckkraft", deckkraft);
            PcSave(); PlayerPrefs.Save();
        }

        /// <summary>Aktuelle Handyhaltung als Geradeaus speichern.</summary>
        public void CalibrateCenter() { tiltCenter = RawTilt(); Save(); }

        static float RawTilt()
        {
            Vector3 a = Input.acceleration;
            if (a.sqrMagnitude < 0.01f) return 0;
            // Querneigung um die Bildschirm-Normale, unabhaengig davon, wie weit das Handy nach hinten gekippt ist
            return Mathf.Atan2(a.x, -a.y) * Mathf.Rad2Deg;
        }

        // ---------- Layout (GUI-Koordinaten, Hoehe 1080) ----------
        public static float Scale => Screen.height / 1080f;
        public static float VW => Screen.width / Scale;

        static float SafeL => Screen.safeArea.xMin / Scale;
        static float SafeR => (Screen.width - Screen.safeArea.xMax) / Scale;

        public Rect ZoneRect(Zone z)
        {
            if (!touchAn) return Rect.zero;
            var r = ZoneRaw(z, VW);
            if (r.width > 0) r.x += r.center.x < VW / 2 ? SafeL : -SafeR;
            return r;
        }

        /// <summary>Lage der Felder auf einem Schirm der Breite W (Hoehe 1080). Rechte Spalte Gas, links daneben Bremse (Lenktasten) oder Drift (Neigen).</summary>
        public Rect ZoneRaw(Zone z, float W)
        {
            const float H = 1080f, Rand = 30, Luecke = 20;
            float k = groesse, pw = Mathf.Min(290f, W * 0.145f) * k, sch = 116 * k, gas = 440 * k, xg = W - pw - Rand, x2 = xg - Luecke - pw; bool tasten = ctrl == Ctrl.Tasten;
            float br = 300 * k, dr = 150 * k, li = 210 * k;
            switch (z)
            {
                case Zone.Gas: return new Rect(xg, H - Rand - gas, pw, gas);
                case Zone.Brake: return tasten ? new Rect(x2, H - Rand - br, pw, br) : new Rect(Rand, H - Rand - 380 * k, pw + 30, 380 * k);
                case Zone.Left: return tasten ? new Rect(Rand, H - Rand - 280 * k, li, 280 * k) : Rect.zero;
                case Zone.Right: return tasten ? new Rect(Rand + li + Luecke, H - Rand - 280 * k, li, 280 * k) : Rect.zero;
                case Zone.Drift: return !driftTaste ? Rect.zero : tasten ? new Rect(x2, H - Rand - br - Luecke - dr, pw, dr) : new Rect(x2, H - Rand - 240 * k, pw, 240 * k);
                case Zone.Menu: return new Rect(W - 136, 20, 112, 100);
                case Zone.Camera: return new Rect(W - 262, 20, 112, 100);
                case Zone.Reset: return new Rect(W - 388, 20, 112, 100);
                // Schalten: neben den Lenktasten uebereinander ueber dem linken Daumen, sonst links runter und rechts hoch
                case Zone.ShiftUp: return !showShift ? Rect.zero : tasten ? new Rect(Rand + li + Luecke, H - Rand - 280 * k - Luecke - sch, li, sch) : new Rect(x2, H - Rand - (driftTaste ? 240 * k + Luecke : 0) - sch, pw, sch);
                case Zone.ShiftDown: return !showShift ? Rect.zero : tasten ? new Rect(Rand, H - Rand - 280 * k - Luecke - sch, li, sch) : new Rect(Rand, H - Rand - 380 * k - Luecke - sch, pw + 30, sch);
            }
            return Rect.zero;
        }

        Zone Hit(Vector2 screen)
        {
            float s = Scale;
            var g = new Vector2(screen.x / s, (Screen.height - screen.y) / s);
            // auch knapp daneben trifft (25 Einheiten), bei zwei Nachbarn zaehlt das naehere Feld
            Zone best = Zone.None; float nah = 25f;
            for (int z = 1; z < Zonen; z++)
            {
                var r = ZoneRect((Zone)z);
                if (r.width <= 0) continue;
                float d = Mathf.Max(Mathf.Max(r.x - g.x, g.x - r.xMax), Mathf.Max(r.y - g.y, g.y - r.yMax));
                if (d < nah) { nah = d; best = (Zone)z; }
            }
            return best;
        }

        /// <summary>Tasten-Lenkung: bei hohem Tempo ruhiger, damit kurzes Antippen fein dosiert.</summary>
        public static float Ramp(float cur, float target, float speed, float dt, float carSpeed)
        {
            bool back = target == 0 || Mathf.Sign(target) != Mathf.Sign(cur);
            speed *= Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(10f, 60f, carSpeed));
            return Mathf.MoveTowards(cur, target, (back ? speed * 1.5f : speed) * dt);
        }

        bool LookStart(Vector2 screen)
        {
            var g = new Vector2(screen.x / Scale, (Screen.height - screen.y) / Scale);
            return Hit(screen) == Zone.None && !lookBlock.Contains(g);
        }

        void UpdateLook()
        {
            Look = Vector2.zero; Zoom = 1f;
            Vector2 pa = default, pb = default, da = default, db = default; bool a = false, b = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                bool up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                if (t.phase == TouchPhase.Began && LookStart(t.position))
                {
                    if (lookA == NoFinger) lookA = t.fingerId; else if (lookB == NoFinger) lookB = t.fingerId;
                }
                if (up) continue;
                Vector2 d = t.phase == TouchPhase.Began ? Vector2.zero : t.deltaPosition;
                if (t.fingerId == lookA) { a = true; pa = t.position; da = d; }
                else if (t.fingerId == lookB) { b = true; pb = t.position; db = d; }
            }
            if (!a) lookA = NoFinger;
            if (!b) lookB = NoFinger;
            if (a && b)
            {
                float dist = Vector2.Distance(pa, pb);
                if (pinch > 1f && dist > 1f) Zoom = dist / pinch;
                pinch = dist;
            }
            else { pinch = 0; Look = (a ? da : b ? db : Vector2.zero) / Screen.height; }
            Looking = a || b;

            // PC: rechte Maustaste ziehen, Mausrad zoomt
            if (Input.touchCount == 0)
            {
                if (Input.GetMouseButton(1) && !Input.GetMouseButtonDown(1)) { Look = (Input.mousePosition - lastMouse) / Screen.height; Looking = true; }
                if (Input.mouseScrollDelta.y != 0) Zoom = Mathf.Pow(1.1f, Input.mouseScrollDelta.y);
                lastMouse = Input.mousePosition;
            }
        }

        bool Tap(Zone z) => held[(int)z] && !prevHeld[(int)z];

        void Update()
        {
            System.Array.Copy(held, prevHeld, held.Length);
            System.Array.Clear(held, 0, held.Length);
            UpdateLook();
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                if (t.fingerId == lookA || t.fingerId == lookB) continue;   // wischt gerade, loest keine Taste aus
                held[(int)Hit(t.position)] = true;
            }
            bool mouse = Input.touchCount == 0 && Input.GetMouseButton(0);
            if (mouse) held[(int)Hit(Input.mousePosition)] = true;
            held[0] = false;

            float dt = Time.unscaledDeltaTime;

            // Tastatur (PC/Editor)
            float kbTarget = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
                           - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            bool kbGas = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
            bool kbBrake = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);

            // Tasten-Lenkung (Touch oder Tastatur): weich ansteigen, schnell zurueck
            float btnTarget = (held[(int)Zone.Right] ? 1 : 0) - (held[(int)Zone.Left] ? 1 : 0);
            if (kbTarget != 0) btnTarget = kbTarget;
            kbSteer = Ramp(kbSteer, btnTarget, steerSpeed, dt, carSpeed);

            // Neigen
            TiltDeg = Mathf.DeltaAngle(tiltCenter, RawTilt()) * (tiltInvert ? -1 : 1);
            float td = Mathf.Abs(TiltDeg) < tiltDead ? 0 : TiltDeg - Mathf.Sign(TiltDeg) * tiltDead;
            tilt = Mathf.Clamp(td / Mathf.Max(5f, tiltMax - tiltDead), -1, 1);
            tilted = Mathf.Lerp(tilted, tilt, 1f - Mathf.Exp(-dt * 18f));   // Sensorrauschen glaetten

            bool useTilt = ctrl == Ctrl.Neigen && SystemInfo.supportsAccelerometer && kbTarget == 0;
            Steer = useTilt ? tilted : kbSteer;

            // Pedale: kurze Rampe, damit ein Fingertipp nicht schlagartig Vollgas gibt
            bool g = held[(int)Zone.Gas] || kbGas, b = held[(int)Zone.Brake] || kbBrake;
            gas = Mathf.MoveTowards(gas, g ? 1 : 0, (g ? 5f : 10f) * dt);
            brake = Mathf.MoveTowards(brake, b ? 1 : 0, (b ? 8f : 12f) * dt);
            Throttle = gas; Brake = brake;
            Clutch = 0; Handbrake = 0; Drift = held[(int)Zone.Drift] || Input.GetKey(KeyCode.Space);

            ShiftUp = Tap(Zone.ShiftUp) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.LeftShift);
            ShiftDown = Tap(Zone.ShiftDown) || Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.LeftControl);
            ResetCar = Tap(Zone.Reset) || Input.GetKeyDown(KeyCode.R);
            CameraNext = Tap(Zone.Camera) || Input.GetKeyDown(KeyCode.C);
            MenuTap = Tap(Zone.Menu) || Input.GetKeyDown(KeyCode.Escape);   // Escape = Zurueck-Taste unter Android
            PcUpdate(dt, kbTarget != 0 || kbGas || kbBrake);
        }
    }
}
