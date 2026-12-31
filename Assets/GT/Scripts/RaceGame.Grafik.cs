using System.Collections;
using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>Grafiktest mit Fenster ("-selftest -part grafik"): je Strecke Kennzahlen, Bilder und Bildzeit je Grafikstufe.</summary>
    public partial class RaceGame
    {
        Material kontaktMat; Mesh kontaktNetz; readonly Matrix4x4[] kontaktM = new Matrix4x4[32];

        /// <summary>Weicher Schatten unter jedem Auto: liegt auf der Ebene der Radaufstandspunkte.</summary>
        void LateUpdate()
        {
            if (replay != null) ReplayKamera();
            if (!Landschaft.Moeglich || track == null || !Camera.main) return;
            if (!kontaktMat)
            {
                var r = Resources.Load<Material>("ShaderRefs/Kontakt"); if (!r) return;
                kontaktMat = new Material(r) { enableInstancing = true };
                kontaktNetz = new Mesh { vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 2, 1, 0, 3, 2 } };
            }
            int n = 0; var cp = Camera.main.transform.position; var b = new Bounds(cp, Vector3.one);
            foreach (var x in racers)
            {
                var w = x.car ? x.car.wheels : null; if (w == null || w.Length < 4 || n >= kontaktM.Length || (x.car.transform.position - cp).sqrMagnitude > 14400) continue;
                if (!w[0].grounded || !w[1].grounded || !w[2].grounded || !w[3].grounded) continue;
                Vector3 v = (w[0].contact + w[1].contact) * 0.5f, h = (w[2].contact + w[3].contact) * 0.5f, l = v - h, q = w[1].contact - w[0].contact;
                var up = Vector3.Cross(l, q).normalized; if (up.y < 0.5f) continue;
                kontaktM[n++] = Matrix4x4.TRS((v + h) * 0.5f + up * 0.02f, Quaternion.LookRotation(l, up), new Vector3(q.magnitude + 0.95f, 1, l.magnitude + 2.3f)); b.Encapsulate(x.car.transform.position);
            }
            if (n > 0) Graphics.RenderMeshInstanced(new RenderParams(kontaktMat) { worldBounds = b }, kontaktNetz, 0, kontaktM, n);
        }

        IEnumerator GrafikTest(string[] args, System.Action<bool> done)
        {
            bool spiegelAn = QualitySettings.realtimeReflectionProbes; L($"  {(spiegelAn ? "OK    " : "FEHLER")} Spiegelungen: Unity-Stufe {QualitySettings.names[QualitySettings.GetQualityLevel()]}, Echtzeit {(spiegelAn ? "an" : "aus")}");
            bool ok = spiegelAn; int fehler = 0; float wolkenStart = Landschaft.Moeglich ? umwelt.WolkenAnteil() : 0;
            void T(string n, bool good, string info) { L($"  Grafik {n}: {(good ? "OK" : "FEHLER")} {info}"); ok &= good; }
            Application.LogCallback cb = (m, s, t) => { if ((t == LogType.Error || t == LogType.Exception) && fehler++ < 5) L("    Meldung: " + m); };
            Application.logMessageReceived += cb;
            if (!Landschaft.Moeglich) { L("  Grafiktest braucht ein Fenster (ohne -nographics)"); done(false); yield break; }
            string dir = Path.Combine(Application.dataPath, "..", "shots"); Directory.CreateDirectory(dir);
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Time.captureDeltaTime = 0;
            int nur = int.TryParse(Arg(args, "-track"), out int nt) ? nt : -1; int gewollt = Grafik.Stufe;
            for (int ti = 0; ti < Tracks.All.Length; ti++)
            {
                if (nur >= 0 && ti != nur) continue;
                trackIdx = ti; mode = 0; opponents = 5; mapMin = mapMax = Vector2.zero; Grafik.Setzen(gewollt, false);
                BuildSession();
                string id = Tracks.All[ti].id;
                var l = Landschaft.Aktuell; string info = l.Pruefen(out bool gut); T(Tracks.All[ti].name, gut, info);
                selfTest = false; menuOpen = false;
                IEnumerator Bild(string n) { for (int f = 0; f < 25; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"g_{id}_{n}.png")); yield return null; yield return null; }
                cam.mode = CarCamera.Mode.Verfolger; cam.enabled = true; cam.Snap(); yield return Bild("start");
                cam.enabled = false; var ct = cam.transform;
                int[] orte = { track.N / 5, track.N * 2 / 5, track.N * 3 / 5 };
                for (int k = 0; k < orte.Length; k++)
                {
                    int i = orte[k]; ct.position = track.center[i] + Vector3.up * (k == 1 ? 1.1f : 2.2f) + track.right[i] * (k == 1 ? track.halfWidth + 3f : 0); ct.LookAt(track.center[track.Wrap(i + 22)] + Vector3.up * 1.5f);
                    yield return Bild("ort" + k);
                }
                ct.position = track.center[orte[0]] + Vector3.up * 45 + track.right[orte[0]] * 60; ct.LookAt(track.center[track.Wrap(orte[0] + 60)]); yield return Bild("oben");
                ct.position = track.center[orte[2]] + Vector3.up * 3; ct.rotation = Quaternion.Euler(-24, 200, 0); yield return Bild("himmel");
                // Gegenlicht: mit und ohne volumetrisches Licht
                int gl = 0; float best = -9; for (int i = 0; i < track.N; i += 5) { var r = track.center[track.Wrap(i + 20)] - track.center[i]; var so = new Vector3(Umwelt.ZurSonne.x, 0, Umwelt.ZurSonne.z).normalized; float w = l.Wald(track.center[i] + so * 32) + l.Wald(track.center[i] + so * 45) + 0.5f * Vector3.Dot(r.normalized, so); if (w > best) { best = w; gl = i; } }
                ct.position = track.center[gl] + Vector3.up * 1.6f; ct.rotation = Quaternion.LookRotation(new Vector3(Umwelt.ZurSonne.x, 0.18f, Umwelt.ZurSonne.z));
                umwelt.strahlen.an = false; yield return Bild("ohnestrahlen"); umwelt.strahlen.an = true; yield return Bild("strahlen");
                var sp = umwelt.strahlen.Spanne(); T("Lichtstrahlen", sp.x >= 0 && sp.y > 0.05f && sp.y < 5 && sp.y > sp.x * 1.15f, $"Raster {sp.x:0.000} bis {sp.y:0.000}, Sonnenkarte {umwelt.strahlen.kartenNeu}x gezeichnet");
                // Nahaufnahmen: Waldrand und Curb
                { int s = l.Wald(track.center[gl] + track.right[gl] * 40) > l.Wald(track.center[gl] - track.right[gl] * 40) ? 1 : -1; ct.position = track.center[gl] + track.right[gl] * (s * 6) + Vector3.up * 2; ct.LookAt(track.center[gl] + track.right[gl] * (s * 40) + Vector3.up * 5); yield return Bild("wald"); }
                for (int i = 20; i < track.N; i++) { int s = track.kerb[0][i] ? 0 : track.kerb[1][i] ? 1 : -1; if (s < 0 || !track.kerb[s][track.Wrap(i + 8)]) continue; float q = (s == 0 ? -1 : 1) * track.halfWidth; ct.position = track.center[i] + track.right[i] * (q * 0.62f) + Vector3.up * 1.1f; ct.LookAt(track.center[track.Wrap(i + 4)] + track.right[track.Wrap(i + 4)] * (q * 1.1f)); yield return Bild("curb"); break; }
                // Bildzeit je Stufe an derselben Stelle
                for (int s = 0; s < 4; s++)
                {
                    Grafik.Setzen(s, false); ct.position = track.center[orte[0]] + Vector3.up * 2.2f; ct.LookAt(track.center[track.Wrap(orte[0] + 22)] + Vector3.up * 1.5f);
                    for (int f = 0; f < 40; f++) yield return null;
                    float t0 = Time.realtimeSinceStartup; int n = 0; while (Time.realtimeSinceStartup - t0 < 1.5f) { n++; yield return null; }
                    L($"    {Grafik.Namen[s]}: {(Time.realtimeSinceStartup - t0) * 1000 / n:0.0} ms je Bild, {l.sichtbar} Pflanzen/Steine in {l.aufrufe} Aufrufen, {l.dreiecke / 1000}k Dreiecke");
                    { var kam = Camera.main; bool h = kam.allowHDR; float mit = 99, ohne = 99; KameraBild.Zeit(kam, 60); for (int w = 0; w < 4; w++) { kam.allowHDR = h; mit = Mathf.Min(mit, KameraBild.Zeit(kam, 40)); kam.allowHDR = false; ohne = Mathf.Min(ohne, KameraBild.Zeit(kam, 40)); } kam.allowHDR = h; L($"      ganzes Bild 2340x1080: {mit:0.00} ms{(h ? $", ohne HDR {ohne:0.00} ms" : "")}"); }
                    if (s > 0) { umwelt.strahlen.an = false; for (int f = 0; f < 10; f++) yield return null; t0 = Time.realtimeSinceStartup; n = 0; while (Time.realtimeSinceStartup - t0 < 1f) { n++; yield return null; } L($"      ohne Lichtstrahlen {(Time.realtimeSinceStartup - t0) * 1000 / n:0.0} ms"); umwelt.strahlen.an = true; yield return null; yield return null; }
                    if (ti == 0 || nur >= 0) { ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"g_{id}_stufe{s}.png")); yield return null; yield return null; }
                }
                cam.enabled = true; selfTest = true;
            }
            T("Wolken", wolkenStart > 0.03f && wolkenStart < 0.8f && umwelt.gemalt > 128, $"{wolkenStart * 100:0} % des Himmels bewoelkt, {umwelt.gemalt} Kacheln berechnet"); T("Meldungen", fehler == 0, fehler + " Fehler im Protokoll");
            Application.logMessageReceived -= cb; done(ok);
        }
    }
}
