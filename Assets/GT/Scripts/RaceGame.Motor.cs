using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    public partial class RaceGame
    {
        /// <summary>"-part zaun": Bilder vom Fangzaun beider Ovale und Autos, die hineinfliegen.</summary>
        IEnumerator ZaunBilder(System.Action<bool> done)
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "..", "shots"); System.IO.Directory.CreateDirectory(dir); bool ok = true;
            Vector3 Vor(int j) => (track.center[track.Wrap(j + 1)] - track.center[j]).normalized;
            foreach (int tr in new[] { 5, 6 })
            {
                trackIdx = tr; mode = 1; opponents = 0; autopilot = false; testDrive = true; BuildSession(); state = State.None; me.ai.active = false; var c = me.car; c.inputLocked = false; cam.mode = CarCamera.Mode.Verfolger; cam.Snap();
                for (int f = 0; f < 20; f++) yield return null;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"zaun{tr}a.png")); yield return null; cam.enabled = false; var ct = cam.transform; int side = track.def.oval < 0 ? 1 : 0, i = track.N / 5; float sg = side == 0 ? -1 : 1;
                Vector3 mauer = track.center[i] + track.right[i] * sg * track.wall[side][i]; ct.position = mauer - track.right[i] * sg * 7 + Vector3.up * 2.2f; ct.LookAt(mauer + Vor(i) * 14 + Vector3.up * 2.2f); for (int f = 0; f < 10; f++) yield return null;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"zaun{tr}b.png")); yield return null;
                // an der Mauer entlang: Vollgas, leicht gegen die Wand gelenkt
                {
                    i = track.N / 12; CarDamage.Level = 2; if (c.damage) c.damage.Repair(); c.ResetState(); var p = track.Punkt(i, sg * (track.wall[side][i] - 1.25f)) + Vector3.up * 0.4f; var q = Quaternion.LookRotation(Vor(i), track.Up(i));
                    c.rb.position = p; c.rb.rotation = q; c.transform.SetPositionAndRotation(p, q); c.automatic = true; c.gear = 4; c.Anrollen(Vor(i) * 50); me.lapInvalid = false; cam.enabled = true; cam.Snap();
                    float t0 = Time.time, nah = 0, alle = 0, fern = 0, vEnde = 0, vMin = 999; int n = i, rasen = 0; bool foto = false;
                    while (Time.time - t0 < 10)
                    {
                        c.throttleIn = 1; c.brakeIn = 0; c.steerIn = sg * 0.06f; yield return null; n = track.Nearest(c.transform.position, n); float ab = track.wall[side][n] - track.Lateral(c.transform.position, n) * sg;
                        alle++; if (ab < 1.6f) nah++; fern = Mathf.Max(fern, ab); vEnde = c.speedKmh; vMin = Mathf.Min(vMin, vEnde); foreach (var w in c.wheels) if (w.grounded && w.surface != SurfaceType.Tarmac) rasen++;
                        if (!foto && Time.time - t0 > 4) { foto = true; ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"zaun{tr}d.png")); }
                    }
                    bool gut = nah / alle > 0.8f && rasen == 0 && vMin > 100 && !c.kaputt && !me.lapInvalid; ok &= gut;
                    L($"  Wandfahrt {track.def.id}: {nah / alle * 100:0} % der Zeit an der Mauer, weitester Abstand {fern:0.0} m, langsamstes Tempo {vMin:0}, am Ende {vEnde:0} km/h, Raeder neben Asphalt {rasen}, Schaden {(c.damage ? c.damage.total * 100 : 0):0} %, ungueltig {me.lapInvalid} {(gut ? "ok" : "FEHLER")}"); cam.enabled = false; c.throttleIn = c.steerIn = 0;
                }
                // fliegendes Auto: Netz muss es auffangen
                for (int k = 0; k < 6; k++)
                {
                    i = track.N * (k + 1) / 7; mauer = track.center[i] + track.right[i] * sg * track.wall[side][i]; if (c.damage) c.damage.Repair(); c.ResetState();
                    float v = 20 + k * 7; var p = mauer - track.right[i] * sg * 5 + Vector3.up * 3.2f; var q = Quaternion.LookRotation(Vor(i)); c.rb.position = p; c.rb.rotation = q; c.transform.SetPositionAndRotation(p, q);
                    c.rb.linearVelocity = Vor(i) * 55 + track.right[i] * sg * v; float weit = -99; float t0 = Time.time; int n = i;
                    while (Time.time - t0 < 3f)
                    {
                        n = track.Nearest(c.transform.position, n); weit = Mathf.Max(weit, track.Lateral(c.transform.position, n) * sg - track.wall[side][n]);
                        if (k == 2 && Time.time - t0 > 0.45f && Time.time - t0 < 0.45f + Time.deltaTime) { ct.position = c.transform.position - track.right[i] * sg * 9 + Vor(i) * 6 + Vector3.up; ct.LookAt(c.transform.position); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"zaun{tr}c.png")); }
                        yield return null;
                    }
                    bool gut = weit < 0.5f; ok &= gut; L($"  Fangzaun {track.def.id}: Auto fliegt mit {v * 3.6f:0} km/h quer hinein, Mitte höchstens {weit:0.0} m hinter der Mauer {(gut ? "ok" : "DURCH")}");
                }
                cam.enabled = true;
            }
            done(ok);
        }

        /// <summary>"-part motor": alle Autos ohne Hauben von vorn oben und hinten oben (shots/motor_v.png, motor_h.png); prueft, dass jedes einen Motor hat.</summary>
        IEnumerator MotorBilder(System.Action<bool> done)
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "..", "shots"); System.IO.Directory.CreateDirectory(dir);
            if (!studio) BuildStudio();
            const int W = 480, H = 330, S = 5; var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; bool ok = true;
            for (int seite = 0; seite < 3; seite++)       // 2: von der Seite ohne Tueren, Kotfluegel und Scheiben
                for (int teil = 0; teil < 2; teil++)
                {
                    int n = (CarSpecs.All.Length + 1) / 2, von = teil * n, bis = Mathf.Min(CarSpecs.All.Length, von + n), ze = (n + S - 1) / S;
                    var t = new Texture2D(W * S, H * ze, TextureFormat.RGB24, false);
                    for (int i = von; i < bis; i++)
                    {
                        ShowInStudio(CarSpecs.All[i].id, 0); RenderStudio(rt, 35f);
                        var m = studioCar.GetComponentInChildren<CarModel>();
                        foreach (var p in m.pieces) if (p.name.StartsWith("Haube") || p.name.StartsWith("Klappe") || seite == 2 && p.name.StartsWith("Tuer")) p.t.gameObject.SetActive(false);
                        var kf = m.transform.Find("Karosserie").GetComponent<MeshFilter>(); var orig = kf.sharedMesh; var netz = Instantiate(orig); var weg = new BitArray[orig.subMeshCount]; for (int s = 0; s < weg.Length; s++) weg[s] = new BitArray((int)orig.GetIndexCount(s) / 3);
                        foreach (var z in m.zonen) if (seite == 2 || z.name[0] == '+' || z.name.StartsWith("Haube") || z.name.StartsWith("Motor")) foreach (int e in z.tris) weg[e >> CarModel.Bit][(e & ((1 << CarModel.Bit) - 1)) / 3] = true;
                        for (int s = 0; s < weg.Length; s++) CarModel.Ausschneiden(netz, orig, s, weg[s]); kf.sharedMesh = netz; m.ZeigeRohbau(seite == 2, seite == 2);
                        if (seite == 0 && !m.motorDa && CarSpecs.All[i].id != "Maunz") { ok = false; L($"  {CarSpecs.All[i].id}: kein Motor"); }
                        if (seite == 0) L($"  {CarSpecs.All[i].id,-11} {m.pieces.Length + System.Array.FindAll(m.zonen, z => z.name[0] != '+').Length + 4} Teile (mit Raedern): {string.Join(" ", System.Array.ConvertAll(m.zonen, z => z.name))}");
                        float vz = seite == 1 ? -1 : 1; var c = studioCam.transform; var o = m.transform;
                        c.position = o.TransformPoint(new Vector3(1.6f, 2.9f, vz * (m.body.extents.z + 2.2f))); c.LookAt(o.TransformPoint(new Vector3(0, 0.45f, vz * 1.05f)));
                        if (seite == 2) { c.position = o.TransformPoint(new Vector3(4.6f, 1.7f, 2.4f)); c.LookAt(o.TransformPoint(new Vector3(0, 0.5f, 0.1f))); }
                        float fov = studioCam.fieldOfView; studioCam.fieldOfView = 34; studio.SetActive(true); studioCam.Render(); studio.SetActive(false); studioCam.fieldOfView = fov;
                        RenderTexture.active = rt; int k = i - von; t.ReadPixels(new Rect(0, 0, W, H), W * (k % S), H * (ze - 1 - k / S)); RenderTexture.active = null;
                    }
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"motor_{"vhs"[seite]}{teil}.png"), t.EncodeToPNG()); Destroy(t); yield return null;
                }
            studioCam.targetTexture = null; rt.Release(); if (studioCar) DestroyImmediate(studioCar); studioKey = "";
            done(ok);
        }
    }
}
