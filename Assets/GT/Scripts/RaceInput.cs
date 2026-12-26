using UnityEngine;

namespace GT
{
    /// <summary>
    /// Handy-Eingabe: Lenken durch Neigen (Beschleunigungssensor) oder ueber Touch-Tasten, Gas und Bremse als
    /// Touch-Felder, dazu Tasten fuer Menue, Kamera, Zuruecksetzen und Schalten. Mehrere Finger gleichzeitig.
    /// Am PC/Editor: Maus wirkt wie ein Finger, Tastatur (WASD/Pfeile, E/Q, C, R) als Ersatz.
    /// Einstellungen liegen in PlayerPrefs.
    /// </summary>
    public class RaceInput : MonoBehaviour
    {
        public static RaceInput I;

        public enum Ctrl { Neigen, Tasten }
        public enum Zone { None, Gas, Brake, Left, Right, Menu, Camera, Reset, ShiftUp, ShiftDown }

        // Einstellungen
        public Ctrl ctrl = Ctrl.Neigen;
        public float tiltMax = 28f;        // Neigung in Grad fuer vollen Einschlag
        public float tiltCenter;           // Nullstellung (Grad)
        public bool tiltInvert;
        public float tiltDead = 1.5f;      // Totzone in Grad
        public float steerSpeed = 3.2f;    // Tasten-Lenkung: Anstieg pro Sekunde
        public float carSpeed;             // m/s, setzt das Spiel
        public bool showShift;             // Schalttasten sichtbar (Handschaltung)

        // Ausgaenge
        public float Steer, Throttle, Brake, Clutch, Handbrake;
        public bool ShiftUp, ShiftDown, ResetCar, CameraNext, MenuTap;
        public float TiltDeg { get; private set; }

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
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        public void Save()
        {
            PlayerPrefs.SetInt(P + "mode", (int)ctrl);
            PlayerPrefs.SetFloat(P + "tiltMax", tiltMax);
            PlayerPrefs.SetFloat(P + "tiltCenter", tiltCenter);
            PlayerPrefs.SetInt(P + "tiltInvert", tiltInvert ? 1 : 0);
            PlayerPrefs.SetFloat(P + "steerSpeed", steerSpeed);
            PlayerPrefs.Save();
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
            var r = ZoneRaw(z);
            if (r.width > 0) r.x += r.center.x < VW / 2 ? SafeL : -SafeR;
            return r;
        }

        Rect ZoneRaw(Zone z)
        {
            float W = VW, H = 1080f;
            float pw = Mathf.Min(300f, W * 0.15f);
            switch (z)
            {
                case Zone.Gas: return new Rect(W - pw - 30, H - 520, pw, 490);
                case Zone.Brake:
                    return ctrl == Ctrl.Tasten ? new Rect(W - 2 * pw - 50, H - 360, pw, 330) : new Rect(30, H - 420, pw + 40, 390);
                case Zone.Left: return ctrl == Ctrl.Tasten ? new Rect(30, H - 330, 230, 300) : Rect.zero;
                case Zone.Right: return ctrl == Ctrl.Tasten ? new Rect(280, H - 330, 230, 300) : Rect.zero;
                case Zone.Menu: return new Rect(W - 150, 20, 130, 110);
                case Zone.Camera: return new Rect(W - 290, 20, 130, 110);
                case Zone.Reset: return new Rect(W - 430, 20, 130, 110);
                case Zone.ShiftUp: return showShift ? new Rect(W - pw - 30, H - 680, pw, 140) : Rect.zero;
                case Zone.ShiftDown:
                    return !showShift ? Rect.zero : ctrl == Ctrl.Tasten ? new Rect(W - 2 * pw - 50, H - 520, pw, 140) : new Rect(30, H - 580, pw + 40, 140);
            }
            return Rect.zero;
        }

        Zone Hit(Vector2 screen)
        {
            float s = Scale;
            var g = new Vector2(screen.x / s, (Screen.height - screen.y) / s);
            for (int z = 1; z < 10; z++)
            {
                var r = ZoneRect((Zone)z);
                if (r.width <= 0) continue;
                // etwas groesser als gezeichnet, damit man auch knapp daneben trifft
                if (new Rect(r.x - 25, r.y - 25, r.width + 50, r.height + 50).Contains(g)) return (Zone)z;
            }
            return Zone.None;
        }

        /// <summary>Tasten-Lenkung: bei hohem Tempo ruhiger, damit kurzes Antippen fein dosiert.</summary>
        public static float Ramp(float cur, float target, float speed, float dt, float carSpeed)
        {
            bool back = target == 0 || Mathf.Sign(target) != Mathf.Sign(cur);
            speed *= Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(10f, 60f, carSpeed));
            return Mathf.MoveTowards(cur, target, (back ? speed * 1.5f : speed) * dt);
        }

        bool Tap(Zone z) => held[(int)z] && !prevHeld[(int)z];

        void Update()
        {
            System.Array.Copy(held, prevHeld, held.Length);
            System.Array.Clear(held, 0, held.Length);
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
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
            Clutch = 0; Handbrake = 0;

            ShiftUp = Tap(Zone.ShiftUp) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.LeftShift);
            ShiftDown = Tap(Zone.ShiftDown) || Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.LeftControl);
            ResetCar = Tap(Zone.Reset) || Input.GetKeyDown(KeyCode.R);
            CameraNext = Tap(Zone.Camera) || Input.GetKeyDown(KeyCode.C);
            MenuTap = Tap(Zone.Menu) || Input.GetKeyDown(KeyCode.Escape);   // Escape = Zurueck-Taste unter Android
        }
    }
}
