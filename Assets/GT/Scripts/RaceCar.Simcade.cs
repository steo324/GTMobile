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
        public float slipstream;                 // Windschatten 0..1 (setzt das Spiel)
        public const float DriftFree = 8f;       // Schwimmwinkel in Grad, bis zu dem nicht eingegriffen wird

        float GripBonus(Wheel w)
        {
            if (!simcade) return 1f;
            if (!w.props.track) return 1.5f;     // Wiese/Kies: man kommt wieder zurueck
            return w.front ? 1.08f : 1.14f;      // hinten mehr: Heck bleibt ruhig
        }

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
            if (!simcade || gear < 0 || vel.magnitude < 6f) return;
            int g = 0; foreach (var w in wheels) if (w.grounded) g++;
            if (g < 2) return;
            Vector3 lv = transform.InverseTransformDirection(vel);
            float beta = Mathf.Atan2(lv.x, lv.z) * Mathf.Rad2Deg;
            float excess = Mathf.Abs(beta) - DriftFree;
            if (excess <= 0 || Mathf.Abs(beta) > 120f) return;
            float s = Mathf.Sign(beta);          // + = Nase zeigt links der Fahrtrichtung -> nach rechts drehen
            float acc = s * Mathf.Min(excess * 0.3f, 7f);
            float yaw = Vector3.Dot(rb.angularVelocity, transform.up);
            if (yaw * s < 0) acc -= yaw * 3f * Mathf.Clamp01(excess / 6f);   // weiteres Eindrehen bremsen
            rb.AddTorque(transform.up * acc, ForceMode.Acceleration);
        }
    }
}
