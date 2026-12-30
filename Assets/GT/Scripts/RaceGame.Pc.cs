using System.Collections;
using UnityEngine;

namespace GT
{
    /// <summary>PC: Seite "Steuerung" fuer Lenkrad, Gamepad und Tastatur, Menues mit dem Gamepad, Anzeige-Einstellungen, Beenden.</summary>
    public partial class RaceGame
    {
        Kraft kraft; bool Pc => !Application.isMobilePlatform; float mausRuhe, hinweisZeit; Vector3 mausAlt; bool klick;

        void PcInit()
        {
            if (!Pc) return; kraft = gameObject.AddComponent<Kraft>(); kraft.input = input;
            if (selfTest || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screenshots") >= 0) return;
            QualitySettings.vSyncCount = PlayerPrefs.GetInt("pc.vsync", 1); AudioListener.pause = false;
        }

        bool ErgebnisOffen => state == State.Finished && resultsTimer > 3f;
        /// <summary>Je Bild vor allem anderen: Kraft am richtigen Auto, Mauszeiger mit dem Gamepad, verlorene Geraete.</summary>
        void PcUpdate()
        {
            if (!Pc || !kraft) return;
            var auto = me != null ? me.car : null; kraft.Auto(auto); kraft.pause = menuOpen || replay != null || me == null || me.ai.active && !testDrive;
            if (auto && (replay != null || me.ai.active || input.quelle != RaceInput.Quelle.Lenkrad)) auto.lenkAnzeige = float.NaN;
            if (input.verloren != null) { string w = input.verloren; input.verloren = null; if (!menuOpen && replay == null && me != null && !me.finished) { if (!netRace) { menuOpen = true; Go(Page.Controls); } Msg(w + " getrennt", 5f); } }
            if (menuOpen && page == Page.Controls) input.Lerne(Time.unscaledDeltaTime); else input.lernt = -1;

            bool zeigen = menuOpen || replay != null || ErgebnisOffen; float dt = Time.unscaledDeltaTime;
            if (!menuOpen && state == State.Racing || state == State.Countdown) hinweisZeit += Time.deltaTime;
            if (input.PadNr >= 0 && zeigen && Application.isFocused && !selfTest) PadMaus(dt);
            else if (klick) { klick = false; input.treiber.Klick(false); }
            if (selfTest) return;
            if ((Input.mousePosition - mausAlt).sqrMagnitude > 4) { mausRuhe = 0; mausAlt = Input.mousePosition; } else mausRuhe += dt;
            Cursor.visible = zeigen || mausRuhe < 1.5f || Input.GetMouseButton(1);
            if (Input.GetKeyDown(KeyCode.F11)) Vollbild(!Screen.fullScreen);
        }

        void PadMaus(float dt)
        {
            var p = input.pad; var s = RaceInput.Stick(p.lx, p.ly, 0.15f); float tempo = Screen.height * 1.15f * dt;
            var v = new Vector2(Mathf.Sign(s.x) * s.x * s.x, -Mathf.Sign(s.y) * s.y * s.y);
            v += new Vector2((input.PadUnten(PadZustand.Rechts) ? 0.35f : 0) - (input.PadUnten(PadZustand.Links) ? 0.35f : 0), (input.PadUnten(PadZustand.Runter) ? 0.35f : 0) - (input.PadUnten(PadZustand.Hoch) ? 0.35f : 0));
            if (v != Vector2.zero) input.treiber.Zeiger(v.x * tempo, v.y * tempo);
            var r = RaceInput.Stick(p.rx, p.ry, 0.2f); if (menuOpen && r.y != 0) rad += r.y * dt * 1100f; int d = (int)rad; if (Mathf.Abs(d) >= 12) { rad -= d; input.treiber.Rad(d); }
            bool a = input.PadUnten(PadZustand.A); if (input.PadNeu(PadZustand.A)) { klick = true; input.treiber.Klick(true); } else if (klick && !a) { klick = false; input.treiber.Klick(false); }
            if (!menuOpen || page == Page.Cars) return;
            if (input.PadNeu(PadZustand.B)) { if (page == Page.Main || page == Page.Netz) { Verlassen(); menuOpen = false; } else Oeffnen(net != null ? Page.Netz : Page.Main); return; }
            int seite = (input.PadNeu(PadZustand.RB) ? 1 : 0) - (input.PadNeu(PadZustand.LB) ? 1 : 0); if (seite == 0) return;
            int n = Reiter.Length, i = System.Array.FindIndex(Reiter, x => x.seite == page); if (i < 0) i = 0;
            for (int k = 0; k < n; k++) { i = (i + seite + n) % n; var z = Reiter[i].seite; if (net != null && (z == Page.Main || z == Page.Cars || z == Page.Update)) continue; Oeffnen(z); break; }
        }
        float rad;

        void Vollbild(bool an)
        {
            var r = Screen.currentResolution; if (an) Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow); else Screen.SetResolution(r.width * 3 / 4, r.height * 3 / 4, FullScreenMode.Windowed);
        }

