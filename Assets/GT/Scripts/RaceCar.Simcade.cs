using UnityEngine;

namespace GT
{
    /// <summary>
    /// Simcade-Fahrmodell (nur Spielerauto): dieselbe Physik, aber etwas mehr Grip, sanfterer Abriss, Lenkung immer im
    /// nutzbaren Bereich, Stabilisierung gegen Dreher (kleine Driftwinkel bleiben erlaubt) und milderes Gelaende.
    /// </summary>
    public partial class RaceCar
    {
        public bool simcade;
        [System.NonSerialized] public bool einfach, fern;    // weit weg vom Spieler: weniger Unterschritte; nur grob gezeichnet (Feld.cs)
        [System.NonSerialized] public AiDriver fahrer;
        public float kiGrip = 1f;                // KI: Reifen so gut wie beim Spieler im Simcade-Modell (je nach KI-Staerke)
        public float schleuder;                  // Sekunden nach einem harten Stoss: Reifen fassen kaum, keine Stabilisierung (CarDamage.Schleudern)
        public float slipstream;                 // Windschatten 0..1 (setzt das Spiel)
        public const float DriftFree = 8f;       // Schwimmwinkel in Grad, bis zu dem nicht eingegriffen wird

        float GripBonus(Wheel w)
        {
            if (!simcade) return w.props.track ? kiGrip : 1f;
            if (!w.props.track) return 1.5f;     // Wiese/Kies: man kommt wieder zurueck
            return w.front ? 1.08f : 1.14f;      // hinten mehr: Heck bleibt ruhig
        }

        // ---------- Drift-Taste: Heck loesen, Winkel mit der Lenkung waehlen, beim Loslassen faengt sich das Auto ----------
        [System.NonSerialized] public float driftIn;             // 0..1, Taste
        float drift, driftZeit, driftSeite;                      // geglaettet, Dauer, letzte Richtung
        public const float DriftWinkel = 42f;                    // groesster Winkel, den die Taste haelt
        public float Schwimmwinkel { get; private set; }         // Grad, + = Nase links der Fahrtrichtung
        public bool Driftet => drift > 0.5f && Mathf.Abs(Schwimmwinkel) > 10f;

        void DriftTakt(Vector3 vel, float dt)
        {
            float vx = Vector3.Dot(vel, vor), vy = Vector3.Dot(vel, seit), v = vel.magnitude;
            Schwimmwinkel = v > 2f ? Mathf.Atan2(vy, vx) * Mathf.Rad2Deg : 0;
            bool an = driftIn > 0.5f && gear > 0 && schleuder <= 0 && v > 5f;
            drift = Mathf.MoveTowards(drift, an ? 1 : 0, dt * (an ? 6f : 1.6f)); driftZeit = an ? driftZeit + dt : 0;
        }

        /// <summary>Hinterreifen im Drift: am Anfang deutlich weniger Grip, damit das Heck kommt, danach weniger stark.</summary>
        float DriftGrip(Wheel w) => w.front || drift <= 0 ? 1f : Mathf.Lerp(1f, driftZeit < 0.45f ? 0.55f : 0.78f, drift);

        /// <summary>Haelt den Winkel, den die Lenkung vorgibt. Rueckgabe: true = uebernimmt anstelle der Stabilisierung.</summary>
        bool DriftHalten(Vector3 vel)
        {
            if (drift <= 0.01f || schleuder > 0 || vel.magnitude < 5f || Mathf.Abs(Schwimmwinkel) > 130f) return false;
            int g = 0; foreach (var w in wheels) if (w.grounded) g++;
            if (g < 2) return true;
            // Lenkung waehlt den Winkel; ohne Lenkung bleibt ein laufender Drift flach stehen. Losgelassen: zurueck auf null
            if (Mathf.Abs(steerIn) > 0.12f) driftSeite = Mathf.Sign(steerIn); else if (Mathf.Abs(Schwimmwinkel) < 6f) driftSeite = 0;
            float ziel = driftIn > 0.5f ? -(Mathf.Abs(steerIn) > 0.12f ? Mathf.Sign(steerIn) * Mathf.Lerp(16f, DriftWinkel, Mathf.Abs(steerIn)) : driftSeite * 14f) : 0;
            float gier = Vector3.Dot(dreh0, hoch), v = vel.magnitude;
            // Drehrate der Bahn (Querbeschleunigung durch Tempo) ist erlaubt, nur was darueber hinausgeht, wird gedaempft
            Vector3 a = (vel - velVor) / Mathf.Max(1e-4f, Time.fixedDeltaTime); Vector3 fahrt = vel / v; bahn = Mathf.Lerp(bahn, Vector3.Dot(Vector3.Cross(fahrt, a), hoch) / v, 0.08f);
            float soll = Mathf.Clamp((Schwimmwinkel - ziel) * Mathf.Deg2Rad * 3.2f, -1.9f, 1.9f) + Mathf.Clamp(bahn, -1.2f, 1.2f);
            rb.AddTorque(hoch * Mathf.Clamp((soll - gier) * 7f, -11f, 11f) * drift, ForceMode.Acceleration);
            // seitlich rutschende Reifen bremsen stark: mit Gas bleibt das Tempo im Drift erhalten
            if (throttleIn > 0.3f && wheels[2].surface != SurfaceType.Grass && wheels[2].surface != SurfaceType.Gravel) rb.AddForce(fahrt * (Mathf.Clamp01(Mathf.Abs(Schwimmwinkel) / 30f) * throttleIn * drift * 3.2f * Mathf.InverseLerp(75f, 30f, v)), ForceMode.Acceleration);
            return true;
        }
        Vector3 velVor; float bahn;

