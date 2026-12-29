using System.Collections;
using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>Nachttest mit Fenster ("-selftest -part nacht"): Lampen, Lichtkegel, kaputte Scheinwerfer, Umschalten Tag/Nacht, Bilder und Bildzeiten.</summary>
    public partial class RaceGame
    {
        IEnumerator RuecklichtBilder(string[] args, string dir)
        {
            // Nahaufnahme der Rueckleuchten: Tag aus, Tag Bremse, Nacht aus, Nacht Bremse; dazu Materialien an der Leuchte
            bool liste = System.Array.IndexOf(args, "-liste") >= 0; mode = 1; selfTest = false; menuOpen = false; cam.enabled = false;
            foreach (bool na in System.Array.IndexOf(args, "-nurnacht") >= 0 ? new[] { true } : new[] { false })
            foreach (var s in CarSpecs.All)
            {
                if (Arg(args, "-cars") != null && System.Array.IndexOf(Arg(args, "-cars").Split(','), s.id) < 0) continue;
                nacht = na; carId = s.id; livery = 0; BuildSession(); for (int f = 0; f < 6; f++) yield return null;
                var a = me.car.transform; var li = me.car.damage.lichter;
                if (System.Array.IndexOf(args, "-vorn") >= 0)
                {
                    // Scheinwerfer (Glas aus dem Netz, Bild von schraeg vorn) und gluehende Bremsscheibe
                    L($"    {s.id}: Klarglas {li.KlarDreiecke} Dreiecke{(li.KlarDreiecke == 0 ? " FEHLT" : "")}"); var br0 = me.car.GetComponent<Bremsen>(); me.car.inputLocked = true;
                    if (li.KlarDreiecke == 0) foreach (var mr in me.car.GetComponentsInChildren<MeshRenderer>()) foreach (var mm in mr.sharedMaterials) if (mm) L($"      {mr.name}: {mm.name} {mm.shader.name}");
                    cam.transform.position = a.TransformPoint(new Vector3(li.vorn.x + 0.45f, li.vorn.y + 0.28f, li.vorn.z + 1.0f)); cam.transform.LookAt(a.TransformPoint(new Vector3(li.vorn.x * 0.8f, li.vorn.y, li.vorn.z))); for (int f = 0; f < 10; f++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"sl_{s.id}_{(na ? 1 : 0)}.png")); yield return null; yield return null; var rm = me.car.GetComponentInChildren<CarModel>().wheels[1].position; rm = a.InverseTransformPoint(rm);
                    cam.transform.position = a.TransformPoint(new Vector3(rm.x + 1.15f, rm.y + 0.15f, rm.z + 0.45f)); cam.transform.LookAt(a.TransformPoint(rm)); for (int f = 0; f < 6; f++) { if (br0) for (int q = 0; q < 4; q++) br0.hitze[q] = 0.9f; yield return null; }
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"bs_{s.id}_{(na ? 1 : 0)}.png")); yield return null; yield return null; continue;
                } L($"    {s.id}: Glas {li.GlasDreiecke} Dreiecke{(li.GlasDreiecke == 0 ? " FEHLER" : "")}");
                if (liste && !na)
                {
                    var summe = new System.Collections.Generic.Dictionary<string, float>();
                    foreach (var mf in me.car.GetComponentsInChildren<MeshFilter>())
                    {
                        var ms = mf.sharedMesh; var re = mf.GetComponent<Renderer>(); if (!ms || !re || !ms.isReadable) { if (ms) L($"    {s.id}: {mf.name} nicht lesbar"); continue; }
                        var vs = ms.vertices; var mt = a.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                        for (int u = 0; u < ms.subMeshCount; u++)
                        {
                            var t = ms.GetTriangles(u); var m = re.sharedMaterials[Mathf.Min(u, re.sharedMaterials.Length - 1)]; string n = m.name + "|" + m.shader.name + "|" + (m.mainTexture ? m.mainTexture.name : "-") + "|" + ColorUtility.ToHtmlStringRGBA(m.HasProperty("_Color") ? m.color : Color.white) + "|q" + m.renderQueue;
                            for (int k = 0; k < t.Length; k += 3)
                            {
                                Vector3 p0 = mt.MultiplyPoint3x4(vs[t[k]]), p1 = mt.MultiplyPoint3x4(vs[t[k + 1]]), p2 = mt.MultiplyPoint3x4(vs[t[k + 2]]), mi = (p0 + p1 + p2) / 3, nn = Vector3.Cross(p1 - p0, p2 - p0);
                                if (nn.z > 0 || Mathf.Abs(Mathf.Abs(mi.x) - li.hinten.x) > li.massH.x || Mathf.Abs(mi.y - li.hinten.y) > li.massH.y || Mathf.Abs(mi.z - li.hinten.z) > 0.2f) continue;
                                summe.TryGetValue(n, out float w); summe[n] = w - nn.z * 0.5f;
                            }
                        }
                    }
                    float ziel = 8 * li.massH.x * li.massH.y; foreach (var kv in summe) if (kv.Value > ziel * 0.03f) L($"    {s.id}: {kv.Key} {kv.Value / ziel * 100:0} %");
                }
                foreach (int br in new[] { 0, 1 })
                {
                    me.car.inputLocked = br == 1; me.car.brakeIn = br; float ww = Mathf.Max(li.massH.x, 0.12f);
                    cam.transform.position = a.TransformPoint(new Vector3(li.hinten.x * 0.75f + 0.35f, li.hinten.y + 0.35f, li.hinten.z - 1.5f)); cam.transform.LookAt(a.TransformPoint(new Vector3(li.hinten.x * 0.55f, li.hinten.y - 0.03f, li.hinten.z)));
                    for (int f = 0; f < 12; f++) { me.car.throttleIn = 0; me.car.brakeIn = br; yield return null; }
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"rl_{s.id}_{(na ? 2 : 0) + br}.png")); yield return null; yield return null;
                }
            }
            
        }

        IEnumerator NachtTest(string[] args, System.Action<bool> done)
        {
            bool ok = true; int fehler = 0;
            void T(string n, bool good, string info) { L($"  Nacht {n}: {(good ? "OK" : "FEHLER")} {info}"); ok &= good; }
            Application.LogCallback cb = (m, s, t) => { if ((t == LogType.Error || t == LogType.Exception) && fehler++ < 5) L("    Meldung: " + m); };
            Application.logMessageReceived += cb;
            foreach (var s in CarSpecs.All) if (!Lichter.Bekannt(s.id)) T("Lampenplatz " + s.id, false, "fehlt");
            if (!Landschaft.Moeglich) { L("  Nachttest braucht ein Fenster (ohne -nographics)"); done(false); yield break; }
            string dir = Path.Combine(Application.dataPath, "..", "shots"); Directory.CreateDirectory(dir);
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Time.captureDeltaTime = 0;
            trackIdx = int.TryParse(Arg(args, "-track"), out int nt) ? nt : 0; mode = 0; opponents = 5; gridChoice = 1; mapMin = mapMax = Vector2.zero; string id = Tracks.All[trackIdx].id; int gewollt = Grafik.Stufe;
            if (System.Array.IndexOf(args, "-ruecklicht") >= 0)
            { yield return RuecklichtBilder(args, dir); done(ok); yield break; }
            if (System.Array.IndexOf(args, "-lampen") >= 0)
            {
                // jedes Auto von vorn und hinten: sitzen die Lampen richtig?
                nacht = true; mode = 1; selfTest = false; menuOpen = false; cam.enabled = false;
                foreach (var s in CarSpecs.All)
                {
                    carId = s.id; livery = 0; BuildSession(); for (int f = 0; f < 8; f++) yield return null;
                    foreach (int v in new[] { 1, -1 })
                    {
                        var a = me.car.transform; cam.transform.position = a.position + a.forward * (4.6f * v) + a.right * 2.0f + Vector3.up * 1.2f; cam.transform.LookAt(a.position + a.forward * (1.2f * v) + Vector3.up * 0.5f);
                        for (int f = 0; f < 3; f++) yield return null;
                        ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"lampen_{s.id}_{(v > 0 ? "v" : "h")}.png")); yield return null; yield return null;
                    }
                }
                menuOpen = true; Go(Page.Main); cam.enabled = true; for (int f = 0; f < 8; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, "nacht_menu.png")); yield return null;
                OpenCars(); for (int f = 0; f < 60; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, "nacht_auswahl.png")); yield return null; yield return null; done(ok); yield break;
            }
            nacht = true; BuildSession(); selfTest = false; menuOpen = false;
            var an = umwelt.GetComponent<Lichtanlage>();
            IEnumerator Bild(string n, int warte = 6) { for (int f = 0; f < warte; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"n_{id}_{n}.png")); yield return null; yield return null; }
            cam.mode = CarCamera.Mode.Verfolger; cam.enabled = true; cam.Snap(); yield return Bild("start", 30);
            T("Lampen", an.lampen >= 3 && an.masten > 0 && an.punkte > 10, $"{an.lampen} Lichtquellen, {an.masten} von {Lichtanlage.Masten.Count} Masten nah, {an.punkte} Leuchtpunkte, Mond {umwelt.sonne.intensity:0.00}");
            cam.enabled = false; var ct = cam.transform; var ich = me.car.transform;
            ct.position = track.center[track.Wrap(4)] + Vector3.up * 1.4f + track.right[0] * 5; ct.LookAt(track.center[track.Wrap(-18)] + Vector3.up * 0.6f); yield return Bild("vorn");
            ct.position = ich.position - ich.forward * 6 + ich.right * 1.5f + Vector3.up * 1.3f; ct.LookAt(ich.position + Vector3.up * 0.6f); yield return Bild("heck");
            ct.position = ich.position + ich.right * 9 + ich.forward * 5 + Vector3.up * 1.8f; ct.LookAt(ich.position + ich.forward * 5); yield return Bild("seite");
            ct.position = track.center[0] + Vector3.up * 40 + track.right[0] * 50; ct.LookAt(track.center[track.Wrap(50)]); yield return Bild("oben");
            ct.position = track.center[track.N / 3] + Vector3.up * 3; ct.rotation = Quaternion.LookRotation(Quaternion.Euler(0, 14, 0) * Umwelt.ZurSonne + Vector3.down * 0.12f); yield return Bild("himmel");
            cam.enabled = true; cam.Snap(); autopilot = true; while (state == State.Countdown) yield return null; autopilotApply();
            yield return new WaitForSeconds(7); yield return Bild("fahrt1", 1); yield return new WaitForSeconds(6); yield return Bild("fahrt2", 1);
            yield return new WaitForSeconds(5); yield return Bild("fahrt3", 1); cam.mode = CarCamera.Mode.Cockpit; yield return new WaitForSeconds(4); yield return Bild("cockpit", 1);
            // Stand im dunkelsten Streckenteil: Kegel mit und ohne Dunst, kaputte Lampe, Zeit je Stufe
            autopilot = false; me.ai.active = false; foreach (var r in racers) if (r != me) { r.ai.active = false; r.car.inputLocked = true; }
            int di = 0; float best = -1; for (int i = 0; i < track.N; i += 4) { float d = 1e9f; foreach (var m in Lichtanlage.Masten) d = Mathf.Min(d, (m.ziel - track.center[i]).magnitude); d = Mathf.Min(d, 250) + 60 * Landschaft.Aktuell.Wald(track.center[i] + track.right[i] * 25); if (d > best) { best = d; di = i; } }
            var c = me.car; c.inputLocked = true; void Stellen(RaceCar w, int i, float quer, bool um) { var p = track.center[track.Wrap(i)] + track.right[track.Wrap(i)] * quer + Vector3.up * 0.3f; var q = Quaternion.LookRotation(track.Forward(track.Wrap(i)) * (um ? -1 : 1)); w.rb.position = p; w.rb.rotation = q; w.transform.SetPositionAndRotation(p, q); w.ResetState(); }
            // fuer Tag und Nacht dieselbe Aufstellung: zwei kommen entgegen, zwei fahren voraus, einer dahinter
            void Alle() { Stellen(me.car, di, 0, false); int z = 0; foreach (var r in racers) if (r != me) { r.car.inputLocked = true; r.ai.active = false; if (z < 2) Stellen(r.car, di + 24 + 9 * z, z == 0 ? 3 : -3, true); else Stellen(r.car, z == 4 ? di - 8 : di + 4 + 3 * z, z == 2 ? -4 : 4, false); z++; } }
            Alle(); cam.mode = CarCamera.Mode.Verfolger; cam.Snap(); yield return new WaitForSeconds(1.5f);
            umwelt.strahlen.an = false; yield return Bild("ohnekegel"); umwelt.strahlen.an = true; yield return Bild("kegel"); cam.enabled = false; ich = me.car.transform; ct.position = ich.position + ich.right * 8.5f + ich.forward * 7 + Vector3.up * 1.6f; ct.LookAt(ich.position + ich.forward * 6 + Vector3.up * 0.5f); yield return Bild("kegelseite"); cam.enabled = true; cam.Snap(); yield return null;
            if (gewollt > 0) { var sp = umwelt.strahlen.Spanne(); T("Lichtkegel", sp.x >= 0 && sp.y > 0.03f && sp.y < 6 && sp.y > sp.x * 2, $"Raster {sp.x:0.000} bis {sp.y:0.000}"); }
            var li = c.damage.lichter; int v0 = an.lampen; li.Treffer(new Vector3(-li.vorn.x, li.vorn.y, li.vorn.z + 0.2f), 14); for (int f = 0; f < 3; f++) yield return null;
            T("Scheinwerfer kaputt", li.kaputtL && !li.kaputtR && li.Heile == 1, $"links {li.kaputtL}, rechts {li.kaputtR}"); yield return Bild("kaputt");
            c.damage.Repair(); T("Reparatur", li.Heile == 2, "beide wieder an");
            for (int s = 0; s < 4; s++)
            {
                Grafik.Setzen(s, false); for (int f = 0; f < 40; f++) yield return null;
                float t0 = Time.realtimeSinceStartup; int n = 0; while (Time.realtimeSinceStartup - t0 < 1.2f) { n++; yield return null; }
                float mitN = (Time.realtimeSinceStartup - t0) * 1000 / n; L($"    {Grafik.Namen[s]}: Nacht {mitN:0.0} ms je Bild, {an.lampen} Lichtquellen"); yield return Bild("stufe" + s, 1);
            }
            Grafik.Setzen(gewollt, false);
            // wieder Tag: alles muss zurueckgestellt sein
            nacht = false; BuildSession(); cam.Snap(); yield return Bild("tag", 30);
            T("wieder Tag", !Umwelt.Nacht && umwelt.sonne.intensity > 0.5f && an.lampen == 0 && an.masten == 0, $"Sonne {umwelt.sonne.intensity:0.00}, {an.lampen} Lichtquellen");
            for (int s = 0; s < 4; s++)
            {
                Grafik.Setzen(s, false); Alle(); me.car.inputLocked = true; cam.Snap(); for (int f = 0; f < 40; f++) yield return null;
                float t0 = Time.realtimeSinceStartup; int n = 0; while (Time.realtimeSinceStartup - t0 < 1f) { n++; yield return null; }
                L($"    {Grafik.Namen[s]}: Tag {(Time.realtimeSinceStartup - t0) * 1000 / n:0.0} ms je Bild");
            }
            Grafik.Setzen(gewollt, false); selfTest = true; T("Meldungen", fehler == 0, fehler + " Fehler im Protokoll"); Application.logMessageReceived -= cb; done(ok);
        }
    }
}
