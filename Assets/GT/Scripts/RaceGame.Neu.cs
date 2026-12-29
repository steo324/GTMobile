using System.Collections;
using System.IO;
using UnityEngine;

namespace GT
{
    public partial class RaceGame
    {
        /// <summary>"-part feldbild" (mit Fenster): Bilder von grossen Feldern, freier Fahrt und den Menues nach shots/n_*.png.</summary>
        IEnumerator FeldBilder(string[] args, System.Action<bool> done)
        {
            string dir = Path.Combine(Application.dataPath, "..", "shots"); Directory.CreateDirectory(dir); Grafik.Auto = false; QualitySettings.vSyncCount = 0; Time.captureDeltaTime = 1f / 50f; int fehler = 0;
            Application.LogCallback cb = (m, s, t) => { if ((t == LogType.Error || t == LogType.Exception) && fehler++ < 5) L("    Meldung: " + m + " " + s); }; Application.logMessageReceived += cb;
            IEnumerator Bild(string n, int w = 12) { for (int f = 0; f < w; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"n_{n}.png")); yield return null; yield return null; }
            CarCamera.Mode altC = cam.mode; int altT = trackIdx; mapMin = mapMax = Vector2.zero; cam.autoReturn = false;
            if (Arg(args, "-was") == "fahrstil") { mode = 0; menuOpen = true; page = Page.Main; selfTest = false; foreach (int y in new[] { 500, 900, 1300 }) { scroll = new Vector2(0, y); yield return Bild("stil" + y); } menuOpen = false; Time.timeScale = 1; }
            else if (Arg(args, "-was") != "frei")
            {
                trackIdx = 5; mode = 0; multi = true; multiKlassen.Clear(); foreach (var k in new[] { "hyper", "proto", "gt3", "gt4" }) multiKlassen.Add(k); opponents = 60; laps = 1; gridChoice = 1; aiPace = 1; autopilot = true; BuildSession(); selfTest = false; menuOpen = false;
                cam.mode = CarCamera.Mode.Weit; cam.Snap(); yield return Bild("start");
                cam.enabled = false; var ct = cam.transform; var p = me.car.transform; ct.position = p.position + Vector3.up * 14 + p.right * 16 - p.forward * 25; ct.LookAt(p.position + p.forward * 30); yield return Bild("feld", 20);
                // dieselben Autos: volles Modell und grobes Netz nebeneinander vergleichen
                var x = racers[Mathf.Max(0, racers.IndexOf(me) - 6)].car.transform; ct.position = x.position + x.forward * 9 + x.right * 5 + Vector3.up * 2; ct.LookAt(x.position + Vector3.up * 0.4f); yield return Bild("nah", 20);
                foreach (var w in feld.wagen) if (w.bild) { w.bild.enabled = true; w.netz.sharedMesh = w.fern[0]; foreach (var r in w.voll) if (r) r.forceRenderingOff = true; } feld.enabled = false; yield return Bild("grob"); feld.enabled = true; foreach (var w in feld.wagen) w.stufe = -1;
                cam.enabled = true; while (state != State.Racing) yield return null; yield return new WaitForSeconds(14); yield return Bild("rennen"); cam.mode = CarCamera.Mode.Cockpit; cam.Snap(); yield return Bild("cockpit");
                float t0 = Time.time; while (state != State.Finished && Time.time - t0 < 90) yield return null; cam.mode = CarCamera.Mode.Weit; yield return new WaitForSeconds(5); yield return Bild("ergebnis"); menuOpen = true; page = Page.Main; scroll = new Vector2(0, 420); yield return Bild("menue"); menuOpen = false; Time.timeScale = 1;
            }
            else
            {
                mode = 2; freiKarte = 0; verkehrZahl = 20; autopilot = true; selfTest = true; BuildSession(); selfTest = false; menuOpen = false; cam.mode = CarCamera.Mode.Verfolger; cam.Snap(); yield return Bild("strasse", 60);
                cam.enabled = false; var ct = cam.transform; ct.position = new Vector3(-150, 75, 60); ct.LookAt(new Vector3(70, 5, -130)); yield return Bild("park");
                ct.position = new Vector3(120, 13, -40); ct.LookAt(new Vector3(60, 11, -160)); yield return Bild("schanzen"); int i = track.N * 2 / 5; ct.position = track.center[i] + Vector3.up * 3; ct.LookAt(track.center[i + 25] + Vector3.up); yield return Bild("huegel");
                ct.position = track.center[i] + Vector3.up * 40 + track.right[i] * 50; ct.LookAt(track.center[i + 50]); yield return Bild("oben"); cam.enabled = true;
                me.ai.active = autopilot = false; testDrive = true; { var c = me.car; var q = Quaternion.Euler(0, -90, 0); var o = new Vector3(205, TrackBuilder.ParkHoehe + 0.4f, -150); c.ResetState(); c.rb.position = o; c.rb.rotation = q; c.transform.SetPositionAndRotation(o, q); c.Anrollen(q * Vector3.forward * 27); cam.Snap(); }
                yield return new WaitForSeconds(3f); yield return Bild("sprung", 1); testDrive = false; menuOpen = true; page = Page.Main; scroll = Vector2.zero; yield return Bild("menuefrei"); Time.timeScale = 1; menuOpen = false;
            }
            selfTest = true; cam.mode = altC; trackIdx = altT; mode = 0; multi = false; Application.logMessageReceived -= cb; L($"  Bilder: {fehler} Fehlermeldungen"); done(fehler == 0);
        }
    }
}
