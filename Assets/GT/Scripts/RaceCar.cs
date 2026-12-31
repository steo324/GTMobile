using UnityEngine;

namespace GT
{
    /// <summary>
    /// Eigene Fahrphysik fuer einen GT3-Rennwagen (Heckantrieb, Slicks, Abtrieb, ABS/Traktionskontrolle): Raycast-Federung mit Stabi, Reifen nach vereinfachter Magic Formula
    /// mit Reibkreis, Radrotation mit Unterschritten (stabil auch im Stand), Motor/Getriebe/Kupplung.
    /// Liefert das Rueckstellmoment der Vorderraeder fuer das Force Feedback.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public partial class RaceCar : MonoBehaviour
    {
        public class Wheel
        {
            public Vector3 mount;          // Federbein oben (lokal)
            public bool front, left;
            public float omega, spin, compression, prevCompression, compVel;
            public bool grounded;
            public Vector3 contact, normal, fwd, right;
            public float fz, fx, fy, sx, sy, sNorm, vx;
            public SurfaceType surface;
            public SurfaceProps props;
            public float drive, brake, rippe;
            public Transform visual;
            public Transform knuckle;      // lenkt mit, dreht nicht (Bremssattel)
            public float roughPhase;
            public float toe, camber;      // verbogenes Fahrwerk (Grad)
            public Vector3 offset;         // verschobenes Rad (nur Optik)
            public float platt;            // geplatzter Reifen: 0 heil .. 1 platt, darueber faehrt es auf der Felge
            public bool ab;                // abgerissen: traegt, lenkt und treibt nicht mehr
            public bool boden; public RaycastHit strahl;      // Federungsstrahl dieses Schritts
        }

        // Unfallschaden (setzt CarDamage)
        public CarDamage damage;
        [HideInInspector] public float dmgPower = 1f, dmgAero = 1f;
        [System.NonSerialized] public int blinkt;    // -1 links, 1 rechts
        [HideInInspector] public bool kaputt;        // Totalschaden: Motor aus, nur noch rollen und bremsen

        // --- Abmessungen / Fahrwerk ---
        public float mass = 1300f;
        public float wheelRadius = 0.345f;
        public float wheelInertia = 1.6f;
        public float suspLength = 0.16f;
        public float springFront = 120000f, springRear = 135000f;   // Heckmotor: hinten mehr Last
        public float bumpDamp = 7000f, reboundDamp = 9000f;
        public float arbFront = 40000f, arbRear = 25000f;   // vorn steifer: stabiles Heck
        public float maxSteerDeg = 20f;
        public float brakeTorqueMax = 2400f;   // pro Rad (mal Verteilung*2): reicht auch mit vollem Abtrieb zum Blockieren
        public float brakeBias = 0.66f;          // vorn: Heck bleibt beim Anbremsen in der Kurve stabil
        public float handbrakeTorque = 0f;

        // --- Motor / Getriebe ---
        public float idleRpm = 1500f, limiterRpm = 9000f;
        public float[] gears = { 3.15f, 2.30f, 1.82f, 1.50f, 1.27f, 1.10f };
        public float reverseRatio = 3.0f, finalDrive = 3.4f;
        public bool automatic = true;
        public bool steerAssist = true;
        public bool speedSteer = false;         // Spieler: weniger Radeinschlag bei hohem Tempo (Lenkrad wirkt ruhiger)
        public float rearTorqueSplit = 1f;      // Heckantrieb
        public float torqueScale = 1f;          // je Automodell / KI-Staerke
        public int abs = 1;                     // ABS: 0 aus, 1 an
        public int tc = 2;                      // Traktionskontrolle: 0 aus, 1..3 (3 = stark)
        public float downforce = 1.8f;          // N je (m/s)^2 (bei 250 km/h knapp 9 kN)
        public float aeroBalance = 0.42f;       // Anteil Abtrieb vorn
        public float dragCoef = 0.54f;          // 0,5 * rho * cw * A
        public float gripScale = 1f;            // KI-Staerke / Reifenzustand
        public bool absActive, tcActive;        // fuer HUD-Lampen

        // --- Eingaben (vom Spiel bzw. KI-Fahrer gesetzt) ---
        [HideInInspector] public float steerIn, throttleIn, brakeIn, clutchIn, handbrakeIn;
        [System.NonSerialized] public float lenkAnzeige = float.NaN;      // echter Winkel des angeschlossenen Lenkrads, sonst NaN
        public float LenkGrad => float.IsNaN(lenkAnzeige) ? steerIn * 190f : lenkAnzeige;
        [HideInInspector] public bool inputLocked;   // Start-Countdown: Bremse fest

        // --- Zustand ---
        public Wheel[] wheels;
        public Rigidbody rb;
        public int gear = 1;                    // -1 R, 0 N, 1..6
        public float rpm = 1000f;
        public float steerAngle;
        public float speedKmh;
        public float alignTorque;               // Rueckstellmoment Lenkachse (Nm, + = nach rechts)
        public float frontRoadKick;             // Stoesse von der Strasse an der Lenkung
        public float frontSlip;                 // groesster normierter Schlupf vorne
        public float avgSlip;
        public bool shiftCut;
        float shiftTimer, revTimer;
        public float distanceDriven;

        public RemoteDrive remote;                   // Mehrspieler: Auto wird auf einem anderen Geraet gerechnet

        [System.NonSerialized] public System.Action<RaceCar, float> abspiel;      // Replay: setzt Tempo, Drehung und Bedienung
        void RemoteStep(float dt)
        {
            if (abspiel != null) { abspiel(this, dt); float r = avgSlip, vf = Vector3.Dot(rb.linearVelocity, transform.forward); speedKmh = rb.linearVelocity.magnitude * 3.6f; Lage(); for (int i = 0; i < 4; i++) { Suspension(wheels[i], hoch, dt); wheels[i].omega = vf / wheelRadius; wheels[i].sNorm = r; } return; }
            remote.Step(this, dt);
            Vector3 v = rb.linearVelocity; var s = remote.st;
            float vl = Vector3.Dot(v, transform.forward), vq = Mathf.Abs(Vector3.Dot(v, transform.right));
            speedKmh = v.magnitude * 3.6f; avgSlip = Mathf.Clamp(vq / 4f, 0, 2);
            if (s != null) { rpm = s.rpm; gear = s.gear; throttleIn = s.throttle; brakeIn = s.brake; steerAngle = s.steer; }
            Lage(); for (int i = 0; i < 4; i++) { Suspension(wheels[i], hoch, dt); wheels[i].omega = vl / wheelRadius; wheels[i].sNorm = avgSlip; }
        }

        public System.Action<float> OnPhysicsStep;   // z. B. Force Feedback (dt)

        const int SubSteps = 8;
        public const int RaycastMask = ~(1 << 2);           // Auto liegt auf "Ignore Raycast"

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0;
            rb.angularDamping = 0.05f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass = new Vector3(0, 0.30f, -0.15f);  // tief, hinten (Heckmotor)
            rb.inertiaTensor = new Vector3(1500f, 2100f, 450f);
            rb.inertiaTensorRotation = Quaternion.identity;
            rb.maxAngularVelocity = 30f;

            float tf = 0.82f, tr = 0.82f, zf = 1.23f, zr = -1.23f, y = 0.39f;
            wheels = new[]
            {
                new Wheel { mount = new Vector3(-tf, y, zf), front = true, left = true },
                new Wheel { mount = new Vector3( tf, y, zf), front = true, left = false },
                new Wheel { mount = new Vector3(-tr, y, zr), front = false, left = true },
                new Wheel { mount = new Vector3( tr, y, zr), front = false, left = false },
            };
            for (int i = 0; i < 4; i++) wheels[i].roughPhase = i * 17.3f;
        }