        void AnzeigeOptionen()
        {
            if (!Pc) return; Kopf("ANZEIGE");
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(Screen.fullScreen, "Vollbild", btn) && !Screen.fullScreen) Vollbild(true);
            if (GUILayout.Toggle(!Screen.fullScreen, "Fenster", btn) && Screen.fullScreen) Vollbild(false);
            GUILayout.EndHorizontal();
            bool vs = QualitySettings.vSyncCount > 0, neu = Toggle(vs, "VSync (kein Zerreißen des Bildes; aus = weniger Verzögerung beim Lenken)"); if (neu != vs) { QualitySettings.vSyncCount = neu ? 1 : 0; PlayerPrefs.SetInt("pc.vsync", neu ? 1 : 0); }
        }

        /// <summary>Lenkeinschlag des Spielers in den Bereich des Autos umrechnen.</summary>
        float LenkEingabe(RaceCar c, float s)
        {
            if (input.quelle != RaceInput.Quelle.Lenkrad) { c.lenkAnzeige = float.NaN; return simcade ? 0.65f * s + 0.35f * s * s * s : s; }
            // Lenkrad: feste Uebersetzung wie im echten Auto. Simcade teilt sonst durch den sinnvollen Einschlag, bei Tempo waere das Lenkrad traege.
            c.lenkAnzeige = s * input.map.gameDeg / 2; if (!simcade) return s;
            return Mathf.Clamp(s * c.maxSteerDeg / Mathf.Max(1f, c.UsefulSteerDeg(Mathf.Max(0, c.transform.InverseTransformDirection(c.rb.linearVelocity).z))), -1, 1);
        }

        // ---------- Seite Steuerung ----------
        int steuerTeil = -1;
        void PcSteuerung()
        {
            Title("Steuerung"); if (steuerTeil < 0) steuerTeil = input.LenkradDa ? 0 : input.PadNr >= 0 ? 1 : 2;
            GUILayout.BeginHorizontal(); var namen = new[] { "Lenkrad", "Gamepad", "Tastatur" };
            for (int i = 0; i < 3; i++) if (GUILayout.Toggle(steuerTeil == i, namen[i], btn) && steuerTeil != i) { steuerTeil = i; input.lernt = -1; }
            GUILayout.EndHorizontal();
            if (steuerTeil == 0) LenkradSeite(); else if (steuerTeil == 1) PadSeite(); else TastenSeite();
            GUILayout.Space(10);
        }

