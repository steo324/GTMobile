using UnityEngine;

namespace GT
{
    /// <summary>Synthetischer Motor- und Untergrundsound (kein Sample noetig): 4-Zylinder-Zuendfrequenz mit Obertoenen,
    /// Ansaug-/Turbo-Rauschen und Schotter-/Reifengeraeusch abhaengig von Tempo und Schlupf.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class CarAudio : MonoBehaviour
    {
        public RaceCar car;
        public float volume = 0.6f;
        public bool spatial;              // Gegner: 3D-Ton, leiser
        volatile float rpm = 1000, load, speed, slip, surfaceNoise, cut;
        volatile float fire = 3f;         // Zuendungen je Umdrehung (halbe Zylinderzahl)
        [System.NonSerialized] public volatile float curb, knall; float cph;     // aus Gefuehl.cs, nur eigenes Auto
        double phase;
        volatile bool mul, strom;
        float lp1, lp2, brown, rate;
        uint seed = 12345;

        void Start()
        {
            rate = AudioSettings.outputSampleRate;
            var src = GetComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = spatial ? 1f : 0f;
            if (spatial)
            {
                // 3D-Ton fuer Gegner: konstanter Clip (1,0), den der Filter mit dem Motorsignal multipliziert -> Abstand/Richtung wirken
                src.minDistance = 6f; src.maxDistance = 220f; src.rolloffMode = AudioRolloffMode.Logarithmic; src.dopplerLevel = 0.6f;
                var ones = new float[4410]; for (int i = 0; i < ones.Length; i++) ones[i] = 1f;
                var clip = AudioClip.Create("eins", ones.Length, 1, 44100, false); clip.SetData(ones, 0);
                src.clip = clip;
                mul = true;
            }
            src.Play();
            volume = PlayerPrefs.GetFloat("audio.vol", volume) * (spatial ? 0.8f : 1f);
        }

        void Update()
        {
            if (!car) return;
            rpm = car.rpm; fire = car.cylinders * 0.5f; strom = car.strom;
            load = Mathf.Lerp(load, car.kaputt ? 0 : car.throttleIn, Time.deltaTime * 10f);
            speed = car.rb.linearVelocity.magnitude;
            slip = Mathf.Lerp(slip, car.avgSlip, Time.deltaTime * 8f);
            var p = car.wheels[0].props;
            surfaceNoise = p.dustAmount;
            cut = car.shiftCut || car.rpm >= car.limiterRpm - 5 ? 1 : 0;
            AudioListener.pause = Time.timeScale == 0;
        }

        float Rand()
        {
            seed = seed * 1664525u + 1013904223u;
            return (seed >> 9) / 4194304f - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (rate <= 0) return;
            float f = rpm / 60f * fire;    // Zuendungen pro Sekunde
            float l = load, sp = speed, sl = slip, sn = surfaceNoise;
            bool el = strom; float vol = volume, an = Mathf.Clamp01(rpm / 500f);     // Motor aus (Totalschaden): nur noch Rollen und Wind
            for (int i = 0; i < data.Length; i += channels)
            {
                phase += f / rate;
                if (phase > 1e6) phase -= 1e6;
                float ph = (float)(phase % 1.0) * Mathf.PI * 2f;
                // Grundton + Obertoene, unter Last rauer
                float e = Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2) * 0.35f + Mathf.Sin(ph * 0.5f) * (0.35f + 0.2f * l)
                        + Mathf.Sin(ph * 3) * 0.18f * l + Mathf.Sin(ph * 4) * 0.08f;
                // Puls pro Zuendung
                float pulse = Mathf.Pow(Mathf.Max(0, Mathf.Sin(ph)), 6f) * (0.5f + l);
                e += pulse;
                float n = Rand();
                // Elektromotor: reine, hohe Toene statt Zuendungen, unter Last lauter
                if (el) e = (Mathf.Sin(ph) * 0.35f + Mathf.Sin(ph * 2) * 0.16f + Mathf.Sin(ph * 3) * 0.10f) * (0.22f + 0.6f * l) * Mathf.Clamp01(sp / 6f + l * 0.4f);
                e = (float)System.Math.Tanh(e * (0.9f + l * 1.6f)) * (0.35f + l * 0.4f) * (cut > 0 ? 0.55f : 1f) * an;
                // Turbo / Ansaugen
                lp1 += (n - lp1) * 0.15f;
                float intake = lp1 * l * 0.12f * Mathf.Clamp01(rpm / 8000f);
                // Untergrund: braunes Rauschen + Prasseln
                brown = Mathf.Clamp(brown + n * 0.04f, -1, 1) * 0.995f;
                float grav = brown * Mathf.Clamp01(sp / 25f) * 0.35f * (0.4f + sn);
                lp2 += (n - lp2) * 0.6f;
                float crackle = (n > 0.985f ? 1f : 0f) * Mathf.Clamp01(sp / 20f) * sn * 0.4f;
                float squeal = Mathf.Sin(ph * 7.3f) * Mathf.Clamp01((sl - 1.2f) * 0.5f) * 0.05f * (1f - sn);
                // Curb: tiefes Rattern im Takt der Rippen; Fehlzuendung: kurzer trockener Knall
                float ku = curb, kn = knall, ratter = 0;
                if (ku > 0.01f) { cph += Mathf.Clamp(sp / 1.1f, 12f, 62f) / rate; if (cph > 1) cph -= 1; ratter = ((float)System.Math.Tanh(Mathf.Sin(cph * 6.2832f) * 3f) * 0.42f + lp1 * 1.1f * (cph < 0.35f ? 1f : 0.2f)) * ku; }
                float s = (e * 0.55f + intake + grav + crackle + squeal + ratter + (lp2 * 0.9f + brown * 0.8f) * kn * kn) * vol;
                if (s > 0.98f) s = 0.98f; else if (s < -0.98f) s = -0.98f;
                for (int c = 0; c < channels; c++) data[i + c] = mul ? s * data[i + c] : s;
            }
        }
    }
}
