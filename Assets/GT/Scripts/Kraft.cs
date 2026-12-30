using UnityEngine;

namespace GT
{
    /// <summary>
    /// Force Feedback: Lenkmoment aus der Fahrphysik (Rueckstellmoment, Stoesse, Untergrund, Curbs, ausbrechendes Heck) im Physiktakt ans Lenkrad.
    /// Stammt aus dem GT3-Projekt; hier wird je Auto auf sein eigenes groesstes Moment bezogen, damit alle Klassen gleich gut zu spueren sind.
    /// </summary>
    public class Kraft : MonoBehaviour
    {
        public float staerke = 0.7f, rueckstell = 1f, strasse = 0.5f, daempfung = 0.08f; public bool umkehren, an = true;
        public RaceInput input; public RaceCar car; public bool pause;
        public float ausgang, uebersteuert;      // zuletzt gesendet (-1..1), Anteil der Zeit am Anschlag
        float weich, rausch, curb, probe, bezug = 760f; bool still = true, fokus = true;

        void Awake()
        {
            // Erststart: Werte aus dem GT3-Spiel uebernehmen, falls es auf diesem PC eingerichtet ist
            float F(string n, float v) => PlayerPrefs.GetFloat("gtm.ffb." + n, PlayerPrefs.GetFloat("ffb." + n, v)); int I(string n, int v) => PlayerPrefs.GetInt("gtm.ffb." + n, PlayerPrefs.GetInt("ffb." + n, v));
            staerke = F("gain", staerke); rueckstell = F("align", rueckstell); strasse = F("road", strasse); daempfung = F("damp", daempfung); umkehren = I("invert", 0) == 1; an = I("on", 1) == 1;
        }
        public void Save()
        {
            void F(string n, float v) => PlayerPrefs.SetFloat("gtm.ffb." + n, v); F("gain", staerke); F("align", rueckstell); F("road", strasse); F("damp", daempfung);
            PlayerPrefs.SetInt("gtm.ffb.invert", umkehren ? 1 : 0); PlayerPrefs.SetInt("gtm.ffb.on", an ? 1 : 0);
        }

        public void Auto(RaceCar c)
        {
            if (car == c) return; if (car) car.OnPhysicsStep -= Schritt; car = c; weich = 0; if (!car) return;
            car.OnPhysicsStep += Schritt; bezug = Bezug(c);
        }
        /// <summary>Moment fuer volle Kraft: Vorderachslast bei 45 m/s mal Grip mal Nachlauf (beim GT3 rund 760 Nm).</summary>
        public static float Bezug(RaceCar c) => Mathf.Max(150f, 0.5f * (c.mass * 9.81f + c.downforce * 45f * 45f) * c.gripScale * 0.052f);

        /// <summary>Probekraft: erst nach rechts, dann nach links.</summary>
        public void Probe() => probe = 1.6f;
        public bool Bereit => input && input.ffbDevice >= 0 && an;
        bool Aktiv => Bereit && input.quelle == RaceInput.Quelle.Lenkrad && fokus;

        void Schritt(float dt)
        {
            if (pause || !Aktiv) return;
            float v = car.rb.linearVelocity.magnitude; var l = car.wheels[0]; var r = car.wheels[1];
            weich = Mathf.Lerp(weich, car.alignTorque / bezug * rueckstell, 1f - Mathf.Exp(-dt * 2f * Mathf.PI * 45f));
            float f = weich + Mathf.Clamp(car.frontRoadKick * 0.6f, -0.8f, 0.8f) * strasse;
            if (l.grounded || r.grounded)
            {
                float rau = Mathf.Max(l.props.roughness, r.props.roughness); rausch += v * dt * 2.7f;
                f += (Mathf.PerlinNoise(rausch, 3.3f) - 0.5f) * 2f * Mathf.Clamp01(v / 15f) * rau * 18f * strasse;
            }
            if (car.frontSlip > 1.1f && v > 3f) f += Mathf.Sin(Time.fixedTime * 2f * Mathf.PI * 38f) * Mathf.Clamp01((car.frontSlip - 1.1f) * 0.5f) * 0.1f * strasse;
            if (l.grounded && l.surface == SurfaceType.Kerb || r.grounded && r.surface == SurfaceType.Kerb) { curb += v * dt; f += (Mathf.Repeat(curb, 1f) < 0.5f ? 1f : -1f) * Mathf.Clamp01(v / 20f) * 0.12f * strasse; }
            if (car.absActive) f += Mathf.Sin(Time.fixedTime * 2f * Mathf.PI * 16f) * 0.04f * strasse;
            // Heck bricht aus: das Lenkrad zieht in Richtung Gegenlenken
            var lv = car.transform.InverseTransformDirection(car.rb.linearVelocity); float beta = lv.z > 3f ? Mathf.Atan2(lv.x, lv.z) : 0f;
            f += Mathf.Clamp(beta * 1.4f, -0.45f, 0.45f) * Mathf.Clamp01(v / 10f) * rueckstell;
            Senden(f, daempfung + (1f - Mathf.Clamp01(v / 6f)) * 0.35f);      // im Stand schwer statt zentrierend
        }

        void Senden(float f, float d)
        {
            if (probe > 0) { f = probe > 0.8f ? 0.35f : -0.35f; d = 0; }
            f -= input.SteerOver * 12f;                                          // Anschlag des Autos
            float x = float.IsNaN(f) ? 0 : f * staerke; ausgang = Mathf.Clamp((float)System.Math.Tanh(x * 1.1f) / 1.1f, -1f, 1f); uebersteuert = Mathf.Lerp(uebersteuert, Mathf.Abs(x) > 0.9f ? 1f : 0f, 0.02f);
            if (umkehren) ausgang = -ausgang; still = false; input.treiber.Kraft(ausgang); input.treiber.Daempfer(Mathf.Clamp01(d));
        }

        void Update()
        {
            if (probe > 0) probe -= Time.unscaledDeltaTime;
            if (!Aktiv && !(probe > 0 && Bereit && fokus)) { Aus(); return; }
            if (pause || !car || Time.timeScale == 0 || !car.isActiveAndEnabled || probe > 0) Senden(-input.Steer * 0.4f, 0.3f);      // Menue: leichte Feder, damit das Rad nicht schlackert
        }
        void Aus() { if (still) return; still = true; ausgang = 0; weich = 0; if (input && input.treiber != null) input.treiber.Stopp(); }
        /// <summary>Anderes Fenster vorn oder Spiel zu: nie eine Kraft stehen lassen.</summary>
        void OnApplicationFocus(bool f) { fokus = f; if (!f) Aus(); }
        void OnDisable() => Aus();
        void OnApplicationQuit() => Aus();
    }
}