        void LenkradSeite()
        {
            int andere = 0; foreach (var d in input.devices) if (!d.info.xinput && !d.sony) andere++;
            GUILayout.Label(andere == 0 ? "Kein Lenkrad gefunden. Schalte es ein und verbinde es per USB, das Spiel erkennt es dann von selbst."
                : input.ffbDevice >= 0 ? $"Verbunden: {input.devices[input.ffbDevice].name}, mit Force Feedback" : "Verbunden, aber ohne Force Feedback. " + input.nativeError, label);
            if (GUILayout.Button("Neu suchen", btn)) input.Suchen();
            if (andere == 0 && !input.LenkradDa) return;

            Kopf("BELEGUNG");
            for (int z = 0; z < RaceInput.ZielNamen.Length; z++)
            {
                GUILayout.BeginHorizontal();
                bool dran = input.lernt == z; string was = dran ? z == 0 ? "Jetzt nach rechts drehen und zurück zur Mitte …" : z < 3 ? "Jetzt ganz durchtreten und loslassen …" : "Jetzt die Taste drücken …" : input.Beschreibe(z);
                GUILayout.Label(RaceInput.ZielNamen[z], Stil(label, TextAnchor.MiddleLeft), GUILayout.Width(270), GUILayout.Height(66)); GUILayout.Label(was, dran ? Stil(mid, TextAnchor.MiddleLeft, 28) : Stil(small, TextAnchor.MiddleLeft, 22), GUILayout.Height(66));
                var r = GUILayoutUtility.GetRect(150, 66, GUILayout.Width(150)); if (!dran) WertBalken(new Rect(r.x, r.center.y - 9, 140, 18), input.Wert(z), z == 0);
                if (GUILayout.Button(dran ? "Abbrechen" : "Zuweisen", btn, GUILayout.Width(210))) { if (dran) input.lernt = -1; else input.LerneAn(z); }
                GUILayout.EndHorizontal();
            }
            Kopf("LENKWINKEL");
            input.map.hardwareDeg = Mathf.Round(Slider("Am Lenkrad eingestellt (°)", input.map.hardwareDeg, 180, 1080, "0") / 10) * 10;
            input.map.gameDeg = Mathf.Min(input.map.hardwareDeg, Mathf.Round(Slider("Im Spiel für vollen Einschlag (°)", input.map.gameDeg, 180, 1080, "0") / 10) * 10);
            GUILayout.Label("Der erste Wert muss zu der Einstellung in der Lenkrad-Software passen (bei Moza: Pit House). Rennwagen haben etwa 360 bis 400°.", tippStil);

            Kopf("FORCE FEEDBACK");
            kraft.an = Toggle(kraft.an, "Force Feedback an");
            kraft.staerke = Slider("Stärke", kraft.staerke, 0, 2); kraft.rueckstell = Slider("Rückstellkraft", kraft.rueckstell, 0, 2);
            kraft.strasse = Slider("Straße und Curbs", kraft.strasse, 0, 2); kraft.daempfung = Slider("Dämpfung", kraft.daempfung, 0, 1);
            kraft.umkehren = Toggle(kraft.umkehren, "Kraftrichtung umkehren");
            if (kraft.uebersteuert > 0.15f) GUILayout.Label("Die Kraft war oft am Anschlag. Mit weniger Stärke spürst du mehr Details.", label);
            if (kraft.Bereit && GUILayout.Button("Testen: Das Lenkrad zieht erst nach rechts, dann nach links", btn)) kraft.Probe();
            GUILayout.Label("Halte das Lenkrad beim Testen fest. Zieht es zuerst nach links, schalte „Kraftrichtung umkehren“ ein.", tippStil);
        }

        void WertBalken(Rect r, float v, bool mitte)
        {
            Rund(r, new Color(1, 1, 1, 0.14f), 9); if (mitte) Rund(new Rect(r.center.x + v * (r.width / 2 - 9) - 9, r.y - 4, 18, r.height + 8), Accent, 9); else if (v > 0.03f) Rund(new Rect(r.x, r.y, Mathf.Max(18, r.width * v), r.height), Accent, 9);
        }

