using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Charakter und Renntaktik der KI: Angriffe (innen, aussen, Konter, Finte), Verteidigung, Tagesform und Fahrfehler unter Druck.
    /// Welche Angriffe an welcher Stelle klappen, merkt sich Lernen; mit etwas Zufall werden auch andere ausprobiert.
    /// wild = 0 schaltet alles ab (Autopilot des Spielers, Verkehr, Messungen).
    /// </summary>
    public partial class AiDriver
    {
        public static int Angriffe, Gelungen, Fehler, Abwehr;       // Zaehler fuer die Messung
        public float wild, mut, ruhe = 1, lernGewicht;               // Haerte des Feldes, Angriffslust, Nervenstaerke, wie stark der Fahrer den Spieler nachahmt
        float form = 1, formZeit, frust, reaktion;
        int art = -1, seite, stelle; float artZeit, kontakt; RaceCar ziel;      // laufender Angriff
        int fehler = -1; float fehlerZeit, bisFehler = 60, fehlerSeite;
        int abwehrKurve = -1; bool abwehrt; float kGrenze;
        /// <summary>Im Angriff holt der Fahrer alles heraus: etwas mehr Schub, und neben der Ideallinie wird weniger geluppt.</summary>
        public float Druck => art < 0 || !freieBahn ? 0 : 0.5f + 0.5f * mut;
        RaceCar vorn, hinten; float vornAb, vornQuer, hintenAb, hintenNaeher;

        public void Charakter(System.Random z, float haerteDesFeldes, float lernen)
        {
            float R() => (float)z.NextDouble();
            wild = haerteDesFeldes; mut = Mathf.Clamp01(0.15f + 0.45f * wild + 0.6f * (R() - 0.35f)); ruhe = Mathf.Clamp01(0.35f + 0.65f * R());
            lernGewicht = lernen > 0 ? lernen * (0.15f + 0.85f * R()) : 0; bisFehler = Pause() * R();
        }
        float Pause() => Mathf.Lerp(38, 130, ruhe) / Mathf.Max(0.3f, wild) * Random.Range(0.6f, 1.5f);
        void TaktikNeu() { startSpur = seitStart = 0; art = fehler = abwehrKurve = -1; frust = 0; form = 1; ziel = null; abwehrt = false; reaktion = wild > 0 ? Random.Range(0.02f, 0.12f + 0.3f * (1 - ruhe)) : 0; }

        /// <summary>Solltempo an Punkt j mit Tagesform, Mut im Angriff und dem, was der Spieler dort schneller kann.</summary>
        float Soll(int j)
        {
            float f = pace; if (wild > 0)
            {
                // bei Tempo 200+ auf dem Oval traegt der Reifen nichts extra: dort zaehlen nur Windschatten und Linie
                f *= sanft ? Mathf.Min(form, 1) : form; if (sanft || !freieBahn) { } else if (art == 0) f *= 1 + 0.006f + 0.012f * mut * wild; else if (art == 1 || art == 3) f *= 1 + 0.008f * mut;
                // schnelle Kurve neben der Ideallinie oder im Pulk: rechtzeitig (auch beim Vorausschauen) langsamer, sonst geht es aufs Gras und in die Mauer
                if (V[j] > 40f && Mathf.Abs(track.lineK[j]) > 0.004f && track.def.oval == 0) f *= 1 - Mathf.Clamp01((Mathf.Abs(lane) - 0.4f) / 4f) * 0.1f - (dicht > 1 ? 0.02f : 0);
                f *= 1 - Lernen.Vorsicht(track, j);
                if (fehler == 0) f *= 1.05f; else if (fehler == 1) f *= 0.86f;
            }
            if (lernGewicht > 0) f *= 1 + lernGewicht * Lernen.Tempo(track, j);
            return V[j] * f;
        }

        public string TaktikKurz => $"a{art}f{fehler}d{dicht}g{gefahr:0}";
        public string TaktikText => $"Angriff {letzteArt} vor {Time.time - angriffSeit:0.0} s{(art >= 0 ? " laeuft" : "")}, Fehler {letzterFehler} vor {Time.time - fehlerSeit:0.0} s, lern {lernGewicht:0.0}, Schaden {(car.damage ? car.damage.total : 0):0.00}, dicht {dicht}, Spur {lane:0.0}, Gier {car.rb.angularVelocity.y:0.0}";
        /// <summary>Start: das Feld faechert auf und nutzt die ganze Breite, statt in zwei Schlangen hintereinander zu warten.</summary>
        float StartSpur(float normal, float hw)
        {
            if (wild <= 0 || seitStart < 0.3f || seitStart > 14f || AllCars.Count < 5 || hw < 4f) return normal;
            if (startSpur == 0) { int g = Mathf.Max(0, AllCars.IndexOf(car)); startSpur = (g / 2 % 2 == 0 ? 0.35f : 0.92f) * (quer >= 0 ? 1 : -1); }
            if (track.def.oval == 0 && Kurve(Mathf.Max(50, tempo * 2.2f), out _, out _) != 0) return normal;
            return startSpur * hw - track.lineOffset[idx];
        }
        float seitStart, startSpur; int letzteArt = -1, letzterFehler = -1; float angriffSeit = -99, fehlerSeit = -99;
        /// <summary>Aus eigenen Abfluegen lernen: wo es daneben ging, faehrt das ganze Feld kuenftig etwas langsamer hinein.</summary>
        void Lehre(float speed)
        {
            float d = Mathf.Abs(quer) - track.halfWidth; int s = Lernen.Stelle(track, idx);
            if (d > 2.5f) { if (daneben == 0 && speed > 15f) { Lernen.Abflug(track, idx, speed, 0.3f); daneben = 1; } else if (daneben == 1 && d > 5f && speed > 15f) { Lernen.Abflug(track, idx, speed, 0.7f); daneben = 2; } }
            else if (d < 0) { if (s != letzteStelle && daneben == 0) Lernen.Sauber(track, s); daneben = 0; }
            letzteStelle = s;
        }
        int daneben, letzteStelle = -1;
        bool freieBahn = true;      // niemand direkt vor der eigenen Nase
        bool sanft => track.def.oval != 0 && tempo > 50f;
        float gefahr = 999f; int dicht;      // Autos im Umkreis von 25 m
        void Merke(RaceCar o, float ahead, float oLat, float naeher)
        {
            if (ahead > -25f && ahead < 25f) dicht++;
            if (ahead > 8f && ahead < gefahr && !(o.throttleIn > 0.5f && o.gear > 0 && seitStart < 40f) &&      // beim Start beschleunigen alle: das ist kein Unfall
                    Mathf.Abs(oLat) < track.halfWidth + 4 && o.rb.linearVelocity.magnitude < V[track.Wrap(idx + Mathf.RoundToInt(ahead / track.spacing))] * 0.45f) gefahr = ahead;      // langsam fuer die Stelle, an der es ist
            if (ahead > 1.5f && ahead < vornAb) { vorn = o; vornAb = ahead; vornQuer = oLat; }
            else if (ahead < -3f && -ahead < hintenAb) { hinten = o; hintenAb = -ahead; hintenNaeher = -naeher; }
        }

        /// <summary>Naechste Kurve voraus: Abstand in Metern und Innenseite (+1 rechts); 0 = keine in Reichweite.</summary>
        int Kurve(float weit, out float abstand, out int index)
        {
            if (kGrenze <= 0) { float m = 0; foreach (float k in track.lineK) m = Mathf.Max(m, Mathf.Abs(k)); kGrenze = Mathf.Min(0.0055f, m * 0.6f); }      // Ovale haben nur sehr weite Kurven
            int n = Mathf.RoundToInt(weit / track.spacing);
            for (int s = 0; s < n; s += 4) { int j = track.Wrap(idx + s); float k = track.lineK[j]; if (Mathf.Abs(k) > kGrenze) { abstand = s * track.spacing; index = j; return k > 0 ? 1 : -1; } }
            abstand = weit; index = -1; return 0;
        }

        void Taktik(float dt, float speed, float hw, ref float wantLane, ref float speedCap)
        {
            float linie = track.lineOffset[idx];
            if (lernGewicht > 0) wantLane += lernGewicht * Lernen.Quer(track, track.Wrap(idx + Mathf.RoundToInt(speed * 0.7f / track.spacing)));
            if (wild <= 0) return;

            // Tagesform: schwankt alle paar Kurven ein wenig
            if ((formZeit -= dt) < 0) { formZeit = Random.Range(6f, 16f); form = 1 + (Random.value + Random.value - 1.1f) * 0.016f * wild * (1.3f - ruhe); }
            freieBahn = !vorn || vornAb > 9f + speed * 0.35f || Mathf.Abs(vornQuer - quer) > 2.3f; bool ki = !ziel || ziel.fahrer && ziel.fahrer.active;
            int innen = Kurve(Mathf.Max(60, speed * 4.5f), out float kAb, out int kIdx);

            // ---- Angriff ----
            // im Pulk Geduld: nicht zu viert nebeneinander, und nicht vor jemanden ziehen, der von hinten angeflogen kommt
            bool oval = track.def.oval != 0; if (car.inputLocked) seitStart = 0; else seitStart += dt;
            bool unfall = vorn && vornAb < 25f + speed * 1.8f && vorn.rb.linearVelocity.magnitude < V[idx] * 0.55f && speed > 15f && !(vorn.throttleIn > 0.5f && seitStart < 40f);      // da steht oder schleicht einer
            bool pulk = dicht > (oval ? 6 : 4) || unfall || seitStart < (oval ? 18f : AllCars.Count > 12 ? 14f : 6f), vonHinten = hinten && hintenNaeher > 2f && hintenAb < 5f + hintenNaeher * 1.6f;
            bool dran = vorn && vornAb < 9f + speed * 0.32f && !vonHinten && !unfall && !(pulk && (wild < 1 || speed > 55f));
            frust = Mathf.Max(0, frust + (dran ? dt * (0.5f + mut) : -dt * 0.7f));
            if (art < 0 && dran && fehler < 0 && speed > 14f && frust > Mathf.Lerp(3.2f, 0.7f, mut) && (innen == 0 || kAb > speed * 0.9f))
            {
                stelle = Lernen.Stelle(track, kIdx >= 0 ? kIdx : idx); art = Lernen.Waehle(track, stelle, 0.15f + 0.25f * mut); if (sanft && art > 1) art = Random.Range(0, 2); ziel = vorn; artZeit = 0; kontakt = 0; Angriffe++;
                int i = innen != 0 ? innen : Random.value < 0.5f ? 1 : -1; seite = art == 1 ? -i : i;
            }
            // gelbe Flagge: steht oder schleicht weiter vorn jemand auf der Bahn, geht das ganze Feld vom Gas
            if (gefahr < 260f && speed > 30f) { unfall = true; speedCap = Mathf.Min(speedCap, Mathf.Max(28f, Mathf.Sqrt(28f * 28f + 2 * 7f * Mathf.Max(0, gefahr - 45f)))); }
            if (unfall && art >= 0) { art = -1; frust = 0; }
            if (art >= 0)
            {
                artZeit += dt; bool weg = !ziel || !ziel.isActiveAndEnabled; float ab = 0, oq = 0;
                if (!weg) { var of = ziel.fahrer; int oi = of && of.track == track && of.idx >= 0 ? of.idx : track.Nearest(ziel.rb.position, idx, 48); ab = track.Delta(idx, oi) * track.spacing; oq = track.Lateral(ziel.rb.position, oi); }
                if (!weg && ab < -4f) { Gelungen++; Lernen.Ergebnis(track, stelle, art, 1); art = -1; frust = 0; }
                else if (weg || artZeit > (ab < 7f ? 15f : 8f) || ab > 45f) { if (!weg) Lernen.Ergebnis(track, stelle, art, 0); art = -1; frust = 0; }
                else
                {
                    int s = seite;
                    // in der Kurve noch nicht daneben: zurueckstecken statt hineinhalten; hinter einem Menschen frueher
                    if (ab > (ki ? 3.2f : 1.5f) && Mathf.Abs(track.lineK[idx]) > kGrenze && Mathf.Abs(oq - quer) < 2.6f) speedCap = Mathf.Min(speedCap, ziel.rb.linearVelocity.magnitude + (ab - 7f) * 0.6f);
                    if (art == 3 && artZeit < 0.9f) s = -seite;                  // Finte: erst zur falschen Seite zucken
                    if (art == 2 && artZeit < 1.6f && ab > 0)                     // Konter: Luft lassen, spaeter Scheitel, dann mit mehr Schwung heraus
                    { wantLane = Mathf.Clamp(-seite * 1.6f, -hw - linie, hw - linie); speedCap = Mathf.Min(speedCap, ziel.rb.linearVelocity.magnitude + (ab - 9f) * 0.5f); }
                    else
                    {
                        float platz = s > 0 ? hw - (oq + 2.3f) : (oq - 2.3f) - Mathf.Max(-hw, track.minLat);
                        if (platz > 0.1f) { wantLane = oq + s * (ki ? 2.7f : 3f) - linie;
                        // schnelle Kurve: neben der Ideallinie fehlt der Griff; wer noch nicht daneben ist, bleibt nahe an ihr
                        if (speed > 42f && innen != 0 && kAb < speed * 1.3f && ab > 4f) wantLane = Mathf.Clamp(wantLane, -1.2f, 1.2f); }
                        else if ((kontakt += dt) > 0.8f) { seite = -seite; kontakt = -2f; }          // Tuer zu: andere Seite versuchen
                    }
                }
            }
            // ---- Verteidigen: einmal je Kurve nach innen, danach die Spur halten ----
            else if (!pulk && hinten && hintenAb < 7f + speed * 0.22f && innen != 0 && kAb > 25f && !(vorn && vornAb < 12f))
            {
                int ks = Lernen.Stelle(track, kIdx);
                if (ks != abwehrKurve) { abwehrKurve = ks; abwehrt = hintenNaeher > -1f && Random.value < 0.15f + 0.6f * mut * wild; if (abwehrt) Abwehr++; }
                if (abwehrt) wantLane = Mathf.Clamp(innen * hw * 0.45f - linie, -3f, 3f);
            }

            // ---- Fahrfehler: haeufiger unter Druck und bei schwachen Nerven ----
            bool druck = hinten && hintenAb < 14f || art >= 0;
            if (fehler < 0)
            {
                if (seitStart > 12f && !unfall) bisFehler -= dt * (druck ? 1.9f - 0.7f * ruhe : 0.8f);
                if (bisFehler < 0 && !(sanft && hinten && hintenAb < 45f) && speed > 16f      // bei 250 im Verkehr lupfen = Auffahrunfall
                     && innen != 0 && kAb > speed * 0.8f && kAb < speed * 2.6f)
                {
                    float w = Random.value; if (oval || pulk) w = w < 0.6f ? 0.5f : 0.85f;      // neben der Mauer oder im Pulk nur harmlose Fehler: gelupft, verschaltet
                    if (!(pulk || oval) && (vorn && vornAb < 40f || hinten && hintenAb < 6f)) w = w < 0.6f ? 0.5f : 0.85f;      // Verbremsen und Zucken nur, wenn niemand abgeraeumt wird
                    fehler = w < 0.36f ? 0 : w < 0.56f ? 1 : w < 0.78f ? 2 : w < 0.92f ? 3 : 4; Fehler++; bisFehler = Pause(); fehlerSeite = -innen;
                    fehlerZeit = fehler == 0 ? Random.Range(0.7f, 1.3f) + kAb / speed * 0.6f : fehler == 1 ? 1.1f : fehler == 2 ? 2.6f : fehler == 3 ? 0.55f : 0.22f;
                }
            }
            else if ((fehlerZeit -= dt) < 0) fehler = -1;
            if (art >= 0) { letzteArt = art; angriffSeit = Time.time; } if (fehler >= 0) { letzterFehler = fehler; fehlerSeit = Time.time; }
            if (fehler == 2) wantLane += fehlerSeite * 2.2f;         // Scheitel verpasst
        }

        /// <summary>Eingriffe in Gas und Lenkung nach der normalen Regelung: verschaltet, Auto zuckt, Reaktion am Start.</summary>
        void TaktikPedale(float dt, float speed)
        {
            if (reaktion > 0 && !car.inputLocked) { reaktion -= dt; car.throttleIn = 0; }
            if (fehler == 3) car.throttleIn = 0;
            else if (fehler == 4 && speed < 60f) car.steerIn = Mathf.Clamp(car.steerIn + fehlerSeite * 0.16f, -1, 1);
        }
    }
}
