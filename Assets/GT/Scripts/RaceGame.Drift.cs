using System.Collections;
using UnityEngine;

namespace GT
{
    /// <summary>Selbsttest "-part drift": Drift-Taste mit jedem Antrieb und jeder Klasse, dazu die Lage der Touch-Felder.</summary>
    public partial class RaceGame
    {
        bool FelderTest()
        {
            bool ok = true; int n = 0; var i = input; var alt = (i.ctrl, i.showShift, i.driftTaste, i.groesse);
            foreach (var ct in new[] { RaceInput.Ctrl.Neigen, RaceInput.Ctrl.Tasten }) foreach (bool sch in new[] { false, true }) foreach (bool dr in new[] { false, true })
                foreach (float k in new[] { 0.8f, 1f, 1.2f }) foreach (float w in new[] { 1440f, 1728f, 1920f, 2280f, 2520f })
                {
                    i.ctrl = ct; i.showShift = sch; i.driftTaste = dr; i.groesse = k; n++;
                    var tacho = new Rect(w / 2 - TachoB / 2, 1080 - TachoH - 16, TachoB, TachoH); var bild = new Rect(0, 0, w, 1080);
                    for (int a = 1; a < RaceInput.Zonen; a++)
                    {
                        var ra = i.ZoneRaw((RaceInput.Zone)a, w); if (ra.width <= 0) continue;
                        bool gut = ra.x >= 0 && ra.y >= 0 && ra.xMax <= w && ra.yMax <= 1080 && ra.height >= 90 && ra.width >= 100;
                        for (int b = a + 1; b < RaceInput.Zonen; b++) { var rb = i.ZoneRaw((RaceInput.Zone)b, w); if (rb.width > 0 && ra.Overlaps(rb)) gut = false; }
                        if (w >= 1728 && k <= 1.01f && ra.Overlaps(tacho)) gut = false;
                        if (!gut) { ok = false; L($"  Feld {(RaceInput.Zone)a} liegt falsch: {ct}, Schalten {sch}, Drift {dr}, Groesse {k}, Breite {w}: {ra}"); }
                    }
                }
            (i.ctrl, i.showShift, i.driftTaste, i.groesse) = alt; L($"  Touch-Felder: {n} Anordnungen {(ok ? "OK" : "FEHLER")}"); return ok;
        }

