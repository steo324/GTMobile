using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>Zweite freie Welt: Stadt mit langem Highway. Verkehr auf sechs Fahrspuren und drei Ringstrassen, Ziele zum Springen, Test und Bilder.</summary>
    public partial class RaceGame
    {
        int freiKarte;                                              // 0 Landstrasse mit Stuntpark, 1 Stadt und Highway, 2 nur Highway (RaceGame.Autobahn)
        bool Stadt => frei && track != null && track.def.stadt;
        class Bahn { public Track t; public float[] tempo; public bool ring, gegen; public int nr; }
        readonly List<Bahn> bahnen = new List<Bahn>(), ringe = new List<Bahn>();
        static readonly string[] FreiNamen = { "Landstraße", "Stadt", "Highway" };

        void BahnenBauen()
        {
            bahnen.Clear(); ringe.Clear(); if (track.def.autobahn) { AutobahnBahnen(); return; } if (!track.def.stadt) { spurHin = track.Spur(false); spurHer = track.Spur(true); foreach (var s in new[] { spurHin, spurHer }) bahnen.Add(new Bahn { t = s, gegen = s == spurHer, tempo = s.SpeedProfile(0.45f, vMax: 25f, bremse: 0.5f) }); return; }
            foreach (var (lat, v) in new[] { (6.3f, 31f), (9.9f, 25f), (2.7f, 38f) }) foreach (bool g in new[] { false, true }) { var s = track.Spur(g, lat, 1.9f); if (lat == 6.3f) { if (g) spurHer = s; else spurHin = s; } bahnen.Add(new Bahn { t = s, gegen = g, tempo = s.SpeedProfile(0.45f, vMax: v, bremse: 0.5f) }); }
            for (int n = 0; n < 3; n++) { var r = Stadtplan.Ring(n); foreach (bool g in new[] { false, true }) { var s = r.Spur(g, 3.1f); ringe.Add(new Bahn { t = s, ring = true, gegen = g, tempo = s.SpeedProfile(0.35f, vMax: 13.5f, bremse: 0.4f) }); } }
        }

        /// <summary>Auto auf eine Spur stellen, wenn dort Platz ist.</summary>
        bool AufBahn(Racer r, Bahn b, int i)
        {
            i = b.t.Wrap(i); Vector3 p = b.t.LinePoint(i); float platz = b.ring ? 22 : 35; foreach (var o in racers) if (o != r && (o.car.transform.position - p).sqrMagnitude < platz * platz) return false;
            if (r.car.damage && (r.car.kaputt || r.car.damage.LostMask != 0)) r.car.damage.Repair(); var a = r.ai; a.track = b.t; a.profile = b.tempo; AiDriver.Place(r.car, b.t, i, b.t.lineOffset[i]); a.Bereit(); r.finishTime = 0; a.idx = i; a.pace = a.basePace; a.active = true; r.car.Anrollen(b.t.Forward(i) * b.tempo[i] * a.basePace); return true;
        }

        /// <summary>Verkehr rund um den Spieler halten: in der Stadt vor allem auf den Ringen, sonst auf dem Highway. Umgesetzt wird nur ausser Sicht.</summary>
        void StadtNachfuehren(Vector3 p, bool start = false)
        {
            bool nah = TrackBuilder.ZumPark(p.x, p.z) < 150; Vector3 blick = cam ? cam.transform.forward : Vector3.forward;
            foreach (var r in racers)
            {
                if (!r.verkehr) continue; float d = (r.car.transform.position - p).magnitude; bool ring = r.ai.track.def.id != track.def.id;
                if (!start && d < (r.ai.aus || r.car.speedKmh < 2f ? 220f : ring ? 500f : nah ? 800f : 1150f)) continue;
                for (int v = 0; v < 8; v++)
                {
                    if (nah && verkehrRnd.NextDouble() < 0.7)
                    {
                        var b = ringe[verkehrRnd.Next(ringe.Count)]; int i = verkehrRnd.Next(b.t.N); var zu = b.t.center[i] - p; float w = zu.magnitude;
                        if (w > (start ? 40 : 130) && w < 440 && (start || w > 300 || Vector3.Dot(zu, blick) < 0.3f * w) && AufBahn(r, b, i)) break;
                    }
                    else
                    {
                        var b = bahnen[verkehrRnd.Next(bahnen.Count)]; int i = track.Wrap(me.idx + verkehrRnd.Next(start ? 40 : 190, 500) * (verkehrRnd.Next(2) * 2 - 1));
                        if (((track.center[i] - p).magnitude > (start ? 60 : 340)) && AufBahn(r, b, b.gegen ? track.N - 1 - i : i)) break;
                    }
                }
            }
        }

        /// <summary>Zuruecksetzen in der Stadt: auf die naechste Strasse, rechte Spur, in Fahrtrichtung.</summary>
        bool StadtZurueck()
        {
            if (!Stadt) return false; var c = me.car; var p = c.transform.position; if (TrackBuilder.ZumPark(p.x, p.z) > 0.5f) return false;
            var s = Stadtplan.NaechsteStrasse(p, out bool quer); var f = c.transform.forward; Vector3 vor = quer ? Vector3.right * (f.x < 0 ? -1 : 1) : Vector3.forward * (f.z < 0 ? -1 : 1), re = Vector3.Cross(Vector3.up, vor); s += re * 3.1f;
            for (int k = 0; k < 12; k++) { bool leer = true; var q = s - vor * (k * 7); foreach (var o in racers) if (o != me && (o.car.transform.position - q).sqrMagnitude < 49) leer = false; if (leer) { s = q; break; } }
            Springe(s, Quaternion.LookRotation(vor)); return true;
        }

        void Springe(Vector3 p, Quaternion q)
        {
            menuOpen = false; var c = me.car; p.y += 0.45f; c.rb.position = p; c.rb.rotation = q; c.transform.SetPositionAndRotation(p, q); c.ResetState(); if (c.damage) c.damage.Repair(); cam.Snap(); luft = 0; naechsteRunde = 0;
        }

        void StadtZiele()
        {
            Vector3 O(Vector2 b) => new Vector3(b.x, Stadtplan.H, b.y);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Stadtmitte", btn)) Springe(new Vector3(Stadtplan.SX[4] - 3.1f, Stadtplan.H, Stadtplan.SZ[2] - 18), Quaternion.Euler(0, 180, 0));
            if (GUILayout.Button("Driftplatz", btn)) Springe(O(Stadtplan.Block(5, 3).center) + Vector3.back * 25, Quaternion.identity);
            if (GUILayout.Button("Schanzen", btn)) Springe(O(Stadtplan.Block(6, 1).center) + new Vector3(-36, 0, -28), Quaternion.Euler(0, 90, 0));
            if (GUILayout.Button("Highway", btn)) { me.ai.idx = me.idx; me.ai.Respawn(); cam.Snap(); menuOpen = false; }
            GUILayout.EndHorizontal();
        }

        /// <summary>"-part stadt": Strassen ohne Kanten, Mauern dicht, Verkehr in der Stadt und auf dem Highway, Bruecken, Tunnel, Zuruecksetzen.</summary>
        IEnumerator StadtTest(System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool b, string s) { L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); ok &= b; } const int Maske = ~(1 << 2);
            mode = 2; freiKarte = 1; verkehrZahl = 24; mapMin = mapMax = Vector2.zero; autopilot = true; float bau = Time.realtimeSinceStartup; BuildSession(); bau = Time.realtimeSinceStartup - bau; yield return new WaitForSeconds(0.5f);
            T("Aufbau", TrackBuilder.haeuser > 150 && track.length > 13000, $"{TrackBuilder.haeuser} Haeuser, Highway {track.length / 1000:0.0} km, {TrackBuilder.Bruecken.Count} Bruecken, {TrackBuilder.Stadtbaeume.Count} Stadtbaeume, {Lichtanlage.Masten.Count} Laternen, Ladezeit {bau:0.0} s");
            float Hoch(Vector3 o, float oben = 4) => Physics.Raycast(o + Vector3.up * oben, Vector3.down, out var h, 60, Maske) ? h.point.y : float.NaN;
            // vom Highway durch jede Zufahrt bis ans andere Ende der Stadt, dazu alle Ost-West-Strassen
            float stufe = 0; int loch = 0; string wo = "";
            void Messen(Vector3 a, Vector3 b, float lat0) { Vector3 r = (b - a).normalized; float alt = float.NaN, l = (b - a).magnitude; for (float d = 0; d < l; d += 0.4f) { float y = Hoch(a + r * d); if (float.IsNaN(y)) { loch++; continue; } if (!float.IsNaN(alt) && Mathf.Abs(y - alt) > stufe) { stufe = Mathf.Abs(y - alt); wo = $"{(a + r * d).x:0}/{(a + r * d).z:0}"; } alt = y; } }
            foreach (int z in Stadtplan.Zufahrt) foreach (float s in new[] { -3f, 3f }) Messen(new Vector3(Stadtplan.SX[z] + s, 10, 10), new Vector3(Stadtplan.SX[z] + s, 10, Stadtplan.Rand.yMin - 60), 0);
            foreach (float z in Stadtplan.SZ) Messen(new Vector3(Stadtplan.Rand.xMin - 40, 10, z + 3), new Vector3(Stadtplan.Rand.xMax + 40, 10, z + 3), 0);
            T("Strassen", stufe < 0.3f && loch == 0, $"groesste Stufe {stufe:0.00} m je 0,4 m bei {wo}, Loecher {loch}");
            // Fahrbahn des Highways frei (nichts haengt in die Spuren), Bruecken hoch genug
            float tief = 99; int zu = 0; for (int i = 0; i < track.N; i += 2) foreach (float lat in new[] { -9.9f, -6.3f, -2.7f, 2.7f, 6.3f, 9.9f }) { var o = track.Punkt(i, lat); if (Mathf.Abs(Hoch(o, 2.5f) - o.y) > 0.25f) { zu++; if (zu < 4) L($"      belegt bei {i * 2} m, seitlich {lat}: {Hoch(o, 2.5f) - o.y:0.00}"); } if (Physics.Raycast(o + Vector3.up * 1.5f, Vector3.up, out var h, 30, Maske)) tief = Mathf.Min(tief, h.distance + 1.5f); }
            T("Highway frei", zu == 0 && tief > 4.5f, $"{zu} belegte Stellen, kleinste Hoehe {tief:0.0} m");
            foreach (var b in ringe) { float mx = 0; for (int i = 0; i < b.t.N; i += 2) { var o = b.t.LinePoint(i); foreach (float q in new[] { -1f, 0, 1f }) { float y = Hoch(o + b.t.right[i] * q) - o.y; mx = Mathf.Max(mx, float.IsNaN(y) ? 9 : Mathf.Abs(y)); } } if (mx > 0.05f) T("Ring " + ringe.IndexOf(b), false, $"Spur nicht frei: {mx:0.00} m"); }
            // Highway mit Autopilot durch den Verkehr
            float t0 = Time.time, weg = 0, vm = 0; while (Time.time - t0 < 45) { yield return null; weg += me.car.rb.linearVelocity.magnitude * Time.deltaTime; vm = Mathf.Max(vm, me.car.speedKmh); }
            T("Autopilot Highway", weg > 1200 && me.ai.resets == 0 && track.Lateral(me.car.transform.position, me.idx) > 0.5f, $"{weg:0} m, hoechstens {vm:0} km/h, Resets {me.ai.resets}, Schaden {(me.car.damage ? me.car.damage.total : 0):0.00}");
            // Stadtfahrt: Spieler faehrt auf dem mittleren Ring mit
            { var b = ringe[2]; Springe(b.t.LinePoint(20), Quaternion.LookRotation(b.t.Forward(20))); me.ai.track = b.t; me.ai.idx = 20; var alt = me.ai.profile; me.ai.profile = b.tempo; me.ai.verkehr = true; int r0 = me.ai.resets; StadtNachfuehren(me.car.transform.position, true); weg = 0; t0 = Time.time; var s = new Dictionary<Racer, float>();
              while (Time.time - t0 < 60) { yield return null; weg += me.car.rb.linearVelocity.magnitude * Time.deltaTime; foreach (var r in racers) if (r.verkehr) { s.TryGetValue(r, out float x); s[r] = x + r.car.rb.linearVelocity.magnitude * Time.deltaTime; } }
              int aus = 0, inStadt = 0; float sum = 0; foreach (var kv in s) { sum += kv.Value; if (kv.Key.ai.aus) aus++; if (kv.Key.ai.track.def.id != track.def.id) inStadt++; }
              T("Stadtverkehr", weg > 380 && aus <= 1 && sum / s.Count > 420 && inStadt >= 6 && me.ai.resets == r0, $"Spieler {weg:0} m, {s.Count} Autos im Mittel {sum / s.Count:0} m in 60 s, davon {inStadt} in der Stadt, liegen geblieben {aus}, Resets {me.ai.resets - r0}, Schaden {(me.car.damage ? me.car.damage.total : 0):0.00}"); me.ai.track = spurHin; me.ai.profile = alt; me.ai.verkehr = false; }
            me.ai.active = false; autopilot = false; testDrive = true; foreach (var r in racers) if (r.verkehr) r.car.gameObject.SetActive(false);
            // gegen ein Haus: haelt; danach Zuruecksetzen auf die Strasse
            { var c = me.car; var k = TrackBuilder.Kloetze[0]; float z = k.r.center.y; Springe(new Vector3(k.r.xMin - 14, Stadtplan.H + 0.1f, z), Quaternion.Euler(0, 90, 0)); c.Anrollen(Vector3.right * 20); float a = Time.time; while (Time.time - a < 2.5f) { c.throttleIn = 0.3f; c.steerIn = c.brakeIn = 0; yield return null; }
              bool haelt = c.transform.position.x < k.r.xMin + 0.5f; T("Hauswand", haelt, $"Auto {k.r.xMin - c.transform.position.x:0.0} m vor der Wand, Schaden {(c.damage ? c.damage.total : 0):0.00}"); bool da = StadtZurueck(); yield return new WaitForSeconds(0.6f); var st = Stadtplan.NaechsteStrasse(c.transform.position, out _); T("Zuruecksetzen", da && (c.transform.position - st).magnitude < 5 && c.damage.total < 0.01f, $"{(c.transform.position - st).magnitude:0.0} m neben der Strassenmitte"); }
            // ueber jede Bruecke
            foreach (var b in TrackBuilder.Bruecken)
            {
                int i = (int)b.x; Vector3 r = track.right[i], mitte = track.center[i]; var o = mitte - r * (b.y - 14); if (!Physics.Raycast(new Vector3(o.x, mitte.y + 40, o.z), Vector3.down, out var h, 90, Maske)) { T("Bruecke", false, "kein Boden"); continue; }
                var c = me.car; Springe(h.point, Quaternion.LookRotation(r)); c.Anrollen(r * 14); float a = Time.time, oben = -99, ziel = -99; while (Time.time - a < 16 && ziel < 40) { ziel = Vector3.Dot(c.transform.position - mitte, r); float quer = Vector3.Dot(c.transform.position - mitte, Vector3.Cross(r, Vector3.up)), wi = Vector3.SignedAngle(c.transform.forward, r, Vector3.up); c.steerIn = Mathf.Clamp(wi / 20 + quer * 0.05f, -1, 1); c.throttleIn = c.speedKmh < 60 ? 0.6f : 0.1f; c.brakeIn = 0; if (Mathf.Abs(ziel) < 12) oben = Mathf.Max(oben, c.transform.position.y - mitte.y); yield return null; }
                T($"Bruecke bei {i * 2 / 1000f:0.0} km", ziel >= 40 && oben > 6, $"Hoehe {oben:0.0} m, Rampe {b.y:0} m, angekommen {ziel:0} m");
            }
            testDrive = false; mode = 0; freiKarte = 0; done(ok);
        }

        /// <summary>"-part stadtbild" (mit Fenster): Bilder der Stadt bei Tag und Nacht, dazu Bildzeiten.</summary>
        IEnumerator StadtBilder(string[] args, System.Action<bool> done)
        {
            string dir = Path.Combine(Application.dataPath, "..", "shots"); Directory.CreateDirectory(dir); int fehler = 0; Application.LogCallback cb = (m, s, t) => { if ((t == LogType.Error || t == LogType.Exception) && fehler++ < 5) L("    Meldung: " + m + " " + s); }; Application.logMessageReceived += cb;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Grafik.Auto = false; bool altN = nacht; var altC = cam.mode;
            foreach (bool n in new[] { false, true })
            {
                nacht = n; mode = 2; freiKarte = 1; verkehrZahl = 24; mapMin = mapMax = Vector2.zero; autopilot = true; BuildSession(); selfTest = false; menuOpen = false; string p = n ? "n" : "t"; cam.mode = CarCamera.Mode.Verfolger; cam.Snap(); var ct = cam.transform;
                IEnumerator Bild(string nn, int w = 20) { for (int f = 0; f < w; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"st_{p}_{nn}.png")); yield return null; yield return null; }
                yield return new WaitForSeconds(9); yield return Bild("highway"); int i0 = Time.frameCount; float r0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(2); L($"    Highway {(Time.realtimeSinceStartup - r0) * 1000 / (Time.frameCount - i0):0.0} ms je Bild");
                Springe(new Vector3(Stadtplan.SX[4] - 3.1f, Stadtplan.H, Stadtplan.SZ[1] - 14), Quaternion.Euler(0, 180, 0)); StadtNachfuehren(me.car.transform.position, true); me.ai.active = autopilot = false; testDrive = true; yield return new WaitForSeconds(1.2f); yield return Bild("strasse"); i0 = Time.frameCount; r0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(2); L($"    Stadtmitte {(Time.realtimeSinceStartup - r0) * 1000 / (Time.frameCount - i0):0.0} ms je Bild");
                cam.enabled = false; void Stell(Vector3 o, Vector3 z) { ct.position = o; ct.LookAt(z); }
                Stell(new Vector3(-620, 120, 260), new Vector3(0, 40, -300)); yield return Bild("oben"); Stell(new Vector3(-470, 14, 5), new Vector3(-150, 45, -120)); yield return Bild("einfahrt"); var b = Stadtplan.Block(3, 2).center; Stell(new Vector3(b.x - 46, 13, b.y - 52), new Vector3(b.x + 30, 22, b.y + 40)); yield return Bild("park");
                Stell(new Vector3(Stadtplan.SX[2] + 4, 11.7f, Stadtplan.SZ[3] - 30), new Vector3(Stadtplan.SX[2] + 13, 13.2f, Stadtplan.SZ[3] - 48)); yield return Bild("fassade"); b = Stadtplan.Block(6, 1).center; Stell(new Vector3(b.x - 50, 19, b.y - 50), new Vector3(b.x, 11, b.y)); yield return Bild("schanzen");
                int br = (int)TrackBuilder.Bruecken[0].x; Stell(track.Punkt(br - 45, 9) + Vector3.up * 5, track.center[br] + Vector3.up * 4); yield return Bild("bruecke"); int tu = TrackBuilder.Tunnel.x; Stell(track.Punkt(tu - 30, 6) + Vector3.up * 2.5f, track.center[tu + 20] + Vector3.up * 3); yield return Bild("tunnel"); Stell(track.Punkt(tu + 40, 6) + Vector3.up * 2, track.Punkt(tu + 90, 3) + Vector3.up * 2.5f); yield return Bild("innen");
                Stell(track.Punkt(10, 6) + Vector3.up * 2.5f, track.Punkt(45, 8) + Vector3.up * 6); yield return Bild("schild"); if (!n) { menuOpen = true; page = Page.Main; cam.enabled = true; yield return Bild("menue"); menuOpen = false; Time.timeScale = 1; } cam.enabled = true; testDrive = false;
            }
            nacht = altN; cam.mode = altC; selfTest = true; mode = 0; freiKarte = 0; Application.logMessageReceived -= cb; L($"  Bilder: {fehler} Fehlermeldungen"); done(fehler == 0);
        }
    }
}
