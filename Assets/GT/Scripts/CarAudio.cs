using UnityEngine;

namespace GT
{
    /// <summary>Alles, was am Auto Laerm macht: Motor (<see cref="Motorklang"/>), Turbo, Getriebe, Knallen im Schub, Wind, Rollen, Kies, Reifen, Curbs.
    /// Gerechnet wird im Tonthread; Update reicht nur Werte hinein.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class CarAudio : MonoBehaviour
    {
        public RaceCar car;
        public float volume = 0.6f;
        public bool spatial;              // Gegner: 3D-Ton
        public static volatile bool innen;        // Cockpitsicht des eigenen Autos
        [System.NonSerialized] public volatile float curb, knall;     // aus Gefuehl.cs, nur eigenes Auto
        readonly Klang k = new Klang();
        bool mul; string id;

        /// <summary>Eingaben und Rechenzustand eines Autos; ohne Unity-Objekte, damit der Test ihn direkt abhoeren kann.</summary>
        public class Klang
        {
            public volatile Motorklang motor; public volatile float rpm = 1000, max = 9000, last, tempo, schlupf, kies, dumpf = 1, curb, knall; public volatile bool strom, turbo, renn, cut, innen, eigen, aus;
            float rate = 44100, r = 1000, l, v, sl, lader, lAlt, abblas, abPh, flat, n1, n2, n3, n4, w1, w2, w3, w4, lpA, lpB, dm, gp, tp, cph, pop, popL, popT, knAlt, wander, an = 1, voll, vorher; double takt, ep, pQ, pK, pS, pP; float[] knallS, schaltS, blasS; double pC, pG, pB; float blasL; readonly Motorklang.Lauf lauf = new Motorklang.Lauf(); uint seed = 12345; int begrenz;
            public void Rate(int hz) => rate = hz;
            public void Saat(int s) { seed = (uint)s * 2654435761u + 77u; pQ = seed % 80000; pK = seed % 40000; pS = seed % 90000; }
            float Rnd() { seed = seed * 1664525u + 1013904223u; return seed / 2147483648f - 1f; }
            static float Sin(float x) => Mathf.Sin(x * 6.2831853f);
            static float Schleife(float[] x, ref double p, float schritt) { p += schritt; if (p >= x.Length) p -= x.Length; int a = (int)p, b = a + 1 == x.Length ? 0 : a + 1; float f = (float)(p - a); return x[a] * (1 - f) + x[b] * f; }
            static float Rampe(float x, float a, float b) { x = (x - a) / (b - a); return x < 0 ? 0 : x > 1 ? 1 : x * x * (3 - 2 * x); }

            /// <summary>Fuellt einen Tonblock; mit <paramref name="mal"/> (Gegner) wird multipliziert und mit halber Abtastrate gerechnet.</summary>
            public void Block(float[] d, int ch, float vol, bool mal)
            {
                float[] gQ = Tonlager.Hol(Tonlager.G.Quietschen), gK = Tonlager.Hol(Tonlager.G.Kreischen), gS = Tonlager.Hol(Tonlager.G.Kies), gC = Tonlager.Hol(Tonlager.G.Curb); var m = motor; bool bereit = m != null && m.fertig; int weit = mal ? 2 : 1, schritt = ch * weit; float dt = weit / rate, mx = max, ziel = rpm, lz = last, vz = tempo, sz = schlupf, ks = kies, cu = curb, kn = knall; bool el = strom, tu = turbo, re = renn, inn = innen && eigen, eig = eigen;
                float aRpm = 1 - Mathf.Exp(-dt * 90), aL = 1 - Mathf.Exp(-dt * 45), aS = 1 - Mathf.Exp(-dt * 14), aD = 1 - Mathf.Exp(-6.2832f * (inn ? 2300f : 700f + 17000f * dumpf) * dt);
                float vq = Mathf.Clamp01(vz / 85f), wind = eig ? vq * vq * (inn ? 0.20f : 0.30f) : 0, roll = Mathf.Clamp01(vz / 30f) * (0.055f + 0.05f * vq), aW = 1 - Mathf.Exp(-6.2832f * (260 + 900 * vq) * dt);
                // winzige Restwerte abschneiden: mit ihnen rechnen Prozessoren um ein Vielfaches langsamer
                if (l < 1e-6f) l = 0; if (sl < 1e-6f) sl = 0; if (v < 1e-6f) v = 0; if (pop < 1e-6f) pop = 0; if (lader < 1e-6f) lader = 0; if (lAlt < 1e-6f) lAlt = 0; if (an < 1e-6f) an = 0; if (Mathf.Abs(dm) < 1e-9f) dm = 0; if (Mathf.Abs(lpB) < 1e-9f) lpB = 0;
                float fahrt = Rampe(v, 3, 10), fahrtS = Rampe(v, 0.5f, 22), getr = re && !el ? Rampe(v, 4, 40) * 0.022f * (inn ? 1.9f : 1f) : 0, elF = Rampe(v, 0.3f, 9);
                if (bereit && !el) lauf.Setze(m, takt, r);
                for (int i = 0; i + schritt <= d.Length; i += schritt)
                {
                    r += (ziel - r) * aRpm; bool grenze = r > mx - 60 && lz > 0.5f; if (grenze) begrenz++; else begrenz = 0;
                    bool zu = cut || grenze && (begrenz / (int)(0.028f / dt) & 1) == 1; l += ((zu ? 0 : lz) - l) * aL; v += (vz - v) * aS; sl += (sz - sl) * aS; an += ((aus ? 0 : 1) - an) * aS;
                    float n = Rnd(), s = 0, rn = r / mx; n1 += (n - n1) * 0.15f; n2 += (n - n2) * 0.45f; n3 += (n1 - n3) * 0.03f;
                    if (el)
                    {
                        // Elektro: Pole des Motors, Zahnraeder, leises Pfeifen des Umrichters
                        ep += r / 60.0 * dt; if (ep > 1e5) ep -= 1e5; float p = (float)(ep % 1.0), g = 0.16f + 0.84f * l;
                        s = (Sin(p * 4) * 0.20f + Sin(p * 8) * 0.12f + Sin(p * 12 + Sin(p) * 0.08f) * 0.09f + Sin(p * 23) * 0.045f) * g * elF + Sin((float)((ep * 7) % 1.0)) * 0.05f * g + n1 * 0.12f * l * rn; s *= 1.7f;
                    }
                    else if (bereit)
                    {
                        double dk = r / 120.0 * dt; takt += dk; voll += (1 - voll) * dt * 3; s = lauf.Weiter(dk, r, l) * (0.62f + 0.48f * rn) * voll;
                    }
                    if (tu)
                    {
                        lader += ((0.12f + 0.88f * l) * rn - lader) * dt * (l > lader ? 2.6f : 4.5f); tp += (2200 + 7000 * lader) * dt; if (tp > 1) tp -= 1; s += (Sin(tp) * 0.020f + (n - n2) * 0.028f) * lader * lader;
                        if (lAlt - l > 0.25f && lader > 0.35f && abblas < 0.05f) { abblas = lader; blasS = Tonlager.Hol(Tonlager.G.Abblasen); blasL = lader; pB = 0; } lAlt += (l - lAlt) * dt * 9; if (abblas > 0.002f) { abblas -= abblas * dt * 7; abPh += 26 * dt; if (abPh > 1) abPh -= 1; s += (n2 - n1) * abblas * (0.20f + 0.10f * Sin(abPh)); }
                        if (blasS != null) { int a = (int)pB; if (a >= blasS.Length) blasS = null; else { s += blasS[a] * blasL * (inn ? 0.16f : 0.24f); pB += 44100 * dt * 1.15f; } }
                    }
                    if (getr > 1e-5f) { gp += v * 21f * dt; if (gp > 1) gp -= 1; s += (Sin(gp) + 0.4f * Sin(gp * 2)) * getr * (0.5f + 0.5f * l); }      // gerade verzahntes Getriebe
                    // Schub: einzelne Knaller im Auspuff, dazu der Knall beim Schalten (Gefuehl.cs)
                    if (re && !el && l < 0.12f && rn > 0.45f && n > 0.9999f) { popL = 0.25f + 0.55f * Mathf.Abs(Rnd()); }
                    if (kn > 0.7f && knAlt < 0.4f) { popL = 0.9f; if (eig) { schaltS = Tonlager.Hol(Tonlager.G.Schalten); pG = 0; } } knAlt = kn; if (popL > 0 && gQ != null) { knallS = Tonlager.Hol(Tonlager.G.Knall, (int)(seed >> 28 & 3)); pP = 0; pop = popL; popL = 0; popT = (0.8f + 0.35f * Mathf.Abs(Rnd())) * 44100 * dt; }
                    if (knallS != null) { int a = (int)pP; if (a + 1 >= knallS.Length) knallS = null; else { float fr = (float)(pP - a); s += (knallS[a] * (1 - fr) + knallS[a + 1] * fr) * pop * (inn ? 0.55f : 0.8f); pP += popT; } }
                    if (schaltS != null) { int a = (int)pG; if (a >= schaltS.Length) schaltS = null; else { s += schaltS[a] * (inn ? 0.42f : 0.16f) * (re ? 1f : 0.45f); pG += 44100 * dt; } }
                    s *= an; dm += (s - dm) * aD; lpB += (dm - lpB) * aD; s = inn ? lpB * 1.25f : lpB;
                    // Reifen (Aufnahmen): leises Quietschen an der Haftgrenze, darueber Kreischen; Tempo und Zufall ziehen die Tonhoehe
                    float qu = sl > 0.95f ? Rampe(sl, 0.95f, 1.9f) * fahrt * (1 - ks) : 0;
                    if (qu > 0.004f && gQ != null)
                    {
                        wander += (Rnd() - wander) * 0.0009f; float kr = Rampe(sl, 1.5f, 2.6f), ton = (0.86f + v * 0.0035f + 5 * wander) * 44100 * dt;
                        s += (Schleife(gQ, ref pQ, ton) * (1 - kr * 0.7f) + Schleife(gK, ref pK, ton) * kr) * qu * (inn ? 0.75f : 1.15f);
                    }
                    // Rollen, Kies (Aufnahme)
                    s += n3 * roll * 9f * (1 - 0.5f * ks); if (ks > 0.02f && gS != null) s += Schleife(gS, ref pS, (0.8f + 0.012f * v) * 44100 * dt) * ks * fahrtS * 4f;
                    if (cu > 0.01f) { cph += Mathf.Clamp(v / 1.1f, 12f, 62f) * dt; if (cph > 1) cph -= 1; s += ((float)System.Math.Tanh(Sin(cph) * 3f) * 0.12f + n1 * 0.7f * (cph < 0.35f ? 1f : 0.2f)) * cu; if (gC != null) s += Schleife(gC, ref pC, Mathf.Clamp(v / 50f, 0.3f, 1.35f) * 44100 * dt) * cu * 1.1f; }
                    // Fahrtwind, links und rechts verschieden, mit Boeen
                    float s2 = s; if (wind > 0.001f) { float nb = Rnd(); w1 += (n - w1) * aW; w2 += (w1 - w2) * aW; w3 += (nb - w3) * aW; w4 += (w3 - w4) * aW; flat += (Rnd() - flat) * 0.00012f; float b = wind * (1 + 14 * flat) * 2.6f; s += (w1 - w2 * 0.6f) * b; s2 += (w3 - w4 * 0.6f) * b; }
                    s = Weich(s * vol * 1.25f); s2 = Weich(s2 * vol * 1.25f);
                    if (mal) { float mitte = (vorher + s) * 0.5f; vorher = s; for (int c = 0; c < ch; c++) { d[i + c] *= mitte; d[i + ch + c] *= s; } } else for (int c = 0; c < ch; c++) d[i + c] = c == 1 ? s2 : s;
                }
            }
            static float Weich(float x) => x / Mathf.Sqrt(1 + x * x);      // begrenzt ohne harte Kante
        }

        void Start()
        {
            Tonlager.Laden(); k.Rate(AudioSettings.outputSampleRate); k.Saat(GetInstanceID());
            var src = GetComponent<AudioSource>(); src.playOnAwake = false; src.loop = true; src.spatialBlend = spatial ? 1f : 0f;
            if (spatial)
            {
                // 3D-Ton fuer Gegner: konstanter Clip (1,0), den der Filter mit dem Signal multipliziert -> Abstand/Richtung wirken
                src.minDistance = 7f; src.maxDistance = 260f; src.rolloffMode = AudioRolloffMode.Logarithmic; src.dopplerLevel = 0.8f; src.spread = 25;
                var ones = new float[4410]; for (int i = 0; i < ones.Length; i++) ones[i] = 1f;
                var clip = AudioClip.Create("eins", ones.Length, 1, 44100, false); clip.SetData(ones, 0); src.clip = clip; mul = true;
            }
            src.Play(); volume = PlayerPrefs.GetFloat("audio.vol", volume) * (spatial ? 0.85f : 1f); Update();
        }

        void Update()
        {
            if (!car) return;
            if (car.spec != null && id != car.spec.id) { var s = car.spec; id = s.id; k.motor = Motorklang.Hol(s); k.turbo = Motorklang.TurboVon(s); k.renn = s.cls != "strasse" && s.cls != "muscle" && s.cls != "sport" && s.cls != "super"; }
            k.rpm = car.rpm; k.max = car.limiterRpm; k.strom = car.strom; k.eigen = !spatial; k.innen = innen; k.aus = car.kaputt; k.last = car.kaputt ? 0 : car.throttleIn; k.tempo = car.rb.linearVelocity.magnitude;
            k.schlupf = car.avgSlip; k.kies = car.wheels[0].grounded ? Mathf.Clamp01(car.wheels[0].props.dustAmount) : 0; k.cut = car.shiftCut; k.curb = curb; k.knall = knall;
            if (spatial && Camera.main) k.dumpf = Mathf.Exp(-Vector3.Distance(Camera.main.transform.position, transform.position) / 70f) * (innen ? 0.45f : 1f);
            AudioListener.pause = Time.timeScale == 0;
        }

        void OnAudioFilterRead(float[] data, int channels) => k.Block(data, channels, volume, mul);
    }
}