        /// <summary>"-part effekte" (mit Fenster): Drift am Tag und bei Nacht mit Qualm, Spuren, Lichtfaeden und Funken als Bilder.</summary>
        IEnumerator EffektBilder(System.Action<bool> done)
        {
            bool ok = true; string dir = System.IO.Path.Combine(Application.dataPath, "..", "shots"); System.IO.Directory.CreateDirectory(dir); void T(string n, bool b, string s) { ok &= b; L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); }
            T("GPU-Teilchen", Teilchen.Geht, SystemInfo.graphicsDeviceName); int fehler = 0; Application.LogCallback cb = (m, s, t) => { if ((t == LogType.Error || t == LogType.Exception) && fehler++ < 5) L("    Meldung: " + m); }; Application.logMessageReceived += cb;
            foreach (bool n in new[] { false, true })
            {
                nacht = n; mode = 2; freiKarte = 0; verkehrZahl = 0; mapMin = mapMax = Vector2.zero; autopilot = false; BuildSession(); testDrive = true; me.ai.active = false; var c = me.car; cam.mode = CarCamera.Mode.Verfolger; selfTest = false; menuOpen = false; int g0 = Teilchen.Gesamt, s0 = Teilchen.SpurGesamt, f0 = Lichtfaden.Aktiv;
                Setz(c, new Vector3(-60, TrackBuilder.ParkHoehe + 0.4f, -120), Quaternion.Euler(0, 90, 0), Vector3.right * 24); cam.Snap(); float t0 = Time.time; int bild = 0;
                while (Time.time - t0 < 7f)
                {
                    float t = Time.time - t0; bool dr = t > 0.5f && t < 5f; c.driftIn = dr ? 1 : 0; c.steerIn = dr ? (t < 3.2f ? 0.7f : -0.7f) : 0; c.throttleIn = t < 5 ? 0.7f : 0; c.brakeIn = t > 5.4f ? 1 : 0; yield return null;
                    if (bild < 3 && t > new[] { 2.2f, 4.6f, 6.2f }[bild]) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"fx_{(n ? "nacht" : "tag")}{bild++}.png")); yield return null; }
                }
                Vector3 p = c.transform.position; for (int i = 0; i < 25; i++) { CrashFx.Hit(c.damage, p + c.transform.forward * 2.2f, -c.transform.forward, 14, Color.red); CrashFx.Flamme(p + Vector3.up, Vector3.zero); CrashFx.Smoke(p + Vector3.up, Vector3.zero, true); yield return null; if (i == 12) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"fx_{(n ? "nacht" : "tag")}3.png")); yield return null; } }
                cam.enabled = false; cam.transform.position = p + new Vector3(0, 28, -14); cam.transform.LookAt(p + Vector3.left * 6); for (int i = 0; i < 4; i++) yield return null; ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"fx_{(n ? "nacht" : "tag")}4.png")); yield return null; yield return null; cam.enabled = true;
                selfTest = true; T(n ? "Nacht" : "Tag", Teilchen.Gesamt - g0 > 300 && Teilchen.SpurGesamt - s0 > 60 && (!n || Lichtfaden.Aktiv > f0), $"{Teilchen.Gesamt - g0} Teilchen, {Teilchen.SpurGesamt - s0} Spurstuecke, Lichtfaeden in {Lichtfaden.Aktiv - f0} Bildern");
            }
            Application.logMessageReceived -= cb; T("Meldungen", fehler == 0, fehler + " Fehler"); testDrive = false; nacht = false; mode = 0; done(ok);
        }

        IEnumerator DriftTest(System.Action<bool> done)
        {
            bool ok = FelderTest(); mode = 1; autopilot = false; testDrive = true; opponents = 0; string altAuto = carId; bool altSim = simcade;
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube); pad.transform.position = new Vector3(0, -600, 0); pad.transform.localScale = new Vector3(6000, 1, 6000); pad.AddComponent<SurfaceTag>().type = SurfaceType.Tarmac;
            foreach (bool sim in new[] { true, false }) foreach (var s in CarSpecs.All)
            {
                if (!sim && System.Array.IndexOf(new[] { "Kompakt", "Drift", "Isar", "Phoenix" }, s.id) < 0) continue;
                simcade = sim; carId = s.id; BuildSession(); state = State.None; me.ai.active = false; ApplyCarSettings(); var c = me.car; yield return null;
                Setz(c, new Vector3(0, -599.05f, 0), Quaternion.identity, Vector3.forward * 24); c.inputLocked = false; c.automatic = true;
                float t0 = Time.time, max = 0, summe = 0, v1 = 0, spaet = 0, dreh = 0; int n = 0; var fr = Vector3.forward;
                while (Time.time - t0 < 6.5f)
                {
                    float t = Time.time - t0; bool an = t > 0.3f && t < 4f; c.driftIn = an ? 1 : 0; c.steerIn = t < 0.3f ? 0 : t < 4f ? 0.7f : 0; c.throttleIn = t < 4 ? 0.7f : 0.3f; c.brakeIn = 0; yield return null;
                    float w = Mathf.Abs(c.Schwimmwinkel); max = Mathf.Max(max, w); if (t > 1.8f && t < 4f) { summe += w; n++; v1 = c.speedKmh; } if (t > 5.6f) spaet = Mathf.Max(spaet, w);
                    if (t < 4) { var f = Vector3.ProjectOnPlane(c.transform.forward, Vector3.up); dreh += Vector3.SignedAngle(fr, f, Vector3.up); fr = f; }
                }
                float mittel = summe / Mathf.Max(1, n); bool gut = mittel > 20 && max < 75 && spaet < 9 && v1 > 28 && dreh > 45 && c.transform.up.y > 0.9f; ok &= gut;
                L($"  {(gut ? "OK    " : "FEHLER")} {s.id,-12} {(sim ? "Simcade" : "Simulation")} {s.DriveName}: Winkel {mittel:0} Grad (hoechstens {max:0}), am Ende {v1:0} km/h, Kurve {dreh:0} Grad, nach dem Loslassen {spaet:0.0} Grad");
            }
            Destroy(pad); simcade = altSim; carId = altAuto; testDrive = false; mode = 0; done(ok);
        }
    }
}
