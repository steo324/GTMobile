using System.Collections;
using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>Schadensanzeige im Rennen und Crashtests ("-selftest -part crash", Bilder: "-screenshots -crash -car Id").</summary>
    public partial class RaceGame
    {
        /// <summary>Auto von oben (Bug rechts), Zonen von gruen bis rot.</summary>
        void DamageHud(Rect r)
        {
            var d = me.car.damage;
            if (!d || CarDamage.Level == 0 || d.lattice == null || d.total < 0.005f) return;
            Feld(r);
            Color C(float v) => v < 0.03f ? new Color(0.75f, 0.78f, 0.8f, 0.5f) : Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.12f, 0.08f), v * 1.3f);
            float x = r.x + 40, y = r.y + 14, w = 160, h = 66;
            Fill(new Rect(x + 34, y + 14, w - 68, h - 28), C(d.top));
            Fill(new Rect(x + w - 30, y + 4, 30, h - 8), C(d.front));
            Fill(new Rect(x, y + 4, 30, h - 8), C(d.rear));
            Fill(new Rect(x + 34, y, w - 68, 11), C(d.left));
            Fill(new Rect(x + 34, y + h - 11, w - 68, 11), C(d.right));
            Shadow(new Rect(r.x, r.yMax - 42, r.width, 34), d.kaputt ? "TOTALSCHADEN" : $"Schaden {d.total * 100:0} %" + (d.Lost > 0 ? $" · {d.Lost} ab" : ""), Stil(small, TextAnchor.MiddleCenter));
        }

        /// <summary>Gitter einmal leer rechnen, damit der erste Unfall nicht ruckelt.</summary>
        static bool warmed;
        static void WarmUpDamage()
        {
            if (warmed) return;
            warmed = true;
            using var l = new DamageLattice(new Bounds(Vector3.up, new Vector3(2, 1.3f, 4.4f)));
            l.Hit(new Vector3(0, 1, 2), Vector3.back, 0.1f, 6f);
            l.Step(0.008f);
        }

        IEnumerator CrashTest(string shots, System.Action<bool> done)
        {
            bool ok = true;
            mode = 1; autopilot = false; testDrive = true; opponents = 0;
            BuildSession();
            state = State.None; me.ai.active = false;
            CarDamage.Level = 3;
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.transform.position = new Vector3(0, -600, 0); pad.transform.localScale = new Vector3(4000, 1, 4000);
            pad.AddComponent<SurfaceTag>().type = SurfaceType.Tarmac;
            pad.GetComponent<Renderer>().sharedMaterial = Mats.Paint(new Color(0.3f, 0.3f, 0.32f), 0.1f);
            Surfaces.ClearCache();
            var car = me.car; var dm = car.damage;
            Vector3 origin = new Vector3(0, -599.5f + 0.45f, 0);

            void Put(RaceCar c, Vector3 p, float yaw, Vector3 vel)
            {
                var q = Quaternion.Euler(0, yaw, 0);
                c.rb.position = p; c.rb.rotation = q; c.transform.SetPositionAndRotation(p, q);
                c.ResetState(); c.inputLocked = false; c.automatic = false; c.gear = 0;
                c.steerIn = c.brakeIn = c.throttleIn = 0;
                c.rb.linearVelocity = vel;
                foreach (var w in c.wheels) w.omega = vel.magnitude / c.wheelRadius;
            }

            // Name, Winkel zur Wand (90 = frontal), Tempo, Versatz der Wand; -1 = anderes Auto
            var cases = new (string name, float angle, float kmh, int kind)[]
            {
                ("Rempler frontal 15", 90, 15, 0), ("Wand frontal 50", 90, 50, 0), ("Wand frontal 120", 90, 120, 0), ("Wand schraeg 45 Grad 80", 45, 80, 0),
                ("Leitplanke 6 Grad 150", 6, 150, 0), ("Wand schraeg 30 Grad 70", 30, 70, 0), ("Pfosten 60", 90, 60, 1), ("Auto in die Seite 60", 90, 60, 2), ("Heck gegen Wand 50", 90, -50, 0),
                ("Mast seitlich 50", 90, 50, 3), ("Mast seitlich 150", 90, 150, 3), ("Wand frontal 260", 90, 260, 0)
            };
            float frontal50 = 0, frontal15 = 0;
            foreach (var cs in cases)
            {
                dm.Repair();
                dm.Measure(out float s0, out _, out float k0);
                if (s0 > 1e-4f || k0 > 0) { ok = false; L($"  Reparatur unvollstaendig: {s0:0.0000} m, Kratzer {k0:0.000}"); }
                CarDamage.msSolve = CarDamage.msSkin = CarDamage.msTex = 0;
                float v = cs.kmh / 3.6f, a = cs.angle * Mathf.Deg2Rad;
                GameObject wall = null; RaceCar other = null;
                Vector3 start = origin;
                if (cs.kind == 2)
                {
                    other = CarSpawner.Build(carId == "Kompakt" ? "Tuner" : "Kompakt", 3, "Ziel", true);
                    Put(other, origin + new Vector3(0, 0, 9), 90, Vector3.zero);
                }
                else
                {
                    wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.GetComponent<Renderer>().sharedMaterial = Mats.Paint(new Color(0.75f, 0.75f, 0.72f), 0.1f);
                    if (cs.kind == 3) { wall.transform.localScale = new Vector3(0.45f, 3.5f, 0.45f); wall.transform.position = origin + new Vector3(0, 1.4f, 9); }
                    else if (cs.kind == 1) { wall.transform.localScale = new Vector3(0.35f, 2.5f, 0.35f); wall.transform.position = origin + new Vector3(0.35f, 1f, 9); }
                    else
                    {
                        // Wandflaeche geht durch den Punkt vor dem Auto, gedreht um den Aufprallwinkel
                        wall.transform.rotation = Quaternion.Euler(0, 90 - cs.angle, 0);
                        wall.transform.localScale = new Vector3(120, 1.2f, 1);
                        wall.transform.position = origin + new Vector3(0, 0.15f, cs.kmh < 0 ? -9 : cs.angle < 20 ? 16 : 9) + wall.transform.forward * (cs.kmh < 0 ? -0.5f : 0.5f);
                    }
                }
                Physics.SyncTransforms();
                Put(car, cs.kind == 3 ? start + new Vector3(-0.1f, 0, 5.2f) : start, cs.kind == 3 ? 90 : 0, Vector3.forward * v); bool hart = cs.kmh >= 150 && cs.angle > 20; if (cs.kind == 3) foreach (var w in car.wheels) w.omega = 0;
                Vector3 up0 = car.transform.up;
                float maxLoss = 0, tEnd = Time.time + (cs.angle < 20 ? 2.2f : 1.8f) + 9f / Mathf.Abs(v);
                bool shotMid = false, spur = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spur") >= 0;
                cam.enabled = shots == null;
                while (Time.time < tEnd)
                {
                    maxLoss = Mathf.Max(maxLoss, dm.maxHit); if (spur && cs.angle == 30) L($"    {Time.time - tEnd:0.00} up {car.transform.up.y:0.00} rechts {car.transform.right.y:0.00} y {car.transform.position.y - origin.y:0.00} v {car.rb.linearVelocity} w {car.transform.InverseTransformDirection(car.rb.angularVelocity)} Raeder {string.Join("/", System.Array.ConvertAll(car.wheels, w => w.grounded ? $"{w.fz:0}" : "-"))}");
                    if (spur && car.rb.linearVelocity.y > 1.5f) L("      Nah: " + string.Join(", ", System.Array.ConvertAll(Physics.OverlapBox(car.rb.worldCenterOfMass, new Vector3(1.1f, 0.7f, 2.9f), car.transform.rotation, ~0, QueryTriggerInteraction.Ignore), q => $"{q.transform.root.name}/{q.name}")));
                    if (shots != null)
                    {
                        var ct = cam.transform; var t = car.transform;
                        float side = cs.angle < 20 ? 1 : -1;
                        ct.position = t.position + t.right * side * 3.6f + t.forward * (cs.kmh < 0 ? -4.2f : cs.angle < 20 ? -1f : 4.0f) + Vector3.up * 1.7f;
                        if (cs.angle >= 20 && cs.kmh > 0) ct.position -= t.forward * 1.6f;
                        ct.LookAt(t.position + Vector3.up * 0.35f + t.forward * (cs.kmh < 0 ? -1f : cs.angle < 20 ? 0f : 1f));
                    }
                    if (shots != null && !shotMid && dm.maxHit > 0 && lastCrashDelay(ref crashDelay))
                    { shotMid = true; ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"crash_{carId}_{System.Array.IndexOf(cases, cs)}a.png")); }
                    yield return null;
                }
                crashDelay = 0;
                dm.Measure(out float skin, out float cabin, out float scr);
                float speedAfter = car.speedKmh;
                bool bad = skin > (hart ? 1.5f : 0.95f) || cabin > (hart ? 0.3f : 0.12f) || float.IsNaN(skin) || !hart && car.transform.up.y < 0.7f || car.transform.position.y < -600.5f;
                if (cs.kmh > 15 && cs.angle > 20 && (maxLoss > 6 ? dm.total < 0.02f : skin < 0.01f)) bad = true;                  // schwerer Aufprall muss sichtbar sein
                if (cs.angle < 20 && scr < 0.001f) bad = true;                                    // Schrammen muss kratzen
                if (cs.name.StartsWith("Rempler")) { frontal15 = dm.front; if (skin > 0.2f) bad = true; }
                if (cs.name == "Wand frontal 50") frontal50 = dm.front;
                if (cs.name == "Wand frontal 120" && !(dm.front >= frontal50 - 0.02f /* kurze Autos sind schon bei 50 km/h ganz gestaucht */ && frontal50 > frontal15)) bad = true;
                if (other && other.damage.total < 0.02f) bad = true;
                string lost = dm.LostNames;
                if (cs.name == "Wand frontal 120" && dm.Has("StossV") && !dm.IsOff("StossV")) bad = true;
                if (cs.name.StartsWith("Rempler") && dm.Lost > 0) bad = true;
                // Totalschaden: harter Aufprall ja, Rempler und Schrammen nein; danach darf Vollgas das Auto nicht mehr bewegen
                if (cs.name == "Wand frontal 120" && !dm.kaputt || (cs.kmh == 15 || cs.angle < 20) && dm.kaputt) { bad = true; lost += " TOTALSCHADEN FALSCH"; }
                if (cs.name == "Wand frontal 120" && dm.IsOff("GlasV") == false && dm.Has("GlasV")) { bad = true; lost += " SCHEIBE HEIL"; }
                if (dm.gebrochen != (hart && CarDamage.Durchreissen)) { bad = true; lost += hart ? " NICHT DURCHGERISSEN" : " ZU FRUEH DURCHGERISSEN"; }
                if (hart && !dm.kaputt) { bad = true; lost += " FAEHRT NACH EXTREMEM AUFPRALL WEITER"; }
                if (dm.gebrochen) lost += dm.haelfte ? $" | Haelften {(dm.haelfte.GetComponent<Rigidbody>().worldCenterOfMass - car.rb.worldCenterOfMass).magnitude:0.0} m auseinander, Schnitt {CarDamage.msBruch:0} ms, nebenher {CarDamage.msSchnitt:0} ms" : " HAELFTE FEHLT";
                lost += $" | platt {dm.Platte}, Felge {dm.Felgenschlag:0.00}, Rahmen {dm.lattice.Verzogen * 100:0} cm";
                if (dm.kaputt) lost += $" | Totalschaden ({dm.grund})";
                if (dm.kaputt && cs.kmh == 120)
                {
                    float tf = Time.time + 1.5f; car.rb.linearVelocity = Vector3.zero; car.gear = 1; car.automatic = true; while (Time.time < tf) { car.throttleIn = 1; yield return null; }
                    car.throttleIn = 0; if (car.speedKmh > 5) { bad = true; lost += $" FAEHRT NOCH {car.speedKmh:0} km/h"; }
                }
                if (!hart && car.transform.up.y < 0.7f) lost += $" GEKIPPT {car.transform.up.y:0.00}";
                if (!dm.DebrisOk(-599.5f)) { bad = true; lost += " TEIL VERSCHWUNDEN"; }
                if (bad) ok = false;
                L($"  Crash {carId} {cs.name}: Stoss {maxLoss:0.0} m/s, Blech max {skin * 100:0} cm, Zelle {cabin * 100:0.0} cm, Kratzer {scr * 100:0.0} %, vorn {dm.front:0.00} hinten {dm.rear:0.00} links {dm.left:0.00} rechts {dm.right:0.00} oben {dm.top:0.00} gesamt {dm.total * 100:0} %{(other ? $", Gegner {other.damage.total * 100:0} %" : "")}, Leistung {car.dmgPower * 100:0} %, Spur {car.wheels[0].toe:0.0}/{car.wheels[1].toe:0.0} Grad, danach {speedAfter:0} km/h, ab: {lost}, Rechenzeit Gitter {CarDamage.msSolve:0.00} Blech {CarDamage.msSkin:0.0} Karte {CarDamage.msTex:0.0} ms{(bad ? "  -> FEHLER" : "")}");
                if (shots != null)
                {
                    if (wall) wall.SetActive(false);
                    car.rb.isKinematic = true;
                    for (int k = 0; k < 2; k++)
                    {
                        var t = car.transform; var ct = cam.transform;
                        float sgn = dm.left > dm.right ? -1 : 1; if (dm.gebrochen && dm.haelfte) { var o1 = car.rb.worldCenterOfMass; var o2 = dm.haelfte.GetComponent<Rigidbody>().worldCenterOfMass; dm.haelfte.GetComponent<Rigidbody>().isKinematic = true; var mi = (o1 + o2) / 2; var quer = Vector3.Cross(Vector3.up, (o1 - o2).normalized); ct.position = k == 0 ? mi + quer * Mathf.Clamp((o1 - o2).magnitude, 5.5f, 14) + Vector3.up * 2.2f : car.transform.TransformPoint(new Vector3(1.6f, 1.3f, dm.schnitt - 2.6f)); ct.LookAt(k == 0 ? mi : car.transform.TransformPoint(new Vector3(0, 0.45f, dm.schnitt))); for (int f = 0; f < 3; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"crash_{carId}_{System.Array.IndexOf(cases, cs)}{(k == 0 ? "b" : "c")}.png")); yield return null; if (k == 1) dm.haelfte.GetComponent<Rigidbody>().isKinematic = false; continue; }
                        Vector3 dir = (cs.kmh < 0 ? -t.forward * 4f : t.forward * (cs.angle < 20 ? 1.2f : 4f)) + t.right * (k == 0 ? sgn : -sgn) * 3.4f;
                        ct.position = t.position + dir + Vector3.up * 1.5f; ct.LookAt(t.position + Vector3.up * 0.3f + t.forward * (cs.kmh < 0 ? -0.6f : 0.6f));
                        for (int f = 0; f < 3; f++) yield return null;
                        ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"crash_{carId}_{System.Array.IndexOf(cases, cs)}{(k == 0 ? "b" : "c")}.png")); yield return null;
                    }
                    car.rb.isKinematic = false;
                }
                if (wall) Destroy(wall);
                if (other) Destroy(other.gameObject);
                yield return null;
            }
            dm.Repair();
            {   // repariert faehrt es wieder
                Put(car, origin, 0, Vector3.zero); car.gear = 1; car.automatic = true; float tf = Time.time + 2.5f; while (Time.time < tf) { car.throttleIn = 1; yield return null; }
                car.throttleIn = 0; bool gut = !dm.kaputt && dm.RaederAb == 0 && car.speedKmh > 20; ok &= gut; L($"  {carId}: {dm.Abreissbar} Teile koennen abfallen, dazu 4 Raeder; nach der Reparatur {car.speedKmh:0} km/h {(gut ? "ok" : "FEHLER")}");
            }
            if (!dm.NetzeGanz() || dm.gebrochen || dm.haelfte) { ok = false; L("  Reparatur: Netze nach dem Durchreissen unvollstaendig"); }
            if (dm.Lost > 0) { ok = false; L("  Teile nach Reparatur noch ab"); }
            if (dm.PaintedParts == 0) { ok = false; L("  Lack ohne Schadens-Shader"); }
            Destroy(pad);
            done(ok);
        }

        float crashDelay;
        bool lastCrashDelay(ref float t) { t += Time.deltaTime; return t > 0.12f; }
    }
}