        void PadSeite()
        {
            GUILayout.Label(input.PadNr >= 0 ? "Verbunden: " + input.PadName : "Kein Gamepad gefunden. Verbinde es per USB oder Bluetooth, das Spiel erkennt es dann von selbst. Es gehen Xbox- und PlayStation-Gamepads.", label);
            bool ps = input.PadNr >= 4; Kopf("BELEGUNG");
            foreach (var (t, w) in new[] { (ps ? "R2 / L2" : "RT / LT", "Gas / Bremse, stufenlos"), ("Linker Stick", "Lenken"), ("Rechter Stick", "Umsehen"), (ps ? "R1 / L1" : "RB / LB", "Hoch- / Runterschalten"), (ps ? "Kreuz" : "A", "Drift"),
                (ps ? "Dreieck" : "Y", "Kamera wechseln"), (ps ? "Share" : "Ansicht (zwei Fenster)", "Zurücksetzen und reparieren"), (ps ? "Options" : "Menü (drei Striche)", "Pause und Menü") }) Zeile(t, w);
            GUILayout.Label("Im Menü bewegt der linke Stick den Zeiger, " + (ps ? "Kreuz klickt, Kreis geht zurück, L1 und R1" : "A klickt, B geht zurück, LB und RB") + " wechseln die Seite, der rechte Stick scrollt.", tippStil);
            Kopf("EINSTELLUNGEN");
            input.padTotzone = Slider("Totzone des Sticks", input.padTotzone, 0.02f, 0.35f); input.padFein = Slider("Feingefühl um die Mitte", input.padFein, 1f, 2.6f);
            input.padVibration = ps ? input.padVibration : Slider("Vibration", input.padVibration, 0, 1);
            if (ps) GUILayout.Label("Vibration gibt es am PC nur mit Xbox-Gamepads.", tippStil); else if (input.PadNr >= 0 && GUILayout.Button("Vibration testen", btn)) { input.quelle = RaceInput.Quelle.Pad; gefuehl.Probe(); }
        }

        void Zeile(string a, string b) { GUILayout.BeginHorizontal(); GUILayout.Label(a, label, GUILayout.Width(420)); GUILayout.Label(b, label); GUILayout.EndHorizontal(); }

        void TastenSeite()
        {
            Kopf("BELEGUNG");
            foreach (var (t, w) in new[] { ("W / S  oder  ↑ / ↓", "Gas / Bremse"), ("A / D  oder  ← / →", "Lenken"), ("E / Q", "Hoch- / Runterschalten"), ("Leertaste", "Drift"), ("C", "Kamera wechseln"), ("Rechte Maustaste", "Umsehen, Mausrad zoomt"),
                ("R", "Zurücksetzen und reparieren"), ("Enter", "Neustart"), ("Esc", "Pause und Menü"), ("F11", "Vollbild oder Fenster") }) Zeile(t, w);
            input.steerSpeed = Mathf.Round(Slider("Lenkgeschwindigkeit", input.steerSpeed, 1.5f, 6f, "0.0") * 10f) / 10f;
        }

        /// <summary>Kurzer Hinweis zum Start, passend zum benutzten Geraet.</summary>
        void PcHinweis(float W, float H)
        {
            if (!Pc || input.touchAn || hinweisZeit > 9f) return;
            string s = input.quelle switch
            {
                RaceInput.Quelle.Pad => input.PadNr >= 4 ? "R2 Gas · L2 Bremse · R1/L1 Schalten · Kreuz Drift · Dreieck Kamera · Options Menü" : "RT Gas · LT Bremse · RB/LB Schalten · A Drift · Y Kamera · Menü-Taste Pause",
                RaceInput.Quelle.Lenkrad => kraft.Bereit ? "Lenkrad mit Force Feedback · Esc Menü" : "Lenkrad ohne Force Feedback · Esc Menü",
                _ => "W/S Gas und Bremse · A/D Lenken · Leertaste Drift · C Kamera · R Zurücksetzen · Esc Menü"
            };
            var r = new Rect(W / 2 - 520, 264, 1040, 46); Feld(r, 14); GUI.Label(r, s, Stil(small, TextAnchor.MiddleCenter, 23));
        }