        // Fahrzeugklasse
        public CarSpec spec;
        public float wheelbase = 2.46f, frontShare = 0.44f;
        public int cylinders = 6; public bool strom;

        /// <summary>
        /// Fahrwerk, Motor, Bremsen und Aerodynamik aus den technischen Daten (nach ApplyModel). Alles ist relativ zum
        /// abgestimmten GT3 gerechnet: mit dessen Daten kommen genau die Grundwerte heraus.
        /// </summary>
        public void ApplySpec(CarSpec s, CarModel m)
        {
            spec = s;
            wheelbase = m.wheelCenters[0].z - m.wheelCenters[2].z;
            frontShare = s.front;
            mass = s.mass; rb.mass = mass;
            float mr = mass / 1300f, wr = wheelbase / 2.46f;
            rb.centerOfMass = new Vector3(0, s.cgY, (s.front - 0.5f) * wheelbase);
            rb.inertiaTensor = new Vector3(1500f * wr * wr, 2100f * wr * wr, 450f) * mr;

            limiterRpm = s.limiter; idleRpm = s.idle;
            gears = s.MakeGears(wheelRadius, out finalDrive);
            reverseRatio = gears[0] * 0.95f;
            torqueScale = s.kw / 415f * (9000f / s.limiter);
            cylinders = s.cyl; strom = s.strom;
            rearTorqueSplit = s.drive;

            gripScale = s.grip; downforce = s.downforce; dragCoef = s.drag;
            aeroBalance = Mathf.Clamp(s.front - 0.02f, 0.3f, 0.6f);
            // Radlast bei 60 m/s im Verhaeltnis zum GT3: danach richten sich Federn und Bremsen
            float load = (mass * 9.81f + s.downforce * 3600f) / (1300f * 9.81f + 1.8f * 3600f);
            springFront = 240000f * (s.front + 0.06f) * load * s.stiff;
            springRear = 135000f / 0.56f * (1f - s.front) * load * s.stiff;
            float dmp = Mathf.Sqrt(load * s.stiff * mr);
            bumpDamp = 7000f * dmp; reboundDamp = 9000f * dmp;
            arbFront = 40000f * load * s.stiff; arbRear = 25000f * load * s.stiff;
            if (s.drive <= 0) { arbFront *= 0.8f; arbRear *= 1.25f; }      // Fronttriebler: weniger Untersteuern
            brakeTorqueMax = 2400f * load * s.grip * wheelRadius / 0.345f;
            brakeBias = Mathf.Clamp(s.front + 0.22f, 0.6f, 0.8f);
            maxSteerDeg = Mathf.Clamp(20f * wr, 20f, 28f);

            for (int i = 0; i < 4; i++)
            {
                Vector3 c = m.wheelCenters[i];
                wheels[i].mount = new Vector3(c.x, c.y + suspLength - RestComp(wheels[i].front), c.z);
            }
        }

