using System.Collections;
using UnityEngine;

namespace GT
{
    /// <summary>Menueseite "Kamera und Sitzposition" mit Live-Vorschau und Test ("-selftest -part kamera").</summary>
    public partial class RaceGame
    {
        Rect camArea;

        void KameraPage()
        {
            Title("Kamera");
            GUILayout.Label("Rechts neben diesem Fenster wischen: umsehen. Zwei Finger: zoomen.", small);
            string[] names = { "Verfolger", "Weit", "Motorhaube", "Cockpit", "Stoßstange" };
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int i = row * 3; i < Mathf.Min(5, row * 3 + 3); i++)
                    if (GUILayout.Toggle((int)cam.mode == i, names[i], btn) && (int)cam.mode != i) cam.Set((CarCamera.Mode)i);
                GUILayout.EndHorizontal();
            }
            float Line(string text, float v, float min, float max)
            {
                GUILayout.Label(text, label);
                v = GUILayout.HorizontalSlider(v, min, max, sliderStyle, thumbStyle);
                GUILayout.Space(34);
                return v;
            }
            GUILayout.Space(6);
            if (cam.mode == CarCamera.Mode.Cockpit)
            {
                float real = cam.Eye().y;
                cam.seatUp = Mathf.Round(Line($"Sitzhöhe: {cam.seatUp * 100:+0;-0;0} cm", cam.seatUp, -0.15f, 0.2f) * 100) / 100f;
                cam.seatFwd = Mathf.Round(Line($"Sitz vor/zurück: {cam.seatFwd * 100:+0;-0;0} cm", cam.seatFwd, -0.2f, 0.2f) * 100) / 100f;
                var m = me.car.GetComponentInChildren<CarModel>();
                if (m && real < m.eye.y + cam.seatUp - 0.005f) GUILayout.Label("Höher geht es in diesem Auto nicht, da ist das Dach.", small);
            }
            else if (cam.Orbit) cam.zoom = Mathf.Round(Line($"Abstand: {cam.zoom * 100:0} %", cam.zoom, 0.6f, 2.2f) * 20) / 20f;
            cam.fov = Mathf.Round(Line($"Sichtfeld: {cam.fov:0}°", cam.fov, 45, 95));
            cam.aktion = Mathf.Round(Line($"Kamerawackeln und Fliehkraft: {cam.aktion * 100:0} %", cam.aktion, 0, 1) * 10) / 10f;
            cam.autoReturn = Toggle(cam.autoReturn, "Beim Fahren von selbst zurückschwenken");
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Standard", btn)) cam.Defaults();
            GUILayout.EndHorizontal();
            if (GUI.changed) cam.Save();
        }

        IEnumerator CameraTest(System.Action<bool> done)
        {
            bool ok = true;
            void T(string n, bool good, string info = "") { L($"  Kamera {n}: {(good ? "OK" : "FEHLER")} {info}"); ok &= good; }
            mode = 1; testDrive = true;
            foreach (var s in CarSpecs.All)
            {
                carId = s.id; BuildSession(); yield return null;
                var m = me.car.GetComponentInChildren<CarModel>();
                bool good = m.roof.Length == 5; float low = 9, high = 0;
                foreach (float f in new[] { -0.2f, -0.1f, 0f, 0.07f, 0.2f })
                    foreach (float u in new[] { -0.15f, 0f, 0.2f })
                    {
                        cam.seatFwd = f; cam.seatUp = u; float y = cam.Eye().y;
                        low = Mathf.Min(low, y); high = Mathf.Max(high, y);
                        if (y > m.RoofAt(f) - 0.05f && y > m.eye.y - 0.099f) good = false;
                    }
                cam.seatFwd = cam.seatUp = 0;
                T($"Sitz {s.id}", good && Mathf.Abs(cam.Eye().y - m.eye.y) < 0.041f, $"Auge {cam.Eye().y:0.00} m, einstellbar {low:0.00}-{high:0.00}, Dach {m.RoofAt(0):0.00}");
            }
            // Autos nur fuer den Spieler tauchen bei keinem Gegner auf, egal welches Auto er selbst faehrt
            {
                bool m0 = multi; multi = false; int ki = 0, falsch = 0, ich = 0; foreach (var s in CarSpecs.All) { carId = s.id; foreach (var p in Aufstellung(61, null)) if (p.ich) ich += p.auto == s.id ? 1 : 0; else { ki++; if (CarSpecs.Get(p.auto).nurSpieler) falsch++; } }
                multi = m0; T("Nur fuer Spieler", falsch == 0 && ich == CarSpecs.All.Length, $"{ki} Gegner geprueft, {falsch} falsch");
            }
            // Curb: rattert, wackelt und loest die Vibration aus; auf Asphalt ist wieder Ruhe
            {
                int k = 0, seite = 0; for (int i = 0; i < track.N; i++) for (int s = 0; s < 2; s++) { bool gut = true; for (int o = 0; o < 6; o++) gut &= track.kerb[s][track.Wrap(i + o)]; if (gut && Mathf.Abs(track.Delta(0, i)) > 60) { k = i; seite = s; } }
                var c = me.car; var alt = c.inputLocked; Vector3 f = track.Forward(k), p = track.center[k] + track.right[k] * ((seite == 0 ? -1 : 1) * (track.halfWidth + 0.65f - Mathf.Abs(me.car.wheels[1].mount.x))) + Vector3.up * 0.2f; var q = Quaternion.LookRotation(f);
                c.rb.position = p; c.rb.rotation = q; c.transform.SetPositionAndRotation(p, q); c.ResetState(); c.inputLocked = false; me.car.throttleIn = 0.3f; me.car.steerIn = 0; c.rb.linearVelocity = f * 25; gefuehl.maxCurb = 0; int b0 = gefuehl.Befehle; float wk = 0, fz = 0; bool lief = false; float t0 = Time.time; menuOpen = false;
                while (Time.time - t0 < 0.5f) { yield return null; wk = Mathf.Max(wk, cam.wackeln); lief |= gefuehl.Laeuft; foreach (var w in c.wheels) fz = Mathf.Max(fz, w.fz); }
                T("Curb spuerbar", gefuehl.maxCurb > 0.4f && wk > 0.3f && lief && gefuehl.Befehle > b0, $"Staerke {gefuehl.maxCurb:0.00}, Wackeln {wk:0.00}, {gefuehl.Befehle - b0} Vibrationsbefehle, groesste Radlast {fz / 1000:0.0} kN");
                PlaceGrid(); for (int i = 0; i < 90; i++) yield return null;
                T("Ruhe auf Asphalt", gefuehl.curb < 0.01f && !gefuehl.Laeuft, $"Curb {gefuehl.curb:0.00}");
            }
            // Wischen, Grenzen, Rueckschwenken
            foreach (CarCamera.Mode md in System.Enum.GetValues(typeof(CarCamera.Mode)))
            {
                cam.mode = md; cam.Snap(); cam.autoReturn = true;
                cam.Look(new Vector2(0.3f, 0), 1, true, 0.02f);
                T($"{md} drehen", Mathf.Abs(cam.yaw - 51f) < 0.1f);
                me.car.rb.linearVelocity = Vector3.zero;
                for (int i = 0; i < 200; i++) cam.Look(Vector2.zero, 1, false, 0.02f);
                T($"{md} bleibt im Stand", Mathf.Abs(cam.yaw - 51f) < 0.1f);
                me.car.rb.linearVelocity = me.car.transform.forward * 30f;
                for (int i = 0; i < 40; i++) cam.Look(Vector2.zero, 1, true, 0.02f);
                T($"{md} bleibt, solange der Finger liegt", Mathf.Abs(cam.yaw - 51f) < 0.1f);
                for (int i = 0; i < 250; i++) cam.Look(Vector2.zero, 1, false, 0.02f);
                T($"{md} schwenkt beim Fahren zurueck", cam.yaw == 0 && cam.pitch == 0);
                for (int i = 0; i < 50; i++) cam.Look(new Vector2(0.1f, -0.2f), 1, true, 0.02f);
                T($"{md} Grenzen", Mathf.Abs(cam.yaw) <= 180 && cam.pitch <= 55);
                yield return null; yield return null;
                var p = cam.transform.position - me.car.transform.position;
                T($"{md} Lage", p.magnitude < 25f && p.y > 0.2f, $"{p.magnitude:0.0} m");
            }
            cam.Snap(); cam.Defaults();
            done(ok);
        }
    }
}
