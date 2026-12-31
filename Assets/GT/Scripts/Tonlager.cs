using System;
using System.Collections.Generic;
using UnityEngine;

namespace GT
{
    /// <summary>Aufnahmen aus Resources/Ton (geschnitten mit Tools/ton/*.js): kurbelsynchrone Motorschleifen und Geraeusche, alle 44,1 kHz mono.</summary>
    public static class Tonlager
    {
        public enum G { Quietschen, Kreischen, Kies, Schrammen, Crash, CrashGlas, Metall, Knall, Curb = 11, Schalten, Abblasen, Publikum, Boxen }     // Knall: vier Stueck ab hier
        public class Schleifen { public float[] rpm; public int[] spz, zyk; public float[][] x; public float Oben => rpm[rpm.Length - 1]; }
        public class Motor { public Schleifen zug, schub; }

        static float[][] ger; static readonly Dictionary<string, byte[]> roh = new Dictionary<string, byte[]>();
        /// <summary>Nur auf dem Hauptthread; danach darf jeder Thread <see cref="Hol"/> benutzen.</summary>
        public static void Laden()
        {
            if (ger != null) return; var b = Datei("geraeusche"); int p = 4, n = BitConverter.ToInt32(b, 0); var g = new float[n][];
            for (int i = 0; i < n; i++) { int l = BitConverter.ToInt32(b, p); g[i] = Werte(b, p + 4, l); p += 4 + l * 2; } ger = g; roh.Remove("geraeusche");
        }
        public static float[] Hol(G g, int nr = 0) => ger?[(int)g + nr];
        public static AudioClip Clip(G g) { Laden(); var d = Hol(g); var c = AudioClip.Create(g.ToString(), d.Length, 1, 44100, false); c.SetData(d, 0); return c; }

        public static byte[] Datei(string n) { if (roh.TryGetValue(n, out var b)) return b; var t = Resources.Load<TextAsset>("Ton/" + n); b = t.bytes; Resources.UnloadAsset(t); return roh[n] = b; }
        static float[] Werte(byte[] b, int p, int n) { var x = new float[n]; for (int i = 0; i < n; i++) x[i] = BitConverter.ToInt16(b, p + i * 2) / 32768f; return x; }

        public static Motor Lies(byte[] b)
        {
            int n = BitConverter.ToInt32(b, 0), p = 4; var l = new[] { new List<(float, int, int, float[])>(), new List<(float, int, int, float[])>() };
            for (int i = 0; i < n; i++) { int s = BitConverter.ToInt32(b, p + 8), z = BitConverter.ToInt32(b, p + 12); l[BitConverter.ToInt32(b, p)].Add((BitConverter.ToSingle(b, p + 4), s, z, Werte(b, p + 16, s * z))); p += 16 + s * z * 2; }
            Schleifen Mach(List<(float, int, int, float[])> q) => q.Count == 0 ? null : new Schleifen { rpm = q.ConvertAll(v => v.Item1).ToArray(), spz = q.ConvertAll(v => v.Item2).ToArray(), zyk = q.ConvertAll(v => v.Item3).ToArray(), x = q.ConvertAll(v => v.Item4).ToArray() };
            return new Motor { schub = Mach(l[0]), zug = Mach(l[1]) };
        }
    }
}
