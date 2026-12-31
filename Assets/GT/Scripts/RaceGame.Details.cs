using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GT
{
    public partial class RaceGame
    {
        /// <summary>"-part details -track N" oder "-karte 0|1" (Fenster): nichts vom Streckenrand ragt in die Fahrbahn, Bilder, Bildzeit, Netzgroesse.</summary>
        IEnumerator DetailTest(string[] args, System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool b, string s) { L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); ok &= b; } string dir = Path.Combine(Application.dataPath, "..", "shots"); Directory.CreateDirectory(dir); int karte = int.TryParse(Arg(args, "-karte"), out int fk) ? fk : -1; trackIdx = int.TryParse(Arg(args, "-track"), out int ti) ? ti : 0;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Grafik.Auto = false; if (karte >= 0) freiKarte = karte; mode = karte >= 0 ? 2 : 0; opponents = 9; mapMin = mapMax = Vector2.zero; autopilot = true; float bau = Time.realtimeSinceStartup; BuildSession(); bau = Time.realtimeSinceStartup - bau; yield return new WaitForSeconds(0.5f);
            string id = karte >= 0 ? "k" + karte : Tracks.All[trackIdx].id; int ecken = 0, netze = 0, innen = 0; var liste = new HashSet<string> { "Streckenrand", "Zuschauer", "Strassenmoebel", "Fussgaenger", "Ballons", "Strommasten" };
            // Ecken der neuen Netze duerfen nicht im Raum ueber der Fahrbahn liegen (bis 4,2 m hoch); Bruecken liegen darueber
            foreach (var mf in track.root.GetComponentsInChildren<MeshFilter>())
            {
                if (!liste.Contains(mf.name)) continue; netze++; var v = mf.sharedMesh.vertices; ecken += v.Length; if (karte == 1) continue;
                for (int k = 0; k < v.Length; k += 3) { var p = v[k]; if (TrackBuilder.Abstand(track, p, out int bei) > track.halfWidth + 0.5f) continue; float y = p.y - track.center[bei].y; if (y > -0.05f && y < 4.2f) { innen++; if (innen < 4) L($"      {mf.name} ragt bei {bei * track.spacing:0} m in die Fahrbahn: {p}, {y:0.0} m hoch"); } }
            }
            var ku = track.root.GetComponentInChildren<Kulisse>(); T("Kulisse", karte >= 0 || ku && ku.Anzahl > 0, ku ? $"{ku.Anzahl} Tonquellen" : "keine"); T("Fahrbahn frei", innen == 0, $"{innen} Ecken; {netze} Netze, {ecken / 1000}k Ecken, {TrackBuilder.zuschauer} Zuschauer, {TrackBuilder.banden} Banden, Aufbau {bau:0.0} s");
            int zu = 0; for (int i = 0; i < track.N; i += 2) for (int s = -1; s <= 1; s += karte == 1 ? 2 : 1) { var o = track.Punkt(i, s * (track.halfWidth - 1)); if (Physics.Raycast(o + Vector3.up * 3, Vector3.down, out var h, 8, ~(1 << 2)) && h.point.y - o.y > 0.35f) zu++; } T("Nichts im Weg", zu == 0, zu + " Stellen");
            selfTest = false; menuOpen = false; IEnumerator Bild(string n) { for (int f = 0; f < 14; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"d_{id}_{n}.png")); yield return null; yield return null; }
            cam.enabled = false; var ct = cam.transform; void Stell(int i, float lat, float hoch, int ziel, float zlat, float zh) { ct.position = track.Punkt(i, lat) + Vector3.up * hoch; ct.LookAt(track.Punkt(ziel, zlat) + Vector3.up * zh); }
            if (karte < 0)
            {
                float ps = track.def.pitSide > 0 ? 1 : -1; Stell(-45, 0, 2.2f, 5, 0, 4); yield return Bild("start"); Stell(-22, -ps * 4, 3, -4, ps * 26, 3); yield return Bild("boxen"); Stell(-30, ps * 4, 3, -14, -ps * 22, 4); yield return Bild("tribuene"); Stell(-70, -ps * 60, 38, 10, ps * 15, 0); yield return Bild("oben");
                int m = 120; for (int i = 120; i < track.N - 100; i++) if (track.lineSpeed[i] < track.lineSpeed[m]) m = i; Stell(m - 30, 0, 2.4f, m + 10, 0, 2); yield return Bild("kurve"); Stell(track.N * 2 / 5, 0, 2.2f, track.N * 2 / 5 + 40, 0, 2.5f); yield return Bild("fahrt"); Stell(track.N * 2 / 5, -70, 45, track.N * 2 / 5 + 60, 20, 0); yield return Bild("weit"); Stell(track.N * 7 / 10, 0, 2.2f, track.N * 7 / 10 + 40, 0, 2.5f); yield return Bild("fahrt2");
            }
            else if (karte == 0) foreach (var (n, an) in new[] { ("dorf", 0.205f), ("dorf2", 0.615f), ("land", 0.4f), ("kurve", 0.8f), ("hof", 0.5f) }) { int i = (int)(an * track.N); Stell(i, 2, 2, i + 30, 2, 3); yield return Bild(n); Stell(i, -45, 32, i + 40, 20, 0); yield return Bild(n + "_oben"); }
            else foreach (var (n, i, j, dx) in new[] { ("ecke", 2, 2, 0f), ("strasse", 4, 1, 12f), ("park", 3, 2, 5f) }) { var b = Stadtplan.Block(i, j); ct.position = new Vector3(b.xMin - 5, Stadtplan.H + 2.2f, b.yMin - 5 + dx); ct.LookAt(new Vector3(b.xMin + 1, Stadtplan.H + 1.5f, b.yMax)); yield return Bild(n); ct.position = new Vector3(b.xMin + 10 + dx, Stadtplan.H + 1.9f, b.yMin - 7); ct.LookAt(new Vector3(b.xMin + 25 + dx, Stadtplan.H + 1.2f, b.yMin)); yield return Bild(n + "_nah"); }
            // Bildzeit am Start mit und ohne die neuen Netze
            if (karte < 0) Stell(-45, 0, 2.2f, 5, 0, 4); var neu = new List<GameObject>(); foreach (var mf in track.root.GetComponentsInChildren<MeshFilter>()) if (liste.Contains(mf.name)) neu.Add(mf.gameObject); float[] ms = new float[2]; for (int z = 0; z < 2; z++) { foreach (var g in neu) g.SetActive(z == 0); for (int f = 0; f < 20; f++) yield return null; float t0 = Time.realtimeSinceStartup; int nn = 0; while (Time.realtimeSinceStartup - t0 < 1.5f) { nn++; yield return null; } ms[z] = (Time.realtimeSinceStartup - t0) * 1000 / nn; }
            L($"    Bildzeit {ms[0]:0.0} ms, ohne die neuen Netze {ms[1]:0.0} ms"); selfTest = true; mode = 0; freiKarte = 0; done(ok);
        }
    }
}
