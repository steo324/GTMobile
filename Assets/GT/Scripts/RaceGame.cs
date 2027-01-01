using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Spielablauf: Rundkurs bauen, Startaufstellung mit KI-Gegnern, Startampel, Rundenzaehlung, Positionen,
    /// Rundenzeiten (ungueltig bei Verlassen der Strecke), HUD mit Tabelle und Streckenkarte, Ergebnis, Menue.
    /// "-selftest": KI-Rennen auf beiden Strecken + Fahrtests; "-screenshots": Bilder zum Pruefen der Optik.
    /// </summary>
    public partial class RaceGame : MonoBehaviour
    {
        enum State { None, Countdown, Racing, Finished }
        enum Page { Main, Controls, Options, Help, Cars, Credits, Update, Kamera, Netz }

        class Racer
        {
            public string name;
            public RaceCar car;
            public AiDriver ai;
            public bool player;
            public int livery;
            public Color color;
            public int idx, lap;
            public float lapStart, lastLap = -1, bestLap = -1;
            public bool finished, lapInvalid;
            public int liegt;                                    // Sekunden, die das Wrack schon auf der Strecke liegt
            public float finishTime; public int zielRunden;      // finishTime -1 = ausgefallen (geht so auch uebers Netz)
            public bool Aus => !finished && finishTime < 0;
            public int pos, klassePos; public string klasse; public bool verkehr; public Bahn bahn, ziel; public float wechselZeit;      // Highway: Spur und Ziel beim Spurwechsel
            public byte netId; public bool remote, human;
            public readonly Dictionary<int, float> cp = new Dictionary<int, float>();
            public float[] split, bestSplit;      // Zeit seit Rundenstart je Streckenpunkt (Spieler: Live-Delta)
            public int Progress(int n) => (lap - 1) * n + idx;
        }

        State state = State.None;
        Page page = Page.Main;
        bool menuOpen = true;

        Track track;
        readonly List<Racer> racers = new List<Racer>();
        readonly List<Racer> order = new List<Racer>();
        Racer me;
        CarCamera cam;
        RaceInput input;
        bool mobile;
        CarAudio audioCar;

        // Einstellungen
        int trackIdx, mode, opponents = 5, laps = 3, gridChoice = 1, livery;
        float aiPace = 0.95f;
        static readonly string[] GridNames = { "Letzter", "Mitte", "Pole", "Zufall" };

        // Ablauf
        float lightsTimer, goTime, raceStart;
        int lightsOn;
        Umwelt umwelt;
        float messageTimer;
        string message = "";
        int finishCount;
        float bestEver = -1;
        float resultsTimer;

        // Selbsttest
        bool selfTest, autopilot, testDrive;
        int lastTrace = -1;
        readonly StringBuilder log = new StringBuilder();

        void Awake()
        {
            selfTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-selftest") >= 0;
            // Handy wie im Selbsttest (-mobile): 120 Hz Physik statt 200 Hz, 60 fps, kuerzere Schatten
            mobile = Application.isMobilePlatform || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mobile") >= 0;
            Time.fixedDeltaTime = mobile ? 1f / 120f : 1f / 200f;
            Time.maximumDeltaTime = 0.05f;
            Physics.defaultSolverIterations = mobile ? 6 : 10;
            if (Application.isMobilePlatform)
            {
                Application.targetFrameRate = 60;
                QualitySettings.vSyncCount = 0;
                Screen.orientation = ScreenOrientation.AutoRotation;
                Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            }
            else
            {
                Application.targetFrameRate = 0;
                QualitySettings.vSyncCount = 1;
            }
            Grafik.Init(mobile, Arg(System.Environment.GetCommandLineArgs(), "-grafik"));

            trackIdx = Mathf.Clamp(PlayerPrefs.GetInt("gt.track", 0), 0, Tracks.All.Length - 1);
            abend = PlayerPrefs.GetInt("gt.nacht", 0) == 2 || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-abend") >= 0;
            nacht = PlayerPrefs.GetInt("gt.nacht", 0) == 1 || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nacht") >= 0;
            mode = PlayerPrefs.GetInt("gt.mode", 0);
            opponents = PlayerPrefs.GetInt("gt.opp", 5);
            laps = PlayerPrefs.GetInt("gt.laps", 3);
            gridChoice = PlayerPrefs.GetInt("gt.grid", 1);
            aiPace = PlayerPrefs.GetFloat("gt.ai", 0.9f); LadeFeld(); wildStufe = Mathf.Clamp(PlayerPrefs.GetInt("gt.wild", 1), 0, 2); Lernen.An = PlayerPrefs.GetInt("gt.lernen", 1) == 1;
            { var ca = System.Environment.GetCommandLineArgs(); Lernen.NurSpeicher = System.Array.IndexOf(ca, "-selftest") >= 0 || System.Array.IndexOf(ca, "-screenshots") >= 0; }
            LoadCar(); LadeFrei();
            LoadSimcade();

            input = gameObject.AddComponent<RaceInput>();
            StartUpdater();

            umwelt = gameObject.AddComponent<Umwelt>();
            umwelt.Init();

            var camGo = new GameObject("Kamera");
            var c = camGo.AddComponent<Camera>();
            c.farClipPlane = 3000f;
            camGo.AddComponent<AudioListener>();
            cam = camGo.AddComponent<CarCamera>();
            camGo.tag = "MainCamera";
            if (Landschaft.Moeglich) { nachbild = camGo.AddComponent<Nachbild>(); nachbild.cam = cam; }
            Nachbild.Unschaerfe = PlayerPrefs.GetInt("gt.unschaerfe", 0) == 1;
            Gefuehl.Vibration = Mathf.Clamp(PlayerPrefs.GetInt("gt.vibration", 3), 0, 3); gefuehl = gameObject.AddComponent<Gefuehl>(); gefuehl.cam = cam; PcInit();
        }

        void Start()
        {
            BuildSession();
            if (selfTest) StartCoroutine(SelfTest());
            else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screenshots") >= 0) StartCoroutine(Screenshots());
        }

        string BestKey => BestKeyFor(Strecke.id);

        // ======================= Aufbau =======================
        bool nacht, abend; Gefuehl gefuehl; Nachbild nachbild;
        void BuildSession()
        {
            ReplayLeeren(); umwelt.Zeit(nacht, abend);
            foreach (var r in racers) if (r.car) Destroy(r.car.gameObject);
            racers.Clear(); order.Clear(); Teilchen.Leer();
            AiDriver.AllCars.Clear();
            if (track != null && track.root) Destroy(track.root);

            frei = mode == 2 && !netRace; sitzung = mode; var def = Strecke;
            float t0 = Time.realtimeSinceStartup;
            if (!feld) feld = gameObject.AddComponent<Feld>(); feld.Leeren();
            int total = netRace ? net.entries.Count : mode == 0 ? 1 + Mathf.Clamp(opponents, 0, MaxGegner) : 1; TrackBuilder.StartPlaetze = total;
            track = TrackBuilder.Build(def); Kulisse.Bau(track.root.transform);
            var mySpec = CarSpecs.Get(carId);
            track.UseProfile(mySpec.Profile(track));
            if (selfTest) L($"{def.name}: {track.length:0} m, {mySpec.name}, Ideallinie {Fmt(track.idealLap)}, Aufbau {Time.realtimeSinceStartup - t0:0.0} s");

            // jedes Modell bekommt sein eigenes Tempoprofil, passend zur KI-Staerke
            var stark = KiStaerke(aiPace + (mode == 0 && wildStufe == 2 ? 0.04f : 0), simcade || netRace);
            var profiles = new Dictionary<string, float[]>();
            float[] Profile(string id) { if (!profiles.TryGetValue(id, out var p)) profiles[id] = p = CarSpecs.Get(id).Profile(track, stark.mu, stark.bremse); return p; }
            var plaetze = netRace ? null : Aufstellung(total, Profile);

            var rnd = new System.Random(selfTest || netRace ? 1234 + trackIdx : System.Environment.TickCount);      // jedes Rennen andere Charaktere
            int ai = 0;
            for (int g = 0; g < total; g++)
            {
                var ne = netRace ? net.entries[g] : null;
                bool isMe = netRace ? ne.id == net.myId : plaetze[g].ich;
                string id = isMe ? carId : netRace ? ne.car : plaetze[g].auto;
                int liv = isMe ? livery : netRace ? ne.livery : CarSpawner.KiLivery(id, livery, ai);
                var lack = isMe ? lackAn : netRace ? ne.lack : default;
                var r = new Racer { player = isMe, livery = liv, color = lack.eigen ? (Color)lack.farbe : CarSpawner.LiveryColor(id, liv), name = isMe ? "Du" : netRace ? ne.name : AiNames[ai % AiNames.Length] };
                r.klasse = CarSpecs.Get(id).cls;
                if (netRace) { r.netId = ne.id; r.human = !ne.ai; r.remote = !isMe && (r.human || !net.host); }
                r.car = CarSpawner.Build(id, liv, r.name, !isMe, lack);
                if (r.remote) { r.car.remote = new RemoteDrive(); if (r.car.damage) r.car.damage.remote = true; }
                r.car.gameObject.AddComponent<AudioSource>();
                var au = r.car.gameObject.AddComponent<CarAudio>();
                au.car = r.car;
                au.spatial = !isMe;
                r.car.gameObject.AddComponent<CarDust>().car = r.car;
                if (r.car.damage) r.car.damage.player = isMe;
                r.ai = r.car.gameObject.AddComponent<AiDriver>();
                r.ai.car = r.car; r.car.fahrer = r.ai; r.ai.track = track; r.ai.profile = r.remote || isMe ? null : Profile(id);
                r.ai.rettung = isMe; { var rn = r; r.ai.OnAus = a => { rn.finishTime = -1; if (selfTest) L($"      Ausfall {rn.name}: {a.lastReason}"); }; }
                SchadenAn(r);
                if (selfTest) { var rn = r; r.ai.OnReset = a => L($"      Reset {rn.name}: {a.lastReason}"); }
                if (isMe)
                {
                    me = r; audioCar = au; Cockpit.An(r.car, id, r.car.GetComponentInChildren<CarModel>());
                    r.ai.basePace = 0.97f * mySpec.ai;
                }
                else
                {
                    r.car.automatic = true; r.car.steerAssist = false; r.car.abs = 1; r.car.tc = 2;
                    r.car.kiGrip = stark.grip; r.ai.kraft = stark.kraft; r.ai.haerte = Mathf.InverseLerp(0.7f, 1f, aiPace);
                    r.ai.basePace = stark.pace * (1f - stark.streuung * (float)rnd.NextDouble());
                    r.ai.lineError = (0.2f + 0.8f * (float)rnd.NextDouble()) * Mathf.Lerp(1f, 0.4f, r.ai.haerte);
                    if (!r.remote && mode == 0) r.ai.Charakter(rnd, WildWert, Lernen.An && !netRace ? 0.9f : 0);
                    ai++;
                }
                racers.Add(r);
                AiDriver.AllCars.Add(r.car); feld.Dazu(r.car, isMe);
            }
            // Blech nur fuer die Autos rund um den Spieler vorbereiten, die anderen bei Bedarf (CarDamage.Bereit)
            int meiner = racers.IndexOf(me);
            for (int g = 0; g < racers.Count; g++) if (racers[g].car.damage && Landschaft.Moeglich && Mathf.Abs(g - meiner) <= 7) racers[g].car.damage.Warm();
            WarmUpDamage(); if (frei) FreiAufbauen(); Grafik.FeldGroesse(racers.Count);
            cam.car = me.car; umwelt.auto = me.car.transform; gefuehl.Auto(me.car, audioCar);
            bestEver = PlayerPrefs.GetFloat(BestKey, -1);
            PlaceGrid();
        }

        Feld feld;
        int GridIndex(int g) => track.Wrap(-(6 + g * TrackBuilder.StartRaster));
        float GridLat(int g) => (g % 2 == 0 ? 1 : -1) * 2.8f;

        void PlaceGrid()
        {
            ReplayLeeren();
            if ((mode == 2) != frei) mode = sitzung;      // im Menue nur umgeschaltet, aber nicht neu gestartet
            for (int g = 0; g < racers.Count; g++)
            {
                var r = racers[g]; if (r.verkehr) continue;
                int gi = mode == 0 ? GridIndex(g) : track.Wrap(-Mathf.Min(150, track.N / 5));
                AiDriver.Place(r.car, track, gi, mode == 0 ? GridLat(g) : track.lineOffset[gi]);
                r.idx = gi; r.ai.idx = gi;
                r.lap = 0; r.finished = false; r.lapInvalid = false; r.lastLap = r.bestLap = -1; r.split = r.bestSplit = null;
                r.cp.Clear();
                r.ai.active = false; r.ai.Bereit(); r.finishTime = 0; r.ai.resets = 0; r.ai.pace = r.ai.basePace;
                r.car.inputLocked = true;
            }
            ApplyCarSettings();
            cam.Snap();
            finishCount = 0; ergebnisSeite = -1;
            lightsOn = 0;
            SetLights(0);
            if (mode == 0)
            {
                state = State.Countdown;
                lightsTimer = 0;
                goTime = 5.6f + Random.Range(0.2f, 1.6f);
            }
            else if (frei) { FreiStart(); cam.Snap(); }
            else
            {
                // Zeitfahren: fliegender Start 300 m vor der Linie
                state = State.Racing;
                raceStart = Time.time;
                me.car.inputLocked = false;
                me.lap = 0;
                Msg("Zeitfahren: Runde beginnt an der Ziellinie", 3f);
            }
            autopilotApply();
            UpdateOrder();
        }

        void autopilotApply()
        {
            if (me == null) return;
            me.ai.active = autopilot && state == State.Racing;
            if (autopilot) AiTakesPlayerCar();
        }

        void SetLights(int n)
        {
            if (track.startLights == null) return;
            for (int k = 0; k < track.startLights.Length; k++)
            {
                var m = track.startLights[k].sharedMaterial;
                bool on = k < n;
                m.SetColor("_Color", on ? new Color(1f, 0.1f, 0.05f) : new Color(0.15f, 0.02f, 0.02f));
                m.SetColor("_EmissionColor", on ? new Color(4f, 0.2f, 0.1f) : Color.black);
            }
        }

        void Msg(string m, float t = 2.5f) { message = m; messageTimer = t; }

        // ======================= Ablauf =======================
        void Update()
        {
            PcUpdate();
            if (replay != null) { UpdateNet(); if (replay != null) ReplayUpdate(); return; }
            UpdateStudio();
            if (input.MenuTap) { if (menuOpen) Verlassen(); menuOpen = !menuOpen; Go(Page.Main); }
            UpdateNet();
            umwelt.studio = menuOpen && page == Page.Cars; gefuehl.pause = menuOpen; if (nachbild && me != null) nachbild.Stellen(me.car.rb.linearVelocity.magnitude, menuOpen);
            if (!menuOpen && state == State.Racing) Grafik.Messen(Time.unscaledDeltaTime);
            Time.timeScale = menuOpen && !selfTest && !netRace ? 0 : 1;
            if (messageTimer > 0) messageTimer -= Time.unscaledDeltaTime;
            if (track == null || me == null) return;
            if (!menuOpen && (mode == 2) != frei) mode = sitzung;

            if (!me.ai.active && !testDrive)
            {
                input.carSpeed = me.car.rb.linearVelocity.magnitude;
                if (menuOpen && netRace) { me.car.throttleIn = 0; me.car.brakeIn = 0.4f; me.car.steerIn = 0; }   // im Mehrspieler gibt es keine Pause
                else DrivePlayer(input.Steer, input.Throttle, input.Brake);
            }
            if (!menuOpen)
            {
                if (input.ShiftUp) me.car.Shift(1);
                if (input.ShiftDown) me.car.Shift(-1);
                if (input.CameraNext) cam.Next();
                if (input.ResetCar && state == State.Racing && !me.finished) { if (!StadtZurueck()) { me.ai.idx = me.idx; me.ai.Respawn(); if (Autobahn) { LaufEnde("Zurückgesetzt"); me.car.Anrollen(track.Forward(me.idx) * 28); } } me.lapInvalid = true; Msg(frei ? "Zurück auf der Straße und repariert" : "Zurückgesetzt und repariert – Runde ungültig", 2f); }
                if (!netRace && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) PlaceGrid();
            }
            bool camPage = menuOpen && page == Page.Kamera;
            input.lookBlock = camPage ? camArea : Rect.zero;
            if (!menuOpen || camPage) cam.Look(input.Look, input.Zoom, input.Looking, Time.unscaledDeltaTime);
            UpdateSlipstream(); Bergen();
            UpdateLine();
            if (menuOpen && !selfTest && !netRace) return;

            switch (state)
            {
                case State.Countdown:
                    if (netRace) lightsTimer = NetLights(); else lightsTimer += Time.deltaTime;
                    int n = Mathf.Clamp(Mathf.FloorToInt(lightsTimer), 0, 5);
                    if (n != lightsOn) { lightsOn = n; SetLights(n); }
                    if (lightsTimer >= goTime)
                    {
                        SetLights(0); lightsOn = 0;
                        state = State.Racing;
                        raceStart = Time.time - (netRace ? lightsTimer - goTime : 0);
                        foreach (var r in racers) { r.car.inputLocked = false; r.lapStart = raceStart; if (!r.player && !r.remote) r.ai.active = true; }
                        autopilotApply();
                        Msg("LOS!", 1.2f);
                    }
                    break;
                case State.Racing:
                case State.Finished:
                    if (frei) { FreiUpdate(); break; }
                    foreach (var r in racers) TrackRacer(r);
                    UpdateOrder(); SpielerBeobachten();
                    if (state == State.Finished) resultsTimer += Time.deltaTime;
                    break;
            }
        }

        void TrackRacer(Racer r)
        {
            int n = track.N;
            if (r.remote) { TrackRemote(r, n); return; }
            int prev = r.idx;
            r.idx = track.Nearest(r.car.transform.position, r.idx, 25);
            if (r.player && r.lap >= 1 && (!autopilot || lernTest)) Lernen.Punkt(track, r.idx, track.Lateral(r.car.transform.position, r.idx), r.car.rb.linearVelocity.magnitude);
            if (prev > n * 3 / 4 && r.idx < n / 4)
            {
                r.lap++;
                float now = Time.time;
                if (r.lap == 1)
                {
                    if (r.player) Lernen.RundeNeu(track);
                    if (mode == 1) { r.lapStart = now; r.lapInvalid = false; }
                }
                else
                {
                    float lt = now - r.lapStart;
                    if (selfTest) L($"      {r.name} Runde {r.lap - 1}: {Fmt(lt)}{(r.lapInvalid ? " (ungueltig)" : "")}");
                    r.lapStart = now;
                    r.lastLap = lt;
                    bool valid = !r.lapInvalid;
                    if (r.player && Lernen.An && (!autopilot || lernTest) && !frei) { var k100 = KiStaerke(0.9f, simcade || netRace); if (Lernen.RundeFertig(track, CarSpecs.Get(carId).Profile(track, k100.mu, k100.bremse), lt, track.idealLap, valid) && selfTest) L("      Runde gelernt: " + Lernen.Text(track)); }
                    if (valid && (r.bestLap < 0 || lt < r.bestLap)) { r.bestLap = lt; if (r.split != null) r.bestSplit = (float[])r.split.Clone(); }
                    if (r.split != null) System.Array.Clear(r.split, 0, r.split.Length);
                    if (r.player)
                    {
                        if (!valid) Msg($"Runde {r.lap - 1}: {Fmt(lt)}  (ungültig)", 4f);
                        else if (bestEver < 0 || lt < bestEver)
                        {
                            Msg($"Runde {r.lap - 1}: {Fmt(lt)}  STRECKENREKORD!", 5f);
                            bestEver = lt;
                            if (!selfTest && !autopilot) { PlayerPrefs.SetFloat(BestKey, lt); PlayerPrefs.Save(); }
                        }
                        else Msg($"Runde {r.lap - 1}: {Fmt(lt)}", 4f);
                    }
                    r.lapInvalid = false;
                    // wie im echten Rennen: ist der Sieger im Ziel, endet das Rennen fuer jeden an der Ziellinie, auch mit Rundenrueckstand
                    if (mode == 0 && !r.finished && !r.Aus && (r.lap > laps || !netRace && finishCount > 0))
                    {
                        r.finished = true;
                        r.finishTime = now - raceStart; r.zielRunden = Mathf.Min(laps, r.lap - 1);
                        finishCount++;
                        if (r.player)
                        {
                            state = State.Finished;
                            resultsTimer = 0; UpdateOrder(); bool kl = multi && !netRace;
                            Msg(r.pos == 1 ? "SIEG!" : kl && r.klassePos == 1 ? $"KLASSENSIEG in {CarSpecs.Class(r.klasse).name}!" : $"Ziel – Platz {r.pos}" + (kl ? $", in der Klasse {r.klassePos}" : ""), 5f);
                            AiTakesPlayerCar();
                            r.ai.pace = 0.7f;
                            r.ai.active = true;   // Auslaufrunde
                        }
                        else r.ai.pace *= 0.75f;
                    }
                }
            }
            else if (prev < n / 4 && r.idx > n * 3 / 4) r.lap--;

            if (r.player && r.lap >= 1 && !r.finished)
            {
                if (r.split == null || r.split.Length != n) r.split = new float[n];
                float t = Time.time - r.lapStart;
                int d = track.Delta(prev, r.idx);
                if (d > 0 && d < 40) for (int s = 1; s <= d; s++) r.split[track.Wrap(prev + s)] = t;
                else r.split[r.idx] = t;
            }

            int bucket = Mathf.FloorToInt(r.Progress(n) / 50f);
            if (!r.cp.ContainsKey(bucket)) r.cp[bucket] = Time.time;

            // Track Limits: alle vier Raeder neben der Strecke
            if (state == State.Racing || r.player)
            {
                int off = 0;
                foreach (var w in r.car.wheels) if (w.grounded && !w.props.track) off++;
                if (off == 4 && !r.lapInvalid && r.lap >= (mode == 1 ? 1 : 0))
                {
                    r.lapInvalid = true;
                    if (r.player) Msg("Strecke verlassen – Runde ungültig", 2f);
                    if (selfTest) L($"      {r.name} ungueltig bei {r.idx * track.spacing:0} m, seitlich {track.Lateral(r.car.transform.position, r.idx):0.0} m, Untergrund {r.car.wheels[0].surface}");
                }
            }
        }

        void UpdateOrder()
        {
            order.Clear(); order.AddRange(racers);
            int n = track.N;
            order.Sort((a, b) =>
            {
                if (a.finished != b.finished) return a.finished ? -1 : 1;
                if (a.finished) return a.zielRunden != b.zielRunden ? b.zielRunden.CompareTo(a.zielRunden) : a.finishTime.CompareTo(b.finishTime);
                if (a.Aus != b.Aus) return a.Aus ? 1 : -1;
                return b.Progress(n).CompareTo(a.Progress(n));
            });
            for (int i = 0; i < order.Count; i++)
            {
                order[i].pos = i + 1; int k = 1; for (int j = 0; j < i; j++) if (order[j].klasse == order[i].klasse) k++;
                order[i].klassePos = k;
            }
        }

        string Gap(Racer r)
        {
            if (r.Aus) return "Ausfall";
            var lead = order[0];
            if (r == lead) return r.finished ? Fmt(r.finishTime) : $"Runde {Mathf.Clamp(r.lap, 1, laps)}";
            if (r.finished && lead.finished && r.zielRunden < lead.zielRunden) return $"+{lead.zielRunden - r.zielRunden} Rd.";
            if (r.finished && lead.finished) return "+" + (r.finishTime - lead.finishTime).ToString("0.000");
            int n = track.N;
            int behind = lead.Progress(n) - r.Progress(n);
            if (behind > n) return $"+{behind / n} Rd.";
            int b = Mathf.FloorToInt(r.Progress(n) / 50f);
            if (r.cp.TryGetValue(b, out float t1) && lead.cp.TryGetValue(b, out float t0)) return "+" + Mathf.Max(0, t1 - t0).ToString("0.0");
            return "";
        }

        static string Fmt(float t)
        {
            if (t < 0) return "-:--.---";
            int m = (int)(t / 60);
            return $"{m}:{t - m * 60:00.000}";
        }

        // ======================= HUD =======================
        GUIStyle big, mid, small, box, btn, label, right, padStyle, tog;
        Texture2D white;

        void Styles()
        {
            if (big != null) return;
            white = Texture2D.whiteTexture;
            big = new GUIStyle(GUI.skin.label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            mid = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            small = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
            label = new GUIStyle(GUI.skin.label) { fontSize = 28, wordWrap = true };
            box = new GUIStyle(GUI.skin.box) { fontSize = 26, padding = new RectOffset(24, 24, 16, 16) };
            box.normal.background = MakeTex(new Color(0, 0, 0, 0.8f));
            // Handy: grosse Tasten (mind. ~9 mm), Schieberegler mit dickem Griff
            btn = new GUIStyle(GUI.skin.button) { fontSize = 30, fixedHeight = 76, margin = new RectOffset(6, 6, 6, 6) };
            // gewaehlte Option (Toggle im Tasten-Stil) deutlich gelb
            var sel = MakeTex(new Color(1f, 0.78f, 0.2f));
            btn.onNormal.background = btn.onHover.background = btn.onActive.background = btn.onFocused.background = sel;
            btn.onNormal.textColor = btn.onHover.textColor = btn.onActive.textColor = btn.onFocused.textColor = Color.black;
            TastenStil();
            padStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            tog = new GUIStyle(btn) { alignment = TextAnchor.MiddleLeft, wordWrap = true, fontSize = 26, fixedHeight = 0, padding = new RectOffset(22, 130, 18, 18) };
            tog.onNormal = tog.normal; tog.onHover = tog.hover; tog.onActive = tog.active; tog.onFocused = tog.focused;
            foreach (var s in new[] { big, mid, small, label, right, padStyle }) s.normal.textColor = Color.white;
            mid.fontSize = 34;
        }

        static Texture2D MakeTex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void Shadow(Rect r, string s, GUIStyle st)
        {
            var c = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }

        void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

        void Bar(Rect r, float v, Color c)
        {
            Fill(r, new Color(0, 0, 0, 0.5f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v), r.height), c);
        }

        void OnGUI()
        {
            Styles();
            SliderStyles();
            float scale = RaceInput.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float W = RaceInput.VW, H = 1080f;
            // Bildschirmraender (Kamera-Ausschnitt/abgerundete Ecken) freihalten
            var sa = Screen.safeArea;
            safeL = sa.xMin / scale; safeR = (Screen.width - sa.xMax) / scale;
            if (replay != null) { ReplayHud(W, H); return; }
            if (menuOpen && !selfTest && page == Page.Cars) { CarsPage(W, H); return; }
            if (track != null && me != null && (!menuOpen || selfTest)) { NameTags(scale); Hud(W, H); }
            if (menuOpen && !selfTest) Menu(W, H);
        }

        // Textstile einmal anlegen statt in jedem Bild
        readonly Dictionary<(GUIStyle, int, TextAnchor, FontStyle), GUIStyle> stile = new Dictionary<(GUIStyle, int, TextAnchor, FontStyle), GUIStyle>();
        GUIStyle Stil(GUIStyle b, TextAnchor a, int gr = 0, FontStyle? f = null)
        {
            var k = (b, gr, a, f ?? b.fontStyle);
            if (!stile.TryGetValue(k, out var s)) { s = new GUIStyle(b) { alignment = a, fontStyle = k.Item4 }; if (gr > 0) s.fontSize = gr; stile[k] = s; }
            return s;
        }

        void Hud(float W, float H)
        {
            if (state == State.Finished && resultsTimer > 3f && !menuOpen && Event.current.type != EventType.Repaint) { Results(W, H); return; }
            if (Event.current.type != EventType.Repaint) return;      // nur Anzeige, keine Eingabe
            var car = me.car;
            if (!menuOpen && !selfTest) Controls(W, H);
            // Tacho (unten Mitte, zwischen den Touch-Feldern)
            bool instr = InstrumenteSichtbar; CockpitDaten();
            if (!instr) Tacho(W, H, car);
            if (brakeHelp > 0 && !frei && (!instr || brakeHelpActive)) Lamp(instr ? new Rect(W / 2 - 55, 226, 110, 28) : new Rect(W / 2 - TachoB / 2 + 184, H - 58, 100, 28), "BREMSH.", true, brakeHelpActive);
            if (car.slipstream > 0.3f) Shadow(new Rect(W / 2 - 200, instr ? 188 : H - 282, 400, 34), "WINDSCHATTEN", Stil(small, TextAnchor.MiddleCenter, 0, FontStyle.Bold));

            // Runde / Zeiten
            float now = Time.time;
            bool racing = state != State.Countdown && me.lap >= 1 && !me.finished;
            float cur = racing ? now - me.lapStart : 0;
            if (frei) FreiHud(W); else {
            string lapTxt = mode == 0 ? $"Runde {Mathf.Clamp(me.lap, 1, laps)}/{laps}" : (me.lap >= 1 ? $"Runde {me.lap}" : "Aufwärmrunde");
            Feld(new Rect(W / 2 - 230, 12, 460, 128));
            Shadow(new Rect(W / 2 - 220, 14, 440, 34), lapTxt, Stil(mid, TextAnchor.MiddleCenter, 24));
            var curStyle = Stil(big, big.alignment, 44);
            curStyle.normal.textColor = me.lapInvalid ? new Color(1f, 0.45f, 0.4f) : big.normal.textColor;
            Shadow(new Rect(W / 2 - 220, 46, 440, 56), me.finished ? Fmt(me.finishTime) : Fmt(cur), curStyle);
            Shadow(new Rect(W / 2 - 220, 102, 440, 30), $"Letzte {Fmt(me.lastLap)}   Beste {Fmt(me.bestLap)}" + (bestEver > 0 ? $"   Rekord {Fmt(bestEver)}" : ""),
                Stil(small, TextAnchor.MiddleCenter));

            // Live-Delta zur besten Runde
            if (racing && me.bestSplit != null && me.split != null && me.idx > 10 && me.bestSplit[me.idx] > 0 && me.split[me.idx] > 0)
            {
                float dl = me.split[me.idx] - me.bestSplit[me.idx];
                var ds = Stil(mid, TextAnchor.MiddleCenter, 26);
                ds.normal.textColor = dl <= 0 ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.4f, 0.35f);
                Feld(new Rect(W / 2 - 80, 144, 160, 40));
                Shadow(new Rect(W / 2 - 80, 144, 160, 40), (dl <= 0 ? "−" : "+") + Mathf.Abs(dl).ToString("0.00"), ds);
            }

            }

            // Position + Tabelle
            if (mode == 0 && !frei)
            {
                Feld(new Rect(18, 14, 330, 74));
                Shadow(new Rect(24, 14, 300, 70), $"P{me.pos}/{racers.Count}", Stil(big, TextAnchor.MiddleLeft, 56));
                float ty = 92;
                bool klassen = multi && !netRace;
                if (klassen) { Shadow(new Rect(200, 22, 140, 56), $"{CarSpecs.Class(me.klasse).name}\nP{me.klassePos}", Stil(small, TextAnchor.MiddleRight, 22, FontStyle.Bold)); }
                int rows = Mathf.Min(order.Count, 12), ab = order.Count > 12 ? Mathf.Clamp(me.pos - 1 - 5, 3, order.Count - 9) : 3;      // grosse Felder: Spitze und die Autos um den Spieler
                Feld(new Rect(18, ty - 4, 330, rows * 28 + 8), 12);
                for (int z = 0; z < rows; z++)
                {
                    int i = z < 3 ? z : ab + z - 3; var r = order[i];
                    float ry = ty + z * 28; if (z == 3 && ab > 3) Fill(new Rect(18, ry - 3, 330, 2), new Color(1, 1, 1, 0.35f));
                    if (r.player) Fill(new Rect(18, ry - 2, 330, 28), new Color(1f, 1f, 1f, 0.18f));
                    Shadow(new Rect(26, ry, 40, 26), (i + 1).ToString(), small);
                    Fill(new Rect(62, ry + 5, 6, 16), klassen ? CarSpecs.Class(r.klasse).color : r.color);
                    Shadow(new Rect(76, ry, 160, 26), r.name + (r.finished ? " ⚑" : ""), small);
                    Shadow(new Rect(200, ry, 140, 26), Gap(r), right);
                }
            }

            Minimap(new Rect(W - 270, 150, 240, 240));
            DamageHud(new Rect(W - 270, 398, 240, 128));

            // Startampel
            if (state == State.Countdown)
            {
                float lx = W / 2 - 5 * 70 / 2f;
                Rund(new Rect(lx - 12, 170, 5 * 70 + 14, 82), new Color(0.05f, 0.05f, 0.05f, 0.88f), 20);
                for (int k = 0; k < 5; k++) Rund(new Rect(lx + k * 70, 180, 60, 60), k < lightsOn ? new Color(1f, 0.1f, 0.05f) : new Color(0.2f, 0.05f, 0.05f), 30);
            }
            if (messageTimer > 0) Shadow(new Rect(W / 2 - 600, H / 2 - 240, 1200, 60), message, Stil(big, big.alignment, 38));

            if (state == State.Finished && resultsTimer > 3f && !menuOpen) Results(W, H);
        }


        Texture2D kartenBild; Track kartenVon;
        Vector2 mapMin, mapMax;
        void Minimap(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (mapMax == mapMin)
            {
                mapMin = new Vector2(float.MaxValue, float.MaxValue); mapMax = -mapMin;
                foreach (var c in track.center) { mapMin = Vector2.Min(mapMin, new Vector2(c.x, c.z)); mapMax = Vector2.Max(mapMax, new Vector2(c.x, c.z)); }
            }
            Feld(r);
            float s = Mathf.Min((r.width - 20) / (mapMax.x - mapMin.x), (r.height - 20) / (mapMax.y - mapMin.y));
            Vector2 off = new Vector2(r.x + r.width / 2 - (mapMin.x + mapMax.x) / 2 * s, r.y + r.height / 2 + (mapMin.y + mapMax.y) / 2 * s);
            Vector2 Map(Vector3 p) => new Vector2(off.x + p.x * s, off.y - p.z * s);
            if (kartenBild == null || kartenVon != track)
            {
                // Streckenverlauf einmal in ein Bild malen (doppelte Aufloesung)
                if (kartenBild) Destroy(kartenBild);
                int w = (int)r.width * 2, h = (int)r.height * 2; var px = new Color32[w * h];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(230, 230, 230, 0);
                for (int i = 0; i < track.N; i++)
                {
                    var m = (Map(track.center[i]) - r.position) * 2;
                    for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++)
                    {
                        int X = (int)m.x + x, Y = h - 1 - ((int)m.y + y); if (X < 0 || Y < 0 || X >= w || Y >= h) continue;
                        byte a = (byte)(Mathf.Clamp01(4.4f - Mathf.Sqrt(x * x + y * y)) * 217); if (a > px[Y * w + X].a) px[Y * w + X].a = a;
                    }
                }
                kartenBild = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; kartenBild.SetPixels32(px); kartenBild.Apply(false, true); kartenVon = track;
            }
            GUI.color = Color.white; GUI.DrawTexture(r, kartenBild);
            var sf = Map(track.center[0]);
            if (Stadt)
            {
                var st = new Color(0.9f, 0.9f, 0.9f, 0.55f); var ra = Stadtplan.Rand; var a = Map(new Vector3(ra.xMin, 0, ra.yMax)); Fill(new Rect(a.x, a.y, ra.width * s, ra.height * s), new Color(0.95f, 0.55f, 0.2f, 0.35f));
                foreach (float x in Stadtplan.SX) { a = Map(new Vector3(x, 0, ra.yMax)); Fill(new Rect(a.x - 0.5f, a.y, 1, ra.height * s), st); } foreach (float z in Stadtplan.SZ) { a = Map(new Vector3(ra.xMin, 0, z)); Fill(new Rect(a.x, a.y - 0.5f, ra.width * s, 1), st); }
            }
            else if (frei && !Autobahn) { var a = Map(new Vector3(TrackBuilder.Park.xMin, 0, TrackBuilder.Park.yMax)); Fill(new Rect(a.x, a.y, TrackBuilder.Park.width * s, TrackBuilder.Park.height * s), new Color(0.95f, 0.55f, 0.2f, 0.7f)); }
            else Fill(new Rect(sf.x - 4, sf.y - 4, 8, 8), Color.black);
            foreach (var rc in racers)
            {
                if (rc.player) continue;
                var m = Map(rc.car.transform.position); bool viele = racers.Count > 20;
                if (!viele) Fill(new Rect(m.x - 5, m.y - 5, 10, 10), Color.black);
                Fill(viele ? new Rect(m.x - 3, m.y - 3, 6, 6) : new Rect(m.x - 4, m.y - 4, 8, 8), multi && !netRace ? CarSpecs.Class(rc.klasse).color : rc.color);
            }
            var p = Map(me.car.transform.position); p = new Vector2(Mathf.Clamp(p.x, r.x + 7, r.xMax - 7), Mathf.Clamp(p.y, r.y + 7, r.yMax - 7));
            Fill(new Rect(p.x - 7, p.y - 7, 14, 14), Color.black);
            Fill(new Rect(p.x - 5, p.y - 5, 10, 10), new Color(1f, 0.85f, 0.1f));
        }

        int ergebnisSeite = -1;
        void Results(float W, float H)
        {
            const int Zeilen = 18; bool klassen = multi && !netRace; int seiten = (order.Count + Zeilen - 1) / Zeilen; if (ergebnisSeite < 0) ergebnisSeite = (me.pos - 1) / Zeilen; ergebnisSeite = Mathf.Clamp(ergebnisSeite, 0, seiten - 1);
            float w = klassen ? 880 : 720, h = 110 + Mathf.Min(Zeilen, order.Count) * 36 + (seiten > 1 ? 84 : 0);
            GUILayout.BeginArea(new Rect(W / 2 - w / 2, H / 2 - h / 2, w, h + 80), box);
            GUILayout.Label("ERGEBNIS – " + Tracks.All[trackIdx].name + (klassen ? $" · {CarSpecs.Class(me.klasse).name}: Platz {me.klassePos}" : ""), mid);
            for (int i = ergebnisSeite * Zeilen; i < Mathf.Min(order.Count, (ergebnisSeite + 1) * Zeilen); i++)
            {
                var r = order[i];
                GUILayout.BeginHorizontal();
                var ze = Stil(label, TextAnchor.MiddleLeft, 24, r.player ? FontStyle.Bold : FontStyle.Normal); ze.normal.textColor = r.player ? new Color(1f, 0.85f, 0.25f) : Color.white; var H1 = GUILayout.Height(32);
                GUILayout.Label($"{r.pos}.", ze, GUILayout.Width(50), H1);
                GUILayout.Label(r.name, ze, GUILayout.Width(200), H1);
                if (klassen) GUILayout.Label($"{CarSpecs.Class(r.klasse).name} P{r.klassePos}", ze, GUILayout.Width(170), H1);
                GUILayout.Label(r.finished ? (r == order[0] ? Fmt(r.finishTime) : Gap(r)) : r.Aus ? "Ausfall" : "fährt noch", ze, GUILayout.Width(150), H1);
                GUILayout.Label("Beste " + Fmt(r.bestLap), ze, H1);
                GUILayout.EndHorizontal();
            }
            if (seiten > 1)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("◀", btn, GUILayout.Width(160))) ergebnisSeite--;
                GUILayout.Label($"Seite {ergebnisSeite + 1} / {seiten}", Stil(label, TextAnchor.MiddleCenter), GUILayout.Height(76));
                if (GUILayout.Button("▶", btn, GUILayout.Width(160))) ergebnisSeite++;
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal(); if (ReplayDa && GUILayout.Button("Replay", btn)) ReplayStart();
            if (netRace) { if (GUILayout.Button(net.host ? "Zurück zur Lobby" : "Lobby", btn)) { if (net.host) net.HostLobby(); menuOpen = true; Go(Page.Netz); } }
            else
            {
            if (GUILayout.Button(serienRennen ? "Wiederholen" : "Neustart", btn)) PlaceGrid();
            if (serienRennen) { if (GUILayout.Button("Zur Wertung", btn)) { SerieWerten(); serienSeite = true; menuOpen = true; Go(Page.Main); } }
            else if (GUILayout.Button("Menü", btn)) menuOpen = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ======================= Menue =======================
        Vector2 scroll;
        float safeL, safeR;
        bool dragging;
        float dragSum;
        void Go(Page p) { page = p == Page.Main && net != null ? Page.Netz : p; scroll = Vector2.zero; }

        void Title(string s) { GUILayout.Label(s, mid); GUILayout.Space(6); }

        void Starten()
        {
                PlayerPrefs.SetInt("gt.track", trackIdx); PlayerPrefs.SetInt("gt.mode", mode); PlayerPrefs.SetInt("gt.nacht", nacht ? 1 : abend ? 2 : 0); PlayerPrefs.SetInt("gt.opp", opponents);
                PlayerPrefs.SetInt("gt.wild", wildStufe); PlayerPrefs.SetInt("gt.lernen", Lernen.An ? 1 : 0);
                SichereFeld(); PlayerPrefs.SetInt("gt.verkehr", verkehrZahl); PlayerPrefs.SetInt("gt.dichte", dichte); PlayerPrefs.SetInt("gt.laps", laps); PlayerPrefs.SetInt("gt.grid", gridChoice); PlayerPrefs.SetFloat("gt.ai", aiPace);
                SaveCar();
                mapMin = mapMax = Vector2.zero;
                BuildSession();
                menuOpen = false; serienRennen = false;
        }

        void MainPage()
        {
                        UpdateBanner();
            if (!serienSeite) CarBanner();
            ModusWahl();
            if (serienSeite) { SerienPage(); GUILayout.Space(20); return; }
            if (mode == 2) FreiMenue();
            else
            {
                Kopf("STRECKE");
                int neu = StreckenWahl(trackIdx); if (neu != trackIdx) { trackIdx = neu; laps = Tracks.All[neu].runden; }
                string rk = BestKeyFor(Tracks.All[trackIdx].id); GUILayout.Label(Tracks.All[trackIdx].info + (PlayerPrefs.GetFloat(rk, -1) > 0 ? $"   ·   Rekord {Fmt(PlayerPrefs.GetFloat(rk))}" : ""), small);
            }
            nacht = TagNacht(nacht);
            if (mode == 0)
            {
                FeldWahl();
                laps = Stepper("Runden", laps, 1, 15);
                aiPace = Stepper("KI-Stärke %", Mathf.RoundToInt(aiPace * 100f), 70, 120) / 100f;
                FahrstilWahl();
                Kopf("STARTPLATZ");
                GUILayout.BeginHorizontal();
                for (int i = 0; i < GridNames.Length; i++) if (GUILayout.Toggle(gridChoice == i, GridNames[i], btn)) gridChoice = i;
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(20);
        }

        bool TagNacht(bool n)
        {
            Kopf("TAGESZEIT");
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(!n && !abend, "Tag", btn) && (n || abend)) n = abend = false;
            if (GUILayout.Toggle(!n && abend, "Abendsonne", btn) && (n || !abend)) { n = false; abend = true; }
            if (GUILayout.Toggle(n, "Nacht", btn) && !n) { n = true; abend = false; }
            GUILayout.EndHorizontal();
            return n;
        }

        /// <summary>Zahl mit grossen −/+ Tasten (auf dem Handy besser als ein Schieberegler).</summary>
        int Stepper(string name, int v, int min, int max, bool wrap = false, int gross = 0)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{name}: {v}", label, GUILayout.Height(76));
            if (gross > 0 && GUILayout.Button("−" + gross, btn, GUILayout.Width(110))) v -= gross;
            if (GUILayout.Button("−", btn, GUILayout.Width(110))) v = v <= min && wrap ? max : v - 1;
            if (GUILayout.Button("+", btn, GUILayout.Width(110))) v = v >= max && wrap ? min : v + 1;
            if (gross > 0 && GUILayout.Button("+" + gross, btn, GUILayout.Width(110))) v += gross;
            GUILayout.EndHorizontal();
            return Mathf.Clamp(v, min, max);
        }

        float Slider(string name, float v, float min, float max, string fmt = "0.00")
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{name}: {v.ToString(fmt)}", label, GUILayout.Width(480));
            GUILayout.BeginVertical();
            GUILayout.Space(30);
            v = GUILayout.HorizontalSlider(v, min, max, sliderStyle, thumbStyle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
            return v;
        }

        GUIStyle sliderStyle, thumbStyle;
        void SliderStyles()
        {
            if (sliderStyle != null) return;
            sliderStyle = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 16, margin = new RectOffset(20, 40, 0, 0) };
            sliderStyle.normal.background = RundBild(new Color(0.3f, 0.33f, 0.38f, 1), Color.clear, 7); sliderStyle.border = new RectOffset(8, 8, 7, 7);
            thumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedHeight = 56, fixedWidth = 56, margin = new RectOffset(0, 0, -20, 0) };
            thumbStyle.normal.background = thumbStyle.active.background = thumbStyle.hover.background = RundBild(Accent, new Color(1, 1, 1, 0.35f), 24); thumbStyle.border = new RectOffset(23, 23, 23, 23);
        }

        void ControlsPage()
        {
            if (Pc && !input.touchAn) { PcSteuerung(); return; }
            Title("Steuerung");
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(input.ctrl == RaceInput.Ctrl.Neigen, "Neigen (Handy kippen)", btn)) input.ctrl = RaceInput.Ctrl.Neigen;
            if (GUILayout.Toggle(input.ctrl == RaceInput.Ctrl.Tasten, "Lenktasten ◀ ▶", btn)) input.ctrl = RaceInput.Ctrl.Tasten;
            GUILayout.EndHorizontal();
            if (input.ctrl == RaceInput.Ctrl.Neigen)
            {
                if (!SystemInfo.supportsAccelerometer) GUILayout.Label("Dieses Gerät hat keinen Neigungssensor – es wird mit den Lenktasten gesteuert.", label);
                GUILayout.Label("Halte das Handy wie ein Lenkrad quer vor dich. Links unten bremsen, rechts unten Gas.", label);
                input.tiltMax = Mathf.Round(Slider("Neigung für vollen Einschlag (°)", input.tiltMax, 10, 45, "0"));
                GUILayout.Label($"Neigung jetzt: {input.TiltDeg:+0;-0;0}°   Lenkung {input.Steer:+0.00;-0.00;0.00}", label);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Jetzige Haltung = geradeaus", btn)) input.CalibrateCenter();
                if (GUILayout.Button("Mitte zurücksetzen", btn)) { input.tiltCenter = 0; input.Save(); }
                GUILayout.EndHorizontal();
                input.tiltInvert = Toggle(input.tiltInvert, "Lenkrichtung umkehren");
            }
            else
            {
                GUILayout.Label("Links unten lenken (◀ ▶), rechts unten Gas und Bremse. Mehrere Finger gleichzeitig gehen.", label);
                input.steerSpeed = Mathf.Round(Slider("Lenkgeschwindigkeit", input.steerSpeed, 1.5f, 6f, "0.0") * 10f) / 10f;
            }
            GUILayout.Space(10);
            Kopf("DRIFT-TASTE");
            input.driftTaste = Toggle(input.driftTaste, "Drift-Taste anzeigen");
            GUILayout.Label("Halten und lenken: Das Heck kommt herum und hält den Winkel, je weiter du lenkst, desto mehr. Gas gibt sie mit. Loslassen fängt das Auto wieder ein.", tippStil);
            Kopf("TASTEN");
            input.groesse = Mathf.Round(Slider("Größe der Tasten", input.groesse * 100, 80, 120, "0") / 5) / 20f;
            input.deckkraft = Mathf.Round(Slider("Sichtbarkeit der Tasten", input.deckkraft * 100, 10, 100, "0") / 10) / 10f;
            GUILayout.Label("Oben rechts: Pfeil = zurück auf die Strecke und reparieren, Kamera = Ansicht wechseln, Pause = Menü.", tippStil);
            GUILayout.Space(10);
        }

        void OptionsPage()
        {
            Title("Optionen");
            SimcadeOptions();
            Kopf("GETRIEBE");
            bool auto = PlayerPrefs.GetInt("car.auto", 1) == 1;
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(auto, "Automatik", btn)) auto = true;
            if (GUILayout.Toggle(!auto, "Selbst schalten (+/−)", btn)) auto = false;
            GUILayout.EndHorizontal();
            PlayerPrefs.SetInt("car.auto", auto ? 1 : 0);
            if (!simcade)
            {
            bool assist = Toggle(PlayerPrefs.GetInt("car.assist", 1) == 1, "Lenkhilfe (Räder schlagen nur so weit ein, wie die Reifen greifen)");
            PlayerPrefs.SetInt("car.assist", assist ? 1 : 0);
            bool ss = Toggle(PlayerPrefs.GetInt("car.speedsteer", 1) == 1, "Weniger Lenkeinschlag bei hohem Tempo");
            PlayerPrefs.SetInt("car.speedsteer", ss ? 1 : 0);
            bool abs = Toggle(PlayerPrefs.GetInt("car.abs", 1) == 1, "ABS");
            PlayerPrefs.SetInt("car.abs", abs ? 1 : 0);
            int tc = Stepper("Traktionskontrolle (0 = aus)", PlayerPrefs.GetInt("car.tc", 2), 0, 3);
            PlayerPrefs.SetInt("car.tc", tc);
            }
            if (me != null && !me.ai.active) ApplyCarSettings();
            GUILayout.Space(8);
            Kopf("VIBRATION BEI CURBS, STÖSSEN UND SCHALTEN");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 4; i++) if (GUILayout.Toggle(Gefuehl.Vibration == i, Gefuehl.Namen[i], btn) && Gefuehl.Vibration != i) { Gefuehl.Vibration = i; PlayerPrefs.SetInt("gt.vibration", i); gefuehl.Probe(); }
            GUILayout.EndHorizontal();
            AnzeigeOptionen();
            Kopf("GRAFIK");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Grafik.Namen.Length; i++) if (GUILayout.Toggle(Grafik.Stufe == i, Grafik.Namen[i], btn) && Grafik.Stufe != i) Grafik.Setzen(i, true);
            GUILayout.EndHorizontal();
            { bool u = Toggle(Nachbild.Unschaerfe, "Leichte Unschärfe am Rand bei hohem Tempo"); if (u != Nachbild.Unschaerfe) { Nachbild.Unschaerfe = u; PlayerPrefs.SetInt("gt.unschaerfe", u ? 1 : 0); } }
            if (Application.isMobilePlatform)
            {
                Grafik.Auto = Toggle(Grafik.Auto, "Automatisch senken, wenn es ruckelt");
                PlayerPrefs.SetInt("grafik.auto", Grafik.Auto ? 1 : 0);
            }
            GUILayout.Space(8);
            if (GUILayout.Button("Kamera und Sitzposition", btn)) Go(Page.Kamera);
            if (audioCar)
            {
                audioCar.volume = Slider("Lautstärke", audioCar.volume, 0, 1);
                PlayerPrefs.SetFloat("audio.vol", audioCar.volume);
            }
            GUILayout.Space(10);
        }

        void HelpPage()
        {
            Title("Hilfe");
            if (Pc) GUILayout.Label("Am PC: Lenkrad mit Force Feedback, Xbox- oder PlayStation-Gamepad oder Tastatur. Das Spiel erkennt Geräte beim Einstecken und nimmt das, was du gerade benutzt. " +
                "Belegung, Lenkwinkel und Kräfte stehen unter \"Steuerung\", Vollbild und VSync unter \"Optionen\". Wo unten von Touch-Tasten die Rede ist, gelten am PC deine Tasten.\n", label);
            GUILayout.Label(
                "Rennen: Start nach der Ampel – fünf rote Lichter gehen nacheinander an, wenn alle ausgehen: LOS. " +
                "Wer nach der eingestellten Rundenzahl zuerst über die Ziellinie fährt, gewinnt. Oben links stehen Position und Abstände. Ist der Sieger im Ziel, endet das Rennen für jeden an der Ziellinie. " +
                "Auf Rundkursen fahren bis zu 25 Gegner mit, auf Ovalen und bei \"Mehrere Klassen\" bis zu 60. KI-Autos werden nicht zurückgesetzt: Wer feststeckt oder auf dem Dach liegt, fällt aus. " +
                "Die KI-Stärke stellst du zwischen 70 und 110 % ein, 100 % ist richtig schnell.\n\n" +
                "Freie Fahrt: Eine offene Welt ohne Runden, mit Landstraße, Verkehr, Wiesen und Stuntpark. Sprünge und Drifts werden gemessen. Bäume sind hart. RESET bringt dich zurück auf die Straße.\n\n" +
                "Highway: Eine eigene Karte nur mit Autobahn und dichtem Verkehr. Knapp vorbeifahren bringt Punkte, mehrere hintereinander erhöhen den Faktor. Eine Berührung beendet den Lauf. Wie voll es ist, stellst du im Menü ein.\n\n" +
                "Replay: In der Pause oder nach dem Rennen auf REPLAY tippen. Du kannst spulen, Zeitlupe wählen, die Kamera wechseln und jedes Auto ansehen. Die Aufnahme bleibt bis zum nächsten Start.\n\n" +
                "Steuerung: Neigen – das Handy wie ein Lenkrad kippen. Oder Lenktasten ◀ ▶ links unten. Umschalten unter \"Steuerung\".\n" +
                "GAS rechts unten, BREMSE links unten (bei Lenktasten neben dem Gas). Oben rechts: Pfeil RESET (zurücksetzen und reparieren), Kamera, Pause.\n" +
                "DRIFT neben dem Gas: halten und lenken, dann rutscht das Heck und bleibt im Winkel. Loslassen, und das Auto fängt sich. Bremsen und wieder Gas geben geht auch im Drift. Größe und Sichtbarkeit der Tasten stellst du unter \"Steuerung\" ein.\n\n" +
                "Kamera: Wische neben den Tasten über den Bildschirm, um dich umzusehen, mit zwei Fingern zoomst du. Beim Fahren schwenkt sie von selbst zurück. " +
                "Sitzhöhe, Sichtfeld und Kamerawackeln stellst du unter Optionen → Kamera und Sitzposition ein, die Vibration unter Optionen.\n\n" +
                "Track Limits: Sind alle vier Räder neben der Strecke (hinter der weißen Linie), wird die Runde ungültig (Zeit rot).\n\n" +
                "Simcade: Dein Auto hat mehr Grip und fängt Dreher ab. Folge der Ideallinie: grün Gas, gelb lupfen, rot bremsen. " +
                "Dicht hinter einem anderen Auto bist du im Windschatten schneller. Bremshilfe, automatisches Gas und das Fahrmodell \"Simulation\" findest du unter Optionen.\n\n" +
                "Fahrtipps: Die Tafeln 3-2-1 stehen 150/100/50 m vor der Kurve. Gerade anbremsen, sanft einlenken, " +
                "erst am Scheitel wieder Gas. Mit viel Tempo drückt der Abtrieb das Auto auf die Straße.\n\n" +
                "Schaden: Unfälle verbeulen das Blech und zerkratzen den Lack; bei harten Treffern reißen Stoßstangen, Hauben, Türen, Kotflügel, Flügel und Räder ab, und Scheiben zersplittern. Darunter siehst du Motor und Rahmen. " +
                "Fehlt ein Rad oder ist der Motor zerstört, ist es ein Totalschaden: Das Auto fährt nicht mehr. RESET bringt ein repariertes Auto; mit Schaden \"Hart\" ist das Rennen dann vorbei. Auch Gegner fallen so aus.\n\n" +
                "Oval: Auf der Außenmauer steht ein Fangzaun, der Autos und Teile auf der Strecke hält.\n\n" +
                "Updates: Gibt es eine neue Version, steht das oben im Hauptmenü. Das Spiel lädt und installiert sie selbst; Rekorde bleiben erhalten.\n\n" +
                "Mehrspieler: Alle Handys ins selbe WLAN (oder in den Hotspot eines Handys). Einer tippt auf \"Rennen eröffnen\", die anderen auf \"Rennen suchen\". " +
                "Alle brauchen dieselbe Spielversion. Im Mehrspieler gibt es keine Pause.\n\n" +
                "Autos: Unter \"Auto wechseln\" stehen " + CarSpecs.Classes.Length + " Klassen. Die Gegner fahren Autos deiner Klasse, bei \"Mehrere Klassen\" auch andere. Rekorde zählen je Auto.", label);
            GUILayout.Space(10);
            if (GUILayout.Button("Modelle und Lizenzen", btn)) Go(Page.Credits);
        }

        void CreditsPage()
        {
            Title("Modelle und Lizenzen");
            GUILayout.Label(CarSpawner.Credits() + "\n\nBäume: \"Low Poly Forest Tree Pack\" von 99.Miles (sketchfab.com/99.Miles), CC-BY 4.0, verändert.\nSteine: \"Lowpoly Rocks - Free Download\" von Loïc Norgeot (sketchfab.com/norgeotloic), CC-BY 4.0, verändert." + "\n\nAufnahmen von freesound.org, geschnitten und bearbeitet: Porsche 911 von jerry.berumen, CC-BY 4.0. V6 am Auspuff von EvanBoyerman, CC-BY 4.0. Ferrari 355 von enginemusic, CC-BY 3.0. Gemeinfrei (CC0): Maserati von myeclecticself, Formelwagen von Ears68, Fehlzündungen von modusmogulus, Reifen von audible-edge, Kies von seth-m, Unfälle von squareal, magnuswaker und dslrguide, Leitplanke von Pól. NASCAR-Motor von enginemusic, CC-BY 3.0. Rallyeauto von efksound, CC-BY 3.0. Gangwechsel von qubodup, CC-BY 4.0. Gemeinfrei (CC0): Sportwagen von florianreichelt, Lamborghini von cheesepuff, Toyota Supra von editboy23, V8 mit Kompressor von Ears68, Turbo von EwanPenman11, Rüttelstreifen von bsumusictech, Publikum von FoolBoyMedia, Boxencrew von Bobby Beck." + "\n\nVerlauf der Nordschleife: © OpenStreetMap-Mitwirkende, ODbL 1.0 (openstreetmap.org/copyright). Verlauf von Spa: bacinger/f1-circuits, © Tomislav Bacinger, MIT. Geländehöhen: EU-DEM (Copernicus, Europäische Union). Alles geglättet und vereinfacht, keine Verbindung zu den Betreibern der Rennstrecken." + "\n\nDas Porsche-Modell darf nur nicht-kommerziell verwendet werden.", label);
            GUILayout.Space(10);
            if (GUILayout.Button("Zurück", btn)) Go(Page.Help);
        }

        // ======================= Selbsttest =======================
        void L(string s) { log.AppendLine(s); Debug.Log("[SELFTEST] " + s); }

        static string Arg(string[] a, string n) { int i = System.Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        IEnumerator SelfTest()
        {
            menuOpen = false;
            Time.captureDeltaTime = 1f / 50f;
            bool fail = false;
            yield return null;
            L($"Physik {1f / Time.fixedDeltaTime:0} Hz, Handy-Modus {mobile}");
            autopilot = true;
            bool quick = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-quick") >= 0;
            var args = System.Environment.GetCommandLineArgs();
            int ai_ = System.Array.IndexOf(args, "-trace");
            bool traceOn = ai_ >= 0;
            int traceA = traceOn && args.Length > ai_ + 2 ? int.Parse(args[ai_ + 1]) / 2 : 120, traceB = traceOn && args.Length > ai_ + 2 ? int.Parse(args[ai_ + 2]) / 2 : 230;
            int ti_ = System.Array.IndexOf(args, "-track");
            int onlyTrack = ti_ >= 0 && args.Length > ti_ + 1 ? int.Parse(args[ti_ + 1]) : -1;
            int[][] runs = onlyTrack >= 0 ? new[] { new[] { onlyTrack, 7, Tracks.All[onlyTrack].testRunden } } : quick ? new[] { new[] { 1, 5, 2 } } : new[] { new[] { 0, 7, 2 }, new[] { 1, 5, 2 }, new[] { 2, 7, 2 } };
            // Teil-Laeufe fuer parallele Prozesse: "-part simcade -track N" oder "-part drive", Ergebnis in "-out Datei"
            if (Arg(args, "-car") != null) carId = CarSpecs.Get(Arg(args, "-car")).id;
            string part = Arg(args, "-part") ?? "";
            string outFile = Arg(args, "-out") ?? "selftest.txt";
            if (part != "") runs = new int[0][];
            if (part == "feldbild") yield return FeldBilder(args, r => fail |= !r);
            if (part == "frei") yield return FreiTest(r => fail |= !r);
            if (part == "stadt") yield return StadtTest(r => fail |= !r);
            if (part == "details") yield return DetailTest(args, r => fail |= !r);
            if (part == "replay") yield return ReplayTest(args, r => fail |= !r);
            if (part == "highway") yield return AutobahnTest(r => fail |= !r);
            if (part == "highwaybild") yield return AutobahnBilder(r => fail |= !r);
            if (part == "stadtbild") yield return StadtBilder(args, r => fail |= !r);
            if (part == "drift") yield return DriftTest(r => fail |= !r);
            if (part == "eingabe") yield return EingabeTest(r => fail |= !r);
            if (part == "effekte") yield return EffektBilder(r => fail |= !r);
            if (part == "boden") yield return BodenTest(r => fail |= !r);
            if (part == "schleuder") CarDamage.RestAus = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ohnerest") >= 0; if (part == "schleuder") yield return SchleuderTest(r => fail |= !r);
            if (part == "serie") yield return SerieTest(args, r => fail |= !r);
            if (part == "ton") yield return TonTest(args, r => fail |= !r);
            if (part == "ki") yield return KiTest(args, r => fail |= !r);
            if (part == "selbst") yield return SelbstTest(args, r => fail |= !r);
            if (part == "wild") yield return WildTest(args, r => fail |= !r);
            if (part == "kamera") yield return CameraTest(r => fail |= !r);
            if (part == "schmutz") yield return SchmutzTest(carId, r => fail |= !r);
            if (part == "lack") yield return LackBilder(carId, r => fail |= !r);
            if (part == "zaun") yield return ZaunBilder(r => fail |= !r);
            if (part == "motor") yield return MotorBilder(r => fail |= !r);
            if (part == "ruckler") yield return RucklerTest(r => fail |= !r);
            if (part == "grafik") yield return GrafikTest(args, r => fail |= !r);
            if (part == "cockpit") yield return CockpitTest(args, r => fail |= !r);
            if (part == "nacht") yield return NachtTest(args, r => fail |= !r);
            if (part == "netz") yield return NetTest(args, r => fail |= !r);
            if (part == "update") yield return UpdateTest(r => fail |= !r);
            if (part == "einspielen") yield return EinspielTest(args);
            if (part == "crash") yield return CrashTest(null, r => fail |= !r);
            if (part == "simcade") yield return SimcadeTest(Mathf.Max(0, onlyTrack), r => fail |= !r);
            foreach (var run in runs)
            {
                trackIdx = run[0]; mode = 0; opponents = run[1]; laps = run[2]; gridChoice = 1; aiPace = 1f;
                if (int.TryParse(Arg(args, "-gegner"), out int gn)) opponents = gn;
                if (int.TryParse(Arg(args, "-runden"), out int rn)) laps = rn;
                multi = System.Array.IndexOf(args, "-multi") >= 0;
                mapMin = mapMax = Vector2.zero;
                BuildSession();
                yield return new WaitForSeconds(1f);
                int grounded = 0; foreach (var w in me.car.wheels) if (w.grounded) grounded++;
                L($"  Startaufstellung: {racers.Count} Autos, Spieler P{me.pos}, Raeder am Boden {grounded}/4, aufrecht {me.car.transform.up.y:0.00}, Einfederung {me.car.wheels[0].compression:0.000}/{me.car.wheels[2].compression:0.000} m");
                if (grounded < 4) fail = true;
                while (state == State.Countdown) yield return null;
                float echt = Time.realtimeSinceStartup; Zeiten.Null();
                float start = Time.time, lastLog = Time.time, lastStuckLog = 0;
                float limit = laps * track.idealLap * 1.8f + 60f;
                float maxSpeed = 0;
                int Ausgefallen() { int k = 0; foreach (var r in racers) if (r.Aus) k++; return k; }
                while (Time.time - start < limit && finishCount + Ausgefallen() < racers.Count)
                {
                    maxSpeed = Mathf.Max(maxSpeed, me.car.speedKmh);
                    if (traceOn && me.lap >= 1 && me.idx >= traceA && me.idx <= traceB && me.idx / 3 != lastTrace)
                    {
                        lastTrace = me.idx / 3;
                        var c = me.car; int i = me.idx;
                        L($"      TRACE {i * 2} m: {c.speedKmh:0} km/h Soll {track.lineSpeed[i] * 3.6f * me.ai.pace:0}, Linie {track.lineOffset[i]:0.0} ist {track.Lateral(c.transform.position, i):0.0}, k {track.lineK[i]:0.000}, Lenk {c.steerIn:0.00} Gas {c.throttleIn:0.0} Br {c.brakeIn:0.0}, Schlupf v {c.frontSlip:0.0} h {Mathf.Max(c.wheels[2].sNorm, c.wheels[3].sNorm):0.0}, Gang {c.gear}");
                    }
                    if (Time.time - lastStuckLog >= 1f)
                    {
                        lastStuckLog = Time.time;
                        foreach (var r in racers)
                            if (r.lap >= 1 && !r.finished && r.car.speedKmh < 8f)
                                L($"      LANGSAM {r.name} bei {r.idx * 2} m, seitlich {track.Lateral(r.car.transform.position, r.idx):0.0}, {r.car.speedKmh:0} km/h, Soll {r.ai.dbgVt * 3.6f:0} Cap {(r.ai.dbgCap > 999 ? -1 : r.ai.dbgCap * 3.6f):0}, Gas {r.car.throttleIn:0.00} Br {r.car.brakeIn:0.00} Lenk {r.car.steerIn:0.00} Gang {r.car.gear} aktiv {r.ai.active} up {r.car.transform.up.y:0.00}");
                    }
                    if (Time.time - lastLog >= 15f)
                    {
                        lastLog = Time.time;
                        L($"    t={Time.time - start:0} s: Spieler P{me.pos} Runde {me.lap}, {me.car.speedKmh:0} km/h, Gang {me.car.gear}, Fuehrender {order[0].name} Runde {order[0].lap}, im Ziel {finishCount}");
                    }
                    yield return null;
                }
                float simZeit = Time.time - start, rechen = Time.realtimeSinceStartup - echt; int alleResets = 0; foreach (var r in racers) alleResets += r.ai.resets;
                L($"  Rennen {Tracks.All[trackIdx].name}, {laps} Runden: {finishCount}/{racers.Count} im Ziel, Spieler max {maxSpeed:0} km/h, Ausfaelle {Ausgefallen()}, Resets {alleResets}, Rechenzeit {rechen / simZeit * 1000:0} ms je Sekunde ({Zeiten.Text(simZeit)})");
                foreach (var r in order)
                {
                    L($"    {r.pos}. {r.name,-14} {r.car.spec.id,-11} {(r.finished ? Fmt(r.finishTime) : r.Aus ? "Ausfall" : "nicht im Ziel")}  beste Runde {Fmt(r.bestLap)}  Zuruecksetzen {r.ai.resets}x");
                    if (!r.finished && !r.Aus || r.ai.resets > (r.player ? racers.Count > 12 ? 4 : 2 : 0)) fail = true;
                }
                if (racers.Count <= 12 && (me.lastLap < 0 || me.lastLap > track.idealLap * 1.45f)) fail = true;
            }
            autopilot = false;
            if (part == "drive" || part == "" && !quick && onlyTrack < 0) { BuildSession(); simcade = false; ApplyCarSettings(); yield return DriveTests(); yield return AbuseTest(r => fail |= !r); }
            if (RaceCar.gerettet > 0) { fail = true; L($"  FEHLER {RaceCar.gerettet}x ungueltige Physikwerte"); }
            L(fail ? "ERGEBNIS: FEHLER" : "ERGEBNIS: OK");
            File.WriteAllText(Path.Combine(Application.dataPath, "..", outFile), log.ToString());
            Application.Quit(fail ? 1 : 0);
        }

        /// <summary>Fahrtests auf einer ebenen Flaeche: Bremsweg, Querbeschleunigung, Anbremsen in der Kurve.</summary>
        IEnumerator DriveTests()
        {
            var car = me.car;
            me.ai.active = false;
            testDrive = true;
            foreach (var r in racers) if (!r.player) r.car.gameObject.SetActive(false);
            state = State.None;
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.transform.position = new Vector3(0, -600, 0);
            pad.transform.localScale = new Vector3(4000, 1, 4000);
            pad.AddComponent<SurfaceTag>().type = SurfaceType.Tarmac;
            Surfaces.ClearCache();
            car.automatic = true; car.steerAssist = true; car.abs = 1; car.tc = 2;

            IEnumerator Launch(float v)
            {
                car.rb.position = new Vector3(0, -599.5f + 0.45f, -1800);
                car.rb.rotation = Quaternion.identity;
                car.transform.SetPositionAndRotation(car.rb.position, Quaternion.identity);
                car.ResetState();
                car.inputLocked = false;
                car.rb.linearVelocity = Vector3.forward * v / 3.6f;
                foreach (var w in car.wheels) w.omega = v / 3.6f / car.wheelRadius;
                car.gear = Mathf.Min(4, car.gears.Length);
                car.steerIn = 0; car.brakeIn = 0;
                for (float t = 0; t < 1.5f; t += Time.deltaTime) { car.throttleIn = car.speedKmh < v ? 0.8f : 0.1f; yield return null; }
            }

            // Beschleunigung 0-200
            yield return Launch(0);
            car.throttleIn = 1;
            float ta = Time.time, t100 = -1, t200 = -1;
            while (Time.time - ta < 20f && t200 < 0)
            {
                if (t100 < 0 && car.speedKmh >= 100) t100 = Time.time - ta;
                if (car.speedKmh >= 200) t200 = Time.time - ta;
                yield return null;
            }
            L($"  Beschleunigung: 0-100 {t100:0.0} s, 0-200 {t200:0.0} s (Anzeige in der Auswahl: 0-100 {car.spec.t100:0.0} s, Spitze {car.spec.VMax * 3.6f:0} km/h)");
            // Bremsweg
            foreach (float v in new[] { 100f, 250f })
            {
                yield return Launch(v);
                Vector3 p0 = car.transform.position; float tb = Time.time; float v0 = car.speedKmh;
                car.throttleIn = 0; car.brakeIn = 1;
                while (car.speedKmh > 2f && Time.time - tb < 12f) yield return null;
                L($"  Bremsen aus {v0:0} km/h: {(car.transform.position - p0).magnitude:0} m in {Time.time - tb:0.0} s");
                car.brakeIn = 0;
            }
            // stationaere Kurvenfahrt
            // Haftgrenze: Lenkung langsam zudrehen, Querbeschleunigung ueber 0,5 s gemittelt (ohne Ueberschwingen beim Einlenken)
            foreach (float v in new[] { 80f, 120f, 160f, 200f })
            {
                yield return Launch(v); float mittel = 0, grenz = 0;
                for (float t = 0; t < 6f; t += Time.deltaTime)
                {
                    car.steerIn = Mathf.Min(1f, t / 5f); car.throttleIn = car.speedKmh < v ? 1f : 0.2f;
                    mittel = Mathf.Lerp(mittel, Mathf.Abs(car.rb.angularVelocity.y) * car.rb.linearVelocity.magnitude / 9.81f, Time.deltaTime / 0.5f);
                    if (t > 1f && car.speedKmh > v * 0.95f) grenz = Mathf.Max(grenz, mittel);
                    yield return null;
                }
                L($"  Haftgrenze {v:0} km/h: {grenz:0.00} g dauerhaft");
            }
            foreach (float v in new[] { 80f, 160f, 230f })
                foreach (float steer in new[] { 0.1f, 0.3f })
                {
                    yield return Launch(v);
                    float maxLat = 0, rs = 0, fs = 0;
                    for (float t = 0; t < 2.5f; t += Time.deltaTime)
                    {
                        car.steerIn = steer; car.throttleIn = car.speedKmh < v ? 0.7f : 0.2f;
                        maxLat = Mathf.Max(maxLat, Mathf.Abs(car.rb.angularVelocity.y) * car.rb.linearVelocity.magnitude / 9.81f);
                        fs = car.frontSlip; rs = Mathf.Max(car.wheels[2].sNorm, car.wheels[3].sNorm);
                        yield return null;
                    }
                    Vector3 lv = car.transform.InverseTransformDirection(car.rb.linearVelocity);
                    float beta = Mathf.Atan2(lv.x, Mathf.Max(1f, lv.z)) * Mathf.Rad2Deg;
                    L($"  Kurve {v:0} km/h Einschlag {steer:0.0}: Quer max {maxLat:0.00} g, Schlupf vorn {fs:0.0} hinten {rs:0.0}, Schwimmwinkel {beta:0} Grad, danach {car.speedKmh:0} km/h");
                }
            // Anbremsen in der Kurve
            foreach (float brk in new[] { 0.6f, 1f })
            {
                yield return Launch(160);
                for (float t = 0; t < 0.8f; t += Time.deltaTime) { car.steerIn = 0.15f; car.throttleIn = 0.4f; yield return null; }
                float maxBeta = 0;
                for (float t = 0; t < 2f; t += Time.deltaTime)
                {
                    car.steerIn = 0.15f; car.throttleIn = 0; car.brakeIn = brk;
                    Vector3 lv = car.transform.InverseTransformDirection(car.rb.linearVelocity);
                    if (lv.z > 2f) maxBeta = Mathf.Max(maxBeta, Mathf.Abs(Mathf.Atan2(lv.x, lv.z) * Mathf.Rad2Deg));
                    yield return null;
                }
                car.brakeIn = 0;
                L($"  Anbremsen 160 km/h, Lenkung 0,15, Bremse {brk:0.0}: Schwimmwinkel max {maxBeta:0} Grad{(maxBeta > 30 ? "  -> DREHER" : "")}");
            }
            // Wie ein Spieler mit Lenkrad: schneller Lenkimpuls auf der Geraden, Anbremsen in der Kurve
            car.speedSteer = true;
            foreach (bool assist in new[] { true, false })
            {
                car.steerAssist = assist;
                foreach (float amp in new[] { 0.15f, 0.3f })
                {
                    yield return Launch(200);
                    float mbeta = 0;
                    for (float t = 0; t < 3f; t += Time.deltaTime)
                    {
                        car.steerIn = t < 0.35f ? amp : t < 0.7f ? -amp : 0f;
                        car.throttleIn = 0.8f;
                        Vector3 lv = car.transform.InverseTransformDirection(car.rb.linearVelocity);
                        if (lv.z > 2f) mbeta = Mathf.Max(mbeta, Mathf.Abs(Mathf.Atan2(lv.x, lv.z) * Mathf.Rad2Deg));
                        yield return null;
                    }
                    L($"  Spurwechsel 200 km/h Lenkung +-{amp:0.00} (Lenkhilfe {(assist ? "an" : "aus")}): Schwimmwinkel max {mbeta:0} Grad{(mbeta > 12 ? "  -> AUSBRECHEN" : "")}");
                }
                foreach (float steer in new[] { 0.15f, 0.3f })
                {
                    yield return Launch(200);
                    for (float t = 0; t < 0.6f; t += Time.deltaTime) { car.steerIn = steer; car.throttleIn = 0.5f; yield return null; }
                    float mbeta = 0;
                    for (float t = 0; t < 2.5f; t += Time.deltaTime)
                    {
                        car.steerIn = steer; car.throttleIn = 0; car.brakeIn = 1;
                        Vector3 lv = car.transform.InverseTransformDirection(car.rb.linearVelocity);
                        if (lv.z > 2f) mbeta = Mathf.Max(mbeta, Mathf.Abs(Mathf.Atan2(lv.x, lv.z) * Mathf.Rad2Deg));
                        yield return null;
                    }
                    car.brakeIn = 0;
                    L($"  Vollbremsung in Kurve 200 km/h Lenkung {steer:0.00} (Lenkhilfe {(assist ? "an" : "aus")}): Schwimmwinkel max {mbeta:0} Grad{(mbeta > 15 ? "  -> DREHER" : "")}");
                }
            }
            car.steerAssist = true;
            // Traktion: Vollgas aus der Kurve im 2. Gang
            yield return Launch(60);
            car.gear = 2;
            float mb = 0;
            for (float t = 0; t < 2f; t += Time.deltaTime)
            {
                car.steerIn = 0.35f; car.throttleIn = 1;
                Vector3 lv = car.transform.InverseTransformDirection(car.rb.linearVelocity);
                if (lv.z > 2f) mb = Mathf.Max(mb, Mathf.Abs(Mathf.Atan2(lv.x, lv.z) * Mathf.Rad2Deg));
                yield return null;
            }
            L($"  Vollgas in der Kurve (TC 2): Schwimmwinkel max {mb:0} Grad");
            Destroy(pad);
        }

        /// <summary>"-screenshots": Startaufstellung, Seitenansicht, Cockpit, Rennszene je Strecke.</summary>
        IEnumerator Screenshots()
        {
            string dir = Path.Combine(Application.dataPath, "..", "shots");
            Directory.CreateDirectory(dir);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pcbild") >= 0) { yield return PcBilder(dir); Application.Quit(0); yield break; }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-crash") >= 0)
            {
                var a = System.Environment.GetCommandLineArgs();
                if (Arg(a, "-car") != null) carId = CarSpecs.Get(Arg(a, "-car")).id;
                menuOpen = false; Time.captureDeltaTime = 1f / 50f;
                yield return CrashTest(dir, r => { });
                Application.Quit(0); yield break;
            }
            // Menueseiten und Lenktasten-Layout
            foreach (var pg in new[] { Page.Main, Page.Controls, Page.Options, Page.Help, Page.Credits })
            {
                page = pg; menuOpen = true;
                for (int f = 0; f < 5; f++) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"menu_{pg}.png")); yield return null;
            }
            // Update-Seite mit vorgetaeuschter alter Version
            updater.localBuild = 1; yield return updater.Check(false);
            foreach (var pg in new[] { Page.Main, Page.Update })
            {
                page = pg; for (int f = 0; f < 5; f++) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"update_{pg}.png")); yield return null;
            }
            updater.step = GameUpdater.Step.Laedt; updater.progress = 0.4f; for (int f = 0; f < 3; f++) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "update_laedt.png")); yield return null;
            updater.step = GameUpdater.Step.Erlaubnis; for (int f = 0; f < 3; f++) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "update_erlaubnis.png")); yield return null;
            updater.step = GameUpdater.Step.Ruhe;
            page = Page.Kamera; cam.mode = CarCamera.Mode.Cockpit; for (int f = 0; f < 5; f++) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "kamera_seite.png")); yield return null;
            menuOpen = false;
            foreach (var (n, m, y, p) in new[] { ("links", CarCamera.Mode.Cockpit, -60f, 0f), ("rechts", CarCamera.Mode.Cockpit, 60f, 5f), ("orbit", CarCamera.Mode.Verfolger, 90f, -10f), ("vorn", CarCamera.Mode.Weit, 165f, 5f) })
            {
                cam.mode = m; cam.Snap(); cam.yaw = y; cam.pitch = p;
                for (int f = 0; f < 40; f++) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"kamera_{n}.png")); yield return null;
            }
            cam.Snap();
            yield return CarShots(dir);
            mode = 0; BuildSession();
            var oldCtrl = input.ctrl;
            input.ctrl = RaceInput.Ctrl.Tasten; input.showShift = true;
            menuOpen = false;
            for (int f = 0; f < 5; f++) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "tasten.png")); yield return null;
            input.ctrl = oldCtrl; input.showShift = !me.car.automatic;
            yield return LineShots(dir);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-menuonly") >= 0) { Application.Quit(0); yield break; }
            for (int ti = 0; ti < Tracks.All.Length; ti++)
            {
                trackIdx = ti; mode = 0; opponents = 9; laps = 3; gridChoice = 1;
                mapMin = mapMax = Vector2.zero;
                BuildSession();
                string id = Tracks.All[ti].id;
                for (int f = 0; f < 30; f++) yield return null;
                // Seitenansicht
                cam.enabled = false;
                for (int f = 0; f < 10; f++)
                {
                    var ct = cam.transform;
                    ct.position = me.car.transform.position + me.car.transform.right * 6f + me.car.transform.forward * 1.0f + Vector3.up * 0.9f;
                    ct.LookAt(me.car.transform.position + Vector3.up * 0.5f);
                    yield return null;
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{id}_seite.png")); yield return null;
                // Startaufstellung von vorne oben
                for (int f = 0; f < 5; f++)
                {
                    var ct = cam.transform;
                    ct.position = track.center[track.Wrap(6)] + Vector3.up * 9f + track.right[0] * 8f;
                    ct.LookAt(track.center[track.Wrap(-30)]);
                    yield return null;
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{id}_grid.png")); yield return null;
                cam.enabled = true;
                L($"  Unschaerfe im Stand {me.car.rb.linearVelocity.magnitude:0.0} m/s, Tempo {(nachbild ? nachbild.tempo : -1):0.00}"); foreach (var mode2 in new[] { CarCamera.Mode.Verfolger, CarCamera.Mode.Cockpit })
                {
                    cam.mode = mode2;
                    for (int f = 0; f < 20; f++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{id}_{mode2}.png")); yield return null;
                }
                cam.mode = CarCamera.Mode.Verfolger;
                autopilot = true;
                while (state == State.Countdown) yield return null;
                autopilotApply();
                yield return new WaitForSeconds(9f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{id}_rennen1.png")); yield return null;
                yield return new WaitForSeconds(14f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{id}_rennen2.png")); yield return null;
                cam.mode = CarCamera.Mode.Cockpit;
                yield return new WaitForSeconds(6f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{id}_rennen3.png")); yield return null;
                cam.mode = CarCamera.Mode.Verfolger;
                // Kurve mit Curbs/Kies von oben
                int ci = 0; float km = 0;
                for (int i = 0; i < track.N; i++) if (Mathf.Abs(track.curvature[i]) > km && Mathf.Abs(track.Delta(0, i)) > 100) { km = Mathf.Abs(track.curvature[i]); ci = i; }
                cam.enabled = false;
                for (int f = 0; f < 5; f++)
                {
                    var ct = cam.transform;
                    float sg = track.curvature[ci] > 0 ? -1 : 1;
                    ct.position = track.center[ci] + track.right[ci] * sg * 35f + Vector3.up * 22f - track.Forward(ci) * 20f;
                    ct.LookAt(track.center[ci]);
                    yield return null;
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{id}_kurve.png")); yield return null;
                cam.enabled = true;
                autopilot = false;
            }
            yield return new WaitForSeconds(1f);
            Application.Quit(0);
        }
    }
}
