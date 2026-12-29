using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// KI-Fahrer: folgt der Ideallinie (Pure Pursuit), Tempo nach dem vorab berechneten Tempoprofil,
    /// weicht langsameren Autos aus bzw. ueberholt innen/aussen, bremst hinter Autos ohne Platz ab und
    /// setzt sich zurueck, wenn er festhaengt oder auf dem Dach liegt.
    /// </summary>
    public partial class AiDriver : MonoBehaviour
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
        public float kraft = 1;             // KI-Staerke ueber 100 %: etwas mehr Motorleistung
        // Lage in diesem Schritt, damit nicht jedes Auto jedes andere neu ausmisst
        [System.NonSerialized] public Vector3 ort; [System.NonSerialized] public float quer, tempo;
        int takt; float rest; static int zaehler;

        void Messen()
        {
            ort = car.rb.position; idx = track.Nearest(ort, idx, 25); quer = track.Lateral(ort, idx); tempo = car.rb.linearVelocity.magnitude;
        }

        public float haerte;                // 0 vorsichtig .. 1 dicht auffahren
        public bool verkehr;                // Alltagsverkehr der freien Fahrt
        public bool gegenverkehr;           // freie Fahrt: andere koennen entgegenkommen
        [System.NonSerialized] public float spurZiel;      // Verkehr auf dem Highway: seitlicher Versatz beim Spurwechsel
        /// <summary>Auf eine andere Spur derselben Strasse umhaengen; das Auto bleibt, wo es ist.</summary>
        public void Spurwechsel(Track t, float[] tempoprofil) { track = t; profile = tempoprofil; lane = spurZiel = 0; }
        float lane;                         // aktueller seitlicher Versatz zur Linie
        float stuckTimer, upsideTimer, offTimer;
        float wobblePhase;
        public System.Action<AiDriver> OnReset;

        void Start() { wobblePhase = Random.value * 100f; if (car) car.fahrer = this; takt = zaehler++; }

        void FixedUpdate() { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Schritt(); Zeiten.ki += System.Diagnostics.Stopwatch.GetTimestamp() - t; }
        void Schritt()
        {
            if (!car || track == null) return;
            Messen();
            if (!active) return;

            // grosse Felder: jeder Fahrer entscheidet nur in jedem zweiten Physikschritt (60 Hz), weit weg in jedem dritten
            float dt = Time.fixedDeltaTime; rest += dt;
            int alle = AllCars.Count <= 12 ? 1 : car.einfach ? 3 : 2;
            if (++takt % alle != 0) return;
            dt = rest; rest = 0;
            Vector3 vel = car.rb.linearVelocity;
            float speed = tempo;
            float hw = track.halfWidth - 1.5f;

            // ---- Verkehr: Autos vor uns ----
            float wantLane = StartSpur(uebung + lineError * Mathf.Sin(Time.time * 0.07f + wobblePhase), hw);
            float speedCap = float.MaxValue;
            float myLat = quer, sog = 0, grenzL = -99f, grenzR = 99f; bool eng = false, spielerNah = false, frei = true, entgegen = false, reise = gegenverkehr && !verkehr; float weit = reise ? 200f : wild > 0 && tempo > 45f ? 260f : 95f; gefahr = 999f;
            float seitlich = wild > 0 ? 2.6f : 2.35f;
            vorn = hinten = null; dicht = 0; vornAb = hintenAb = 99f;
            foreach (var o in AllCars)
            {
                if (!o || (object)o == car || !o.isActiveAndEnabled) continue;
                var of = o.fahrer; bool kennt = of && of.track == track && of.idx >= 0;
                Vector3 oOrt = kennt ? of.ort : o.rb.position;
                float rx = oOrt.x - ort.x, rz = oOrt.z - ort.z, ab2 = rx * rx + rz * rz;
                if (ab2 > weit * weit) continue;
                bool ki = kennt && (of.active || of.aus);
                if (!ki && ab2 < 64f) spielerNah = true; if (ab2 < 33f) frei = false;
                if (geist && ki) continue;
                float oSpeed = kennt ? of.tempo : o.rb.linearVelocity.magnitude;
                float closing = speed - oSpeed;
                int oi = kennt ? of.idx : track.Nearest(oOrt, idx, reise ? 110 : 48);
                float ahead = track.Delta(idx, oi) * track.spacing;
                float oLat = kennt ? of.quer : track.Lateral(oOrt, oi);
                if (track.minLat > -90 && oLat < track.minLat - 1.6f) continue;      // jenseits der Mittelwand
                if (reise && ahead > 0)
                {
                    // Landstrasse: Gegenverkehr frueh sehen und so bremsen, dass es hinter dem Vordermann reicht
                    float laengs = Vector3.Dot(o.rb.linearVelocity, track.Forward(oi)); if (laengs < -3f) entgegen = true;
                    if (Mathf.Abs(oLat - myLat) < 2.4f) { float vo = Mathf.Max(0, laengs), rest = ahead - 8f - speed * 0.25f; speedCap = Mathf.Min(speedCap, rest > 0 ? Mathf.Sqrt(vo * vo + 2 * 5.5f * rest) : vo * 0.9f); }
                }
                if (wild > 0) Merke(o, ahead, oLat, closing);
                if (ahead < -6f || ahead > Mathf.Max(45f, closing * 3f)) continue;
                if (gegenverkehr && !kennt) closing = speed - Vector3.Dot(o.rb.linearVelocity, track.Forward(oi));
                if (speed > 28f && ahead > 4f && Mathf.Abs(oLat - myLat) < 2f) sog = Mathf.Max(sog, 1f - (ahead - 4f) / 60f);
                float lineLat = track.lineOffset[oi];
                float myPlanned = lineLat + lane;
                float latGap = oLat - myPlanned;
                if (Mathf.Abs(latGap) < 2.4f && (closing > -0.5f || ahead < 8f))
                {
                    // Platz links/rechts vom anderen Auto?
                    float roomL = (oLat - 2.4f) - Mathf.Max(-hw, track.minLat), roomR = hw - (oLat + 2.4f);
                    // Ueberholen nur auf Geraden beginnen bzw. fortsetzen, wenn schon daneben
                    bool straight = Mathf.Abs(track.lineK[idx]) < 0.004f && Mathf.Abs(track.lineK[track.Wrap(idx + 20)]) < 0.005f;
                    // langsames/stehendes Auto vor uns: auch in Kurven vorbei (sonst staut sich das ganze Feld)
                    // deutlich langsamere (andere Klasse, ueberrundet): frueher ausscheren, bei Platz auch in weiten Kurven
                    bool klarSchneller = closing > 5f && Mathf.Max(roomL, roomR) > 1.2f && speed < V[idx] * 1.02f;
                    if (ahead < Mathf.Max(25f, closing * 2.2f) && Mathf.Max(roomL, roomR) > 0.2f && (straight || klarSchneller || oSpeed < 8f || Mathf.Abs(myLat - oLat) > 1.8f))
                    {
                        // bevorzugt die Seite, auf der wir schon sind (kein Kreuzen vor dem anderen), sonst die mit mehr Platz
                        float mySide = myLat >= oLat ? 1 : -1;
                        float side = (mySide > 0 ? roomR : roomL) > 0.2f ? mySide : -mySide;
                        float targetLat = oLat + side * 2.6f;
                        wantLane = targetLat - track.lineOffset[idx];
                    }
                    // zu dicht und kein Platz: Tempo anpassen
                    float gapWant = 6f + (o.brakeIn > 0.2f && AllCars.Count > 12 ? speed * 0.1f : 0) + speed * Mathf.Lerp(0.15f, 0.07f, haerte); if (art >= 0) gapWant *= 0.65f;   // Abstand haelt mit dem Tempo mit (weniger Auffahrunfaelle in Bremszonen)
                    if (ahead > 0 && ahead < gapWant + 8f && Mathf.Abs(oLat - myLat) < 2.2f)
                        speedCap = Mathf.Min(speedCap, Mathf.Max(0f, oSpeed + (ahead - gapWant) * 0.6f));
                }
                // seitlich daneben: Spur halten, nicht hineinlenken
                if (ahead > -6f && ahead < 6f + Mathf.Max(0, closing) * 0.5f && Mathf.Abs(oLat - myLat) > 0.9f)
                {
                    if (oLat > myLat) grenzR = Mathf.Min(grenzR, oLat - seitlich); else grenzL = Mathf.Max(grenzL, oLat + seitlich);
                }
                if (ahead > -5f && ahead < 5f && Mathf.Abs(oLat - myLat) < 2.3f)
                    wantLane += Mathf.Sign(myLat - oLat) * 0.5f;
            }
            if (!verkehr && !gegenverkehr) Taktik(dt, speed, hw, ref wantLane, ref speedCap);
            // Stau aufloesen: wer im grossen Feld verkeilt steht, faehrt kurz durch andere KI-Autos hindurch (nie neben dem Spieler)
            if (AllCars.Count > 12 && !gegenverkehr)
            {
                stauTimer = speed < 3f && !car.inputLocked ? stauTimer + dt : 0;
                if (!geist && stauTimer > 1f && !spielerNah) Geist(true);
                else if (geist && frei && speed > 12f || geist && spielerNah && frei) Geist(false);
            }
            if (reise && entgegen) wantLane = 0;                     // nicht in den Gegenverkehr ueberholen
            if (verkehr) { wantLane = spurZiel; grenzL = -99f; grenzR = 99f; if (speedCap < 5f) festTimer = 0; }      // Alltagsverkehr bleibt auf seiner Spur und wartet hinter Hindernissen
            if (grenzL > grenzR) { eng = true; grenzL = grenzR = (grenzL + grenzR) * 0.5f; }      // dazwischen eingeklemmt: Mitte halten und zurueckfallen
            if (grenzL > -90f || grenzR < 90f) wantLane = Mathf.Clamp(wantLane, grenzL - track.lineOffset[idx], grenzR - track.lineOffset[idx]);
            float laneMin = Mathf.Max(-hw, track.minLat) - track.lineOffset[idx], laneMax = hw - track.lineOffset[idx];
            wantLane = Mathf.Clamp(wantLane, laneMin, laneMax);
            bool draengt = track.lineOffset[idx] + lane < grenzL || track.lineOffset[idx] + lane > grenzR;
            lane = Mathf.MoveTowards(lane, wantLane, (1.2f + speed * 0.03f) * (draengt ? 2.5f : 1f) * dt);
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
            steerDeg += Mathf.Clamp((v2 * kAhead - bankT) * 0.22f / (Mathf.Max(0.5f, car.gripScale * car.kiGrip) * stiffer), -6f, 6f);
            // Querabweichung zur (versetzten) Linie direkt ausregeln
            float latErr = (track.lineOffset[idx] + lane) - track.Lateral(car.transform.position, idx);
            steerDeg += Mathf.Clamp(latErr * 0.45f, -4f, 4f);
            // Gegenlenken bei Uebersteuern
            Vector3 lv = car.transform.InverseTransformDirection(vel);
            float beta = speed > 5f ? Mathf.Atan2(lv.x, Mathf.Max(1f, lv.z)) * Mathf.Rad2Deg : 0;
            steerDeg += beta * 0.6f;
            // langsam und verdreht (nach Dreher, an der Mauer): voll zur Strecke hin einschlagen
            float zielWinkel = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg; bool verdreht = speed < 12f && Mathf.Abs(zielWinkel) > 25f;
            // an der Mauer entlang schwenkt bei vollem Einschlag das Heck in die Wand: jeder Versuch probiert einen anderen Einschlag
            if (verdreht) { float g = car.maxSteerDeg * VorLenk[unstickTries % 4]; steerDeg = Mathf.Clamp(zielWinkel, -g, g); }
            car.steerIn = Mathf.Clamp(steerDeg / car.maxSteerDeg, -1f, 1f);

            // ---- Tempo ----
            int ahead2 = track.Wrap(idx + Mathf.RoundToInt((2f + speed * 0.2f) / track.spacing));
            car.slipstream = Mathf.MoveTowards(car.slipstream, sog, dt * 1.5f);
            float vt = Mathf.Min(Soll(idx), Soll(ahead2));
            // Endtempo ist keine Grenze, an der man lupft: wo die Strecke frei ist, bleibt das Gas ganz offen
            bool offen = !verkehr && !gegenverkehr && V[idx] > Endtempo - 0.5f && V[ahead2] > Endtempo - 0.5f && fehler < 0; if (offen) vt += 12f;
            if (car.slipstream > 0.2f && Mathf.Abs(track.lineK[idx]) < 0.0045f && Mathf.Abs(track.lineK[ahead2]) < 0.0045f) vt += car.slipstream * 6f;     // im Windschatten geht mehr als das Endtempo
            // abseits der Linie langsamer (engerer Radius)
            vt *= 1f - Mathf.Clamp01(Mathf.Abs(lane) / 6f) * 0.08f;
            vt = Mathf.Min(vt, speedCap); if (eng) vt = Mathf.Min(vt, speed - 0.6f);
            if (verdreht) vt = Mathf.Min(vt, 8f);
            // ausser Kontrolle: Gas weg
            if (Mathf.Abs(beta) > 12f) vt = Mathf.Min(vt, speed * 0.9f);
            // Untersteuern: Auto liegt kurvenaussen neben der Linie -> Tempo raus, bis die Vorderreifen wieder fassen
            float outside = Mathf.Abs(kAhead) > 0.0015f ? latErr * Mathf.Sign(kAhead) : 0f;
            // (Untergrenze: diese Regeln wirken relativ zum aktuellen Tempo und duerfen nicht bis zum Stillstand herunterregeln)
            float floorV = Mathf.Max(12f, V[idx] * pace * 0.6f);
            bool onTrack = Mathf.Abs(myLat) < track.halfWidth + 0.5f;
            if (onTrack && outside > 0.8f && (car.frontSlip > 0.6f || !offen)) vt = Mathf.Min(vt, Mathf.Max(floorV, speed * (1f - Mathf.Clamp01((outside - 0.8f) * 0.04f) - (car.frontSlip > 0.95f ? 0.02f : 0f))));
            // Streckenrand: nahe am Rand und weiter nach aussen unterwegs -> vom Gas
            float latV = Vector3.Dot(vel, track.right[idx]);
            float edge = track.halfWidth - Mathf.Abs(myLat);
            // wo das Auto in 0,8 s seitlich ist: die Linie laeuft selbst zum Rand, es zaehlt nur, was das Auto von ihr abdriftet
            float driftV = latV - (track.lineOffset[track.Wrap(idx + 2)] - track.lineOffset[track.Wrap(idx - 2)]) / (4f * track.spacing) * speed;
            float predLat = track.lineOffset[track.Wrap(idx + Mathf.RoundToInt(speed * 0.8f / track.spacing))] + (myLat - track.lineOffset[idx]) + driftV * 0.8f;
            float overshoot = Mathf.Abs(predLat) - (track.halfWidth - 0.6f);
            if (onTrack && predLat * myLat > 0 && driftV * Mathf.Sign(myLat) > 0.3f && (overshoot > 0f || edge < 0.9f))
            {
                if (offen && car.frontSlip < 0.6f) { }                      // Vollgaskurve mit Reserve: lenken genuegt
                else if (overshoot > 0f) vt = Mathf.Min(vt, Mathf.Max(floorV, speed * (1f - Mathf.Clamp01(overshoot * 0.03f))));
                else vt = Mathf.Min(vt, speed + 0.5f);   // nur nicht weiter beschleunigen
                steerDeg -= Mathf.Sign(myLat) * Mathf.Clamp(overshoot * 1.5f, 0f, 3f);
                car.steerIn = Mathf.Clamp(steerDeg / car.maxSteerDeg, -1f, 1f);
            }
            // vorausschauend bremsen: noetige Verzoegerung bis zu jeder Stelle im Bremsweg
            float aCap = 1.25f * car.gripScale * car.kiGrip * (9.81f + car.downforce * speed * speed / car.mass);
            float aNeed = 0;
            float reach = speed * speed / (2f * aCap * 0.6f) + speed * 0.3f + 10f;
            for (float dd = 6f; dd < reach; dd += 6f)
            {
                int j = track.Wrap(idx + Mathf.RoundToInt(dd / track.spacing));
                float vj = Soll(j);
                if (vj < speed) aNeed = Mathf.Max(aNeed, (speed * speed - vj * vj) / (2f * Mathf.Max(1f, dd - speed * 0.15f)));
            }
            float err = vt - speed;
            if (aNeed > aCap * 0.62f) { car.throttleIn = 0; car.brakeIn = Mathf.Clamp01(aNeed / (aCap * 0.8f)); }
            else if (err > 0) { car.throttleIn = Mathf.Clamp01(0.35f + err * (verkehr ? 0.4f : 0.65f)); car.brakeIn = 0; }
            else if (err > -1.2f) { car.throttleIn = 0.15f; car.brakeIn = 0; }
            else { car.throttleIn = 0; car.brakeIn = Mathf.Clamp01(0.25f + (-err - 1.2f) * 0.18f); }
            car.clutchIn = 0; car.handbrakeIn = 0;
            if (wild > 0) { TaktikPedale(dt, speed); Lehre(speed); }
            if (lernGewicht > 0 && Mathf.Abs(myLat) > track.halfWidth + 0.8f && speed > 15f && !(ausserhalb)) Lernen.ZuSchnell(track, idx);
            ausserhalb = Mathf.Abs(myLat) > track.halfWidth + 0.8f;
            dbgVt = vt; dbgCap = speedCap;
            if (verlust != null)
            {
                float zeit = dt * (1f - speed / Mathf.Max(5f, V[idx]));
                int grund = aNeed > aCap * 0.62f ? 0 : car.throttleIn > 0.97f ? (car.tcActive ? 1 : 2) : vt < Mathf.Min(V[idx], V[ahead2]) * pace * 0.985f ? 3 : err > 0 ? 4 : 5;
                verlust[grund] += zeit;
            }

            // Stillstand hinter einem Auto: nur leicht bremsen (starkes Bremsen im Stand legt bei Automatik den Rueckwaertsgang ein)
            if (speed < 1.5f && vt < 1f) { car.throttleIn = 0; car.brakeIn = 0.2f; }
            // verkeilt (will fahren, kommt nicht vom Fleck): kurz zuruecksetzen und gegenlenken
            if (!car.inputLocked && reverseTimer <= 0 && speed < 2f && vt > 5f) wantGoTimer += dt; else wantGoTimer = 0;
            if (speed > 8f) unstickTries = 0;
            if (rettung && wantGoTimer > 1.5f && unstickTries >= 2) { Respawn("verkeilt"); return; }
            // jeder weitere Versuch faehrt laenger zurueck und lenkt abwechselnd anders ein
            if (wantGoTimer > 1.5f) { reverseTimer = Mathf.Min(1.2f + unstickTries * 0.5f, 3f); reverseSteer = -Mathf.Sign(zielWinkel) * Mathf.Clamp01(Mathf.Abs(zielWinkel) / 15f) * RueckLenk[unstickTries % 4]; if (Mathf.Abs(zielWinkel) > 60f) reverseTimer += 1f; unstickTries++; wantGoTimer = 0; }
            if (reverseTimer > 0)
            {
                reverseTimer -= dt;
                car.gear = -1; car.throttleIn = 0; car.brakeIn = 0.8f;   // Automatik rueckwaerts: Bremse = Gas
                car.steerIn = reverseSteer;
                if (reverseTimer <= 0) { car.gear = 1; car.brakeIn = 0; }
            }
            else if (car.gear < 0 && !car.inputLocked) car.gear = 1;   // sonst faehrt die KI nie rueckwaerts

            // ---- festgefahren / Dach ----
            if (!rettung)
            {
                // KI-Autos werden nie zurueckgesetzt: sie befreien sich selbst oder fallen aus
                if (car.inputLocked || (ort - anker).sqrMagnitude > 12f * 12f) { anker = ort; festTimer = 0; } else festTimer += dt;
                if (car.transform.up.y < 0.3f && speed < 3f) upsideTimer += dt; else upsideTimer = 0;
                if (upsideTimer > 4f) Ausfall("Dach"); else if (festTimer > 25f) Ausfall("steckt fest");
                if (Mathf.Abs(quer) < track.halfWidth + 1f || car.inputLocked) offTimer = 0; else if (speed < 8f) offTimer += dt;
                if (offTimer > 45f) Ausfall("kommt nicht zur Strecke");
                return;
            }
            if (speed < 1.5f && !car.inputLocked) stuckTimer += dt; else stuckTimer = 0;
            if (car.transform.up.y < 0.3f) upsideTimer += dt; else upsideTimer = 0;
            float latNow = Mathf.Abs(quer);
            if (latNow > track.halfWidth + 4f && speed < 8f) offTimer += dt; else offTimer = 0;
            float eile = AllCars.Count > 12 ? 0.6f : 1f;     // in grossen Feldern stehen gestrandete Autos schnell im Weg
            if (stuckTimer > 4f * eile) Respawn("steht"); else if (upsideTimer > 2f) Respawn("Dach"); else if (offTimer > 5f * eile) Respawn("neben Strecke");
        }

        float endtempo; float[] endVon; float Endtempo { get { if (endVon != V) { endVon = V; endtempo = 0; foreach (float v in V) endtempo = Mathf.Max(endtempo, v); } return endtempo; } }
        bool ausserhalb; public float uebung;      // Test: fester Versatz zur Ideallinie
        public float[] verlust;       // Messung: verlorene Zeit nach Grund (Bremsen, Traktion, Motor, Vorsicht, Teilgas, Rollen)
        static readonly float[] VorLenk = { 1f, 0.4f, 0.7f, 0.25f }, RueckLenk = { 1f, 0f, -0.6f, 0.4f };
        public bool rettung;          // nur das Auto des Spielers (Autopilot, Auslaufrunde) wird automatisch zurueckgesetzt
        public bool aus;              // ausgefallen: bleibt liegen
        Vector3 anker; float festTimer;
        public void Ausfall(string grund)
        {
            lastReason = $"{grund} bei {idx * track.spacing:0} m, seitlich {quer:0.0} m";
            aus = true; active = false; if (geist) Geist(false);
            car.throttleIn = car.steerIn = 0; car.brakeIn = 0; car.handbrakeIn = 1; if (car.gear < 0) car.gear = 1;
            OnAus?.Invoke(this);
        }
        public System.Action<AiDriver> OnAus;
        /// <summary>Neustart: wieder dabei.</summary>
        public void Bereit()
        {
            aus = false; if (geist) Geist(false); car.handbrakeIn = 0; anker = car.transform.position;
            festTimer = stauTimer = stuckTimer = upsideTimer = offTimer = reverseTimer = wantGoTimer = 0; unstickTries = 0; lane = 0; TaktikNeu();
        }
        public float letzterReset = -99;
        public bool geist; float stauTimer; Collider[] kasten;
        void Geist(bool an)
        {
            geist = an; kasten ??= car.GetComponents<Collider>(); foreach (var c in kasten) c.excludeLayers = an ? 1 << 2 : 0;
        }
        public string lastReason = "";
        public float dbgVt, dbgCap;   // Diagnose (Selbsttest)
        float wantGoTimer, reverseTimer, reverseSteer; int unstickTries;
        public void Respawn(string reason = "Taste")
        {
            lastReason = $"{reason} bei {idx * track.spacing:0} m, seitlich {track.Lateral(car.transform.position, idx):0.0} m, {car.speedKmh:0} km/h";
            if (geist) Geist(false); stauTimer = 0;
            stuckTimer = upsideTimer = offTimer = 0; reverseTimer = wantGoTimer = 0; unstickTries = 0;
            resets++; letzterReset = Time.time;
            int i = track.Wrap(idx - 4);
            // Platz frei?
            for (int tries = 0; tries < 40; tries++)
            {
                Vector3 p = track.LinePoint(i);
                bool free = true;
                foreach (var o in AllCars)
                    if (o && o != car)
                    {
                        // auch nicht direkt vor ein heranrasendes Auto stellen
                        Vector3 zu = p - o.transform.position; float d = zu.magnitude, v = o.rb.linearVelocity.magnitude;
                        if (d < 6f || tries < 12 && AllCars.Count > 12 && d < v * 0.9f && Vector3.Dot(zu, o.rb.linearVelocity) > 0.8f * d * v) { free = false; break; }
                    }
                if (free) break;
                i = track.Wrap(i - 5);
            }
            Place(car, track, i, track.lineOffset[i]);
            lane = 0;
            // im grossen Feld rollend zurueck: ein stehendes Auto auf der Ideallinie loest nur den naechsten Unfall aus
            if (active && AllCars.Count > 12 && !gegenverkehr) car.Anrollen(track.Forward(i) * Mathf.Min(45f, V[i] * 0.65f));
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
