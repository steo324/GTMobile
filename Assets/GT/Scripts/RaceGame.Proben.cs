using System.Collections;
using UnityEngine;

namespace GT
{
    /// <summary>Selbsttests "-part boden" (freie Fahrt: ueberall fahrbar, nirgends durchfallen) und "-part schleuder" (versetzte Unfaelle: Restenergie).</summary>
    public partial class RaceGame
    {
        static void Setz(RaceCar c, Vector3 p, Quaternion q, Vector3 v) { c.ResetState(); c.rb.position = p; c.rb.rotation = q; c.transform.SetPositionAndRotation(p, q); if (c.damage) c.damage.Repair(); c.inputLocked = false; c.automatic = true; c.steerIn = c.throttleIn = c.brakeIn = 0; c.Anrollen(v); }

        IEnumerator BodenTest(System.Action<bool> done)
        {
            mode = 2; freiKarte = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-stadt") >= 0 ? 1 : System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-highway") >= 0 ? 2 : 0; verkehrZahl = 0; mapMin = mapMax = Vector2.zero; autopilot = false; BuildSession(); yield return new WaitForSeconds(0.5f);
            testDrive = true; me.ai.active = false; const int Maske = ~(1 << 2); var ter = track.root.GetComponentInChildren<Terrain>(); var tp = ter.transform.position; var ts = ter.terrainData.size;
            float H(float x, float z) => ter.SampleHeight(new Vector3(x, 0, z)) + tp.y;
            int n = 0, loch = 0, steil = 0; float maxSteil = 0; Vector3 wo = default;
            for (float x = tp.x + 2; x < tp.x + ts.x - 2; x += 9) for (float z = tp.z + 2; z < tp.z + ts.z - 2; z += 9)
                {
                    n++; if (!Physics.Raycast(new Vector3(x, tp.y + ts.y + 50, z), Vector3.down, out var h, ts.y + 200, Maske)) { loch++; continue; }
                    float s = Vector3.Angle(h.normal, Vector3.up); if (s > 40 && h.collider is TerrainCollider) steil++; if (s > maxSteil && h.collider is TerrainCollider) { maxSteil = s; wo = h.point; }
                }
            L($"  Karte {ts.x:0} x {ts.z:0} m, {n} Stellen geprueft: {loch} ohne Boden, {steil} steiler als 40 Grad (groesste {maxSteil:0} Grad bei {wo.x:0}/{wo.z:0})"); bool ok = loch == 0;
            // kreuz und quer fahren, springen, landen: nie unter den Boden
            var rnd = new System.Random(5); float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble(); var c = me.car; int durch = 0, fest = 0; float tiefst = 0, weg = 0; const int Zahl = 70;
            for (int k = 0; k < Zahl; k++)
            {
                float x = R(tp.x + 30, tp.x + ts.x - 30), z = R(tp.z + 30, tp.z + ts.z - 30), v = 20 + 8 * (k % 6), fall = k % 3 == 0 ? 12 : 0.6f; var q = Quaternion.Euler(k % 7 == 0 ? 30 : 0, R(0, 360), 0);
                if (!Physics.Raycast(new Vector3(x, tp.y + ts.y + 50, z), Vector3.down, out var h, ts.y + 200, Maske)) continue;
                Setz(c, h.point + Vector3.up * fall, q, q * Vector3.forward * v + Vector3.down * (k % 3 == 0 ? 22 : 0)); me.idx = track.Nearest(h.point, -1); float t0 = Time.time, unten = 0; int r0 = me.ai.resets; Vector3 alt = c.transform.position; float strecke = 0;
                while (Time.time - t0 < 3.5f)
                {
                    c.throttleIn = 1; c.steerIn = Mathf.Sin(Time.time * 2 + k) * 0.3f; yield return null; var p = c.transform.position; if ((p - alt).sqrMagnitude < 400) strecke += (p - alt).magnitude; alt = p;
                    if (p.x > tp.x && p.x < tp.x + ts.x && p.z > tp.z && p.z < tp.z + ts.z) unten = Mathf.Max(unten, H(p.x, p.z) - p.y); else unten = Mathf.Max(unten, tp.y - p.y);
                }
                tiefst = Mathf.Max(tiefst, unten); weg += strecke;
                if (unten > 1.5f) { durch++; L($"      DURCH bei {x:0}/{z:0}, Tempo {v * 3.6f:0}, {unten:0.0} m unter dem Gelaende"); } else if (strecke < 12 && me.ai.resets == r0) { fest++; L($"      kommt kaum voran bei {x:0}/{z:0}: {strecke:0} m, Schaden {(c.damage ? c.damage.total * 100 : 0):0} % {(c.damage ? c.damage.grund : "")}, naechster Baum {Baumabstand(c.transform.position):0.0} m, Raeder am Boden {System.Linq.Enumerable.Count(c.wheels, w => w.grounded)}, aufrecht {c.transform.up.y:0.00}"); }
            }
            L($"  {Zahl} Fahrten im Gelaende: {durch} durchgefallen, {fest} festgefahren, tiefster Stand {tiefst:0.0} m unter dem Gelaende, {weg / Zahl:0} m je Fahrt, Sicherheitsnetz {gehoben}x"); ok &= durch == 0 && gehoben == 0;
            // ueber den Rand hinaus
            for (int k = 0; k < 4; k++)
            {
                var m = new Vector3(tp.x + ts.x / 2, 0, tp.z + ts.z / 2); var d = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }[k]; var p = m + d * (ts.x / 2 - 130); p.y = H(p.x, p.z) + 0.6f; Setz(c, p, Quaternion.LookRotation(d), d * 60); float t0 = Time.time, tief = 0; int r0 = me.ai.resets;
                while (Time.time - t0 < 9) { c.throttleIn = 1; yield return null; var o = c.transform.position; tief = Mathf.Max(tief, H(Mathf.Clamp(o.x, tp.x, tp.x + ts.x), Mathf.Clamp(o.z, tp.z, tp.z + ts.z)) - o.y); }
                bool gut = tief < 1.5f; ok &= gut; L($"  Rand {k}: {(me.ai.resets > r0 ? "zurueck auf die Strasse" : "faehrt noch")}, tiefster Stand {tief:0.0} m unter dem Gelaende {(gut ? "ok" : "DURCH")}");
            }
            testDrive = false; mode = 0; done(ok);
        }

        float Baumabstand(Vector3 p) { float d = 999; if (staemme != null) foreach (var s in staemme) if (s && s.gameObject.activeSelf) { var o = s.transform.position - p; o.y = 0; d = Mathf.Min(d, o.magnitude - s.radius); } return d; }

        IEnumerator SchleuderTest(System.Action<bool> done)
        {
            mode = 1; autopilot = false; testDrive = true; opponents = 0; BuildSession(); state = State.None; me.ai.active = false; CarDamage.Level = 2; bool ok = true;
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube); pad.transform.position = new Vector3(0, -600, 0); pad.transform.localScale = new Vector3(4000, 1, 4000); pad.AddComponent<SurfaceTag>().type = SurfaceType.Tarmac; Surfaces.ClearCache();
            var c = me.car; var o = new Vector3(0, -599.05f, 0); float E(RaceCar r) => 0.5f * r.rb.mass * r.rb.linearVelocity.sqrMagnitude + 0.5f * Vector3.Scale(r.rb.inertiaTensor, Vector3.Scale(r.transform.InverseTransformDirection(r.rb.angularVelocity), r.transform.InverseTransformDirection(r.rb.angularVelocity))).magnitude;
            // Name, Tempo, Tempo des anderen (negativ = entgegen), seitlicher Versatz (+ = Hindernis rechts), Auto statt Mauer
            foreach (var (name, kmh, kmh2, x, auto) in new[] { ("Mauerende rechts 100", 100f, 0f, 1f, false), ("Mauerende links 100", 100f, 0f, -1f, false), ("Mauer frontal 100", 100f, 0f, 0f, false), ("Gegenverkehr rechts 80/80", 80f, -80f, 1.1f, true), ("Gegenverkehr frontal 80/80", 80f, -80f, 0f, true), ("Auffahren rechts 120/50", 120f, 50f, 1.1f, true) })
            {
                GameObject wand = null; RaceCar b = null; float v = kmh / 3.6f, v2 = kmh2 / 3.6f;
                if (auto) { b = CarSpawner.Build("Tuner", 3, "Ziel", true); Setz(b, o + new Vector3(x, 0, 24 + (v2 < 0 ? 16 : 0)), Quaternion.Euler(0, v2 < 0 ? 180 : 0, 0), Vector3.forward * v2); b.gear = 0; b.automatic = false; }
                else { wand = GameObject.CreatePrimitive(PrimitiveType.Cube); wand.transform.localScale = new Vector3(x == 0 ? 30 : 6, 1.6f, 6); wand.transform.position = o + new Vector3(x == 0 ? 0 : Mathf.Sign(x) * 3.25f, 0.4f, 27); }
                Physics.SyncTransforms(); Setz(c, o, Quaternion.identity, Vector3.forward * v); c.gear = 0; c.automatic = false;
                float e0 = E(c) + (b ? E(b) : 0), t0 = Time.time, tHit = -1, dreh = 0, gier = 0, e1 = 0, vNach = 0, gierB = 0; Vector3 ort = o; var fr = c.transform.forward; Vector3 vs = default;
                while (Time.time - t0 < 6 && (tHit < 0 || Time.time - tHit < 3))
                {
                    yield return null; if (tHit < 0 && c.damage.maxHit > 1) { tHit = Time.time; ort = c.transform.position; }
                    if (tHit < 0) continue;
                    var f = Vector3.ProjectOnPlane(c.transform.forward, Vector3.up); dreh += Vector3.SignedAngle(fr, f, Vector3.up); fr = f; gier = Mathf.Max(gier, Mathf.Abs(c.rb.angularVelocity.y)); if (b) gierB = Mathf.Max(gierB, Mathf.Abs(b.rb.angularVelocity.y));
                    if (Time.time - tHit > 0.15f && e1 == 0) { e1 = E(c) + (b ? E(b) : 0); vNach = c.speedKmh; vs = c.rb.linearVelocity * 3.6f; }
                }
                var w = c.transform.position - ort; bool versetzt = x != 0; bool gut = e1 < e0 * 1.0f && c.transform.position.y > -601 && c.transform.position.y < -590 && (!versetzt || (kmh2 > 0 ? gier > 1.5f || Mathf.Abs(dreh) > 60 /* Auffahren: schwaecherer Stoss, das Auto bricht aus (lange Autos drehen langsamer, aber genauso weit) */ : Mathf.Abs(dreh) > 60 && w.magnitude > 4));
                ok &= gut; L($"  {name}: gleich danach {vNach:0} km/h (quer {vs.x:0}, laengs {vs.z:0}), Drehrate {gier:0.0} rad/s, dreht sich um {dreh:0} Grad, rutscht {w.magnitude:0.0} m (quer {w.x:0.0}, laengs {w.z:0.0}), Energie {e1 / e0 * 100:0} %, Schaden {c.damage.total * 100:0} %, {c.damage.grund}{(b ? $"; anderer dreht {gierB:0.0} rad/s, {b.speedKmh:0} km/h" : "")} {(gut ? "ok" : "FEHLER")}");
                if (wand) Destroy(wand); if (b) Destroy(b.gameObject); c.damage.Repair(); yield return null; yield return null;
            }
            Destroy(pad); testDrive = false; mode = 0; done(ok);
        }
    }
}
