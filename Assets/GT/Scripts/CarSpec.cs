using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    public class CarClass
    {
        public string id, name, info;
        public Color color;
    }

    /// <summary>
    /// Technische Daten eines Autos. Daraus entstehen Fahrphysik (RaceCar.ApplySpec), das passende Tempoprofil fuer KI,
    /// Bremshilfe und Ideallinie sowie die Werte in der Fahrzeugauswahl.
    /// </summary>
    public class CarSpec
    {
        public string id, name, cls, info;
        public float kw, limiter, mass, front;      // Leistung, Drehzahlgrenze, Masse, Lastanteil Vorderachse
        public float drive;                         // Antriebsanteil hinten: 1 Heck, 0 Front, dazwischen Allrad
        public float downforce, drag, grip;         // Abtrieb/Luftwiderstand je (m/s)^2, Grip relativ zum GT3-Slick
        public float vFirst;                        // Tempo im 1. Gang an der Drehzahlgrenze (km/h)
        public int gears = 6, cyl = 6;
        public float stiff = 1f, cgY = 0.30f, idle = 1000f;
        public float ai = 1f;                       // KI-Tempo: gleicht aus, dass die KI viel Abtrieb nicht voll nutzt
        public float[] ratios; public float final;  // feste Uebersetzung (sonst aus vFirst und Endtempo berechnet)
        public Color color;                         // Werkslackierung

        public int Ps => Mathf.RoundToInt(kw * 1.36f);
        public string DriveName => drive >= 1f ? "Heck" : drive <= 0f ? "Front" : "Allrad";
        const float Loss = 0.94f;                   // nutzbare Leistung im Mittel ueber das Drehzahlband
        float PowerW => kw * 1000f * Loss;
        /// <summary>Endgeschwindigkeit m/s aus Leistung und Luftwiderstand.</summary>
        public float VMax => Mathf.Pow(PowerW * 0.93f / drag, 1f / 3f) * 0.97f;
        // Anteil der Haftung, der beim Beschleunigen nutzbar ist (Radlast der Antriebsachse)
        float Traction => drive >= 1f ? 0.58f : drive <= 0f ? 0.46f : 0.9f;

        /// <summary>Uebersetzungen: Gangtempo waechst gleichmaessig vom 1. Gang bis knapp ueber das Endtempo.</summary>
        public float[] MakeGears(float wheelRadius, out float finalDrive)
        {
            if (ratios != null) { finalDrive = final; return ratios; }
            finalDrive = 3.4f;
            var g = new float[gears];
            float wl = limiter / 9.549f, v1 = vFirst / 3.6f, vt = VMax * 1.05f;
            for (int i = 0; i < gears; i++) g[i] = wl * wheelRadius / Mathf.Lerp(v1, vt, i / (gears - 1f)) / finalDrive;
            return g;
        }

        public float t100;                          // im Fahrtest gemessene Zeit 0-100 km/h (s)
        /// <summary>Querbeschleunigung in g bei 150 km/h.</summary>
        public float LatG => 1.5f * grip * (1f + downforce * 1736f / (mass * 9.81f));

        /// <summary>Tempoprofil dieses Autos auf der Ideallinie der Strecke.</summary>
        public float[] Profile(Track t) =>
            cls == "gt3" ? t.SpeedProfile(1.38f) : t.SpeedProfile(1.38f * grip, mass, downforce, drag, PowerW * 0.95f, VMax, Traction);
    }

    public static class CarSpecs
    {
        public static readonly CarClass[] Classes =
        {
            new CarClass { id = "strasse", name = "Straße", color = new Color(0.45f, 0.75f, 0.40f), info = "Serienautos mit Straßenreifen. Gutmütig, ideal zum Lernen." },
            new CarClass { id = "muscle", name = "Muscle Cars", color = new Color(0.95f, 0.60f, 0.20f), info = "Viel Hubraum, viel Gewicht, wenig Kurvengrip." },
            new CarClass { id = "sport", name = "Sportwagen", color = new Color(0.95f, 0.45f, 0.65f), info = "Schnelle Straßenautos mit Sportreifen und rund 300 PS." },
            new CarClass { id = "touren", name = "Tourenwagen", color = new Color(0.30f, 0.65f, 0.95f), info = "Leichte Renner auf Slicks mit kleinem Heckflügel." },
            new CarClass { id = "super", name = "Supersportler", color = new Color(0.90f, 0.25f, 0.30f), info = "Extreme Leistung mit Straßenzulassung." },
            new CarClass { id = "gt3", name = "GT3", color = new Color(1.00f, 0.80f, 0.20f), info = "Rennwagen mit Slicks und viel Abtrieb." },
            new CarClass { id = "proto", name = "Prototyp", color = new Color(0.70f, 0.45f, 0.95f), info = "Langstrecken-Prototypen: leicht und mit sehr viel Abtrieb." },
            new CarClass { id = "formel", name = "Formel", color = new Color(0.25f, 0.85f, 0.80f), info = "Offene Räder, höchste Kurventempi. Nichts für Anfänger." },
        };

        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static readonly CarSpec[] All =
        {
            new CarSpec { id = "Kompakt", t100 = 6.5f, name = "Falke 200", cls = "strasse", kw = 150, limiter = 7000, mass = 1240, front = 0.60f, drive = 0, cyl = 4,
                downforce = 0.15f, drag = 0.42f, grip = 0.80f, vFirst = 58, stiff = 0.55f, cgY = 0.38f, color = C(0.90f, 0.48f, 0.05f),
                info = "Kompakter Fronttriebler mit Turbomotor. Schiebt am Limit über die Vorderräder, dreht sich fast nie." },
            new CarSpec { id = "Roadster", t100 = 5.9f, name = "Brisa Roadster", cls = "strasse", kw = 142, limiter = 7500, mass = 1120, front = 0.50f, drive = 1, cyl = 4,
                downforce = 0.12f, drag = 0.41f, grip = 0.80f, vFirst = 60, stiff = 0.55f, cgY = 0.33f, color = C(0.05f, 0.25f, 0.75f),
                info = "Leichter Zweisitzer mit Mittelmotor. Wenig Leistung, dafür flink in jeder Kurve." },
            new CarSpec { id = "Mieze", t100 = 6.6f, name = "Mieze", cls = "strasse", kw = 140, limiter = 7000, mass = 1190, front = 0.60f, drive = 0, cyl = 4,
                downforce = 0.15f, drag = 0.42f, grip = 0.80f, vFirst = 58, stiff = 0.55f, cgY = 0.38f, color = C(1.00f, 0.42f, 0.66f),
                info = "Das Katzenauto: Ohren auf dem Dach, Schnurrhaare am Bug, Schwanz am Heck. Schnurrt brav, kratzt aber in Kurven." },
            new CarSpec { id = "Maunz", t100 = 6.6f, name = "Kater Maunz", cls = "strasse", kw = 138, limiter = 7200, mass = 1080, front = 0.56f, drive = 0, cyl = 4,
                downforce = 0.15f, drag = 0.44f, grip = 0.80f, vFirst = 58, stiff = 0.6f, cgY = 0.36f, color = C(0.95f, 0.36f, 0.04f),
                info = "Ein ganzer Katerkopf auf vier Pfoten: grüne Schlitzaugen, Reißzähne, Tigerstreifen. Kurz, wendig und immer hungrig." },
            new CarSpec { id = "Knirps", t100 = 7.0f, name = "Knirps 67", cls = "strasse", kw = 88, limiter = 7600, mass = 720, front = 0.62f, drive = 0, cyl = 4, gears = 5,
                downforce = 0.10f, drag = 0.36f, grip = 0.82f, vFirst = 56, stiff = 0.6f, cgY = 0.34f, color = C(0.04f, 0.28f, 0.16f),
                info = "Drei Meter Auto, 720 Kilo, null Respekt. Klebt den Großen in der Kurve an der Stoßstange." },
            new CarSpec { id = "Drift", t100 = 6.3f, name = "Hachiko GT", cls = "strasse", kw = 118, limiter = 7800, mass = 960, front = 0.53f, drive = 1, cyl = 4, gears = 5,
                downforce = 0.12f, drag = 0.38f, grip = 0.79f, vFirst = 58, stiff = 0.6f, cgY = 0.36f, color = C(0.92f, 0.92f, 0.90f),
                info = "Leichtes Coupé aus den Achtzigern mit Heckantrieb. Wer es quer mag, ist hier richtig." },
            new CarSpec { id = "Phoenix", t100 = 4.5f, name = "Phönix V8", cls = "muscle", kw = 305, limiter = 6600, mass = 1570, front = 0.55f, drive = 1, cyl = 8, gears = 6,
                downforce = 0.30f, drag = 0.48f, grip = 0.83f, vFirst = 76, stiff = 0.65f, cgY = 0.35f, color = C(0.78f, 0.05f, 0.05f), idle = 850,
                info = "Flacher Keil der Neunziger mit großem V8. Etwas leichter und windschlüpfiger als die alten Broncos." },
            new CarSpec { id = "Muscle", t100 = 4.7f, name = "Bronco Sixty-Nine", cls = "muscle", kw = 316, limiter = 6500, mass = 1660, front = 0.54f, drive = 1, cyl = 8, gears = 5,
                downforce = 0.2f, drag = 0.52f, grip = 0.82f, vFirst = 78, stiff = 0.6f, cgY = 0.38f, color = C(0.90f, 0.75f, 0.05f), idle = 850,
                info = "Klassischer V8 mit langer Haube. Auf der Geraden stark, in der Kurve schwer." },
            new CarSpec { id = "MuscleS", t100 = 4.7f, name = "Bronco Stripe R", cls = "muscle", kw = 338, limiter = 6800, mass = 1690, front = 0.54f, drive = 1, cyl = 8, gears = 5,
                downforce = 0.35f, drag = 0.55f, grip = 0.82f, vFirst = 80, stiff = 0.7f, cgY = 0.36f, color = C(0.62f, 0.66f, 0.72f), idle = 850,
                info = "Die scharfe Version: mehr Leistung, strafferes Fahrwerk, noch längere Haube." },
            new CarSpec { id = "Tuner", t100 = 4.9f, name = "Kestrel RS4", cls = "sport", kw = 206, limiter = 7600, mass = 1360, front = 0.53f, drive = 1, cyl = 6,
                downforce = 0.30f, drag = 0.43f, grip = 0.86f, vFirst = 66, stiff = 0.7f, cgY = 0.35f, color = C(0.62f, 0.70f, 0.55f),
                info = "Getunte Sportlimousine mit Reihensechser und Heckantrieb. Gutmütig, lässt sich schön am Gas lenken." },
            new CarSpec { id = "Mittelmotor", t100 = 5.0f, name = "Tenno M", cls = "sport", kw = 206, limiter = 8000, mass = 1330, front = 0.42f, drive = 1, cyl = 6,
                downforce = 0.35f, drag = 0.40f, grip = 0.88f, vFirst = 68, stiff = 0.75f, cgY = 0.31f, color = C(0.75f, 0.03f, 0.04f),
                info = "Mittelmotor-Klassiker aus Japan. Dreht hoch, lenkt sofort ein, braucht eine ruhige Hand." },
            new CarSpec { id = "Coupe", t100 = 4.8f, name = "Kaito R", cls = "sport", kw = 243, limiter = 8000, mass = 1540, front = 0.55f, drive = 0.62f, cyl = 6, gears = 6,
                downforce = 0.40f, drag = 0.46f, grip = 0.87f, vFirst = 68, stiff = 0.75f, cgY = 0.34f, color = C(0.03f, 0.18f, 0.62f),
                info = "Turbo-Coupé mit Allrad. Schwer, aber unschlagbar beim Herausbeschleunigen." },
            new CarSpec { id = "Boxer", t100 = 4.8f, name = "Stella S", cls = "sport", kw = 200, limiter = 7800, mass = 1290, front = 0.45f, drive = 1, cyl = 6,
                downforce = 0.32f, drag = 0.40f, grip = 0.88f, vFirst = 67, stiff = 0.72f, cgY = 0.32f, color = C(0.95f, 0.70f, 0.05f),
                info = "Zweisitzer mit Mittelmotor. Ausgewogen wie kaum ein anderer, verzeiht auch einen zu späten Bremspunkt." },
            new CarSpec { id = "Keil", t100 = 4.9f, name = "Strega 70", cls = "sport", kw = 235, limiter = 7000, mass = 1420, front = 0.42f, drive = 1, cyl = 8, gears = 5,
                downforce = 0.25f, drag = 0.44f, grip = 0.86f, vFirst = 72, stiff = 0.7f, cgY = 0.31f, color = C(0.85f, 0.32f, 0.04f), idle = 850,
                info = "Italienische Linie, amerikanischer V8 im Rücken. Auf der Geraden stark, am Kurvenausgang mit Gefühl fahren." },
            new CarSpec { id = "Rallye", t100 = 4.1f, name = "Raiko Evo", cls = "touren", kw = 250, limiter = 7600, mass = 1300, front = 0.58f, drive = 0.55f, cyl = 4, gears = 6,
                downforce = 0.80f, drag = 0.52f, grip = 0.93f, vFirst = 76, stiff = 0.85f, cgY = 0.32f, color = C(0.95f, 0.75f, 0.05f), idle = 1300,
                info = "Rallye-Limousine mit Turbo und Allrad auf Slicks. Zieht dich aus jeder engen Kurve heraus." },
            new CarSpec { id = "KompaktCup", t100 = 4.5f, name = "Falke Cup", cls = "touren", kw = 257, limiter = 7500, mass = 1200, front = 0.60f, drive = 0, cyl = 4,
                downforce = 0.85f, drag = 0.50f, grip = 0.95f, vFirst = 78, stiff = 0.9f, cgY = 0.31f, color = C(0.10f, 0.65f, 0.35f), idle = 1300,
                info = "Tourenwagen mit Frontantrieb, Slicks und Heckflügel. Spät bremsen, früh ans Gas." },
            new CarSpec { id = "Limousine", t100 = 3.9f, name = "Regent TC", cls = "touren", kw = 265, limiter = 8000, mass = 1250, front = 0.51f, drive = 1, cyl = 6,
                downforce = 0.85f, drag = 0.50f, grip = 0.93f, vFirst = 80, stiff = 0.9f, cgY = 0.31f, color = C(0.85f, 0.87f, 0.90f), idle = 1300,
                info = "Renn-Limousine mit Heckantrieb. Ausgewogen und schnell aus engen Kurven heraus." },
            new CarSpec { id = "Sport", t100 = 3.3f, name = "Vento GTS", cls = "super", kw = 478, limiter = 8500, mass = 1400, front = 0.43f, drive = 1, cyl = 12, gears = 7,
                downforce = 1.0f, drag = 0.52f, grip = 0.95f, vFirst = 85, stiff = 0.85f, cgY = 0.30f, color = C(0.75f, 0.04f, 0.03f), idle = 1000,
                info = "Mittelmotor-Sportler mit großem Flügel. Direkt, laut und hinten lebhaft." },
            new CarSpec { id = "Rosso", t100 = 3.2f, name = "Ghepardo 12", cls = "super", kw = 450, limiter = 8000, mass = 1450, front = 0.42f, drive = 1, cyl = 12, gears = 6,
                downforce = 0.95f, drag = 0.52f, grip = 0.95f, vFirst = 86, stiff = 0.85f, cgY = 0.30f, color = C(0.80f, 0.03f, 0.03f),
                info = "Achtziger-Ikone mit Zwölfzylinder und breitem Heck, technisch auf den heutigen Stand gebracht." },
            new CarSpec { id = "Klassik", t100 = 2.9f, name = "Aurora 67 LM", cls = "super", kw = 370, limiter = 8200, mass = 1020, front = 0.42f, drive = 1, cyl = 8, gears = 6,
                downforce = 0.80f, drag = 0.46f, grip = 0.94f, vFirst = 84, stiff = 0.85f, cgY = 0.27f, color = C(0.05f, 0.20f, 0.12f), idle = 1200,
                info = "Langstrecken-Renner aus den Sechzigern. Federleicht und schnell, aber nichts für grobe Lenkbewegungen." },
            new CarSpec { id = "Hyper", t100 = 2.8f, name = "Concept H", cls = "super", kw = 588, limiter = 9000, mass = 1660, front = 0.45f, drive = 0.62f, cyl = 12, gears = 7,
                downforce = 1.0f, drag = 0.54f, grip = 0.93f, vFirst = 90, stiff = 0.85f, cgY = 0.29f, color = C(0.55f, 0.02f, 0.06f), idle = 1000,
                info = "Zwölfzylinder mit Allrad und mittigem Fahrersitz. Beschleunigt aus jeder Kurve wie ein Katapult." },
            new CarSpec { id = "Porsche992", t100 = 3.2f, name = "Porsche 911 GT3 R", cls = "gt3", kw = 415, limiter = 9000, mass = 1300, front = 0.44f, drive = 1, cyl = 6,
                downforce = 1.8f, drag = 0.54f, grip = 1f, vFirst = 98, stiff = 1f, cgY = 0.30f, idle = 1500, color = C(0.95f, 0.95f, 0.95f),
                ratios = new[] { 3.15f, 2.30f, 1.82f, 1.50f, 1.27f, 1.10f }, final = 3.4f,
                info = "Heckmotor-Rennwagen für die Langstrecke. Viel Traktion, stabil beim Bremsen." },
            new CarSpec { id = "Prototyp", t100 = 2.7f, name = "Aero P2", cls = "proto", kw = 440, limiter = 9000, mass = 1000, front = 0.47f, drive = 1, cyl = 8, gears = 7,
                downforce = 3.0f, drag = 0.60f, grip = 1.05f, vFirst = 100, ai = 1.06f, stiff = 1.4f, cgY = 0.24f, idle = 1700, color = C(0.10f, 0.25f, 0.65f),
                info = "Geschlossener Prototyp. Je schneller du fährst, desto fester klebt er auf der Straße." },
            new CarSpec { id = "Formel", t100 = 2.5f, name = "Monoposto F", cls = "formel", kw = 500, limiter = 12000, mass = 780, front = 0.46f, drive = 1, cyl = 10, gears = 8,
                downforce = 3.5f, drag = 0.72f, grip = 1.10f, vFirst = 100, ai = 1.03f, stiff = 1.6f, cgY = 0.20f, idle = 3000, color = C(0.85f, 0.05f, 0.04f),
                info = "Einsitzer mit freistehenden Rädern. Bremst und lenkt so hart, dass dir die Strecke kürzer vorkommt." },
        };

        public static CarSpec Get(string id) { foreach (var s in All) if (s.id == id) return s; return id == "Porsche992" ? All[0] : Get("Porsche992"); }
        public static CarClass Class(string id) { foreach (var c in Classes) if (c.id == id) return c; return Classes[0]; }
        public static List<CarSpec> InClass(string cls) { var l = new List<CarSpec>(); foreach (var s in All) if (s.cls == cls) l.Add(s); return l; }
    }
}
