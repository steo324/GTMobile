using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    public partial class RaceGame
    {
        // ======================= Startfeld =======================
        public const int MaxRund = 25, MaxViele = 60;                 // KI-Autos auf Rundkursen bzw. auf Ovalen und in Mehrklassenrennen
        bool multi; readonly HashSet<string> multiKlassen = new HashSet<string>();
        int MaxGegner => multi || Tracks.All[trackIdx].oval != 0 ? MaxViele : MaxRund;

        void LadeFeld()
        {
            multi = PlayerPrefs.GetInt("gt.multi", 0) == 1; multiKlassen.Clear();
            foreach (var k in PlayerPrefs.GetString("gt.mkl", "hyper,proto,gt3,gt4").Split(',')) if (System.Array.Exists(CarSpecs.Classes, c => c.id == k)) multiKlassen.Add(k);
        }
        void SichereFeld() { PlayerPrefs.SetInt("gt.multi", multi ? 1 : 0); PlayerPrefs.SetString("gt.mkl", string.Join(",", multiKlassen)); }

        /// <summary>KI-Staerke: Reifen, Bremspunkte und Mut. 100 % = Reifen wie der Spieler im Simcade-Modell, dazu ein nahezu fehlerfreier Fahrer.</summary>
        public struct Staerke { public float grip, mu, bremse, pace, kraft, streuung; }
        Staerke KiStaerke(float s, bool sim)
        {
            float t = Mathf.InverseLerp(0.7f, 1f, s), u = Mathf.Max(0, s - 1f);
            var k = new Staerke { grip = Mathf.Lerp(0.98f, 1.12f, t) + u * 0.8f, bremse = Mathf.Lerp(0.70f, 0.77f, t) + u * 0.3f, pace = Mathf.Lerp(0.84f, 1f, t), kraft = 1 + 0.02f * t + u * 0.6f, streuung = Mathf.Lerp(0.03f, 0.012f, t) };
            k.mu = 1.385f * k.grip; if (!sim) { k.grip /= 1.10f; k.mu /= 1.10f; }      // gegen das Fahrmodell "Simulation" ohne den Reifenbonus
            return k;
        }

        class Platz { public string auto; public bool ich; public string klasse; public int nr; }

        /// <summary>Startaufstellung: Mehrklassenrennen nach Tempo der Klassen, der Spieler steht innerhalb seiner Klasse am gewaehlten Platz.</summary>
        List<Platz> Aufstellung(int total, System.Func<string, float[]> profil)
        {
            var spec = CarSpecs.Get(carId); var liste = new List<Platz>(); int Mein(int n) => gridChoice switch { 0 => n - 1, 1 => n / 2, 2 => 0, _ => Random.Range(0, n) };
            var klassen = new List<string> { spec.cls };
            if (multi) foreach (var c in CarSpecs.Classes) if (multiKlassen.Contains(c.id) && c.id != spec.cls) klassen.Add(c.id);
            if (klassen.Count > total) klassen.RemoveRange(total, klassen.Count - total);
            var schnell = new Dictionary<string, float>();
            foreach (var k in klassen) { float b = 1e9f; if (klassen.Count > 1) foreach (var s in CarSpecs.InClass(k)) b = Mathf.Min(b, track.LapTime(profil(s.id))); schnell[k] = b; }
            klassen.Sort((a, b) => schnell[a].CompareTo(schnell[b]));
            int ai = 0;
            for (int i = 0; i < klassen.Count; i++)
            {
                int n = total / klassen.Count + (i < total % klassen.Count ? 1 : 0); bool meine = klassen[i] == spec.cls; int ich = meine ? Mein(n) : -1; var autos = CarSpecs.InClass(klassen[i]); int k = 0;
                for (int j = 0; j < n; j++)
                {
                    if (j == ich) { liste.Add(new Platz { auto = carId, ich = true, klasse = klassen[i], nr = -1 }); continue; }
                    liste.Add(new Platz { auto = autos[(k + 1) % autos.Count].id, klasse = klassen[i], nr = ai++ }); k++;
                }
            }
            return liste;
        }

        static readonly string[] AiNames = { "A. Berger", "L. Moretti", "J. Lindqvist", "T. Novak", "K. Sato", "R. Dubois", "M. Kowalski", "E. Fischer", "P. Almeida", "D. Kerr", "S. Vogel", "H. Jansen",
            "F. Castell", "N. Okafor", "B. Hollmann", "I. Petrov", "C. Navarro", "O. Bergdal", "G. Tomasi", "Y. Tanabe", "W. Achter", "Z. Horvat", "U. Lenz", "Q. Marsh", "V. Santoro", "A. Lehto", "L. Brandt", "J. Murphy",
            "T. Reuter", "K. Nyman", "R. Costa", "M. Haller", "E. Vidal", "P. Zeman", "D. Osei", "S. Falk", "H. Ito", "F. Renard", "N. Krüger", "B. Aalto", "I. Molnar", "C. Doyle", "O. Winter", "G. Pires", "Y. Demir",
            "W. Sander", "Z. Kovac", "U. Rossig", "V. Eklund", "A. Moreau", "L. Hidalgo", "J. Pohl", "T. Greco", "K. Baumann", "R. Silva", "M. Arndt", "E. Kask", "P. Weiler", "D. Ricci", "S. Noack", "H. Lund" };

        /// <summary>Menue: Gegnerfeld, Klassen und Anzahl.</summary>
        void FeldWahl()
        {
            GUILayout.Label("Gegnerfeld", label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(!multi, "Gleiche Klasse", btn)) multi = false;
            if (GUILayout.Toggle(multi, "Mehrere Klassen (Multiclass)", btn)) multi = true;
            GUILayout.EndHorizontal();
            if (multi)
            {
                string meine = CarSpecs.Get(carId).cls;
                for (int a = 0; a < CarSpecs.Classes.Length; a += 5)
                {
                    GUILayout.BeginHorizontal();
                    for (int i = a; i < Mathf.Min(a + 5, CarSpecs.Classes.Length); i++)
                    {
                        var c = CarSpecs.Classes[i]; bool an = c.id == meine || multiKlassen.Contains(c.id), neu = GUILayout.Toggle(an, c.name, btn);
                        if (c.id != meine && neu != an) { if (neu) multiKlassen.Add(c.id); else multiKlassen.Remove(c.id); }
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.Label("Jede Klasse hat ihre eigene Wertung. Deine Klasse ist immer dabei, die schnellste startet vorn.", small);
            }
            opponents = Mathf.Min(opponents, MaxGegner);
            opponents = Stepper($"Gegner (bis {MaxGegner})", opponents, 1, MaxGegner, false, 5);
        }

        // ======================= Tests =======================
        /// <summary>"-part ki": ein Auto allein, Rundenzeit der KI bei verschiedenen Staerken (-werte 0.8,1,1.1).</summary>
        IEnumerator KiTest(string[] args, System.Action<bool> done)
        {
            float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
            trackIdx = int.TryParse(Arg(args, "-track"), out int nt) ? nt : 0; mode = 1; mapMin = mapMax = Vector2.zero; simcade = true; bool ok = true; float vorher = 0;
            foreach (var w in (Arg(args, "-werte") ?? "0.8,1,1.1").Split(','))
            {
                var k = KiStaerke(F(w), true); BuildSession(); simcade = false; var sp = CarSpecs.Get(carId); float ideal = track.idealLap; track.UseProfile(sp.Profile(track, k.mu, k.bremse)); me.ai.profile = track.lineSpeed;
                AiTakesPlayerCar(); me.car.kiGrip = k.grip; me.ai.kraft = k.kraft; me.ai.haerte = 1; me.ai.basePace = me.ai.pace = k.pace; me.ai.active = true;
                me.ai.verlust = new float[6]; int ung = 0; bool spur = System.Array.IndexOf(args, "-spur") >= 0; int alt = -1, runden = Tracks.All[trackIdx].testRunden > 1 ? 3 : 2;
                float t0 = Time.time; while (me.lap < runden && Time.time - t0 < track.idealLap * (runden + 0.5f) + 40)
                {
                    if (me.lapInvalid && me.lap >= 1) ung++;
                    if (spur && me.lap == runden - 1 && me.idx / 12 != alt)
                    {
                        alt = me.idx / 12; var c = me.car; int i = me.idx; float v = c.rb.linearVelocity.magnitude;
                        L($"      {i * 2,5} m {c.speedKmh:0} soll {me.ai.profile[i] * 3.6f:0} vt {me.ai.dbgVt * 3.6f:0} quer {track.Lateral(c.transform.position, i) - track.lineOffset[i]:0.0} ay {v * v * Mathf.Abs(track.lineK[i]) / 9.81f:0.00}g gas {c.throttleIn:0.00} br {c.brakeIn:0.00} lenk {c.steerIn:0.00} schl {c.wheels[0].sNorm:0.0} {c.wheels[1].sNorm:0.0} {c.wheels[2].sNorm:0.0} {c.wheels[3].sNorm:0.0} G{c.gear} t {Time.time - me.lapStart:0.00}");
                    }
                    yield return null;
                }
                float zeit = me.bestLap > 0 ? me.bestLap : me.lastLap;
                bool gut = zeit > 0 && me.ai.resets == 0 && (vorher == 0 || zeit < vorher); ok &= gut; vorher = zeit;
                L($"KI {carId,-11} {Tracks.All[trackIdx].id,-13} {w,-5} Runde {Fmt(zeit)} = {zeit / ideal:0.000} x Ideal {Fmt(ideal)}, Reset {me.ai.resets}, ungueltig {ung} {(gut ? "OK" : "FEHLER")}");
                L($"   Verlust: Bremsen {me.ai.verlust[0]:0.0} Traktion {me.ai.verlust[1]:0.0} Motor {me.ai.verlust[2]:0.0} Vorsicht {me.ai.verlust[3]:0.0} Teilgas {me.ai.verlust[4]:0.0} Rollen {me.ai.verlust[5]:0.0}");
            }
            simcade = true; done(ok);
        }
    }
}
