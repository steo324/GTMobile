using System.Collections.Generic;
using System.Globalization;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace GT
{
    /// <summary>Rundkurs: Stuetzpunkte (x, Hoehe, z) als geschlossene Kurve, Start/Ziel bei Punkt 0.</summary>
    public class TrackDef
    {
        public string id, name, info;
        public Vector3[] pts;
        public float width = 12f;
        public int pitSide = -1;          // Boxenseite an der Start-Ziel-Geraden: -1 links, +1 rechts
        public float forest = 0.6f;       // Baumdichte
        public Color grass = new Color(0.30f, 0.45f, 0.18f);
        public int runden = 3, testRunden = 2;          // Vorschlag im Menue, Runden im Selbsttest
        public bool berge;                // echte Hoehen: Kuppen, Senken und Steigung zaehlen im Tempoprofil, das Gelaende folgt der Strecke
        public int oval;                  // 0 Rundkurs, -1 Oval linksherum: Mauer direkt an der Aussenbahn, keine Curbs, kein Kies
        public float bank, bankRadius = 100;             // Ueberhoehung (Tangens), voll erreicht bei diesem Kurvenradius
        public Vector2[] bankVonBis;      // nur in diesen Abschnitten (m), sonst ueberall
        public float wiese = 14f, kies = 30f;            // Auslauf bis zur Mauer
        public bool frei;                 // offene Welt: Landstrasse ohne Mauern, Curbs und Boxen
        public bool autobahn;             // offene Welt nur aus Highway mit dichtem Verkehr
        public bool stadt;                // offene Welt mit Stadt neben der Start-Geraden, die Strasse ist ein Highway
    }

    public static class Tracks
    {
        /// <summary>Welt der freien Fahrt; steht nicht in der Streckenliste. Um den Ursprung ist die Strasse gerade und eben (Stuntpark).</summary>
        public static readonly TrackDef Frei = new TrackDef
        {
            id = "frei", name = "Freie Fahrt", forest = 0.6f, width = 9f, grass = new Color(0.31f, 0.46f, 0.19f), berge = true, frei = true,
            pts = new[]
            {
                new Vector3(0, 10, 0), new Vector3(250, 10, 0), new Vector3(400, 10, 0), new Vector3(650, 13, -50), new Vector3(880, 24, -230), new Vector3(980, 38, -500), new Vector3(890, 52, -760),
                new Vector3(660, 60, -880), new Vector3(430, 52, -820), new Vector3(290, 44, -960), new Vector3(80, 46, -1110), new Vector3(-200, 58, -1080), new Vector3(-420, 67, -930), new Vector3(-650, 60, -980),
                new Vector3(-900, 45, -900), new Vector3(-1050, 31, -660), new Vector3(-960, 22, -430), new Vector3(-1080, 16, -220), new Vector3(-900, 12, -20), new Vector3(-620, 10, 22), new Vector3(-380, 10, 0), new Vector3(-150, 10, 0),
            },
        };

        /// <summary>Stadt mit Highway. Zwischen x = -900 und 900 ist die Strasse gerade und eben, rechts davon liegt die Stadt (Stadtplan).</summary>
        public static readonly TrackDef FreiStadt = new TrackDef
        {
            id = "stadt", name = "Stadt & Highway", forest = 0.55f, width = 24f, grass = new Color(0.32f, 0.46f, 0.20f), berge = true, frei = true, stadt = true,
            pts = new[]
            {
                new Vector3(-600, 10, 0), new Vector3(-300, 10, 0), new Vector3(0, 10, 0), new Vector3(300, 10, 0), new Vector3(600, 10, 0), new Vector3(900, 10, 0), new Vector3(1300, 12, 40), new Vector3(1750, 17, 70), new Vector3(2200, 25, -90),
                new Vector3(2560, 33, -470), new Vector3(2720, 40, -980), new Vector3(2800, 42, -1520), new Vector3(2690, 38, -2130), new Vector3(2320, 31, -2660), new Vector3(1740, 25, -2900), new Vector3(1180, 24, -2780), new Vector3(700, 28, -2540), new Vector3(200, 36, -2620),
                new Vector3(-300, 44, -2900), new Vector3(-880, 47, -3110), new Vector3(-1480, 42, -2980), new Vector3(-1970, 34, -2600), new Vector3(-2230, 28, -2060), new Vector3(-2200, 24, -1500), new Vector3(-2330, 20, -950), new Vector3(-2230, 15, -420),
                new Vector3(-1880, 12, -70), new Vector3(-1420, 10, 15), new Vector3(-900, 10, 0),
            },
        };

        /// <summary>Nur Highway: geschlossener Ring aus weiten Boegen, vier Spuren je Richtung (TrackBuilder.Autobahn).</summary>
        public static readonly TrackDef FreiAutobahn = new TrackDef { id = "autobahn", name = "Highway", forest = 0.45f, width = 32f, grass = new Color(0.33f, 0.45f, 0.20f), berge = true, frei = true, autobahn = true, pts = Ring(54) };
        static Vector3[] Ring(int n)
        {
            var p = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = -i * Mathf.PI * 2 / n, r = 2150 + 270 * Mathf.Sin(3 * a + 0.5f) + 130 * Mathf.Sin(5 * a + 1.2f) + 34 * Mathf.Sin(9 * a);
                p[i] = new Vector3(Mathf.Cos(a) * r, 24 + 9 * Mathf.Sin(2 * a + 0.6f) + 4 * Mathf.Sin(5 * a), Mathf.Sin(a) * r);
            }
            return p;
        }

        public static readonly TrackDef[] All =
        {
            new TrackDef
            {
                id = "waldring", name = "Waldring", info = "3,9 km · 12 Kurven · schnelle Schikanen, zwei Haarnadeln",
                pitSide = 1, forest = 0.75f,
                pts = new[]
                {
                    new Vector3(0, 0, 0), new Vector3(330, 1, 0), new Vector3(640, 2, 0),
                    new Vector3(760, 4, -40), new Vector3(795, 6, -140), new Vector3(780, 10, -300),
                    new Vector3(715, 12, -400), new Vector3(745, 13, -500), new Vector3(680, 14, -590),
                    new Vector3(560, 13, -640), new Vector3(420, 12, -625),
                    new Vector3(150, 8, -600), new Vector3(-150, 4, -610),
                    new Vector3(-262, 3, -562), new Vector3(-292, 2, -470), new Vector3(-240, 3, -400),
                    new Vector3(-100, 5, -390), new Vector3(60, 6, -380),
                    new Vector3(180, 8, -335), new Vector3(255, 9, -260), new Vector3(200, 8, -195),
                    new Vector3(60, 6, -180), new Vector3(-100, 5, -170),
                    new Vector3(-275, 3, -150), new Vector3(-350, 1.5f, -75), new Vector3(-285, 0.5f, -2),
                },
            },
            new TrackDef
            {
                id = "bergring", name = "Bergring", info = "3,4 km · gegen den Uhrzeigersinn · Kuppen und Senken, enge Spitzkehre",
                pitSide = -1, forest = 0.5f, grass = new Color(0.33f, 0.47f, 0.2f),
                pts = Polar(new Vector2(0, 0), 0f, new[]
                {
                    new Vector2(270, 420), new Vector2(285, 435), new Vector2(300, 485), new Vector2(320, 430), new Vector2(340, 330),
                    new Vector2(0, 360), new Vector2(20, 500), new Vector2(40, 560), new Vector2(60, 470), new Vector2(78, 270),
                    new Vector2(95, 255), new Vector2(110, 330), new Vector2(128, 520), new Vector2(145, 540), new Vector2(162, 420),
                    new Vector2(180, 330), new Vector2(198, 400), new Vector2(215, 470), new Vector2(228, 480), new Vector2(240, 485),
                    new Vector2(255, 435),
                }),
            },
            new TrackDef
            {
                id = "kuestenring", name = "Küstenring", info = "3,2 km · schnell und flüssig · lange Gerade, weite Bögen, enge Kehre, Schlängelpassage",
                pitSide = 1, forest = 0.3f, width = 13f, grass = new Color(0.40f, 0.50f, 0.24f),
                pts = new[]
                {
                    new Vector3(0, 0, 0), new Vector3(350, 1, 0), new Vector3(700, 2, 0),
                    new Vector3(880, 4, -60), new Vector3(950, 6, -220), new Vector3(930, 8, -380),
                    new Vector3(870, 9, -490), new Vector3(760, 8, -460), new Vector3(640, 7, -390),
                    new Vector3(500, 6, -420), new Vector3(380, 5, -385), new Vector3(260, 5, -420),
                    new Vector3(120, 4, -500), new Vector3(-60, 3, -500), new Vector3(-210, 2, -430),
                    new Vector3(-300, 1, -300), new Vector3(-290, 0.5f, -160), new Vector3(-200, 0, -30),
                },
            },
            new TrackDef
            {
                id = "spa", name = "Spa", info = "7,0 km · Ardennen · 106 m Höhenunterschied, Senke und steile Kuppe, sehr schnell",
                pitSide = 1, forest = 0.85f, width = 13f, grass = new Color(0.27f, 0.43f, 0.17f), berge = true, runden = 2, pts = Lesen(StreckenDaten.Spa),
            },
            new TrackDef
            {
                id = "nordschleife", name = "Nordschleife", info = "20,8 km · Eifel · 288 m Höhenunterschied, über 70 Kurven, schmal · eine Runde dauert 7 bis 10 Minuten",
                pitSide = 1, forest = 0.95f, width = 10f, grass = new Color(0.26f, 0.42f, 0.17f), berge = true, runden = 1, testRunden = 1, wiese = 7f, kies = 13f,
                bank = 0.2f, bankRadius = 40f, bankVonBis = new[] { new Vector2(14100, 14330), new Vector2(18950, 19300) }, pts = Lesen(StreckenDaten.Nordschleife),
            },
            new TrackDef
            {
                id = "superoval", name = "Superoval", info = "4,0 km · linksherum · 22 Grad Steilkurven, Dauervollgas im Windschatten",
                pitSide = -1, forest = 0.35f, width = 16f, oval = -1, bank = 0.40f, bankRadius = 240f, runden = 5, testRunden = 3, pts = Oval(240, 80, 9, 900, 450),
            },
            new TrackDef
            {
                id = "kurzoval", name = "Kurzoval", info = "1,3 km · linksherum · 12 Grad Überhöhung, enge Zweikämpfe, kurze Runden",
                pitSide = -1, forest = 0.45f, width = 15f, oval = -1, bank = 0.21f, bankRadius = 90f, runden = 10, testRunden = 5, pts = Oval(90, 40, 0, 0, 170),
            },
        };

        static Vector3[] Lesen(string s)
        {
            var a = s.Split(','); var p = new Vector3[a.Length];
            for (int i = 0; i < a.Length; i++) { var k = a[i].Split(' '); p[i] = new Vector3(int.Parse(k[0], CultureInfo.InvariantCulture), int.Parse(k[1], CultureInfo.InvariantCulture), int.Parse(k[2], CultureInfo.InvariantCulture)) * 0.1f; p[i].y *= 0.1f; }
            return p;
        }

        /// <summary>
        /// Oval linksherum, Start in der Mitte der Hauptgeraden. Kurvenradius r, Uebergangsbogen lr, Knick der Hauptgeraden (Grad je Haelfte, Radius rk),
        /// gerade Strecke bis zur Kurve. Eine Haelfte wird aus dem Kruemmungsverlauf aufsummiert, die andere gespiegelt; so schliesst sich die Runde genau.
        /// </summary>
        static Vector3[] Oval(float r, float lr, float knick, float rk, float gerade)
        {
            float a = knick * Mathf.Deg2Rad; var seg = new List<Vector3>();      // Laenge, Kruemmung Anfang, Ende
            if (a > 0) { seg.Add(new Vector3(a * rk - lr * 0.5f, 1 / rk, 1 / rk)); seg.Add(new Vector3(lr, 1 / rk, 0)); }
            seg.Add(new Vector3(gerade, 0, 0)); seg.Add(new Vector3(lr, 0, 1 / r)); seg.Add(new Vector3((Mathf.PI - a) * r - lr, 1 / r, 1 / r)); seg.Add(new Vector3(lr, 1 / r, 0));
            var halb = new List<Vector2> { Vector2.zero }; double w = 0, x = 0, z = 0; const double ds = 0.25;
            foreach (var s in seg)
            {
                int n = Mathf.RoundToInt(s.x / (float)ds); double d = s.x / n;
                for (int i = 0; i < n; i++) { double k = s.y + (s.z - s.y) * (i + 0.5) / n; w += k * d * 0.5; x += System.Math.Cos(w) * d; z += System.Math.Sin(w) * d; w += k * d * 0.5; halb.Add(new Vector2((float)x, (float)z)); }
            }
            int m = Mathf.Max(1, Mathf.RoundToInt((float)(x / ds))); double xe = x; for (int i = 1; i <= m; i++) halb.Add(new Vector2((float)(xe * (1 - i / (double)m)), (float)z));
            int teile = Mathf.RoundToInt(halb.Count * (float)ds / 12f); var p = new Vector3[teile * 2];
            for (int i = 0; i <= teile; i++)
            {
                var h = halb[Mathf.Min(halb.Count - 1, Mathf.RoundToInt(i * (halb.Count - 1f) / teile))];
                p[i] = new Vector3(h.x, 0, h.y); if (i > 0 && i < teile) p[teile * 2 - i] = new Vector3(-h.x, 0, h.y);
            }
            return p;
        }

        /// <summary>Punkte aus (Winkel, Radius) um einen Mittelpunkt; Hoehe als sanfte Wellen.</summary>
        static Vector3[] Polar(Vector2 c, float rot, Vector2[] ar)
        {
            var p = new Vector3[ar.Length];
            for (int i = 0; i < ar.Length; i++)
            {
                float a = (ar[i].x + rot) * Mathf.Deg2Rad;
                float y = 14f * Mathf.Sin(a) + 7f * Mathf.Sin(3f * a + 1f) + 20f;
                p[i] = new Vector3(c.x + Mathf.Cos(a) * ar[i].y, y, c.y + Mathf.Sin(a) * ar[i].y);
            }
            return p;
        }

        public static TrackDef Get(string id)
        {
            foreach (var t in All) if (t.id == id) return t;
            return All[0];
        }
    }

    /// <summary>Abgetastete Strecke (alle 2 m) mit Ideallinie und Tempoprofil fuer die KI.</summary>
    public class Track
    {
        public TrackDef def;
        public GameObject root;
        public float spacing = 2f;
        public List<Vector3> center = new List<Vector3>();
        public List<Vector3> right = new List<Vector3>();
        public float[] curvature;        // + = Rechtskurve
        public float halfWidth;
        public float length;
        public int N => center.Count;
        public float[] tan;              // Querneigung (+ = rechts tiefer), Tangens
        float[] kuppe, steig;            // senkrechte Kruemmung (+ = Senke) und Steigung, nur bei echten Hoehen
        /// <summary>Hoehe gegenueber der Mitte durch die Ueberhoehung; ausserhalb der Fahrbahn geht es eben weiter.</summary>
        /// <summary>Oval: Seite der Aussenbahn (0 links, 1 rechts), sonst -1. Dort reicht der Asphalt bis an die Mauer.</summary>
        public int Wandseite => def.oval == 0 ? -1 : def.oval < 0 ? 1 : 0;
        /// <summary>Bis zu welchem Abstand von der Mitte die Strecke auf dieser Seite reicht.</summary>
        public float Rand(int i, float lat) => Wandseite == (lat < 0 ? 0 : 1) ? wall[Wandseite][i] : halfWidth;
        public float Quer(int i, float lat) { float b = halfWidth + 2.5f; return -tan[i] * Mathf.Clamp(lat, -b, b); }
        /// <summary>Punkt auf der Fahrbahn, seitlich lat neben der Mitte.</summary>
        public Vector3 Punkt(int i, float lat) { i = Wrap(i); var p = center[i] + right[i] * lat; p.y += Quer(i, lat); return p; }
        public Vector3 Up(int i) { i = Wrap(i); var r = right[i]; r.y = -tan[i]; return Vector3.Cross(Forward(i), r).normalized; }

        // Streckenrand je Seite (0 = links, 1 = rechts)
        public bool[][] kerb;            // Curb am Rand
        public bool[][] gravel;          // Kiesbett statt Wiese
        public float[][] wall;           // Abstand der Leitplanke von der Mitte (0 = keine)

        // Ideallinie
        public float[] lineOffset;       // seitlicher Versatz (+ = rechts)
        public float[] lineSpeed;        // Zieltempo m/s
        public float[] lineK;            // Kruemmung der Linie
        public float idealLap;           // Rundenzeit nach Tempoprofil
        public Renderer[] startLights;   // Startampel (5 Lampen)

        public Vector3 Forward(int i)
        {
            Vector3 f = center[(i + 1) % N] - center[(i - 1 + N) % N];
            return f.normalized;
        }

        public Vector3 LinePoint(int i, float extra = 0) => Punkt(i, lineOffset[Wrap(i)] + extra);

        public int Wrap(int i) { i %= N; return i < 0 ? i + N : i; }

        /// <summary>Signierter Indexabstand a -> b (kuerzester Weg auf der Runde).</summary>
        public int Delta(int a, int b)
        {
            int d = Wrap(b - a);
            return d > N / 2 ? d - N : d;
        }

        public int Nearest(Vector3 p, int hint, int window = 30)
        {
            int best = 0; float bd = float.MaxValue;
            if (hint < 0)
            {
                for (int i = 0; i < N; i += 2)
                {
                    float d = (center[i] - p).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
                hint = best; window = 4;
            }
            for (int k = -window; k <= window; k++)
            {
                int i = Wrap(hint + k);
                float d = (center[i] - p).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Seitlicher Abstand von der Mitte (+ = rechts).</summary>
        public float Lateral(Vector3 p, int i) => Vector3.Dot(p - center[i], right[i]);

        // ---------------- Aufbau ----------------
        public static Track Sample(TrackDef def)
        {
            var t = new Track { def = def, halfWidth = def.width * 0.5f };
            // Catmull-Rom (zentripetal), geschlossen, dicht abtasten
            var dense = new List<Vector3>();
            int n = def.pts.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = def.pts[(i - 1 + n) % n], p1 = def.pts[i], p2 = def.pts[(i + 1) % n], p3 = def.pts[(i + 2) % n];
                int steps = Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.5f);
                for (int s = 0; s < steps; s++) dense.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
            }
            // gleichmaessig alle 2 m
            float acc = 0;
            t.center.Add(dense[0]);
            for (int i = 1; i <= dense.Count; i++)
            {
                Vector3 a = dense[i - 1], b = dense[i % dense.Count];
                float seg = Vector3.Distance(a, b);
                while (acc + seg >= t.spacing)
                {
                    float u = (t.spacing - acc) / seg;
                    a = Vector3.Lerp(a, b, u);
                    seg = Vector3.Distance(a, b);
                    acc = 0;
                    t.center.Add(a);
                }
                acc += seg;
            }
            if (Vector3.Distance(t.center[t.N - 1], t.center[0]) < t.spacing * 0.6f) t.center.RemoveAt(t.N - 1);
            t.length = t.N * t.spacing;

            // Richtung, Kruemmung (geglaettet)
            t.curvature = new float[t.N];
            for (int i = 0; i < t.N; i++)
            {
                Vector3 f = t.Forward(i); f.y = 0; f.Normalize();
                t.right.Add(Vector3.Cross(Vector3.up, f));
            }
            var raw = new float[t.N];
            for (int i = 0; i < t.N; i++)
            {
                Vector3 a = t.Forward(t.Wrap(i - 2)), b = t.Forward(t.Wrap(i + 2));
                a.y = 0; b.y = 0;
                float ang = Vector3.SignedAngle(a, b, Vector3.up) * Mathf.Deg2Rad;
                raw[i] = ang / (4f * t.spacing);
            }
            for (int i = 0; i < t.N; i++)
            {
                float s = 0; for (int k = -3; k <= 3; k++) s += raw[t.Wrap(i + k)];
                t.curvature[i] = s / 7f;
            }
            t.tan = new float[t.N]; t.kuppe = new float[t.N]; t.steig = new float[t.N];
            if (def.bank > 0)
            {
                for (int i = 0; i < t.N; i++)
                {
                    bool hier = def.bankVonBis == null; if (!hier) foreach (var b in def.bankVonBis) hier |= i * t.spacing >= b.x && i * t.spacing <= b.y;
                    if (hier) t.tan[i] = Mathf.Clamp(t.curvature[i] * def.bankRadius, -1, 1) * def.bank;
                }
                for (int l = 0; l < 2; l++) { var g = new float[t.N]; for (int i = 0; i < t.N; i++) { float s = 0; for (int k = -8; k <= 8; k++) s += t.tan[t.Wrap(i + k)]; g[i] = s / 17f; } t.tan = g; }
            }
            if (def.berge)
            {
                var roh = new float[t.N];
                for (int i = 0; i < t.N; i++)
                {
                    float a = t.center[t.Wrap(i - 6)].y, b = t.center[i].y, c = t.center[t.Wrap(i + 6)].y, d = 6 * t.spacing;
                    roh[i] = (a + c - 2 * b) / (d * d); t.steig[i] = (c - a) / (2 * d);
                }
                // vorsichtig: Kuppen (weniger Anpressdruck) zaehlen voll und schon 16 m vorher und nachher, Senken nur halb
                for (int i = 0; i < t.N; i++) { float m = 9; for (int k = -8; k <= 8; k++) m = Mathf.Min(m, roh[t.Wrap(i + k)]); t.kuppe[i] = m < 0 ? m * 1.1f : m * 0.5f; }
            }
            return t;
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            // zentripetal (alpha 0,5): keine Schleifen/Spitzen
            float t0 = 0, t1 = t0 + Mathf.Pow(Vector3.Distance(p0, p1), 0.5f), t2 = t1 + Mathf.Pow(Vector3.Distance(p1, p2), 0.5f), t3 = t2 + Mathf.Pow(Vector3.Distance(p2, p3), 0.5f);
            float u = Mathf.Lerp(t1, t2, t);
            Vector3 a1 = (t1 - u) / (t1 - t0) * p0 + (u - t0) / (t1 - t0) * p1;
            Vector3 a2 = (t2 - u) / (t2 - t1) * p1 + (u - t1) / (t2 - t1) * p2;
            Vector3 a3 = (t3 - u) / (t3 - t2) * p2 + (u - t2) / (t3 - t2) * p3;
            Vector3 b1 = (t2 - u) / (t2 - t0) * a1 + (u - t0) / (t2 - t0) * a2;
            Vector3 b2 = (t3 - u) / (t3 - t1) * a2 + (u - t1) / (t3 - t1) * a3;
            return (t2 - u) / (t2 - t1) * b1 + (u - t1) / (t2 - t1) * b2;
        }

        // ---------------- Ideallinie ----------------
        /// <summary>
        /// Linie mit moeglichst geringer Kruemmung innerhalb der Fahrbahn (iterative Glaettung, grob -> fein),
        /// dann Tempoprofil: Kurvengrenze aus Haftung + Abtrieb, rueckwaerts Bremsen, vorwaerts Beschleunigen.
        /// </summary>
        public void ComputeRacingLine()
        {
            float lim = halfWidth - (def.oval != 0 ? 3.1f : 1.7f);   // Oval: in der Steilkurve zieht es die Autos nach innen auf den Rasen; sonst Platz fuer Fahrzeugbreite + Reserve (Track Limits)
            lineOffset = new float[N];
            using (var c = new NativeArray<float3>(N, Allocator.TempJob))
            using (var r = new NativeArray<float3>(N, Allocator.TempJob))
            using (var o = new NativeArray<float>(N, Allocator.TempJob))
            {
                var cc = c; var rr = r; for (int i = 0; i < N; i++) { cc[i] = center[i]; rr[i] = right[i]; }
                new LinieJob { mitte = c, rechts = r, off = o, lim = lim }.Schedule().Complete();
                o.CopyTo(lineOffset);
            }

            Auswerten();
        }

        /// <summary>Fahrspur fuer den Verkehr: dieselbe Strasse, rechts gefahren, auf Wunsch in Gegenrichtung.</summary>
        public Track Spur(bool gegen) => Spur(gegen, halfWidth * 0.5f);
        public float minLat = -99;       // Highway: links davon steht die Mittelwand
        public Track Spur(bool gegen, float versatz, float links = -99)
        {
            var t = (Track)MemberwiseClone();
            if (gegen)
            {
                float[] R(float[] a, float s) { var b = new float[N]; for (int i = 0; i < N; i++) b[i] = a[N - 1 - i] * s; return b; }
                t.center = new List<Vector3>(center); t.center.Reverse(); t.right = new List<Vector3>(); for (int i = N - 1; i >= 0; i--) t.right.Add(-right[i]);
                t.curvature = R(curvature, -1); t.tan = R(tan, -1); t.kuppe = R(kuppe, 1); t.steig = R(steig, -1); t.wall = new[] { R(wall[1], 1), R(wall[0], 1) };
            }
            t.lineOffset = new float[N]; for (int i = 0; i < N; i++) t.lineOffset[i] = versatz; t.minLat = links;
            t.Auswerten(); return t;
        }

        void Auswerten()
        {
            // Kruemmung der Linie
            lineK = new float[N];
            var raw = new float[N];
            for (int i = 0; i < N; i++)
            {
                Vector3 p0 = LinePoint(i - 3), p1 = LinePoint(i), p2 = LinePoint(i + 3);
                Vector3 d1 = p1 - p0, d2 = p2 - p1; d1.y = 0; d2.y = 0;
                float ang = Vector3.SignedAngle(d1, d2, Vector3.up) * Mathf.Deg2Rad;
                raw[i] = ang / Mathf.Max(0.1f, (d1.magnitude + d2.magnitude) * 0.5f);
            }
            for (int i = 0; i < N; i++)
            {
                float s = 0; for (int k = -2; k <= 2; k++) s += raw[Wrap(i + k)];
                lineK[i] = s / 5f;
            }

            lineSpeed = SpeedProfile(1.38f);
            idealLap = LapTime(lineSpeed);
        }

        /// <summary>Mehrgitter: grob (40 m) -> fein (2 m). Je Stufe: Glaettung der 2. Ableitung (bi-harmonisch, minimale Kruemmung).</summary>
        [BurstCompile]
        struct LinieJob : IJob
        {
            [ReadOnly] public NativeArray<float3> mitte, rechts; public NativeArray<float> off; public float lim;
            public void Execute()
            {
                int n = mitte.Length;
                for (int lv = 0; lv < 5; lv++)
                {
                    int s = lv == 0 ? 20 : lv == 1 ? 10 : lv == 2 ? 5 : lv == 3 ? 2 : 1, iters = lv == 0 ? 2500 : lv == 1 ? 1500 : lv == 2 ? 1000 : lv == 3 ? 600 : 300, M = n / s;
                    if (M < 8) continue;
                    var idx = new NativeArray<int>(M, Allocator.Temp); var co = new NativeArray<float>(M, Allocator.Temp); var p = new NativeArray<float3>(M, Allocator.Temp);
                    for (int j = 0; j < M; j++) { int i = (int)math.round(j * (float)n / M) % n; idx[j] = i; co[j] = off[i]; p[j] = mitte[i] + rechts[i] * co[j]; }
                    for (int it = 0; it < iters; it++)
                        for (int j = 0; j < M; j++)
                        {
                            float3 a = p[j >= 2 ? j - 2 : j - 2 + M], b = p[j >= 1 ? j - 1 : M - 1], c = p[j + 1 < M ? j + 1 : 0], d = p[j + 2 < M ? j + 2 : j + 2 - M];
                            int i = idx[j]; float ziel = math.dot((-a + 4f * b + 4f * c - d) / 6f - mitte[i], rechts[i]);
                            co[j] = math.lerp(co[j], math.clamp(ziel, -lim, lim), 0.45f); p[j] = mitte[i] + rechts[i] * co[j];
                        }
                    for (int j = 0; j < M; j++)
                    {
                        int i0 = idx[j], span = (idx[(j + 1) % M] - i0 + n) % n; if (span == 0) span = n;
                        for (int k = 0; k < span; k++) off[(i0 + k) % n] = math.lerp(co[j], co[(j + 1) % M], k / (float)span);
                    }
                    idx.Dispose(); co.Dispose(); p.Dispose();
                }
            }
        }

        /// <summary>Tempoprofil des Spielerautos uebernehmen (Bremshilfe, Farben der Ideallinie, Soll-Rundenzeit).</summary>
        public void UseProfile(float[] v)
        {
            lineSpeed = v;
            idealLap = LapTime(v);
        }

        public float LapTime(float[] v)
        {
            float t = 0;
            for (int i = 0; i < N; i++) t += Vector3.Distance(LinePoint(i), LinePoint(i + 1)) / Mathf.Max(1f, v[i]);
            return t;
        }

        /// <summary>Tempoprofil fuer einen Reibwert mu (mit Abtrieb), Masse 1300 kg, ~400 kW.</summary>
        public float[] SpeedProfile(float mu, float m = 1300f, float D = 1.8f, float drag = 0.54f, float P = 390000f, float vMax = 84f, float traction = 0.58f, float bremse = 0.72f)
        {
            const float g = 9.81f;
            var v = new float[N];
            // Ueberhoehung: co/si der Querneigung (si > 0 hilft der Kurve), zn = zusaetzlicher Anpressdruck je v² aus Steilkurve und Senke (Kuppe: negativ)
            var co = new float[N]; var si = new float[N]; var zn = new float[N];
            for (int i = 0; i < N; i++)
            {
                float k = Mathf.Abs(lineK[i]), q = tan[i] * Mathf.Sign(lineK[i]); co[i] = 1 / Mathf.Sqrt(1 + q * q); si[i] = q * co[i]; zn[i] = k * si[i] + kuppe[i];
                float den = k * co[i] - mu * (D / m + zn[i]);
                v[i] = den <= 0 ? vMax : Mathf.Min(vMax, Mathf.Sqrt(g * (mu * co[i] + si[i]) / den));
            }
            // zweimal herum, damit der Uebergang Ziel/Start stimmt
            for (int pass = 0; pass < 2; pass++)
            {
                // rueckwaerts: Bremsen
                for (int c = 2 * N; c > 0; c--)
                {
                    int i = Wrap(c), nx = Wrap(c + 1);
                    float vn = v[nx];
                    float grip = mu * Mathf.Max(1f, g * co[i] + (D / m + zn[i]) * vn * vn);
                    float lat = Mathf.Max(0, vn * vn * Mathf.Abs(lineK[i]) * co[i] - g * si[i]);
                    float a = Mathf.Max(0.5f, Mathf.Sqrt(Mathf.Max(0, grip * grip - lat * lat)) * bremse + drag * vn * vn / m + g * steig[i]);
                    v[i] = Mathf.Min(v[i], Mathf.Sqrt(vn * vn + 2f * a * spacing));
                }
                // vorwaerts: Beschleunigen (Leistung, Traktion hinten, Luftwiderstand)
                for (int c = 0; c < 2 * N; c++)
                {
                    int i = Wrap(c), nx = Wrap(c + 1);
                    float vi = Mathf.Max(3f, v[i]);
                    float grip = mu * Mathf.Max(1f, g * co[i] + (D / m + zn[i]) * vi * vi) * traction;
                    float lat = Mathf.Max(0, vi * vi * Mathf.Abs(lineK[i]) * co[i] - g * si[i]);
                    float trac = Mathf.Sqrt(Mathf.Max(0, grip * grip - lat * lat * 0.34f));
                    float a = Mathf.Min(P / (m * vi), trac) - drag * vi * vi / m - g * steig[i];
                    v[nx] = Mathf.Min(v[nx], Mathf.Sqrt(Mathf.Max(0, vi * vi + 2f * a * spacing)));
                }
            }
            return v;
        }
    }
}
