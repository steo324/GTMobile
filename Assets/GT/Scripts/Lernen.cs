using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GT
{
    /// <summary>
    /// Renndaten des Spielers je Strecke: gefahrene Linie und Tempo aus gueltigen Runden, dazu eine Tabelle, welche Ueberholmanoever wo gelingen
    /// (Angriffe der KI und Ueberholungen des Spielers). Liegt nur auf dem Geraet: persistentDataPath/lernen/&lt;strecke&gt;.bin
    /// </summary>
    public static class Lernen
    {
        public const int Arten = 4, Meter = 120; const int Kennung = 0x4C4E3032;
        class Daten { public string id; public int n, runden; public float[] quer, tempo, halt, vorsicht, gewinn, versuche, eng; public bool neu; }
        static Daten d; public static bool An = true, NurSpeicher;      // NurSpeicher: Selbsttests lassen die Daten des Spielers in Ruhe
        static string Pfad(string id) => Path.Combine(Application.persistentDataPath, "lernen", id + ".bin");
        public static int Runden(string id) => d != null && d.id == id ? d.runden : NurSpeicher ? 0 : PlayerPrefs.GetInt("gt.lern." + id, 0);

        static Daten Hol(Track t)
        {
            if (d != null && d.id == t.def.id && d.n == t.N) return d;
            Sichern(); int s = Mathf.CeilToInt(t.N * t.spacing / Meter) + 1;
            d = new Daten { id = t.def.id, n = t.N, quer = new float[t.N], tempo = new float[t.N], halt = new float[s], vorsicht = new float[s], gewinn = new float[s * Arten], versuche = new float[s * Arten] };
            for (int i = 0; i < s; i++) d.halt[i] = 1;
            if (NurSpeicher || !File.Exists(Pfad(d.id))) return d;
            try
            {
                using var r = new BinaryReader(File.OpenRead(Pfad(d.id)));
                if (r.ReadInt32() != Kennung || r.ReadInt32() != d.n || r.ReadInt32() != s) return d;      // Strecke hat sich geaendert: neu anfangen
                int runden = r.ReadInt32(); float L(float g) { float x = r.ReadSingle(); return float.IsNaN(x) ? 0 : Mathf.Clamp(x, -g, g); }
                var q = new float[d.n]; var v = new float[d.n]; for (int i = 0; i < d.n; i++) { q[i] = L(3); v[i] = L(0.2f); }
                for (int i = 0; i < s; i++) { d.halt[i] = Mathf.Max(0, L(1)); d.vorsicht[i] = Mathf.Max(0, L(MaxVorsicht)); } for (int i = 0; i < s * Arten; i++) { d.gewinn[i] = Mathf.Max(0, L(500)); d.versuche[i] = Mathf.Max(d.gewinn[i], L(500)); }
                d.quer = q; d.tempo = v; d.runden = runden;
            }
            catch (System.Exception e) { Debug.LogWarning("[Lernen] " + d.id + ": " + e.Message); }
            return d;
        }
        public static void Sichern()
        {
            if (d == null || !d.neu || NurSpeicher) return; d.neu = false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Pfad(d.id))); string neu = Pfad(d.id) + ".neu";
                using (var w = new BinaryWriter(File.Create(neu)))
                {
                    w.Write(Kennung); w.Write(d.n); w.Write(d.halt.Length); w.Write(d.runden); for (int i = 0; i < d.n; i++) { w.Write(d.quer[i]); w.Write(d.tempo[i]); }
                    for (int i = 0; i < d.halt.Length; i++) { w.Write(d.halt[i]); w.Write(d.vorsicht[i]); } for (int i = 0; i < d.gewinn.Length; i++) { w.Write(d.gewinn[i]); w.Write(d.versuche[i]); }
                }
                File.Copy(neu, Pfad(d.id), true); File.Delete(neu); PlayerPrefs.SetInt("gt.lern." + d.id, d.runden);
            }
            catch (System.Exception e) { Debug.LogWarning("[Lernen] nicht gesichert: " + e.Message); }
        }
        /// <summary>Test: unter eigenem Namen sichern, laden, vergleichen, loeschen; dazu eine abgeschnittene Datei. null = in Ordnung.</summary>
        public static string Rundreise(Track t)
        {
            var a = Hol(t); if (a.runden == 0) return "nichts gelernt"; bool alt = NurSpeicher; string id = t.def.id, tid = "test_" + System.Diagnostics.Process.GetCurrentProcess().Id;
            try
            {
                NurSpeicher = false; t.def.id = tid; a.id = tid; a.neu = true; Sichern(); d = null; var b = Hol(t); if (b.runden != a.runden) return $"Runden {b.runden} statt {a.runden}";
                for (int i = 0; i < a.n; i++) if (Mathf.Abs(a.quer[i] - b.quer[i]) > 1e-4f || Mathf.Abs(a.tempo[i] - b.tempo[i]) > 1e-4f) return "Werte bei " + i;
                for (int i = 0; i < a.vorsicht.Length; i++) if (a.vorsicht[i] != b.vorsicht[i]) return "Vorsicht bei " + i;
                for (int i = 0; i < a.gewinn.Length; i++) if (a.gewinn[i] != b.gewinn[i] || a.versuche[i] != b.versuche[i]) return "Angriffe bei " + i;
                File.WriteAllBytes(Pfad(tid), new byte[] { 0x31, 0x30, 0x4E, 0x4C, 1 }); d = null; if (Hol(t).runden != 0) return "kaputte Datei nicht erkannt";
                Vergessen(tid); return File.Exists(Pfad(tid)) ? "nicht geloescht" : null;
            }
            finally { Vergessen(tid); NurSpeicher = alt; t.def.id = id; a.id = id; d = a; }
        }
        public static void Vergessen(string id)
        {
            if (d != null && d.id == id) d = null; if (NurSpeicher) return;
            try { if (File.Exists(Pfad(id))) File.Delete(Pfad(id)); } catch (System.Exception e) { Debug.LogWarning("[Lernen] " + e.Message); }
            PlayerPrefs.DeleteKey("gt.lern." + id);
        }

        // ---------- Linie und Tempo ----------
        public static float Quer(Track t, int i) { var x = Hol(t); return x.runden == 0 ? 0 : x.quer[i]; }
        /// <summary>Wo der Spieler schneller ist als eine KI mit 100 %, geht auch die KI etwas schneller (hoechstens 3,5 %); langsamer wird sie dadurch nie.</summary>
        /// Ist die gelernte Linie enger als die Ideallinie und war der Spieler dort nicht schneller, wird entsprechend langsamer gefahren.
        public static float Tempo(Track t, int i)
        {
            var x = Hol(t); if (x.runden == 0) return 0; if (x.eng == null) Enge(t, x);
            return x.tempo[i] > 0 ? Mathf.Min(x.tempo[i], 0.035f) * x.halt[Stelle(t, i)] : Mathf.Max(x.eng[i], x.tempo[i]);
        }
        static void Enge(Track t, Daten x)
        {
            var e = new float[x.n]; const int S = 8; float h = S * t.spacing;
            for (int i = 0; i < x.n; i++)
            {
                float k = t.lineK[i], q = x.quer[i], neu = k / Mathf.Max(0.5f, 1 - k * q) + (x.quer[t.Wrap(i + S)] - 2 * q + x.quer[t.Wrap(i - S)]) / (h * h);
                if (Mathf.Abs(neu) > 0.003f && Mathf.Abs(neu) > Mathf.Abs(k)) e[i] = Mathf.Max(-0.15f, Mathf.Sqrt(Mathf.Max(Mathf.Abs(k), 0.003f) / Mathf.Abs(neu)) - 1);
            }
            for (int i = 0; i < x.n; i++) e[i] = Mathf.Min(0, e[i]); x.eng = e;
        }
        /// <summary>Eine KI kam hier von der Bahn: an dieser Stelle vorsichtiger nachahmen.</summary>
        public static void ZuSchnell(Track t, int i) { var x = Hol(t); if (x.runden == 0) return; int s = Stelle(t, i); for (int k = -30; k <= 6; k++) x.quer[t.Wrap(i + k)] *= 0.9f; x.eng = null; x.halt[s] *= 0.8f; if (s > 0) x.halt[s - 1] *= 0.9f; x.neu = true; }

        // ---------- Eigene Fehler der KI ----------
        const float MaxVorsicht = 0.07f;
        /// <summary>Wie viel langsamer die KI hier faehrt, weil sie an dieser Stelle schon abgeflogen ist (0 bis 7 %).</summary>
        public static float Vorsicht(Track t, int i) { var x = Hol(t); float s = t.Wrap(i) * t.spacing / Meter - 0.5f; int a = Mathf.FloorToInt(s), n = x.vorsicht.Length; return Mathf.Lerp(x.vorsicht[(a + n) % n], x.vorsicht[(a + 1) % n], s - a); }
        /// <summary>Abflug bei i: die letzten 2,5 s davor waren zu schnell. schwere 0,3 = daneben, 0,7 dazu = weit draussen.</summary>
        public static void Abflug(Track t, int i, float tempo, float schwere)
        {
            var x = Hol(t); int bis = Stelle(t, i), von = Stelle(t, i - Mathf.RoundToInt(tempo * 2.5f / t.spacing)), n = x.vorsicht.Length;
            for (int s = von, k = 0; k < 6; s = (s + 1) % n, k++) { x.vorsicht[s] = Mathf.Min(MaxVorsicht, x.vorsicht[s] + 0.02f * schwere); if (s == bis) break; }
            x.neu = true;
        }
        /// <summary>Sauber vorbeigekommen: langsam wieder mehr zutrauen.</summary>
        public static void Sauber(Track t, int stelle) { var x = Hol(t); if (stelle < x.vorsicht.Length) x.vorsicht[stelle] = Mathf.Max(0, x.vorsicht[stelle] - 0.0004f); }
        public static string VorsichtText(Track t) { var x = Hol(t); string r = ""; for (int s = 0; s < x.vorsicht.Length; s++) if (x.vorsicht[s] > 0.004f) r += $" {s * Meter} m: -{x.vorsicht[s] * 100:0.0} %"; return r == "" ? " keine" : r; }

        static float[] qRunde, vRunde; static int letzter = -1, gefuellt; static Track rt;
        public static void RundeNeu(Track t) { if (qRunde == null || qRunde.Length != t.N) { qRunde = new float[t.N]; vRunde = new float[t.N]; } rt = t; letzter = -1; gefuellt = 0; }
        public static void Punkt(Track t, int i, float quer, float tempo)
        {
            if (rt != t || qRunde == null) RundeNeu(t); if (letzter < 0) letzter = t.Wrap(i - 1);
            int n = t.Delta(letzter, i); if (n <= 0 || n > 40) { if (n > 40) gefuellt = -t.N; return; }       // versetzt: Runde zaehlt nicht
            for (int k = 1; k <= n; k++) { int j = t.Wrap(letzter + k); qRunde[j] = quer; vRunde[j] = tempo; gefuellt++; }
            letzter = i;
        }
        /// <summary>Gueltige Runde des Spielers uebernehmen. soll = Tempoprofil einer 100-%-KI im selben Auto.</summary>
        public static bool RundeFertig(Track t, float[] soll, float zeit, float ideal, bool gueltig)
        {
            bool voll = gueltig && rt == t && gefuellt > t.N * 0.97f && zeit < ideal * 1.35f;
            if (voll && soll != null)
            {
                var x = Hol(t); float a = x.runden == 0 ? 1 : zeit < ideal * 1.08f ? 0.4f : 0.2f; const int G = 7;
                for (int i = 0; i < t.N; i++)
                {
                    float q = 0, v = 0; for (int k = -G; k <= G; k++) { int j = t.Wrap(i + k); q += qRunde[j] - t.lineOffset[j]; v += vRunde[j] / Mathf.Max(5, soll[j]) - 1; }
                    x.quer[i] = Mathf.Lerp(x.quer[i], Mathf.Clamp(q / (2 * G + 1), -2.5f, 2.5f), a); x.tempo[i] = Mathf.Lerp(x.tempo[i], Mathf.Clamp(v / (2 * G + 1), -0.2f, 0.2f), a);
                }
                for (int i = 0; i < x.halt.Length; i++) x.halt[i] = Mathf.Min(1, x.halt[i] + 0.05f); x.runden++; x.eng = null; x.neu = true; Sichern();
            }
            gefuellt = 0; return voll;
        }

        // ---------- Manoever ----------
        public static int Stelle(Track t, int i) => Mathf.FloorToInt(t.Wrap(i) * t.spacing / Meter);
        /// <summary>Angriff waehlen: meist der mit der besten Erfolgsquote (Thompson-artig verrauscht), manchmal ein beliebiger zum Ausprobieren.</summary>
        public static int Waehle(Track t, int s, float probieren)
        {
            if (Random.value < probieren) return Random.Range(0, Arten); var x = Hol(t); int best = 0; float b = -9;
            for (int a = 0; a < Arten; a++) { int k = s * Arten + a; float n = x.versuche[k] + 2, q = (x.gewinn[k] + 0.8f) / n + (Random.value + Random.value - 1) * 0.6f / Mathf.Sqrt(n); if (q > b) { b = q; best = a; } }
            return best;
        }
        public static void Ergebnis(Track t, int s, int art, float gewinn, float gewicht = 1)
        {
            var x = Hol(t); int k = s * Arten + art; if (x.versuche[k] > 60) { x.versuche[k] *= 0.5f; x.gewinn[k] *= 0.5f; }
            x.versuche[k] += gewicht; x.gewinn[k] += gewinn * gewicht; x.neu = true;
        }
        public static string Text(Track t) { var x = Hol(t); float v = 0, g = 0; for (int i = 0; i < x.versuche.Length; i++) { v += x.versuche[i]; g += x.gewinn[i]; } return $"{x.runden} Runden, {g:0}/{v:0} Angriffe gelungen"; }
    }
}
