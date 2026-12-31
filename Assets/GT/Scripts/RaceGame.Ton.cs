using System.Collections;
using System.IO;
using UnityEngine;

namespace GT
{
    public partial class RaceGame
    {
        /// <summary>-part ton [-wav Ordner]: laesst jedes Auto ohne Lautsprecher denselben Verlauf fahren und prueft Pegel, Knacken, Unterschiede und Rechenzeit.</summary>
        IEnumerator TonTest(string[] args, System.Action<bool> done)
        {
            bool ok = true; void T(string n, bool b, string s) { L($"  {(b ? "OK    " : "FEHLER")} {n}: {s}"); ok &= b; }
            int wi = System.Array.IndexOf(args, "-wav"); string dir = wi >= 0 ? args[wi + 1] : null; const int R = 48000, B = 1024; Tonlager.Laden();
            float zeit = Time.timeScale; Time.timeScale = 0; float t0 = Time.realtimeSinceStartup; foreach (var s in CarSpecs.All) Motorklang.Hol(s); while (Motorklang.Offen > 0 && Time.realtimeSinceStartup - t0 < 90) yield return null;
            T("Motoren berechnet", Motorklang.Offen == 0, $"{Time.realtimeSinceStartup - t0:0.0} s fuer alle, {Motorklang.Bytes / 1048576f:0.0} MB");
            foreach (Tonlager.G g in System.Enum.GetValues(typeof(Tonlager.G))) { var x = Tonlager.Hol(g); float m = 0; double q = 0; foreach (float w in x) { m = Mathf.Max(m, Mathf.Abs(w)); q += w * w; } T($"Aufnahme {g}", x.Length > 4000 && m > 0.2f && m <= 1, $"{x.Length / 44100f:0.0} s, Spitze {m:0.00}, Pegel {System.Math.Sqrt(q / x.Length):0.000}"); }
            var buf = new float[B * 2]; double rechen = 0, dauer = 0; float lautMin = 9, lautMax = 0; var bilder = new System.Collections.Generic.Dictionary<string, float[]>();
            foreach (var s in CarSpecs.All)
            {
                var k = new CarAudio.Klang(); k.Rate(R); k.Saat(7); k.motor = Motorklang.Hol(s); k.turbo = Motorklang.TurboVon(s); k.strom = s.strom; k.renn = s.cls != "strasse" && s.cls != "muscle" && s.cls != "sport" && s.cls != "super"; k.max = s.limiter; k.eigen = true;
                float rpm = s.idle, v = 0; int gang = 0; float cut = 0, max = 0, sprung = 0, alt = 0; double q = 0; int nq = 0; bool nan = false; var erg = dir != null ? new float[R * 13] : null; int pos = 0;
                for (float t = 0; t < 12.9f; t += B / (float)R)
                {
                    float dt = B / (float)R, gas = t < 1.2f ? 0 : t < 8 ? 1 : 0; cut -= dt; float knall = 0;
                    if (gas > 0) { rpm += s.limiter * 0.72f / (1 + gang * 0.7f) * dt; if (rpm > s.limiter * 0.985f) { if (gang < 3 && !s.strom) { gang++; rpm *= 0.72f; cut = 0.06f; knall = 1; } else rpm = s.limiter; } v = Mathf.Min(70, v + 9 * dt); } else if (t >= 8) { rpm = Mathf.Max(s.idle, rpm - s.limiter * 0.27f * dt); v = Mathf.Max(8, v - 14 * dt); }
                    k.rpm = rpm; k.last = gas; k.cut = cut > 0; k.knall = knall; k.tempo = v; k.schlupf = t > 9.2f && t < 10.8f ? 2.2f : 0; k.kies = t > 11 ? 1 : 0; k.curb = t > 5 && t < 5.6f ? 1 : 0;
                    var u = System.Diagnostics.Stopwatch.StartNew(); k.Block(buf, 2, 0.6f, false); rechen += u.Elapsed.TotalSeconds; dauer += dt;
                    for (int i = 0; i < buf.Length; i += 2) { float x = buf[i]; nan |= float.IsNaN(x); max = Mathf.Max(max, Mathf.Abs(x)); if (t > 2 && t < 7.9f) { sprung = Mathf.Max(sprung, Mathf.Abs(x - alt)); q += x * x; nq++; } alt = x; if (erg != null && pos < erg.Length) erg[pos++] = x; }
                }
                float rms = Mathf.Sqrt((float)(q / nq)); lautMin = Mathf.Min(lautMin, rms); lautMax = Mathf.Max(lautMax, rms); bool gut = !nan && max < 0.99f && rms > 0.05f && sprung < 0.75f;
                if (!gut) T(s.id, false, $"Spitze {max:0.00}, Pegel {rms:0.000}, Sprung {sprung:0.00}{(nan ? ", ungueltige Werte" : "")}");
                bilder[s.id] = Spektrum(k, s, buf); if (erg != null) Wav(Path.Combine(dir, s.id + ".wav"), erg, R); yield return null;
            }
            T("Pegel aller Autos", lautMax / lautMin < 2.2f, $"{lautMin:0.000} bis {lautMax:0.000}"); T("Rechenzeit", rechen / dauer < 0.05, $"{rechen / dauer * 100:0.00} % eines Kerns je Auto");
            foreach (bool ich in new[] { true, false })
            {
                var k = new CarAudio.Klang(); k.Rate(R); k.Saat(3); k.motor = Motorklang.Hol(CarSpecs.Get("Kometa")); k.turbo = k.renn = true; k.max = 8800; k.eigen = ich; string z = "";
                foreach (var (n, gas, sch) in new[] { ("Schub", 0f, 0f), ("Vollgas", 1f, 0f), ("Rutschen", 0.5f, 2f) }) { k.rpm = 7000; k.last = gas; k.tempo = 50; k.schlupf = sch; for (int i = 0; i < 40; i++) k.Block(buf, ich ? 2 : 1, 0.6f, !ich); var u = System.Diagnostics.Stopwatch.StartNew(); int N = ich ? 100 : 50; for (int i = 0; i < N; i++) k.Block(buf, ich ? 2 : 1, 0.6f, !ich); z += $" {n} {u.Elapsed.TotalSeconds / (100.0 * B / R) * 100:0.00} %"; }
                L($"  {(ich ? "eigenes Auto" : "Gegner")}:{z}");
            }
            void Anders(string a, string b) { float d = 0; for (int i = 0; i < 24; i++) d += Mathf.Abs(bilder[a][i] - bilder[b][i]) / 24; T($"{a} klingt anders als {b}", d > 2.5f, $"{d:0.0} dB im Mittel"); }
            Anders("Porsche992", "Nova"); Anders("Muscle", "Sport"); Anders("Zenit", "Mamba"); Anders("Alpino", "Porsche992"); Anders("Formel", "Neon"); Anders("Bison", "Titan"); Anders("Volt", "Neon"); Anders("Sport", "Rosso"); Anders("Bison", "Kea");
            Time.timeScale = zeit; done(ok);
        }