        // ---------- Test ----------
        /// <summary>Nachgebaute Geraete: Lenkrad (0), PlayStation-Gamepad (1), dazu ein Xbox-Gamepad ueber Pad().</summary>
        class ProbeTreiber : Treiber
        {
            public bool lenkrad = true, sony, xbox; public float[] a = { 0, 0, -1, 0, 0, -1, 0, 0 }, s = { 0, 0, 0, -1, -1, 0, 0, 0 }; public byte[] b = new byte[128], sb = new byte[128]; public int pov = -1, spov = -1, stopps, gesucht; public PadZustand p; public float kraft, tief;
            public override int Suchen(out string f) { f = ""; gesucht++; return (lenkrad ? 1 : 0) + (sony ? 1 : 0); }
            bool L(int i) => lenkrad && i == 0;
            public override Info Geraet(int i) => L(i) ? new Info { name = "MOZA R5 Base", typ = 1, id = 0x0004346E, ffb = true } : new Info { name = "Wireless Controller", typ = 2, id = 0x09CC054C };
            public override bool Lies(int i, float[] x, byte[] t, out int po) { po = L(i) ? pov : spov; if (i >= (lenkrad ? 1 : 0) + (sony ? 1 : 0)) return false; System.Array.Copy(L(i) ? a : s, x, 8); System.Array.Copy(L(i) ? b : sb, t, 128); return true; }
            public override int FfbGeraet => lenkrad ? 0 : -1; public override void Kraft(float f) => kraft = f; public override void Stopp() { kraft = 0; stopps++; }
            public override int Steckzahl() => (lenkrad ? 1 : 0) + (sony ? 2 : 0); public override bool Pad(int i, out PadZustand z) { z = p; return xbox && i == 0; } public override void PadMotor(int i, float t, float h) => tief = Mathf.Max(tief, t);
        }

