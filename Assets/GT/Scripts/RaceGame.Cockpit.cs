using System.Collections;
using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>Test der Cockpits mit Fenster ("-selftest -part cockpit -cars A,B [-nacht]"): faehrt jedes Auto an, vergleicht Zeiger und Lenkrad mit den Fahrdaten, Bilder shots/ck_*.png.</summary>
    public partial class RaceGame
    {
        /// <summary>In der Cockpitsicht zeigen die Instrumente des Autos Tempo, Gang und Drehzahl; der eingeblendete Tacho entfaellt.</summary>
        bool InstrumenteSichtbar => cam && cam.mode == CarCamera.Mode.Cockpit && Cockpit.Aktiv && Cockpit.Aktiv.Lesbar;

        void CockpitDaten()
        {
            if (me == null || track == null) return; bool racing = state != State.Countdown && me.lap >= 1 && !me.finished;
            Cockpit.Zeiten = new Vector3(racing ? Time.time - me.lapStart : 0, me.bestLap, me.lastLap); Cockpit.Platz = new Vector4(Mathf.Max(1, me.pos), racers.Count, Mathf.Max(1, me.lap), mode == 0 ? laps : 0);
        }

        IEnumerator CockpitTest(string[] args, System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool b, string s) { L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); ok &= b; }
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "shots"); Directory.CreateDirectory(dir); bool dunkel = System.Array.IndexOf(args, "-nacht") >= 0;
            foreach (var id in (Arg(args, "-cars") ?? carId).Split(','))
            {
                carId = CarSpecs.Get(id).id; nacht = dunkel; trackIdx = 0; mode = 0; opponents = 1; laps = 3; gridChoice = 1; livery = 0; mapMin = mapMax = Vector2.zero; menuOpen = false; BuildSession(); selfTest = false;
                cam.mode = CarCamera.Mode.Cockpit; cam.enabled = true; cam.Snap(); autopilot = true; while (state == State.Countdown) yield return null; autopilotApply();
                yield return new WaitForSeconds(dunkel ? 5f : 7f); var c = Cockpit.Aktiv; var a = me.car;
                if (!c || c.car != a) { T(id, false, "kein Cockpit"); continue; }
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"ck_{id}{(dunkel ? "_n" : "")}.png")); yield return null; yield return null;
                float schlimm = 0; string wo = ""; float gelenkt = 0;
                for (float t0 = Time.time; Time.time - t0 < 2.5f;)
                {
                    yield return Application.isBatchMode ? null : new WaitForEndOfFrame(); gelenkt = Mathf.Max(gelenkt, c.LenkWinkel);
                    foreach (var z in c.zeiger)
                    {
                        if (z.art > 3) continue; float soll = z.art == 2 ? Mathf.Abs(a.speedKmh) / c.tempoMax : a.rpm / 1000 / c.drehMax; float w = Vector3.SignedAngle(Vector3.up, Quaternion.Inverse(z.null0) * z.t.localRotation * Vector3.up, Vector3.forward);
                        float ist = (135 - Mathf.Repeat(w + 180, 360) + 180) / 270; if (z.art == 2 && Mathf.Abs(ist - soll) > schlimm) { schlimm = Mathf.Abs(ist - soll); wo = $"Zeiger {ist * c.tempoMax:0} km/h bei {a.speedKmh:0}"; }
                    }
                }
                T(id, (c.zeiger.Count >= 2 || c.displays >= 1) && schlimm < 0.04f && a.speedKmh > 15, $"{c.displays} Displays, {c.zeiger.Count} Zeiger, {a.speedKmh:0} km/h, Gang {a.gear}, groesste Abweichung {schlimm * 100:0.0} % {wo}, Lenkrad bis {gelenkt:0} Grad");
            }
            autopilot = false; done(ok);
        }
    }
}
