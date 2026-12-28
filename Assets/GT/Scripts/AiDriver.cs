using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// KI-Fahrer: folgt der Ideallinie (Pure Pursuit), Tempo nach dem vorab berechneten Tempoprofil,
    /// weicht langsameren Autos aus bzw. ueberholt innen/aussen, bremst hinter Autos ohne Platz ab und
    /// setzt sich zurueck, wenn er festhaengt oder auf dem Dach liegt.
    /// </summary>
    public class AiDriver : MonoBehaviour
    {
        public RaceCar car;
        public Track track;
        public float pace = 0.97f;          // Anteil des Tempoprofils
        public float basePace = 0.97f;       // Ausgangswert, nach dem Ziel wird pace gesenkt
        public float[] profile;             // Tempoprofil des eigenen Autos (sonst das der Strecke)
        float[] V => profile ?? track.lineSpeed;
        public float lineError;             // persoenliche Abweichung von der Linie (m)
        public int idx = -1;
        public bool active;
        public int resets;
        public static List<RaceCar> AllCars = new List<RaceCar>();

        float lane;                         // aktueller seitlicher Versatz zur Linie
        float stuckTimer, upsideTimer, offTimer;
        float wobblePhase;
        public System.Action<AiDriver> OnReset;

        void Start() { wobblePhase = Random.value * 100f; }

        void FixedUpdate()
        {
            if (!car || track == null) return;
            idx = track.Nearest(car.transform.position, idx, 25);
            if (!active) return;

            float dt = Time.fixedDeltaTime;
            Vector3 vel = car.rb.linearVelocity;
            float speed = vel.magnitude;
            float hw = track.halfWidth - 1.5f;

            // ---- Verkehr: Autos vor uns ----
            float wantLane = lineError * Mathf.Sin(Time.time * 0.07f + wobblePhase);
            float speedCap = float.MaxValue;
            float myLat = track.Lateral(car.transform.position, idx);
            foreach (var o in AllCars)
            {
                if (!o || o == car) continue;
                Vector3 rel = o.transform.position - car.transform.position;
                if (rel.sqrMagnitude > 60f * 60f) continue;
                int oi = track.Nearest(o.transform.position, idx, 30);
                float ahead = track.Delta(idx, oi) * track.spacing;
                if (ahead < -4f || ahead > 45f) continue;
                float oLat = track.Lateral(o.transform.position, oi);
                float lineLat = track.lineOffset[oi];
                float myPlanned = lineLat + lane;
                float latGap = oLat - myPlanned;
                float oSpeed = o.rb.linearVelocity.magnitude;
                float closing = speed - oSpeed;
                if (Mathf.Abs(latGap) < 2.4f && (closing > -0.5f || ahead < 8f))
                {
                    // Platz links/rechts vom anderen Auto?
                    float roomL = (oLat - 2.4f) - (-hw), roomR = hw - (oLat + 2.4f);
                    // Ueberholen nur auf Geraden beginnen bzw. fortsetzen, wenn schon daneben
                    bool straight = Mathf.Abs(track.lineK[idx]) < 0.004f && Mathf.Abs(track.lineK[track.Wrap(idx + 20)]) < 0.005f;
                    // langsames/stehendes Auto vor uns: auch in Kurven vorbei (sonst staut sich das ganze Feld)
                    if (ahead < 25f && Mathf.Max(roomL, roomR) > 0.2f && (straight || oSpeed < 8f || Mathf.Abs(myLat - oLat) > 1.8f))
                    {
                        // bevorzugt die Seite, auf der wir schon sind (kein Kreuzen vor dem anderen), sonst die mit mehr Platz
                        float mySide = myLat >= oLat ? 1 : -1;
                        float side = (mySide > 0 ? roomR : roomL) > 0.2f ? mySide : -mySide;
                        float targetLat = oLat + side * 2.6f;
                        wantLane = targetLat - track.lineOffset[idx];
                    }
                    // zu dicht und kein Platz: Tempo anpassen
                    float gapWant = 6f + speed * 0.15f;   // Abstand haelt mit dem Tempo mit (weniger Auffahrunfaelle in Bremszonen)
                    if (ahead > 0 && ahead < gapWant + 8f && Mathf.Abs(oLat - myLat) < 2.2f)
                        speedCap = Mathf.Min(speedCap, Mathf.Max(0f, oSpeed + (ahead - gapWant) * 0.6f));
                }
                // seitlich daneben: nicht hineinlenken
                if (ahead > -5f && ahead < 5f && Mathf.Abs(oLat - myLat) < 2.3f)
                    wantLane += Mathf.Sign(myLat - oLat) * 0.5f;
            }
            float laneMin = -hw - track.lineOffset[idx], laneMax = hw - track.lineOffset[idx];
            wantLane = Mathf.Clamp(wantLane, laneMin, laneMax);
            lane = Mathf.MoveTowards(lane, wantLane, (1.2f + speed * 0.03f) * dt);
            lane = Mathf.Clamp(lane, laneMin, laneMax);

            // ---- Lenken: Pure Pursuit auf die (versetzte) Linie ----
            float look = 7f + speed * 0.45f;
            int li = track.Wrap(idx + Mathf.RoundToInt(look / track.spacing));
            Vector3 target = track.LinePoint(li, Mathf.Clamp(lane, -hw - track.lineOffset[li], hw - track.lineOffset[li]));
            Vector3 local = car.transform.InverseTransformPoint(target);
            float d2 = Mathf.Max(1f, local.x * local.x + local.z * local.z);
            float k = 2f * local.x / d2;
            float steerDeg = Mathf.Atan(k * car.wheelbase) * Mathf.Rad2Deg;
            // Vorsteuerung Schraeglauf: Reifen brauchen bei Querbeschleunigung zusaetzlichen Einschlag (~0,22 Grad je m/s^2)
            float kAhead = 0;
            for (int s = 0; s < 6; s++) kAhead += track.lineK[track.Wrap(idx + 2 + s * Mathf.Max(1, Mathf.RoundToInt(speed * 0.05f)))];
            kAhead /= 6f;
            // Mehr Radlast (Abtrieb) = weniger Schraeglauf; Bezug ist der GT3, auf den der Wert abgestimmt ist
            float v2 = speed * speed, bankT = track.tan[track.Wrap(idx + 4)] * 9.81f;     // Steilkurve: die Neigung nimmt den Reifen Seitenkraft ab
            float stiffer = (1f + car.downforce * v2 / (car.mass * 9.81f) + Mathf.Max(0, v2 * kAhead * bankT) / (9.81f * 9.81f)) / (1f + 1.8f * v2 / (1300f * 9.81f));
            steerDeg += Mathf.Clamp((v2 * kAhead - bankT) * 0.22f / (Mathf.Max(0.5f, car.gripScale) * stiffer), -6f, 6f);
            // Querabweichung zur (versetzten) Linie direkt ausregeln
            float latErr = (track.lineOffset[idx] + lane) - track.Lateral(car.transform.position, idx);
            steerDeg += Mathf.Clamp(latErr * 0.45f, -4f, 4f);
            // Gegenlenken bei Uebersteuern
            Vector3 lv = car.transform.InverseTransformDirection(vel);
            float beta = speed > 5f ? Mathf.Atan2(lv.x, Mathf.Max(1f, lv.z)) * Mathf.Rad2Deg : 0;
            steerDeg += beta * 0.6f;
            car.steerIn = Mathf.Clamp(steerDeg / car.maxSteerDeg, -1f, 1f);

            // ---- Tempo ----
            int ahead2 = track.Wrap(idx + Mathf.RoundToInt((2f + speed * 0.2f) / track.spacing));
            float vt = Mathf.Min(V[idx], V[ahead2]) * pace;
            // abseits der Linie langsamer (engerer Radius)
            vt *= 1f - Mathf.Clamp01(Mathf.Abs(lane) / 6f) * 0.08f;
            vt = Mathf.Min(vt, speedCap);
            // ausser Kontrolle: Gas weg
            if (Mathf.Abs(beta) > 12f) vt = Mathf.Min(vt, speed * 0.9f);
            // Untersteuern: Auto liegt kurvenaussen neben der Linie -> Tempo raus, bis die Vorderreifen wieder fassen
            float outside = Mathf.Abs(kAhead) > 0.0015f ? latErr * Mathf.Sign(kAhead) : 0f;
            // (Untergrenze: diese Regeln wirken relativ zum aktuellen Tempo und duerfen nicht bis zum Stillstand herunterregeln)
            float floorV = Mathf.Max(12f, V[idx] * pace * 0.6f);
            bool onTrack = Mathf.Abs(myLat) < track.halfWidth + 0.5f;
            if (onTrack && outside > 0.8f) vt = Mathf.Min(vt, Mathf.Max(floorV, speed * (1f - Mathf.Clamp01((outside - 0.8f) * 0.04f) - (car.frontSlip > 0.95f ? 0.02f : 0f))));
            // Streckenrand: nahe am Rand und weiter nach aussen unterwegs -> vom Gas
            float latV = Vector3.Dot(vel, track.right[idx]);
            float edge = track.halfWidth - Mathf.Abs(myLat);
            float predLat = myLat + latV * 0.9f;   // wo das Auto in knapp einer Sekunde seitlich ist
            float overshoot = Mathf.Abs(predLat) - (track.halfWidth - 0.6f);
            if (onTrack && latV * Mathf.Sign(myLat) > 0.3f && (overshoot > 0f || edge < 1.2f))
            {
                if (overshoot > 0f) vt = Mathf.Min(vt, Mathf.Max(floorV, speed * (1f - Mathf.Clamp01(overshoot * 0.03f))));
                else vt = Mathf.Min(vt, speed + 0.5f);   // nur nicht weiter beschleunigen
                steerDeg -= Mathf.Sign(myLat) * Mathf.Clamp(overshoot * 1.5f, 0f, 3f);
                car.steerIn = Mathf.Clamp(steerDeg / car.maxSteerDeg, -1f, 1f);
            }
            // vorausschauend bremsen: noetige Verzoegerung bis zu jeder Stelle im Bremsweg
            float aCap = 1.25f * car.gripScale * (9.81f + car.downforce * speed * speed / car.mass);
            float aNeed = 0;
            float reach = speed * speed / (2f * aCap * 0.6f) + speed * 0.3f + 10f;
            for (float dd = 6f; dd < reach; dd += 6f)
            {
                int j = track.Wrap(idx + Mathf.RoundToInt(dd / track.spacing));
                float vj = V[j] * pace;
                if (vj < speed) aNeed = Mathf.Max(aNeed, (speed * speed - vj * vj) / (2f * Mathf.Max(1f, dd - speed * 0.15f)));
            }
            float err = vt - speed;
            if (aNeed > aCap * 0.62f) { car.throttleIn = 0; car.brakeIn = Mathf.Clamp01(aNeed / (aCap * 0.8f)); }
            else if (err > 0) { car.throttleIn = Mathf.Clamp01(0.35f + err * 0.4f); car.brakeIn = 0; }
            else if (err > -1.2f) { car.throttleIn = 0.15f; car.brakeIn = 0; }
            else { car.throttleIn = 0; car.brakeIn = Mathf.Clamp01(0.25f + (-err - 1.2f) * 0.18f); }
            car.clutchIn = 0; car.handbrakeIn = 0;
            dbgVt = vt; dbgCap = speedCap;

            // Stillstand hinter einem Auto: nur leicht bremsen (starkes Bremsen im Stand legt bei Automatik den Rueckwaertsgang ein)
            if (speed < 1.5f && vt < 1f) { car.throttleIn = 0; car.brakeIn = 0.2f; }
            // verkeilt (will fahren, kommt nicht vom Fleck): kurz zuruecksetzen und gegenlenken
            if (!car.inputLocked && reverseTimer <= 0 && speed < 2f && vt > 5f) wantGoTimer += dt; else wantGoTimer = 0;
            if (speed > 8f) unstickTries = 0;
            if (wantGoTimer > 1.5f && unstickTries >= 2) { Respawn("verkeilt"); return; }
            if (wantGoTimer > 1.5f) { unstickTries++; reverseTimer = 1.2f; reverseSteer = -Mathf.Sign(car.steerIn == 0 ? 1f : car.steerIn); wantGoTimer = 0; }
            if (reverseTimer > 0)
            {
                reverseTimer -= dt;
                car.gear = -1; car.throttleIn = 0; car.brakeIn = 0.6f;   // Automatik rueckwaerts: Bremse = Gas
                car.steerIn = reverseSteer;
                if (reverseTimer <= 0) { car.gear = 1; car.brakeIn = 0; }
            }
            else if (car.gear < 0 && !car.inputLocked) car.gear = 1;   // sonst faehrt die KI nie rueckwaerts

            // ---- festgefahren / Dach / weit weg -> zuruecksetzen ----
            if (speed < 1.5f && !car.inputLocked) stuckTimer += dt; else stuckTimer = 0;
            if (car.transform.up.y < 0.3f) upsideTimer += dt; else upsideTimer = 0;
            float latNow = Mathf.Abs(track.Lateral(car.transform.position, idx));
            if (latNow > track.halfWidth + 4f && speed < 8f) offTimer += dt; else offTimer = 0;
            if (stuckTimer > 4f) Respawn("steht"); else if (upsideTimer > 2f) Respawn("Dach"); else if (offTimer > 5f) Respawn("neben Strecke");
        }

        public string lastReason = "";
        public float dbgVt, dbgCap;   // Diagnose (Selbsttest)
        float wantGoTimer, reverseTimer, reverseSteer; int unstickTries;
        public void Respawn(string reason = "Taste")
        {
            lastReason = $"{reason} bei {idx * track.spacing:0} m, seitlich {track.Lateral(car.transform.position, idx):0.0} m, {car.speedKmh:0} km/h";
            stuckTimer = upsideTimer = offTimer = 0; reverseTimer = wantGoTimer = 0; unstickTries = 0;
            resets++;
            int i = track.Wrap(idx - 4);
            // Platz frei?
            for (int tries = 0; tries < 20; tries++)
            {
                Vector3 p = track.LinePoint(i);
                bool free = true;
                foreach (var o in AllCars) if (o && o != car && (o.transform.position - p).sqrMagnitude < 36f) { free = false; break; }
                if (free) break;
                i = track.Wrap(i - 5);
            }
            Place(car, track, i, track.lineOffset[i]);
            lane = 0;
            OnReset?.Invoke(this);
        }

        public static void Place(RaceCar car, Track track, int i, float lateral)
        {
            var rot = Quaternion.LookRotation(track.Forward(i), track.Up(i));
            Vector3 p = track.Punkt(i, lateral) + Vector3.up * 0.45f;
            car.rb.position = p;
            car.rb.rotation = rot;
            car.transform.SetPositionAndRotation(p, rot);
            car.ResetState();
            if (car.damage) car.damage.Repair();   // neu auf die Strecke gesetzt = repariert
        }
    }
}