        /// <summary>Radpositionen, Radius, Masse und Leistung vom Automodell uebernehmen (nach Awake).</summary>
        public void ApplyModel(CarModel m)
        {
            wheelRadius = m.wheelRadius;
            mass = m.massKg; rb.mass = mass;
            torqueScale = m.powerScale;
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = m.wheelCenters[i];
                wheels[i].mount = new Vector3(c.x, c.y + suspLength - RestComp(wheels[i].front), c.z);
            }
        }

        // Einfederung im Stand (Heckmotor: hinten ~56 % der Last)
        public float RestComp(bool front) => mass * 9.81f * (front ? frontShare : 1f - frontShare) * 0.5f / (front ? springFront : springRear);

        public void ResetState()
        {
            schleuder = 0; drift = driftIn = driftZeit = bahn = 0; velVor = Vector3.zero;
            foreach (var w in wheels) { w.omega = 0; w.compression = w.prevCompression = RestComp(w.front); }
            rpm = idleRpm;
            gear = 1;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        /// <summary>Sofort mit diesem Tempo rollen, Raeder und Gang passend.</summary>
        public void Anrollen(Vector3 v)
        {
            rb.linearVelocity = v; float w = v.magnitude / wheelRadius; foreach (var r in wheels) r.omega = w;
            gear = 1; while (gear < gears.Length && w * Ratio(gear) * 9.549f > limiterRpm * 0.8f) gear++;
            rpm = Mathf.Clamp(w * Ratio(gear) * 9.549f, idleRpm, limiterRpm);
        }

        float Ratio(int g)
        {
            if (g > 0) return gears[Mathf.Min(g, gears.Length) - 1] * finalDrive;
            if (g < 0) return -reverseRatio * finalDrive;
            return 0;
        }

        public float EngineTorque(float rpm) => dmgPower * (fahrer && fahrer.active ? fahrer.kraft * (1 + 0.07f * fahrer.Druck) : 1f) * RawTorque(rpm);

        float RawTorque(float rpm)
        {
            rpm *= 9000f / limiterRpm;   // Kurve ueber die Drehzahlgrenze normiert
            // 4,2-l-Sechszylinder-Sauger, ~550 PS
            float[] r = { 0, 1500, 3000, 4500, 6000, 7000, 8000, 8800, 9200 };
            float[] t = { 270, 360, 440, 485, 505, 500, 480, 450, 0 };
            for (int i = 1; i < r.Length; i++)
                if (rpm < r[i]) return Mathf.Lerp(t[i - 1], t[i], (rpm - r[i - 1]) / (r[i] - r[i - 1]));
            return 0;
        }

        float mfC = -1, mfB;
        float MF(float s, float C)
        {
            // normierte Magic Formula: Maximum 1 bei s = 1
            if (C != mfC) { mfC = C; mfB = Mathf.Tan(Mathf.PI / (2f * C)); }
            float B = mfB;
            float f = Mathf.Sin(C * Mathf.Atan(B * s));
            // Gleitreibung: auch voll blockiert/rutschend bleibt ein Grossteil der Haftung
            return s > 1f ? Mathf.Max(f, simcade ? 0.94f : 0.8f) : f;
        }

        public void Shift(int dir)
        {
            int ng = Mathf.Clamp(gear + dir, -1, gears.Length);
            if (ng == gear) return;
            gear = ng;
            shiftTimer = 0.12f;
        }

        // Lage und Bewegung zu Beginn des Schritts; alle Kraefte werden gesammelt und in einem Aufruf uebergeben (gleiches Ergebnis, viel weniger Aufrufe)
        Vector3 ort, vor, seit, hoch, com, vel0, dreh0, sumF, sumM; Quaternion rot;
        Vector3 gutOrt, gutTempo; Quaternion gutDreh = Quaternion.identity; bool gut; public static int gerettet; public float letzterStoss;
        static bool Echt(Vector3 v) => float.IsFinite(v.x + v.y + v.z) && v.sqrMagnitude < 1e8f;
        /// <summary>PhysX liefert nach ineinander verkeilten Autos selten ungueltige Werte (NaN): dann zurueck auf den letzten gueltigen Zustand.</summary>
        void Pruefen()
        {
            Vector3 p = rb.position, v = rb.linearVelocity, w = rb.angularVelocity;
            if (Echt(p) && Echt(v) && Echt(w)) { gutOrt = p; gutDreh = rb.rotation; gutTempo = v; gut = true; return; }
            if (!gut) return; gerettet++;
            Debug.LogWarning($"[Physik] {name}: ungueltig, Ort {p}, Tempo {v}, Drehung {w}; davor Ort {gutOrt}, Tempo {gutTempo}, Kraft {sumF}, Moment {sumM}, Stoss {letzterStoss}, Traegheit {rb.inertiaTensor}, Boxen {string.Join(" ", System.Array.ConvertAll(GetComponents<BoxCollider>(), b => b.size.ToString() + b.center))}");
            rb.position = gutOrt; rb.rotation = gutDreh; transform.SetPositionAndRotation(gutOrt, gutDreh); rb.linearVelocity = rb.angularVelocity = Vector3.zero;
            foreach (var r in wheels) { r.omega = r.compression = r.prevCompression = 0; }
            if (!float.IsFinite(rpm)) rpm = idleRpm;
        }

        public void Lage()
        {
            Pruefen();
            transform.GetPositionAndRotation(out ort, out rot); vor = rot * Vector3.forward; seit = rot * Vector3.right; hoch = rot * Vector3.up;
            com = rb.worldCenterOfMass; vel0 = rb.linearVelocity; dreh0 = rb.angularVelocity; sumF = sumM = Vector3.zero;
        }
        Vector3 Welt(Vector3 l) => ort + rot * l;
        Vector3 Tempo(Vector3 p) => vel0 + Vector3.Cross(dreh0, p - com);
        void Kraft(Vector3 f, Vector3 p) { sumF += f; sumM += Vector3.Cross(p - com, f); }

        // Teile des Schritts fuer FahrTakt (viele Autos gemeinsam)
        public RaycastCommand Strahl(int k, QueryParameters art) => new RaycastCommand(Welt(wheels[k].mount), -hoch, art, wheels[k].ab ? 0 : suspLength + wheelRadius + 0.1f);
        public void Getroffen(int k, RaycastHit h)
        {
            var w = wheels[k]; w.strahl = h; var c = h.collider; w.boden = c && !w.ab; if (w.boden) { w.surface = Surfaces.Of(c); w.props = Surfaces.Get(w.surface); } Wandstrahl(w);
        }
        public void Uebergeben() { rb.AddForce(sumF); rb.AddTorque(sumM); }

        void OnEnable() => FahrTakt.An(this);
        void OnDisable() => FahrTakt.Ab(this);
        void FixedUpdate() { if (FahrTakt.Macht(this)) return; long t = System.Diagnostics.Stopwatch.GetTimestamp(); Schritt(); Zeiten.auto += System.Diagnostics.Stopwatch.GetTimestamp() - t; }
        void Schritt()
        {
            float dt = Time.fixedDeltaTime;
            if (remote != null || abspiel != null) { RemoteStep(dt); return; }
            Lage(); Rechnen(dt, false); Uebergeben();
            OnPhysicsStep?.Invoke(dt);
        }

        /// <summary>Ein Physikschritt nur aus gemerkten Werten. gemeinsam: laeuft auf einem Nebenkern, dort keine Unity-Objekte anfassen.</summary>
        public void Rechnen(float dt, bool gemeinsam)
        {
            if (schleuder > 0) schleuder = Mathf.Max(0, schleuder - dt);
            Vector3 up = hoch;
            Vector3 vel = vel0;
            float vLong = Vector3.Dot(vel, vor);
            speedKmh = vel.magnitude * 3.6f;
            distanceDriven += vel.magnitude * dt;

            float throttle = inputLocked ? 0 : throttleIn;
            float brake = inputLocked ? 1 : brakeIn;
            if (kaputt) { throttle = 0; if (gear < 0) gear = 1; brake = Mathf.Max(brake, 0.06f); }

            // ---- Automatik / Rueckwaerts ----
            if (automatic && !inputLocked && !kaputt)
            {
                if (gear > 0 && Mathf.Abs(vLong) < 1.0f && brake > 0.3f && throttle < 0.05f) { revTimer += dt; if (revTimer > 0.35f) { gear = -1; revTimer = 0; } }
                else if (gear < 0 && Mathf.Abs(vLong) < 1.0f && throttle > 0.3f && brake < 0.05f) { gear = 1; }
                else revTimer = 0;
                if (gear < 0) { float t = throttle; throttle = brake; brake = t; }
                if (gear > 0 && shiftTimer <= 0)
                {
                    float rs = limiterRpm / 9000f;
                    // Schaltpunkte nach Fahrtempo (nicht Raddrehzahl: blockierte/durchdrehende Raeder sollen nicht schalten)
                    float groundOmega = Mathf.Max(0, vLong) / wheelRadius;
                    float rpmHere = groundOmega * Ratio(gear) * 9.549f;
                    float rpmLower = gear > 1 ? groundOmega * Ratio(gear - 1) * 9.549f : 0;
                    if (rpmHere > limiterRpm - 450 * rs && rpm > limiterRpm - 700 * rs && gear < gears.Length) Shift(1);
                    else if (gear > 1 && (rpmLower < limiterRpm - 1700 * rs && (throttle < 0.5f || rpmHere < limiterRpm * 0.52f) || rpmHere < 1800 * rs)) Shift(-1);
                }
            }
            shiftTimer -= dt;
            shiftCut = shiftTimer > 0;

            // ---- Lenkung ----
            steerAngle = steerIn * (simcade ? UsefulSteerDeg(Mathf.Max(0, vLong)) : maxSteerDeg);
            if (speedSteer) { float vs = Mathf.Max(0, vLong) / 42f; steerAngle /= 1f + vs * vs; }
            if (steerAssist)
            {
                // Lenkhilfe: Raeder hoechstens so weit einschlagen, wie die Vorderreifen noch Seitenkraft aufbauen.
                // Fenster um die tatsaechliche Fahrtrichtung der Vorderachse -> Gegenlenken im Drift bleibt frei.
                Vector3 vFront = Tempo(Welt(new Vector3(0, 0, wheels[0].mount.z)));
                float fx = Vector3.Dot(vFront, vor), fy = Vector3.Dot(vFront, seit);
                float sp = vFront.magnitude;
                if (sp > 4f && fx > 0)
                {
                    float travel = Mathf.Atan2(fy, fx) * Mathf.Rad2Deg;
                    float peak = Surfaces.Get(wheels[0].grounded ? wheels[0].surface : Surfaces.DefaultOffroad).peakAngle * 1.2f;
                    float window = Mathf.Atan(peak * 0.95f) * Mathf.Rad2Deg;   // nur bis zum Grip-Maximum
                    float lo = travel - window, hi = travel + window;
                    float limited = Mathf.Clamp(steerAngle, lo, hi);
                    float blend = Mathf.InverseLerp(4f, 12f, sp);
                    steerAngle = Mathf.Lerp(steerAngle, Mathf.Clamp(limited, -maxSteerDeg, maxSteerDeg), blend);
                }
            }

            DriftTakt(vel, dt);
            // ---- Federung ----
            for (int i = 0; i < 4; i++) Suspension(wheels[i], up, dt, gemeinsam);
            AntiRoll(wheels[0], wheels[1], arbFront, up);
            AntiRoll(wheels[2], wheels[3], arbRear, up);

            // ---- Antrieb ----
            float ratio = Ratio(gear);
            float clutchEngage = (1f - clutchIn) * (shiftCut ? 0f : 1f);
            float wheelRpm = Mathf.Abs(DrivenOmega() * ratio) * 9.549f;
            float engineTorqueOut = 0;
            if (kaputt) rpm = Mathf.MoveTowards(rpm, 0, 4500f * dt);
            else if (gear == 0 || clutchEngage < 0.05f)
            {
                float target = idleRpm + throttle * (limiterRpm - idleRpm);
                rpm = Mathf.MoveTowards(rpm, target, (target > rpm ? 9000f : 5000f) * dt);
            }
            else
            {
                float stall = Mathf.Max(1600f * limiterRpm / 9000f, idleRpm * 1.07f);
                if (wheelRpm < stall)
                {
                    // schleifende Kupplung (Anfahren)
                    float target = Mathf.Max(idleRpm, idleRpm + throttle * 3800f * limiterRpm / 9000f);
                    rpm = Mathf.MoveTowards(rpm, Mathf.Max(target, wheelRpm), 8000f * dt);
                    engineTorqueOut = EngineTorque(rpm) * torqueScale * throttle * Mathf.Lerp(0.6f, 1f, wheelRpm / stall);
                }
                else
                {
                    rpm = Mathf.Lerp(rpm, wheelRpm, clutchEngage);
                    float tq = EngineTorque(rpm) * torqueScale * throttle;
                    // Motorbremse wirkt immer gegen die Drehung; drehen die Raeder gegen den Gang, wuerde sie sie sonst endlos beschleunigen
                    float sinn = DrivenOmega() * ratio < 0 ? -1f : 1f;
                    float engBrake = sinn * (1f - throttle) * (25f + Mathf.Min(rpm, limiterRpm * 1.3f) * 0.012f) * Mathf.Min(1f, 9000f / limiterRpm);
                    engineTorqueOut = tq - engBrake;
                    if (rpm >= limiterRpm && sinn > 0) engineTorqueOut = Mathf.Min(engineTorqueOut, -engBrake);
                }
                rpm = Mathf.Clamp(rpm, idleRpm * 0.8f, limiterRpm + 200);
            }
            float axleTorque = engineTorqueOut * ratio * 0.9f * clutchEngage;
            float front = axleTorque * (1f - rearTorqueSplit) * 0.5f;
            float rear = axleTorque * rearTorqueSplit * 0.5f;
            // Sperrdifferenziale (viskos): gleichen Drehzahlunterschiede aus
            float lsdF = rearTorqueSplit < 1f ? (wheels[0].omega - wheels[1].omega) * 60f : 0;
            float lsdR = rearTorqueSplit > 0f ? (wheels[2].omega - wheels[3].omega) * 160f : 0;   // Lamellensperre hinten
            wheels[0].drive = front - lsdF; wheels[1].drive = front + lsdF;
            wheels[2].drive = rear - lsdR; wheels[3].drive = rear + lsdR;

            for (int i = 0; i < 4; i++)
            {
                var w = wheels[i];
                w.brake = brake * brakeTorqueMax * (w.front ? brakeBias : 1f - brakeBias) * 2f;
                if (!w.front) w.brake += handbrakeIn * handbrakeTorque;
            }

            // ---- Reifen ----
            alignTorque = 0;
            absActive = tcActive = false;
            frontSlip = 0;
            avgSlip = 0;
            for (int i = 0; i < 4; i++) Tire(wheels[i], dt);
            avgSlip /= 4f;

            // Strassenstoesse an der Lenkung: Unterschied der Einfederungsgeschwindigkeit vorne links/rechts
            frontRoadKick = (wheels[0].compVel - wheels[1].compVel);

            // ---- Luftwiderstand / Abtrieb ----
            sumF -= vel * vel.magnitude * dragCoef * (1f - 0.35f * slipstream);
            Stabilize(vel);
            float vF = Mathf.Max(0, Vector3.Dot(vel, vor));
            float dfN = downforce * vF * vF * dmgAero;
            Kraft(-up * dfN * aeroBalance, Welt(new Vector3(0, 0.25f, wheels[0].mount.z)));
            Kraft(-up * dfN * (1f - aeroBalance), Welt(new Vector3(0, 0.25f, wheels[2].mount.z)));
            Melden();
        }

        public static string ersterFehler;
        void Melden()
        {
            if (ersterFehler != null || float.IsFinite(sumF.x + sumF.y + sumF.z + sumM.x + sumM.y + sumM.z)) return;
            var s = new System.Text.StringBuilder($"{carName()} lenk {steerIn} {steerAngle} gas {throttleIn} br {brakeIn} hand {handbrakeIn} rpm {rpm} gang {gear} grip {gripScale} {kiGrip} aero {dmgAero} kraft {dmgPower} {torqueScale} wind {slipstream} ort {ort} vel {vel0} dreh {dreh0} F {sumF}");
            foreach (var w in wheels) s.Append($" | om {w.omega} fz {w.fz} fx {w.fx} fy {w.fy} sx {w.sx} sy {w.sy} komp {w.compression} vor {w.prevCompression} dist {w.strahl.distance} n {w.normal} toe {w.toe} drive {w.drive} br {w.brake} {w.surface} mu {w.props.mu} boden {w.boden} rippe {w.rippe} phase {w.roughPhase} ab {w.ab}");
            ersterFehler = s.ToString(); Debug.LogWarning("[Physik] erster Fehler: " + ersterFehler);
        }
        string carName() => spec != null ? spec.id : "?";

        float DrivenOmega()
        {
            return (wheels[0].omega + wheels[1].omega) * 0.5f * (1f - rearTorqueSplit) + (wheels[2].omega + wheels[3].omega) * 0.5f * rearTorqueSplit;
        }

        float Roughness(Wheel w, Vector3 pos)
        {
            float a = w.props.roughness;
            if (a <= 0 || einfach && w.props.track) return 0;
            float s = 1f / w.props.roughScale;
            return a * (Mathf.PerlinNoise(pos.x * s + w.roughPhase, pos.z * s) * 2f - 1f
                     + 0.5f * (Mathf.PerlinNoise(pos.x * s * 3.1f, pos.z * s * 3.1f + w.roughPhase) * 2f - 1f));
        }

        /// <summary>Rad liegt an einer Wand an und der Strahl streift sie: das ist kein Boden. Weiter innen noch einmal tasten. Nur im Hauptthread.</summary>
        void Wandstrahl(Wheel w)
        {
            Vector3 up = transform.up; if (!w.boden || Vector3.Dot(w.strahl.normal, up) >= 0.25f) return;
            Vector3 origin = transform.TransformPoint(w.mount), innen = Vector3.ProjectOnPlane(rb.worldCenterOfMass - origin, up).normalized * 0.16f;
            w.boden = Physics.Raycast(origin + innen, -up, out w.strahl, suspLength + wheelRadius + 0.1f, RaycastMask, QueryTriggerInteraction.Ignore) && Vector3.Dot(w.strahl.normal, up) >= 0.25f;
            if (w.boden) { w.surface = Surfaces.Of(w.strahl.collider); w.props = Surfaces.Get(w.surface); }
        }
        void Suspension(Wheel w, Vector3 up, float dt, bool gemeinsam = false)
        {
            Vector3 origin = Welt(w.mount);
            float max = suspLength + wheelRadius - 0.045f * w.platt;
            w.prevCompression = w.compression;
            if (!gemeinsam)
            {
                w.boden = !w.ab && Physics.Raycast(origin, -up, out w.strahl, max + 0.1f, RaycastMask, QueryTriggerInteraction.Ignore);
                if (w.boden) { w.surface = Surfaces.Of(w.strahl.collider); w.props = Surfaces.Get(w.surface); }
                Wandstrahl(w);
            }
            if (w.boden)
            {
                var hit = w.strahl;
                float bump = Roughness(w, hit.point);
                if (w.surface == SurfaceType.Kerb)
                {
                    // Rippen: feste Folge in Fahrtrichtung, bei hohem Tempo gestreckt, damit der Physiktakt sie noch aufloest
                    float v = vel0.magnitude; w.rippe += v * dt / Mathf.Max(1f, v * dt * 5f); if (w.rippe > 1) w.rippe -= 1;
                    bump += 0.006f * Mathf.Sin(w.rippe * 6.2832f) * Mathf.Clamp01(v / 8f);
                }
                if (w.platt > 0) bump += 0.007f * w.platt * Mathf.Sin(w.spin * Mathf.Deg2Rad) * Mathf.Clamp01(vel0.magnitude / 6f);      // schlaegt bei jeder Umdrehung
                float comp = max - hit.distance + bump;
                w.grounded = comp > 0;
                w.compression = Mathf.Clamp(comp, 0, suspLength);
                w.contact = hit.point;
                w.normal = hit.normal;
                float over = comp - suspLength * 0.92f;
                float k = w.front ? springFront : springRear;
                w.compVel = (w.compression - w.prevCompression) / dt;
                float damp = w.compVel > 0 ? bumpDamp : reboundDamp;
                float f = k * w.compression + damp * w.compVel;
                if (over > 0) f += over * 350000f;   // Anschlag
                w.fz = w.grounded ? Mathf.Max(0, f) : 0;
            }
            else
            {
                w.grounded = false;
                w.compression = 0;
                w.compVel = (w.compression - w.prevCompression) / dt;
                w.fz = 0;
            }
            if (w.grounded && remote == null) Kraft(up * w.fz, w.contact);
        }

        void AntiRoll(Wheel l, Wheel r, float k, Vector3 up)
        {
            float d = (l.compression - r.compression) * k;
            if (l.grounded) Kraft(up * d, l.contact);
            if (r.grounded) Kraft(-up * d, r.contact);
            l.fz = Mathf.Max(0, l.fz + d);
            r.fz = Mathf.Max(0, r.fz - d);
        }

        void Tire(Wheel w, float dt)
        {
            int SubSteps = einfach && speedKmh > 60f ? 3 : RaceCar.SubSteps;     // schnell rollende Raeder bleiben auch grob gerechnet stabil
            float h = dt / SubSteps;
            float r = wheelRadius;
            if (!w.grounded)
            {
                for (int k = 0; k < SubSteps; k++)
                {
                    w.omega += w.drive / wheelInertia * h;
                    w.omega = BrakeStep(w.omega, w.brake + 5f, h);
                }
                w.fx = w.fy = w.sx = w.sy = w.sNorm = 0;
                return;
            }

            Quaternion steer = w.front || w.toe != 0 ? Quaternion.AngleAxis((w.front ? steerAngle : 0) + w.toe, hoch) : Quaternion.identity;
            Vector3 fwd = Vector3.ProjectOnPlane(steer * vor, w.normal).normalized;
            Vector3 right = Vector3.Cross(w.normal, fwd);
            w.fwd = fwd; w.right = right;
            Vector3 v = Tempo(w.contact);
            float vx = Vector3.Dot(v, fwd);
            float vy = Vector3.Dot(v, right);
            w.vx = vx;

            var p = w.props;
            float den = Mathf.Max(Mathf.Abs(vx), 2.5f);
            w.sy = vy / den;
            float syN = w.sy / (p.peakAngle * (w.front ? 1.1f : 0.9f));   // hinten seitensteifer (breitere Reifen): Heck folgt schneller, bricht nicht aus
            float muFz = p.mu * (1f - 0.5f * Mathf.Clamp01(schleuder * 1.5f)) * gripScale * GripBonus(w) * DriftGrip(w) * (w.front ? 1f : 1.07f) * w.fz * (1f - 0.12f * Mathf.Clamp01(w.fz / 5000f - 0.5f)) * (1f - 0.42f * w.platt);   // Lastempfindlichkeit (Slicks)

            float sumFx = 0, sumFy = 0;
            for (int k = 0; k < SubSteps; k++)
            {
                float sx = (w.omega * r - vx) / den;
                float sxN = sx / p.peakSlip;
                // ABS: Bremsdruck zuruecknehmen, sobald das Rad ueber das Schlupfmaximum hinaus verzoegert
                float brakeNow = w.brake;
                float comb = Mathf.Sqrt(sxN * sxN + syN * syN);
                if (abs > 0 && w.brake > 0 && vx > 3f && sxN < -0.2f && comb > 0.95f) { brakeNow *= Mathf.Clamp01((1.4f - comb) / 0.45f); absActive = true; }
                // Traktionskontrolle: Antriebsmoment kappen, wenn das Hinterrad durchdreht
                float driveNow = w.drive;
                if (tc > 0 && drift < 0.3f && (w.front ? rearTorqueSplit < 1f : rearTorqueSplit > 0f) && vx > -0.5f)
                {
                    float thr = 1.5f - tc * 0.15f;
                    // kombinierter Schlupf: auch in der Kurve (Seitenschlupf hoch) Leistung zuruecknehmen
                    if (sxN > 0.1f && comb > thr) { driveNow *= Mathf.Clamp01((thr + 0.4f - comb) / 0.4f); tcActive = true; }
                }
                float s = Mathf.Sqrt(sxN * sxN + syN * syN);
                float fx = 0, fy = 0;
                if (s > 1e-5f)
                {
                    float f = muFz * MF(s, p.shape);
                    fx = f * sxN / s;
                    fy = -f * syN / s;
                }
                w.omega += (driveNow - fx * r) / wheelInertia * h;
                w.omega = BrakeStep(w.omega, brakeNow, h);
                sumFx += fx; sumFy += fy;
                w.sx = sx;
                w.sNorm = s;
            }
            float Fx = sumFx / SubSteps, Fy = sumFy / SubSteps;
            float roll = -(p.rolling * RollFactor(w) + 0.07f * w.platt) * w.fz * Mathf.Clamp(vx / 0.5f, -1f, 1f);
            w.fx = Fx; w.fy = Fy;
            Kraft(fwd * (Fx + roll) + right * Fy, w.contact);

            avgSlip += w.sNorm;
            if (w.front)
            {
                // Rueckstellmoment: Reifennachlauf faellt mit dem Schraeglauf, Nachlauf (Caster) bleibt
                float pneu = 0.05f * Mathf.Clamp01(1f - Mathf.Abs(syN) / 1.5f);   // faellt nach dem Grip-Maximum deutlich: Lenkung wird leicht
                float caster = 0.022f;
                alignTorque += -Fy * (pneu + caster);
                frontSlip = Mathf.Max(frontSlip, w.sNorm);
            }
        }

        float BrakeStep(float omega, float brakeTorque, float h)
        {
            if (brakeTorque <= 0) return omega;
            float d = brakeTorque / wheelInertia * h;
            if (Mathf.Abs(omega) <= d) return 0;
            return omega - Mathf.Sign(omega) * d;
        }

        void LateUpdate()
        {
            if (fern) return;
            for (int i = 0; i < 4; i++)
            {
                var w = wheels[i];
                if (!w.visual) continue;
                w.spin += w.omega * Mathf.Rad2Deg * Time.deltaTime;
                w.spin %= 360f;
                Vector3 local = w.mount - Vector3.up * (suspLength - w.compression) + w.offset;
                var hub = Quaternion.Euler(0, (w.front ? steerAngle : 0) + w.toe, w.camber);
                w.visual.localPosition = local;
                w.visual.localRotation = hub * Quaternion.Euler(w.spin, 0, 0);
                if (w.knuckle)
                {
                    w.knuckle.localPosition = local;
                    w.knuckle.localRotation = hub;
                }
            }
        }
    }
}
