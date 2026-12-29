using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Simcade-Teil: Fahrmodell-Auswahl, Bremshilfe, Auto-Gas, Windschatten, farbige Ideallinie, Tests dazu.</summary>
    public partial class RaceGame
    {
        static readonly string[] HelpNames = { "Aus", "Leicht", "Stark" };
        bool simcade = true, autoGas, showLine = true;
        int brakeHelp = 1;
        bool brakeHelpActive;

        void LoadSimcade()
        {
            simcade = PlayerPrefs.GetInt("sc.on", 1) == 1;
            autoGas = PlayerPrefs.GetInt("sc.autogas", 0) == 1;
            showLine = PlayerPrefs.GetInt("sc.line", 1) == 1;
            brakeHelp = Mathf.Clamp(PlayerPrefs.GetInt("sc.brake", 1), 0, 2);
            CarDamage.Level = Mathf.Clamp(PlayerPrefs.GetInt("sc.damage", 2), 0, 3);
        }

        void SaveSimcade()
        {
            PlayerPrefs.SetInt("sc.on", simcade ? 1 : 0);
            PlayerPrefs.SetInt("sc.autogas", autoGas ? 1 : 0);
            PlayerPrefs.SetInt("sc.line", showLine ? 1 : 0);
            PlayerPrefs.SetInt("sc.brake", brakeHelp);
            PlayerPrefs.SetInt("sc.damage", CarDamage.Level);
        }

        // Rekorde getrennt nach Fahrmodell und Auto (der GT3 behaelt die alten Namen)
        string BestKeyFor(string id) => (simcade ? "best.sc." : "best.") + id + (carId == "Porsche992" ? "" : "." + carId);

        /// <summary>Spielerauto nach den Einstellungen einrichten (auch nach der Auslaufrunde der KI).</summary>
        void ApplyCarSettings()
        {
            if (me == null || !me.car) return;
            var c = me.car;
            c.simcade = simcade;
            c.automatic = PlayerPrefs.GetInt("car.auto", 1) == 1;
            c.steerAssist = simcade || PlayerPrefs.GetInt("car.assist", 1) == 1;
            c.speedSteer = !simcade && PlayerPrefs.GetInt("car.speedsteer", 1) == 1;
            c.abs = simcade ? 1 : PlayerPrefs.GetInt("car.abs", 1);
            c.tc = simcade ? 2 : PlayerPrefs.GetInt("car.tc", 2);
            input.showShift = !c.automatic;
        }

        /// <summary>KI-Lenkung ist auf das Simulationsmodell abgestimmt.</summary>
        void AiTakesPlayerCar()
        {
            me.car.simcade = me.car.steerAssist = me.car.speedSteer = false; me.car.driftIn = 0;
            me.car.abs = 1; me.car.tc = 2; me.car.automatic = true; me.car.slipstream = 0;
        }

        /// <summary>Fahrereingaben mit Fahrhilfen an das Auto geben.</summary>
        void DrivePlayer(float steer, float gas, float brake)
        {
            var c = me.car;
            brakeHelpActive = false;
            // Simcade: um die Mitte feinfuehliger
            c.steerIn = simcade ? 0.65f * steer + 0.35f * steer * steer * steer : steer;
            if (autoGas) gas = brake > 0.05f ? 0 : 1;
            c.driftIn = input.Drift && !menuOpen ? 1 : 0;
            if (input.Drift && brake < 0.05f) gas = Mathf.Max(gas, 0.7f);      // die Drift-Taste haelt das Gas: ein Daumen reicht
            if (brakeHelp > 0 && !input.Drift && !frei && state == State.Racing && c.gear > 0)
            {
                float r = BrakeNeed(brakeHelp == 2 ? 0.93f : 1.03f);
                float from = brakeHelp == 2 ? 0.62f : 0.85f;
                // starke Hilfe: neben der Strecke vom Gas und anbremsen, sonst schiebt das Auto ueber die Vorderraeder immer weiter hinaus
                if (brakeHelp == 2 && c.rb.linearVelocity.magnitude > 22f && Mathf.Abs(track.Lateral(c.transform.position, me.idx)) > track.Rand(me.idx, track.Lateral(c.transform.position, me.idx)) + 0.3f) { gas = 0; brake = Mathf.Max(brake, 0.3f); brakeHelpActive = true; }
                if (r > from) { gas = 0; brake = Mathf.Max(brake, Mathf.Clamp01(r / (from + 0.15f))); brakeHelpActive = true; }
                else if (brakeHelp == 2 && c.rb.linearVelocity.magnitude > track.lineSpeed[me.idx] * 0.95f) { gas = Mathf.Min(gas, 0.15f); }
            }
            c.throttleIn = gas; c.brakeIn = brake; c.clutchIn = 0; c.handbrakeIn = 0;
        }

        float BrakeCap(float v) => 1.25f * me.car.gripScale * (9.81f + me.car.downforce * v * v / me.car.mass);

        /// <summary>Noetige Bremsleistung bis zur naechsten Kurve, 1 = Reifen am Limit.</summary>
        float BrakeNeed(float pace)
        {
            var c = me.car;
            Vector3 vel = c.rb.linearVelocity;
            float v = vel.magnitude;
            if (v < 8f || Vector3.Dot(vel, track.Forward(me.idx)) < 0.5f * v) return 0;
            if (Mathf.Abs(track.Lateral(c.transform.position, me.idx)) > track.Rand(me.idx, track.Lateral(c.transform.position, me.idx)) + 2f) return 0;
            float cap = BrakeCap(v), need = 0, reach = v * v / (2f * cap * 0.6f) + v * 0.3f + 10f;
            for (float d = 6f; d < reach; d += 6f)
            {
                float vj = track.lineSpeed[track.Wrap(me.idx + Mathf.RoundToInt(d / track.spacing))] * pace;
                if (vj < v) need = Mathf.Max(need, (v * v - vj * vj) / (2f * Mathf.Max(1f, d - v * 0.12f)));
            }
            return need / cap;
        }

        void UpdateSlipstream()
        {
            float best = 0;
            var c = me.car;
            if (simcade && !me.finished && c.speedKmh > 100f)
                foreach (var r in racers)
                {
                    if (r.player || !r.car || r.car.speedKmh < 80f) continue;
                    Vector3 l = c.transform.InverseTransformPoint(r.car.transform.position);
                    if (l.z < 4f || l.z > 45f || Mathf.Abs(l.x) > 2.2f) continue;
                    best = Mathf.Max(best, 1f - (l.z - 4f) / 60f);
                }
            c.slipstream = Mathf.MoveTowards(c.slipstream, best, Time.deltaTime * 1.5f);
        }

        // ---------- Ideallinie: gruen = Gas, gelb = lupfen, rot = bremsen ----------
        Mesh lineMesh; MeshRenderer lineRend;
        const int LineN = 70;
        readonly Vector3[] lv = new Vector3[LineN * 2];
        readonly Color[] lc = new Color[LineN * 2];

        void UpdateLine()
        {
            if (!lineRend)
            {
                var go = new GameObject("Ideallinie");
                lineMesh = new Mesh(); lineMesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = lineMesh;
                lineRend = go.AddComponent<MeshRenderer>();
                lineRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lineRend.receiveShadows = false;
                lineRend.sharedMaterial = new Material(Resources.Load<Material>("ShaderRefs/Partikel")) { mainTexture = Texture2D.whiteTexture };
                lineMesh.vertices = lv;
                var tri = new int[(LineN - 1) * 6];
                for (int i = 0; i < LineN - 1; i++)
                {
                    int a = i * 2, t = i * 6;
                    tri[t] = a; tri[t + 1] = a + 2; tri[t + 2] = a + 1; tri[t + 3] = a + 1; tri[t + 4] = a + 2; tri[t + 5] = a + 3;
                }
                lineMesh.triangles = tri;
            }
            lineRend.enabled = showLine && !frei && !me.finished && state != State.None;
            if (!lineRend.enabled) return;
            float v = me.car.rb.linearVelocity.magnitude, cap = BrakeCap(v);
            for (int i = 0; i < LineN; i++)
            {
                int j = track.Wrap(me.idx + 3 + i);
                float d = (3 + i) * track.spacing, vj = track.lineSpeed[j];
                float need = vj < v ? (v * v - vj * vj) / (2f * Mathf.Max(2f, d - v * 0.12f)) / cap : 0;
                Color c = need < 0.45f ? Color.Lerp(new Color(0.1f, 0.9f, 0.25f), new Color(1f, 0.85f, 0.1f), need / 0.45f)
                                       : Color.Lerp(new Color(1f, 0.85f, 0.1f), new Color(1f, 0.1f, 0.05f), (need - 0.45f) / 0.35f);
                c.a = 0.9f * Mathf.Clamp01(i / 5f) * Mathf.Clamp01((LineN - i) / 20f);
                Vector3 p = track.LinePoint(j) + Vector3.up * 0.07f;
                lv[i * 2] = p - track.right[j] * 0.45f; lv[i * 2 + 1] = p + track.right[j] * 0.45f;
                lc[i * 2] = lc[i * 2 + 1] = c;
            }
            lineMesh.vertices = lv; lineMesh.colors = lc; lineMesh.RecalculateBounds();
        }

        // ---------- Optionen ----------
        void SimcadeOptions()
        {
            bool old = simcade;
            Kopf("FAHRMODELL");
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(simcade, "Simcade", btn)) simcade = true;
            if (GUILayout.Toggle(!simcade, "Simulation", btn)) simcade = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(simcade ? "Mehr Grip, Schutz vor Drehern, kleine Drifts erlaubt, Windschatten." : "Volle Physik ohne Hilfen im Hintergrund. ABS, Traktionskontrolle und Lenkhilfe einzeln einstellbar.", small);
            if (old != simcade && me != null)
            {
                me.lapInvalid = true;   // keine gemischten Rekorde
                bestEver = PlayerPrefs.GetFloat(BestKey, -1);
            }
            Kopf("BREMSHILFE");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++) if (GUILayout.Toggle(brakeHelp == i, HelpNames[i], btn)) brakeHelp = i;
            GUILayout.EndHorizontal();
            autoGas = Toggle(autoGas, "Automatisch Gas geben (du lenkst und bremst nur)");
            showLine = Toggle(showLine, "Ideallinie anzeigen (grün Gas, gelb lupfen, rot bremsen)");
            Kopf("SCHADEN");
            GUILayout.BeginHorizontal();
            int oldDmg = CarDamage.Level;
            for (int i = 0; i < 4; i++) if (GUILayout.Toggle(CarDamage.Level == i, CarDamage.LevelNames[i], btn)) CarDamage.Level = i;
            GUILayout.EndHorizontal();
            GUILayout.Label(new[] { "Autos bleiben immer heil.", "Beulen und Kratzer, das Auto fährt aber wie neu.",
                "Teile, Scheiben und Räder brechen ab. Schwere Unfälle sind ein Totalschaden: Das Auto fährt nicht mehr, bis du RESET drückst.",
                "Wie Normal, aber das Auto hält weniger aus, und ein Totalschaden beendet dein Rennen." }[CarDamage.Level] + (CarDamage.Level == 0 ? "" : " RESET repariert das Auto."), small);
            if (oldDmg > CarDamage.Level && CarDamage.Level < 2) foreach (var r in racers) if (r.car && r.car.damage) r.car.damage.Repair();
            SaveSimcade();
        }

        // ---------- Tests ----------
        /// <summary>Bilder der Ideallinie: allein mit 210 km/h auf die engste Kurve zu.</summary>
        IEnumerator LineShots(string dir)
        {
            int oldMode = mode; mode = 1;
            BuildSession();
            int ci = 0; for (int i = 0; i < track.N; i++) if (track.lineSpeed[i] < track.lineSpeed[ci]) ci = i;
            foreach (var m in new[] { CarCamera.Mode.Verfolger, CarCamera.Mode.Cockpit })
            {
                cam.mode = m;
                int s = track.Wrap(ci - 75);
                AiDriver.Place(me.car, track, s, track.lineOffset[s]);
                me.idx = s; me.car.gear = 5;
                me.car.rb.linearVelocity = track.Forward(s) * 58f;
                foreach (var w in me.car.wheels) w.omega = 58f / me.car.wheelRadius;
                cam.Snap();
                yield return new WaitForSeconds(0.5f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"linie_{m}.png")); yield return null;
            }
            mode = oldMode;
        }

        /// <summary>
        /// Ungeuebter Daumen: Lenktasten nur ganz links/rechts/los mit 10 Entscheidungen pro Sekunde, Auto-Gas, starke Bremshilfe.
        /// Muss auf jeder Strecke zwei Runden ohne Dreher und Haenger schaffen. Danach grobe Fahrfehler auf ebener Flaeche.
        /// </summary>
        IEnumerator SimcadeTest(int ti, System.Action<bool> done)
        {
            bool ok = true;
            autopilot = false; testDrive = true;
            simcade = true; autoGas = true; brakeHelp = 2;
            trackIdx = ti; mode = 1; mapMin = mapMax = Vector2.zero;
            BuildSession();
            yield return null;
            bool wasOff = false; float takt = float.TryParse(Arg(System.Environment.GetCommandLineArgs(), "-takt"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float ta) ? ta : 0.1f;
            float ramp = 0, press = 0, nextDecision = 0, off = 0, slow = 0, maxBeta = 0, maxV = 0, t0 = Time.time;
            int bisRunde = Tracks.All[ti].testRunden > 1 ? 3 : 2;
            while (me.lap < bisRunde && Time.time - t0 < track.idealLap * 5f)
            {
                var c = me.car;
                float v = c.rb.linearVelocity.magnitude;
                if (Time.time >= nextDecision)
                {
                    nextDecision = Time.time + takt;
                    int li = track.Wrap(me.idx + Mathf.RoundToInt((8f + v * 0.5f) / track.spacing));
                    Vector3 l = c.transform.InverseTransformPoint(track.LinePoint(li));
                    // gewuenschte Kruemmung im Verhaeltnis zur groesstmoeglichen
                    float want = 2f * l.x / Mathf.Max(1f, l.x * l.x + l.z * l.z) * v * v / (1.5f * c.gripScale * (9.81f + c.downforce * v * v / c.mass));
                    if (v < 18f) want = Mathf.Atan(2f * l.x / Mathf.Max(1f, l.x * l.x + l.z * l.z) * c.wheelbase) * Mathf.Rad2Deg / c.UsefulSteerDeg(v) * 1.3f;
                    float e = Mathf.Clamp(want, -1, 1) - c.steerIn;
                    press = e > 0.12f ? 1 : e < -0.12f ? -1 : 0;
                }
                ramp = RaceInput.Ramp(ramp, press, input.steerSpeed, Time.deltaTime, c.rb.linearVelocity.magnitude);
                DrivePlayer(ramp, 0, 0);
                maxV = Mathf.Max(maxV, c.speedKmh);
                int o = 0; foreach (var w in c.wheels) if (w.grounded && !w.props.track) o++;
                if (o == 4) off += Time.deltaTime;
                if (o == 4 && !wasOff) L($"      raus bei {me.idx * 2} m: {c.speedKmh:0} km/h (Linie {track.lineSpeed[me.idx] * 3.6f:0}), seitlich {track.Lateral(c.transform.position, me.idx):0.0}, k {track.lineK[me.idx]:0.000}, Lenk {c.steerIn:0.00}, Bremse {c.brakeIn:0.0}, Schlupf vorn {c.frontSlip:0.0}");
                wasOff = o == 4;
                if (Time.time - t0 > 5f && v < 3f) slow += Time.deltaTime;
                if (v > 8f) maxBeta = Mathf.Max(maxBeta, Beta());
                yield return null;
            }
            if (me.lap < bisRunde || slow > 2f || maxBeta > 40f || off > 6f) ok = false;
            L($"  Simcade Daumen-Test {carId} {Tracks.All[ti].name}: beste Runde {Fmt(me.bestLap)} (ideal {Fmt(track.idealLap)}), max {maxV:0} km/h, ganz neben der Strecke {off:0.0} s, Schwimmwinkel max {maxBeta:0} Grad, Stillstand {slow:0.0} s -> {(ok ? "OK" : "FEHLER")}");
            done(ok);
        }

        float Beta()
        {
            Vector3 l = me.car.transform.InverseTransformDirection(me.car.rb.linearVelocity);
            return Mathf.Abs(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg);
        }

        IEnumerator AbuseTest(System.Action<bool> done)
        {
            bool ok = true;
            testDrive = true; state = State.None;
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.transform.position = new Vector3(0, -600, 0); pad.transform.localScale = new Vector3(4000, 1, 4000);
            pad.AddComponent<SurfaceTag>().type = SurfaceType.Tarmac;
            Surfaces.ClearCache();
            foreach (bool sc in new[] { false, true })
            {
                simcade = sc; ApplyCarSettings();
                if (!sc) { me.car.steerAssist = true; me.car.speedSteer = true; me.car.abs = 1; me.car.tc = 2; }
                me.car.automatic = true;
                for (int k = 0; k < 4; k++)
                {
                    var c = me.car;
                    float v0 = k == 1 ? 70f : 200f;
                    c.rb.position = new Vector3(0, -599.05f, -1500); c.rb.rotation = Quaternion.identity;
                    c.transform.SetPositionAndRotation(c.rb.position, Quaternion.identity);
                    c.ResetState(); c.inputLocked = false;
                    c.rb.linearVelocity = Vector3.forward * v0 / 3.6f;
                    foreach (var w in c.wheels) w.omega = v0 / 3.6f / c.wheelRadius;
                    c.gear = k == 1 ? 2 : 4; c.steerIn = c.brakeIn = 0; c.throttleIn = 0.3f;
                    yield return new WaitForSeconds(0.8f);
                    if (k == 3) c.rb.AddTorque(Vector3.up * 1.6f, ForceMode.VelocityChange);   // Schubser am Heck
                    float mb = 0, lat = 0;
                    for (float t = 0; t < 3f; t += Time.deltaTime)
                    {
                        c.steerIn = k == 2 ? (t < 0.4f ? 1 : t < 0.8f ? -1 : 0) : k == 3 ? 0 : 1;
                        c.throttleIn = k == 0 ? 0 : 1; c.brakeIn = k == 0 ? 1 : 0;
                        if (c.speedKmh > 25f) mb = Mathf.Max(mb, Beta());
                        lat = Mathf.Max(lat, Mathf.Abs(c.rb.angularVelocity.y) * c.rb.linearVelocity.magnitude / 9.81f);
                        yield return null;
                    }
                    string n = k == 0 ? "Vollbremsung mit vollem Einschlag" : k == 1 ? "Vollgas mit vollem Einschlag aus 70" : k == 2 ? "hektischer Spurwechsel 200" : "Schubser am Heck 200";
                    bool bad = sc && mb > 35f;
                    if (bad) ok = false;
                    L($"  {(sc ? "Simcade   " : "Simulation")} {n}: Schwimmwinkel max {mb:0} Grad, quer max {lat:0.0} g{(bad ? "  -> DREHER" : "")}");
                }
            }
            Destroy(pad);
            done(ok);
        }
    }
}
