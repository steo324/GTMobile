using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Meisterschaft: mehrere Rennen einer Klasse, Punkte wie im Rundstreckensport, Stand bleibt auf dem Geraet gespeichert.
    /// Die Gegner behalten die ganze Saison Namen und Auto.
    /// </summary>
    public partial class RaceGame
    {
        class Termin { public string strecke; public int runden; public int licht; }     // licht: 0 Tag, 1 Nacht, 2 Abend
        class Serie { public string id, name, info, cls; public string[] dazu; public int gegner; public Termin[] rennen; }
        static Termin R(string s, int r, int licht = 0) => new Termin { strecke = s, runden = r, licht = licht };

        static readonly Serie[] Serien =
        {
            new Serie { id = "stock", name = "Stock-Car-Serie", cls = "stock", gegner = 29, info = "Pulkrennen auf den Ovalen, dazu ein Rundkurs", rennen = new[] { R("superoval", 5), R("kurzoval", 10, 1), R("waldring", 3), R("kurzoval", 12), R("superoval", 6, 2) } },
            new Serie { id = "indy", name = "Oval-Formel-Serie", cls = "indy", gegner = 21, info = "Über 340 km/h im Oval und zwei schnelle Rundkurse", rennen = new[] { R("superoval", 6), R("kuestenring", 4), R("kurzoval", 12, 2), R("spa", 2), R("superoval", 7) } },
            new Serie { id = "formel", name = "Formel-Weltserie", cls = "formel", gegner = 19, info = "Die schnellsten Rundstreckenautos der Welt", rennen = new[] { R("kuestenring", 5), R("bergring", 5), R("spa", 3), R("waldring", 5, 2), R("nordschleife", 1), R("spa", 3, 1) } },
            new Serie { id = "elektro", name = "Elektro-Serie", cls = "elektro", gegner = 17, info = "Kurze Läufe, volle Kraft aus dem Stand", rennen = new[] { R("bergring", 3), R("waldring", 3, 1), R("kuestenring", 3), R("bergring", 4, 2) } },
            new Serie { id = "langstrecke", name = "Langstrecken-Serie", cls = "hyper", dazu = new[] { "proto", "gt3" }, gegner = 32, info = "Hypercars zwischen LMP2 und GT3, auch in der Nacht", rennen = new[] { R("spa", 3), R("nordschleife", 1), R("kuestenring", 6, 2), R("spa", 4, 1) } },
            new Serie { id = "gt3", name = "GT3-Sprint", cls = "gt3", gegner = 23, info = "Enge Felder, viele Marken, kurze Rennen", rennen = new[] { R("waldring", 4), R("spa", 2), R("bergring", 4), R("kuestenring", 4, 1), R("nordschleife", 1) } },
            new Serie { id = "touren", name = "Tourenwagen-Cup", cls = "touren", gegner = 19, info = "Tür an Tür mit seriennahen Rennwagen", rennen = new[] { R("bergring", 3), R("waldring", 3), R("kurzoval", 8), R("kuestenring", 3, 2) } },
            new Serie { id = "klassik", name = "Klassik-Grand-Prix", cls = "klassik", gegner = 17, info = "Monoposti von gestern auf Strecken von gestern", rennen = new[] { R("nordschleife", 1), R("spa", 2), R("waldring", 4, 2), R("bergring", 4) } },
            new Serie { id = "rallye", name = "Rallye-Klassiker-Cup", cls = "rallye", gegner = 15, info = "Kleine Autos, große Kämpfe", rennen = new[] { R("bergring", 3), R("waldring", 3, 2), R("nordschleife", 1), R("bergring", 3, 1) } },
        };
        static readonly int[] Punkte = { 25, 20, 17, 15, 13, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2 };

        [System.Serializable] class Stand { public string serie, auto; public int lauf; public List<string> namen = new List<string>(); public List<int> punkte = new List<int>(), siege = new List<int>(); }
        Stand saison; bool serienSeite, serienRennen; int serieAn; string serienMeldung; (int t, int o, int l, bool m, bool n, bool a, HashSet<string> k)? vorSerie;
        Serie SerieVon(string id) { foreach (var s in Serien) if (s.id == id) return s; return null; }

        void SaisonLaden(string id)
        {
            saison = null; string j = PlayerPrefs.GetString("gt.saison." + id, ""); if (j != "") try { saison = JsonUtility.FromJson<Stand>(j); } catch { saison = null; }
            if (saison == null || saison.serie != id || saison.namen.Count != saison.punkte.Count || saison.namen.Count != saison.siege.Count) saison = new Stand { serie = id };
            var s = SerieVon(id); if (saison.auto == null || System.Array.Find(CarSpecs.All, c => c.id == saison.auto && c.cls == s.cls) == null) saison.auto = CarSpecs.Get(carId).cls == s.cls ? carId : CarSpecs.InClass(s.cls)[0].id;
        }
        void SaisonSichern() { PlayerPrefs.SetString("gt.saison." + saison.serie, JsonUtility.ToJson(saison)); PlayerPrefs.Save(); }

        /// <summary>Naechsten Lauf der Saison starten. Die Einstellungen fuer freie Rennen bleiben unberuehrt.</summary>
        void SerieStarten()
        {
            var s = SerieVon(saison.serie); if (saison.lauf >= s.rennen.Length) return; var l = s.rennen[saison.lauf];
            if (vorSerie == null) vorSerie = (trackIdx, opponents, laps, multi, nacht, abend, new HashSet<string>(multiKlassen));
            mode = 0; trackIdx = Mathf.Max(0, System.Array.FindIndex(Tracks.All, t => t.id == l.strecke)); laps = l.runden; nacht = l.licht == 1; abend = l.licht == 2;
            multi = s.dazu != null; if (multi) { multiKlassen.Clear(); multiKlassen.Add(s.cls); foreach (var k in s.dazu) multiKlassen.Add(k); }
            opponents = Mathf.Min(s.gegner, MaxGegner); carId = saison.auto; SaveCar(); mapMin = mapMax = Vector2.zero; BuildSession(); serienRennen = true; menuOpen = false;
        }

        /// <summary>Zurueck zu freien Rennen: alte Auswahl wiederherstellen.</summary>
        void SerieVerlassen()
        {
            serienSeite = false; if (vorSerie is { } v) { trackIdx = v.t; opponents = v.o; laps = v.l; multi = v.m; nacht = v.n; abend = v.a; multiKlassen.Clear(); foreach (var k in v.k) multiKlassen.Add(k); vorSerie = null; }
        }

        /// <summary>Punkte des beendeten Laufs verbuchen (nur eigene Klasse, Ausfall gibt nichts).</summary>
        void SerieWerten()
        {
            if (!serienRennen || saison == null) return; serienRennen = false; UpdateOrder(); string cls = me.klasse; Racer schnell = null; int meine = 0;
            foreach (var r in order) if (r.klasse == cls && r.bestLap > 0 && (schnell == null || r.bestLap < schnell.bestLap)) schnell = r;
            foreach (var r in order)
            {
                if (r.klasse != cls) continue;
                int p = r.Aus ? 0 : r.klassePos <= Punkte.Length ? Punkte[r.klassePos - 1] : 1; if (r == schnell && !r.Aus) p++;
                int i = saison.namen.IndexOf(r.name); if (i < 0) { i = saison.namen.Count; saison.namen.Add(r.name); saison.punkte.Add(0); saison.siege.Add(0); }
                saison.punkte[i] += p; if (!r.Aus && r.klassePos == 1) saison.siege[i]++; if (r == me) meine = p;
            }
            saison.lauf++; SaisonSichern(); serienMeldung = (me.Aus ? "Ausfall" : $"Platz {me.klassePos}") + $": {meine} Punkte" + (schnell == me && !me.Aus ? " (mit schnellster Runde)" : "");
        }

        List<int> Tabelle()
        {
            var l = new List<int>(); for (int i = 0; i < saison.namen.Count; i++) l.Add(i);
            l.Sort((a, b) => saison.punkte[a] != saison.punkte[b] ? saison.punkte[b].CompareTo(saison.punkte[a]) : saison.siege[a] != saison.siege[b] ? saison.siege[b].CompareTo(saison.siege[a]) : a.CompareTo(b)); return l;
        }

        void SerienPage()
        {
            Kopf("RENNSERIE"); const int Reihe = 3; const float Hoch = 100;
            for (int a = 0; a < Serien.Length; a += Reihe)
            {
                var r = GUILayoutUtility.GetRect(100, Hoch + 12, GUILayout.ExpandWidth(true)); float b = (r.width - 12 - 14 * (Reihe - 1)) / Reihe;
                for (int i = a; i < Mathf.Min(a + Reihe, Serien.Length); i++)
                {
                    var z = new Rect(r.x + 6 + (i - a) * (b + 14), r.y, b, Hoch); bool an = serieAn == i; var c = CarSpecs.Class(Serien[i].cls).color; Rund(z, an ? new Color(0.21f, 0.20f, 0.15f) : new Color(0.135f, 0.15f, 0.18f), 18); if (an) Rund(z, Accent, 18, 4);
                    Rund(new Rect(z.x + 16, z.y + 20, 8, Hoch - 40), c, 4); GUI.Label(new Rect(z.x + 38, z.y + 14, z.width - 44, 38), Serien[i].name, Stil(label, TextAnchor.MiddleLeft, 27, FontStyle.Bold));
                    var st = Stil(small, TextAnchor.MiddleLeft, 21); st.normal.textColor = Leise; GUI.Label(new Rect(z.x + 38, z.y + 54, z.width - 44, 28), $"{Serien[i].rennen.Length} Rennen · {CarSpecs.Class(Serien[i].cls).name}", st); st.normal.textColor = Color.white;
                    if (Tap(z) && !an) { serieAn = i; serienMeldung = null; }
                }
            }
            var s = Serien[serieAn]; if (saison == null || saison.serie != s.id) { SaisonLaden(s.id); PlayerPrefs.SetInt("gt.serieAn", serieAn); }
            bool ende = saison.lauf >= s.rennen.Length; GUILayout.Label(s.info, small); if (serienMeldung != null) GUILayout.Label(serienMeldung, mid);
            Kopf("KALENDER");
            for (int i = 0; i < s.rennen.Length; i++)
            {
                var l = s.rennen[i]; var t = System.Array.Find(Tracks.All, q => q.id == l.strecke); var st = Stil(label, TextAnchor.MiddleLeft, 25, i == saison.lauf ? FontStyle.Bold : FontStyle.Normal); st.normal.textColor = i < saison.lauf ? Leise : i == saison.lauf ? Accent : Color.white;
                GUILayout.Label($"{i + 1}.  {t.name} · {l.runden} Runde{(l.runden == 1 ? "" : "n")}{(l.licht == 1 ? " · Nacht" : l.licht == 2 ? " · Abendsonne" : "")}{(i < saison.lauf ? "  ✓" : i == saison.lauf ? "  ◀ als Nächstes" : "")}", st, GUILayout.Height(36)); st.normal.textColor = Color.white;
            }
            if (saison.lauf == 0)
            {
                Kopf("DEIN AUTO FÜR DIE SAISON"); var autos = CarSpecs.InClass(s.cls);
                for (int a = 0; a < autos.Count; a += 4)
                {
                    GUILayout.BeginHorizontal(); for (int i = a; i < Mathf.Min(a + 4, autos.Count); i++) if (GUILayout.Toggle(saison.auto == autos[i].id, autos[i].name, btn)) saison.auto = autos[i].id;
                    GUILayout.EndHorizontal();
                }
            }
            else
            {
                Kopf(ende ? "ENDSTAND" : $"STAND NACH {saison.lauf} VON {s.rennen.Length} RENNEN"); var tab = Tabelle(); int ich = tab.FindIndex(i => saison.namen[i] == "Du");
                if (ende) GUILayout.Label(ich == 0 ? "Du bist Meister!" : $"Meister: {saison.namen[tab[0]]} – du wirst {ich + 1}.", mid);
                for (int k = 0; k < tab.Count; k++)
                {
                    if (k >= 12 && k != ich) continue; int i = tab[k]; var st = Stil(label, TextAnchor.MiddleLeft, 25, k == ich ? FontStyle.Bold : FontStyle.Normal); st.normal.textColor = k == ich ? Accent : Color.white; var h = GUILayout.Height(34);
                    GUILayout.BeginHorizontal(); GUILayout.Label($"{k + 1}.", st, GUILayout.Width(64), h); GUILayout.Label(saison.namen[i], st, GUILayout.Width(300), h); GUILayout.Label($"{saison.punkte[i]} Punkte", st, GUILayout.Width(200), h); GUILayout.Label(saison.siege[i] > 0 ? $"{saison.siege[i]} Sieg{(saison.siege[i] == 1 ? "" : "e")}" : "", st, h); GUILayout.EndHorizontal(); st.normal.textColor = Color.white;
                }
            }
            aiPace = Stepper("KI-Stärke %", Mathf.RoundToInt(aiPace * 100f), 70, 120) / 100f; FahrstilWahl(); Kopf("STARTPLATZ"); GUILayout.BeginHorizontal();
            for (int i = 0; i < GridNames.Length; i++) if (GUILayout.Toggle(gridChoice == i, GridNames[i], btn)) gridChoice = i;
            GUILayout.EndHorizontal();
            if (saison.lauf > 0 && !ende && GUILayout.Button("Saison abbrechen und neu beginnen", btn)) SaisonNeu();
            GUILayout.Label("Punkte: 25, 20, 17, 15, 13, 11, 10 … bis Platz 15, danach 1 fürs Ankommen. Die schnellste Runde bringt einen Punkt extra.", small);
        }
        void SaisonNeu() { string a = saison.auto; saison = new Stand { serie = saison.serie, auto = a }; serienRennen = false; serienMeldung = null; SaisonSichern(); }

        // ======================= Test =======================
        /// <summary>"-part serie": zwei Laeufe mit Autopilot, Punkte, Speichern, Endstand und alle Kalender pruefen. Mit Fenster und -bild auch Bilder der Seite.</summary>
        IEnumerator SerieTest(string[] args, System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool b, string s) { L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); ok &= b; }
            foreach (var s in Serien)
            {
                bool gut = CarSpecs.FuerKi(s.cls).Count > 0; foreach (var l in s.rennen) gut &= System.Array.Exists(Tracks.All, t => t.id == l.strecke) && l.runden >= 1; if (s.dazu != null) foreach (var k in s.dazu) gut &= CarSpecs.FuerKi(k).Count > 0; T("Kalender " + s.name, gut, $"{s.rennen.Length} Rennen, {CarSpecs.InClass(s.cls).Count} Autos");
            }
            int altT = trackIdx = 2, altO = opponents = 9; string altCar = carId, altJ = PlayerPrefs.GetString("gt.saison.stock", ""); autopilot = true; aiPace = 1; gridChoice = 1;
            var ser = Serien[0]; var echt = ser.rennen; int eg = ser.gegner; ser.rennen = new[] { R("kurzoval", 2), R("superoval", 1, 1) }; ser.gegner = 11; serieAn = 0; serienSeite = true; saison = new Stand { serie = "stock" }; SaisonSichern(); SaisonLaden("stock");
            string dir = Arg(args, "-bild"); int summeSoll = 1; for (int i = 0; i < 12; i++) summeSoll += Punkte[i];
            IEnumerator Foto(string n) { if (dir == null) yield break; selfTest = false; menuOpen = true; serienSeite = true; page = Page.Main; for (int i = 0; i < 6; i++) yield return null; ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, n + ".png")); yield return null; yield return null; selfTest = true; }
            yield return Foto("serie0");
            for (int k = 0; k < 2; k++)
            {
                SerieStarten(); T($"Start Termin {k + 1}", serienRennen && racers.Count == 12 && Strecke.id == ser.rennen[k].strecke && me.klasse == "stock", $"{racers.Count} Autos auf {Strecke.name}, {CarSpecs.Get(carId).name}");
                float t0 = Time.time, grenze = laps * track.idealLap * 1.8f + 60; while (Time.time - t0 < grenze) { bool alle = true; foreach (var r in racers) alle &= r.finished || r.Aus; if (alle) break; yield return null; }
                int aus = 0; foreach (var r in racers) if (r.Aus) aus++; int vor = 0; foreach (int p in saison.punkte) vor += p; SerieWerten(); int nach = 0; foreach (int p in saison.punkte) nach += p;
                T($"Wertung Termin {k + 1}", saison.lauf == k + 1 && saison.namen.Count == 12 && (aus > 0 ? nach > vor : nach - vor == (racers.Exists(r => r.bestLap > 0) ? summeSoll : summeSoll - 1)), $"{nach - vor} Punkte vergeben (ohne Ausfall {summeSoll}), {aus} Ausfälle, {serienMeldung}");
                int l1 = saison.lauf; SerieWerten(); T("Nicht doppelt", saison.lauf == l1, "zweiter Aufruf ohne Wirkung"); var j = JsonUtility.ToJson(saison); SaisonLaden("stock"); T("Speichern", JsonUtility.ToJson(saison) == j, $"{j.Length} Zeichen"); yield return Foto("serie" + (k + 1));
            }
            var tab = Tabelle(); bool sort = true; for (int i = 1; i < tab.Count; i++) sort &= saison.punkte[tab[i - 1]] >= saison.punkte[tab[i]]; T("Endstand", sort && saison.lauf >= ser.rennen.Length, $"1. {saison.namen[tab[0]]} {saison.punkte[tab[0]]} P, 2. {saison.namen[tab[1]]} {saison.punkte[tab[1]]} P");
            SerieVerlassen(); T("Freie Rennen unverändert", trackIdx == altT && opponents == altO, $"Strecke {trackIdx}, {opponents} Gegner"); ser.rennen = echt; ser.gegner = eg; carId = altCar; SaveCar(); PlayerPrefs.SetString("gt.saison.stock", altJ); menuOpen = false; done(ok);
        }
    }
}
