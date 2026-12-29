using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GT
{
    /// <summary>Sucht Aussetzer ("-selftest -part ruckler", mit Fenster): Bildzeiten beim Fahren, in Kurven und beim Crash.</summary>
    public partial class RaceGame
    {
        IEnumerator RucklerTest(System.Action<bool> done)
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Time.captureDeltaTime = 0; Grafik.Auto = false;
            if (int.TryParse(Arg(System.Environment.GetCommandLineArgs(), "-track"), out int nt)) trackIdx = nt;
            if (int.TryParse(Arg(System.Environment.GetCommandLineArgs(), "-gegner"), out int ng)) opponents = ng; else opponents = 7;
            mode = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-frei") >= 0 ? 2 : 0; freiKarte = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-stadt") >= 0 ? 1 : 0; mapMin = mapMax = Vector2.zero; CarDamage.Level = 2;
            FahrTakt.Aus = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-einzeln") >= 0;
            BuildSession(); menuOpen = false; cam.mode = CarCamera.Mode.Verfolger; cam.enabled = true; cam.Snap();
            autopilot = true; me.ai.active = true;
            var z = new List<float>(); bool ok = true;
            Unity.Profiling.ProfilerRecorder Zaehler(string n) => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n);
            using var rufe = Zaehler("Draw Calls Count"); using var dreie = Zaehler("Triangles Count"); using var schatten = Zaehler("Shadow Casters Count"); double sRufe = 0, sDrei = 0, sSch = 0;
            IEnumerator Messen(string n, float sek, System.Action jedes = null)
            {
                z.Clear(); sRufe = sDrei = sSch = 0; Zeiten.Null(); int k0 = umwelt.strahlen ? umwelt.strahlen.kartenNeu : 0, g0 = System.GC.CollectionCount(0); float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < sek) { jedes?.Invoke(); yield return null; z.Add(Time.unscaledDeltaTime * 1000); sRufe += rufe.LastValue; sDrei += dreie.LastValue; sSch += schatten.LastValue; }
                var s = z.OrderBy(x => x).ToList(); float med = s[s.Count / 2], p99 = s[(int)(s.Count * 0.99f)], mx = s[s.Count - 1];
                L($"  {n}: Mitte {med:0.0} ms, 99 % {p99:0.0} ms, laengstes {mx:0.0} ms, {s.Count(x => x > med + 4)} von {s.Count} Bildern ueber +4 ms; Sonnenkarte {(umwelt.strahlen ? umwelt.strahlen.kartenNeu - k0 : 0)}x, GC {System.GC.CollectionCount(0) - g0}x");
                L($"    Zeichenaufrufe {sRufe / z.Count:0}, Dreiecke {sDrei / z.Count / 1e6:0.00} Mio, Schattenwerfer {sSch / z.Count:0}; ms je Sekunde: {Zeiten.Text(sek)}");
            }
            L($"  Auto {carId}, Grafik {Grafik.Namen[Grafik.Stufe]}");
            float w0 = Time.time; while (state != State.Racing && Time.time - w0 < 20) yield return null; if (frei) yield return new WaitForSeconds(2);
            yield return Messen("Anfahren und Fahren", 8);
            // Kamera dreht sich wie in einer Haarnadel
            cam.enabled = false; var ct = cam.transform;
            yield return Messen("Haarnadel (180 Grad in 3 s)", 3, () => ct.Rotate(0, 60 * Time.unscaledDeltaTime, 0, Space.World));
            cam.enabled = true;
            me.ai.active = false; autopilot = false;
            for (int k = 0; k < 3; k++)
            {
                int i = track.N * (k + 1) / 5; var c = me.car; var side = track.right[i]; Vector3 p = track.center[i] + Vector3.up * 0.5f; var q = Quaternion.LookRotation((side + track.right[i] * 0.2f).normalized);
                CarDamage.msSolve = CarDamage.msSkin = CarDamage.msTex = CarDamage.msPrep = CarDamage.msTear = 0;
                c.rb.position = p; c.rb.rotation = q; c.transform.SetPositionAndRotation(p, q); c.ResetState(); c.rb.linearVelocity = side * 38; cam.Snap();
                yield return null; yield return null;
                yield return Messen($"Crash {k + 1}", 2.5f);
                L($"    Vorbereiten {CarDamage.msPrep:0.0} ms, Blech {CarDamage.msSkin:0.0} ms ({c.damage.Verts} Punkte), Gitter {CarDamage.msSolve:0.0} ms, Kratzer {CarDamage.msTex:0.0} ms, Abreissen {CarDamage.msTear:0.0} ms, Schaden {c.damage.total * 100:0} %, ab: {c.damage.LostNames}");
                ok &= frei || c.damage.maxHit > 5;
            }
            done(ok);
        }
    }
}
