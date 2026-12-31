using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Dritte freie Welt: Highway voller Autos. Der Verkehr wird in einem Fenster rund um den Spieler gehalten, wechselt mit Blinker die Spur und
    /// laesst immer eine Luecke. Knapp vorbeifahren gibt Punkte und erhoeht den Faktor; ein Zusammenstoss beendet den Lauf.
    /// </summary>
    public partial class RaceGame
    {
        bool Autobahn => frei && track != null && track.def.autobahn;
        static readonly string[] DichteNamen = { "Locker", "Dicht", "Voll" }; static readonly int[] Dichten = { 28, 44, 60 };
        int dichte = 1; int VerkehrAnzahl => freiKarte == 2 ? Dichten[dichte] : verkehrZahl;
        const float FensterVor = 560, FensterHinten = 100;
        static readonly float[] SpurTempo = { 35f, 31f, 27f, 23.5f };

        /// <summary>Lauf auf dem Highway: Punkte zaehlen, solange nichts beruehrt wird.</summary>
        class Lauf { public float punkte, kombo = 1, rest, popZeit, weg; public int knapp, serie; public string pop = ""; public Color farbe = Color.white; }
        Lauf lauf = new Lauf(); float highwayBest, letzterLauf; const float KomboZeit = 5f, KomboMax = 10f;
        readonly Dictionary<Racer, float> vorher = new Dictionary<Racer, float>(); float naechsterWechsel, naechsterVerkehr;

        void AutobahnBahnen()
        {
            for (int k = 0; k < 4; k++) foreach (bool g in new[] { false, true })
                { var s = track.Spur(g, TrackBuilder.AutobahnSpuren[k], 1.9f); if (k == 1) { if (g) spurHer = s; else spurHin = s; } bahnen.Add(new Bahn { t = s, gegen = g, nr = k, tempo = s.SpeedProfile(0.45f, vMax: SpurTempo[k], bremse: 0.5f) }); }
        }

        /// <summary>Platz auf der Spur? Auf gleicher Hoehe hoechstens zwei andere Autos, damit nie alle vier Spuren zu sind.</summary>
        bool SpurFrei(Racer r, Bahn b, int i, float vor, float hinten, int daneben = 2)
        {
            int neben = 0; foreach (var o in racers)
            {
                if (o == r) continue; var ob = o.bahn; if (o.verkehr && (ob == null || ob.gegen != b.gegen)) continue;
                int oi = o.verkehr ? o.ai.idx : b.gegen ? track.N - 1 - me.idx : me.idx; if (oi < 0) continue; float a = b.t.Delta(i, oi) * track.spacing;
                float lat = o.verkehr ? o.ai.quer : (b.gegen ? -1 : 1) * track.Lateral(me.car.transform.position, me.idx); if (!o.verkehr && b.gegen) continue;
                if (Mathf.Abs(lat - b.t.lineOffset[b.t.Wrap(i)]) < 2.6f) { if (a > -hinten && a < vor) return false; } else if (Mathf.Abs(a) < 11 && ++neben > daneben) return false;
            }
            return true;
        }

        void AutobahnNachfuehren(Vector3 p, bool start = false)
        {
            float tempo = me.car.rb.linearVelocity.magnitude; int nr = 0;
            foreach (var r in racers)
            {
                if (!r.verkehr) continue; nr++; if (!r.car.gameObject.activeSelf) continue; bool gegen = nr % 5 == 0;            // jedes fuenfte kommt entgegen
                if (!start && r.bahn != null)
                {
                    int hier = r.bahn.gegen ? track.N - 1 - r.ai.idx : r.ai.idx; float a = track.Delta(me.idx, hier) * track.spacing; bool tot = r.ai.aus || r.car.kaputt || r.car.speedKmh < 5;
                    if (a > -(tot ? 160 : gegen ? 90 : FensterHinten + 25) && a < FensterVor + 160) continue; if ((r.car.transform.position - p).sqrMagnitude < 90 * 90) continue;
                }
                for (int v = 0; v < 10; v++)
                {
                    Bahn b; do b = bahnen[verkehrRnd.Next(bahnen.Count)]; while (b.gegen != gegen);
                    // weit vorn einsetzen; wer langsamer als der Verkehr ist, wird von hinten ueberholt
                    bool hinten = !start && !gegen && tempo < SpurTempo[b.nr] - 3 && verkehrRnd.NextDouble() < 0.7; float weit = start ? (gegen ? 60 : 45) + (float)verkehrRnd.NextDouble() * (FensterVor - 60) : hinten ? -(190 + 150 * (float)verkehrRnd.NextDouble()) : FensterVor - 180 * (float)verkehrRnd.NextDouble();
                    int m = track.Wrap(me.idx + Mathf.RoundToInt(weit / track.spacing)), i = b.gegen ? track.N - 1 - m : m; if (!SpurFrei(r, b, i, 17, 17)) continue;
                    if (r.car.damage && (r.car.damage.total > 0 || r.car.kaputt || r.car.damage.LostMask != 0)) r.car.damage.Repair();
                    AufSpur(r, b, i); break;
                }
            }
        }
        void AufSpur(Racer r, Bahn b, int i)
        {
            i = b.t.Wrap(i); var a = r.ai; a.Spurwechsel(b.t, b.tempo); r.bahn = b; r.ziel = null; r.car.blinkt = 0; AiDriver.Place(r.car, b.t, i, b.t.lineOffset[i]); a.Bereit(); a.idx = i; a.quer = b.t.lineOffset[i]; r.finishTime = 0; a.pace = a.basePace; a.active = true; r.car.Anrollen(b.t.Forward(i) * b.tempo[i] * a.basePace); vorher.Remove(r);
        }

        /// <summary>Ab und zu blinkt ein Auto und zieht auf die Nachbarspur, nie direkt vor den Spieler.</summary>
        void AutobahnWechsel()
        {
            foreach (var r in racers)
            {
                if (r.ziel == null) continue; var a = r.ai; if (a.aus || !a.active) { r.ziel = null; r.car.blinkt = 0; continue; }
                float weit = r.ziel.t.lineOffset[0] - r.bahn.t.lineOffset[0]; r.wechselZeit += Time.deltaTime;
                if (r.wechselZeit < 1.1f) continue; if (a.spurZiel == 0) { if (!SpurFrei(r, r.ziel, a.idx, 16, 13, 9)) { r.ziel = null; r.car.blinkt = 0; continue; } a.spurZiel = weit; }
                if (Mathf.Abs(a.quer - r.ziel.t.lineOffset[0]) < 0.35f) { r.bahn = r.ziel; r.ziel = null; r.car.blinkt = 0; a.Spurwechsel(r.bahn.t, r.bahn.tempo); }
                else if (r.wechselZeit > 7) { r.ziel = null; r.car.blinkt = 0; a.spurZiel = 0; }
            }
            if (Time.time < naechsterWechsel && naechsterWechsel - Time.time < 5) return; naechsterWechsel = Time.time + 0.55f;
            for (int v = 0; v < 6; v++)
            {
                var r = racers[verkehrRnd.Next(racers.Count)]; if (!r.verkehr || r.bahn == null || r.ziel != null || r.ai.aus || r.bahn.gegen || r.car.speedKmh < 50) continue;
                float ab = track.Delta(me.idx, r.ai.idx) * track.spacing; if (ab < 45 && ab > -30) continue; int nr = r.bahn.nr + (verkehrRnd.Next(2) * 2 - 1); if (nr < 0 || nr > 3) continue;
                var z = bahnen[nr * 2]; if (z.gegen != r.bahn.gegen || !SpurFrei(r, z, r.ai.idx, 20, 18, 9)) continue; r.ziel = z; r.wechselZeit = 0; r.car.blinkt = nr > r.bahn.nr ? 1 : -1; break;
            }
        }

        void AutobahnUpdate(Vector3 p)
        {
            if (Time.time > naechsterVerkehr || naechsterVerkehr - Time.time > 1) { naechsterVerkehr = Time.time + 0.2f; AutobahnNachfuehren(p); }
            AutobahnWechsel();
            var c = me.car; float v = c.rb.linearVelocity.magnitude, dt = Time.deltaTime; if (lauf.popZeit > 0) lauf.popZeit -= dt;
            // Beruehrung: der Lauf ist vorbei
            if (c.damage && c.damage.kontaktAuto > 0.12f) LaufEnde("Berührt"); else if (c.damage && c.damage.kontaktWand > 1.2f) LaufEnde("In die Wand"); else if (c.damage && c.damage.kontaktWand > 0.15f) { lauf.kombo = 1; lauf.serie = 0; lauf.rest = 0; }
            if (c.damage) c.damage.kontaktAuto = c.damage.kontaktWand = 0;
            if (v > 25 && Mathf.Abs(track.Lateral(p, me.idx)) < track.halfWidth + 1.4f) { lauf.punkte += (v - 20) * 0.35f * lauf.kombo * dt; lauf.weg += v * dt; }
            lauf.rest -= dt * (v < 25 ? 2.5f : 1); if (lauf.rest <= 0 && lauf.serie > 0) { lauf.kombo = 1; lauf.serie = 0; }
            // vorbeigefahren? Abstand laengs wechselt von vorn nach hinten
            Vector3 vor = v > 5 ? c.rb.linearVelocity / v : c.transform.forward, re = Vector3.Cross(Vector3.up, vor).normalized;
            foreach (var r in racers)
            {
                if (!r.verkehr || !r.car.gameObject.activeSelf) continue; Vector3 d = r.car.transform.position - p; if (d.sqrMagnitude > 3600) { vorher.Remove(r); continue; }
                float l = Vector3.Dot(d, vor); bool war = vorher.TryGetValue(r, out float alt); vorher[r] = l; if (!war || alt <= 0 || l > 0 || r.bahn == null || r.bahn.gegen) continue;
                float schneller = v - r.car.rb.linearVelocity.magnitude, luecke = Mathf.Abs(Vector3.Dot(d, re)) - 1.9f; if (schneller < 4 || v < 25 || luecke > 3.2f) continue;
                bool knapp = luecke < 1.15f; float grund = knapp ? Mathf.Lerp(260, 90, Mathf.InverseLerp(0.1f, 1.15f, luecke)) : 25; if (knapp) { lauf.serie++; lauf.knapp++; lauf.kombo = Mathf.Min(KomboMax, 1 + lauf.serie * 0.25f); lauf.rest = KomboZeit; gefuehl.Vorbei(Mathf.InverseLerp(1.15f, 0.1f, luecke)); } else if (lauf.serie > 0) lauf.rest = Mathf.Max(lauf.rest, KomboZeit * 0.6f);
                float plus = grund * Mathf.Clamp(v / 42f, 0.6f, 2.2f) * lauf.kombo; lauf.punkte += plus;
                if (knapp || lauf.popZeit < 0.3f) { lauf.pop = knapp ? $"{(luecke < 0.4f ? "HAARSCHARF" : "KNAPP")} {Mathf.Max(0.05f, luecke):0.0} m   +{plus:0}" : $"+{plus:0}"; lauf.farbe = luecke < 0.4f ? new Color(1f, 0.35f, 0.25f) : knapp ? new Color(1f, 0.8f, 0.2f) : new Color(1, 1, 1, 0.8f); lauf.popZeit = knapp ? 1.1f : 0.6f; }
            }
        }

        void LaufEnde(string grund)
        {
            float pkt = lauf.punkte; bool rek = pkt > highwayBest && pkt > 200; if (pkt > 200) { letzterLauf = pkt; Msg($"{grund} – {pkt:N0} Punkte{(rek ? "\nNEUER REKORD!" : "")}", 3.5f); if (selfTest) L($"      Lauf: {grund}, {pkt:0} Punkte, {lauf.knapp}x knapp"); }
            if (rek) { highwayBest = pkt; if (!selfTest && !autopilot && !testDrive) { PlayerPrefs.SetFloat("gt.highway", highwayBest); PlayerPrefs.Save(); } }
            lauf = new Lauf();
        }

        void AutobahnHud(float W)
        {
            Feld(new Rect(W / 2 - 230, 12, 460, 128)); Shadow(new Rect(W / 2 - 220, 12, 440, 62), lauf.punkte.ToString("N0"), Stil(big, TextAnchor.MiddleCenter, 52));
            var ks = Stil(mid, TextAnchor.MiddleCenter, 27); ks.normal.textColor = Color.Lerp(new Color(0.8f, 0.85f, 0.9f), new Color(1f, 0.5f, 0.15f), (lauf.kombo - 1) / 5f); Shadow(new Rect(W / 2 - 220, 70, 440, 32), lauf.kombo > 1 ? $"x{lauf.kombo:0.##}   {lauf.serie} in Folge" : "Knapp vorbeifahren gibt Punkte", ks);
            Bar(new Rect(W / 2 - 200, 104, 400, 6), lauf.serie > 0 ? lauf.rest / KomboZeit : 0, new Color(1f, 0.6f, 0.15f)); Shadow(new Rect(W / 2 - 220, 110, 440, 28), $"Rekord {highwayBest:N0}" + (letzterLauf > 0 ? $"   Letzter Lauf {letzterLauf:N0}" : ""), Stil(small, TextAnchor.MiddleCenter));
            if (lauf.popZeit > 0) { var ps = Stil(big, TextAnchor.MiddleCenter, 40); var f = lauf.farbe; f.a *= Mathf.Clamp01(lauf.popZeit * 3); ps.normal.textColor = f; Shadow(new Rect(W / 2 - 400, 205, 800, 60), lauf.pop, ps); }
        }

        /// <summary>"-part highway": Fahrbahn frei, Waende dicht, Verkehr fliesst und bleibt dicht, Spurwechsel, Punkte fuers knappe Vorbeifahren, Laufende bei Beruehrung.</summary>
        IEnumerator AutobahnTest(System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool b, string s) { L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); ok &= b; } const int Maske = ~(1 << 2);
            mode = 2; freiKarte = 2; dichte = int.TryParse(Arg(System.Environment.GetCommandLineArgs(), "-dichte"), out int di) ? di : 1; mapMin = mapMax = Vector2.zero; autopilot = true; float bau = Time.realtimeSinceStartup; BuildSession(); bau = Time.realtimeSinceStartup - bau; me.ai.verkehr = false; yield return new WaitForSeconds(0.5f);
            float kr = 0; foreach (float k in track.curvature) kr = Mathf.Max(kr, Mathf.Abs(k)); T("Aufbau", track.length > 12000 && kr < 1 / 260f && TrackBuilder.haeuser > 150 && TrackBuilder.Bruecken.Count >= 4, $"{track.length / 1000:0.0} km, engster Radius {1 / kr:0} m, {TrackBuilder.haeuser} Haeuser, {TrackBuilder.Bruecken.Count} Bruecken, {Lichtanlage.Masten.Count} Laternen, Ladezeit {bau:0.0} s");
            float Hoch(Vector3 o, float oben) => Physics.Raycast(o + Vector3.up * oben, Vector3.down, out var h, 60, Maske) ? h.point.y : float.NaN;
            int zu = 0; float tief = 99; for (int i = 0; i < track.N; i += 2) for (int s = -1; s <= 1; s += 2) { foreach (float sp in new[] { 1.9f, 2.9f, 6.6f, 10.3f, 14f, 15.6f }) { var o = track.Punkt(i, s * sp); if (Mathf.Abs(Hoch(o, 2.5f) - o.y) > 0.25f) { zu++; if (zu < 4) L($"      belegt bei {i * 2} m, seitlich {s * sp}: {Hoch(o, 2.5f) - o.y:0.00}"); } if (Physics.Raycast(o + Vector3.up * 0.8f, Vector3.up, out var hh, 30, Maske)) tief = Mathf.Min(tief, hh.distance + 0.8f); } }
            T("Fahrbahn frei", zu == 0 && tief > 4.5f, $"{zu} belegte Stellen, kleinste Hoehe {tief:0.0} m");
            int offen = 0; for (int i = 0; i < track.N; i += 3) foreach (int s in new[] { -1, 1 }) { var o = track.Punkt(i, s * 8) + Vector3.up * 0.55f; if (!Physics.Raycast(o, track.right[i] * s, 12f, Maske)) offen++; if (!Physics.Raycast(o, track.right[i] * -s, 10f, Maske)) offen++; } T("Waende dicht", offen == 0, $"{offen} Luecken");
            // Verkehr mitfahren
            var weg = new Dictionary<Racer, float>(); int wechsel = 0, aus = 0, n0 = 0; float dichteSumme = 0, meinWeg = 0, t0 = Time.time; var bahnAlt = new Dictionary<Racer, Bahn>(); int zuViert = 0;
            while (Time.time - t0 < 60)
            {
                yield return null; meinWeg += me.car.rb.linearVelocity.magnitude * Time.deltaTime; int nah = 0; foreach (var r in racers) if (r.verkehr && r.bahn != null) { weg.TryGetValue(r, out float x); weg[r] = x + r.car.rb.linearVelocity.magnitude * Time.deltaTime; if (bahnAlt.TryGetValue(r, out var ba) && ba != r.bahn && ba.gegen == r.bahn.gegen && Mathf.Abs(ba.nr - r.bahn.nr) == 1) wechsel++; bahnAlt[r] = r.bahn; if (!r.bahn.gegen && (r.car.transform.position - me.car.transform.position).magnitude < 400) nah++; }
                dichteSumme += nah; n0++;
            }
            float sum = 0, min = 1e9f; foreach (var kv in weg) { sum += kv.Value; min = Mathf.Min(min, kv.Value); if (kv.Key.ai.aus) aus++; }
            T("Verkehr", aus <= 1 && sum / weg.Count > 1200, $"{weg.Count} Autos, im Mittel {sum / weg.Count:0} m in 60 s, wenigstens {min:0} m, liegen geblieben {aus}"); T("Dichte", dichteSumme / n0 > Dichten[dichte] * 0.2f, $"im Mittel {dichteSumme / n0:0.0} Autos in Fahrtrichtung naeher als 400 m"); T("Spurwechsel", wechsel >= 4, $"{wechsel} in 60 s"); T("Autopilot", meinWeg > 1300 && me.ai.resets == 0, $"{meinWeg:0} m, Resets {me.ai.resets}, Schaden {(me.car.damage ? me.car.damage.total : 0):0.00}");
            // Punkte: mit festem Abstand an einem Auto vorbei, dann hinein
            me.ai.active = false; autopilot = false; testDrive = true; foreach (var r in racers) if (r.verkehr) { r.car.gameObject.SetActive(false); }
            Racer ziel = racers.Find(r => r.verkehr); void Stell(float quer) { ziel.car.gameObject.SetActive(true); foreach (var bb in bahnen) if (bb.nr == 1 && !bb.gegen) { AufSpur(ziel, bb, me.idx + 45); } ziel.ai.active = true; var c = me.car; AiDriver.Place(c, track, me.idx, 6.6f + quer); c.brakeIn = 0; /* der Autopilot koennte bei der Uebergabe gebremst haben */ c.Anrollen(track.Forward(me.idx) * 55); c.damage?.Repair(); lauf = new Lauf(); }
            foreach (var (q, soll) in new[] { (2.6f, true), (3.7f, false) }) { Stell(q); float a = Time.time, best = 0; int kn = 0; while (Time.time - a < 5) { var c = me.car; float zl = 6.6f + q - track.Lateral(c.transform.position, me.idx); int vo = track.Wrap(me.idx + 12); var lo = c.transform.InverseTransformPoint(track.Punkt(vo, 6.6f + q)); c.steerIn = Mathf.Clamp(lo.x / 24f * 3f + zl * 0.01f, -0.4f, 0.4f); c.throttleIn = 0.8f; best = Mathf.Max(best, lauf.punkte); kn = Mathf.Max(kn, lauf.knapp); yield return null; } T(soll ? "Knapp vorbei" : "Mit Abstand vorbei", soll ? kn == 1 && best > 150 : kn == 0, $"{kn}x knapp, {best:0} Punkte, am Ende {me.car.speedKmh:0} km/h im Gang {me.car.gear}, {(ziel.car.transform.position - me.car.transform.position).magnitude:0} m zum anderen ({ziel.car.speedKmh:0} km/h), seitlich {track.Lateral(me.car.transform.position, me.idx):0.0}, Drehzahl {me.car.rpm:0}, Schaden {me.car.damage.total:0.00} {me.car.damage.grund}, Reifen {me.car.wheels[2].grounded}, Gas {me.car.throttleIn:0.0} Bremse {me.car.brakeIn:0.0} gesperrt {me.car.inputLocked}"); }
            { Stell(0); lauf.punkte = 5000; highwayBest = 0; float a = Time.time; while (Time.time - a < 8 && lauf.punkte > 1000) { var lo = me.car.transform.InverseTransformPoint(track.Punkt(track.Wrap(me.idx + 12), 6.6f)); me.car.throttleIn = 0.8f; me.car.steerIn = Mathf.Clamp(lo.x / 8f, -0.4f, 0.4f); yield return null; } T("Auffahrunfall beendet den Lauf", lauf.punkte < 1000 && highwayBest >= 5000, $"danach {lauf.punkte:0} Punkte, Rekord {highwayBest:0}"); }
            testDrive = false; mode = 0; freiKarte = 0; done(ok);
        }

        /// <summary>"-part highwaybild" (mit Fenster): Bilder bei Tag, Abend und Nacht, dazu Bildzeiten.</summary>
        IEnumerator AutobahnBilder(System.Action<bool> done)
        {
            string dir = Path.Combine(Application.dataPath, "..", "shots"); Directory.CreateDirectory(dir); int fehler = 0; Application.LogCallback cb = (m, s, t) => { if ((t == LogType.Error || t == LogType.Exception) && fehler++ < 5) L("    Meldung: " + m + " " + s); }; Application.logMessageReceived += cb;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Grafik.Auto = false; bool altN = nacht, altA = abend; var altC = cam.mode;
            for (int z = 0; z < 3; z++)
            {
                nacht = z == 2; abend = z == 1; mode = 2; freiKarte = 2; mapMin = mapMax = Vector2.zero; autopilot = true; BuildSession(); selfTest = false; menuOpen = false; string p = "tan"[z].ToString(); cam.mode = CarCamera.Mode.Verfolger; cam.Snap(); var ct = cam.transform;
                IEnumerator Bild(string nn, int w = 20) { for (int f = 0; f < w; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"hw_{p}_{nn}.png")); yield return null; yield return null; }
                yield return new WaitForSeconds(6); yield return Bild("fahrt"); int i0 = Time.frameCount; float r0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(2); L($"    Highway {(Time.realtimeSinceStartup - r0) * 1000 / (Time.frameCount - i0):0.0} ms je Bild, {racers.Count} Autos"); cam.mode = CarCamera.Mode.Cockpit; yield return Bild("cockpit");
                cam.enabled = false; void Stell(float an, float lat, float h, float weit, float zlat, float zh) { int i = track.Wrap(Mathf.RoundToInt(an * track.N)); ct.position = track.Punkt(i, lat) + Vector3.up * h; ct.LookAt(track.Punkt(i + Mathf.RoundToInt(weit / 2), zlat) + Vector3.up * zh); }
                { int i = track.Wrap(me.idx + 40); ct.position = track.Punkt(i, 9) + Vector3.up * 7; ct.LookAt(track.Punkt(i - 40, 7)); yield return Bild("gegen", 5); ct.position = track.Punkt(me.idx - 20, -4) + Vector3.up * 26; ct.LookAt(track.Punkt(me.idx + 70, 6)); yield return Bild("oben", 5); }
                foreach (var (n, an, lat, h, weit, zlat, zh) in new[] { ("stadt", 0.12f, 8f, 3f, 160f, 0f, 14f), ("skyline", 0.20f, -60f, 70f, 700f, 0f, 20f), ("tunnel", 0.305f, 6f, 3f, 100f, 4f, 3f), ("land", 0.47f, 8f, 4f, 200f, 10f, 12f), ("landoben", 0.44f, 60f, 45f, 400f, 30f, 5f), ("hafen", 0.68f, 6f, 4f, 180f, 20f, 9f), ("hafenoben", 0.70f, -40f, 50f, 260f, 30f, 5f), ("schild", 0.115f, 7f, 2f, 60f, 6f, 5f) }) { Stell(an, lat, h, weit, zlat, zh); yield return Bild(n, 12); }
                cam.enabled = true; if (z == 0) { menuOpen = true; page = Page.Main; yield return Bild("menue"); menuOpen = false; Time.timeScale = 1; }
            }
            nacht = altN; abend = altA; cam.mode = altC; selfTest = true; mode = 0; freiKarte = 0; Application.logMessageReceived -= cb; L($"  Bilder: {fehler} Fehlermeldungen"); done(fehler == 0);
        }
    }
}