        float RollFactor(Wheel w) => simcade && !w.props.track ? 0.6f : 1f;

        /// <summary>Groesster sinnvoller Einschlag: Kurvenradius am Griplimit plus Schraeglauf der Reifen.</summary>
        public float UsefulSteerDeg(float v)
        {
            float a = 1.65f * gripScale * (9.81f + downforce * v * v / mass);
            float kin = Mathf.Atan(wheelbase * a / Mathf.Max(25f, v * v)) * Mathf.Rad2Deg;
            return Mathf.Min(maxSteerDeg, kin + 6.3f);
        }

        void Stabilize(Vector3 vel)
        {
            bool halten = DriftHalten(vel); velVor = vel; if (halten) return;
            if (!simcade || gear < 0 || schleuder > 0 || vel.magnitude < 6f) return;      // nach einem Aufprall darf das Auto schleudern
            int g = 0; foreach (var w in wheels) if (w.grounded) g++;
            if (g < 2) return;
            Vector3 lv = new Vector3(Vector3.Dot(vel, seit), Vector3.Dot(vel, hoch), Vector3.Dot(vel, vor));
            float beta = Mathf.Atan2(lv.x, lv.z) * Mathf.Rad2Deg;
            float excess = Mathf.Abs(beta) - DriftFree;
            if (excess <= 0 || Mathf.Abs(beta) > 120f) return;
            float s = Mathf.Sign(beta);          // + = Nase zeigt links der Fahrtrichtung -> nach rechts drehen
            float acc = s * Mathf.Min(excess * 0.3f, 7f);
            float yaw = Vector3.Dot(dreh0, hoch);
            if (yaw * s < 0) acc -= yaw * 3f * Mathf.Clamp01(excess / 6f);   // weiteres Eindrehen bremsen
            rb.AddTorque(hoch * acc, ForceMode.Acceleration);
        }
    }
}

namespace GT
{
    /// <summary>Rechenzeit je Baustein (Ticks), nur fuer den Selbsttest.</summary>
    public static class Zeiten
    {
        public static long auto, ki, schaden;
        static readonly long[] phase = new long[4]; static readonly long[] an = new long[4]; static bool drin;
        static readonly System.Type[] Phasen = { typeof(UnityEngine.PlayerLoop.FixedUpdate.PhysicsFixedUpdate), typeof(UnityEngine.PlayerLoop.Update.ScriptRunBehaviourUpdate), typeof(UnityEngine.PlayerLoop.PreLateUpdate.ScriptRunBehaviourLateUpdate), typeof(UnityEngine.PlayerLoop.FixedUpdate.ScriptRunBehaviourFixedUpdate) };
        /// <summary>Haengt Stoppuhren vor und hinter die grossen Phasen von Unitys Ablauf.</summary>
        static void Einhaengen()
        {
            if (drin) return; drin = true; var loop = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
            for (int a = 0; a < loop.subSystemList.Length; a++)
            {
                var s = loop.subSystemList[a]; if (s.subSystemList == null) continue; var neu = new System.Collections.Generic.List<UnityEngine.LowLevel.PlayerLoopSystem>();
                foreach (var u in s.subSystemList)
                {
                    int k = System.Array.IndexOf(Phasen, u.type); if (k < 0) { neu.Add(u); continue; }
                    neu.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(Zeiten), updateDelegate = () => an[k] = System.Diagnostics.Stopwatch.GetTimestamp() }); neu.Add(u);
                    neu.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(Zeiten), updateDelegate = () => phase[k] += System.Diagnostics.Stopwatch.GetTimestamp() - an[k] });
                }
                s.subSystemList = neu.ToArray(); loop.subSystemList[a] = s;
            }
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
        }
        public static void Null() { Einhaengen(); auto = ki = schaden = 0; System.Array.Clear(phase, 0, 4); }
        public static string Text(float simSek) { double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency / simSek; return $"Fahrphysik {auto * f:0}, KI {ki * f:0}, Schaden {schaden * f:0} von {phase[3] * f:0}, PhysX {phase[0] * f:0}, Update {phase[1] * f:0}, LateUpdate {phase[2] * f:0} ms/s"; }
    }
}
