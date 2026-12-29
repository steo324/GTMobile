using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Mehrspieler im WLAN: Lobby, gemeinsamer Start, Austausch der Autos, Test ("-selftest -part netz -role host|gast").</summary>
    public partial class RaceGame
    {
        NetSession net;
        bool netRace;                       // die aktuelle Aufstellung ist ein Netzrennen
        byte builtSeq;
        ushort tickNo;
        float loadStart;
        string playerName, netIp = "", netMsg = "";
        (int track, int mode, int laps, int opp, bool nacht) single;      // Einstellungen fuers Einzelspiel
        readonly List<NetSession.CarState> mine = new List<NetSession.CarState>();
        GUIStyle field;

        string PlayerName
        {
            get
            {
                if (playerName == null) { playerName = PlayerPrefs.GetString("net.name", ""); if (playerName == "") playerName = "Fahrer " + Random.Range(10, 100); }
                return playerName;
            }
        }

        void OpenNet()
        {
            single = (trackIdx, mode, laps, opponents, nacht);
            net = new NetSession { track = trackIdx, laps = laps, ai = 2, nacht = nacht, abend = abend };
            net.OnGone = NetGone;
            netMsg = ""; netIp = PlayerPrefs.GetString("net.ip", "");
            if (!net.StartSearch()) netMsg = net.error;
            Go(Page.Netz);
        }

        void CloseNet(string msg = "")
        {
            bool was = netRace || racers.Exists(r => r.remote);
            net?.Dispose(); net = null; netRace = false; builtSeq = 0;
            (trackIdx, mode, laps, opponents, nacht) = single;
            if (was) { mapMin = mapMax = Vector2.zero; BuildSession(); }
            menuOpen = true; Go(Page.Main);
            if (msg != "") { OpenNet(); netMsg = msg; }
        }

        void OnDestroy() { net?.Dispose(); net = null; }

        /// <summary>Jemand ist gegangen: Auto von der Strecke nehmen.</summary>
        void NetGone(byte id)
        {
            var r = racers.Find(x => netRace && x.netId == id && !x.player);
            if (r == null) return;
            if (r.finished) finishCount--;
            racers.Remove(r); order.Remove(r); AiDriver.AllCars.Remove(r.car);
            Destroy(r.car.gameObject);
            Msg(r.name + " hat das Rennen verlassen", 3f);
            UpdateOrder();
        }

        float NetLights() => net.counting ? netClock : 0;
        float netClock, netClockHost;

        void UpdateNet()
        {
            if (net == null) return;
            if (!netRace && !menuOpen && !selfTest) { menuOpen = true; Go(Page.Netz); }     // in der Lobby wird nicht gefahren
            net.me.name = NetSession.Clean(PlayerName); net.me.livery = (byte)(livery % Sponsoren.Gesamt); net.me.lack = lackAn;
            if (!netRace || net.phase == NetSession.Phase.Lobby) net.me.car = carId;
            if (replay == null) mine.Clear();
            if (replay == null && netRace && builtSeq == net.seq) foreach (var r in racers) if (!r.remote) mine.Add(Snapshot(r));
            net.Tick(mine.Count > 0 ? mine : null);
            if (net.error != "" && !net.connected) { string e = net.error; net.error = ""; if (netRace) { CloseNet(e); return; } netMsg = e; }
            if (!net.connected) return;

            // gemeinsame Uhr: laeuft hier weiter und wird vom Gastgeber nachgestellt
            netClock += Time.unscaledDeltaTime;
            if (net.host) netClock = net.timer;
            else if (net.timer != netClockHost) { netClockHost = net.timer; if (Mathf.Abs(netClock - net.timer) > 0.04f) netClock = net.timer; }

            if (net.phase != NetSession.Phase.Lobby && builtSeq != net.seq && net.entries.Exists(e => e.id == net.myId))
            {
                netRace = true; builtSeq = net.seq; netClock = 0;
                trackIdx = net.track; mode = 0; laps = net.laps; nacht = net.nacht; abend = net.abend;
                mapMin = mapMax = Vector2.zero;
                BuildSession();
                goTime = net.goTime; net.me.loaded = net.seq; loadStart = Time.realtimeSinceStartup;
                menuOpen = false;
                Msg("Warte auf die anderen …", 3f);
            }
            if (netRace && net.phase != NetSession.Phase.Lobby) goTime = net.goTime;
            if (net.host && net.phase == NetSession.Phase.Loading && builtSeq == net.seq && (net.AllLoaded || Time.realtimeSinceStartup - loadStart > 40f)) { net.HostGo(); netClock = 0; }
            if (netRace && net.phase == NetSession.Phase.Lobby && !net.host)
            {
                // Gastgeber ist zurueck in der Lobby
                netRace = false; menuOpen = true; Go(Page.Netz);
            }
            if (net.phase == NetSession.Phase.Lobby) netRace = false;
            if (!netRace) return;
            foreach (var r in racers)
                if (r.remote && net.cars.TryGetValue(r.netId, out var s) && r.car.remote.st != s)
                {
                    r.car.remote.st = s;
                    if (r.car.damage && replay == null) r.car.damage.Sync(s);
                }
        }

        NetSession.CarState Snapshot(Racer r)
        {
            var c = r.car; var d = c.damage;
            var s = new NetSession.CarState
            {
                id = r.netId, tick = tickNo++, pos = c.rb.position, rot = c.rb.rotation, vel = c.rb.linearVelocity, ang = c.rb.angularVelocity, steer = c.steerAngle, throttle = c.throttleIn, brake = c.brakeIn,
                rpm = c.rpm, gear = (sbyte)c.gear, idx = (ushort)r.idx, lap = (short)r.lap, finished = r.finished, finishTime = r.finishTime, best = r.bestLap, last = r.lastLap, recv = Time.time
            };
            if (d) { s.lost = d.LostMask; s.repairs = d.repairs; s.hitCount = d.hitCount; for (int i = 0; i < 3; i++) s.hits[i] = d.lastHits[i]; }
            return s;
        }

        void TrackRemote(Racer r, int n)
        {
            var s = r.car.remote.st;
            if (s == null) return;
            r.idx = Mathf.Min(s.idx, n - 1); r.lap = s.lap; r.lastLap = s.last; r.bestLap = s.best;
            if (s.finished && !r.finished) { r.finished = true; r.finishTime = s.finishTime; r.zielRunden = laps; finishCount++; if (r.human) Msg(r.name + " ist im Ziel", 2.5f); }
            if (!s.finished && s.finishTime < 0) r.finishTime = -1;      // KI-Auto ausgefallen
            int bucket = Mathf.FloorToInt(r.Progress(n) / 50f);
            if (!r.cp.ContainsKey(bucket)) r.cp[bucket] = Time.time;
        }

        /// <summary>Namen ueber den Autos der Mitspieler.</summary>
        void NameTags(float scale)
        {
            if (!netRace || Event.current.type != EventType.Repaint) return;
            var c = Camera.main; if (!c) return;
            var st = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            foreach (var r in racers)
            {
                if (!r.remote || !r.human) continue;
                Vector3 p = c.WorldToScreenPoint(r.car.transform.position + Vector3.up * 1.7f);
                if (p.z < 2 || p.z > 150) continue;
                float x = p.x / scale, y = (Screen.height - p.y) / scale;
                Fill(new Rect(x - 70, y - 28, 140, 4), r.color);
                Shadow(new Rect(x - 120, y - 24, 240, 26), r.name, st);
            }
        }

        void NetPage()
        {
            Title("MEHRSPIELER IM WLAN");
            if (net == null) { if (GUILayout.Button("Zurück", btn)) Go(Page.Main); return; }
            field ??= new GUIStyle(GUI.skin.textField) { fontSize = 30, fixedHeight = 70, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(18, 18, 0, 0), margin = new RectOffset(6, 6, 6, 6) };
            if (netMsg != "") { GUILayout.Label(netMsg, label); GUILayout.Space(6); }
            if (netRace) RaceMenu();
            else if (net.connected) Lobby();
            else FindPage();
        }

        void RaceMenu()
        {
            if (GUILayout.Button("▶  Weiterfahren", btn)) menuOpen = false;
            GUILayout.Label("Das Rennen läuft weiter, dein Auto bremst solange.", small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Steuerung", btn)) Go(Page.Controls);
            if (GUILayout.Button("Optionen", btn)) Go(Page.Options);
            GUILayout.EndHorizontal();
            if (net.host && GUILayout.Button("Rennen abbrechen (alle zurück in die Lobby)", btn)) net.HostLobby();
            if (GUILayout.Button(net.host ? "Mehrspieler beenden" : "Rennen verlassen", btn)) CloseNet();
        }

        void FindPage()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Dein Name", label, GUILayout.Width(220), GUILayout.Height(76));
            string n = GUILayout.TextField(PlayerName, 14, field);
            if (n != playerName) { playerName = n; PlayerPrefs.SetString("net.name", n); }
            GUILayout.EndHorizontal();
            GUILayout.Label("Alle müssen im selben WLAN sein. Ohne WLAN: Einer macht am Handy den Hotspot an, die anderen verbinden sich damit.", small);
            if (net.Joining)
            {
                GUILayout.Label(net.info, label);
                if (GUILayout.Button("Abbrechen", btn)) { netMsg = ""; net.StartSearch(); }
                return;
            }
            if (GUILayout.Button("Rennen eröffnen", btn)) { netMsg = net.StartHost() ? "" : net.error; net.error = ""; }
            GUILayout.Space(8);
            GUILayout.Label(net.offers.Count == 0 ? "Suche Rennen im WLAN …" : "Gefundene Rennen", label);
            foreach (var o in net.offers.ToArray())
                if (GUILayout.Button(o.wrongVersion ? "Rennen mit anderer Spielversion (bitte beide updaten)"
                    : $"{o.name}   ·   {o.players} Spieler   ·   {Tracks.All[Mathf.Min(o.track, Tracks.All.Length - 1)].name}{(o.racing ? "   ·   läuft gerade" : "")}", btn) && !o.wrongVersion) { netMsg = ""; net.Join(o.ep); }
            GUILayout.Space(8);
            GUILayout.Label("Wird nichts gefunden? Gib die Adresse ein, die beim Gastgeber in der Lobby steht:", small);
            GUILayout.BeginHorizontal();
            netIp = GUILayout.TextField(netIp, 15, field);
            if (GUILayout.Button("Verbinden", btn, GUILayout.Width(300))) { PlayerPrefs.SetString("net.ip", netIp); netMsg = net.Join(netIp) ? "" : net.error; net.error = ""; }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Zurück", btn)) CloseNet();
        }

        void Lobby()
        {
            foreach (var e in net.entries)
                if (!e.ai) GUILayout.Label($"{(e.id == net.myId ? "▶" : "•")}  {e.name}{(e.id == 0 ? "  (Gastgeber)" : "")}   –   {CarSpecs.Get(e.id == net.myId ? carId : e.car).name}", label);
            CarBanner();
            if (net.host)
            {
                Kopf("STRECKE");
                int neu = StreckenWahl(net.track); if (neu != net.track) { net.track = neu; net.laps = Tracks.All[neu].runden; }
                net.nacht = TagNacht(net.nacht); net.abend = abend;
                net.laps = Stepper("Runden", net.laps, 1, 15);
                net.ai = Stepper("KI-Gegner", net.ai, 0, 6);
                if (GUILayout.Button(net.entries.Count < 2 ? "Noch niemand da – trotzdem starten" : $"▶  Rennen mit {net.entries.Count} Spielern starten", btn)) { SaveCar(); net.HostStart(CarSpecs.Get(carId).cls, AiNames); }
                string ips = string.Join("  oder  ", net.Local);
                GUILayout.Label(ips == "" ? "Kein WLAN gefunden." : "Deine Adresse, falls die anderen dich nicht finden: " + ips, small);
            }
            else GUILayout.Label($"{Tracks.All[net.track].name}{(net.nacht ? " bei Nacht" : net.abend ? " am Abend" : "")}, {net.laps} Runden, {net.ai} KI-Gegner. Der Gastgeber startet das Rennen.", label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Steuerung", btn)) Go(Page.Controls);
            if (GUILayout.Button("Optionen", btn)) Go(Page.Options);
            if (GUILayout.Button("Verlassen", btn)) CloseNet();
            GUILayout.EndHorizontal();
        }

        // ---------------- Test: mehrere Spiele auf einem PC ----------------
        IEnumerator NetShot(string[] args, string name, float wait)
        {
            if (System.Array.IndexOf(args, "-shots") < 0) yield break;
            yield return new WaitForSecondsRealtime(wait);
            selfTest = false; yield return null; yield return null;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "..", $"netz_{name}.png")); yield return null; yield return null;
            selfTest = true;
        }

        /// <summary>Aus dem Namen gemischter Lack: so weiss jeder Testteilnehmer, wie die anderen aussehen muessen.</summary>
        static Lackwahl TestLack(string name)
        {
            int h = 7; foreach (char c in name) h = h * 31 + c; var l = new Lackwahl { eigen = true, farbe = new Color32((byte)h, (byte)(h >> 8), (byte)(h >> 16), 255) };
            l.Waehle(1 + (h & 0x7fffffff) % (Lackwahl.Arten.Length - 1), Color.red); return l;
        }

        IEnumerator NetTest(string[] args, System.Action<bool> done)
        {
            bool ok = true;
            void T(string n, bool good, string info = "") { L($"  Netz {n}: {(good ? "OK" : "FEHLER")} {info} [{System.DateTime.Now:HH:mm:ss}]"); ok &= good; }
            bool host = Arg(args, "-role") == "host"; int people = int.Parse(Arg(args, "-n") ?? "3"), port = int.Parse(Arg(args, "-port") ?? "47790");
            Time.captureDeltaTime = 0; Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0;
            CarDamage.Level = 2;
            // kaputte Pakete duerfen nichts ausloesen
            if (host)
            {
                T("Namen", NetSession.Clean("<size=99>Ab\nc</size> langer Name") == "size99Abcsize " .Trim() && NetSession.Clean("\u0000<>") == "Fahrer", NetSession.Clean("<size=99>Ab\nc</size>"));
            }
            single = (trackIdx, mode, laps, opponents, nacht);
            playerName = Arg(args, "-name") ?? "Test"; lackAn = TestLack(NetSession.Clean(playerName));
            net = new NetSession { ai = 2, laps = 1, track = 0, loss = 0.08f, nacht = host }; net.OnGone = NetGone;      // Gaeste muessen die Nacht vom Gastgeber uebernehmen
            if (host) T("eroeffnen", net.StartHost(true, port), net.error);
            else { net.StartSearch(true); net.Join(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port)); }
            IEnumerator Until(System.Func<bool> c, float s) { float t = Time.realtimeSinceStartup; while (!c() && Time.realtimeSinceStartup - t < s && net != null) yield return null; }

            if (host)
            {
                // Unsinn an den eigenen Anschluss schicken
                using (var u = new System.Net.Sockets.UdpClient())
                {
                    var rn = new System.Random(3);
                    for (int i = 0; i < 300; i++)
                    {
                        var b = new byte[rn.Next(1, 400)]; rn.NextBytes(b);
                        if (i % 2 == 0 && b.Length > 6) { System.BitConverter.GetBytes(0x4D544721u).CopyTo(b, 0); b[4] = NetSession.Proto; b[5] = (byte)(i % 9); }
                        u.Send(b, b.Length, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port));
                        if (i % 40 == 0) yield return null;
                    }
                }
                yield return Until(() => net.entries.FindAll(e => e.id != 0 && e.name.StartsWith("Gast")).Count >= people - 1, 40);
                net.entries.RemoveAll(e => e.id != 0 && !e.name.StartsWith("Gast"));       // aus zufaelligen Paketen entstandene Gaeste
                T("Lobby", net.entries.Count == people, $"{net.entries.Count} Spieler");
                page = Page.Netz; menuOpen = true; yield return NetShot(args, "lobby", 0.5f); menuOpen = false;
                yield return new WaitForSecondsRealtime(1f);
                net.HostStart(CarSpecs.Get(carId).cls, AiNames);
            }
            yield return Until(() => netRace && state == State.Racing, 90);
            T("gemeinsamer Start", netRace && state == State.Racing, $"{racers.Count} Autos, Uhr {netClock - goTime:0.00} s nach Gruen");
            if (!netRace) { done(false); yield break; }
            T("Aufstellung", racers.Count == people + 2);
            { int gleich = 0, mensch = 0; foreach (var r in racers) if (r.human) { mensch++; var e = net.entries.Find(z => z.id == r.netId); if (e != null && e.lack.Gleich(TestLack(r.player ? net.me.name : r.name))) gleich++; } T("eigener Lack kommt an", gleich == mensch && mensch == people, $"{gleich}/{mensch}"); } T("Nacht vom Gastgeber", nacht && Umwelt.Nacht);
            yield return Until(() => finishCount + racers.FindAll(r => r.Aus).Count >= racers.Count, track.idealLap * 1.7f + 40);
            T("alle im Ziel", finishCount + racers.FindAll(r => r.Aus).Count >= racers.Count, $"{finishCount}/{racers.Count}");
            UpdateOrder();
            foreach (var r in order) L($"  NETZERGEBNIS {(r.player ? net.me.name : r.name)} {r.car.spec.id} {r.finishTime:0.0}");
            float worst = 0, mean = 0; int cnt = 0;
            foreach (var r in racers) if (r.remote) { worst = Mathf.Max(worst, r.car.remote.maxErr); mean += r.car.remote.sumErr / Mathf.Max(1, r.car.remote.samples); cnt++; }
            mean /= Mathf.Max(1, cnt);
            T("fremde Autos folgen", mean < 0.6f, $"Abweichung im Mittel {mean:0.00} m, groesste {worst:0.0} m");

            // Revanche: zurueck in die Lobby und noch einmal starten
            if (host)
            {
                yield return new WaitForSecondsRealtime(3f);
                net.HostLobby(); yield return new WaitForSecondsRealtime(1.5f);
                net.HostStart(CarSpecs.Get(carId).cls, AiNames);
            }
            byte oldSeq = builtSeq;
            yield return Until(() => netRace && builtSeq != oldSeq && state == State.Racing, 60);
            T("Revanche", netRace && builtSeq != oldSeq && state == State.Racing && racers.Count == people + 2 && finishCount == 0, $"{racers.Count} Autos, Uhr {netClock - goTime:0.00} s nach Gruen");
            if (!netRace) { done(false); yield break; }
            yield return NetShot(args, "rennen", 5f);

            // Schaden uebertragen: der Gastgeber faehrt "gegen eine Wand"
            var hr = racers.Find(r => r.netId == 0);
            if (host)
            {
                yield return new WaitForSecondsRealtime(3f);
                me.car.damage.Repair(); yield return new WaitForSecondsRealtime(1f);
                me.car.damage.Impact(new Vector3(0, 0.5f, 2.1f), Vector3.back, 22f, true);
                yield return new WaitForSecondsRealtime(4f);
                T("Schaden am eigenen Auto", me.car.damage.total > 0.1f && me.car.damage.Lost > 0, $"{me.car.damage.total * 100:0} %, ab: {me.car.damage.LostNames}");
                me.car.damage.Repair();
                yield return Until(() => racers.Count == people + 1, 25);
                T("Gast verlaesst das Rennen", racers.Count == people + 1 && net != null, $"{racers.Count} Autos: {string.Join(", ", racers.ConvertAll(r => r.name + " " + r.netId))}");
                yield return new WaitForSecondsRealtime(1f);
                L($"  Pakete gesendet {net.sent}, empfangen {net.received}");
                CloseNet();
                T("zurueck im Einzelspiel", net == null && !netRace && racers.Count >= 1);
            }
            else
            {
                yield return Until(() => hr.car.damage.total > 0.1f && hr.car.damage.Lost > 0, 20);
                T("fremder Schaden sichtbar", hr.car.damage.total > 0.1f && hr.car.damage.Lost > 0, $"{hr.car.damage.total * 100:0} %, ab: {hr.car.damage.LostNames}");
                yield return Until(() => hr.car.damage.Lost == 0, 15);
                T("fremde Reparatur sichtbar", hr.car.damage.Lost == 0);
                if (playerName == "Gast2") { yield return new WaitForSecondsRealtime(1f); CloseNet(); T("verlassen", net == null && !netRace); }
                else
                {
                    yield return Until(() => !netRace, 40);
                    T("Gastgeber weg", !netRace && netMsg != "", netMsg);
                    net?.Dispose(); net = null;
                }
            }
            done(ok);
        }
    }
}
