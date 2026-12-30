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
        public string id, name, cls, info; public bool nurSpieler, strom;      // nurSpieler: faehrt nie als KI oder Verkehr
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
        /// <summary>Einsitzer mit freistehenden Raedern: keine Kotfluegel, Fahrerauge bleibt unter dem Halo.</summary>
        public bool Offen => cls == "formel" || cls == "indy" || cls == "klassik" || cls == "elektro";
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
        public float[] Profile(Track t, float mu = 1.38f, float bremse = 0.72f) =>
            id == "Porsche992" ? t.SpeedProfile(mu, bremse: bremse) : t.SpeedProfile(mu * grip, mass, downforce, drag, PowerW * 0.95f, VMax, Traction, bremse);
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
            new CarClass { id = "gt4", name = "GT4", color = new Color(0.55f, 0.85f, 0.95f), info = "Seriennahe Rennwagen: Slicks, wenig Abtrieb, viel Gefühl. Der Einstieg in den GT-Sport." },
            new CarClass { id = "gt3", name = "GT3", color = new Color(1.00f, 0.80f, 0.20f), info = "Rennwagen mit Slicks und viel Abtrieb." },
            new CarClass { id = "proto", name = "LMP2", color = new Color(0.70f, 0.45f, 0.95f), info = "Langstrecken-Prototypen: leicht und mit sehr viel Abtrieb." },
            new CarClass { id = "hyper", name = "Hypercar", color = new Color(1.00f, 0.35f, 0.75f), info = "Die Spitze der Langstrecke: Le-Mans-Hypercars und GTP mit Hybridantrieb." },
            new CarClass { id = "formel", name = "Formel", color = new Color(0.25f, 0.85f, 0.80f), info = "Offene Räder, höchste Kurventempi. Nichts für Anfänger." },
            new CarClass { id = "indy", name = "Oval-Formel", color = new Color(0.20f, 0.55f, 1.00f), info = "Einsitzer für Steilkurven: wenig Flügel, über 340 km/h, Rad an Rad." },
            new CarClass { id = "stock", name = "Stock Car", color = new Color(1.00f, 0.50f, 0.15f), info = "Anderthalb Tonnen, V8, fünf Gänge. Zu Hause auf dem Oval, im Pulk und im Windschatten." },
            new CarClass { id = "elektro", name = "Elektro-Formel", color = new Color(0.35f, 0.95f, 1.00f), info = "Einsitzer mit Elektromotor: volle Kraft aus dem Stand, kaum Schalten." },
            new CarClass { id = "klassik", name = "Klassik-Formel", color = new Color(0.85f, 0.70f, 0.35f), info = "Monoposti vergangener Jahrzehnte. Leicht, stark, ohne Netz und doppelten Boden." },
            new CarClass { id = "rallye", name = "Rallye-Klassiker", color = new Color(0.60f, 0.85f, 0.35f), info = "Rallye-Helden von den Sechzigern bis zu den Neunzigern. Quer ist hier auch schnell." },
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
            new CarSpec { id = "Citrin", t100 = 2.7f, name = "Citrin V8", cls = "super", kw = 560, limiter = 8800, mass = 1480, front = 0.43f, drive = 1, cyl = 8, gears = 7,
                downforce = 1.05f, drag = 0.52f, grip = 0.94f, vFirst = 92, stiff = 0.9f, cgY = 0.27f, color = C(0.92f, 0.62f, 0.02f), idle = 1000,
                info = "Mittelmotor-Hypercar mit V8: Jede Fläche ist berechnet statt gezeichnet. Flach, breit und sehr bissig auf der Hinterachse." },
            new CarSpec { id = "Hyper", t100 = 2.8f, name = "Concept H", cls = "super", kw = 588, limiter = 9000, mass = 1660, front = 0.45f, drive = 0.62f, cyl = 12, gears = 7,
                downforce = 1.0f, drag = 0.54f, grip = 0.93f, vFirst = 90, stiff = 0.85f, cgY = 0.29f, color = C(0.55f, 0.02f, 0.06f), idle = 1000,
                info = "Zwölfzylinder mit Allrad und mittigem Fahrersitz. Beschleunigt aus jeder Kurve wie ein Katapult." },
            new CarSpec { id = "BoxerGT4", t100 = 3.8f, name = "Stinger GT4", cls = "gt4", kw = 315, limiter = 7800, mass = 1330, front = 0.44f, drive = 1, cyl = 6,
                downforce = 0.75f, drag = 0.46f, grip = 0.96f, vFirst = 88, stiff = 0.95f, cgY = 0.31f, idle = 1000, color = C(0.95f, 0.80f, 0.10f),
                info = "Mittelmotor-Boxer im Rennanzug. Leichtfüßig und sehr genau." },
            new CarSpec { id = "TunerGT4", t100 = 3.8f, name = "Tozzo GT4", cls = "gt4", kw = 330, limiter = 7200, mass = 1420, front = 0.51f, drive = 1, cyl = 6,
                downforce = 0.78f, drag = 0.46f, grip = 0.96f, vFirst = 90, stiff = 0.95f, cgY = 0.34f, idle = 950, color = C(0.15f, 0.35f, 0.80f),
                info = "Sportlimousine mit Reihensechser-Turbo. Gutmütig und stark aus engen Kurven." },
            new CarSpec { id = "MuscleGT4", t100 = 3.8f, name = "Palomino GT4", cls = "gt4", kw = 340, limiter = 7300, mass = 1450, front = 0.52f, drive = 1, cyl = 8,
                downforce = 0.75f, drag = 0.47f, grip = 0.96f, vFirst = 92, stiff = 0.95f, cgY = 0.33f, idle = 900, color = C(0.85f, 0.10f, 0.10f),
                info = "Retro-Muscle-Car mit moderner Renntechnik und V8. Das Heck will gefühlvoll geführt werden." },
            new CarSpec { id = "RossoGT4", t100 = 3.9f, name = "Ghepardo GT4", cls = "gt4", kw = 325, limiter = 8000, mass = 1370, front = 0.43f, drive = 1, cyl = 8,
                downforce = 0.76f, drag = 0.45f, grip = 0.96f, vFirst = 90, stiff = 0.95f, cgY = 0.30f, idle = 1000, color = C(0.80f, 0.05f, 0.05f),
                info = "Flacher Keil mit Mittelmotor. Schnell geradeaus, lebendig im Heck." },
            new CarSpec { id = "Porsche992", t100 = 3.2f, name = "Porsche 911 GT3 R", cls = "gt3", kw = 415, limiter = 9000, mass = 1300, front = 0.44f, drive = 1, cyl = 6,
                downforce = 1.8f, drag = 0.54f, grip = 1f, vFirst = 98, stiff = 1f, cgY = 0.30f, idle = 1500, color = C(0.95f, 0.95f, 0.95f),
                ratios = new[] { 3.15f, 2.30f, 1.82f, 1.50f, 1.27f, 1.10f }, final = 3.4f,
                info = "Heckmotor-Rennwagen für die Langstrecke. Viel Traktion, stabil beim Bremsen." },
            new CarSpec { id = "Titan", t100 = 3.1f, name = "Titan GT3-R", cls = "gt3", kw = 425, limiter = 7500, mass = 1320, front = 0.50f, drive = 1, cyl = 8,
                downforce = 1.75f, drag = 0.55f, grip = 1f, vFirst = 98, stiff = 1f, cgY = 0.31f, idle = 1100, color = C(0.95f, 0.75f, 0.05f),
                info = "Frontmotor-V8 mit langem Radstand. Brüllt tief, liegt satt und verzeiht viel." },
            new CarSpec { id = "Zenit", t100 = 3.2f, name = "Vento GT3 Evo", cls = "gt3", kw = 420, limiter = 8600, mass = 1290, front = 0.43f, drive = 1, cyl = 10,
                downforce = 1.85f, drag = 0.56f, grip = 1f, vFirst = 98, stiff = 1.05f, cgY = 0.29f, idle = 1300, color = C(0.20f, 0.75f, 0.25f),
                info = "Mittelmotor-V10. Lenkt gierig ein und mag schnelle Kurven am liebsten." },
            new CarSpec { id = "Kaiju", t100 = 3.2f, name = "Kaiju GT3", cls = "gt3", kw = 430, limiter = 7600, mass = 1310, front = 0.51f, drive = 1, cyl = 6,
                downforce = 1.72f, drag = 0.53f, grip = 1f, vFirst = 100, stiff = 1f, cgY = 0.31f, idle = 1100, color = C(0.10f, 0.20f, 0.70f),
                info = "Biturbo-Sechszylinder vorn. Stark auf langen Geraden, ruhig beim Bremsen." },
            new CarSpec { id = "Falke", t100 = 3.1f, name = "Habicht GT3", cls = "gt3", kw = 410, limiter = 8000, mass = 1270, front = 0.44f, drive = 1, cyl = 6,
                downforce = 1.80f, drag = 0.53f, grip = 1f, vFirst = 98, stiff = 1.05f, cgY = 0.28f, idle = 1200, color = C(0.90f, 0.90f, 0.92f),
                info = "Leichter Mittelmotor-Renner mit Heckfinne. Sauber ausbalanciert." },
            new CarSpec { id = "Nova", t100 = 3.1f, name = "Nova GT3", cls = "gt3", kw = 418, limiter = 8200, mass = 1285, front = 0.43f, drive = 1, cyl = 8,
                downforce = 1.83f, drag = 0.55f, grip = 1f, vFirst = 98, stiff = 1.1f, cgY = 0.28f, idle = 1200, color = C(1.00f, 0.45f, 0.05f),
                info = "Moderner Carbon-Renner mit V8 hinter dem Fahrer. Direkt und schnell in Wechselkurven." },
            new CarSpec { id = "Isar", t100 = 3.2f, name = "Isar GT3", cls = "gt3", kw = 432, limiter = 7300, mass = 1325, front = 0.51f, drive = 1, cyl = 6,
                downforce = 1.76f, drag = 0.54f, grip = 1f, vFirst = 99, stiff = 1f, cgY = 0.31f, idle = 1100, color = C(0.92f, 0.93f, 0.95f),
                info = "Langes Frontmotor-Coupé mit Biturbo-Reihensechser. Viel Drehmoment, ruhig am Limit, stark auf der Bremse." },
            new CarSpec { id = "Cinghiale", t100 = 3.1f, name = "Cinghiale GT3", cls = "gt3", kw = 422, limiter = 8600, mass = 1285, front = 0.42f, drive = 1, cyl = 10,
                downforce = 1.86f, drag = 0.56f, grip = 1f, vFirst = 98, stiff = 1.08f, cgY = 0.28f, idle = 1300, color = C(0.45f, 0.80f, 0.05f),
                info = "Scharfer Keil mit kreischendem V10 im Rücken. Lenkt aggressiv ein und will hart gefahren werden." },
            new CarSpec { id = "Neckar", t100 = 3.2f, name = "Neckar GT3-R", cls = "gt3", kw = 414, limiter = 9000, mass = 1290, front = 0.41f, drive = 1, cyl = 6,
                downforce = 1.80f, drag = 0.535f, grip = 1f, vFirst = 98, stiff = 1.02f, cgY = 0.29f, idle = 1400, color = C(0.95f, 0.72f, 0.05f),
                info = "Sechszylinder-Boxer ganz hinten, runde Augen vorn. Kommt mit gewaltiger Traktion aus der Kurve." },
            new CarSpec { id = "Kea", t100 = 3.1f, name = "Kea GT3", cls = "gt3", kw = 420, limiter = 8000, mass = 1270, front = 0.43f, drive = 1, cyl = 8,
                downforce = 1.84f, drag = 0.545f, grip = 1f, vFirst = 98, stiff = 1.08f, cgY = 0.28f, idle = 1150, color = C(1.00f, 0.42f, 0.02f),
                info = "Tropfenkabine, tiefe Luftkanäle und Biturbo-V8 in der Mitte. Der Kurvenkünstler der Klasse." },
            new CarSpec { id = "Mamba", t100 = 3.0f, name = "Mamba GT3", cls = "gt3", kw = 424, limiter = 8200, mass = 1290, front = 0.42f, drive = 1, cyl = 8,
                downforce = 1.84f, drag = 0.55f, grip = 1f, vFirst = 98, stiff = 1.05f, cgY = 0.28f, idle = 1200, color = C(0.95f, 0.55f, 0.02f),
                info = "Flacher Keil im Stil der Neunziger mit riesigem Heckflügel. Der V8 sitzt direkt hinter dir." },
            new CarSpec { id = "Keiler", t100 = 3.1f, name = "Keiler GT3", cls = "gt3", kw = 426, limiter = 7600, mass = 1275, front = 0.51f, drive = 1, cyl = 6,
                downforce = 1.76f, drag = 0.54f, grip = 1f, vFirst = 98, stiff = 1f, cgY = 0.30f, idle = 1100, color = C(0.35f, 0.10f, 0.55f),
                info = "Wilder Brite mit langer Haube und Reihensechser. Kurzer Radstand, giftiges Heck." },
            new CarSpec { id = "Voltaro", t100 = 3.1f, name = "Voltaro GT3", cls = "gt3", kw = 418, limiter = 8000, mass = 1285, front = 0.46f, drive = 1, cyl = 8,
                downforce = 1.82f, drag = 0.535f, grip = 1f, vFirst = 98, stiff = 1.05f, cgY = 0.28f, idle = 1200, color = C(0.05f, 0.45f, 0.60f),
                info = "Futuristische Glaskuppel, glatte Haut. Gleitet auf der Geraden und bleibt ruhig in schnellen Kurven." },
            new CarSpec { id = "Prototyp", t100 = 2.7f, name = "Aero P2", cls = "proto", kw = 440, limiter = 9000, mass = 1000, front = 0.47f, drive = 1, cyl = 8, gears = 7,
                downforce = 3.0f, drag = 0.60f, grip = 1.05f, vFirst = 100, ai = 1.06f, stiff = 1.4f, cgY = 0.24f, idle = 1700, color = C(0.10f, 0.25f, 0.65f),
                info = "Geschlossener Prototyp. Je schneller du fährst, desto fester klebt er auf der Straße." },
            new CarSpec { id = "Orca", t100 = 2.6f, name = "Orca P2-07", cls = "proto", kw = 440, limiter = 8800, mass = 990, front = 0.46f, drive = 1, cyl = 8, gears = 6,
                downforce = 3.0f, drag = 0.59f, grip = 1.05f, vFirst = 104, ai = 1.06f, stiff = 1.4f, cgY = 0.24f, idle = 1700, color = C(0.05f, 0.45f, 0.75f),
                info = "Schlanker LMP2 mit hoher Finne. Wenig Luftwiderstand, stark auf langen Geraden." },
            new CarSpec { id = "Lynx", t100 = 2.7f, name = "Lynx P2 Evo", cls = "proto", kw = 435, limiter = 9000, mass = 985, front = 0.48f, drive = 1, cyl = 8, gears = 6,
                downforce = 3.15f, drag = 0.62f, grip = 1.05f, vFirst = 100, ai = 1.06f, stiff = 1.45f, cgY = 0.24f, idle = 1700, color = C(0.90f, 0.35f, 0.10f),
                info = "LMP2 mit hoher Nase und viel Abtrieb vorn. Beißt sich in jede Kurve." },
            new CarSpec { id = "P963", t100 = 2.7f, name = "Porsche 963", cls = "hyper", kw = 513, limiter = 8200, mass = 1040, front = 0.47f, drive = 1, cyl = 8, gears = 7,
                downforce = 3.40f, drag = 0.585f, grip = 1.07f, vFirst = 105, ai = 1.05f, stiff = 1.5f, cgY = 0.24f, idle = 1500, color = C(0.88f, 0.88f, 0.90f),
                info = "LMDh-Hypercar mit 4,6-Liter-V8-Biturbo und Hybridhilfe an der Hinterachse. Stabil, zuverlässig, überall schnell." },
            new CarSpec { id = "Kometa", t100 = 2.3f, name = "Kometa LMH", cls = "hyper", kw = 510, limiter = 8800, mass = 1040, front = 0.47f, drive = 0.90f, cyl = 6, gears = 7,
                downforce = 3.35f, drag = 0.58f, grip = 1.07f, vFirst = 105, ai = 1.05f, stiff = 1.5f, cgY = 0.23f, idle = 1500, color = C(0.80f, 0.05f, 0.05f),
                info = "Le-Mans-Hypercar mit V6-Turbo und Elektromotor vorn. Zieht aus Kurven wie auf Schienen." },
            new CarSpec { id = "Halcyon", t100 = 2.7f, name = "Halcyon V-GTP", cls = "hyper", kw = 515, limiter = 8800, mass = 1050, front = 0.47f, drive = 1, cyl = 8, gears = 7,
                downforce = 3.45f, drag = 0.60f, grip = 1.07f, vFirst = 105, ai = 1.05f, stiff = 1.5f, cgY = 0.24f, idle = 1600, color = C(0.10f, 0.15f, 0.45f),
                info = "GTP-Prototyp mit grollendem V8-Sauger und Heckantrieb. Kantig, laut, viel Abtrieb." },
            new CarSpec { id = "Raijin", t100 = 2.2f, name = "Raijin 9", cls = "hyper", kw = 510, limiter = 8600, mass = 1040, front = 0.48f, drive = 0.90f, cyl = 6, gears = 7,
                downforce = 3.20f, drag = 0.55f, grip = 1.07f, vFirst = 105, ai = 1.05f, stiff = 1.5f, cgY = 0.23f, idle = 1500, color = C(0.55f, 0.60f, 0.65f),
                info = "Hypercar ohne großen Heckflügel: Der Unterboden macht den Abtrieb. Sehr schnell geradeaus." },
            new CarSpec { id = "Nordwind", t100 = 2.7f, name = "Nordwind LMDh", cls = "hyper", kw = 512, limiter = 8400, mass = 1045, front = 0.47f, drive = 1, cyl = 8, gears = 7,
                downforce = 3.38f, drag = 0.58f, grip = 1.07f, vFirst = 105, ai = 1.05f, stiff = 1.5f, cgY = 0.24f, idle = 1500, color = C(0.90f, 0.90f, 0.90f),
                info = "V8-Biturbo mit Hybridhilfe an der Hinterachse. Ruhig, berechenbar, gnadenlos schnell." },
            new CarSpec { id = "Zenturio", t100 = 2.3f, name = "Zenturio LM", cls = "hyper", kw = 512, limiter = 7000, mass = 1040, front = 0.47f, drive = 0.90f, cyl = 6, gears = 7,
                downforce = 3.36f, drag = 0.58f, grip = 1.07f, vFirst = 105, ai = 1.05f, stiff = 1.5f, cgY = 0.23f, idle = 1300, color = C(0.85f, 0.85f, 0.87f),
                info = "Langstrecken-Legende mit großer Heckfinne und Allradhilfe. Dreht niedrig, zieht dafür gewaltig." },
            new CarSpec { id = "Flauschi", nurSpieler = true, t100 = 2.3f, name = "Flauschi LMH", cls = "hyper", kw = 512, limiter = 9000, mass = 1040, front = 0.47f, drive = 0.90f, cyl = 6, gears = 7,
                downforce = 3.38f, drag = 0.58f, grip = 1.07f, vFirst = 105, ai = 1.05f, stiff = 1.5f, cgY = 0.23f, idle = 1500, color = C(1.00f, 0.46f, 0.68f),
                info = "Katzen-Hypercar mit großen Augen, Ohren und Schleife. Nur für dich: Die KI fährt es nie. Schnurrt bis 9000 Umdrehungen." },
            new CarSpec { id = "Formel", t100 = 2.5f, name = "Monoposto F", cls = "formel", kw = 500, limiter = 12000, mass = 780, front = 0.46f, drive = 1, cyl = 10, gears = 8,
                downforce = 3.5f, drag = 0.72f, grip = 1.10f, vFirst = 100, ai = 1.03f, stiff = 1.6f, cgY = 0.20f, idle = 3000, color = C(0.85f, 0.05f, 0.04f),
                info = "Einsitzer mit freistehenden Rädern. Bremst und lenkt so hart, dass dir die Strecke kürzer vorkommt." },
            new CarSpec { id = "Argon", t100 = 2.6f, name = "Argon F13", cls = "formel", kw = 505, limiter = 12000, mass = 782, front = 0.46f, drive = 1, cyl = 6, gears = 8,
                downforce = 3.52f, drag = 0.72f, grip = 1.1f, vFirst = 100, ai = 1.03f, stiff = 1.6f, cgY = 0.2f, idle = 3000, color = C(0.55f, 0.60f, 0.62f),
                info = "Ground-Effect-Monoposto mit breitem Frontflügel. Liegt wie ein Brett, wenn du schnell genug bist." },
            new CarSpec { id = "Neon", t100 = 2.5f, name = "Neon F21", cls = "formel", kw = 500, limiter = 12000, mass = 780, front = 0.455f, drive = 1, cyl = 6, gears = 8,
                downforce = 3.5f, drag = 0.715f, grip = 1.1f, vFirst = 100, ai = 1.03f, stiff = 1.6f, cgY = 0.2f, idle = 3000, color = C(0.05f, 0.75f, 0.60f),
                info = "Schmale Flanken, viele kleine Flügel. Das Auto für Leute, die jeden Scheitel treffen." },
            new CarSpec { id = "Onyx", t100 = 2.6f, name = "Onyx F22", cls = "formel", kw = 502, limiter = 12000, mass = 781, front = 0.46f, drive = 1, cyl = 6, gears = 8,
                downforce = 3.48f, drag = 0.71f, grip = 1.1f, vFirst = 100, ai = 1.03f, stiff = 1.6f, cgY = 0.2f, idle = 3000, color = C(0.95f, 0.45f, 0.02f),
                info = "Glatte Seitenkästen, große Räder, wenig Luftwiderstand. Stark am Ende der Geraden." },
            new CarSpec { id = "Scarlatto", t100 = 2.5f, name = "Scarlatto 04", cls = "formel", kw = 508, limiter = 14000, mass = 775, front = 0.455f, drive = 1, cyl = 10, gears = 7,
                downforce = 3.42f, drag = 0.7f, grip = 1.1f, vFirst = 100, ai = 1.03f, stiff = 1.55f, cgY = 0.2f, idle = 3500, color = C(0.80f, 0.03f, 0.03f),
                info = "Der Klang einer Epoche: schreiender V10 ohne Halo. Leicht, spitz und wunderschön laut." },
            new CarSpec { id = "Vollgas", t100 = 2.4f, name = "Vollgas OV-1", cls = "indy", kw = 520, limiter = 12000, mass = 740, front = 0.45f, drive = 1, cyl = 6, gears = 6,
                downforce = 2.6f, drag = 0.47f, grip = 1.08f, vFirst = 112, ai = 1f, stiff = 1.5f, cgY = 0.21f, idle = 2800, color = C(0.10f, 0.30f, 0.85f),
                info = "Schmale Flügel für das Oval: über 340 km/h im Windschatten, Rad an Rad zwischen den Mauern." },
            new CarSpec { id = "Volt", t100 = 3.0f, name = "Volt E2", cls = "elektro", kw = 300, limiter = 16000, mass = 850, front = 0.46f, drive = 1, cyl = 6, gears = 2, strom = true,
                downforce = 1.7f, drag = 0.5f, grip = 1f, vFirst = 108, ai = 1f, stiff = 1.4f, cgY = 0.2f, idle = 1000, color = C(0.10f, 0.45f, 0.95f),
                info = "Volles Drehmoment aus dem Stand, fast kein Schalten, nur das Pfeifen der Motoren. Verkleidete Räder verzeihen kleine Rempler." },
            new CarSpec { id = "Senator", t100 = 2.7f, name = "Senator 89", cls = "klassik", kw = 420, limiter = 12500, mass = 620, front = 0.44f, drive = 1, cyl = 10, gears = 6,
                downforce = 1.95f, drag = 0.56f, grip = 1f, vFirst = 100, ai = 1f, stiff = 1.3f, cgY = 0.21f, idle = 2800, color = C(0.92f, 0.92f, 0.90f),
                info = "Flach wie ein Brett, Schalthebel rechts, zehn Zylinder im Nacken. Breite Reifen, keine Hilfen, viel Respekt." },
            new CarSpec { id = "Goldrausch", t100 = 2.5f, name = "Goldrausch 68", cls = "klassik", kw = 415, limiter = 10500, mass = 612, front = 0.42f, drive = 1, cyl = 8, gears = 6,
                downforce = 1.9f, drag = 0.555f, grip = 1f, vFirst = 98, ai = 1f, stiff = 1.2f, cgY = 0.23f, idle = 2200, color = C(0.72f, 0.52f, 0.10f),
                info = "Zigarrenform mit frei stehendem V8 und genieteter Haut. Für diese Serie auf das Tempo der späteren Jahre gebracht." },
            new CarSpec { id = "Bison", t100 = 3.7f, name = "Bison SC", cls = "stock", kw = 500, limiter = 9000, mass = 1500, front = 0.52f, drive = 1, cyl = 8, gears = 5,
                downforce = 1.12f, drag = 0.5f, grip = 0.94f, vFirst = 98, ai = 1f, stiff = 1.1f, cgY = 0.33f, idle = 1300, color = C(0.75f, 0.05f, 0.05f),
                info = "Moderner Stock Car mit Lichtband und fünf Gängen. Schwer, laut und am schnellsten im Windschatten." },
            new CarSpec { id = "Tornado", t100 = 3.7f, name = "Tornado SC", cls = "stock", kw = 500, limiter = 9000, mass = 1500, front = 0.52f, drive = 1, cyl = 8, gears = 5,
                downforce = 1.1f, drag = 0.495f, grip = 0.94f, vFirst = 98, ai = 1f, stiff = 1.1f, cgY = 0.33f, idle = 1300, color = C(0.05f, 0.25f, 0.70f),
                info = "Glatt geformte Limousine für die großen Ovale. Lässt sich ruhig auf der hohen Linie führen." },
            new CarSpec { id = "Taifun", t100 = 3.7f, name = "Taifun SC", cls = "stock", kw = 502, limiter = 9000, mass = 1502, front = 0.52f, drive = 1, cyl = 8, gears = 5,
                downforce = 1.13f, drag = 0.503f, grip = 0.94f, vFirst = 98, ai = 1f, stiff = 1.1f, cgY = 0.33f, idle = 1300, color = C(0.95f, 0.70f, 0.05f),
                info = "Breites Maul, breite Schultern. Mag die untere Linie und ein bisschen Blechkontakt." },
            new CarSpec { id = "Kondor", t100 = 3.7f, name = "Kondor Aero", cls = "stock", kw = 498, limiter = 8800, mass = 1505, front = 0.52f, drive = 1, cyl = 8, gears = 5,
                downforce = 1.15f, drag = 0.5f, grip = 0.94f, vFirst = 98, ai = 1f, stiff = 1.1f, cgY = 0.33f, idle = 1200, color = C(0.95f, 0.42f, 0.05f),
                info = "Spitze Nase und ein Heckflügel so hoch wie das Dach. Gebaut für nur ein Ziel: Vollgas im Kreis." },
            new CarSpec { id = "Kojote", t100 = 3.6f, name = "Kojote 70", cls = "stock", kw = 500, limiter = 8800, mass = 1500, front = 0.52f, drive = 1, cyl = 8, gears = 5,
                downforce = 1.1f, drag = 0.498f, grip = 0.94f, vFirst = 98, ai = 1f, stiff = 1.1f, cgY = 0.33f, idle = 1200, color = C(0.10f, 0.55f, 0.75f),
                info = "Muscle Car der Siebziger mit moderner Renntechnik unter dem Blech." },
            new CarSpec { id = "Stachel", t100 = 3.4f, name = "Stachel 63", cls = "stock", kw = 496, limiter = 8800, mass = 1490, front = 0.5f, drive = 1, cyl = 8, gears = 5,
                downforce = 1.1f, drag = 0.495f, grip = 0.94f, vFirst = 98, ai = 1f, stiff = 1.1f, cgY = 0.32f, idle = 1200, color = C(0.60f, 0.62f, 0.66f),
                info = "Geteiltes Heckfenster, kurzer Radstand. Der wendigste der Stock Cars, will aber gefühlvoll gefahren werden." },
            new CarSpec { id = "Sperber", t100 = 3.5f, name = "Sperber Mach 71", cls = "stock", kw = 500, limiter = 8800, mass = 1500, front = 0.52f, drive = 1, cyl = 8, gears = 5,
                downforce = 1.11f, drag = 0.498f, grip = 0.94f, vFirst = 98, ai = 1f, stiff = 1.1f, cgY = 0.33f, idle = 1200, color = C(0.15f, 0.45f, 0.20f),
                info = "Flaches Fließheck und breiter Grill. Rollt stabil durch jede Steilkurve." },
            new CarSpec { id = "Kurzoval", t100 = 3.3f, name = "Short-Track LM", cls = "stock", kw = 470, limiter = 8600, mass = 1400, front = 0.5f, drive = 1, cyl = 8, gears = 5,
                downforce = 1.12f, drag = 0.5f, grip = 0.95f, vFirst = 96, ai = 1f, stiff = 1.1f, cgY = 0.31f, idle = 1200, color = C(0.90f, 0.90f, 0.92f),
                info = "Keilförmiger Late Model für kurze Ovale. Etwas weniger Leistung, dafür hundert Kilo leichter." },
            new CarSpec { id = "Alpino", t100 = 3.4f, name = "Alpino 4WD", cls = "rallye", kw = 265, limiter = 7600, mass = 1150, front = 0.55f, drive = 0.55f, cyl = 4, gears = 6,
                downforce = 0.55f, drag = 0.48f, grip = 0.88f, vFirst = 72, ai = 1f, stiff = 0.8f, cgY = 0.34f, idle = 1300, color = C(0.80f, 0.04f, 0.04f),
                info = "Kantige Rallye-Legende mit Turbo, Allrad und sechs Zusatzscheinwerfern. Zieht dich aus jedem Dreck." },
            new CarSpec { id = "Nordlicht", t100 = 3.4f, name = "Nordlicht Turbo", cls = "rallye", kw = 272, limiter = 7400, mass = 1190, front = 0.58f, drive = 0.5f, cyl = 5, gears = 6,
                downforce = 0.55f, drag = 0.48f, grip = 0.88f, vFirst = 72, ai = 1f, stiff = 0.8f, cgY = 0.34f, idle = 1300, color = C(0.92f, 0.92f, 0.90f),
                info = "Fünfzylinder-Turbo mit Allradantrieb und unverkennbarem Klang. Schiebt erst, dann zieht er unwiderstehlich." },
            new CarSpec { id = "Fiora", t100 = 4.7f, name = "Fiora 1600", cls = "rallye", kw = 215, limiter = 8200, mass = 900, front = 0.6f, drive = 0, cyl = 4, gears = 5,
                downforce = 0.45f, drag = 0.44f, grip = 0.9f, vFirst = 70, ai = 1f, stiff = 0.75f, cgY = 0.33f, idle = 1200, color = C(0.45f, 0.02f, 0.05f),
                info = "Zierliches Coupé der Sechziger mit Frontantrieb. Kaum Gewicht, dafür umso mehr Schwung in der Kurve." },
            new CarSpec { id = "Taiga", t100 = 4.6f, name = "Taiga 13", cls = "rallye", kw = 222, limiter = 8000, mass = 930, front = 0.6f, drive = 0, cyl = 4, gears = 6,
                downforce = 0.55f, drag = 0.46f, grip = 0.9f, vFirst = 70, ai = 1f, stiff = 0.8f, cgY = 0.33f, idle = 1300, color = C(0.10f, 0.40f, 0.75f),
                info = "Verbreiterter Osteuropa-Hatchback mit Käfig, Turbo und null Komfort. Kommt überall durch." },
        };

        public static CarSpec Get(string id) { foreach (var s in All) if (s.id == id) return s; return id == "Porsche992" ? All[0] : Get("Porsche992"); }
        /// <summary>Autos einer Klasse, die die KI fahren darf.</summary>
        public static List<CarSpec> FuerKi(string cls) { var l = InClass(cls); l.RemoveAll(s => s.nurSpieler); return l; }
        public static CarClass Class(string id) { foreach (var c in Classes) if (c.id == id) return c; return Classes[0]; }
        public static List<CarSpec> InClass(string cls) { var l = new List<CarSpec>(); foreach (var s in All) if (s.cls == cls) l.Add(s); return l; }
    }
}
