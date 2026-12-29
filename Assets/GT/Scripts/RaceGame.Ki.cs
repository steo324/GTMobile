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
            // Anzeige 90 % = fruehere 100 % (Rundenzeiten eines guten Spielers), 100 % faehrt an der Ideallinienzeit, 120 % darueber (mehr fuehrt zu Abfluegen) (User 2026-12: "noch zu schlecht")
            s = s < 0.9f ? Mathf.LerpUnclamped(0.82f, 1f, (s - 0.7f) / 0.2f) : s < 1.1f ? 1 + (s - 0.9f) * 0.9f : 1.18f + Mathf.Min(s - 1.1f, 0.1f) * 0.4f;
            float t = Mathf.InverseLerp(0.7f, 1f, s), u = Mathf.Max(0, s - 1f);
            var k = new Staerke { grip = Mathf.Lerp(0.98f, 1.12f, t) + u * 0.8f, bremse = Mathf.Lerp(0.70f, 0.77f, t) + u * 0.3f, pace = Mathf.Lerp(0.84f, 1f, t), kraft = 1 + 0.02f * t + u * 0.6f, streuung = Mathf.Lerp(0.03f, 0.012f, t) };
            k.mu = 1.385f * k.grip; if (!sim) { k.grip /= 1.10f; k.mu /= 1.10f; }      // gegen das Fahrmodell "Simulation" ohne den Reifenbonus
            return k;
        }

        // ======================= Fahrstil und Lernen =======================
        int wildStufe = 1; bool lernTest; static readonly string[] Stile = { "Fair", "Hart", "Wild" };
        float WildWert => selfTest && Arg(System.Environment.GetCommandLineArgs(), "-stil") == "-1" ? 0 : wildStufe == 0 ? 0.35f : wildStufe == 1 ? 0.8f : 1.35f;
        void FahrstilWahl()
        {
            Kopf("FAHRSTIL DER GEGNER");
            GUILayout.BeginHorizontal(); for (int i = 0; i < Stile.Length; i++) if (GUILayout.Toggle(wildStufe == i, Stile[i], btn)) wildStufe = i; GUILayout.EndHorizontal();
            GUILayout.Label(wildStufe == 0 ? "Wenige Angriffe, viel Abstand, selten Fehler." : wildStufe == 1 ? "Greifen an, machen die Tür zu und leisten sich unter Druck Fehler." : "Gehen in jede Lücke, probieren alles aus und verschätzen sich oft.", small);
            GUILayout.BeginHorizontal(); if (GUILayout.Button("Von mir lernen: " + (Lernen.An ? "An" : "Aus"), btn)) Lernen.An = !Lernen.An;
            string id = Tracks.All[trackIdx].id; int n = Lernen.Runden(id); if (n > 0 && GUILayout.Button("Gelerntes löschen", btn)) Lernen.Vergessen(id); GUILayout.EndHorizontal();
            GUILayout.Label(!Lernen.An ? "Die Gegner fahren nur nach eigenem Können." : n == 0 ? "Auf dieser Strecke gibt es noch keine Runde von dir. Fahr eine gültige Runde, dann übernehmen die Gegner Linie und Tempo. Aus ihren eigenen Abflügen lernen sie immer." : $"Aus {n} {(n == 1 ? "Runde" : "Runden")} von dir gelernt. Die Daten bleiben auf deinem Gerät.", small);
        }

        /// <summary>"-part selbst -track N -car X [-rennen 6]": dieselbe Strecke immer wieder; lernt die KI aus ihren Abfluegen?</summary>
        IEnumerator SelbstTest(string[] args, System.Action<bool> done)
        {
            trackIdx = int.TryParse(Arg(args, "-track"), out int nt) ? nt : 0; opponents = 12; laps = 1; mode = 0; multi = false; gridChoice = 1; aiPace = 1; wildStufe = 1; autopilot = true; mapMin = mapMax = Vector2.zero; Lernen.Vergessen(Tracks.All[trackIdx].id);
            int rennen = int.TryParse(Arg(args, "-rennen"), out int nr) ? nr : 6;
            for (int k = 0; k < rennen; k++)
            {
                Random.InitState(100 + k); BuildSession(); while (state == State.Countdown) yield return null; float t0 = Time.time; int raus = 0; var neben = new HashSet<Racer>();
                while (Time.time - t0 < track.idealLap * 1.7f + 60) { bool alle = true; foreach (var r in racers) { alle &= r.finished || r.Aus; bool d = Mathf.Abs(track.Lateral(r.car.transform.position, r.idx)) > track.halfWidth + 5; if (d && neben.Add(r)) raus++; else if (!d) neben.Remove(r); } if (alle) break; yield return null; }
                int ausf = 0; float beste = 1e9f; foreach (var r in racers) { if (r.Aus) ausf++; else if (r.finished) beste = Mathf.Min(beste, r.finishTime); }
                L($"SELBST {Tracks.All[trackIdx].id} Rennen {k + 1}: Abfluege {raus}, Ausfaelle {ausf}, Siegerzeit {Fmt(beste)}, vorsichtig bei:{Lernen.VorsichtText(track)}");
            }
            Lernen.Vergessen(Tracks.All[trackIdx].id); autopilot = false; done(true);
        }

        /// <summary>Ueberholt der Spieler ein KI-Auto, merkt sich die KI Stelle und Seite und versucht es dort selbst.</summary>
        readonly Dictionary<Racer, float> vorMir = new Dictionary<Racer, float>();
        void SpielerBeobachten()
        {
            if (!Lernen.An || autopilot || netRace || mode != 0) return;
            foreach (var r in racers)
            {
                if (r == me || r.Aus || r.verkehr) continue; float ab = track.Delta(me.idx, r.idx) * track.spacing;
                if (Mathf.Abs(ab) > 30) { vorMir.Remove(r); continue; }
                if (vorMir.TryGetValue(r, out float alt) && alt > 2 && ab < -2)
                {
                    int s = Lernen.Stelle(track, me.idx); float k = 0; for (int i = -20; i <= 20; i += 4) k += track.lineK[track.Wrap(me.idx + i)];
                    float q = track.Lateral(me.car.transform.position, me.idx) - track.Lateral(r.car.transform.position, r.idx); Lernen.Ergebnis(track, s, q * k >= 0 ? 0 : 1, 1, 2); vorMir[r] = ab;
                }
                else if (Mathf.Abs(ab) > 2) vorMir[r] = ab;
            }
        }

        // ======================= Messung =======================
        /// <summary>"-part wild -track N [-gegner 12] [-runden 2] [-stil 0,1,2]": wie lebendig ist das Rennen? Platzwechsel, Angriffe, Fehler, Ausfaelle, Streuung der Runden; danach lernt die KI eine absichtlich andere Linie.</summary>
        IEnumerator WildTest(string[] args, System.Action<bool> done)
        {
            bool ok = true; trackIdx = int.TryParse(Arg(args, "-track"), out int nt) ? nt : 0; opponents = int.TryParse(Arg(args, "-gegner"), out int ng) ? ng : 12; laps = int.TryParse(Arg(args, "-runden"), out int nr) ? nr : 2;
            mode = 0; gridChoice = 1; multi = false; mapMin = mapMax = Vector2.zero; Lernen.An = false; aiPace = 1; autopilot = true; int saat = int.TryParse(Arg(args, "-saat"), out int sa) ? sa : 7;
            foreach (var st in (Arg(args, "-stil") ?? "-1,0,1,2").Split(','))
            {
                int s = int.Parse(st); wildStufe = Mathf.Max(0, s); Random.InitState(saat); AiDriver.Angriffe = AiDriver.Gelungen = AiDriver.Fehler = AiDriver.Abwehr = 0; BuildSession();
                if (s < 0) foreach (var r in racers) { r.ai.wild = 0; r.ai.lernGewicht = 0; }
                while (state == State.Countdown) yield return null; float t0 = Time.time, naechst = 0; int wechsel = 0, raus = 0; var rang = new Dictionary<Racer, int>(); var neben = new HashSet<Racer>();
                bool feldSpur = System.Array.IndexOf(args, "-feldspur") >= 0; float spurT = 0, spurP = 0;
                while (Time.time - t0 < laps * track.idealLap * 1.7f + 75) 
                {
                    if (feldSpur && Time.time - t0 > 11 && Time.time - t0 < 19 && Time.time > spurP)
                    {
                        spurP = Time.time + 0.3f; foreach (int p in new[] { 1, 30 }) { var r = racers.Find(q => q.pos == p); if (r == null) continue; var c = r.car; int i = r.idx;
                        L($"      SPUR P{p} t {Time.time - t0:0.0} {i * track.spacing:0} m {c.speedKmh:0} vt {r.ai.dbgVt * 3.6f:0} soll {r.ai.profile[i] * 3.6f:0} quer {track.Lateral(c.transform.position, i):0.0} linie {track.lineOffset[i]:0.0} gas {c.throttleIn:0.00} br {c.brakeIn:0.00} lenk {c.steerIn:0.00} slip {c.frontSlip:0.0} G{c.gear} {c.rpm:0} {r.ai.TaktikText}"); }
                    }
                    if (feldSpur && Time.time > spurT && Time.time - t0 < track.idealLap * 1.3f)
                    {
                        spurT = Time.time + 4; string z = $"      FELD t {Time.time - t0:0}:"; foreach (int p in new[] { 1, 5, 10, 20, 30, 45, 60 }) { var r = racers.Find(q => q.pos == p); if (r == null) continue; z += $" P{p} {r.car.speedKmh:0}/vt{r.ai.dbgVt * 3.6f:0}/cap{(r.ai.dbgCap > 999 ? 0 : r.ai.dbgCap * 3.6f):0}/{r.ai.TaktikKurz}"; } L(z);
                    }
                    if (Time.time > naechst) { naechst = Time.time + 0.5f; foreach (var r in racers) { if (rang.TryGetValue(r, out int a) && r.pos < a && Time.time - t0 > 12) wechsel += a - r.pos; rang[r] = r.pos; bool d = Mathf.Abs(track.Lateral(r.car.transform.position, r.idx)) > track.halfWidth + 1; if (d && neben.Add(r)) { raus++; if (raus <= 8) L($"      raus {raus}: t {Time.time - t0:0.0} {r.name} P{r.pos} bei {r.idx * track.spacing:0} m, {r.car.speedKmh:0} km/h, {r.ai.TaktikText}"); } else if (!d) neben.Remove(r); } }
                    bool alle = true; foreach (var r in racers) alle &= r.finished || r.Aus; if (alle) break; yield return null;
                }
                int ausf = 0, fertig = 0; float summe = 0, best = 1e9f, schaden = 0, schlecht = 0; foreach (var r in racers) { if (r.Aus) ausf++; if (r.finished) fertig++; if (r.bestLap > 0) { best = Mathf.Min(best, r.bestLap); schlecht = Mathf.Max(schlecht, r.bestLap); } if (r.car.damage) schaden += r.car.damage.total; summe += r.ai.resets; }
                bool gut = fertig + ausf == racers.Count && ausf <= Mathf.Max(1, racers.Count / (s == 2 ? 3 : 5)) && (s < 1 || AiDriver.Angriffe > 5 && AiDriver.Fehler >= (racers.Count * laps * track.N * track.spacing < 50000 ? 1 : 3)); ok &= gut;
                L($"WILD {(s < 0 ? "alt " : Stile[s]),-5} {Tracks.All[trackIdx].id,-11} Platzwechsel {wechsel}, Angriffe {AiDriver.Angriffe} (gelungen {AiDriver.Gelungen}), Abwehr {AiDriver.Abwehr}, Fehler {AiDriver.Fehler}, neben der Bahn {raus}, im Ziel {fertig}, Ausfaelle {ausf}, Schaden {schaden / racers.Count:0.00}, Runden {Fmt(best)} bis {Fmt(schlecht)} {(gut ? "OK" : "FEHLER")}");
            }
            if (System.Array.IndexOf(args, "-ohnelernen") < 0) yield return LernTest(b => ok &= b);
            autopilot = false; done(ok);
        }
        IEnumerator LernTest(System.Action<bool> fertig)
        {
            // Lehrer: das Auto des Spielers faehrt mit festem Versatz und etwas schneller; danach muss eine KI ihm auf diese Linie folgen
            Lernen.An = true; Lernen.Vergessen(Strecke.id); mode = 1; autopilot = lernTest = true; BuildSession(); float Mittel(Racer r, ref int n, ref float su, float ziel) { if (r.lap >= 1) { n++; su += Mathf.Abs(track.Lateral(r.car.transform.position, r.idx) - track.lineOffset[r.idx] - ziel); } return n > 0 ? su / n : 0; }
            me.ai.active = true; me.ai.lineError = 0; me.ai.uebung = 0.9f; int n0 = 0, n1 = 0; float s0 = 0, s1 = 0, t0 = Time.time, q0 = 0, q1 = 0;
            while (Lernen.Runden(Strecke.id) == 0 && Time.time - t0 < track.idealLap * 7) { if (Time.time - t0 > track.idealLap * 2.5f && me.ai.uebung > 0) me.ai.uebung = -0.6f; yield return null; }      // rechts kein Platz: links versuchen
            int gelernt = Lernen.Runden(Strecke.id); lernTest = false; BuildSession(); me.ai.active = true; me.ai.uebung = 0; me.ai.lernGewicht = 1; t0 = Time.time;
            while (me.lap < 2 && Time.time - t0 < track.idealLap * 3) { float zq = Lernen.Quer(track, me.idx); q0 = Mittel(me, ref n0, ref s0, 0); q1 = Mittel(me, ref n1, ref s1, zq); yield return null; }
            bool gut = gelernt > 0 && q0 > 0.2f && q1 < q0 * 0.7f && me.lastLap > 0 && me.lastLap < track.idealLap * 1.2f + 6 && me.ai.resets == 0;
            L($"LERNEN {Strecke.id}: gelernt {gelernt} Runde, Schueler faehrt im Mittel {q0:0.00} m neben der Ideallinie und {q1:0.00} m neben der gelernten Linie, Runde {Fmt(me.lastLap)} {(gut ? "OK" : "FEHLER")}");
            string rund = Lernen.Rundreise(track); if (rund != null) { gut = false; L("  FEHLER Speichern: " + rund); } else L("      Speichern und Laden OK");
            Lernen.Vergessen(Strecke.id); mode = 0; fertig(gut);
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
            Kopf("GEGNERFELD");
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
