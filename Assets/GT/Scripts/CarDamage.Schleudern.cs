using UnityEngine;

namespace GT
{
    /// <summary>
    /// Restenergie eines Aufpralls: das Blech schluckt den groessten Teil, der Rest wirft das Auto herum. Ein Treffer an der Ecke bremst nur diese Seite,
    /// der Schwerpunkt will weiter: das Auto dreht sich um das Hindernis, rutscht daran vorbei und schleudert. Dazu kommt nie mehr Energie, als der Stoss gekostet hat.
    /// </summary>
    public partial class CarDamage
    {
        public static bool RestAus;                  // Selbsttest: Vergleich ohne Restenergie
        const float Federnd = 0.12f, Hoechstens = 0.30f;      // Rueckfederung des Blechs; Anteil der Stossenergie, der hoechstens zurueckkommt
        Vector3 vVor; float naechsterWurf;

        void Schleudern(Vector3 lp, Vector3 ln, float dv)
        {
            if (RestAus || remote || dv < 5f || Time.time < naechsterWurf && naechsterWurf - Time.time < 1) return;
            naechsterWurf = Time.time + 0.3f; var rb = car.rb; float m = rb.mass;
            Vector3 com = rb.worldCenterOfMass, p = transform.TransformPoint(lp), n = Vector3.ProjectOnPlane(transform.TransformDirection(ln), Vector3.up).normalized, r = Vector3.ProjectOnPlane(p - com, Vector3.up);
            Vector3 v0 = rb.linearVelocity, w0 = rb.angularVelocity, dV = n * (Federnd * dv); float traegheit = rb.inertiaTensor.y, dW = Vector3.Cross(r, dV * m).y / traegheit;
            bool laengs = Mathf.Abs(ln.z) > 0.5f; float ecke = laengs ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.7f, Mathf.Abs(lp.x - body.center.x) / body.extents.x)) : 0;
            if (ecke > 0)
            {
                // Schwung nach vorn, der an der freien Seite uebrig bleibt, und Abweisen quer vom Hindernis weg
                Vector3 vor = Vector3.ProjectOnPlane(vVor, Vector3.up); float tempo = vor.magnitude; if (tempo > 1) vor /= tempo; else vor = -n;
                float fehlt = 0.45f * tempo - Vector3.Dot(v0, vor); if (fehlt > 0 && tempo > 1) dV += vor * (fehlt * ecke);
                float seite = Mathf.Sign(lp.x - body.center.x); dV -= transform.right * (seite * ecke * dv * 0.22f); dV += Vector3.up * (0.03f * dv * ecke);
                dW += seite * Mathf.Sign(lp.z - body.center.z) * ecke * dv * 0.10f;
            }
            // Energie deckeln: 1/2 m (v0+k dV)^2 + 1/2 I (w0+k dW)^2 darf hoechstens um den erlaubten Anteil wachsen
            float erlaubt = Hoechstens * 0.5f * m * dv * dv, k = 1; for (int i = 0; i < 6; i++) { float plus = m * (Vector3.Dot(v0, dV) * k + 0.5f * dV.sqrMagnitude * k * k) + traegheit * (w0.y * dW * k + 0.5f * dW * dW * k * k); if (plus <= erlaubt) break; k *= 0.8f; }
            rb.linearVelocity = v0 + dV * k; rb.angularVelocity = w0 + Vector3.up * Mathf.Clamp(dW * k, -9, 9);
            car.schleuder = Mathf.Max(car.schleuder, Mathf.Lerp(0.7f, 2.4f, Mathf.InverseLerp(5, 18, dv)));
        }
    }
}
