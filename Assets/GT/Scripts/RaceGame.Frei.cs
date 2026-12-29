using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Freie Fahrt: offene Welt ohne Runden, mit Verkehr, Stuntpark, Sprung- und Driftwertung.</summary>
    public partial class RaceGame
    {
        bool frei; int sitzung, verkehrZahl = 12;      // frei: die laufende Sitzung ist freie Fahrt (mode ist die Auswahl im Menue)
        TrackDef Strecke => frei ? (freiKarte == 2 ? Tracks.FreiAutobahn : freiKarte == 1 ? Tracks.FreiStadt : Tracks.Frei) : Tracks.All[trackIdx];
        Terrain gelaende; public int gehoben;
        Track spurHin, spurHer; Rect freiGrenze; System.Random verkehrRnd;
        float vMaxHeute, driftPunkte, driftPause, driftBest, sprungBest, luft, naechsteRunde; Vector3 absprung; bool imPark;
        readonly List<Vector4> stammNah = new List<Vector4>(); CapsuleCollider[] staemme;

        void LadeFrei() { freiKarte = Mathf.Clamp(PlayerPrefs.GetInt("gt.freikarte", 2), 0, 2); dichte = Mathf.Clamp(PlayerPrefs.GetInt("gt.dichte", 1), 0, 2); highwayBest = PlayerPrefs.GetFloat("gt.highway", 0); verkehrZahl = Mathf.Clamp(PlayerPrefs.GetInt("gt.verkehr", 12), 0, 30); driftBest = PlayerPrefs.GetFloat("gt.drift", 0); sprungBest = PlayerPrefs.GetFloat("gt.sprung", 0); }

        /// <summary>Verkehr aufstellen: Serienautos auf der rechten Spur, in beiden Richtungen.</summary>
        void FreiAufbauen()
        {
            BahnenBauen(); verkehrRnd = new System.Random(77);
            var ter = track.root.GetComponentInChildren<Terrain>(); var tp = ter.transform.position; var ts = ter.terrainData.size; freiGrenze = new Rect(tp.x + 40, tp.z + 40, ts.x - 80, ts.z - 80);
            var arten = new List<CarSpec>(); foreach (var k in new[] { "strasse", "strasse", "muscle", "sport" }) arten.AddRange(CarSpecs.InClass(k));
            for (int i = 0; i < VerkehrAnzahl; i++)
            {
                string id = arten[verkehrRnd.Next(arten.Count)].id; int liv = i % 9 == 4 ? CarSpawner.KiLivery(id, livery, i) : verkehrRnd.Next(12);
                var r = new Racer { verkehr = true, livery = liv, color = new Color(0.3f, 0.75f, 1f), name = "Verkehr " + (i + 1), klasse = CarSpecs.Get(id).cls };
                r.car = CarSpawner.Build(id, liv, r.name, true); r.car.gameObject.AddComponent<AudioSource>(); var au = r.car.gameObject.AddComponent<CarAudio>(); au.car = r.car; au.spatial = true; r.car.gameObject.AddComponent<CarDust>().car = r.car;
                r.car.automatic = true; r.car.steerAssist = false; r.car.abs = 1; r.car.tc = 2;
                var a = r.ai = r.car.gameObject.AddComponent<AiDriver>(); a.car = r.car; r.car.fahrer = a; { var b = bahnen[i % bahnen.Count]; a.track = b.t; a.profile = b.tempo; } a.verkehr = a.gegenverkehr = true;
                a.basePace = 0.8f + 0.3f * (float)verkehrRnd.NextDouble(); { var rn = r; a.OnAus = x => { rn.finishTime = -1; if (selfTest) L($"      Ausfall {rn.name}: {x.lastReason}"); }; } SchadenAn(r);
                racers.Add(r); AiDriver.AllCars.Add(r.car); feld.Dazu(r.car, false);
            }
        }

        void FreiStart()
        {
            AiDriver.Place(me.car, spurHin, 2, spurHin.lineOffset[0]); me.idx = 2; me.ai.track = spurHin; me.ai.gegenverkehr = true; me.ai.idx = 2; me.lap = 0;
            state = State.Racing; raceStart = Time.time; vMaxHeute = driftPunkte = driftPause = luft = 0; naechsteRunde = 0;
            int z = 0; foreach (var r in racers) { r.car.inputLocked = false; if (r.verkehr && !Stadt && !Autobahn) VerkehrSetzen(r, 0.03f + 0.94f * z++ / Mathf.Max(1, verkehrZahl)); }
            if (Stadt) StadtNachfuehren(me.car.transform.position, true);
            if (Autobahn) { lauf = new Lauf(); letzterLauf = 0; vorher.Clear(); AutobahnNachfuehren(me.car.transform.position, true); me.car.Anrollen(track.Forward(2) * 30); Msg("Knapp an den Autos vorbei – ohne Berührung", 5f); return; }
            Msg(Stadt ? "Freie Fahrt – durch die Lücke in der Wand geht es rechts in die Stadt" : "Freie Fahrt – rechts neben der Straße liegt der Stuntpark", 5f);
        }

        /// <summary>Auto auf seine Spur setzen; anteil = Stelle auf der Runde. False: dort ist kein Platz.</summary>
        bool VerkehrSetzen(Racer r, float anteil)
        {
            var t = r.ai.track; int i = t.Wrap(Mathf.RoundToInt(anteil * t.N)); Vector3 p = t.LinePoint(i);
            foreach (var o in racers) if (o != r && (o.car.transform.position - p).sqrMagnitude < 35f * 35f) return false;
            AiDriver.Place(r.car, t, i, t.lineOffset[i]); r.ai.Bereit(); r.finishTime = 0; r.ai.idx = i; r.ai.pace = r.ai.basePace; r.ai.active = true; r.car.Anrollen(t.Forward(i) * r.ai.profile[i] * r.ai.basePace); return true;
        }

        void FreiUpdate()
        {
            var c = me.car; Vector3 p = c.transform.position; float v = c.rb.linearVelocity.magnitude; vMaxHeute = Mathf.Max(vMaxHeute, c.speedKmh);
            // im Gelaende kann die naechste Stelle der Strasse springen: ab und zu ueberall suchen
            me.idx = track.Nearest(p, Time.time > naechsteRunde ? -1 : me.idx, 25); if (!me.ai.active) me.ai.idx = me.idx;
            if (Time.time > naechsteRunde)
            {
                Shader.SetGlobalFloat("_GTRaum", Grafik.Stufe switch { 0 => 0, 1 => 35, 2 => 80, _ => 130 }); naechsteRunde = Time.time + 0.5f; if (Stadt) StadtNachfuehren(p); else if (!Autobahn) VerkehrNachfuehren(p);
                if (!freiGrenze.Contains(new Vector2(p.x, p.z)) || p.y < -200) { me.ai.idx = me.idx; me.ai.Respawn("Rand der Karte"); Msg("Hier endet die Karte – zurück auf die Straße", 3f); }
            }
            Baumstaemme(p);
            // Sicherheitsnetz: unter das Gelaende geratene Autos wieder obenauf setzen
            if (!gelaende) gelaende = track.root.GetComponentInChildren<Terrain>();
            if (gelaende && freiGrenze.Contains(new Vector2(p.x, p.z)))
            {
                float oben = gelaende.SampleHeight(p) + gelaende.transform.position.y;
                if (p.y < oben - 2.5f) { p.y = oben + 0.6f; c.rb.position = p; c.transform.position = p; var u = c.rb.linearVelocity; u.y = Mathf.Max(0, u.y); c.rb.linearVelocity = u; gehoben++; }
            }

            if (Autobahn) { AutobahnUpdate(p); return; }
            int boden = 0; foreach (var w in c.wheels) if (w.grounded) boden++;
            // Sprung: alle vier Raeder in der Luft
            if (boden == 0) { if (luft == 0) absprung = p; luft += Time.deltaTime; }
            else if (luft > 0)
            {
                var d = p - absprung; d.y = 0; float weit = d.magnitude;
                if (luft > 0.45f && weit > 6f && weit < luft * 110f + 5f && c.transform.up.y > 0.3f)
                {
                    bool rek = weit > sprungBest; Msg($"Sprung {weit:0.0} m · {luft:0.0} s{(rek ? " – REKORD!" : "")}", 3f); if (selfTest) L($"      Sprung {weit:0.0} m, {luft:0.00} s");
                    if (rek) { sprungBest = weit; if (!selfTest && !autopilot && !testDrive) PlayerPrefs.SetFloat("gt.sprung", weit); }
                }
                luft = 0;
            }
            // Drift: Winkel zwischen Nase und Fahrtrichtung, zaehlt solange der Drift haelt
            Vector3 lv = c.transform.InverseTransformDirection(c.rb.linearVelocity); float winkel = Mathf.Abs(Mathf.Atan2(lv.x, lv.z)) * Mathf.Rad2Deg;
            if (boden >= 2 && v > 8f && winkel > 12f && winkel < 110f) { driftPunkte += v * Mathf.Min(winkel, 60f) * 0.1f * Time.deltaTime; driftPause = 0; }
            else if (driftPunkte > 0 && (driftPause += Time.deltaTime) > 1f)
            {
                if (driftPunkte > 40)
                {
                    bool rek = driftPunkte > driftBest; Msg($"Drift {driftPunkte:0} Punkte{(rek ? " – REKORD!" : "")}", 2.5f);
                    if (rek) { driftBest = driftPunkte; if (!selfTest && !autopilot && !testDrive) PlayerPrefs.SetFloat("gt.drift", driftBest); }
                }
                driftPunkte = 0;
            }
        }

        /// <summary>Verkehr, der weit weg ist oder verunglueckt zurueckbleibt, taucht ausser Sichtweite vor oder hinter dem Spieler wieder auf.</summary>
        void VerkehrNachfuehren(Vector3 p)
        {
            foreach (var r in racers)
            {
                if (!r.verkehr) continue; float d = (r.car.transform.position - p).magnitude;
                if (d < (r.ai.aus || r.car.speedKmh < 3f ? 260f : 900f)) continue;
                int weg = verkehrRnd.Next(330, 800) / 2 * (verkehrRnd.Next(2) * 2 - 1), i = track.Wrap(me.idx + weg); if ((track.center[i] - p).magnitude < 300f) continue;
                VerkehrSetzen(r, (r.ai.track == spurHer ? track.N - 1 - i : i) / (float)track.N);
            }
        }

        /// <summary>Feste Baumstaemme rund um das Auto des Spielers.</summary>
        void Baumstaemme(Vector3 p)
        {
            if (!Landschaft.Aktuell) return;
            if (staemme == null || !staemme[0])
            {
                staemme = new CapsuleCollider[24]; var pm = new PhysicsMaterial("Stamm") { dynamicFriction = 0.4f, staticFriction = 0.4f, bounciness = 0.1f };
                for (int i = 0; i < staemme.Length; i++) { var g = new GameObject("Stamm"); g.transform.SetParent(track.root.transform, false); var k = staemme[i] = g.AddComponent<CapsuleCollider>(); k.height = 7; k.sharedMaterial = pm; g.AddComponent<SurfaceTag>().type = SurfaceType.Concrete; g.SetActive(false); }
            }
            Vector3 vor = p + me.car.rb.linearVelocity * 0.25f; Landschaft.Aktuell.Staemme(vor, 24, stammNah);
            if (stammNah.Count > staemme.Length) stammNah.Sort((a, b) => ((a.x - vor.x) * (a.x - vor.x) + (a.z - vor.z) * (a.z - vor.z)).CompareTo((b.x - vor.x) * (b.x - vor.x) + (b.z - vor.z) * (b.z - vor.z)));
            for (int i = 0; i < staemme.Length; i++)
            {
                bool an = i < stammNah.Count; var g = staemme[i].gameObject; if (g.activeSelf != an) g.SetActive(an); if (!an) continue;
                var s = stammNah[i]; var o = new Vector3(s.x, s.y + 2.5f, s.z); if (g.transform.position != o) g.transform.position = o; staemme[i].radius = s.w;
            }
        }

        void ZumStuntpark()
        {
            if (frei) Springe(new Vector3(60, TrackBuilder.ParkHoehe, -22), Quaternion.Euler(0, 180, 0));
        }

        void FreiHud(float W)
        {
            if (Autobahn) { AutobahnHud(W); return; }
            Feld(new Rect(W / 2 - 230, 12, 460, 100));
            Shadow(new Rect(W / 2 - 220, 14, 440, 34), "FREIE FAHRT", Stil(mid, TextAnchor.MiddleCenter, 24));
            Shadow(new Rect(W / 2 - 220, 46, 440, 34), driftPunkte > 15 ? $"Drift {driftPunkte:0}" : luft > 0.3f ? "In der Luft" : $"Höchstes Tempo {vMaxHeute:0} km/h", Stil(mid, TextAnchor.MiddleCenter, 26));
            Shadow(new Rect(W / 2 - 220, 80, 440, 28), $"Sprung {sprungBest:0.0} m   Drift {driftBest:0}   (Rekorde)", Stil(small, TextAnchor.MiddleCenter));
        }

        void FreiMenue()
        {
            GUILayout.BeginHorizontal(); for (int k = 0; k < 3; k++) if (GUILayout.Toggle(freiKarte == k, FreiNamen[k], btn) && freiKarte != k) { freiKarte = k; PlayerPrefs.SetInt("gt.freikarte", k); } GUILayout.EndHorizontal();
            GUILayout.Label(freiKarte == 2 ? "Nur Highway: 15 km Ring mit vier Spuren je Richtung, voll mit Autos. Fahr so knapp wie möglich vorbei: Jeder knappe Überholer gibt Punkte und erhöht den Faktor. Eine Berührung beendet den Lauf." + (highwayBest > 0 ? $"   ·   Rekord {highwayBest:N0}" : "") : freiKarte == 1 ? "Offene Welt: 14,5 km Highway mit sechs Spuren, Brücken und Tunnel um eine Stadt mit Hochhäusern, Parks, Driftplatz und Schanzen. Verkehr auf dem Highway und in den Straßen." : "Offene Welt: 6 km Landstraße durch Wald und Hügel, Wiesen zum Querfeldeinfahren und ein Stuntpark mit Schanzen, Driftkreis und Slalom. Keine Runden, keine Regeln.", small);
            if (freiKarte == 2) { Kopf("VERKEHR"); GUILayout.BeginHorizontal(); for (int k = 0; k < 3; k++) if (GUILayout.Toggle(dichte == k, $"{DichteNamen[k]} ({Dichten[k]})", btn)) dichte = k; GUILayout.EndHorizontal(); }
            else verkehrZahl = Stepper("Autos im Verkehr", verkehrZahl, 0, 30, false, 5);
            if (Stadt && freiKarte == 1) StadtZiele();
            else if (frei && !Stadt && freiKarte == 0) { GUILayout.BeginHorizontal(); if (GUILayout.Button("Zum Stuntpark", btn)) ZumStuntpark(); if (GUILayout.Button("Zur Straße", btn)) { me.ai.idx = me.idx; me.ai.Respawn(); menuOpen = false; } GUILayout.EndHorizontal(); }
        }

        /// <summary>"-part frei": Boden ohne Kanten, Schanze, Verkehr, Fahrt durchs Gelaende, Kartenrand.</summary>
        IEnumerator FreiTest(System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool b, string s) { L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); ok &= b; }
            mode = 2; freiKarte = 0; verkehrZahl = 20; mapMin = mapMax = Vector2.zero; autopilot = true; BuildSession(); yield return new WaitForSeconds(0.5f);
            // Boden quer zur Strasse abtasten: keine Stufen, keine Loecher
            float stufe = 0, wo = 0; string was = ""; int loch = 0; const int Maske = ~(1 << 2);
            for (int i = 0; i < track.N; i += 7) for (int s = -1; s <= 1; s += 2)
                {
                    float alt = float.NaN; for (float d = 0; d < 45; d += 0.5f)
                    {
                        Vector3 o = track.center[i] + track.right[i] * s * d; if (TrackBuilder.ZumPark(o.x, o.z) < 8) break;
                        // Haeuser, Zaeune und Ballen (Kaesten) neben der Strasse sind keine Bodenstufen; dass nichts auf der Fahrbahn steht, prueft "-part details"
                        bool da = false; RaycastHit h = default; foreach (var x in Physics.RaycastAll(o + Vector3.up * 40, Vector3.down, 200, Maske)) if (!(d > track.halfWidth + 3 && x.collider is BoxCollider) && (!da || x.distance < h.distance)) { da = true; h = x; }
                        if (!da) { loch++; continue; }
                        if (!float.IsNaN(alt) && Mathf.Abs(h.point.y - alt) > stufe) { stufe = Mathf.Abs(h.point.y - alt); was = h.collider.name; wo = i * 2 + s * d / 100; }
                        alt = h.point.y;
                    }
                }
            T("Strasse zur Wiese", stufe < 0.35f && loch == 0, $"groesste Stufe {stufe:0.00} m je 0,5 m bei {wo:0.00} ({was}), Loecher {loch}");
            float parkS = 0; { for (float x = -88; x < 208; x += 4) { float a = float.NaN; for (float z = 5; z > -11; z -= 0.4f) { if (Physics.Raycast(new Vector3(x, 30, z), Vector3.down, out var h, 60, Maske) && h.point.y < 11) { if (!float.IsNaN(a)) parkS = Mathf.Max(parkS, Mathf.Abs(h.point.y - a)); a = h.point.y; } } } }
            T("Strasse zum Park", parkS < 0.12f, $"groesste Stufe {parkS:0.00} m");
            // Verkehr: 80 s mitfahren
            float t0 = Time.time, weg = 0; var alteOrte = new Dictionary<Racer, Vector3>(); var strecke = new Dictionary<Racer, float>(); int aus = 0;
            while (Time.time - t0 < 80)
            {
                yield return null; weg += me.car.rb.linearVelocity.magnitude * Time.deltaTime;
                foreach (var r in racers) if (r.verkehr) { strecke.TryGetValue(r, out float s); strecke[r] = s + r.car.rb.linearVelocity.magnitude * Time.deltaTime; }
            }
            float min = 1e9f, sum = 0; foreach (var kv in strecke) { min = Mathf.Min(min, kv.Value); sum += kv.Value; if (kv.Key.Aus) aus++; }
            T("Verkehr", aus <= 1 && sum / strecke.Count > 1000, $"{strecke.Count} Autos, im Mittel {sum / strecke.Count:0} m, wenigstens {min:0} m in 80 s, liegen geblieben {aus}"); T("Autopilot", weg > 1500 && me.ai.resets == 0, $"{weg:0} m, Resets {me.ai.resets}");
            // Schanze
            me.ai.active = false; autopilot = false; testDrive = true;
            foreach (var (n, x, z, dreh, v, mind) in new[] { ("kleine Schanze", -75f, -75f, 90f, 19f, 8f), ("grosse Schanze", 205f, -150f, -90f, 27f, 20f), ("Schanze zur Wiese", 120f, -180f, 180f, 24f, 10f) })
            {
                var c = me.car; var rot = Quaternion.Euler(0, dreh, 0); var p = new Vector3(x, TrackBuilder.ParkHoehe + 0.4f, z); c.ResetState(); c.rb.position = p; c.rb.rotation = rot; c.transform.SetPositionAndRotation(p, rot); if (c.damage) c.damage.Repair();
                sprungBest = 0; c.Anrollen(rot * Vector3.forward * v); float a = Time.time; while (Time.time - a < 5) { bool boden = c.wheels[0].grounded; c.steerIn = 0; c.throttleIn = Time.time - a < 1.5f && boden ? 0.6f : 0; c.brakeIn = Time.time - a > 3 ? 0.5f : 0; yield return null; }
                T(n, sprungBest > mind && c.transform.up.y > 0.7f, $"Sprung {sprungBest:0.0} m, danach aufrecht {c.transform.up.y:0.00}, Schaden {(c.damage ? c.damage.total : 0):0.00}");
            }
            // querfeldein und Kartenrand
            { var c = me.car; c.ResetState(); var p = new Vector3(0, 60, 60); if (Physics.Raycast(p, Vector3.down, out var h, 200, Maske)) p = h.point + Vector3.up * 0.5f; c.rb.position = p; c.rb.rotation = Quaternion.identity; c.transform.SetPositionAndRotation(p, Quaternion.identity); float a = Time.time, tief = 1e9f; int r0 = me.ai.resets;
              while (Time.time - a < 20 && me.ai.resets == r0) { c.steerIn = Mathf.Clamp(-Mathf.DeltaAngle(0, c.transform.eulerAngles.y) / 25f, -1, 1); c.throttleIn = 0.4f; c.brakeIn = 0; tief = Mathf.Min(tief, c.transform.position.y); yield return null; }
              T("querfeldein", c.transform.up.y > 0.3f && (c.transform.position - p).magnitude > 80 && tief > -90, $"{(c.transform.position - p).magnitude:0} m, {c.speedKmh:0} km/h");
              c.rb.position = c.transform.position = new Vector3(freiGrenze.xMax + 10, 80, 0); yield return new WaitForSeconds(1); T("Kartenrand", me.ai.resets > r0 && Mathf.Abs(track.Lateral(c.transform.position, me.idx)) < 6, $"zurueck bei {me.idx * 2} m"); }
            testDrive = false; mode = 0; done(ok);
        }
    }
}
