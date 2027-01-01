using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GT.EditorTools
{
    /// <summary>
    /// Menue "GT/Auto-Modelle aufbereiten": macht aus Assets/GT/CarModels/&lt;id&gt;.glb ein spielfertiges Prefab
    /// Assets/GT/Resources/Cars/&lt;id&gt;.prefab (nicht versioniert, wird vor jedem Build neu erzeugt):
    ///  - ausrichten (vorne = +Z), auf echte Groesse skalieren (Reifenradius), Nullpunkt = Mitte zwischen den Raedern
    ///  - Raeder finden: ueber Knotennamen (WHEEL_/DISC_ drehen, SUSP_ lenkt nur) oder geometrisch
    ///  - Lenkrad als eigenes Teil mit Drehachse
    ///  - Rest je Material zu wenigen Karosserie-Meshes zusammenfassen
    ///  - Lackierungen fuer die Gegner: Grundfarbe der Lackier-Textur im Farbton verschoben
    /// </summary>
    public static class CarModels
    {
        public struct Def
        {
            public string id, title, credit;
            public float yaw, length, tyreR, power, mass;
            public float eyeX;                 // Fahrerseite: - links, + rechts
            public string[] exclude;           // Knotenpfade mit diesen Teilen weglassen (z. B. Bewegungsunschaerfe-Felgen)
            public bool nameWheels;            // Raeder ueber Knotennamen statt geometrisch zuordnen
            public string steeringWheel;       // Knotenname des Lenkrads
            public string paintMaterial;       // Material mit der Lackierung
            public string skinSource;          // Lackier-Textur als Datei (fuer Farbvarianten)
            public float skinHue;              // Farbton der Grundfarbe in der Lackier-Textur (0..1)
            public string paintMask;           // Schattierungs-Maske im UV-Layout des Lacks (weiss = Aussenhaut, dunkel = Innenraum/Unterboden)
            public string fabric;              // Stoff-Textur fuer Sitze/Polster
            public float eyeUp;                // Fahrerauge zusaetzlich hoeher (m)
            public string matsFrom;            // Materialien (gleiche Namen) von diesem schon aufbereiteten Auto uebernehmen
        }

        const string PorscheCredit = "\"porsche_992_gt3_r\" von MattDoesBlender (sketchfab.com/MattDoesBlender), CC-BY-NC-SA-4.0, verändert - nur nicht-kommerziell";

        /// <summary>Modell aus Tools/blender/build_cars.py: Raeder WHEEL_xx, Lenkrad STEER_HR, Lackmaterial "Lack".</summary>
        static Def Own(string id, float length, float tyreR, string credit, float eyeUp = 0) => new Def { id = id, eyeUp = eyeUp, title = id, credit = credit, length = length, tyreR = tyreR,
            power = 1f, mass = 1300f, eyeX = -0.36f, nameWheels = true, steeringWheel = "STEER_HR", paintMaterial = "Lack" };

        static Def Zhab(string id, float length, float tyreR, string title, float eyeUp = 0) =>
            Own(id, length, tyreR, $"\"{title}\" von Daniel Zhabotinsky (sketchfab.com/DanielZhabotinsky), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), verändert", eyeUp);

        /// <summary>Materialien, die mehrere Autos gemeinsam nutzen (gleicher Name = gleiche Texturen); das erste Auto liefert sie.</summary>
        /// <summary>Autos aus Tools/formauto: Carbon, Reifen, Felgen und Kunststoff bekommen GT/Teile.</summary>
        static readonly HashSet<string> Formel = new HashSet<string> { "Citrin", "Isar", "Cinghiale", "Neckar", "Kea", "Kometa", "Halcyon", "Raijin", "Nordwind", "Orca", "Lynx", "Prototyp", "Formel" };
        static bool IsShared(string mat) => mat.StartsWith("UCB_") || mat.StartsWith("RB1c_");
        static readonly Dictionary<string, Material> common = new Dictionary<string, Material>();

        public static readonly Def[] Cars =
        {
            new Def { id = "Porsche992", title = "Porsche 911 GT3 R (992)", yaw = 0, eyeX = -0.38f, length = 4.62f, tyreR = 0.345f,
                power = 1f, mass = 1300f, exclude = new[] { "RIM_BLUR" }, nameWheels = true, steeringWheel = "STEER_HR",
                paintMaterial = "EXT_Carpaint_Inst", paintMask = "Assets/GT/CarModels/Porsche992_PaintMask.jpg", fabric = "Assets/GT/CarModels/Porsche992_Alcantara.png",
                credit = PorscheCredit },
            // Gegner-Fassung (siehe Tools/blender/build_cars.py), teilt sich Materialien und Texturen mit dem Original
            new Def { id = "Porsche992_KI", title = "Porsche 911 GT3 R (992)", yaw = 0, eyeX = -0.38f, length = 4.62f, tyreR = 0.345f,
                power = 1f, mass = 1300f, nameWheels = true, steeringWheel = "STEER_HR", paintMaterial = "EXT_Carpaint_Inst", matsFrom = "Porsche992", credit = PorscheCredit },
            // Kompakt, Sport und KompaktCup zuerst: sie bringen die gemeinsamen Texturen aller Zhabotinsky-Autos mit
            Zhab("Kompakt", 4.33f, 0.322f, "Sigil '07", 0.09f), Zhab("Sport", 4.51f, 0.367f, "Saba V12 '95", 0.04f), Zhab("KompaktCup", 3.90f, 0.303f, "Asti Stradale '89"),
            Zhab("Roadster", 3.74f, 0.301f, "Roadster '00"), Zhab("Muscle", 4.72f, 0.306f, "Palomino Special '67"), Zhab("MuscleS", 5.24f, 0.316f, "Duke '69"),
            Zhab("Limousine", 4.58f, 0.314f, "Kiri '94 Racemod"), Zhab("Coupe", 4.68f, 0.325f, "JDM Sport '99", 0.05f), Zhab("Tuner", 4.41f, 0.303f, "Tozzo '98 Tuned", 0.05f),
            Zhab("Mieze", 4.48f, 0.322f, "Sigil '07", 0.09f),
            Zhab("Mittelmotor", 4.44f, 0.327f, "NFR '90", 0.05f),
            Zhab("Keil", 4.46f, 0.340f, "APX '70", 0.11f), Zhab("Rosso", 4.56f, 0.335f, "Cheetah '84", 0.04f), Zhab("Klassik", 4.10f, 0.344f, "Maureen '67", 0.03f),
            Zhab("Boxer", 4.17f, 0.314f, "Stinger '96", 0.05f), Zhab("Phoenix", 4.90f, 0.316f, "Phoenix '93", 0.05f), Zhab("Rallye", 4.36f, 0.303f, "Thunderbolt '96", 0.05f),
            Zhab("Drift", 4.17f, 0.276f, "Tiara GT '83 Tuned", 0.05f), Zhab("Knirps", 3.12f, 0.236f, "Lasley '67", 0.05f),
            Own("Hyper", 4.36f, 0.38f, "\"Car Concept\" © 2024 Darmstadt Graphics Group GmbH, Modell und Texturen Eric Chadwick, CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht und verändert", 0.09f),
            Own("Prototyp", 4.75f, 0.346f, "eigenes Modell", -0.02f), Own("Formel", 5.57f, 0.360f, "eigenes Modell"), Own("Maunz", 3.39f, 0.330f, "eigenes Modell"),
            // Id nicht mit "Porsche" beginnen lassen: FindPieces behandelt diese Namen gesondert
            Own("P963", 5.07f, 0.353f, "\"Porsche 963 LMDh Hypercar\" von kilianhoffmann13 (sketchfab.com/kilianhoffmann13), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht und verändert"),
            // Le-Mans-Hypercars und LMP2: eigene Entwuerfe
            Own("Flauschi", 5.11f, 0.352f, "eigenes Modell"), Own("Kometa", 5.01f, 0.352f, "eigenes Modell"), Own("Halcyon", 4.95f, 0.352f, "eigenes Modell"), Own("Raijin", 5.03f, 0.352f, "eigenes Modell"), Own("Nordwind", 4.92f, 0.352f, "eigenes Modell"),
            Own("Orca", 4.80f, 0.341f, "eigenes Modell"), Own("Lynx", 4.89f, 0.341f, "eigenes Modell"),
            // Hypercar und GT3: eigene Entwuerfe aus Formeln (Tools/formauto)
            Own("Citrin", 4.54f, 0.345f, "eigenes Modell"), Own("Isar", 5.13f, 0.340f, "eigenes Modell"), Own("Cinghiale", 4.70f, 0.340f, "eigenes Modell"), Own("Neckar", 4.72f, 0.340f, "eigenes Modell"), Own("Kea", 4.85f, 0.340f, "eigenes Modell"),
            // GT3 und GT4: Rennumbauten (gt() in build_cars.py)
            Zhab("Titan", 5.13f, 0.342f, "Phoenix '93", 0.05f), Zhab("Zenit", 4.72f, 0.346f, "Saba V12 '95", 0.04f), Zhab("Kaiju", 4.99f, 0.348f, "JDM Sport '99", 0.05f), Zhab("Falke", 4.78f, 0.340f, "NFR '90", 0.05f),
            Own("Nova", 4.49f, 0.354f, "\"Car Concept\" © 2024 Darmstadt Graphics Group GmbH, Modell und Texturen Eric Chadwick, CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht und zum Rennwagen umgebaut", 0.09f),
            Zhab("BoxerGT4", 4.39f, 0.323f, "Stinger '96", 0.05f), Zhab("TunerGT4", 4.66f, 0.325f, "Tozzo '98 Tuned", 0.05f), Zhab("MuscleGT4", 4.83f, 0.321f, "Palomino Special '67"), Zhab("RossoGT4", 4.66f, 0.330f, "Cheetah '84", 0.04f),
            // Fertige Modelle anderer Autoren, umgewandelt von Tools/blender/fremd.py (Logos und Startnummern entfernt)
            Own("Bison", 4.92f, 0.354f, "\"Dodge Charger NASCAR 43\" von toddeppe (sketchfab.com/toddeppe), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos", .09f),
            Own("Kondor", 5.31f, 0.350f, "\"Plymouth Super Bird\" von toddeppe (sketchfab.com/toddeppe), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos", .09f),
            Own("Kojote", 5.00f, 0.337f, "\"Plymouth Road Runner 71\" von toddeppe (sketchfab.com/toddeppe), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Stachel", 4.55f, 0.320f, "\"Corvette_64\" von toddeppe (sketchfab.com/toddeppe), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Sperber", 4.80f, 0.329f, "\"Falcon\" von toddeppe (sketchfab.com/toddeppe), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Tornado", 5.00f, 0.350f, "\"NASCAR 2016 Toyota Camry\" von 3dautosports.com (sketchfab.com/3dautosports), CC-BY-NC 4.0 (creativecommons.org/licenses/by-nc/4.0), vereinfacht, umgefärbt, ohne Logos - nur nicht-kommerziell"),
            Own("Taifun", 5.00f, 0.351f, "\"2018 NASCAR Camaro\" von 3dautosports.com (sketchfab.com/3dautosports), CC-BY-NC 4.0 (creativecommons.org/licenses/by-nc/4.0), vereinfacht, umgefärbt, ohne Logos - nur nicht-kommerziell"),
            Own("Kurzoval", 4.95f, 0.331f, "\"Latemodel Stockcar Lefthander chassis\" von 3dautosports.com (sketchfab.com/3dautosports), CC-BY-NC 4.0 (creativecommons.org/licenses/by-nc/4.0), vereinfacht, umgefärbt, ohne Logos - nur nicht-kommerziell"),
            Own("Vollgas", 5.10f, 0.382f, "\"Fictional American Formula Oval\" von CarlosCG31 (sketchfab.com/CarlosCG31), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Argon", 5.40f, 0.375f, "\"F1 Mercedes W13 Concept\" von Nick Broad (sketchfab.com/nickbroad), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Neon", 5.55f, 0.336f, "\"Formula 1 Car Midpoly\" von LWDream (sketchfab.com/LWDream), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Onyx", 5.45f, 0.378f, "\"F1 2022 {FREE!!}\" von 3dblenderlol (sketchfab.com/3dblenderlol), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Volt", 5.20f, 0.345f, "\"Formula E  [Jaguar I Type-4]\" von 3dblenderlol (sketchfab.com/3dblenderlol), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos; Lenkrad von chladomj (skfb.ly/6X66N), Bremsen von vladivpg (skfb.ly/6Xy8o), beide CC-BY 4.0"),
            Own("Senator", 4.55f, 0.351f, "\"McLaren MP4/5 || Formula 1\" von dark_igorek (sketchfab.com/dark_igorek), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Goldrausch", 4.15f, 0.342f, "\"Formula 1 || Lotus 49c\" von dark_igorek (sketchfab.com/dark_igorek), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Scarlatto", 4.60f, 0.348f, "\"Formula F204 Ultimate\" von CarlosCG31 (sketchfab.com/CarlosCG31), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Alpino", 3.90f, 0.294f, "\"FREE Lancia Delta HF Integrale evo 2\" von TARANTULA (sketchfab.com/begemot.988888), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Nordlicht", 4.40f, 0.315f, "\"1980 Audi Ur Quattro\" von Robert Doman (sketchfab.com/RDoman), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Fiora", 3.97f, 0.301f, "\"Lancia Fulvia rallye\" von Floppy (sketchfab.com/fastolfe), CC-BY-NC 4.0 (creativecommons.org/licenses/by-nc/4.0), vereinfacht, umgefärbt, ohne Logos - nur nicht-kommerziell"),
            Own("Taiga", 4.10f, 0.296f, "\"VAZ-2108 Rally\" von matthew0451 (sketchfab.com/matthew0451), CC-BY-NC 4.0 (creativecommons.org/licenses/by-nc/4.0), vereinfacht, umgefärbt, ohne Logos - nur nicht-kommerziell"),
            Own("Zenturio", 4.65f, 0.350f, "\"AUDI R18\" von Godheim (sketchfab.com/Godheim), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Mamba", 4.69f, 0.344f, "\"Race Car 01\" von toddeppe (sketchfab.com/toddeppe), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Keiler", 4.35f, 0.332f, "\"TVR Sagaris Race Car\" von toddeppe (sketchfab.com/toddeppe), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
            Own("Voltaro", 4.45f, 0.339f, "\"Tesla Roadster GT3\" von toddeppe (sketchfab.com/toddeppe), CC-BY 4.0 (creativecommons.org/licenses/by/4.0), vereinfacht, umgefärbt, ohne Logos"),
        };

        /// <summary>Farbtoene der Lackierungen (Index 0 = Original).</summary>
        public static readonly float[] LiveryHues = { -1f, 0.58f, 0.0f, 0.08f, 0.13f, 0.75f, 0.52f, 0.92f, 0.66f, 0.30f, 0.02f, 0.47f };

        const string OutDir = "Assets/GT/Resources/Cars";
        const float GroundY = -0.09f;   // Fahrzeug-Nullpunkt liegt 9 cm ueber dem Boden (wie die Physik)

        class Part
        {
            public Mesh mesh;
            public Matrix4x4 m;        // Mesh -> Welt
            public Material[] mats;
            public Bounds b;
            public int group = -1;     // -1 Karosserie, 0..3 Rad (dreht), 10..13 Achsschenkel (lenkt nur), 20 Lenkrad
            public bool temp;
            public string name;        // Pfad im Modell
            public string piece;       // abreissbares Teil
        }

        [MenuItem("GT/Auto-Modelle aufbereiten")]
        public static void RunAll()
        {
            common.Clear();
            foreach (var d in Cars) Run(d);
            AssetDatabase.SaveAssets();
        }

        public static void Run(Def d)
        {
            string glbPath = $"Assets/GT/CarModels/{d.id}.glb";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (!src) { Debug.LogWarning("Auto-Modell fehlt: " + glbPath); return; }

            var holder = new GameObject("tmp");
            var inst = (GameObject)Object.Instantiate(src, holder.transform);
            holder.transform.rotation = Quaternion.Euler(0, d.yaw, 0);

            // Laengsachse finden: Auto muss entlang Z liegen
            var all = CollectClean(inst, d);
            var B = Total(all);
            if (B.size.x > B.size.z)
            {
                holder.transform.rotation = Quaternion.Euler(0, d.yaw + 90f, 0);
                all = CollectClean(inst, d); B = Total(all);
            }
            float scale = d.length / B.size.z;
            holder.transform.localScale = Vector3.one * scale;
            all = CollectClean(inst, d); B = Total(all);
            // Laenge kann durch abstehende Teile verfaelscht sein: Reifen muessen den Sollradius haben
            float wantR = d.tyreR > 0 ? d.tyreR : 0.33f;
            float diam = TyreDiameter(all, B);
            if (diam > 0 && Mathf.Abs(diam * 0.5f - wantR) > 0.035f)
            {
                scale *= wantR * 2f / diam;
                holder.transform.localScale = Vector3.one * scale;
                all = CollectClean(inst, d); B = Total(all);
            }
            Debug.Log($"[Auto] {d.id}: {all.Count} Teile, Masse {B.size.x:0.00} x {B.size.y:0.00} x {B.size.z:0.00} m (Faktor {scale:0.0000})");

            // Sammel-Meshes (alle vier Reifen in einem Mesh) nach Ecken aufteilen
            if (!d.nameWheels)
            {
                var combined = all.FindAll(p => IsWheelName(p.name) && p.b.size.x > 0.9f && p.b.size.z > 1.2f);
                foreach (var p in combined) { all.Remove(p); all.AddRange(SplitByCorner(p, p.b.center)); }
            }

            // ---- Reifen finden: rund in der Seitenansicht, unten, je Ecke der groesste ----
            var cands = all.FindAll(p =>
            {
                if (d.nameWheels && !p.name.ToUpperInvariant().Contains("WHEEL_")) return false;
                var s = p.b.size;
                return s.y > 0.42f && s.y < 0.9f && Mathf.Abs(s.y - s.z) < 0.12f * s.y && s.x > 0.1f && s.x < 0.5f && p.b.center.y < B.min.y + 0.6f;
            });
            Vector3 cm = Vector3.zero; foreach (var p in cands) cm += p.b.center; if (cands.Count > 0) cm /= cands.Count;
            var tyre = new Part[4];
            foreach (var p in cands)
            {
                int q = (p.b.center.z > cm.z ? 0 : 2) + (p.b.center.x < cm.x ? 0 : 1);
                if (tyre[q] == null || p.b.size.y > tyre[q].b.size.y) tyre[q] = p;
            }
            for (int q = 0; q < 4; q++)
                if (tyre[q] == null)
                {
                    Debug.LogError($"[Auto] {d.id}: Rad {q} nicht gefunden - Modell wird ohne drehende Raeder gebaut");
                    tyre = null; break;
                }

            Vector3[] centers = new Vector3[4];
            float radius = wantR;
            if (tyre != null)
            {
                float rs = 0;
                for (int q = 0; q < 4; q++) { centers[q] = tyre[q].b.center; rs += tyre[q].b.size.y * 0.5f; }
                radius = rs / 4f;
                Vector3 mid = (centers[0] + centers[1] + centers[2] + centers[3]) / 4f;
                float track = Mathf.Abs(centers[1].x - centers[0].x), wb = Mathf.Abs(centers[0].z - centers[2].z);

                if (d.nameWheels)
                {
                    foreach (var p in all)
                    {
                        string n = p.name.ToUpperInvariant();
                        int q = (p.b.center.z > mid.z ? 0 : 2) + (p.b.center.x < mid.x ? 0 : 1);
                        if (n.Contains("WHEEL_") || n.Contains("DISC_")) p.group = q;
                        else if (n.Contains("SUSP_")) p.group = 10 + q;
                        else if (!string.IsNullOrEmpty(d.steeringWheel) && n.Contains(d.steeringWheel.ToUpperInvariant())) p.group = 20;
                    }
                }
                else
                {
                    // weitere Sammel-Meshes, die nur aus Radteilen bestehen (Felgen, Muttern ...), ebenfalls aufteilen
                    var more = all.FindAll(p => p.group < 0 && (p.b.size.x > track * 0.6f || p.b.size.z > wb * 0.6f) && InsideWheels(p, centers, radius));
                    foreach (var p in more) { all.Remove(p); all.AddRange(SplitByCorner(p, mid)); }

                    foreach (var p in all)
                    {
                        for (int q = 0; q < 4; q++)
                        {
                            Vector3 c = centers[q];
                            Vector3 pc = p.b.center;
                            float dyz = new Vector2(pc.y - c.y, pc.z - c.z).magnitude;
                            float dx = Mathf.Abs(pc.x - c.x);
                            float maxS = Mathf.Max(p.b.size.y, p.b.size.z);
                            if (dx > 0.32f || maxS > radius * 2.2f) continue;
                            bool centered = dyz < 0.06f && maxS > radius * 0.5f;            // Reifen, Felge, Scheibe
                            bool nut = maxS < 0.08f && dyz < radius * 0.6f;                 // Radmuttern
                            if (centered || nut) { p.group = q; break; }
                            if (q < 2 && dyz < radius * 0.9f && maxS < radius * 1.3f && p.b.max.y < c.y + radius) { p.group = 10 + q; break; }   // Bremssattel vorn lenkt mit
                        }
                    }
                }
            }

            // ---- Nullpunkt: Mitte zwischen den Raedern, Radaufstandspunkt bei GroundY ----
            Vector3 origin;
            if (tyre != null)
            {
                Vector3 mid = (centers[0] + centers[1] + centers[2] + centers[3]) / 4f;
                origin = new Vector3(mid.x, mid.y - radius - GroundY, mid.z);
            }
            else origin = new Vector3(B.center.x, B.min.y - GroundY, B.center.z);
            Matrix4x4 toLocal = Matrix4x4.Translate(-origin);
            for (int q = 0; q < 4; q++) centers[q] -= origin;

            // ---- Ausgabe ----
            if (!AssetDatabase.IsValidFolder("Assets/GT/Resources")) AssetDatabase.CreateFolder("Assets/GT", "Resources");
            if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/GT/Resources", "Cars");
            string meshDir = $"{OutDir}/{d.id}_Meshes";
            if (AssetDatabase.IsValidFolder(meshDir)) AssetDatabase.DeleteAsset(meshDir);
            AssetDatabase.CreateFolder(OutDir, d.id + "_Meshes");

            var root = new GameObject(d.id);
            var model = root.AddComponent<GT.CarModel>();
            model.title = d.title;
            model.credit = d.credit;
            model.wheelCenters = centers;
            model.wheelRadius = radius;
            model.powerScale = d.power;
            model.massKg = d.mass;
            model.paintMaterial = d.paintMaterial;

            var bodyParts = all.FindAll(p => p.group < 0);
            Bounds bb = Total(bodyParts);
            FindPieces(d, all, bodyParts, bb);
            bodyParts = all.FindAll(p => p.group < 0 && p.piece == null);
            bb.center -= origin;
            model.body = bb;
            model.eye = new Vector3(d.eyeX, bb.max.y - 0.36f + d.eyeUp, -0.25f);
            Build(root.transform, "Karosserie", bodyParts, toLocal, meshDir, d.id + "_body");
            var names = new List<string>();
            foreach (var p in all) if (p.piece != null && !names.Contains(p.piece)) names.Add(p.piece);
            var pieces = new List<GT.CarModel.Piece>();
            foreach (var n in names)
            {
                var pp = all.FindAll(p => p.piece == n);
                var pb = Total(pp); pb.center -= origin;
                pieces.Add(new GT.CarModel.Piece { name = n, b = pb, t = Build(root.transform, "Teil " + n, pp, toLocal, meshDir, d.id + "_" + n) });
            }
            model.pieces = pieces.ToArray();
            Debug.Log($"[Auto] {d.id}: abreissbar: {string.Join(", ", names)}");
            string[] wn = { "vorn links", "vorn rechts", "hinten links", "hinten rechts" };
            for (int q = 0; q < 4; q++)
            {
                if (tyre == null) break;
                var w = Build(root.transform, "Rad " + wn[q], all.FindAll(p => p.group == q),
                    Matrix4x4.Translate(-(centers[q] + origin)), meshDir, $"{d.id}_wheel{q}");
                w.localPosition = centers[q];
                model.wheels[q] = w;
                var kp = all.FindAll(p => p.group == 10 + q);
                if (kp.Count > 0)
                {
                    var k = Build(root.transform, "Achsschenkel " + wn[q], kp, Matrix4x4.Translate(-(centers[q] + origin)), meshDir, $"{d.id}_knuckle{q}");
                    k.localPosition = centers[q];
                    model.knuckles[q] = k;
                }
            }

            // ---- Lenkrad: Pivot = Mitte, Drehachse = Richtung geringster Ausdehnung (Lenksaeule) ----
            var sw = all.FindAll(p => p.group == 20);
            if (sw.Count > 0)
            {
                Bounds sb = Total(sw);
                Vector3 pivot = sb.center - origin;
                Vector3 axis = ColumnAxis(sw);
                var t = Build(root.transform, "Lenkrad", sw, Matrix4x4.Translate(-(sb.center)), meshDir, d.id + "_steer");
                t.localPosition = pivot;
                model.steeringWheel = t;
                if (!string.IsNullOrEmpty(d.matsFrom)) axis = AssetDatabase.LoadAssetAtPath<GameObject>($"{OutDir}/{d.matsFrom}.prefab").GetComponent<GT.CarModel>().steerAxis;
                model.steerAxis = axis;
                // Auge hinter dem Lenkrad
                model.eye = new Vector3(pivot.x, pivot.y + 0.2f + d.eyeUp, pivot.z - 0.55f);
                Debug.Log($"[Auto] {d.id}: Lenkrad bei {pivot}, Achse {axis}");
            }

            // neuer Innenraum (CockpitBau): Lage der Quelle im fertigen Auto merken; ohne eigenes Lenkrad sitzt das Auge hinter dem neuen
            model.innenOrt = -origin; model.innenDreh = holder.transform.rotation; model.innenMass = scale;
            var innen = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/GT/CarModels/Innen/{d.id}_Innen.glb");
            if (innen && sw.Count == 0) foreach (var tr in innen.GetComponentsInChildren<Transform>())
                if (tr.name == "LENK") { var lp = model.innenOrt + model.innenDreh * (tr.position * scale); model.eye = lp + new Vector3(0, 0.2f + d.eyeUp, -0.55f); model.eye.y = Mathf.Min(model.eye.y, bb.max.y - 0.2f); }

            SeatHeight(d, model, root.transform.Find("Karosserie").GetComponent<MeshFilter>().sharedMesh);

            // ---- Lackierungen ----
            FixMaterials(d, root, model);

            int counted = 0; foreach (var p in all) if (p.group >= 0) counted++;
            Debug.Log($"[Auto] {d.id}: Radius {radius:0.000} m, Radstand {centers[0].z - centers[2].z:0.00} m, Spur {centers[1].x - centers[0].x:0.00} m, " +
                      $"{counted} Teile an Raedern/Lenkrad, Karosserie {bb.size.x:0.00} x {bb.size.y:0.00} x {bb.size.z:0.00}");

            MaskenBau.Baue(root, model, d.id);
            FernBau.Baue(root, model, meshDir, d.id);
            TeileBau.Baue(root, model, meshDir, d.id);
            PrefabUtility.SaveAsPrefabAsset(root, $"{OutDir}/{d.id}.prefab");
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(holder);
            foreach (var p in all) if (p.temp) Object.DestroyImmediate(p.mesh);
        }


        // ---------------- Materialien (Innenraum, Lack) ----------------
        /// <summary>
        /// Viele Materialien des Modells haben keine Textur und waeren weiss. Nach Namen bekommen sie passende Farben
        /// (Carbon, Alcantara, Kunststoff, Metall, Bremssaettel); der Lack bekommt die Schattierungs-Maske (dunkler Innenraum).
        /// Die angepassten Materialien werden als eigene Assets gespeichert und im Prefab eingesetzt.
        /// </summary>
        static void FixMaterials(Def d, GameObject root, GT.CarModel model)
        {
            string dir = $"{OutDir}/{d.id}_Mats";
            if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir);
            AssetDatabase.CreateFolder(OutDir, d.id + "_Mats");
            Texture2D mask = string.IsNullOrEmpty(d.paintMask) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(d.paintMask);
            Texture2D fabric = string.IsNullOrEmpty(d.fabric) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(d.fabric);
            var map = new Dictionary<Material, Material>();
            var shared = new Dictionary<string, Material>();
            if (!string.IsNullOrEmpty(d.matsFrom))
                foreach (var r in AssetDatabase.LoadAssetAtPath<GameObject>($"{OutDir}/{d.matsFrom}.prefab").GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials) if (m) shared[System.Text.RegularExpressions.Regex.IsMatch(AssetDatabase.GetAssetPath(m), "_Mats/") ? System.Text.RegularExpressions.Regex.Replace(m.name, "_\\d+$", "") : m.name] = m;
            int changed = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (!src) continue;
                    if (!map.TryGetValue(src, out var dst) && (shared.TryGetValue(src.name, out dst) || common.TryGetValue(src.name, out dst))) map[src] = dst;
                    if (!dst && IsShared(src.name))
                    {
                        bool tex = src.HasProperty("baseColorTexture") && src.GetTexture("baseColorTexture");
                        if (!tex) Debug.LogError($"[Auto] {d.id}: gemeinsames Material {src.name} hat keine Textur");
                        map[src] = common[src.name] = dst = src;
                    }
                    if (!dst)
                    {
                        if (shared.Count > 0) Debug.LogWarning($"[Auto] {d.id}: Material {src.name} fehlt in {d.matsFrom}");
                        dst = Restyle(d, src, mask, fabric);
                        if (dst)
                        {
                            dst.name = src.name;
                            AssetDatabase.CreateAsset(dst, $"{dir}/{src.name}_{map.Count}.mat");
                            changed++;
                        }
                        else dst = src;
                        map[src] = dst;
                    }
                    mats[i] = dst;
                }
                r.sharedMaterials = mats;
            }
            // Lackfarben: Grundfarbe umfaerben (Maske bleibt)
            if (!string.IsNullOrEmpty(d.paintMaterial))
            {
                model.paintMaterial = d.paintMaterial;
                model.colorProperty = "baseColorFactor";
                model.liveryHues = LiveryHues;
            }
            model.liveries = new Texture2D[0];
            Debug.Log($"[Auto] {d.id}: {changed} Materialien angepasst (Maske {(mask ? mask.name : "-")}, Stoff {(fabric ? fabric.name : "-")})");
        }

        static Material Restyle(Def d, Material src, Texture2D mask, Texture2D fabric)
        {
            string n = src.name.ToUpperInvariant();
            bool hasTex = src.HasProperty("baseColorTexture") && src.GetTexture("baseColorTexture");
            const string C = "baseColorFactor", M = "metallicFactor", R = "roughnessFactor";
            Material Make(Color c, float metal, float rough, Texture2D tex = null)
            {
                var m = new Material(src);
                if (m.HasProperty(C)) m.SetColor(C, c);
                if (m.HasProperty(M)) m.SetFloat(M, metal);
                if (m.HasProperty(R)) m.SetFloat(R, rough);
                if (tex && m.HasProperty("baseColorTexture")) m.SetTexture("baseColorTexture", tex);
                return m;
            }
            if (!string.IsNullOrEmpty(d.paintMaterial) && src.name.StartsWith(d.paintMaterial))
                return null;   // Lack bleibt einfarbig (die Masken-UVs passen nicht zur Aussenhaut)
            int art = !Formel.Contains(d.id.Replace("_KI", "")) ? 0 : src.name.StartsWith("Kante") ? 1 : src.name.StartsWith("Reifen") ? 2 : src.name.StartsWith("FelgeDunkel") ? 3 : src.name.StartsWith("Schwarz") ? 4 : 0;
            if (art > 0)
            {
                var m = new Material(Shader.Find("GT/Teile")); m.SetColor(C, src.HasProperty(C) ? src.GetColor(C) : Color.black); m.SetFloat(M, src.HasProperty(M) ? src.GetFloat(M) : 0); m.SetFloat(R, src.HasProperty(R) ? src.GetFloat(R) : 0.5f);
                m.SetFloat("_Art", art); m.SetFloat("_Radius", d.tyreR); return m;
            }
            if (hasTex) return null;   // hat eigene Textur (Decals, Displays, Gurte ...)
            bool Has(params string[] keys) { foreach (var k in keys) if (n.Contains(k)) return true; return false; }
            if (Has("CALIPER")) return Make(new Color(0.75f, 0.06f, 0.05f), 0.3f, 0.35f);
            if (Has("CARBON", "KEVLAR")) return Make(new Color(0.055f, 0.055f, 0.06f), 0.2f, 0.3f);
            if (Has("ALCANTARA", "FOAM", "SEAT")) return Make(new Color(0.28f, 0.28f, 0.3f), 0f, 0.95f, fabric);
            if (Has("METAL", "EXALT", "RADIATOR", "WELD")) return Make(new Color(0.55f, 0.55f, 0.57f), 0.85f, 0.4f);
            if (Has("EXT_RIM")) return Make(new Color(0.16f, 0.16f, 0.17f), 0.7f, 0.35f);
            if (Has("MECHANICS", "TAMP", "CHASSIS")) return Make(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.6f);
            if (Has("STEER", "PLASTIC", "ELECTRONICS", "DASH", "CABLE", "MANG", "BORRACHA", "OCCLUSION", "RACELOGIC", "SAS", "GRID", "WORLDGRID"))
                return Make(new Color(0.07f, 0.07f, 0.075f), 0.05f, 0.7f);
            return null;
        }

        // ---------------- Lackierungen ----------------
        static Texture2D[] MakeLiveries(Def d, List<Part> all, GT.CarModel model)
        {
            if (string.IsNullOrEmpty(d.paintMaterial) || string.IsNullOrEmpty(d.skinSource) || !File.Exists(d.skinSource)) return new Texture2D[0];
            // Originaltextur am Lackmaterial finden
            // Material suchen, das die Lackier-Textur (Name wie die Quelldatei, z. B. "EXT_Skin") als Farbtextur traegt
            string skinName = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(d.skinSource));
            Material paint = null;
            Texture skin = null; string prop = null;
            var seen = new HashSet<Material>();
            foreach (var p in all)
                foreach (var m in p.mats)
                {
                    if (!m || !seen.Add(m)) continue;
                    foreach (var n in m.GetTexturePropertyNames())
                    {
                        var tx = m.GetTexture(n);
                        if (!tx) continue;
                        string ln = n.ToLowerInvariant();
                        bool colorSlot = ln.Contains("basecolor") || ln.Contains("maintex") || ln.Contains("basemap") || ln.Contains("albedo");
                        bool nameHit = tx.name.ToLowerInvariant().Contains("skin") || tx.name.Contains(skinName);
                        bool matHit = m.name.StartsWith(d.paintMaterial);
                        if (colorSlot && (nameHit || matHit) && (skin == null || (nameHit && tx.width >= skin.width))) { skin = tx; prop = n; paint = m; }
                    }
                }
            if (!paint)
            {
                // keine Lackier-Textur: Lack ist ein reines Farbmaterial -> Varianten ueber die Grundfarbe
                foreach (var p in all) foreach (var m in p.mats) if (m && m.name.StartsWith(d.paintMaterial)) { paint = m; break; }
                if (!paint) { Debug.LogWarning($"[Auto] {d.id}: Lackmaterial {d.paintMaterial} nicht gefunden"); return new Texture2D[0]; }
                string cp = paint.HasProperty("baseColorFactor") ? "baseColorFactor" : paint.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                model.paintMaterial = paint.name;
                model.colorProperty = cp;
                model.liveryHues = LiveryHues;
                Debug.Log($"[Auto] {d.id}: Lack {paint.name} ohne Textur, Farbe {paint.GetColor(cp)} in {cp} -> {LiveryHues.Length} Farbvarianten");
                return new Texture2D[0];
            }
            model.paintMaterial = paint.name;
            Debug.Log($"[Auto] {d.id}: Lackmaterial {paint.name}, Shader {paint.shader.name}, Textur {(skin ? skin.name + " " + skin.width : "-")} in {prop}");
            model.skin = skin;
            model.skinProperty = prop;

            var srcTex = new Texture2D(2, 2);
            srcTex.LoadImage(File.ReadAllBytes(d.skinSource));
            int size = Mathf.Min(2048, srcTex.width);
            var small = Downscale(srcTex, size);
            Object.DestroyImmediate(srcTex);
            var px = small.GetPixels32();
            var list = new List<Texture2D>();
            string dir = $"{OutDir}/{d.id}_Liveries";
            if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir);
            AssetDatabase.CreateFolder(OutDir, d.id + "_Liveries");
            for (int k = 1; k < LiveryHues.Length; k++)
            {
                float hue = LiveryHues[k];
                var o = new Color32[px.Length];
                for (int i = 0; i < px.Length; i++)
                {
                    Color c = px[i];
                    Color.RGBToHSV(c, out float h, out float s, out float v);
                    float dh = Mathf.Abs(Mathf.DeltaAngle(h * 360f, d.skinHue * 360f));
                    if (s > 0.3f && dh < 40f)
                    {
                        // Gelb/Weiss-Varianten etwas heller, Blau etwas dunkler wirkt natuerlicher
                        float nv = Mathf.Clamp01(v * (hue > 0.1f && hue < 0.2f ? 1.15f : 1f));
                        Color nc = Color.HSVToRGB(hue, Mathf.Clamp01(s * 1.05f), nv);
                        float w = Mathf.Clamp01((40f - dh) / 12f);
                        c = Color.Lerp(c, nc, w);
                    }
                    o[i] = c;
                }
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.SetPixels32(o); tex.Apply();
                string path = $"{dir}/livery{k}.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.sRGBTexture = true; imp.mipmapEnabled = true; imp.maxTextureSize = 2048;
                imp.textureCompression = TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
                list.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            Object.DestroyImmediate(small);
            Debug.Log($"[Auto] {d.id}: {list.Count} Lackierungen erzeugt");
            return list.ToArray();
        }

        static Texture2D Downscale(Texture2D src, int size)
        {
            if (src.width == size) { var c = new Texture2D(size, size, TextureFormat.RGBA32, false); c.SetPixels32(src.GetPixels32()); c.Apply(); return c; }
            var dst = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var o = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    o[y * size + x] = src.GetPixelBilinear((x + 0.5f) / size, (y + 0.5f) / size);
            dst.SetPixels(o); dst.Apply();
            return dst;
        }

        /// <summary>Achse geringster Ausdehnung in der Y-Z-Ebene (Lenksaeule), als lokale Richtung.</summary>
        static Vector3 ColumnAxis(List<Part> parts)
        {
            var pts = new List<Vector3>();
            foreach (var p in parts)
            {
                var v = p.mesh.vertices;
                int step = Mathf.Max(1, v.Length / 4000);
                for (int i = 0; i < v.Length; i += step) pts.Add(p.m.MultiplyPoint3x4(v[i]));
            }
            Vector3 c = Vector3.zero; foreach (var q in pts) c += q; c /= Mathf.Max(1, pts.Count);
            float best = float.MaxValue; Vector3 bestAxis = Vector3.forward;
            for (int a = 0; a < 180; a++)
            {
                float th = a * Mathf.Deg2Rad;
                var ax = new Vector3(0, Mathf.Sin(th), Mathf.Cos(th));
                float var = 0;
                foreach (var q in pts) { float s = Vector3.Dot(q - c, ax); var += s * s; }
                if (var < best) { best = var; bestAxis = ax; }
            }
            if (bestAxis.z < 0) bestAxis = -bestAxis;   // nach vorn zeigend
            return bestAxis;
        }

        // ---------------- Hilfen ----------------
        static bool IsWheelName(string n)
        {
            n = n.ToLowerInvariant();
            return n.Contains("tyre") || n.Contains("tire") || n.Contains("wheel") || n.Contains("rim") || n.Contains("disc") || n.Contains("hub");
        }

        static float TyreDiameter(List<Part> all, Bounds B)
        {
            float best = 0;
            foreach (var p in all)
            {
                var n = p.name.ToLowerInvariant();
                if (n.Contains("tyre") || n.Contains("tire")) best = Mathf.Max(best, p.b.size.y);
            }
            if (best > 0) return best;
            foreach (var p in all)
            {
                var s = p.b.size;
                if (s.y > 0.3f && s.y < 1.2f && Mathf.Abs(s.y - s.z) < 0.12f * s.y && s.x > 0.08f && s.x < 0.6f && p.b.center.y < B.min.y + 0.7f)
                    best = Mathf.Max(best, s.y);
            }
            return best;
        }

        static bool InsideWheels(Part p, Vector3[] centers, float radius)
        {
            var v = p.mesh.vertices;
            if (v.Length == 0) return false;
            foreach (var lv in v)
            {
                var w = p.m.MultiplyPoint3x4(lv);
                bool inside = false;
                foreach (var c in centers)
                    if (Mathf.Abs(w.x - c.x) < 0.35f && new Vector2(w.y - c.y, w.z - c.z).magnitude < radius * 1.08f) { inside = true; break; }
                if (!inside) return false;
            }
            return true;
        }

        /// <summary>
        /// Abreissbare Teile: Knoten TEIL_x (Blender-Skript), Tueren des Porsche ueber den Namen; Spiegel und Porsche-Fluegel stecken
        /// in der Karosserie und werden als zusammenhaengende Stuecke nach Lage und Groesse herausgeloest.
        /// </summary>
        static void FindPieces(Def d, List<Part> all, List<Part> body, Bounds bb)
        {
            var have = new HashSet<string>();
            bool porsche = d.id.StartsWith("Porsche");
            foreach (var p in body)
            {
                var m = System.Text.RegularExpressions.Regex.Match(p.name, "TEIL_([A-Za-z]+)");
                if (m.Success) p.piece = m.Groups[1].Value;
                else if (porsche && p.name.Contains("DOOR_L")) p.piece = "TuerL";
                else if (porsche && p.name.Contains("DOOR_R")) p.piece = "TuerR";
                if (p.piece != null) have.Add(p.piece);
            }
            if (have.Contains("SpiegelL") || have.Contains("OhrL") || d.id == "Prototyp") return;

            float half = bb.size.x * 0.5f;
            var comps = new List<(Part p, List<int> tris, Bounds b)>();
            foreach (var p in body) if (p.piece == null) foreach (var (t, b) in Components(p)) comps.Add((p, t, b));
            var take = new Dictionary<int, string>();
            void Grow(string name, System.Func<Bounds, bool> seed, float pad)
            {
                Bounds u = default; bool any = false;
                for (int i = 0; i < comps.Count; i++) if (!take.ContainsKey(i) && seed(comps[i].b)) { take[i] = name; if (any) u.Encapsulate(comps[i].b); else { u = comps[i].b; any = true; } }
                if (!any) return;
                u.Expand(pad);
                for (int i = 0; i < comps.Count; i++) if (!take.ContainsKey(i) && u.Contains(comps[i].b.min) && u.Contains(comps[i].b.max)) take[i] = name;
            }
            foreach (int s in new[] { -1, 1 })
                Grow(s < 0 ? "SpiegelL" : "SpiegelR", b =>
                {
                    float h = (b.center.y - bb.min.y) / bb.size.y;
                    return (b.center.x - bb.center.x) * s > half * 0.78f && Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) < 0.5f && b.size.y > 0.07f && b.size.x > 0.05f
                        && h > 0.5f && h < 0.88f && b.center.z > bb.center.z - 0.1f && b.center.z < bb.center.z + 1.2f;
                }, 0.05f);
            if (porsche) Grow("Fluegel", b => b.max.z < bb.min.z + 0.95f && b.min.y > bb.min.y + 0.66f * bb.size.y && b.size.x < 2.1f, 0.03f);
            if (take.Count == 0) return;
            for (int i = 0; i < comps.Count; i++)
            {
                if (!take.TryGetValue(i, out var name)) continue;
                var n = Extract(comps[i].p, comps[i].tris); n.piece = name; all.Add(n);
            }
            // Reste der zerlegten Teile neu zusammensetzen
            foreach (var p in body)
            {
                if (p.piece != null) continue;
                var rest = new List<int>(); bool cut = false;
                for (int i = 0; i < comps.Count; i++) if (comps[i].p == p) { if (take.ContainsKey(i)) cut = true; else rest.AddRange(comps[i].tris); }
                if (!cut) continue;
                all.Remove(p);
                if (rest.Count > 0) all.Add(Extract(p, rest));
            }
        }

        /// <summary>Zusammenhaengende Stuecke eines Teils: Dreiecke (Startindex + Untermesh * 2^26) und Masse in Weltkoordinaten.</summary>
        static List<(List<int> tris, Bounds b)> Components(Part p)
        {
            var v = p.mesh.vertices; var up = new int[v.Length]; var w = new Vector3[v.Length]; var at = new Dictionary<Vector3Int, int>();
            int Find(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            for (int i = 0; i < v.Length; i++)
            {
                w[i] = p.m.MultiplyPoint3x4(v[i]);
                var k = Vector3Int.RoundToInt(w[i] * 2000f);
                if (at.TryGetValue(k, out int j)) up[i] = j; else { at[k] = i; up[i] = i; }
            }
            for (int s = 0; s < p.mesh.subMeshCount; s++)
            {
                var t = p.mesh.GetTriangles(s);
                for (int k = 0; k < t.Length; k += 3) { up[Find(t[k + 1])] = Find(t[k]); up[Find(t[k + 2])] = Find(t[k]); }
            }
            var res = new Dictionary<int, (List<int>, Bounds)>();
            for (int s = 0; s < p.mesh.subMeshCount; s++)
            {
                var t = p.mesh.GetTriangles(s);
                for (int k = 0; k < t.Length; k += 3)
                {
                    int r = Find(t[k]);
                    if (!res.TryGetValue(r, out var c)) c = (new List<int>(), new Bounds(w[t[k]], Vector3.zero));
                    c.Item1.Add(k + (s << 26));
                    for (int j = 0; j < 3; j++) c.Item2.Encapsulate(w[t[k + j]]);
                    res[r] = c;
                }
            }
            return new List<(List<int>, Bounds)>(res.Values);
        }

        static Part Extract(Part p, List<int> list)
        {
            var mesh = p.mesh; int subs = mesh.subMeshCount;
            var tris = new int[subs][]; var lists = new List<int>[subs];
            for (int s = 0; s < subs; s++) { tris[s] = mesh.GetTriangles(s); lists[s] = new List<int>(); }
            var map = new Dictionary<int, int>(); var order = new List<int>();
            foreach (int e in list)
            {
                int s = e >> 26, k = e & ((1 << 26) - 1);
                for (int j = 0; j < 3; j++)
                {
                    int i = tris[s][k + j];
                    if (!map.TryGetValue(i, out int n)) { map[i] = n = order.Count; order.Add(i); }
                    lists[s].Add(n);
                }
            }
            var o = order.ToArray(); var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            var v = mesh.vertices; var nn = mesh.normals; var t = mesh.tangents; var uv = mesh.uv; var uv2 = mesh.uv2; var col = mesh.colors;
            m.vertices = Pick(v, o);
            if (nn.Length == v.Length) m.normals = Pick(nn, o);
            if (t.Length == v.Length) m.tangents = Pick(t, o);
            if (uv.Length == v.Length) m.uv = Pick(uv, o);
            if (uv2.Length == v.Length) m.uv2 = Pick(uv2, o);
            if (col.Length == v.Length) m.colors = Pick(col, o);
            m.subMeshCount = subs;
            for (int s = 0; s < subs; s++) m.SetTriangles(lists[s], s);
            m.RecalculateBounds();
            var part = new Part { mesh = m, m = p.m, mats = p.mats, temp = true, name = p.name, group = p.group };
            Bounds b = default;
            for (int i = 0; i < o.Length; i++) { var q = p.m.MultiplyPoint3x4(v[o[i]]); if (i == 0) b = new Bounds(q, Vector3.zero); else b.Encapsulate(q); }
            part.b = b;
            return part;
        }

        /// <summary>Mesh nach Fahrzeugecken (vorn/hinten, links/rechts um pivot) in bis zu vier Teile zerlegen.</summary>
        static List<Part> SplitByCorner(Part p, Vector3 pivot)
        {
            var res = new List<Part>();
            var mesh = p.mesh;
            var v = mesh.vertices; var n = mesh.normals; var t = mesh.tangents; var uv = mesh.uv; var uv2 = mesh.uv2; var col = mesh.colors;
            var w = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) w[i] = p.m.MultiplyPoint3x4(v[i]);
            int subs = mesh.subMeshCount;
            var tris = new int[subs][];
            for (int s = 0; s < subs; s++) tris[s] = mesh.GetTriangles(s);
            for (int q = 0; q < 4; q++)
            {
                var map = new Dictionary<int, int>();
                var lists = new List<int>[subs];
                int count = 0;
                for (int s = 0; s < subs; s++)
                {
                    lists[s] = new List<int>();
                    var tr = tris[s];
                    for (int k = 0; k + 2 < tr.Length; k += 3)
                    {
                        Vector3 c = (w[tr[k]] + w[tr[k + 1]] + w[tr[k + 2]]) / 3f;
                        int qq = (c.z > pivot.z ? 0 : 2) + (c.x < pivot.x ? 0 : 1);
                        if (qq != q) continue;
                        for (int j = 0; j < 3; j++)
                        {
                            int idx = tr[k + j];
                            if (!map.TryGetValue(idx, out int ni)) { ni = map.Count; map[idx] = ni; }
                            lists[s].Add(ni);
                        }
                        count++;
                    }
                }
                if (count == 0) continue;
                var order = new int[map.Count];
                foreach (var kv in map) order[kv.Value] = kv.Key;
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.vertices = Pick(v, order);
                if (n.Length == v.Length) m.normals = Pick(n, order);
                if (t.Length == v.Length) m.tangents = Pick(t, order);
                if (uv.Length == v.Length) m.uv = Pick(uv, order);
                if (uv2.Length == v.Length) m.uv2 = Pick(uv2, order);
                if (col.Length == v.Length) m.colors = Pick(col, order);
                m.subMeshCount = subs;
                for (int s = 0; s < subs; s++) m.SetTriangles(lists[s], s);
                m.RecalculateBounds();
                res.Add(new Part { mesh = m, m = p.m, mats = p.mats, b = WorldBounds(m, p.m), temp = true, name = p.name + "#" + q });
            }
            if (p.temp) Object.DestroyImmediate(p.mesh);
            return res;
        }

        static T[] Pick<T>(T[] src, int[] order)
        {
            var r = new T[order.Length];
            for (int i = 0; i < order.Length; i++) r[i] = src[order[i]];
            return r;
        }

        static Bounds WorldBounds(Mesh mesh, Matrix4x4 m)
        {
            var lb = mesh.bounds;
            var wb = new Bounds(m.MultiplyPoint3x4(lb.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                wb.Encapsulate(m.MultiplyPoint3x4(c));
            }
            return wb;
        }

        /// <summary>Einzelne verirrte Teile weit ausserhalb der Karosserie (Modellierfehler) und ausgeschlossene Teile verwerfen.</summary>
        static List<Part> CollectClean(GameObject inst, Def d)
        {
            var all = Collect(inst);
            if (d.exclude != null)
                all.RemoveAll(p =>
                {
                    foreach (var e in d.exclude) if (p.name.Contains(e)) { if (p.temp) Object.DestroyImmediate(p.mesh); return true; }
                    return false;
                });
            var big = all.FindAll(p => p.b.size.magnitude > 1.0f);
            if (big.Count == 0) return all;
            var core = Total(big);
            core.Expand(0.1f);
            var keep = new List<Part>();
            foreach (var p in all)
            {
                if (core.Intersects(p.b)) keep.Add(p);
                else if (p.temp) Object.DestroyImmediate(p.mesh);
            }
            return keep;
        }

        static string PathOf(Transform t, Transform root)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p && p != root; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        static List<Part> Collect(GameObject inst)
        {
            var list = new List<Part>();
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                Mesh mesh = null; Matrix4x4 m; bool temp = false;
                if (r is SkinnedMeshRenderer smr)
                {
                    mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                    smr.BakeMesh(mesh, true);
                    temp = true;
                    m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                }
                else
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (!mf || !mf.sharedMesh) continue;
                    mesh = mf.sharedMesh;
                    m = r.transform.localToWorldMatrix;
                }
                if (mesh.vertexCount == 0) continue;
                list.Add(new Part { mesh = mesh, m = m, mats = r.sharedMaterials, b = WorldBounds(mesh, m), temp = temp, name = PathOf(r.transform, inst.transform) });
            }
            return list;
        }

        static Bounds Total(List<Part> parts)
        {
            if (parts.Count == 0) return new Bounds();
            var b = parts[0].b;
            foreach (var p in parts) b.Encapsulate(p.b);
            return b;
        }

        /// <summary>Teile je Material zu einem Mesh mit Submeshes zusammenfassen, als Asset speichern.</summary>
        /// <summary>Formel bleibt: hoeher haette man den Halo genau vor den Augen. Fahrerauge so hoch wie moeglich setzen (hoechstens 9 cm ueber der bisherigen Lage), mit 9 cm Luft zum Dach.</summary>
        static void SeatHeight(Def d, GT.CarModel model, Mesh body)
        {
            var v = body.vertices; var tri = body.triangles;
            float Roof(float x, float y, float z)
            {
                float best = 99f;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                    if (a.y < y && b.y < y && c.y < y) continue;
                    float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(den) < 1e-9f) continue;
                    float p = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / den, q = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / den;
                    if (p < 0 || q < 0 || p + q > 1) continue;
                    float h = p * a.y + q * b.y + (1 - p - q) * c.y;
                    if (h > y && h < best) best = h;
                }
                return best;
            }
            Vector3 e = model.eye;
            model.roof = new float[5];
            for (int k = 0; k < 5; k++)
            {
                model.roof[k] = 99f;
                foreach (float dx in new[] { -0.07f, 0f, 0.07f }) model.roof[k] = Mathf.Min(model.roof[k], Roof(e.x + dx, e.y + 0.02f, e.z - 0.2f + k * 0.1f));
            }
            float old = e.y, roof = Mathf.Min(model.roof[2], model.roof[3]);
            e.y = Mathf.Max(old, Mathf.Min(old + (GT.CarSpecs.Get(d.id).Offen ? 0f : 0.09f), roof - 0.09f));
            model.eye = e;
            Debug.Log($"[Auto] {d.id}: Auge {old:0.00} -> {e.y:0.00} m, Dach {roof:0.00}");
        }

        static Transform Build(Transform parent, string name, List<Part> parts, Matrix4x4 toLocal, string dir, string assetName)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (parts.Count == 0) return go.transform;
            var byMat = new Dictionary<Material, List<CombineInstance>>();
            var order = new List<Material>();
            foreach (var p in parts)
                for (int s = 0; s < p.mesh.subMeshCount; s++)
                {
                    var mat = s < p.mats.Length ? p.mats[s] : p.mats[p.mats.Length - 1];
                    if (!mat || p.mesh.GetIndexCount(s) == 0) continue;     // leere Teilnetze laesst CombineMeshes weg, dann verrutschen alle Materialien
                    if (!byMat.TryGetValue(mat, out var l)) { byMat[mat] = l = new List<CombineInstance>(); order.Add(mat); }
                    l.Add(new CombineInstance { mesh = p.mesh, subMeshIndex = s, transform = toLocal * p.m });
                }
            var subs = new List<CombineInstance>();
            var tmp = new List<Mesh>();
            foreach (var mat in order)
            {
                var sm = new Mesh { indexFormat = IndexFormat.UInt32 };
                sm.CombineMeshes(byMat[mat].ToArray(), true, true);
                tmp.Add(sm);
                subs.Add(new CombineInstance { mesh = sm, transform = Matrix4x4.identity });
            }
            var mesh = new Mesh { name = assetName, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(subs.ToArray(), false, false);
            mesh.RecalculateBounds();
            if (!mesh.HasVertexAttribute(VertexAttribute.Tangent) && mesh.HasVertexAttribute(VertexAttribute.TexCoord0)) mesh.RecalculateTangents();
            mesh.UploadMeshData(false);
            foreach (var t in tmp) Object.DestroyImmediate(t);
            AssetDatabase.CreateAsset(mesh, $"{dir}/{assetName}.asset");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = order.ToArray();
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }
    }
}