        /// <summary>"-screenshots -pcbild": die PC-Seiten mit nachgebauten Geraeten.</summary>
        IEnumerator PcBilder(string dir)
        {
            IEnumerator Bild(string n) { for (int f = 0; f < 6; f++) yield return null; ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "pc_" + n + ".png")); yield return null; yield return null; }
            var t = new ProbeTreiber { xbox = true }; input.treiber = t; input.map = new RaceInput.Mapping(); input.Suchen(); menuOpen = true; page = Page.Controls; t.a[0] = 0.3f; steuerTeil = 0; yield return Bild("lenkrad");
            input.LerneAn(2); yield return Bild("zuweisen"); input.lernt = -1; scroll.y = 700; yield return Bild("kraft"); scroll.y = 0; steuerTeil = 1; yield return Bild("gamepad"); t.xbox = false; t.sony = true; input.Suchen(); yield return Bild("playstation"); steuerTeil = 2; yield return Bild("tastatur");
            page = Page.Options; scroll.y = 400; yield return Bild("optionen"); scroll.y = 0; page = Page.Main; yield return Bild("haupt"); page = Page.Help; yield return Bild("hilfe");
            menuOpen = false; hinweisZeit = 0; yield return new WaitForSeconds(1); yield return Bild("rennen_lenkrad"); cam.mode = CarCamera.Mode.Cockpit; t.a[0] = 0.5f; hinweisZeit = 0; yield return new WaitForSeconds(1); yield return Bild("cockpit"); t.s[0] = 1; hinweisZeit = 0; yield return Bild("rennen_pad");
        }

        IEnumerator EingabeTest(System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool gut, string info = "") { L($"  Eingabe {n}: {(gut ? "OK" : "FEHLER")} {info}"); ok &= gut; }
            bool N(float x, float y, float t = 0.02f) => Mathf.Abs(x - y) <= t; IEnumerator W(int n = 3) { for (int i = 0; i < n; i++) yield return null; }
            var t = new ProbeTreiber(); input.treiber = t; input.map = new RaceInput.Mapping(); autopilot = false; mode = 0; opponents = 3; laps = 3; sitzung = 0; BuildSession(); var i = input; menuOpen = false;
            // Lenkrad
            t.a[2] = 0; t.a[5] = 0; i.Suchen(); yield return W(); T("Pedale vor der ersten Meldung", i.Throttle == 0 && i.Brake == 0, $"Gas {i.Throttle:0.00}");
            T("MOZA erkannt", i.LenkradDa && i.ffbDevice == 0 && i.map.throttle.axis == 2 && i.map.brake.axis == 5);
            i.LadeMap("{\"steer\":{\"dev\":\"MOZA R5 Base\",\"axis\":0,\"rest\":0.0,\"full\":1.0},\"throttle\":{\"dev\":\"MOZA R5 Base\",\"axis\":2,\"rest\":-1.0,\"full\":1.0},\"brake\":{\"dev\":\"MOZA R5 Base\",\"axis\":5,\"rest\":-1.0,\"full\":1.0},\"clutch\":{\"dev\":\"\",\"axis\":-1,\"rest\":0.0,\"full\":1.0},\"shiftUp\":{\"dev\":\"MOZA R5 Base\",\"button\":13},\"shiftDown\":{\"dev\":\"MOZA R5 Base\",\"button\":12},\"reset\":{\"dev\":\"MOZA R5 Base\",\"button\":23},\"camera\":{\"dev\":\"MOZA R5 Base\",\"button\":21},\"hardwareDeg\":360.0,\"gameDeg\":360.0}");
            T("Belegung aus GT3 lesbar", i.map.shiftUp.button == 13 && i.map.gameDeg == 360 && i.map.drift.button < 0);
            t.a[2] = -1; t.a[5] = -1; yield return W(); t.a[0] = 0.5f; t.a[2] = 0; yield return W(); T("Lenkrad und Gas", i.quelle == RaceInput.Quelle.Lenkrad && N(i.Steer, 0.5f) && N(i.Throttle, 0.5f, 0.03f), $"Lenken {i.Steer:0.00}, Gas {i.Throttle:0.00}");
            t.a[2] = 1; t.a[5] = 1; yield return W(); T("Pedale voll", N(i.Throttle, 1) && N(i.Brake, 1)); t.a[2] = t.a[5] = -1; i.map.hardwareDeg = 720; t.a[0] = 0.6f; yield return W(); T("Anschlag im Spiel", N(i.Steer, 1) && N(i.SteerOver, 0.2f), $"darueber {i.SteerOver:0.00}"); i.map.hardwareDeg = 360; t.a[0] = 0;
            int hoch = 0, mal = 0; t.b[13] = 1; for (int k = 0; k < 6; k++) { yield return null; if (i.ShiftUp) hoch++; } t.b[13] = 0; i.map.menu = new RaceInput.ButtonMap { dev = "MOZA R5 Base", button = 129 }; menuOpen = true; page = Page.Controls; T("Schaltwippe zaehlt einmal", hoch == 1);
            // Zuweisen: durchtreten und loslassen
            i.LerneAn(1); for (float x = -1; x <= 1; x += 0.1f) { t.a[6] = x; yield return null; } T("Zuweisen wartet auf Loslassen", i.lernt == 1); for (float x = 1; x >= -1; x -= 0.1f) { t.a[6] = x; yield return null; } t.a[6] = -1; float bis = Time.realtimeSinceStartup + 5; while (i.lernt >= 0 && Time.realtimeSinceStartup < bis) yield return null;
            T("Pedal zugewiesen", i.lernt < 0 && i.map.throttle.axis == 6 && N(i.map.throttle.rest, -1) && N(i.map.throttle.full, 1, 0.06f), $"Achse {i.map.throttle.axis}, {i.map.throttle.rest:0.00} bis {i.map.throttle.full:0.00}");
            i.LerneAn(0); for (float x = 0; x <= 0.6f; x += 0.05f) { t.a[0] = -x; yield return null; } for (float x = 0.6f; x >= 0; x -= 0.05f) { t.a[0] = -x; yield return null; } t.a[0] = 0; bis = Time.realtimeSinceStartup + 5; while (i.lernt >= 0 && Time.realtimeSinceStartup < bis) yield return null; t.a[0] = -0.5f; yield return W(); T("Lenkrichtung zugewiesen", i.lernt < 0 && N(i.Steer, 0.5f), $"{i.Steer:0.00}"); i.map.steer.full = 1; t.a[0] = 0;
            i.LerneAn(5); yield return W(); t.b[40] = 1; yield return W(); t.b[40] = 0; T("Taste ueber 32 zugewiesen", i.lernt < 0 && i.map.drift.button == 40); i.LerneAn(3); yield return W(); t.b[40] = 1; yield return W(); t.b[40] = 0; T("Taste nur einmal vergeben", i.map.shiftUp.button == 40 && i.map.drift.button < 0);
            menuOpen = false; yield return W(); t.pov = 9000; for (int k = 0; k < 5; k++) { yield return null; if (i.MenuTap) mal++; } t.pov = -1; T("Steuerkreuz oeffnet Menue einmal", mal == 1 && menuOpen, $"{mal}x"); menuOpen = false;
            // Xbox
            t.xbox = true; i.Suchen(); t.p = new PadZustand { lx = 0.1f }; yield return W(); T("Totzone", i.quelle == RaceInput.Quelle.Lenkrad); t.p.lx = 1; t.p.rt = 0.5f; yield return new WaitForSecondsRealtime(0.6f); T("Gamepad uebernimmt", i.quelle == RaceInput.Quelle.Pad && N(i.Steer, 1) && N(i.Throttle, 0.5f), $"Lenken {i.Steer:0.00}, Gas {i.Throttle:0.00}");
            T("keine Kraft am unbenutzten Lenkrad", t.kraft == 0 && t.stopps > 0); t.p = default; t.p.tasten = PadZustand.A; yield return W(); T("Drift-Taste", i.Drift); t.p = default; gefuehl.Probe(); T("Gamepad vibriert", t.tief > 0.2f, $"{t.tief:0.00}");
            t.a[0] = 0.3f; yield return W(); T("zurueck zum Lenkrad", i.quelle == RaceInput.Quelle.Lenkrad && N(i.Steer, 0.3f)); t.xbox = false; yield return W(); T("Gamepad abgezogen stoert nicht", i.PadNr < 0 && !menuOpen);
            // PlayStation
            t.sony = true; i.Suchen(); yield return W(); T("PlayStation in Ruhe", i.PadNr == 5 && i.Throttle < 0.01f && i.Brake < 0.01f && i.quelle == RaceInput.Quelle.Lenkrad, i.PadName);
            t.s[4] = 1; t.sb[7] = 1; t.s[0] = -1; t.spov = 0; yield return new WaitForSecondsRealtime(0.8f); T("PlayStation faehrt", i.quelle == RaceInput.Quelle.Pad && N(i.Throttle, 1) && N(i.Steer, -1) && i.PadUnten(PadZustand.Hoch), $"Lenken {i.Steer:0.00}"); t.sony = false; i.Suchen(); yield return W();
            // Force Feedback je Auto: Richtung und Staerke in einer Kurve am Griplimit
            t.a[0] = 0; yield return W(); t.a[0] = 0.2f; yield return W(); T("wieder Lenkrad", i.quelle == RaceInput.Quelle.Lenkrad); float klein = 9, gross = 0; string kleinA = "", grossA = ""; bool richtung = true; testDrive = true;
            var platz = GameObject.CreatePrimitive(PrimitiveType.Cube); platz.transform.position = new Vector3(0, -600, 0); platz.transform.localScale = new Vector3(6000, 1, 6000); platz.AddComponent<SurfaceTag>().type = SurfaceType.Tarmac;
            foreach (var r in racers) if (!r.player) r.car.gameObject.SetActive(false); state = State.None; me.ai.active = false; foreach (var sp in CarSpecs.All)
            {
                var c = CarSpawner.Build(sp.id, 0, "Probe", false); if (me.car) Destroy(me.car.gameObject); me.car = c; ApplyCarSettings(); c.inputLocked = false; Setz(c, new Vector3(0, -599.2f, 0), Quaternion.identity, Vector3.zero); yield return new WaitForSeconds(0.4f); c.Anrollen(Vector3.forward * 33); float hoechst = 0, vorz = 0, a0 = Time.time;
                while (Time.time - a0 < 1.8f) { float z = Time.time - a0; c.throttleIn = 0.35f; c.brakeIn = 0; c.steerIn = Mathf.Clamp01(z / 1.2f) * 0.8f; yield return null; if (z > 0.5f && Mathf.Abs(t.kraft) > hoechst) hoechst = Mathf.Abs(t.kraft); if (z > 0.4f && z < 1f) vorz += t.kraft; }
                if (vorz >= 0) { richtung = false; L($"    {sp.id}: Kraft zieht in die Kurve ({vorz:0.0})"); } if (hoechst < klein) { klein = hoechst; kleinA = sp.id; } if (hoechst > gross) { gross = hoechst; grossA = sp.id; }
            }
            T("Kraft zieht zur Mitte", richtung, CarSpecs.All.Length + " Autos"); T("Kraft je Auto", klein > 0.2f && gross < 0.98f, $"{klein:0.00} ({kleinA}) bis {gross:0.00} ({grossA})"); Destroy(platz); testDrive = false;
            // echtes Fahren mit dem Lenkrad: Strecke halten
            opponents = 0; mode = 1; BuildSession(); me.ai.active = false; state = State.Racing; me.car.inputLocked = false; int neben = 0, bilder = 0; float los = Time.time, weg = 0; var pa = me.car.transform.position; t.a[2] = -1; i.map.throttle.axis = 2; yield return W();
            while (Time.time - los < 25f)
            {
                var c = me.car; int k = track.Nearest(c.transform.position, me.idx); float v = c.rb.linearVelocity.magnitude; var z = track.center[track.Wrap(k + Mathf.RoundToInt((8 + v * 0.5f) / track.spacing))]; var lo = c.transform.InverseTransformPoint(z); float ld = Mathf.Max(4, lo.magnitude);
                float grad = Mathf.Atan(2 * c.wheelbase * lo.x / (ld * ld)) * Mathf.Rad2Deg; t.a[0] = Mathf.Clamp(grad / c.maxSteerDeg, -1, 1); float soll = Mathf.Min(38, track.lineSpeed[k] * 0.7f); t.a[2] = v < soll ? 0.6f : -1; t.a[5] = v > soll + 3 ? 0.2f : -1;
                yield return null; bilder++; if (Mathf.Abs(track.Lateral(c.transform.position, k)) > track.halfWidth + 1) neben++; weg += (c.transform.position - pa).magnitude; pa = c.transform.position;
            }
            T("Fahrt mit Lenkrad", weg > 400 && neben == 0, $"{weg:0} m, neben der Strecke {neben} von {bilder} Bildern"); T("Lenkradbild folgt", N(me.car.LenkGrad, i.Steer * 180, 1f));
            t.lenkrad = false; bis = Time.realtimeSinceStartup + 8; while (!menuOpen && Time.realtimeSinceStartup < bis) yield return null; T("Lenkrad abgezogen haelt an", menuOpen && page == Page.Controls && i.verloren == null); menuOpen = false;
            t.lenkrad = true; int g0 = t.gesucht; bis = Time.realtimeSinceStartup + 8; while (t.gesucht == g0 && Time.realtimeSinceStartup < bis) yield return null; yield return W(); T("Wieder eingesteckt", i.LenkradDa && i.quelle == RaceInput.Quelle.Lenkrad);
            i.treiber = new Treiber(); i.Suchen(); done(ok);
        }
    }
}