        /// <summary>Pegel der ersten 24 halben Ordnungen bei 80 % Drehzahl unter Last.</summary>
        static float[] Spektrum(CarAudio.Klang k, CarSpec s, float[] buf)
        {
            const int R = 48000; float rpm = s.limiter * 0.8f; k.rpm = rpm; k.last = 1; k.cut = false; k.kies = k.schlupf = k.tempo = 0; for (int i = 0; i < 60; i++) k.Block(buf, 2, 0.6f, false);
            var re = new double[25]; var im = new double[25]; int n = 0; double ges = 0; for (int b = 0; b < 50; b++) { k.Block(buf, 2, 0.6f, false); for (int i = 0; i < buf.Length; i += 2, n++) { ges += buf[i] * buf[i]; for (int o = 1; o <= 24; o++) { double w = 6.283185307 * n / R * rpm / 120 * o; re[o] += buf[i] * System.Math.Cos(w); im[o] += buf[i] * System.Math.Sin(w); } } }
            var r = new float[24]; for (int o = 1; o <= 24; o++) r[o - 1] = Mathf.Max(-45, (float)(10 * System.Math.Log10((re[o] * re[o] + im[o] * im[o]) / n / ges * 2 + 1e-9))); return r;
        }

        static void Wav(string f, float[] x, int rate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(f)); using (var w = new BinaryWriter(File.Create(f)))
            {
                w.Write(0x46464952); w.Write(36 + x.Length * 2); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write(x.Length * 2);
                foreach (float v in x) w.Write((short)(Mathf.Clamp(v, -1, 1) * 32767));
            }
        }
    }
}
